using System.Text;
using Icod.CommandFramework.RegularExpressions;
using Icod.CommandFramework.Text;
using Icod.Expressions.Gnu;
using Icod.Expressions.Gnu.Conformance;
using Icod.Expressions.Locales;
using Icod.Expressions.Tests.Gnu;
using Xunit;
using static Icod.Expressions.Tests.Conformance.PosixMatchAssertions;

namespace Icod.Expressions.Tests.Regression;

public sealed class RequiredLiteralSearchTests {
	public static IEnumerable<object[]> Syntaxes() {
		yield return ["BRE"];
		yield return ["ERE"];
		foreach ( var row in GnuCanonicalProfileTests.ProfileNames() ) { yield return row; }
	}

	private static ICompiledRegularExpression Compile( string syntax, string pattern, int limit = int.MaxValue ) {
		var result = syntax switch {
			"BRE" => Bre.Provider.Default.Compile( pattern, new() { MaximumMatchStates = limit } ),
			"ERE" => Ere.Provider.Default.Compile( pattern, new() { MaximumMatchStates = limit } ),
			_ => GnuRegularExpressionProvider.Default.Compile( pattern,
				GnuProfileCaptureCases.Profile( syntax ) with { MaximumMatchStates = limit } )
		};
		Assert.True( result.IsSuccess, result.Diagnostic?.Message );
		return result.Expression!;
	}

	// Inputs, preparation and JIT warmup are outside the measured search. Allow
	// generous room for decoding, but no state frontier for every candidate start.
	private static void AssertCheapMiss( Func<bool> missed, long allowance ) {
		Assert.True( missed() );
		var before = GC.GetAllocatedBytesForCurrentThread();
		var success = missed();
		var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
		Assert.True( success );
		Assert.True( allocated <= allowance, $"The failed search allocated {allocated} bytes." );
	}

	[Theory]
	[MemberData( nameof( Syntaxes ) )]
	public void AbsentRunAvoidsRetryAllocationsOnEverySurface( string syntax ) {
		var expression = Compile( syntax, ".*ERROR" );
		var text = String.Concat( Enumerable.Repeat( "ERROX", 100 ) );
		var bytes = Encoding.UTF8.GetBytes( text );
		var raw = new RegularExpressionInputOptions { DecodingMode = TextDecodingMode.Bytes };
		var prepared = RegularExpressionPreparedByteInput.Prepare( bytes );
		var preparedText = RegularExpressionPreparedStringInput.Prepare( text );
		AssertCheapMiss( () => expression.Match( text ) is { IsSuccess: true, IsMatch: false }, 64 * 1024 );
		AssertCheapMiss( () => expression.Match( preparedText ) is { IsSuccess: true, IsMatch: false }, 4096 );
		AssertCheapMiss( () => expression.Match( bytes ) is { IsSuccess: true, IsMatch: false }, 64 * 1024 );
		AssertCheapMiss( () => expression.Match( bytes, raw ) is { IsSuccess: true, IsMatch: false }, 64 * 1024 );
		AssertCheapMiss( () => expression.Match( prepared ) is { IsSuccess: true, IsMatch: false }, 4096 );
	}

	[Theory]
	[MemberData( nameof( Syntaxes ) )]
	public void FiniteBudgetsStillChargeFailedAttempts( string syntax ) {
		var expression = Compile( syntax, ".*ERROR", 2 );
		Assert.Equal( RegularExpressionDiagnosticCode.MatchResourceLimitExceeded, expression.Match( "xxxxx" ).Diagnostic?.Code );
		var text = RegularExpressionPreparedStringInput.Prepare( "xxxxx" );
		Assert.Equal( RegularExpressionDiagnosticCode.MatchResourceLimitExceeded, expression.Match( text ).Diagnostic?.Code );
		var prepared = RegularExpressionPreparedByteInput.Prepare( "xxxxx"u8.ToArray() );
		Assert.Equal( RegularExpressionDiagnosticCode.MatchResourceLimitExceeded, expression.Match( prepared ).Diagnostic?.Code );
	}

