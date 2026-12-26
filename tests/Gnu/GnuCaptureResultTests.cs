using System.Text;
using System.Text.Json.Nodes;
using Icod.CommandFramework.RegularExpressions;
using Icod.CommandFramework.Text;
using Icod.Expressions.Bre;
using Icod.Expressions.Ere;
using Icod.Expressions.Gnu.Conformance;
using Xunit;
using static Icod.Expressions.Tests.Conformance.PosixMatchAssertions;

namespace Icod.Expressions.Tests.Gnu;

public sealed class GnuCaptureResultTests {
	private static readonly IReadOnlyList<GnuCaptureResultCase> Corpus = GnuCaptureResultCorpus.Read( OpenCorpus() );
	public static IEnumerable<object[]> CaseIds() => Corpus.Select( item => new object[] { item.Id } );

	[Theory]
	[MemberData( nameof( CaseIds ) )]
	public async Task ProvidersMatchTheClassifiedCorpus( string id ) {
		var item = Assert.Single( Corpus, row => row.Id == id );
		var compiled = await Provider( item.Syntax ).CompileAsync( item.Pattern, new() {
			SuppressCaptures = item.SuppressCaptures, DisableGnuOperators = item.DisableGnuOperators,
			DisableBackReferences = item.DisableBackReferences, LimitedOperators = item.LimitedOperators,
			ContextIndependentAnchors = item.ContextIndependentAnchors, BackslashEscapeInBrackets = item.BackslashEscapeInBrackets,
			NewlineIsAlternation = item.NewlineIsAlternation, NewLineSensitive = item.NewLineSensitive
		} );
		if ( item.Expected is null ) {
			Assert.False( compiled.IsSuccess );
			Assert.Null( compiled.Expression );
			Assert.Equal( item.Diagnostic, compiled.Diagnostic!.Code.ToString() );
			Assert.Equal( item.PatternIndex, compiled.Diagnostic.PatternIndex );
			return;
		}
		Assert.True( compiled.IsSuccess, compiled.Diagnostic?.Message );
		Assert.Equal( item.CaptureCount, compiled.Expression!.CaptureCount );
		await AssertSurfaces( compiled.Expression!, item.Input, item.Expected );
	}

