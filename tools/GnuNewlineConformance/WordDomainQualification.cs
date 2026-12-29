using System.Globalization;
using System.Text;
using Icod.CommandFramework.RegularExpressions;
using Icod.CommandFramework.Text;
using Icod.Expressions.Conformance;

namespace Icod.Expressions.Gnu.Conformance;

internal static class WordDomainQualification {
	internal static async Task Verify( string executable, Func<string, string[], Task<string>> invoke ) {
		var observations = 0;
		var differences = 0;
		var raw = new RegularExpressionInputOptions { DecodingMode = TextDecodingMode.Bytes };
		foreach ( var profile in CByteDomainCases.Profiles ) {
			foreach ( var item in WordDomainCases.All ) {
				foreach ( var folded in new[] { false, true } ) {
					foreach ( var suppress in new[] { false, true } ) {
						var pattern = item.Pattern( profile );
						var result = GnuRegularExpressionProvider.Default.Compile( pattern, CByteDomainCases.Options( profile.Name ) with { IgnoreCase = folded, SuppressCaptures = suppress } );
						if ( !result.IsSuccess || result.Expression!.CaptureCount != 1 ) { throw new InvalidOperationException( $"Word-domain fixture {profile.Name}/{item.Id} failed: {result.Diagnostic}." ); }
						var output = await invoke( executable, [profile.Name, "0", folded ? "1" : "0", suppress ? "1" : "0", Hex( Encoding.Latin1.GetBytes( pattern ) ), Hex( item.Template ), Hex( item.Selectors ), "--byte-domain"] );
						var lines = output.Split( '\n', StringSplitOptions.TrimEntries );
						if ( lines.Length != 256 ) { throw new InvalidDataException( $"Expected 256 word-domain observations for {profile.Name}/{item.Id}." ); }
						for ( var value = 0; value < 256; value++ ) {
							var expected = item.Expected( profile, value, folded, suppress );
							var nativeExpected = item.Expected( profile, value, folded, suppress, native: true );
							int[][] native = lines[value] == "no-match" ? [] : lines[value].Split( ';' ).Select( pair => pair.Split( ',' ).Select( number => Int32.Parse( number, CultureInfo.InvariantCulture ) ).ToArray() ).ToArray();
							var matched = result.Expression.Match( item.Input( (byte)value ), raw );
							if ( !matched.IsSuccess ) { throw new InvalidOperationException( $"Managed word-domain search failed: {matched.Diagnostic}." ); }
							int[][] managed = matched.Match is not { } match ? [] : [
								[match.ByteIndex, match.ByteIndex + match.ByteLength],
								..match.Captures.Select( capture => capture.Success ? new[] { capture.ByteIndex, capture.ByteIndex + capture.ByteLength } : [-1, -1] )
							];
							if ( !PosixAnchorCorpus.SameSpans( nativeExpected, native ) || !PosixAnchorCorpus.SameSpans( expected, managed ) ) {
								throw new InvalidOperationException( $"Word-domain disagreement for {profile.Name}/{item.Id}, byte {value:X2}, IgnoreCase={folded}, SuppressCaptures={suppress}. Native expected {System.Text.Json.JsonSerializer.Serialize( nativeExpected )}, observed {lines[value]}; managed expected {System.Text.Json.JsonSerializer.Serialize( expected )}, observed {System.Text.Json.JsonSerializer.Serialize( managed )}." );
							}
							if ( !PosixAnchorCorpus.SameSpans( expected, nativeExpected ) ) { differences++; }
							observations++;
						}
					}
				}
			}
			Console.WriteLine( $"{profile.Name} word classes and boundary contexts verified across the byte domain." );
		}
		Console.WriteLine( $"{observations}/{observations} GNU word-domain observations verified against independent byte predicates and boundary truth tables." );
		if ( differences != 2108 ) { throw new InvalidOperationException( $"Unexpected quoted-lowercase case-folding inventory: {differences}." ); }
		Console.WriteLine( $"{differences} pinned quoted-lowercase RE_ICASE observations retain their separate managed literal policy." );
	}
	private static string Hex( byte[] bytes ) => Convert.ToHexStringLower( bytes );
}
