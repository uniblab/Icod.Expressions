using System.Text;
using Icod.CommandFramework.RegularExpressions;
using Icod.CommandFramework.Text;
using Icod.Expressions.Gnu;
using Icod.Expressions.Locales;
using Xunit;
using static Icod.Expressions.Tests.Conformance.PosixMatchAssertions;
using static Icod.Expressions.Tests.Regression.SearchAssertions;

namespace Icod.Expressions.Tests.Regression;

public sealed class LeadingBracketSearchTests {
	[Theory]
	[MemberData( nameof( Syntaxes ), MemberType = typeof( SearchAssertions ) )]
	public void MissingFirstMemberAvoidsRetryAllocationsAcrossInputs( string syntax, bool bare ) {
		var expression = Compile( syntax, bare ? "([0-9][0-9]*)" : @"\([0-9][0-9]*\)" );
		AssertCheapAcrossInputs( expression, new string( 'x', 512 ) );
	}

	[Theory]
	[MemberData( nameof( Syntaxes ), MemberType = typeof( SearchAssertions ) )]
	public async Task LaterCandidatesRetainOffsetsAndCaptures( string syntax, bool bare ) {
		var expression = Compile( syntax, bare ? "([ab])([0-9])" : @"\([ab]\)\([0-9]\)" );
		const string text = "xaab2xa3";
		await AssertSurfaces( expression, text, [[3, 5], [3, 4], [4, 5]] );
		await AssertSurfaces( expression, text, [[6, 8], [6, 7], [7, 8]], 4 );
		await AssertSurfaces( expression, text, [], 2, true );
		await AssertSurfaces( expression, text, [[3, 5], [3, 4], [4, 5]], 3, true );
	}

	[Theory]
	[InlineData( "ERE", "[[:digit:]]+" )]
	[InlineData( "ERE", "([0-9]+){2,3}" )]
	[InlineData( "ERE", "(([0-9][ab])+)+" )]
	[InlineData( "ERE", "[^x]" )]
	[InlineData( "ERE", "[a-w0-9]" )]
	[InlineData( "BRE", @"[[:digit:]]\{2,4\}" )]
	[InlineData( "PosixExtended", "([0-9]+)+" )]
	[InlineData( "PosixBasic", @"\([0-9]\)\{1,\}" )]
	public void RequiredFirstBracketCanBeRepeatedOrNested( string syntax, string pattern ) {
		var input = RegularExpressionPreparedStringInput.Prepare( new string( 'x', 1024 ) );
		var expression = Compile( syntax, pattern );
		AssertCheapMiss( () => expression.Match( input ) is { IsSuccess: true, IsMatch: false }, 4096 );
	}

	[Fact]
	public void LateDigitRunAllocatesOnlyForTheWinningAttempt() {
		var expression = Compile( "ERE", "[[:digit:]]+" );
		var input = RegularExpressionPreparedStringInput.Prepare( String.Concat( new string( 'x', 8192 ), "123" ) );
		bool Found() => expression.Match( input ).Match is { Index: 8192, Length: 3 };
		Assert.True( Found() );
		var before = GC.GetAllocatedBytesForCurrentThread();
		var found = Found();
		var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
		Assert.True( found );
		Assert.True( allocated < 16 * 1024, $"The late match allocated {allocated} bytes." );
	}

