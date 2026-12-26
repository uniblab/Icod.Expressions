using System.Text;
using System.Text.Json.Nodes;
using Icod.CommandFramework.RegularExpressions;
using Icod.Expressions.Bre;
using Icod.Expressions.Ere;
using Icod.Expressions.Gnu.Conformance;
using Xunit;
using static Icod.Expressions.Tests.Conformance.PosixMatchAssertions;

namespace Icod.Expressions.Tests.Gnu;

public sealed class GnuPlusQuestionTests {
	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task ExplicitPoliciesOverrideEveryProvider( string syntax ) {
		var escaped = syntax != "Basic";
		var expression = Provider( syntax ).Compile( String.Concat( "a", Operator( '+', escaped ) ), new() { BackslashPlusQuestionMark = escaped } );
		Assert.True( expression.IsSuccess, expression.Diagnostic?.Message );
		await AssertSurfaces( expression.Expression!, "aaa", [[0, 3]] );
	}

	private static readonly IReadOnlyList<GnuPlusQuestionCase> Corpus = GnuPlusQuestionCorpus.Read( OpenCorpus() );
	public static IEnumerable<object[]> CaseIds() => Corpus.Select( item => new object[] { item.Id } );

	[Theory]
	[MemberData( nameof( CaseIds ) )]
	public async Task ProvidersMatchTheClassifiedCorpus( string id ) {
		var item = Assert.Single( Corpus, row => row.Id == id );
		var result = await Provider( item.Syntax ).CompileAsync( item.Pattern, new() {
			BackslashPlusQuestionMark = item.BackslashPlusQuestionMark, LimitedOperators = item.LimitedOperators,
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
		Assert.Null( options.BackslashPlusQuestionMark );
		Assert.Null( RegularExpressionOptions.GnuExprCompatibility.BackslashPlusQuestionMark );
		Assert.Null( RegularExpressionOptions.GnuExtendedCompatibility.BackslashPlusQuestionMark );
		Assert.Null( RegularExpressionOptions.GnuEmacsCompatibility.BackslashPlusQuestionMark );
		var escaped = options with { BackslashPlusQuestionMark = true };
		Assert.True( escaped.BackslashPlusQuestionMark );
		Assert.False( ( escaped with { BackslashPlusQuestionMark = false } ).BackslashPlusQuestionMark );
		Assert.Null( ( escaped with { BackslashPlusQuestionMark = null } ).BackslashPlusQuestionMark );
		Assert.Null( options.BackslashPlusQuestionMark );
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public void RepetitionsAgreeWithIndependentSearch( string syntax ) {
		foreach ( var escaped in new[] { false, true } ) {
			foreach ( var operation in new[] { '+', '?' } ) {
				var expression = Provider( syntax ).Compile( String.Concat( "a", Operator( operation, escaped ), "b" ), new() { BackslashPlusQuestionMark = escaped } ).Expression!;
				for ( var length = 0; length <= 6; length++ ) {
					for ( var bits = 0; bits < 1 << length; bits++ ) {
						var input = String.Concat( Enumerable.Range( 0, length ).Select( i => ( bits & ( 1 << i ) ) == 0 ? "a" : "b" ) );
						var prepared = PreparedRegexInput.Prepare( input );
						for ( var start = 0; start <= input.Length; start++ ) {
							foreach ( var atStart in new[] { false, true } ) {
								int[][] expected = [];
								for ( var candidate = start; candidate < input.Length; candidate++ ) {
									var end = candidate;
									while ( end < input.Length && input[end] == 'a' && ( operation == '+' || end == candidate ) ) { end++; }
									if ( end < input.Length && input[end] == 'b' && ( operation == '?' || end > candidate ) ) { expected = [[candidate, end + 1]]; break; }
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
		foreach ( var escaped in new[] { false, true } ) {
			var options = new RegularExpressionOptions { BackslashPlusQuestionMark = escaped };
			foreach ( var operation in new[] { '+', '?' } ) {
				await AssertSurfaces( Provider( syntax ).Compile( String.Concat( "a", Operator( operation, !escaped ) ), options ).Expression!, String.Concat( "a", operation ), [[0, 2]] );
			}
			await AssertSurfaces( Provider( syntax ).Compile( "[+?]+", options ).Expression!, escaped ? "+?+" : "+?", escaped ? [[1, 3]] : [[0, 2]] );
			await AssertSurfaces( Provider( syntax ).Compile( "[+?]", options ).Expression!, "?", [[0, 1]] );
		}
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task LimitedOperatorsOverrideBothSpellings( string syntax ) {
		foreach ( var policy in new bool?[] { null, false, true } ) {
			foreach ( var escaped in new[] { false, true } ) {
				foreach ( var operation in new[] { '+', '?' } ) {
					var expression = Provider( syntax ).Compile( String.Concat( "a", Operator( operation, escaped ) ), new() { BackslashPlusQuestionMark = policy, LimitedOperators = true } ).Expression!;
					await AssertSurfaces( expression, String.Concat( "a", operation ), [[0, 2]] );
					await AssertSurfaces( expression, "aaa", [] );
				}
			}
		}
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task OtherOperatorsAndCaptureControlsCompose( string syntax ) {
		foreach ( var escaped in new[] { false, true } ) {
			var options = new RegularExpressionOptions { BackslashPlusQuestionMark = escaped };
			var pattern = String.Concat( Group( syntax, "a" ), Operator( '+', escaped ), @"\1" );
			await AssertSurfaces( Provider( syntax ).Compile( pattern, options ).Expression!, "aaa", [[0, 3], [1, 2]] );
			var suppressed = Provider( syntax ).Compile( pattern, options with { SuppressCaptures = true } ).Expression!;
			Assert.Equal( 1, suppressed.CaptureCount );
			await AssertSurfaces( suppressed, "aaa", [[0, 3]] );
			await AssertSurfaces( Provider( syntax ).Compile( pattern, options with { DisableBackReferences = true } ).Expression!, "aa1", [[0, 3], [1, 2]] );
			await AssertSurfaces( Provider( syntax ).Compile( String.Concat( "[[:digit:]]", Operator( '+', escaped ) ), options ).Expression!, "12", [[0, 2]] );
			await AssertSurfaces( Provider( syntax ).Compile( syntax == "Extended" ? "a{2}" : @"a\{2\}", options ).Expression!, "aaa", [[0, 2]] );
			await AssertSurfaces( Provider( syntax ).Compile( String.Concat( "q\na", Operator( '?', escaped ) ), options with { NewlineIsAlternation = true } ).Expression!, "b", [[0, 0]] );
		}
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task ValuesAndCoordinatesRetainOriginalInput( string syntax ) {
		const string input = "xzz😀aab";
		var escaped = syntax != "Basic";
		var expression = Provider( syntax ).Compile( String.Concat( "zz😀", Group( syntax, String.Concat( "a", Operator( '+', escaped ) ) ), "b" ), new() { BackslashPlusQuestionMark = escaped } ).Expression!;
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
			var normal = syntax == "Basic";
			var baseline = Provider( syntax ).Compile( String.Concat( Group( syntax, String.Concat( "a", Operator( '?', normal ), "b" ) ), @"\1" ), options ).Expression!;
			var expression = Provider( syntax ).Compile( String.Concat( Group( syntax, String.Concat( "a", Operator( '?', !normal ), "b" ) ), @"\1" ), options with { BackslashPlusQuestionMark = !normal } ).Expression!;
			var expected = baseline.Match( "xbb" );
			var actual = expression.Match( "xbb" );
			Assert.Equal( expected.IsSuccess, actual.IsSuccess );
			Assert.Equal( expected.Diagnostic?.Code, actual.Diagnostic?.Code );
			if ( actual.IsSuccess ) { successes++; await AssertSurfaces( expression, "xbb", TextSpans( expected ) ); }
			else {
				failures++;
				Assert.Equal( RegularExpressionDiagnosticCode.MatchResourceLimitExceeded, actual.Diagnostic!.Code );
				Assert.Equal( expected.Diagnostic!.Code, expression.Match( "xbb"u8.ToArray() ).Diagnostic!.Code );
				Assert.Equal( expected.Diagnostic.Code, expression.Match( RegularExpressionPreparedByteInput.Prepare( "xbb"u8.ToArray() ) ).Diagnostic!.Code );
			}
		}
		Assert.True( failures > 0 && successes > 0 );
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task LeadingContextsRetainProfileRules( string syntax ) {
		foreach ( var escaped in new[] { false, true } ) {
			foreach ( var operation in new[] { '+', '?' } ) {
				var pattern = String.Concat( Operator( operation, escaped ), "a" );
				var options = new RegularExpressionOptions { BackslashPlusQuestionMark = escaped };
				var result = Provider( syntax ).Compile( pattern, options );
				if ( syntax == "Extended" ) {
					Assert.Equal( RegularExpressionDiagnosticCode.InvalidRepetitionOperator, result.Diagnostic!.Code );
					Assert.Equal( 0, result.Diagnostic.PatternIndex );
					var permissive = Provider( syntax ).Compile( pattern, options with { AllowInvalidRepetitionOperators = true } );
					Assert.True( permissive.IsSuccess, permissive.Diagnostic?.Message );
					await AssertSurfaces( permissive.Expression!, String.Concat( operation, "a" ), [[1, 2]] );
				} else { await AssertSurfaces( result.Expression!, String.Concat( operation, "a" ), [[0, 2]] ); }
			}
		}
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task CancellationAndDiagnosticsRemainReusable( string syntax ) {
		var escaped = syntax != "Basic";
		var options = new RegularExpressionOptions { BackslashPlusQuestionMark = escaped };
		var pattern = String.Concat( "a", Operator( '+', escaped ) );
		var expression = Provider( syntax ).Compile( pattern, options ).Expression!;
		using var cancellation = new CancellationTokenSource();
		cancellation.Cancel();
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => { _ = await Provider( syntax ).CompileAsync( pattern, options, cancellation.Token ); } );
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => { _ = await expression.MatchAsync( "aaa", cancellationToken: cancellation.Token ); } );
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => { _ = await expression.MatchAsync( "aaa"u8.ToArray(), cancellationToken: cancellation.Token ); } );
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => { _ = await expression.MatchAsync( RegularExpressionPreparedByteInput.Prepare( "aaa"u8.ToArray() ), cancellationToken: cancellation.Token ); } );
		var diagnostic = Provider( syntax ).Compile( @"😀\1", options ).Diagnostic!;
		Assert.Equal( RegularExpressionDiagnosticCode.InvalidBackReference, diagnostic.Code );
		Assert.Equal( 2, diagnostic.PatternIndex );
		await AssertSurfaces( expression, "aaa", [[0, 3]] );
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task ConcurrentCopiesKeepIndependentSpellingPolicies( string syntax ) {
		var options = new RegularExpressionOptions { BackslashPlusQuestionMark = true };
		var escaped = Provider( syntax ).Compile( @"a\+", options ).Expression!;
		var bare = Provider( syntax ).Compile( @"a\+", options with { BackslashPlusQuestionMark = false } ).Expression!;
		var input = RegularExpressionPreparedByteInput.Prepare( "aaa"u8.ToArray() );
		await Task.WhenAll( Enumerable.Range( 0, 32 ).Select( i => Task.Run( async () => {
			AssertSpans( i % 2 == 0 ? [[0, 3]] : [], ByteSpans( await ( i % 2 == 0 ? escaped : bare ).MatchAsync( input ) ) );
		} ) ) );
		Assert.True( options.BackslashPlusQuestionMark );
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public async Task StrictProvidersKeepTheirRequiredSpellings( bool extended ) {
		var provider = extended ? (Icod.Expressions.Posix.IPosixRegularExpressionProvider)PosixEreRegularExpressionProvider.Default : PosixBreRegularExpressionProvider.Default;
		foreach ( var operation in new[] { '+', '?' } ) {
			await AssertSurfaces( provider.Compile( String.Concat( "a", operation ) ).Expression!, extended ? "aaa" : String.Concat( "a", operation ), extended ? [[0, operation == '+' ? 3 : 1]] : [[0, 2]] );
			await AssertSurfaces( provider.Compile( String.Concat( "a", Operator( operation, true ) ) ).Expression!, String.Concat( "a", operation ), [[0, 2]] );
		}
	}

	private static Stream OpenCorpus() => typeof( GnuPlusQuestionTests ).Assembly.GetManifestResourceStream( "GnuPlusQuestionCorpus.jsonl" )
		?? throw new InvalidDataException( "Missing GNU plus/question-mark corpus." );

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
			case "bad-policy": row["backslashPlusQuestionMark"] = 1; break;
			case "missing-policy": row.AsObject().Remove( "backslashPlusQuestionMark" ); break;
			case "null-span": row["expected"]![0] = null; break;
			case "invalid-span": row["expected"]![0] = new JsonArray( 1, 0 ); break;
			case "negative-count": row["captureCount"] = -1; break;
			case "shape": row["captureCount"] = 1; break;
			case "unknown": row["extra"] = true; break;
			case "unclassified-error": row["expected"] = null; break;
			case "success-diagnostic": row["diagnostic"] = "InvalidRepetitionOperator"; row["patternIndex"] = 1; break;
			case "unknown-diagnostic": row["expected"] = null; row["diagnostic"] = "Unknown"; row["patternIndex"] = 1; break;
			case "error-position": row["expected"] = null; row["diagnostic"] = "InvalidRepetitionOperator"; row["patternIndex"] = 1000; break;
		}
		var line = row.ToJsonString();
		var json = mutation == "empty" ? "" : mutation == "duplicate" ? String.Concat( line, "\n", line ) : line;
		using var mutated = new MemoryStream( Encoding.UTF8.GetBytes( json ) );
		Assert.Throws<InvalidDataException>( () => GnuPlusQuestionCorpus.Read( mutated ) );
	}

	private static string Operator( char value, bool escaped ) => escaped ? String.Concat( "\\", value ) : value.ToString();
	private static string Group( string syntax, string text ) => syntax == "Extended" ? String.Concat( "(", text, ")" ) : String.Concat( @"\(", text, @"\)" );
	private static IRegularExpressionProvider Provider( string syntax ) => syntax switch {
		"Basic" => new GnuBasicRegularExpressionProvider( PosixCLocaleRegularExpressionCharacterClassProvider.Instance ),
		"Extended" => new GnuExtendedRegularExpressionProvider( PosixCLocaleRegularExpressionCharacterClassProvider.Instance ),
		_ => new GnuEmacsRegularExpressionProvider( PosixCLocaleRegularExpressionCharacterClassProvider.Instance )
	};
	private static IPreparedCompiledRegularExpression Prepared( ICompiledRegularExpression expression ) => Assert.IsAssignableFrom<IPreparedCompiledRegularExpression>( expression );
}