	[Fact]
	public void OptionsDefaultToReturnedCaptures() {
		Assert.False( new RegularExpressionOptions().SuppressCaptures );
		Assert.False( RegularExpressionOptions.GnuExprCompatibility.SuppressCaptures );
		Assert.False( RegularExpressionOptions.GnuExtendedCompatibility.SuppressCaptures );
		Assert.False( RegularExpressionOptions.GnuEmacsCompatibility.SuppressCaptures );
		var original = new RegularExpressionOptions();
		Assert.True( ( original with { SuppressCaptures = true } ).SuppressCaptures );
		Assert.False( original.SuppressCaptures );
	}





	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task SuppressesOnlyReturnedCaptures( string syntax ) {
		var expression = Provider( syntax ).Compile( Group( syntax, "a" ), new() { SuppressCaptures = true } ).Expression!;
		Assert.Equal( 1, expression.CaptureCount );
		await AssertSurfaces( expression, "za", [[1, 2]] );
		await AssertSurfaces( expression, "z", [] );
		var reference = Provider( syntax ).Compile( String.Concat( Group( syntax, "ab" ), @"\1" ), new() { SuppressCaptures = true } ).Expression!;
		await AssertSurfaces( reference, "abab", [[0, 4]] );
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public void WholeMatchesAgreeWithIndependentEnumeration( string syntax ) {
		var pattern = String.Concat( Group( syntax, "a" ), @"\1" );
		var expression = Provider( syntax ).Compile( pattern, new() { SuppressCaptures = true } ).Expression!;
		Assert.Equal( 1, expression.CaptureCount );
		for ( var length = 0; length <= 6; length++ ) {
			for ( var bits = 0; bits < 1 << length; bits++ ) {
				var input = new string( Enumerable.Range( 0, length ).Select( index => ( bits & ( 1 << index ) ) == 0 ? 'a' : 'b' ).ToArray() );
				var prepared = PreparedRegexInput.Prepare( input );
				for ( var start = 0; start <= length; start++ ) {
					foreach ( var atStart in new[] { false, true } ) {
						var position = input.IndexOf( "aa", start, StringComparison.Ordinal );
						int[][] expected = position < 0 || ( atStart && position != start ) ? [] : [[position, position + 2]];
						var options = new RegularExpressionMatchOptions { StartIndex = start, RequireMatchAtStart = atStart };
						AssertSpans( expected, TextSpans( expression.Match( input, options ) ) );
						AssertSpans( expected, TextSpans( Prepared( expression ).MatchPrepared( prepared, options ) ) );
					}
				}
			}
		}
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task SyntaxOptionsAndBoundaryFlagsCompose( string syntax ) {
		var provider = Provider( syntax );
		var options = new RegularExpressionOptions {
			SuppressCaptures = true, DisableGnuOperators = true, DisableBackReferences = true, LimitedOperators = true,
			NewlineIsAlternation = true, BackslashEscapeInBrackets = true, ContextIndependentAnchors = true,
			NewLineSensitive = true, LineSeparator = new Rune( ':' ), IgnoreCase = true
		};
		var pattern = String.Concat( "zz\n^^", Group( syntax, @"[\w]\s" ), @"\1", Plus( syntax ), "$$" );
		var expression = provider.Compile( pattern, options ).Expression!;
		Assert.Equal( 1, expression.CaptureCount );
		var flags = new RegularExpressionMatchOptions { NotBeginningOfLine = true, NotEndOfLine = true };
		AssertSpans( [[2, 6]], TextSpans( await expression.MatchAsync( "x:WS1+:x", flags ) ) );
		AssertSpans( [[2, 6]], ByteSpans( await expression.MatchAsync( RegularExpressionPreparedByteInput.Prepare( "x:WS1+:x"u8.ToArray() ),
			new() { NotBeginningOfLine = true, NotEndOfLine = true } ) ) );
		await AssertSurfaces( provider.Compile( pattern, options with { SuppressCaptures = false } ).Expression!, "x:WS1+:x", [[2, 6], [2, 4]] );
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task WholeMatchValuesAndCoordinatesRetainOriginalInput( string syntax ) {
		const string input = "x😀aA";
		var pattern = String.Concat( "😀", Group( syntax, "a" ), @"\1" );
		var expression = Provider( syntax ).Compile( pattern, new() { SuppressCaptures = true, IgnoreCase = true } ).Expression!;
		foreach ( var result in new[] { expression.Match( input ), await expression.MatchAsync( input ),
			Prepared( expression ).MatchPrepared( PreparedRegexInput.Prepare( input ), new RegularExpressionMatchOptions() ) } ) {
			AssertSpans( [[1, 5]], TextSpans( result ) );
			Assert.Equal( "😀aA", result.Match!.Value );
			Assert.Empty( result.Match.Captures );
		}
		var bytes = Encoding.UTF8.GetBytes( input );
		var inputOptions = new RegularExpressionInputOptions { DecodingMode = TextDecodingMode.Utf8 };
		var prepared = RegularExpressionPreparedByteInput.Prepare( bytes, inputOptions );
		foreach ( var result in new[] { expression.Match( bytes, inputOptions ), await expression.MatchAsync( bytes, inputOptions ),
			expression.Match( prepared ), await expression.MatchAsync( prepared ) } ) {
			AssertSpans( [[1, 7]], ByteSpans( result ) );
			Assert.Equal( Encoding.UTF8.GetBytes( "😀aA" ), result.Match!.Value.ToArray() );
			Assert.Empty( result.Match.Captures );
		}
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task ExactBudgetsDiagnosticsAndCancellationRemainStable( string syntax ) {
		var provider = Provider( syntax );
		var pattern = String.Concat( Group( syntax, "a*" ), @"\1" );
		var failures = 0;
		var successes = 0;
		for ( var budget = 1; budget <= 64; budget++ ) {
			var options = new RegularExpressionOptions { MaximumMatchStates = budget };
			var ordinary = provider.Compile( pattern, options ).Expression!;
			var suppressed = provider.Compile( pattern, options with { SuppressCaptures = true } ).Expression!;
			var baseline = ordinary.Match( "aaaa" );
			var actual = suppressed.Match( "aaaa" );
			Assert.Equal( baseline.IsSuccess, actual.IsSuccess );
			Assert.Equal( baseline.Diagnostic?.Code, actual.Diagnostic?.Code );
			if ( actual.IsSuccess ) {
				successes++;
				AssertSpans( [[0, 4]], TextSpans( actual ) );
				Assert.Equal( baseline.Match!.Value, actual.Match!.Value );
				await AssertSurfaces( suppressed, "aaaa", [[0, 4]] );
			} else {
				failures++;
				Assert.Equal( RegularExpressionDiagnosticCode.MatchResourceLimitExceeded, actual.Diagnostic!.Code );
				var prepared = RegularExpressionPreparedByteInput.Prepare( "aaaa"u8.ToArray() );
				Assert.Equal( baseline.Diagnostic!.Code, suppressed.Match( prepared ).Diagnostic!.Code );
			}
		}
		Assert.True( failures > 0 && successes > 0 );
		var enabled = new RegularExpressionOptions { SuppressCaptures = true };
		var invalid = provider.Compile( @"😀\1", enabled );
		Assert.Equal( RegularExpressionDiagnosticCode.InvalidBackReference, invalid.Diagnostic!.Code );
		Assert.Equal( 2, invalid.Diagnostic.PatternIndex );
		var expression = provider.Compile( pattern, enabled ).Expression!;
		using var cancellation = new CancellationTokenSource();
		cancellation.Cancel();
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => { _ = await provider.CompileAsync( pattern, enabled, cancellation.Token ); } );
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => { _ = await expression.MatchAsync( "aaaa", cancellationToken: cancellation.Token ); } );
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => { _ = await expression.MatchAsync( RegularExpressionPreparedByteInput.Prepare( "aaaa"u8.ToArray() ), cancellationToken: cancellation.Token ); } );
		await AssertSurfaces( expression, "aaaa", [[0, 4]] );
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task ConcurrentOptionCopiesKeepIndependentResults( string syntax ) {
		var original = new RegularExpressionOptions();
		var pattern = String.Concat( Group( syntax, "a" ), @"\1" );
		var captures = Provider( syntax ).Compile( pattern, original ).Expression!;
		var suppressed = Provider( syntax ).Compile( pattern, original with { SuppressCaptures = true } ).Expression!;
		var input = RegularExpressionPreparedByteInput.Prepare( "aa"u8.ToArray() );
		await Task.WhenAll( Enumerable.Range( 0, 32 ).Select( number => Task.Run( async () => {
			var enabled = number % 2 == 0;
			AssertSpans( enabled ? [[0, 2]] : [[0, 2], [0, 1]], ByteSpans( await ( enabled ? suppressed : captures ).MatchAsync( input ) ) );
		} ) ) );
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public void AvoidsPublicCaptureMaterialization( string syntax ) {
		const int count = 128;
		var input = new string( 'a', count );
		var pattern = String.Concat( Enumerable.Repeat( Group( syntax, "a" ), count ) );
		var provider = Provider( syntax );
		var full = provider.Compile( pattern ).Expression!;
		var suppressed = provider.Compile( pattern, new() { SuppressCaptures = true } ).Expression!;
		Assert.Equal( count, suppressed.CaptureCount );
		Assert.Equal( count, full.Match( input ).Match!.Captures.Count );
		Assert.Empty( suppressed.Match( input ).Match!.Captures );
		var bytes = Encoding.ASCII.GetBytes( input );
		var text = PreparedRegexInput.Prepare( input );
		var prepared = RegularExpressionPreparedByteInput.Prepare( bytes );
		foreach ( var mode in Enumerable.Range( 0, 4 ) ) {
			Action<ICompiledRegularExpression> invoke = mode switch {
				0 => e => GC.KeepAlive( e.Match( input ) ),
				1 => e => GC.KeepAlive( e.Match( bytes ) ),
				2 => e => GC.KeepAlive( Prepared( e ).MatchPrepared( text, new RegularExpressionMatchOptions() ) ),
				_ => e => GC.KeepAlive( e.Match( prepared ) )
			};
			for ( var warmup = 0; warmup < 8; warmup++ ) { invoke( full ); invoke( suppressed ); }
			var normalBytes = Allocated( () => invoke( full ) );
			var suppressedBytes = Allocated( () => invoke( suppressed ) );
			Assert.True( normalBytes - suppressedBytes >= count * 24, $"Mode {mode}: normal {normalBytes}, suppressed {suppressedBytes}." );
		}
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public async Task StrictProvidersKeepReturningTheirCaptures( bool extended ) {
		var expression = extended ? PosixEreRegularExpressionProvider.Default.Compile( "(a)" ).Expression!
			: PosixBreRegularExpressionProvider.Default.Compile( @"\(a\)" ).Expression!;
		await AssertSurfaces( expression, "a", [[0, 1], [0, 1]] );
	}

	[Theory]
	[InlineData( "negative-count" )]
	[InlineData( "capture-shape" )]
	[InlineData( "classification" )]
	[InlineData( "syntax" )]
	[InlineData( "locale" )]
	[InlineData( "encoding" )]
	[InlineData( "non-ascii" )]
	[InlineData( "nul" )]
	[InlineData( "missing-flag" )]
	[InlineData( "null-span" )]
	[InlineData( "span" )]
	[InlineData( "duplicate" )]
	[InlineData( "empty" )]
	[InlineData( "malformed" )]
	[InlineData( "null" )]
	[InlineData( "unknown" )]
	[InlineData( "flag-type" )]
	[InlineData( "null-outcome" )]
	[InlineData( "error-without-diagnostic" )]
	[InlineData( "diagnostic-with-match" )]
	[InlineData( "error-index" )]
	[InlineData( "error-position" )]
	public void CorpusRejectsMalformedEvidence( string mutation ) {
		using var source = OpenCorpus();
		using var reader = new StreamReader( source );
		JsonNode row;
		do { row = JsonNode.Parse( reader.ReadLine()! )!; } while ( row["expected"] is null );
		switch ( mutation ) {
			case "negative-count": row["captureCount"] = -1; break;
			case "capture-shape": row["captureCount"] = 1; break;
			case "classification": row["classification"] = "standard-required"; break;
			case "syntax": row["syntax"] = "Awk"; break;
			case "locale": row["locale"] = "en_US.UTF-8"; break;
			case "encoding": row["encoding"] = "UTF-8"; break;
			case "non-ascii": row["pattern"] = "é"; break;
			case "nul": row["input"] = "\0"; break;
			case "missing-flag": row.AsObject().Remove( "suppressCaptures" ); break;
			case "null-span": row["expected"] = JsonNode.Parse( "[null]" ); break;
			case "span": row["expected"] = JsonNode.Parse( "[[0,99]]" ); break;
			case "unknown": row["unexpected"] = true; break;
			case "flag-type": row["suppressCaptures"] = "false"; break;
			case "null-outcome": row["expected"] = null; break;
			case "error-without-diagnostic": row["expected"] = null; row["patternIndex"] = 0; break;
			case "diagnostic-with-match": row["diagnostic"] = "InvalidBackReference"; break;
			case "error-index":
			case "error-position":
				row["expected"] = null;
				row["diagnostic"] = "InvalidBackReference";
				row["patternIndex"] = mutation == "error-index" ? -1 : row["pattern"]!.GetValue<string>().Length;
				break;
		}
		var first = row.ToJsonString();
		var text = mutation switch {
			"duplicate" => String.Concat( first, "\n", first ),
			"empty" => String.Empty,
			"null" => "null",
			"malformed" => "{",
			_ => first
		};
		using var mutated = new MemoryStream( Encoding.UTF8.GetBytes( text ) );
		Assert.Throws<InvalidDataException>( () => GnuCaptureResultCorpus.Read( mutated ) );
	}

	private static long Allocated( Action operation ) {
		var start = GC.GetAllocatedBytesForCurrentThread();
		for ( var iteration = 0; iteration < 4; iteration++ ) { operation(); }
		return ( GC.GetAllocatedBytesForCurrentThread() - start ) / 4;
	}
	private static string Plus( string syntax ) => syntax == "Basic" ? @"\+" : "+";
	private static string Group( string syntax, string pattern ) => syntax == "Extended"
		? String.Concat( "(", pattern, ")" )
		: String.Concat( @"\(", pattern, @"\)" );
	private static Stream OpenCorpus() => typeof( GnuCaptureResultTests ).Assembly.GetManifestResourceStream( "GnuCaptureResultCorpus.jsonl" )
		?? throw new InvalidDataException( "Missing GNU capture-result corpus." );
	private static IPreparedCompiledRegularExpression Prepared( ICompiledRegularExpression expression ) =>
		Assert.IsAssignableFrom<IPreparedCompiledRegularExpression>( expression );
	private static IRegularExpressionProvider Provider( string syntax ) => syntax switch {
		"Basic" => new GnuBasicRegularExpressionProvider( PosixCLocaleRegularExpressionCharacterClassProvider.Instance ),
		"Extended" => new GnuExtendedRegularExpressionProvider( PosixCLocaleRegularExpressionCharacterClassProvider.Instance ),
		_ => new GnuEmacsRegularExpressionProvider( PosixCLocaleRegularExpressionCharacterClassProvider.Instance )
	};
}