	[Theory]
	[InlineData( "ERE", "[0-9]*", "xyz" )]
	[InlineData( "ERE", "[0-9]?", "" )]
	[InlineData( "ERE", "[0-9]{0,2}x", "x1x" )]
	[InlineData( "ERE", "([0-9]+)?x", "x12x" )]
	[InlineData( "ERE", "([a]?)+b", "babb" )]
	[InlineData( "ERE", "[a]x|b", "bbax" )]
	[InlineData( "ERE", "([a]|b)+c", "bbac" )]
	[InlineData( "ERE", "([ab]+?)([ab]+)", "xbaba" )]
	[InlineData( "ERE", "([0-9]{1,2})+END$", "x12x34END" )]
	[InlineData( "ERE", "([ab])c", "abbc" )]
	[InlineData( "BRE", @"[0-9]\{0,1\}x", "xx" )]
	[InlineData( "BRE", @"\([ab]\)\1", "xabbaa" )]
	[InlineData( "PosixBasic", @"\([ab]\)\+\1", "xabbaa" )]
	[InlineData( "PosixExtended", @"([ab]){1,3}\1X", "xaaabbbX" )]
	[InlineData( "Grep", "[a]\nb", "ba" )]
	[InlineData( "Egrep", "[a]\nb", "ba" )]
	public void SearchAgreesWithUnfilteredAttemptsAtEveryStart( string syntax, string pattern, string input ) {
		var expression = Compile( syntax, pattern );
		var reference = Compile( syntax, pattern, 1_000_000 );
		Assert.True( reference.Match( input ).IsMatch );
		for ( var start = 0; start <= input.Length; start++ ) {
			var options = new RegularExpressionMatchOptions { StartIndex = start };
			AssertSpans( TextSpans( reference.Match( input, options ) ), TextSpans( expression.Match( input, options ) ) );
		}
	}

	[Fact]
	public async Task FoldedBracketsPreserveScalarAndSourceOffsets() {
		var strict = Ere.Provider.Default.Compile( "([a-z])", new() { LocaleProfile = Profiles.CUtf8, IgnoreCase = true } ).Expression!;
		AssertSpans( [[3, 4], [3, 4]], TextSpans( strict.Match( "!😀K" ) ) );
		AssertSpans( [[5, 8], [5, 8]], ByteSpans( strict.Match( "!😀K"u8.ToArray() ) ) );
		var options = GnuRegexProfiles.PosixExtended with { IgnoreCase = true };
		var gnu = GnuRegularExpressionProvider.ForLocale( Profiles.CUtf8 ).Compile( "([i])", options ).Expression!;
		var prepared = RegularExpressionPreparedByteInput.Prepare( "!😀ı"u8.ToArray() );
		AssertSpans( [[3, 4], [3, 4]], TextSpans( await gnu.MatchAsync( "!😀ı" ) ) );
		AssertSpans( [[5, 7], [5, 7]], ByteSpans( await gnu.MatchAsync( prepared ) ) );
	}

	[Fact]
	public async Task LocaleElementsCanConsumeMoreThanOneScalar() {
		var strict = Ere.Provider.Default.Compile( "[[.ch.]]", new() { LocaleProfile = Profiles.CsCzUtf8 } ).Expression!;
		var gnu = GnuRegularExpressionProvider.ForLocale( Profiles.CsCzUtf8 ).Compile( "[[.ch.]]" ).Expression!;
		await AssertSurfaces( strict, "xxch", [[2, 4]] );
		await AssertSurfaces( gnu, "xxch", [[2, 4]] );
	}

	[Fact]
	public void NegationRespectsLinePolicyAndOpaqueBytes() {
		var strict = Ere.Provider.Default.Compile( "[^x]", new() { NewLineSensitive = true } ).Expression!;
		AssertSpans( [[2, 3]], TextSpans( strict.Match( "x\ny" ) ) );
		AssertSpans( [], TextSpans( strict.Match( "\nx" ) ) );
		var options = GnuRegexProfiles.PosixExtended with { NegatedBracketExcludesNewline = true, LineSeparator = new Rune( 0x1f600 ) };
		var provider = GnuRegularExpressionProvider.Default;
		AssertSpans( [[3, 4]], TextSpans( provider.Compile( "[^x]", options ).Expression!.Match( "x😀y" ) ) );
		var negated = provider.Compile( "[^x]", options with { LineSeparator = new Rune( 0xf00ff ) } ).Expression!;
		AssertSpans( [], TextSpans( negated.Match( "x\U000f00ff" ) ) );
		byte[] malformed = [120, 255];
		AssertSpans( [[1, 2]], ByteSpans( negated.Match( malformed ) ) );
		AssertSpans( [], ByteSpans( Compile( "ERE", "[\U000f00ff]" ).Match( malformed ) ) );
		AssertSpans( [[1, 2]], ByteSpans( Compile( "ERE", "[ÿ]" ).Match( malformed, new() { DecodingMode = TextDecodingMode.Bytes } ) ) );
		AssertSpans( [[1, 2]], ByteSpans( Compile( "ERE", "[\ufffd]" ).Match( malformed, new() { InvalidEncodingPolicy = InvalidEncodingPolicy.Replace } ) ) );
	}