	[Theory]
	[InlineData( ".*ERROR$" )]
	[InlineData( "x.*ERROR" )]
	[InlineData( "(.*)ERROR" )]
	[InlineData( ".*?ERROR" )]
	[InlineData( "[[:alpha:]]+ERROR" )]
	[InlineData( "(x|y)*ERROR" )]
	[InlineData( ".*(ER)(ROR)" )]
	[InlineData( ".*(ERROR){1,2}" )]
	[InlineData( @".*ER\.OR" )]
	public void RequiredRunsSurviveGroupsRepetitionAndEscaping( string pattern ) {
		var expression = Compile( "ERE", pattern );
		var input = RegularExpressionPreparedStringInput.Prepare( new string( 'x', 256 ) );
		AssertCheapMiss( () => expression.Match( input ) is { IsSuccess: true, IsMatch: false }, 4096 );
	}

	[Theory]
	[MemberData( nameof( Syntaxes ) )]
	public async Task OverlappingOccurrencesPreserveTheFirstStartAndLongestMatch( string syntax ) {
		var expression = Compile( syntax, ".*aab" );
		const string subject = "!!aaabXaab?";
		await AssertSurfaces( expression, subject, [[2, 10]], 2 );
		await AssertSurfaces( expression, subject, [[2, 10]], 2, true );
		await AssertSurfaces( expression, "!!aaab!", [[2, 6]], 2 );
		await AssertSurfaces( expression, subject, [], 8 );
	}

	[Theory]
	[InlineData( "ERE", ".*ERROR|OK", "OK" )]
	[InlineData( "ERE", ".*(ERROR|OK)!", "OK!" )]
	[InlineData( "ERE", ".*(ERROR)?", "x" )]
	[InlineData( "ERE", ".*(ERROR){0,2}z", "z" )]
	[InlineData( "ERE", ".*x(abc)+y", "xabcabcy" )]
	[InlineData( "ERE", ".*x(a*)y", "xaay" )]
	[InlineData( "ERE", ".*x[ab]y", "xby" )]
	[InlineData( "ERE", ".*x(a|b)y", "xay" )]
	[InlineData( "ERE", ".*ERROR?", "ERRO" )]
	[InlineData( "ERE", "(.*?)ERROR", "xERRORxERROR" )]
	[InlineData( "BRE", @".*ERROR\{0,2\}", "ERRO" )]
	[InlineData( "BRE", @".*\(ab\)\1X", "xababX" )]
	[InlineData( "PosixBasic", @".*ERROR\|OK", "OK" )]
	[InlineData( "PosixBasic", @".*\(ERROR\)\?", "x" )]
	[InlineData( "Grep", ".*ERROR\nOK", "OK" )]
	[InlineData( "PosixExtended", @".*(a){1,2}\1X", "xxaaaX" )]
	public void UnboundedSearchAgreesWithUnfilteredSearchAtEveryStart( string syntax, string pattern, string input ) {
		var expression = Compile( syntax, pattern );
		var reference = Compile( syntax, pattern, 1_000_000 );
		Assert.True( reference.Match( input ).IsMatch );
		for ( var i = 0; i <= input.Length; i++ ) {
			var options = new RegularExpressionMatchOptions { StartIndex = i };
			var expected = TextSpans( reference.Match( input, options ) );
			AssertSpans( expected, TextSpans( expression.Match( input, options ) ) );
		}
	}

	[Fact]
	public async Task LiteralHitCannotOverrideGnuIntervalSelection() {
		// The literal X is present in both cases. The leading repetition
		// changes which GNU register assignments can complete the match.
		const string input = "babababaX";
		await AssertSurfaces( Compile( "PosixExtended", @"(a*b*){2,}\1X" ), input, [[0, 9], [3, 5]] );
		await AssertSurfaces( Compile( "PosixExtended", @".*(a*b*){2,}\1X" ), input, [] );
	}

