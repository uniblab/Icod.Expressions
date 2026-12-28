using System.Globalization;
using System.Text;
using Icod.CommandFramework.RegularExpressions;
using Icod.CommandFramework.Text;
using Icod.Expressions.Posix;
using Xunit;
using Code = Icod.CommandFramework.RegularExpressions.RegularExpressionDiagnosticCode;
using static Icod.Expressions.Tests.Conformance.PosixMatchAssertions;

namespace Icod.Expressions.Tests.Conformance;

public sealed partial class PosixCUtf8Tests {
	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public async Task LocaleDoesNotChangeByteDecoding( bool extended ) {
		var provider = Provider( extended );
		var alpha = provider.Compile( "^[[:alpha:]]$", Utf8 ).Expression!;
		var print = provider.Compile( "^[[:print:]]$", Utf8 ).Expression!;
		byte[] high = [0xe9];
		var raw = new RegularExpressionInputOptions { DecodingMode = TextDecodingMode.Bytes };
		var replace = new RegularExpressionInputOptions { InvalidEncodingPolicy = InvalidEncodingPolicy.Replace };
		var strict = new RegularExpressionInputOptions { InvalidEncodingPolicy = InvalidEncodingPolicy.Throw };
		AssertSpans( [[0, 2]], ByteSpans( alpha.Match( "é"u8.ToArray() ) ) );
		AssertSpans( [[0, 1]], ByteSpans( alpha.Match( high, raw ) ) );
		AssertSpans( [], ByteSpans( alpha.Match( "é"u8.ToArray(), raw ) ) );
		AssertSpans( [], ByteSpans( print.Match( high ) ) );
		AssertSpans( [], ByteSpans( alpha.Match( high, replace ) ) );
		var replaced = await print.MatchAsync( RegularExpressionPreparedByteInput.Prepare( high, replace ) );
		AssertSpans( [[0, 1]], ByteSpans( replaced ) );
		Assert.Equal( high, replaced.Match!.Value.ToArray() );
		var error = Assert.Throws<DecoderFallbackException>( () => alpha.Match( high, strict ) );
		Assert.Equal( 0, error.Index );
		Assert.Equal( high, error.BytesUnknown );
		var prepared = RegularExpressionPreparedByteInput.Prepare( high, raw );
		AssertSpans( [[0, 1]], ByteSpans( await alpha.MatchAsync( prepared ) ) );
		var original = provider.Compile( "^[[:alpha:]]$" ).Expression!;
		AssertSpans( [], ByteSpans( original.Match( prepared ) ) );
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public async Task PrefixRetriesAndPreparedInputsUseTheSelectedLocale( bool extended ) {
		var provider = Provider( extended );
		const string input = "😀k1Ké";
		foreach ( var pattern in new[] { "ké", "k[[:alpha:]]" } ) {
			var compiled = provider.Compile( pattern, Folded ).Expression!;
			AssertSpans( [[4, 6]], TextSpans( compiled.Match( input ) ) );
			var prepared = Assert.IsAssignableFrom<IPreparedCompiledRegularExpression>( compiled );
			AssertSpans( [[4, 6]], TextSpans( prepared.MatchPrepared( PreparedRegexInput.Prepare( input ), new RegularExpressionMatchOptions() ) ) );
			var bytes = RegularExpressionPreparedByteInput.Prepare( Encoding.UTF8.GetBytes( input ) );
			AssertSpans( [[6, 11]], ByteSpans( await compiled.MatchAsync( bytes ) ) );
			AssertSpans( [], ByteSpans( compiled.Match( bytes, new() { StartByteOffset = 4, RequireMatchAtStart = true } ) ) );
			AssertSpans( [[6, 11]], ByteSpans( compiled.Match( bytes, new() { StartByteOffset = 6, RequireMatchAtStart = true } ) ) );
			var bounded = provider.Compile( pattern, Folded with { MaximumMatchStates = 1000 } ).Expression!;
			AssertSpans( [[6, 11]], ByteSpans( bounded.Match( bytes ) ) );
			var limited = provider.Compile( pattern, Folded with { MaximumMatchStates = 1 } ).Expression!;
			Assert.Equal( Code.MatchResourceLimitExceeded, limited.Match( input ).Diagnostic?.Code );
			Assert.Throws<OperationCanceledException>( () => compiled.Match( input, cancellationToken: new CancellationToken( true ) ) );
		}
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public void RangesCloseOverMembersAndRetainNewlineRules( bool extended ) {
		var provider = Provider( extended );
		var options = Folded with { NewLineSensitive = true };
		var letters = provider.Compile( "^[A-z]$", options ).Expression!;
		var outside = provider.Compile( "[^A-z]", options ).Expression!;
		foreach ( var value in new[] { "_", "K", "ſ", "İ", "ı" } ) {
			AssertSpans( [[0, 1]], TextSpans( letters.Match( value ) ) );
			AssertSpans( [], TextSpans( outside.Match( value ) ) );
		}
		AssertSpans( [[0, 1]], TextSpans( outside.Match( "é" ) ) );
		AssertSpans( [], TextSpans( outside.Match( "\n" ) ) );
		AssertSpans( [[2, 3]], TextSpans( letters.Match( "é\nK\né" ) ) );
		var symbols = provider.Compile( "[[.À.]-[.Ö.]]", options ).Expression!;
		AssertSpans( [[0, 1]], TextSpans( symbols.Match( "é" ) ) );
		AssertSpans( [], TextSpans( symbols.Match( "e" ) ) );
	}

	[Theory]
	[InlineData( "😀[ê-é]", Code.InvalidRange, 2 )]
	[InlineData( "😀[é-É]", Code.InvalidRange, 2 )]
	[InlineData( "😀[[.ch.]]", Code.UnsupportedCollatingElement, 3 )]
	[InlineData( "😀[[=e\u0301=]]", Code.UnsupportedCollatingElement, 3 )]
	[InlineData( "😀[[:unknown:]]", Code.InvalidCharacterClass, 3 )]
	[InlineData( "😀[[:Alpha:]]", Code.InvalidCharacterClass, 3 )]
	[InlineData( "😀\0", Code.UnsupportedSyntax, 2 )]
	public void InvalidPatternsKeepOriginalPositions( string pattern, Code code, int index ) {
		foreach ( var extended in new[] { false, true } ) {
			var result = Provider( extended ).Compile( pattern, Folded );
			Assert.False( result.IsSuccess );
			Assert.Equal( code, result.Diagnostic?.Code );
			Assert.Equal( index, result.Diagnostic?.PatternIndex );
		}
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public async Task LocaleIsIndependentOfCultureAndConcurrentCallers( bool extended ) {
		var provider = Provider( extended );
		const string pattern = "^i[[:alpha:]]$";
		var fixedC = provider.Compile( pattern, Folded with { Locale = Locale.C } ).Expression!;
		var utf8 = provider.Compile( pattern, Folded ).Expression!;
		var input = RegularExpressionPreparedByteInput.Prepare( "İé"u8.ToArray() );
		await Task.WhenAll( new[] { "en-US", "tr-TR", "de-DE" }.Select( culture => Task.Run( async () => {
			var previous = CultureInfo.CurrentCulture;
			try {
				CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo( culture );
				for ( var i = 0; i < 20; i++ ) {
					AssertSpans( [], ByteSpans( await fixedC.MatchAsync( input ) ) );
					AssertSpans( [[0, 4]], ByteSpans( await utf8.MatchAsync( input ) ) );
					Assert.False( provider.Compile( pattern ).Expression!.Match( "İé" ).IsMatch );
					Assert.True( provider.Compile( pattern, Folded ).Expression!.Match( "İé" ).IsMatch );
				}
			} finally {
				CultureInfo.CurrentCulture = previous;
			}
		} ) ) );
	}

	[Fact]
	public void EreMinimalAndBreCaptureRulesAreUnchanged() {
		var minimal = Folded with { Minimal = true };
		var shortest = Ere.Provider.Default.Compile( "([[:alpha:]]+)", minimal ).Expression!;
		var longest = Ere.Provider.Default.Compile( "([[:alpha:]]+?)", minimal ).Expression!;
		AssertSpans( [[0, 1], [0, 1]], TextSpans( shortest.Match( "é𐐨" ) ) );
		AssertSpans( [[0, 3], [0, 3]], TextSpans( longest.Match( "é𐐨" ) ) );
		var basic = Bre.Provider.Default.Compile( @"\([[:alpha:]]*\)\1", minimal ).Expression!;
		AssertSpans( [[0, 4], [0, 2]], TextSpans( basic.Match( "éσÉς" ) ) );
	}
}
