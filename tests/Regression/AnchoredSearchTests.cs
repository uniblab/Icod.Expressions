using System.Text;
using Icod.CommandFramework.RegularExpressions;
using Icod.CommandFramework.Text;
using Icod.Expressions.Conformance;
using Icod.Expressions.Gnu;
using Icod.Expressions.Locales;
using Xunit;
using static Icod.Expressions.Tests.Conformance.PosixMatchAssertions;
using static Icod.Expressions.Tests.Regression.SearchAssertions;

namespace Icod.Expressions.Tests.Regression;

public sealed class AnchoredSearchTests {
	public static IEnumerable<object[]> Syntaxes() {
		yield return ["BRE", false];
		yield return ["ERE", true];
		foreach ( var profile in CByteDomainCases.Profiles ) { yield return [profile.Name, profile.BareGroups]; }
	}

	[Theory]
	[MemberData( nameof( Syntaxes ) )]
	public void FailedLeadingAnchorStopsAfterTheOnlyPossibleStart( string syntax, bool bare ) {
		var expression = Compile( syntax, bare ? "(^[0-9][0-9]*$)" : @"\(^[0-9][0-9]*$\)" );
		AssertCheapAcrossInputs( expression, new string( 'x', 512 ) );
	}

	[Theory]
	[MemberData( nameof( Syntaxes ) )]
	public async Task MisplacedSuffixRejectsEarlierOccurrencesAndPreservesCapturesOnHit( string syntax, bool bare ) {
		var expression = Compile( syntax, bare ? ".*(ER)(ROR)$" : @".*\(ER\)\(ROR\)$" );
		AssertCheapAcrossInputs( expression, String.Concat( "ERROR", new string( 'x', 64 ) ) );
		await AssertSurfaces( expression, "ERRORxERROR", [[0, 11], [6, 8], [8, 11]] );
		await AssertSurfaces( expression, "ERRORxERROR", [[2, 11], [6, 8], [8, 11]], 2 );
		await AssertSurfaces( expression, "ERRORxERROR", [[6, 11], [6, 8], [8, 11]], 6, true );
		await AssertSurfaces( expression, "ERRORxERROR", [], 7 );
	}

	private static void AssertCheapAcrossInputs( ICompiledRegularExpression expression, string text ) {
		var prepared = RegularExpressionPreparedStringInput.Prepare( text );
		var bytes = Encoding.UTF8.GetBytes( text );
		AssertCheapMiss( () => expression.Match( text ) is { IsSuccess: true, IsMatch: false }, 64 * 1024 );
		AssertCheapMiss( () => expression.Match( prepared ) is { IsSuccess: true, IsMatch: false }, 8192 );
		foreach ( var mode in new[] { TextDecodingMode.Bytes, TextDecodingMode.Utf8 } ) {
			var options = new RegularExpressionInputOptions { DecodingMode = mode };
			var owned = RegularExpressionPreparedByteInput.Prepare( bytes, options );
			AssertCheapMiss( () => expression.Match( bytes, options ) is { IsSuccess: true, IsMatch: false }, 64 * 1024 );
			AssertCheapMiss( () => expression.Match( owned ) is { IsSuccess: true, IsMatch: false }, 8192 );
		}
	}

	[Theory]
	[InlineData( "^[[:digit:]]+$" )]
	[InlineData( "^.*ERROR" )]
	[InlineData( ".*ERROR$" )]
	[InlineData( "(.*ERROR$)" )]
	[InlineData( "ERROR$" )]
	[InlineData( ".*ERROR.*R$" )]
	public void RejectsImpossibleSearchesBeforeBuildingStateHistories( string pattern ) {
		var text = pattern == "^.*ERROR" ? new string( 'x', 512 ) : String.Concat( Enumerable.Repeat( "ERRORx", 32 ) );
		var input = RegularExpressionPreparedStringInput.Prepare( text );
		var expression = Compile( "ERE", pattern );
		AssertCheapMiss( () => expression.Match( input ) is { IsSuccess: true, IsMatch: false }, 8192 );
	}

