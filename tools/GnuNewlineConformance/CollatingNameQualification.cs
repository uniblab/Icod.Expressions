using System.Globalization;
using System.Text;
using Icod.CommandFramework.RegularExpressions;
using Icod.CommandFramework.Text;
using Icod.Expressions.Conformance;

namespace Icod.Expressions.Gnu.Conformance;

internal static class CollatingNameQualification {
	internal static async Task Verify( string executable, Func<string, string[], Task<string>> invoke ) {
		var observations = 0;
		var raw = new RegularExpressionInputOptions { DecodingMode = TextDecodingMode.Bytes };
		foreach ( var profile in CByteDomainCases.Profiles ) {
			foreach ( var name in CollatingNameCases.AsciiNames ) {
				foreach ( var equivalence in new[] { false, true } ) {
					foreach ( var negated in new[] { false, true } ) {
						foreach ( var folded in new[] { false, true } ) {
							foreach ( var suppress in new[] { false, true } ) {
								var pattern = CollatingNameCases.Pattern( name, equivalence, negated, profile.BareGroups );
								var compiled = GnuRegularExpressionProvider.Default.Compile( pattern, CByteDomainCases.Options( profile.Name ) with { IgnoreCase = folded, SuppressCaptures = suppress } );
								if ( !compiled.IsSuccess || compiled.Expression!.CaptureCount != 1 ) { throw new InvalidOperationException( $"Collating-name fixture {profile.Name}/U+{name:X4}, equivalence={equivalence} failed: {compiled.Diagnostic}." ); }
								var output = await invoke( executable, [profile.Name, "0", folded ? "1" : "0", suppress ? "1" : "0", Convert.ToHexStringLower( Encoding.Latin1.GetBytes( pattern ) ), "00", "01", "--byte-domain"] );
								var lines = output.Split( '\n', StringSplitOptions.TrimEntries );
								if ( lines.Length != 256 ) { throw new InvalidDataException( $"Expected 256 collating-name observations for {profile.Name}/U+{name:X4}: {output}." ); }
								for ( var value = 0; value < 256; value++ ) {
									var expected = CollatingNameCases.Expected( name, value, negated, folded, suppress );
									int[][] native = lines[value] == "no-match" ? [] : lines[value].Split( ';' ).Select( pair => pair.Split( ',' ).Select( number => Int32.Parse( number, CultureInfo.InvariantCulture ) ).ToArray() ).ToArray();
									var result = compiled.Expression.Match( new byte[] { (byte)value }, raw );
									if ( !result.IsSuccess ) { throw new InvalidOperationException( $"Managed collating-name search failed: {result.Diagnostic}." ); }
									int[][] managed = result.Match is not { } match ? [] : [[match.ByteIndex, match.ByteIndex + match.ByteLength], ..match.Captures.Select( capture => capture.Success ? new[] { capture.ByteIndex, capture.ByteIndex + capture.ByteLength } : [-1, -1] )];
									if ( !PosixAnchorCorpus.SameSpans( expected, native ) || !PosixAnchorCorpus.SameSpans( expected, managed ) ) { throw new InvalidOperationException( $"Collating-name disagreement for {profile.Name}/U+{name:X4}, equivalence={equivalence}, negated={negated}, folded={folded}, suppressed={suppress}, byte={value:X2}. Expected {System.Text.Json.JsonSerializer.Serialize( expected )}, native {lines[value]}, managed {System.Text.Json.JsonSerializer.Serialize( managed )}." ); }
									observations++;
								}
							}
						}
					}
				}
			}
			Console.WriteLine( $"{profile.Name} ASCII collating and equivalence names verified across every input byte." );
		}
		if ( observations != 6762496 ) { throw new InvalidOperationException( $"Unexpected collating-name inventory: {observations}." ); }
		Console.WriteLine( $"{observations}/{observations} GNU collating-name observations verified against independent singleton sets." );
	}
}