	[Fact]
	public async Task FoldedOverlapKeepsOriginalCapturesAndByteWidths() {
		// The fallback from the first two pattern positions must retain one
		// scalar when their spellings differ but their folded values agree.
		var strict = Ere.Provider.Default.Compile( ".*(kKx)", new() { LocaleProfile = Profiles.CUtf8, IgnoreCase = true } ).Expression!;
		var gnu = GnuRegularExpressionProvider.ForLocale( Profiles.CUtf8 );
		var options = GnuRegexProfiles.PosixExtended with { IgnoreCase = true };
		var directed = gnu.Compile( ".*(kKx)", options ).Expression!;
		AssertSpans( [[0, 4], [1, 4]], TextSpans( strict.Match( "KKkx" ) ) );
		AssertSpans( [], TextSpans( directed.Match( "KKkx" ) ) );

		var turkish = GnuRegularExpressionProvider.ForLocale( Profiles.TrTrUtf8 ).Compile( ".*(ıIx)", options ).Expression!;
		const string input = "😀IıIx";
		var bytes = Encoding.UTF8.GetBytes( input );
		AssertSpans( [[2, 6], [3, 6]], TextSpans( await turkish.MatchAsync( input, new() { StartIndex = 2 } ) ) );
		var match = await turkish.MatchAsync( RegularExpressionPreparedByteInput.Prepare( bytes ), new() { StartByteOffset = 4 } );
		AssertSpans( [[4, 9], [5, 9]], ByteSpans( match ) );
		Assert.Equal( "ıIx"u8.ToArray(), match.Match!.Captures[0].Value.ToArray() );
	}

	[Fact]
	public void OnlyTheValidatedSearchSuffixCanSupplyTheLiteral() {
		const string pattern = ".*(😀ERROR)";
		var text = String.Concat( "😀ERROR", new string( 'x', 512 ) );
		var bytes = Encoding.UTF8.GetBytes( text );
		var prepared = RegularExpressionPreparedByteInput.Prepare( bytes );
		var expression = Compile( "ERE", pattern );
		AssertCheapMiss( () => expression.Match( text, new() { StartIndex = 2 } ) is { IsSuccess: true, IsMatch: false }, 64 * 1024 );
		AssertCheapMiss( () => expression.Match( prepared, new RegularExpressionByteMatchOptions { StartByteOffset = 4 } )
			is { IsSuccess: true, IsMatch: false }, 4096 );
		Assert.Equal( RegularExpressionDiagnosticCode.InvalidStartIndex, expression.Match( text, new() { StartIndex = 1 } ).Diagnostic?.Code );
		Assert.Equal( RegularExpressionDiagnosticCode.InvalidStartByteOffset,
			expression.Match( prepared, new RegularExpressionByteMatchOptions { StartByteOffset = 1 } ).Diagnostic?.Code );
		AssertSpans( [[0, 7], [0, 7]], TextSpans( expression.Match( text ) ) );
		AssertSpans( [[0, 9], [0, 9]], ByteSpans( expression.Match( prepared ) ) );
	}

	[Fact]
	public void OpaqueUnitsBreakRunsButRawAndReplacementUnitsRemainMatchable() {
		byte[] bytes = [(byte)'a', 0xff, (byte)'b'];
		var marker = Compile( "ERE", ".*a\U000f00ffb" );
		AssertSpans( [], ByteSpans( marker.Match( bytes ) ) );
		AssertSpans( [[0, 6]], ByteSpans( marker.Match( "a\U000f00ffb"u8.ToArray() ) ) );
		AssertSpans( [[0, 3]], ByteSpans( Compile( "ERE", ".*aÿb" ).Match( bytes, new() { DecodingMode = TextDecodingMode.Bytes } ) ) );
		var replacement = Compile( "ERE", ".*a\ufffdb" );
		AssertSpans( [[0, 3]], ByteSpans( replacement.Match( bytes, new() { InvalidEncodingPolicy = InvalidEncodingPolicy.Replace } ) ) );
		AssertSpans( [[0, 3]], TextSpans( replacement.Match( "a\ud800b" ) ) );
		var absent = Compile( "ERE", ".*ERROR" );
		var error = Assert.Throws<DecoderFallbackException>( () => absent.Match( bytes,
			new() { InvalidEncodingPolicy = InvalidEncodingPolicy.Throw }, new() { StartByteOffset = 4 } ) );
		Assert.Equal( 1, error.Index );
	}