	[Fact]
	public async Task CompleteLiteralSuffixTriesOnlyItsFinalPosition() {
		var expression = Compile( "ERE", "(ERROR)$" );
		var repeated = String.Concat( Enumerable.Repeat( "ERROR", 128 ) );
		var prepared = RegularExpressionPreparedStringInput.Prepare( repeated );
		var start = repeated.Length - 5;
		bool FoundLast() => expression.Match( prepared ).Match is { Length: 5 } hit && hit.Index == start;
		Assert.True( FoundLast() );
		var before = GC.GetAllocatedBytesForCurrentThread();
		var found = FoundLast();
		var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
		Assert.True( found );
		Assert.True( allocated < 16 * 1024, $"The final literal match allocated {allocated} bytes." );
		await AssertSurfaces( expression, "ERRORERROR", [[5, 10], [5, 10]] );
		await AssertSurfaces( expression, "ERRORERROR", [], 0, true );
		await AssertSurfaces( expression, "ERRORERROR", [[5, 10], [5, 10]], 5, true );
		await AssertSurfaces( Compile( "ERE", "^ERROR$" ), "xERROR", [] );
		await AssertSurfaces( Compile( "ERE", "($)" ), "ok", [[2, 2], [2, 2]] );
		await AssertSurfaces( Compile( "ERE", "^$" ), "", [[0, 0]] );
	}

	[Fact]
	public void ShortSuffixKeepsLongerRequiredRun() {
		var expression = Compile( "ERE", ".*MISSING.*R$" );
		var input = RegularExpressionPreparedStringInput.Prepare( new string( 'R', 128 ) );
		AssertCheapMiss( () => expression.Match( input ) is { IsSuccess: true, IsMatch: false }, 4096 );
	}

	[Theory]
	[InlineData( "ERE", "^a|ok", "xok" )]
	[InlineData( "ERE", "ok|.*ERROR$", "xok!" )]
	[InlineData( "ERE", "(^a)?ok", "xok" )]
	[InlineData( "ERE", "ok(ERROR$)?", "xok!" )]
	[InlineData( "ERE", "(x|y)(ab)+Z$", "xyababZ" )]
	[InlineData( "ERE", "(.*?)a(bc$)", "abcabc" )]
	[InlineData( "ERE", @"\^ok\$", "x^ok$z" )]
	[InlineData( "BRE", "a^b$c", "xa^b$c!" )]
	[InlineData( "BRE", @".*\(a\)\1Z$", "baaaZ" )]
	[InlineData( "Grep", "^a\nok$", "xok" )]
	[InlineData( "Egrep", "ok\n.*ERROR$", "xok!" )]
	[InlineData( "PosixExtended", @"(a*b*){2,}\1X$", "babababaX" )]
	public void OptionalPathsAndCapturesAgreeWithUnfilteredSearch( string syntax, string pattern, string input ) {
		var expression = Compile( syntax, pattern );
		var reference = Compile( syntax, pattern, 1_000_000 );
		Assert.True( reference.Match( input ).IsMatch );
		for ( var i = 0; i <= input.Length; i++ ) {
			var options = new RegularExpressionMatchOptions { StartIndex = i };
			AssertSpans( TextSpans( reference.Match( input, options ) ), TextSpans( expression.Match( input, options ) ) );
		}
	}

	[Fact]
	public void LineBoundariesRespectExecutionFlagsAndCustomSeparators() {
		var flags = new RegularExpressionMatchOptions { NotBeginningOfLine = true, NotEndOfLine = true };
		var lines = Ere.Provider.Default.Compile( "^a.*Z$", new() { NewLineSensitive = true } ).Expression!;
		AssertSpans( [[3, 6]], TextSpans( lines.Match( "aZ\na1Z\naZ", flags ) ) );
		var options = GnuRegexProfiles.PosixExtended with { NewlineAnchors = true, LineSeparator = new Rune( 0x1f600 ) };
		var gnu = GnuRegularExpressionProvider.Default.Compile( "^aZ$", options ).Expression!;
		AssertSpans( [[3, 5]], TextSpans( gnu.Match( "x😀aZ😀x", flags ) ) );
		var whole = GnuRegularExpressionProvider.Default.Compile( @"\`a.*Z\'", options ).Expression!;
		AssertSpans( [[0, 4]], TextSpans( whole.Match( "a😀Z", flags ) ) );
		AssertSpans( [], TextSpans( whole.Match( "x😀aZ", flags ) ) );
		AssertSpans( [], TextSpans( whole.Match( "aZ😀x", flags ) ) );
		AssertCheapAcrossInputs( whole, String.Concat( "aZ", new string( 'x', 64 ) ) );
	}

