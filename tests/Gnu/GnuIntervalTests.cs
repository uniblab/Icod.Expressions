using System.Text;
using System.Text.Json.Nodes;
using Icod.CommandFramework.RegularExpressions;
using Icod.Expressions.Bre;
using Icod.Expressions.Ere;
using Icod.Expressions.Gnu.Conformance;
using Xunit;
using static Icod.Expressions.Tests.Conformance.PosixMatchAssertions;

namespace Icod.Expressions.Tests.Gnu;

public sealed class GnuIntervalTests {
	private static readonly IReadOnlyList<GnuIntervalCase> Corpus = GnuIntervalCorpus.Read( OpenCorpus() );
	public static IEnumerable<object[]> CaseIds() => Corpus.Select( item => new object[] { item.Id } );

	[Theory]
	[MemberData( nameof( CaseIds ) )]
	public async Task ProvidersMatchTheClassifiedCorpus( string id ) {
		var item = Assert.Single( Corpus, row => row.Id == id );
		var result = await Provider( item.Syntax ).CompileAsync( item.Pattern, new() {
			RecognizeIntervals = item.RecognizeIntervals, SuppressCaptures = item.SuppressCaptures, NewlineIsAlternation = item.NewlineIsAlternation
		} );
		if ( item.Expected is null ) {
			Assert.False( result.IsSuccess );
			Assert.Null( result.Expression );
			Assert.Equal( item.Diagnostic, result.Diagnostic!.Code.ToString() );
			Assert.Equal( item.PatternIndex, result.Diagnostic.PatternIndex );
			return;
		}
		Assert.True( result.IsSuccess, result.Diagnostic?.Message );
		Assert.Equal( item.Pattern, result.Expression!.Pattern );
		Assert.Equal( item.CaptureCount, result.Expression.CaptureCount );
		await AssertSurfaces( result.Expression, item.Input, item.Expected );
	}

