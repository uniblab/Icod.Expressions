using System.Text;
using System.Text.Json.Nodes;
using Icod.CommandFramework.RegularExpressions;
using Icod.Expressions.Bre;
using Icod.Expressions.Ere;
using Icod.Expressions.Gnu.Conformance;
using Xunit;
using static Icod.Expressions.Tests.Conformance.PosixMatchAssertions;

namespace Icod.Expressions.Tests.Gnu;

public sealed class GnuIntervalBraceTests {
	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task ExplicitPoliciesOverrideEveryProvider( string syntax ) {
		var bare = syntax != "Extended";
		var expression = Provider( syntax ).Compile( String.Concat( "a", Interval( bare, "2" ) ), new() { BareIntervalBraces = bare } );
		Assert.True( expression.IsSuccess, expression.Diagnostic?.Message );
		await AssertSurfaces( expression.Expression!, "aaa", [[0, 2]] );
	}

	private static readonly IReadOnlyList<GnuIntervalBraceCase> Corpus = GnuIntervalBraceCorpus.Read( OpenCorpus() );
	public static IEnumerable<object[]> CaseIds() => Corpus.Select( item => new object[] { item.Id } );

	[Theory]
	[MemberData( nameof( CaseIds ) )]
	public async Task ProvidersMatchTheClassifiedCorpus( string id ) {
		var item = Assert.Single( Corpus, row => row.Id == id );
		var result = await Provider( item.Syntax ).CompileAsync( item.Pattern, new() {
			BareIntervalBraces = item.BareIntervalBraces, RecognizeIntervals = item.RecognizeIntervals,
			SuppressCaptures = item.SuppressCaptures, NewlineIsAlternation = item.NewlineIsAlternation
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
	public void OptionsPreserveProviderDefaults() {
		var options = new RegularExpressionOptions();
		Assert.Null( options.BareIntervalBraces );
		Assert.Null( RegularExpressionOptions.GnuExprCompatibility.BareIntervalBraces );
		Assert.Null( RegularExpressionOptions.GnuExtendedCompatibility.BareIntervalBraces );
		Assert.Null( RegularExpressionOptions.GnuEmacsCompatibility.BareIntervalBraces );
		var bare = options with { BareIntervalBraces = true };
		Assert.True( bare.BareIntervalBraces );
		Assert.False( ( bare with { BareIntervalBraces = false } ).BareIntervalBraces );
		Assert.Null( ( bare with { BareIntervalBraces = null } ).BareIntervalBraces );
		Assert.Null( options.BareIntervalBraces );
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public void IntervalsAgreeWithIndependentSearch( string syntax ) {
		foreach ( var bare in new[] { false, true } ) {
			foreach ( var bounds in new[] { (Text: "0,1", Min: 0, Max: 1), (Text: "2", Min: 2, Max: 2), (Text: "1,3", Min: 1, Max: 3), (Text: "2,", Min: 2, Max: Int32.MaxValue) } ) {
				var expression = Provider( syntax ).Compile( String.Concat( "a", Interval( bare, bounds.Text ), "b" ), new() { BareIntervalBraces = bare } ).Expression!;
				for ( var length = 0; length <= 6; length++ ) {
					for ( var bits = 0; bits < 1 << length; bits++ ) {
						var input = String.Concat( Enumerable.Range( 0, length ).Select( i => ( bits & ( 1 << i ) ) == 0 ? "a" : "b" ) );
						var prepared = PreparedRegexInput.Prepare( input );
						for ( var start = 0; start <= input.Length; start++ ) {
							foreach ( var atStart in new[] { false, true } ) {
								int[][] expected = [];
								for ( var candidate = start; candidate < input.Length; candidate++ ) {
									var end = candidate;
									while ( end < input.Length && input[end] == 'a' && end - candidate < bounds.Max ) { end++; }
									if ( end < input.Length && input[end] == 'b' && end - candidate >= bounds.Min ) { expected = [[candidate, end + 1]]; break; }
									if ( atStart ) { break; }
								}
								var options = new RegularExpressionMatchOptions { StartIndex = start, RequireMatchAtStart = atStart };
								AssertSpans( expected, TextSpans( expression.Match( input, options ) ) );
								AssertSpans( expected, TextSpans( Prepared( expression ).MatchPrepared( prepared, options ) ) );
							}
						}
					}
				}
			}
		}
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task InactiveSpellingsAndBracketMembersStayLiteral( string syntax ) {
		foreach ( var bare in new[] { false, true } ) {
			var options = new RegularExpressionOptions { BareIntervalBraces = bare };
			await AssertSurfaces( Provider( syntax ).Compile( String.Concat( "a", Interval( !bare, "2" ) ), options ).Expression!, "a{2}", [[0, 4]] );
			await AssertSurfaces( Provider( syntax ).Compile( String.Concat( "a", Interval( !bare, "2" ), "*" ), options ).Expression!, "a{2}}", [[0, 5]] );
			await AssertSurfaces( Provider( syntax ).Compile( Interval( !bare, "2" ), options ).Expression!, "{2}", [[0, 3]] );
			await AssertSurfaces( Provider( syntax ).Compile( "[{}]", options ).Expression!, "}", [[0, 1]] );
		}
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task RecognitionOverridesBothSpellings( string syntax ) {
		foreach ( var policy in new bool?[] { null, false, true } ) {
			foreach ( var bare in new[] { false, true } ) {
				var options = new RegularExpressionOptions { BareIntervalBraces = policy, RecognizeIntervals = false, MaximumNestingDepth = 1 };
				await AssertSurfaces( Provider( syntax ).Compile( String.Concat( "a", Interval( bare, "2" ) ), options ).Expression!, "a{2}", [[0, 4]] );
				await AssertSurfaces( Provider( syntax ).Compile( String.Concat( "a", Interval( bare, "2" ), "*" ), options ).Expression!, "a{2}}", [[0, 5]] );
				await AssertSurfaces( Provider( syntax ).Compile( Interval( bare, "32768" ), options ).Expression!, "{32768}", [[0, 7]] );
				await AssertSurfaces( Provider( syntax ).Compile( String.Concat( "a", Interval( bare, "2" ), Interval( bare, "2" ) ), options ).Expression!, "a{2}{2}", [[0, 7]] );
			}
		}
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task OtherOperatorsAndCaptureControlsCompose( string syntax ) {
		foreach ( var bare in new[] { false, true } ) {
			var options = new RegularExpressionOptions { BareIntervalBraces = bare };
			var pattern = String.Concat( Group( syntax, "a" ), Interval( bare, "2" ), @"\1" );
			await AssertSurfaces( Provider( syntax ).Compile( pattern, options ).Expression!, "aaa", [[0, 3], [1, 2]] );
			var suppressed = Provider( syntax ).Compile( pattern, options with { SuppressCaptures = true } ).Expression!;
			Assert.Equal( 1, suppressed.CaptureCount );
			await AssertSurfaces( suppressed, "aaa", [[0, 3]] );
			await AssertSurfaces( Provider( syntax ).Compile( pattern, options with { DisableBackReferences = true } ).Expression!, "aa1", [[0, 3], [1, 2]] );
			await AssertSurfaces( Provider( syntax ).Compile( String.Concat( "[[:digit:]]", Interval( bare, "2" ) ), options ).Expression!, "12", [[0, 2]] );
			foreach ( var escapedPlus in new[] { false, true } ) {
				await AssertSurfaces( Provider( syntax ).Compile( String.Concat( "b", escapedPlus ? @"\+" : "+", "a", Interval( bare, "2" ) ), options with { BackslashPlusQuestionMark = escapedPlus } ).Expression!, "bbaa", [[0, 4]] );
			}
			await AssertSurfaces( Provider( syntax ).Compile( String.Concat( "q\na", Interval( bare, "0,1" ) ), options with { NewlineIsAlternation = true, LimitedOperators = true } ).Expression!, "b", [[0, 0]] );
		}
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task ValuesAndCoordinatesRetainOriginalInput( string syntax ) {
		const string input = "xzz😀aab";
		var bare = syntax != "Extended";
		var expression = Provider( syntax ).Compile( String.Concat( "zz😀", Group( syntax, String.Concat( "a", Interval( bare, "2" ) ) ), "b" ), new() { BareIntervalBraces = bare } ).Expression!;
		foreach ( var result in new[] { expression.Match( input ), await expression.MatchAsync( input ), Prepared( expression ).MatchPrepared( PreparedRegexInput.Prepare( input ), new RegularExpressionMatchOptions() ) } ) {
			AssertSpans( [[1, 8], [5, 7]], TextSpans( result ) );
			Assert.Equal( "zz😀aab", result.Match!.Value );
			Assert.Equal( "aa", result.Match.Captures[0].Value );
		}
		var bytes = Encoding.UTF8.GetBytes( input );
		var decoding = new RegularExpressionInputOptions { DecodingMode = Icod.CommandFramework.Text.TextDecodingMode.Utf8 };
		var prepared = RegularExpressionPreparedByteInput.Prepare( bytes, decoding );
		foreach ( var result in new[] { expression.Match( bytes, decoding ), await expression.MatchAsync( bytes, decoding ), expression.Match( prepared ), await expression.MatchAsync( prepared ) } ) {
			AssertSpans( [[1, 10], [7, 9]], ByteSpans( result ) );
			Assert.Equal( Encoding.UTF8.GetBytes( "zz😀aab" ), result.Match!.Value.ToArray() );
			Assert.Equal( "aa"u8.ToArray(), result.Match.Captures[0].Value.ToArray() );
		}
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task EquivalentSpellingsKeepExactWorkBudgets( string syntax ) {
		var failures = 0;
		var successes = 0;
		for ( var budget = 1; budget <= 64; budget++ ) {
			var options = new RegularExpressionOptions { MaximumMatchStates = budget };
			var normal = syntax == "Extended";
			var baseline = Provider( syntax ).Compile( String.Concat( Group( syntax, "a" ), Interval( normal, "2" ), @"\1" ), options ).Expression!;
			var expression = Provider( syntax ).Compile( String.Concat( Group( syntax, "a" ), Interval( !normal, "2" ), @"\1" ), options with { BareIntervalBraces = !normal } ).Expression!;
			var expected = baseline.Match( "xaaa" );
			var actual = expression.Match( "xaaa" );
			Assert.Equal( expected.IsSuccess, actual.IsSuccess );
			Assert.Equal( expected.Diagnostic?.Code, actual.Diagnostic?.Code );
			if ( actual.IsSuccess ) { successes++; await AssertSurfaces( expression, "xaaa", TextSpans( expected ) ); }
			else {
				failures++;
				Assert.Equal( RegularExpressionDiagnosticCode.MatchResourceLimitExceeded, actual.Diagnostic!.Code );
				Assert.Equal( expected.Diagnostic!.Code, expression.Match( "xaaa"u8.ToArray() ).Diagnostic!.Code );
				Assert.Equal( expected.Diagnostic.Code, expression.Match( RegularExpressionPreparedByteInput.Prepare( "xaaa"u8.ToArray() ) ).Diagnostic!.Code );
			}
		}
		Assert.True( failures > 0 && successes > 0 );
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task LeadingContextsRetainProfileRules( string syntax ) {
		foreach ( var bare in new[] { false, true } ) {
			var pattern = String.Concat( Interval( bare, "2" ), "a" );
			var options = new RegularExpressionOptions { BareIntervalBraces = bare };
			var result = Provider( syntax ).Compile( pattern, options );
			if ( syntax != "Emacs" ) {
				Assert.Equal( RegularExpressionDiagnosticCode.InvalidRepetitionOperator, result.Diagnostic!.Code );
				Assert.Equal( 0, result.Diagnostic.PatternIndex );
			} else { await AssertSurfaces( result.Expression!, "{2}a", [[0, 4]] ); }
			var permissive = Provider( syntax ).Compile( pattern, options with { AllowInvalidRepetitionOperators = true } );
			Assert.True( permissive.IsSuccess, permissive.Diagnostic?.Message );
			await AssertSurfaces( permissive.Expression!, syntax == "Extended" ? "2}a" : "{2}a", syntax == "Extended" ? [[0, 3]] : [[0, 4]] );
		}
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task CancellationAndDiagnosticsRemainReusable( string syntax ) {
		var bare = syntax != "Extended";
		var options = new RegularExpressionOptions { BareIntervalBraces = bare };
		var pattern = String.Concat( "a", Interval( bare, "2" ) );
		var expression = Provider( syntax ).Compile( pattern, options ).Expression!;
		using var cancellation = new CancellationTokenSource();
		cancellation.Cancel();
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => { _ = await Provider( syntax ).CompileAsync( pattern, options, cancellation.Token ); } );
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => { _ = await expression.MatchAsync( "aaa", cancellationToken: cancellation.Token ); } );
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => { _ = await expression.MatchAsync( "aaa"u8.ToArray(), cancellationToken: cancellation.Token ); } );
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => { _ = await expression.MatchAsync( RegularExpressionPreparedByteInput.Prepare( "aaa"u8.ToArray() ), cancellationToken: cancellation.Token ); } );
		var diagnostic = Provider( syntax ).Compile( String.Concat( "😀a", Interval( bare, "32768" ) ), options ).Diagnostic!;
		Assert.Equal( RegularExpressionDiagnosticCode.InvalidInterval, diagnostic.Code );
		Assert.Equal( 3, diagnostic.PatternIndex );
		await AssertSurfaces( expression, "aaa", [[0, 2]] );
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task ConcurrentCopiesKeepIndependentSpellingPolicies( string syntax ) {
		var options = new RegularExpressionOptions { BareIntervalBraces = false };
		var escaped = Provider( syntax ).Compile( @"a\{2\}", options ).Expression!;
		var bare = Provider( syntax ).Compile( @"a\{2\}", options with { BareIntervalBraces = true } ).Expression!;
		var input = RegularExpressionPreparedByteInput.Prepare( "aaa"u8.ToArray() );
		await Task.WhenAll( Enumerable.Range( 0, 32 ).Select( i => Task.Run( async () => {
			AssertSpans( i % 2 == 0 ? [[0, 2]] : [], ByteSpans( await ( i % 2 == 0 ? escaped : bare ).MatchAsync( input ) ) );
		} ) ) );
		Assert.False( options.BareIntervalBraces );
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public async Task StrictProvidersKeepTheirRequiredSpellings( bool extended ) {
		var provider = extended ? (Icod.Expressions.Posix.IPosixRegularExpressionProvider)PosixEreRegularExpressionProvider.Default : PosixBreRegularExpressionProvider.Default;
		await AssertSurfaces( provider.Compile( String.Concat( "a", Interval( extended, "2" ) ) ).Expression!, "aaa", [[0, 2]] );
		await AssertSurfaces( provider.Compile( String.Concat( "a", Interval( !extended, "2" ) ) ).Expression!, "a{2}", [[0, 4]] );
		Assert.Equal( RegularExpressionDiagnosticCode.InvalidInterval, provider.Compile( String.Concat( "a", Interval( extended, "3,2" ) ) ).Diagnostic!.Code );
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task MalformedIntervalsRetainProfileFallback( string syntax ) {
		foreach ( var bare in new[] { false, true } ) {
			var options = new RegularExpressionOptions { BareIntervalBraces = bare };
			foreach ( var pair in new[] {
				(Pattern: String.Concat( "a", Interval( bare, "x" ) ), Input: "a{x}"),
				(Pattern: bare ? "a{2" : @"a\{2", Input: "a{2"),
				(Pattern: bare ? @"a{2\}" : @"a\{2}", Input: "a{2}")
			} ) {
				var result = Provider( syntax ).Compile( pair.Pattern, options );
				if ( syntax == "Extended" ) { await AssertSurfaces( result.Expression!, pair.Input, [[0, pair.Input.Length]] ); }
				else {
					Assert.Equal( RegularExpressionDiagnosticCode.InvalidInterval, result.Diagnostic!.Code );
					Assert.Equal( 1, result.Diagnostic.PatternIndex );
				}
			}
			var empty = Provider( syntax ).Compile( String.Concat( "a", Interval( bare, "" ) ), options );
			Assert.Equal( RegularExpressionDiagnosticCode.InvalidInterval, empty.Diagnostic!.Code );
			Assert.Equal( 1, empty.Diagnostic.PatternIndex );
		}
	}

	private static Stream OpenCorpus() => typeof( GnuIntervalBraceTests ).Assembly.GetManifestResourceStream( "GnuIntervalBraceCorpus.jsonl" )
		?? throw new InvalidDataException( "Missing GNU interval-brace corpus." );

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
			case "bad-policy": row["bareIntervalBraces"] = 1; break;
			case "missing-policy": row.AsObject().Remove( "bareIntervalBraces" ); break;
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
		Assert.Throws<InvalidDataException>( () => GnuIntervalBraceCorpus.Read( mutated ) );
	}

	private static string Interval( bool bare, string text ) => bare ? String.Concat( "{", text, "}" ) : String.Concat( @"\{", text, @"\}" );
	private static string Group( string syntax, string text ) => syntax == "Extended" ? String.Concat( "(", text, ")" ) : String.Concat( @"\(", text, @"\)" );
	private static IRegularExpressionProvider Provider( string syntax ) => syntax switch {
		"Basic" => new GnuBasicRegularExpressionProvider( PosixCLocaleRegularExpressionCharacterClassProvider.Instance ),
		"Extended" => new GnuExtendedRegularExpressionProvider( PosixCLocaleRegularExpressionCharacterClassProvider.Instance ),
		_ => new GnuEmacsRegularExpressionProvider( PosixCLocaleRegularExpressionCharacterClassProvider.Instance )
	};
	private static IPreparedCompiledRegularExpression Prepared( ICompiledRegularExpression expression ) => Assert.IsAssignableFrom<IPreparedCompiledRegularExpression>( expression );
}