	[Fact]
	public async Task CancellationAndPartialMatchesDoNotLeakAcrossSearches() {
		var expression = Compile( "ERE", ".*(aaab)" );
		var bytes = RegularExpressionPreparedByteInput.Prepare( "aaaabaaaa"u8.ToArray() );
		using var source = new CancellationTokenSource();
		source.Cancel();
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => {
			await expression.MatchAsync( bytes, cancellationToken: source.Token );
		} );
		await Task.WhenAll( Enumerable.Range( 0, 32 ).Select( i => Task.Run( () => {
			var offset = i % 3;
			var result = expression.Match( bytes, new RegularExpressionByteMatchOptions { StartByteOffset = offset } );
			AssertSpans( offset > 1 ? [] : [[offset, 5], [1, 5]], ByteSpans( result ) );
		} ) ) );
	}

	[Fact]
	public void IgnoredCaseAndOverlappingPrefixesStayLinearInSpace() {
		const int length = 512;
		var pattern = String.Concat( ".*", new string( 'a', 128 ), "b" );
		var options = GnuRegexProfiles.PosixExtended with { IgnoreCase = true, SuppressCaptures = true };
		var expression = GnuRegularExpressionProvider.ForLocale( Profiles.CUtf8 ).Compile( pattern, options ).Expression!;
		var bytes = RegularExpressionPreparedByteInput.Prepare( Encoding.UTF8.GetBytes( new string( 'A', length ) ) );
		// Unoptimized builds allocate on pinned table access. Allow two comparisons
		// per scalar, each projecting both operands, at this runtime's actual cost.
		var before = GC.GetAllocatedBytesForCurrentThread();
		for ( var i = 0; i < 4 * length; i++ ) { _ = Profiles.CUtf8.ToUpper( new Rune( 'A' ) ); }
		var projectionCost = GC.GetAllocatedBytesForCurrentThread() - before;
		AssertCheapMiss( () => expression.Match( bytes ) is { IsSuccess: true, IsMatch: false }, projectionCost + 4096 );
		AssertSpans( [[0, 130]], TextSpans( expression.Match( String.Concat( new string( 'A', 129 ), "B" ) ) ) );
	}

	[Fact]
	public void CustomEqualityDoesNotRequireTransitivePatternComparisons() {
		var provider = new GnuRegularExpressionProvider( new WildcardSubject() );
		var expression = provider.Compile( ".*abx" ).Expression!;
		AssertSpans( [[0, 4]], TextSpans( expression.Match( "a?bx" ) ) );
	}

	private sealed class WildcardSubject : IRegularExpressionCharacterClassProvider {
		private static readonly IRegularExpressionCharacterClassProvider Inner = PosixCLocaleRegularExpressionCharacterClassProvider.Instance;
		public bool AreCharactersEqual( Rune left, Rune right, bool ignoreCase ) => right.Value == '?' || left == right;
		public bool IsSupportedClass( string name ) => Inner.IsSupportedClass( name );
		public bool IsWordCharacter( Rune value ) => Inner.IsWordCharacter( value );
		public int Compare( Rune left, Rune right, bool ignoreCase ) => Inner.Compare( left, right, ignoreCase );
		public bool IsCharacterClass( Rune value, string name, bool ignoreCase ) => Inner.IsCharacterClass( value, name, ignoreCase );
		public bool AreCollatingElementsEquivalent( Rune left, Rune right, bool ignoreCase ) =>
			Inner.AreCollatingElementsEquivalent( left, right, ignoreCase );
	}
}