	[Fact]
	public async Task ValidationAndCancellationPrecedeScanning() {
		var expression = Compile( "ERE", "[0-9]" );
		Assert.Equal( RegularExpressionDiagnosticCode.InvalidStartIndex, expression.Match( "😀", new() { StartIndex = 1 } ).Diagnostic?.Code );
		var bytes = RegularExpressionPreparedByteInput.Prepare( "😀"u8.ToArray() );
		Assert.Equal( RegularExpressionDiagnosticCode.InvalidStartByteOffset,
			expression.Match( bytes, new RegularExpressionByteMatchOptions { StartByteOffset = 2 } ).Diagnostic?.Code );
		Assert.Throws<DecoderFallbackException>( () => expression.Match( new byte[] { 255 },
			new() { InvalidEncodingPolicy = InvalidEncodingPolicy.Throw } ) );
		using var source = new CancellationTokenSource();
		source.Cancel();
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => {
			await expression.MatchAsync( bytes, cancellationToken: source.Token );
		} );
		AssertSpans( [[1, 2]], TextSpans( expression.Match( "x7" ) ) );
	}

	[Theory]
	[InlineData( "BRE", "[0-9]" )]
	[InlineData( "ERE", "[0-9]+" )]
	[InlineData( "PosixBasic", @"\([0-9]\)[a]" )]
	[InlineData( "PosixExtended", "([0-9])[a]" )]
	public void BoundedSearchRetainsWorkAccounting( string syntax, string pattern ) {
		var expression = Compile( syntax, pattern, 2 );
		const string text = "xxxx1x2a";
		Assert.Equal( RegularExpressionDiagnosticCode.MatchResourceLimitExceeded, expression.Match( text ).Diagnostic?.Code );
		var prepared = RegularExpressionPreparedStringInput.Prepare( text );
		Assert.Equal( RegularExpressionDiagnosticCode.MatchResourceLimitExceeded, expression.Match( prepared ).Diagnostic?.Code );
	}

	[Fact]
	public void CustomProvidersSeeEachComparisonOnlyOnce() {
		var classes = new CountingProvider();
		var expression = new GnuRegularExpressionProvider( classes ).Compile( "[a]" ).Expression!;
		var before = classes.Comparisons;
		AssertSpans( [[2, 3]], TextSpans( expression.Match( "xxa" ) ) );
		Assert.Equal( 3, classes.Comparisons - before );
	}

	private sealed class CountingProvider : IRegularExpressionCharacterClassProvider {
		private static readonly IRegularExpressionCharacterClassProvider Inner = PosixCLocaleRegularExpressionCharacterClassProvider.Instance;
		internal int Comparisons { get; private set; }

		public bool AreCharactersEqual( Rune left, Rune right, bool ignoreCase ) {
			Comparisons++;
			return Inner.AreCharactersEqual( left, right, ignoreCase );
		}
		public bool IsSupportedClass( string name ) => Inner.IsSupportedClass( name );
		public bool IsWordCharacter( Rune value ) => Inner.IsWordCharacter( value );
		public int Compare( Rune left, Rune right, bool ignoreCase ) => Inner.Compare( left, right, ignoreCase );
		public bool IsCharacterClass( Rune value, string name, bool ignoreCase ) => Inner.IsCharacterClass( value, name, ignoreCase );
		public bool AreCollatingElementsEquivalent( Rune left, Rune right, bool ignoreCase ) =>
			Inner.AreCollatingElementsEquivalent( left, right, ignoreCase );
	}
}
