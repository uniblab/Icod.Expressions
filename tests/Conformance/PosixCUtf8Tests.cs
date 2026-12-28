using System.Text;
using Icod.CommandFramework.RegularExpressions;
using Icod.Expressions.Conformance;
using Icod.Expressions.Posix;
using Xunit;
using static Icod.Expressions.Tests.Conformance.PosixMatchAssertions;

namespace Icod.Expressions.Tests.Conformance;

public sealed partial class PosixCUtf8Tests {
	private static readonly PosixRegularExpressionOptions Utf8 = new() { Locale = Locale.CUtf8 };
	private static readonly PosixRegularExpressionOptions Folded = Utf8 with { IgnoreCase = true };

	private static IPosixRegularExpressionProvider Provider( bool extended ) =>
		extended ? Ere.Provider.Default : Bre.Provider.Default;

	public static IEnumerable<object[]> Cases() {
		foreach ( var item in PosixCUtf8Corpus.Cases ) {
			yield return [item.Id, false];
			yield return [item.Id, true];
		}
	}

	[Theory]
	[MemberData( nameof( Cases ) )]
	public async Task NamedLocaleMatchesClassifiedCases( string id, bool extended ) {
		var item = Assert.Single( PosixCUtf8Corpus.Cases, row => row.Id == id );
		var expected = item.Matches ? NativeOutcome.Match : NativeOutcome.NoMatch;
		Assert.Equal( item.Glibc == expected, item.Difference == LocaleDifference.None );
		var result = await Provider( extended ).CompileAsync( item.Pattern, Utf8 with { IgnoreCase = item.IgnoreCase } );
		Assert.True( result.IsSuccess, result.Diagnostic?.Message );
		var expression = result.Expression!;
		var input = item.Input;
		var bytes = Encoding.UTF8.GetBytes( input );
		int[][] textSpans = item.Matches ? [[0, input.Length]] : [];
		int[][] byteSpans = item.Matches ? [[0, bytes.Length]] : [];
		AssertSpans( textSpans, TextSpans( expression.Match( input ) ) );
		AssertSpans( textSpans, TextSpans( await expression.MatchAsync( input ) ) );
		var prepared = Assert.IsAssignableFrom<IPreparedCompiledRegularExpression>( expression );
		AssertSpans( textSpans, TextSpans( prepared.MatchPrepared( PreparedRegexInput.Prepare( input ), new RegularExpressionMatchOptions() ) ) );
		AssertSpans( byteSpans, ByteSpans( expression.Match( bytes ) ) );
		AssertSpans( byteSpans, ByteSpans( await expression.MatchAsync( bytes ) ) );
		var owned = RegularExpressionPreparedByteInput.Prepare( bytes );
		AssertSpans( byteSpans, ByteSpans( expression.Match( owned ) ) );
		AssertSpans( byteSpans, ByteSpans( await expression.MatchAsync( owned ) ) );
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public async Task LocaleIsOptInForBothProviderNames( bool extended ) {
		IPosixRegularExpressionProvider legacy = extended
			? Ere.PosixEreRegularExpressionProvider.Default
			: Bre.PosixBreRegularExpressionProvider.Default;
		Assert.Equal( Locale.C, new PosixRegularExpressionOptions().Locale );
		foreach ( var provider in new[] { Provider( extended ), legacy } ) {
			const string pattern = "^[[:alpha:]]$";
			Assert.False( provider.Compile( pattern ).Expression!.Match( "é" ).IsMatch );
			var selected = await provider.CompileAsync( pattern, Utf8 );
			Assert.True( selected.Expression!.Match( "é" ).IsMatch );
			Assert.False( provider.Compile( pattern, Utf8 with { Locale = Locale.C } ).Expression!.Match( "é" ).IsMatch );
			Assert.False( provider.Compile( pattern ).Expression!.Match( "é" ).IsMatch );
		}
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public async Task UnknownLocalesFailBeforeParsingAndAfterCancellation( bool extended ) {
		var provider = Provider( extended );
		var options = Utf8 with { Locale = (Locale)99 };
		Assert.Throws<ArgumentOutOfRangeException>( "Locale", () => provider.Compile( "[", options ) );
		await Assert.ThrowsAsync<ArgumentOutOfRangeException>( "Locale", async () => await provider.CompileAsync( "[", options ) );
		Assert.Throws<OperationCanceledException>( () => provider.Compile( "x", options, new CancellationToken( true ) ) );
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public async Task CaseClosureReachesEveryMemberInBothDirections( bool extended ) {
		var provider = Provider( extended );
		foreach ( var family in new[] { "kKK", "sSſ", "Iiİı", "Σσς", "ßẞ", "Ǆǅǆ", "𐐀𐐨" } ) {
			foreach ( var first in family.EnumerateRunes() ) {
				foreach ( var pattern in new[] { $"{first}", $"[{first}]", $"[{first}-{first}]", $"[[={first}=]]", $"[[.{first}.]]" } ) {
					var exact = provider.Compile( pattern, Utf8 ).Expression!;
					var folded = provider.Compile( pattern, Folded ).Expression!;
					foreach ( var second in family.EnumerateRunes() ) {
						var input = second.ToString();
						Assert.Equal( first == second, exact.Match( input ).IsMatch );
						Assert.Equal( input, folded.Match( input ).Match?.Value );
						Assert.Equal( input, ( await folded.MatchAsync( input ) ).Match?.Value );
					}
				}
			}
		}
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public async Task CapturesKeepOriginalCoordinatesAcrossDifferentCaseWidths( bool extended ) {
		var pattern = extended ? "(k[𐐀-𐐀])k𐐀" : @"\(k[𐐀-𐐀]\)\1";
		const string input = "😀K𐐨k𐐀!";
		var bytes = Encoding.UTF8.GetBytes( input );
		var expression = Provider( extended ).Compile( pattern, Folded ).Expression!;
		var text = expression.Match( input );
		AssertSpans( [[2, 8], [2, 5]], TextSpans( text ) );
		Assert.Equal( "K𐐨", Assert.Single( text.Match!.Captures ).Value );
		var source = RegularExpressionPreparedByteInput.Prepare( bytes );
		var result = await expression.MatchAsync( source, new() { StartByteOffset = 4 } );
		AssertSpans( [[4, 16], [4, 11]], ByteSpans( result ) );
		Assert.True( result.Match!.Value.Span.SequenceEqual( "K𐐨k𐐀"u8 ) );
		Assert.True( Assert.Single( result.Match.Captures ).Value.Span.SequenceEqual( "K𐐨"u8 ) );
		Assert.Equal( RegularExpressionDiagnosticCode.InvalidStartByteOffset,
			expression.Match( source, new() { StartByteOffset = 5 } ).Diagnostic?.Code );
		var suppressed = Provider( extended ).Compile( pattern, Folded with { SuppressCaptures = true } ).Expression!;
		AssertSpans( [[4, 16]], ByteSpans( suppressed.Match( bytes ) ) );
	}
}
