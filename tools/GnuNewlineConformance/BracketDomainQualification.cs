using System.Globalization;
using System.Text;
using Icod.CommandFramework.RegularExpressions;
using Icod.CommandFramework.Text;
using Icod.Expressions.Conformance;

namespace Icod.Expressions.Gnu.Conformance;

internal static class BracketDomainQualification {
	internal static async Task Verify( string executable, Func<string, string[], Task<string>> invoke ) {
		var bytes = 0; var errors = 0;
		var raw = new RegularExpressionInputOptions { DecodingMode = TextDecodingMode.Bytes };
		foreach ( var profile in CByteDomainCases.Profiles ) {
			var quoted = BracketDomainCases.Quoted( profile.Name );
			foreach ( var item in BracketDomainCases.All ) {
				foreach ( var folded in new[] { false, true } ) {
					foreach ( var suppress in new[] { false, true } ) {
						var pattern = item.Pattern( profile.BareGroups );
						var result = GnuRegularExpressionProvider.Default.Compile( pattern, CByteDomainCases.Options( profile.Name ) with { IgnoreCase = folded, SuppressCaptures = suppress } );
						var output = await invoke( executable, [profile.Name, "0", folded ? "1" : "0", suppress ? "1" : "0", Hex( Encoding.Latin1.GetBytes( pattern ) ), Hex( item.Template( quoted ) ), Hex( item.Selectors( quoted ) ), "--byte-domain"] );
						var error = item.Error( quoted, folded, false, profile.Name == "Emacs" );
						if ( error is not null ) {
							if ( output != "compile-error" || result.IsSuccess || result.Diagnostic?.Code != error || result.Diagnostic.PatternIndex != ( profile.BareGroups ? 2 : 3 ) ) { throw new InvalidOperationException( $"Bracket-domain diagnostic disagreement for {profile.Name}/{item.Id}, folded={folded}: expected {error}, native {output}, managed {result.Diagnostic}." ); }
							errors++; continue;
						}
						if ( !result.IsSuccess || result.Expression!.CaptureCount != 1 ) { throw new InvalidOperationException( $"Bracket-domain compilation failed for {profile.Name}/{item.Id}: {result.Diagnostic}." ); }
						var lines = output.Split( '\n', StringSplitOptions.TrimEntries );
						if ( lines.Length != 256 ) { throw new InvalidDataException( $"Expected 256 bracket-domain observations for {profile.Name}/{item.Id}, received {output}." ); }
						for ( var value = 0; value < 256; value++ ) {
							var expected = item.Expected( value, quoted, folded, suppress );
							int[][] native = lines[value] == "no-match" ? [] : lines[value].Split( ';' ).Select( pair => pair.Split( ',' ).Select( number => Int32.Parse( number, CultureInfo.InvariantCulture ) ).ToArray() ).ToArray();
							var matched = result.Expression.Match( item.Input( (byte)value, quoted ), raw );
							if ( !matched.IsSuccess ) { throw new InvalidOperationException( $"Managed bracket-domain search failed: {matched.Diagnostic}." ); }
							int[][] managed = matched.Match is not { } match ? [] : [[match.ByteIndex, match.ByteIndex + match.ByteLength], ..match.Captures.Select( capture => capture.Success ? new[] { capture.ByteIndex, capture.ByteIndex + capture.ByteLength } : [-1, -1] )];
							if ( !PosixAnchorCorpus.SameSpans( expected, native ) || !PosixAnchorCorpus.SameSpans( expected, managed ) ) { throw new InvalidOperationException( $"Bracket-domain disagreement for {profile.Name}/{item.Id}, byte {value:X2}, folded={folded}, suppressed={suppress}. Expected {System.Text.Json.JsonSerializer.Serialize( expected )}, native {lines[value]}, managed {System.Text.Json.JsonSerializer.Serialize( managed )}." ); }
							bytes++;
						}
					}
				}
			}
			Console.WriteLine( $"{profile.Name} bracket quoting, ranges and complements verified across all bytes." );
		}
		if ( bytes != 776192 || errors != 192 ) { throw new InvalidOperationException( $"Unexpected bracket-domain inventory: {bytes} byte observations and {errors} diagnostics." ); }
		Console.WriteLine( $"{bytes}/{bytes} GNU bracket-domain byte observations and {errors}/{errors} compile diagnostics verified against independent sets." );
	}
	private static string Hex( byte[] bytes ) => Convert.ToHexStringLower( bytes );
}
