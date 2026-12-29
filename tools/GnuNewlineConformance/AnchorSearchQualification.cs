using System.Globalization;
using System.Text;
using Icod.CommandFramework.RegularExpressions;
using Icod.CommandFramework.Text;
using Icod.Expressions.Conformance;

namespace Icod.Expressions.Gnu.Conformance;

internal static class AnchorSearchQualification {
	internal static async Task Verify( string executable, Func<string, string[], Task<string>> invoke ) {
		var observations = 0;
		var subjects = String.Join( ",", AnchorSearchCases.Subjects.Select( Convert.ToHexStringLower ) );
		var expectedLines = AnchorSearchCases.Subjects.Sum( input => input.Length + 1 ) * 8;
		var raw = new RegularExpressionInputOptions { DecodingMode = TextDecodingMode.Bytes };
		foreach ( var profile in CByteDomainCases.Profiles ) {
			foreach ( var item in AnchorSearchCases.All ) {
				foreach ( var newline in new[] { false, true } ) {
					foreach ( var folded in new[] { false, true } ) {
						foreach ( var suppress in new[] { false, true } ) {
							var pattern = item.Pattern( profile.BareGroups );
							var compiled = GnuRegularExpressionProvider.Default.Compile( pattern, CByteDomainCases.Options( profile.Name ) with { NewlineAnchors = newline, IgnoreCase = folded, SuppressCaptures = suppress } );
							if ( !compiled.IsSuccess || compiled.Expression!.CaptureCount != 1 ) { throw new InvalidOperationException( $"Invalid anchor-search fixture {profile.Name}/{item.Id}: {compiled.Diagnostic}." ); }
							var output = await invoke( executable, [profile.Name, newline ? "1" : "0", folded ? "1" : "0", suppress ? "1" : "0", Convert.ToHexStringLower( Encoding.Latin1.GetBytes( pattern ) ), subjects, "--execution-matrix"] );
							var lines = output.Split( '\n', StringSplitOptions.TrimEntries );
							if ( lines.Length != expectedLines ) { throw new InvalidDataException( $"Expected {expectedLines} anchor-search observations for {profile.Name}/{item.Id}, observed {lines.Length}." ); }
							var row = 0;
							foreach ( var input in AnchorSearchCases.Subjects ) {
								var units = input.Select( value => (int)value ).ToArray();
								for ( var flags = 0; flags < 4; flags++ ) {
									for ( var start = 0; start <= input.Length; start++ ) {
										foreach ( var exact in new[] { false, true } ) {
											var expected = item.Expected( units, start, exact, flags, newline, folded, suppress, profile.DotNull, profile.DotLf );
											var line = lines[row++];
											int[][] native = line == "no-match" ? [] : line.Split( ';' ).Select( pair => pair.Split( ',' ).Select( value => Int32.Parse( value, CultureInfo.InvariantCulture ) ).ToArray() ).ToArray();
											var result = compiled.Expression.Match( input, raw, new() { StartByteOffset = start, RequireMatchAtStart = exact, NotBeginningOfLine = ( flags & 1 ) != 0, NotEndOfLine = ( flags & 2 ) != 0 } );
											if ( !result.IsSuccess ) { throw new InvalidOperationException( $"Managed anchor search failed: {result.Diagnostic}." ); }
											int[][] managed = result.Match is not { } match ? [] : [[match.ByteIndex, match.ByteIndex + match.ByteLength], ..match.Captures.Select( capture => capture.Success ? new[] { capture.ByteIndex, capture.ByteIndex + capture.ByteLength } : [-1, -1] )];
											if ( !PosixAnchorCorpus.SameSpans( expected, native ) || !PosixAnchorCorpus.SameSpans( expected, managed ) ) { throw new InvalidOperationException( $"Anchor-search disagreement for {profile.Name}/{item.Id}, input {Convert.ToHexString( input )}, NewlineAnchors={newline}, IgnoreCase={folded}, SuppressCaptures={suppress}, flags={flags}, start={start}, exact={exact}. Expected {System.Text.Json.JsonSerializer.Serialize( expected )}, native {line}, managed {System.Text.Json.JsonSerializer.Serialize( managed )}." ); }
											observations++;
										}
									}
								}
							}
						}
					}
				}
			}
			Console.WriteLine( $"{profile.Name} line anchors verified for every execution flag and subject search start." );
		}
		if ( observations != 605696 ) { throw new InvalidOperationException( $"Unexpected anchor-search inventory: {observations}." ); }
		Console.WriteLine( $"{observations}/{observations} GNU anchor-search observations verified against independent line-boundary predicates." );
	}
}