	[Fact]
	public async Task FoldedSuffixUsesDecodedUnitsAndOriginalCaptureOffsets() {
		var options = GnuRegexProfiles.PosixExtended with { IgnoreCase = true };
		var gnu = GnuRegularExpressionProvider.ForLocale( Profiles.TrTrUtf8 ).Compile( ".*(ıx)$", options ).Expression!;
		const string text = "😀IıX";
		var bytes = RegularExpressionPreparedByteInput.Prepare( Encoding.UTF8.GetBytes( text ) );
		AssertSpans( [[2, 5], [3, 5]], TextSpans( await gnu.MatchAsync( text, new() { StartIndex = 2 } ) ) );
		AssertSpans( [[4, 8], [5, 8]], ByteSpans( await gnu.MatchAsync( bytes, new() { StartByteOffset = 4 } ) ) );
		var strict = Ere.Provider.Default.Compile( ".*(😀k)$", new() { LocaleProfile = Profiles.CUtf8, IgnoreCase = true } ).Expression!;
		AssertSpans( [[0, 4], [1, 4]], TextSpans( strict.Match( "a😀K" ) ) );
		AssertSpans( [[0, 8], [1, 8]], ByteSpans( strict.Match( "a😀K"u8.ToArray() ) ) );
	}

	[Fact]
	public void ValidationAndOpaqueByteHandlingPrecedeRejection() {
		var expression = Compile( "ERE", "^.*\U000f00ff$" );
		byte[] malformed = [97, 255];
		AssertSpans( [], ByteSpans( expression.Match( malformed ) ) );
		AssertSpans( [[0, 5]], ByteSpans( expression.Match( "a\U000f00ff"u8.ToArray() ) ) );
		AssertSpans( [[0, 2]], ByteSpans( Compile( "ERE", ".*ÿ$" ).Match( malformed, new() { DecodingMode = TextDecodingMode.Bytes } ) ) );
		AssertSpans( [[0, 2]], ByteSpans( Compile( "ERE", ".*\ufffd$" ).Match( malformed, new() { InvalidEncodingPolicy = InvalidEncodingPolicy.Replace } ) ) );
		Assert.Equal( RegularExpressionDiagnosticCode.InvalidStartIndex, expression.Match( "😀", new() { StartIndex = 1 } ).Diagnostic?.Code );
		Assert.Equal( RegularExpressionDiagnosticCode.InvalidStartByteOffset,
			expression.Match( "😀"u8.ToArray(), matchOptions: new() { StartByteOffset = 1 } ).Diagnostic?.Code );
		var error = Assert.Throws<DecoderFallbackException>( () => expression.Match( malformed,
			new() { InvalidEncodingPolicy = InvalidEncodingPolicy.Throw }, new() { StartByteOffset = 3 } ) );
		Assert.Equal( 1, error.Index );
	}

	[Fact]
	public async Task SuffixHitStillRequiresTheBodyAndRespectsExactStartAndCancellation() {
		var expression = Compile( "ERE", "a(.*)Z$" );
		await AssertSurfaces( expression, "xbZ", [] );
		await AssertSurfaces( expression, "xabZ", [[1, 4], [2, 3]] );
		await AssertSurfaces( expression, "xabZ", [], 0, true );
		AssertSpans( [], TextSpans( expression.Match( "xabZ", new() { NotEndOfLine = true } ) ) );
		var input = RegularExpressionPreparedStringInput.Prepare( "aZ!" );
		using var source = new CancellationTokenSource();
		source.Cancel();
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => {
			await expression.MatchAsync( input, cancellationToken: source.Token );
		} );
		AssertSpans( [[0, 2], [1, 1]], TextSpans( expression.Match( "aZ" ) ) );
	}

	[Theory]
	[InlineData( "BRE", "^[0-9]", "xxxx" )]
	[InlineData( "ERE", "^[0-9]", "xxxx" )]
	[InlineData( "BRE", ".*ERROR$", "ERRORx" )]
	[InlineData( "ERE", ".*ERROR$", "ERRORx" )]
	[InlineData( "PosixBasic", ".*ERROR$", "ERRORx" )]
	[InlineData( "PosixExtended", ".*ERROR$", "ERRORx" )]
	public void BoundedSearchStillChargesEveryAttemptAndTransition( string syntax, string pattern, string text ) {
		var expression = Compile( syntax, pattern, 2 );
		Assert.Equal( RegularExpressionDiagnosticCode.MatchResourceLimitExceeded, expression.Match( text ).Diagnostic?.Code );
		var prepared = RegularExpressionPreparedByteInput.Prepare( Encoding.UTF8.GetBytes( text ) );
		Assert.Equal( RegularExpressionDiagnosticCode.MatchResourceLimitExceeded, expression.Match( prepared ).Diagnostic?.Code );
	}
}