	[Fact]
	public void OptionsRecognizeIntervalsByDefault() {
		var options = new RegularExpressionOptions();
		Assert.True( options.RecognizeIntervals );
		Assert.True( RegularExpressionOptions.GnuExprCompatibility.RecognizeIntervals );
		Assert.True( RegularExpressionOptions.GnuExtendedCompatibility.RecognizeIntervals );
		Assert.True( RegularExpressionOptions.GnuEmacsCompatibility.RecognizeIntervals );
		var disabled = options with { RecognizeIntervals = false };
		Assert.False( disabled.RecognizeIntervals );
		Assert.True( options.RecognizeIntervals );
		Assert.True( ( disabled with { RecognizeIntervals = true } ).RecognizeIntervals );
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task IntervalsCanBeDisabledInEveryProvider( string syntax ) {
		var options = new RegularExpressionOptions { RecognizeIntervals = false };
		var expression = Provider( syntax ).Compile( String.Concat( "a", Interval( syntax, "2" ) ), options );
		Assert.True( expression.IsSuccess, expression.Diagnostic?.Message );
		await AssertSurfaces( expression.Expression!, "za{2}", [[1, 5]] );
		var leading = Provider( syntax ).Compile( Interval( syntax, "2" ), options );
		Assert.True( leading.IsSuccess, leading.Diagnostic?.Message );
		await AssertSurfaces( leading.Expression!, "{2}", [[0, 3]] );
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public void LiteralIntervalsAgreeWithIndependentSearch( string syntax ) {
		var expression = Provider( syntax ).Compile( String.Concat( "a", Interval( syntax, "2" ) ), new() { RecognizeIntervals = false } ).Expression!;
		for ( var length = 0; length <= 6; length++ ) {
			for ( var bits = 0; bits < 1 << length; bits++ ) {
				var input = String.Concat( Enumerable.Range( 0, length ).Select( i => ( bits & ( 1 << i ) ) == 0 ? "a{2}" : "x" ) );
				var prepared = PreparedRegexInput.Prepare( input );
				for ( var start = 0; start <= input.Length; start++ ) {
					foreach ( var atStart in new[] { false, true } ) {
						var position = input.IndexOf( "a{2}", start, StringComparison.Ordinal );
						int[][] expected = position < 0 || ( atStart && position != start ) ? [] : [[position, position + 4]];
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
	public async Task LiteralClosingBracesKeepTheirRepetitionBinding( string syntax ) {
		var expression = Provider( syntax ).Compile( String.Concat( "a", Interval( syntax, "2" ), "*" ), new() { RecognizeIntervals = false } ).Expression!;
		for ( var count = 0; count <= 4; count++ ) {
			var input = String.Concat( "a{2", new string( '}', count ) );
			await AssertSurfaces( expression, input, [[0, input.Length]] );
		}
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task OtherOperatorsAndLiteralBracesRemainIndependent( string syntax ) {
		foreach ( var enabled in new[] { false, true } ) {
			var options = new RegularExpressionOptions { RecognizeIntervals = enabled };
			await AssertSurfaces( Provider( syntax ).Compile( "a*", options ).Expression!, "aaa", [[0, 3]] );
			await AssertSurfaces( Provider( syntax ).Compile( syntax == "Basic" ? @"a\+" : "a+", options ).Expression!, "aaa", [[0, 3]] );
			await AssertSurfaces( Provider( syntax ).Compile( syntax == "Basic" ? @"a\?" : "a?", options ).Expression!, "aa", [[0, 1]] );
			await AssertSurfaces( Provider( syntax ).Compile( "[{}]", options ).Expression!, "{", [[0, 1]] );
			await AssertSurfaces( Provider( syntax ).Compile( String.Concat( "a", OtherBraces( syntax, "2" ) ), options ).Expression!, "a{2}", [[0, 4]] );
			await AssertSurfaces( Provider( syntax ).Compile( Group( syntax, "ab" ), options ).Expression!, "ab", [[0, 2], [0, 2]] );
		}
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task ClassRecognitionAndOtherSyntaxControlsCompose( string syntax ) {
		foreach ( var intervals in new[] { false, true } ) {
			foreach ( var classes in new[] { false, true } ) {
				var expression = Provider( syntax ).Compile( String.Concat( "[[:digit:]]", Interval( syntax, "2" ) ), new() {
					RecognizeIntervals = intervals, RecognizeCharacterClasses = classes
				} ).Expression!;
				await AssertSurfaces( expression, "d]]", !classes && intervals ? [[0, 3]] : [] );
				await AssertSurfaces( expression, "d]{2}", !classes && !intervals ? [[0, 5]] : [] );
				await AssertSurfaces( expression, "1{2}", classes && !intervals ? [[0, 4]] : [] );
				await AssertSurfaces( expression, "12", classes && intervals ? [[0, 2]] : [] );
			}
			var pattern = String.Concat( Group( syntax, "a" ), Interval( syntax, "2" ), @"\1", "\nq" );
			var combined = Provider( syntax ).Compile( pattern, new() { RecognizeIntervals = intervals, NewlineIsAlternation = true,
				SuppressCaptures = true, IgnoreCase = true, LimitedOperators = true, DisableGnuOperators = true,
				ContextIndependentAnchors = true, DotMatchesNewline = true, NegatedBracketExcludesNewline = false, NewLineSensitive = true } ).Expression!;
			Assert.Equal( 1, combined.CaptureCount );
			await AssertSurfaces( combined, "A{2}aq", intervals ? [[5, 6]] : [[0, 5]] );
		}
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task ValuesAndCoordinatesRetainOriginalInput( string syntax ) {
		const string input = "xzz😀a{2}";
		var expression = Provider( syntax ).Compile( String.Concat( "zz😀", Group( syntax, String.Concat( "a", Interval( syntax, "2" ) ) ) ), new() { RecognizeIntervals = false } ).Expression!;
		foreach ( var result in new[] { expression.Match( input ), await expression.MatchAsync( input ),
			Prepared( expression ).MatchPrepared( PreparedRegexInput.Prepare( input ), new RegularExpressionMatchOptions() ) } ) {
			AssertSpans( [[1, 9], [5, 9]], TextSpans( result ) );
			Assert.Equal( "zz😀a{2}", result.Match!.Value );
			Assert.Equal( "a{2}", result.Match.Captures[0].Value );
		}
		var bytes = Encoding.UTF8.GetBytes( input );
		var decoding = new RegularExpressionInputOptions { DecodingMode = Icod.CommandFramework.Text.TextDecodingMode.Utf8 };
		var prepared = RegularExpressionPreparedByteInput.Prepare( bytes, decoding );
		foreach ( var result in new[] { expression.Match( bytes, decoding ), await expression.MatchAsync( bytes, decoding ), expression.Match( prepared ), await expression.MatchAsync( prepared ) } ) {
			AssertSpans( [[1, 11], [7, 11]], ByteSpans( result ) );
			Assert.Equal( Encoding.UTF8.GetBytes( "zz😀a{2}" ), result.Match!.Value.ToArray() );
			Assert.Equal( Encoding.UTF8.GetBytes( "a{2}" ), result.Match.Captures[0].Value.ToArray() );
		}
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task EquivalentLiteralPatternsKeepExactWorkBudgets( string syntax ) {
		var failures = 0;
		var successes = 0;
		for ( var budget = 1; budget <= 64; budget++ ) {
			var options = new RegularExpressionOptions { MaximumMatchStates = budget };
			var baseline = Provider( syntax ).Compile( String.Concat( Group( syntax, String.Concat( "a", OtherBraces( syntax, "2" ) ) ), @"\1" ), options ).Expression!;
			var expression = Provider( syntax ).Compile( String.Concat( Group( syntax, String.Concat( "a", Interval( syntax, "2" ) ) ), @"\1" ), options with { RecognizeIntervals = false } ).Expression!;
			var expected = baseline.Match( "xa{2}a{2}" );
			var actual = expression.Match( "xa{2}a{2}" );
			Assert.Equal( expected.IsSuccess, actual.IsSuccess );
			Assert.Equal( expected.Diagnostic?.Code, actual.Diagnostic?.Code );
			if ( actual.IsSuccess ) {
				successes++;
				await AssertSurfaces( expression, "xa{2}a{2}", TextSpans( expected ) );
			} else {
				failures++;
				Assert.Equal( RegularExpressionDiagnosticCode.MatchResourceLimitExceeded, actual.Diagnostic!.Code );
				Assert.Equal( expected.Diagnostic!.Code, expression.Match( "xa{2}a{2}"u8.ToArray() ).Diagnostic!.Code );
				Assert.Equal( expected.Diagnostic.Code, expression.Match( RegularExpressionPreparedByteInput.Prepare( "xa{2}a{2}"u8.ToArray() ) ).Diagnostic!.Code );
			}
		}
		Assert.True( failures > 0 && successes > 0 );
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task DisabledIntervalsDoNotChargeRepetitionNesting( string syntax ) {
		var pattern = String.Concat( "a", String.Concat( Enumerable.Repeat( Interval( syntax, "2" ), 3 ) ) );
		var options = new RegularExpressionOptions { RecognizeIntervals = false, MaximumNestingDepth = 1, AllowInvalidRepetitionOperators = true };
		var literal = Provider( syntax ).Compile( pattern, options );
		Assert.True( literal.IsSuccess, literal.Diagnostic?.Message );
		await AssertSurfaces( literal.Expression!, "a{2}{2}{2}", [[0, 10]] );
		Assert.Equal( RegularExpressionDiagnosticCode.NestingDepthExceeded, Provider( syntax ).Compile( pattern, options with { RecognizeIntervals = true } ).Diagnostic!.Code );
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task CancellationAndDiagnosticsRemainReusable( string syntax ) {
		var options = new RegularExpressionOptions { RecognizeIntervals = false };
		var pattern = String.Concat( "a", Interval( syntax, "2" ) );
		var expression = Provider( syntax ).Compile( pattern, options ).Expression!;
		using var cancellation = new CancellationTokenSource();
		cancellation.Cancel();
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => { _ = await Provider( syntax ).CompileAsync( pattern, options, cancellation.Token ); } );
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => { _ = await expression.MatchAsync( "a{2}", cancellationToken: cancellation.Token ); } );
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => { _ = await expression.MatchAsync( RegularExpressionPreparedByteInput.Prepare( "a{2}"u8.ToArray() ), cancellationToken: cancellation.Token ); } );
		var diagnostic = Provider( syntax ).Compile( String.Concat( "😀a", Interval( syntax, "32768" ) ), options with { RecognizeIntervals = true } ).Diagnostic!;
		Assert.Equal( RegularExpressionDiagnosticCode.InvalidInterval, diagnostic.Code );
		Assert.Equal( 3, diagnostic.PatternIndex );
		await AssertSurfaces( expression, "a{2}", [[0, 4]] );
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task ConcurrentCopiesKeepIndependentIntervalPolicies( string syntax ) {
		var options = new RegularExpressionOptions();
		var full = Provider( syntax ).Compile( String.Concat( "a", Interval( syntax, "2" ) ), options ).Expression!;
		var literal = Provider( syntax ).Compile( full.Pattern, options with { RecognizeIntervals = false } ).Expression!;
		var input = RegularExpressionPreparedByteInput.Prepare( "a{2}"u8.ToArray() );
		await Task.WhenAll( Enumerable.Range( 0, 32 ).Select( i => Task.Run( async () => {
			AssertSpans( i % 2 == 0 ? [] : [[0, 4]], ByteSpans( await ( i % 2 == 0 ? full : literal ).MatchAsync( input ) ) );
		} ) ) );
		Assert.True( options.RecognizeIntervals );
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public async Task StrictProvidersKeepRequiredIntervals( bool extended ) {
		var provider = extended ? (Icod.Expressions.Posix.IPosixRegularExpressionProvider)PosixEreRegularExpressionProvider.Default : PosixBreRegularExpressionProvider.Default;
		await AssertSurfaces( provider.Compile( String.Concat( "a", Interval( extended ? "Extended" : "Basic", "2" ) ) ).Expression!, "aaa", [[0, 2]] );
		Assert.Equal( RegularExpressionDiagnosticCode.InvalidInterval, provider.Compile( String.Concat( "a", Interval( extended ? "Extended" : "Basic", "3,2" ) ) ).Diagnostic!.Code );
	}

	[Theory]
	[InlineData( "empty-id" )]
	[InlineData( "duplicate" )]
	[InlineData( "syntax" )]
	[InlineData( "classification" )]
	[InlineData( "locale" )]
	[InlineData( "encoding" )]
	[InlineData( "non-ascii" )]
	[InlineData( "nul" )]
	[InlineData( "bad-policy" )]
	[InlineData( "missing-policy" )]
	[InlineData( "null-span" )]
	[InlineData( "invalid-span" )]
	[InlineData( "negative-count" )]
	[InlineData( "shape" )]
	[InlineData( "unknown" )]
	[InlineData( "unclassified-error" )]
	[InlineData( "success-diagnostic" )]
	[InlineData( "unknown-diagnostic" )]
	[InlineData( "error-position" )]
	[InlineData( "empty" )]
	public void CorpusRejectsMalformedEvidence( string mutation ) {
		using var source = OpenCorpus();
		using var reader = new StreamReader( source );
		JsonNode row;
		do { row = JsonNode.Parse( reader.ReadLine()! )!; } while ( row["expected"] is not JsonArray { Count: > 0 } );
		switch ( mutation ) {
			case "empty-id": row["id"] = ""; break;
			case "syntax": row["syntax"] = "Awk"; break;
			case "classification": row["classification"] = "standard-required"; break;
			case "locale": row["locale"] = "en_US.UTF-8"; break;
			case "encoding": row["encoding"] = "UTF-8"; break;
			case "non-ascii": row["pattern"] = "é"; break;
			case "nul": row["input"] = "\0"; break;
			case "bad-policy": row["recognizeIntervals"] = 1; break;
			case "missing-policy": row.AsObject().Remove( "recognizeIntervals" ); break;
			case "null-span": row["expected"]![0] = null; break;
			case "invalid-span": row["expected"]![0] = new JsonArray( 1, 0 ); break;
			case "negative-count": row["captureCount"] = -1; break;
			case "shape": row["captureCount"] = 1; break;
			case "unknown": row["extra"] = true; break;
			case "unclassified-error": row["expected"] = null; break;
			case "success-diagnostic": row["diagnostic"] = "InvalidInterval"; row["patternIndex"] = 1; break;
			case "unknown-diagnostic": row["expected"] = null; row["diagnostic"] = "Unknown"; row["patternIndex"] = 1; break;
			case "error-position": row["expected"] = null; row["diagnostic"] = "InvalidRepetitionOperator"; row["patternIndex"] = 1000; break;
		}
		var line = row.ToJsonString();
		var json = mutation == "empty" ? "" : mutation == "duplicate" ? String.Concat( line, "\n", line ) : line;
		using var mutated = new MemoryStream( Encoding.UTF8.GetBytes( json ) );
		Assert.Throws<InvalidDataException>( () => GnuIntervalCorpus.Read( mutated ) );
	}

	private static Stream OpenCorpus() => typeof( GnuIntervalTests ).Assembly.GetManifestResourceStream( "GnuIntervalCorpus.jsonl" )
		?? throw new InvalidDataException( "Missing GNU interval corpus." );
	private static string Group( string syntax, string text ) => syntax == "Extended" ? String.Concat( "(", text, ")" ) : String.Concat( @"\(", text, @"\)" );
	private static string Interval( string syntax, string text ) => syntax == "Extended" ? String.Concat( "{", text, "}" ) : String.Concat( @"\{", text, @"\}" );
	private static string OtherBraces( string syntax, string text ) => syntax == "Extended" ? String.Concat( @"\{", text, @"\}" ) : String.Concat( "{", text, "}" );
	private static IRegularExpressionProvider Provider( string syntax ) => syntax switch {
		"Basic" => new GnuBasicRegularExpressionProvider( PosixCLocaleRegularExpressionCharacterClassProvider.Instance ),
		"Extended" => new GnuExtendedRegularExpressionProvider( PosixCLocaleRegularExpressionCharacterClassProvider.Instance ),
		_ => new GnuEmacsRegularExpressionProvider( PosixCLocaleRegularExpressionCharacterClassProvider.Instance )
	};
	private static IPreparedCompiledRegularExpression Prepared( ICompiledRegularExpression expression ) => Assert.IsAssignableFrom<IPreparedCompiledRegularExpression>( expression );
}
