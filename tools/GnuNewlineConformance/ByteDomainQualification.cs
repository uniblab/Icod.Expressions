using System.Globalization;
using System.Text;
using Icod.CommandFramework.RegularExpressions;
using Icod.CommandFramework.Text;
using Icod.Expressions.Conformance;

namespace Icod.Expressions.Gnu.Conformance;

internal static class ByteDomainQualification {
	internal static async Task Verify( string executable, Func<string, string[], Task<string>> invoke ) {
		var observations = 0;
		var raw = new RegularExpressionInputOptions { DecodingMode = TextDecodingMode.Bytes };
		foreach ( var profile in CByteDomainCases.Profiles ) {
			foreach ( var item in CByteDomainCases.Cases( profile ) ) {
				foreach ( var folded in new[] { false, true } ) {
					foreach ( var suppress in new[] { false, true } ) {
						var pattern = item.Pattern( profile );
						var compiled = GnuRegularExpressionProvider.Default.Compile( pattern, CByteDomainCases.Options( profile.Name ) with { IgnoreCase = folded, SuppressCaptures = suppress } );
						if ( !compiled.IsSuccess || compiled.Expression!.CaptureCount != 1 ) { throw new InvalidOperationException( $"Invalid byte-domain fixture {profile.Name}/{item.Id}: {compiled.Diagnostic}." ); }
						var output = await invoke( executable, [profile.Name, "0", folded ? "1" : "0", suppress ? "1" : "0", Hex( Encoding.Latin1.GetBytes( pattern ) ), Hex( item.Template ), Hex( item.Selectors ), "--byte-domain"] );
						var lines = output.Split( '\n', StringSplitOptions.TrimEntries );
						if ( lines.Length != 256 ) { throw new InvalidDataException( $"Expected all 256 byte observations for {profile.Name}/{item.Id}, received {lines.Length}." ); }
						for ( var value = 0; value < 256; value++ ) {
							var expected = item.Expected( profile, (byte)value, folded, suppress );
							var native = Read( lines[value] );
							var result = compiled.Expression.Match( item.Input( (byte)value ), raw );
							if ( !result.IsSuccess ) { throw new InvalidOperationException( $"Managed byte search failed: {result.Diagnostic}." ); }
							int[][] managed = result.Match is not { } match ? [] : [
								[match.ByteIndex, match.ByteIndex + match.ByteLength],
								..match.Captures.Select( capture => capture.Success ? new[] { capture.ByteIndex, capture.ByteIndex + capture.ByteLength } : [-1, -1] )
							];
							if ( !PosixAnchorCorpus.SameSpans( expected, native ) || !PosixAnchorCorpus.SameSpans( expected, managed ) ) {
								throw new InvalidOperationException( $"C-byte disagreement for {profile.Name}/{item.Id}, byte {value:X2}, IgnoreCase={folded}, SuppressCaptures={suppress}. Expected {System.Text.Json.JsonSerializer.Serialize( expected )}, native {lines[value]}, managed {System.Text.Json.JsonSerializer.Serialize( managed )}." );
							}
							observations++;
						}
					}
				}
			}
			Console.WriteLine( $"{profile.Name} C-locale byte domain verified, including NUL and high bytes." );
		}
		Console.WriteLine( $"{observations}/{observations} GNU C-locale byte-domain observations verified against independent byte sets and managed raw-byte spans." );
	}
	private static string Hex( byte[] bytes ) => Convert.ToHexStringLower( bytes );
	private static int[][] Read( string output ) => output == "no-match" ? [] : output.Split( ';' ).Select( pair => pair.Split( ',' ).Select( value => Int32.Parse( value, CultureInfo.InvariantCulture ) ).ToArray() ).ToArray();
}
