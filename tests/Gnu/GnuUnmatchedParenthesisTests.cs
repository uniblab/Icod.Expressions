using System.Text;
using System.Text.Json.Nodes;
using Icod.CommandFramework.RegularExpressions;
using Icod.Expressions.Bre;
using Icod.Expressions.Ere;
using Icod.Expressions.Gnu.Conformance;
using Xunit;
using static Icod.Expressions.Tests.Conformance.PosixMatchAssertions;

namespace Icod.Expressions.Tests.Gnu;

public sealed class GnuUnmatchedParenthesisTests {
	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task ExplicitPoliciesOverrideEveryProvider( string syntax ) {
		var literal = syntax != "Extended";
		var result = Provider( syntax ).Compile( Close( syntax == "Extended" ), new() { UnmatchedRightParenIsLiteral = literal } );
		if ( literal ) {
			Assert.True( result.IsSuccess, result.Diagnostic?.Message );
			await AssertSurfaces( result.Expression!, ")", [[0, 1]] );
		} else {
			Assert.False( result.IsSuccess );
			Assert.Equal( RegularExpressionDiagnosticCode.UnmatchedClosingSubexpression, result.Diagnostic!.Code );
			Assert.Equal( 0, result.Diagnostic.PatternIndex );
		}
	}

	private static readonly IReadOnlyList<GnuUnmatchedParenthesisCase> Corpus = GnuUnmatchedParenthesisCorpus.Read( OpenCorpus() );
	public static IEnumerable<object[]> CaseIds() => Corpus.Select( item => new object[] { item.Id } );

	[Theory]
	[MemberData( nameof( CaseIds ) )]
	public async Task ProvidersMatchTheClassifiedCorpus( string id ) {
		var item = Assert.Single( Corpus, row => row.Id == id );
		var result = await Provider( item.Syntax ).CompileAsync( item.Pattern, new() {
			UnmatchedRightParenIsLiteral = item.UnmatchedRightParenIsLiteral, BareGroupParentheses = item.BareGroupParentheses,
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
		Assert.Null( options.UnmatchedRightParenIsLiteral );
		Assert.Null( RegularExpressionOptions.GnuExprCompatibility.UnmatchedRightParenIsLiteral );
		Assert.Null( RegularExpressionOptions.GnuExtendedCompatibility.UnmatchedRightParenIsLiteral );
		Assert.Null( RegularExpressionOptions.GnuEmacsCompatibility.UnmatchedRightParenIsLiteral );
		var literal = options with { UnmatchedRightParenIsLiteral = true };
		Assert.True( literal.UnmatchedRightParenIsLiteral );
		Assert.False( ( literal with { UnmatchedRightParenIsLiteral = false } ).UnmatchedRightParenIsLiteral );
		Assert.Null( ( literal with { UnmatchedRightParenIsLiteral = null } ).UnmatchedRightParenIsLiteral );
		Assert.Null( options.UnmatchedRightParenIsLiteral );
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public void LiteralRepetitionAgreesWithIndependentSearch( string syntax ) {
		foreach ( var bare in new[] { false, true } ) {
			var expression = Provider( syntax ).Compile( String.Concat( Close( bare ), "*b" ), new() { BareGroupParentheses = bare, UnmatchedRightParenIsLiteral = true } ).Expression!;
			for ( var length = 0; length <= 6; length++ ) {
				for ( var bits = 0; bits < 1 << length; bits++ ) {
					var input = String.Concat( Enumerable.Range( 0, length ).Select( i => ( bits & ( 1 << i ) ) == 0 ? ")" : "b" ) );
					var prepared = PreparedRegexInput.Prepare( input );
					for ( var start = 0; start <= input.Length; start++ ) {
						foreach ( var atStart in new[] { false, true } ) {
							int[][] expected = [];
							for ( var candidate = start; candidate < input.Length; candidate++ ) {
								var end = candidate;
								while ( end < input.Length && input[end] == ')' ) { end++; }
								if ( end < input.Length && input[end] == 'b' ) { expected = [[candidate, end + 1]]; break; }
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

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task InactiveClosersAndBracketMembersStayLiteral( string syntax ) {
		foreach ( var bare in new[] { false, true } ) {
			foreach ( var policy in new bool?[] { null, false, true } ) {
				var options = new RegularExpressionOptions { BareGroupParentheses = bare, UnmatchedRightParenIsLiteral = policy };
				var inactive = Provider( syntax ).Compile( Close( !bare ), options ).Expression!;
				Assert.Equal( 0, inactive.CaptureCount );
				await AssertSurfaces( inactive, ")", [[0, 1]] );
				await AssertSurfaces( Provider( syntax ).Compile( String.Concat( Close( !bare ), "*" ), options ).Expression!, ")))", [[0, 3]] );
				await AssertSurfaces( Provider( syntax ).Compile( "[)]", options ).Expression!, ")", [[0, 1]] );
			}
		}
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task MatchedClosersKeepGroupsAndReferenceScopes( string syntax ) {
		foreach ( var bare in new[] { false, true } ) {
			foreach ( var literal in new[] { false, true } ) {
				var options = new RegularExpressionOptions { BareGroupParentheses = bare, UnmatchedRightParenIsLiteral = literal };
				var pattern = String.Concat( Group( bare, "a" ), @"\1" );
				var expression = Provider( syntax ).Compile( pattern, options ).Expression!;
				Assert.Equal( 1, expression.CaptureCount );
				await AssertSurfaces( expression, "aa", [[0, 2], [0, 1]] );
				var suppressed = Provider( syntax ).Compile( pattern, options with { SuppressCaptures = true } ).Expression!;
				Assert.Equal( 1, suppressed.CaptureCount );
				await AssertSurfaces( suppressed, "aa", [[0, 2]] );
				var nested = Provider( syntax ).Compile( String.Concat( Group( bare, String.Concat( Group( bare, "a" ), "b" ) ), @"\2\1" ), options ).Expression!;
				await AssertSurfaces( nested, "abaab", [[0, 5], [0, 2], [0, 1]] );
			}
		}
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task OtherSyntaxAndAnchorContextsCompose( string syntax ) {
		foreach ( var bare in new[] { false, true } ) {
			var options = new RegularExpressionOptions { BareGroupParentheses = bare, UnmatchedRightParenIsLiteral = true };
			foreach ( var bareBar in new[] { false, true } ) {
				await AssertSurfaces( Provider( syntax ).Compile( String.Concat( Close( bare ), bareBar ? "|" : @"\|", "a" ), options with { BareAlternationBar = bareBar } ).Expression!, "a", [[0, 1]] );
			}
			await AssertSurfaces( Provider( syntax ).Compile( String.Concat( Close( bare ), "\na" ), options with { NewlineIsAlternation = true, LimitedOperators = true } ).Expression!, "a", [[0, 1]] );
			await AssertSurfaces( Provider( syntax ).Compile( String.Concat( Group( bare, "a$" ), Close( bare ) ), options ).Expression!, "a)", [] );
			var literalDollar = String.Concat( Group( bare, "a" ), "$", Close( bare ) );
			await AssertSurfaces( Provider( syntax ).Compile( literalDollar, options ).Expression!, "a$)", [[0, 3], [0, 1]] );
			await AssertSurfaces( Provider( syntax ).Compile( literalDollar, options with { ContextIndependentAnchors = true } ).Expression!, "a$)", [] );
			foreach ( var escapedPlus in new[] { false, true } ) {
				await AssertSurfaces( Provider( syntax ).Compile( String.Concat( Close( bare ), escapedPlus ? @"\+" : "+" ), options with { BackslashPlusQuestionMark = escapedPlus } ).Expression!, ")))", [[0, 3]] );
			}
			foreach ( var bareBraces in new[] { false, true } ) {
				await AssertSurfaces( Provider( syntax ).Compile( String.Concat( Close( bare ), bareBraces ? "{2}" : @"\{2\}" ), options with { BareIntervalBraces = bareBraces } ).Expression!, "))", [[0, 2]] );
			}
		}
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task ValuesAndCoordinatesRetainOriginalInput( string syntax ) {
		const string input = "xzz😀a)";
		var bare = syntax != "Extended";
		var expression = Provider( syntax ).Compile( String.Concat( "zz😀", Group( bare, "a" ), Close( bare ) ), new() { BareGroupParentheses = bare, UnmatchedRightParenIsLiteral = true } ).Expression!;
		foreach ( var result in new[] { expression.Match( input ), await expression.MatchAsync( input ), Prepared( expression ).MatchPrepared( PreparedRegexInput.Prepare( input ), new RegularExpressionMatchOptions() ) } ) {
			AssertSpans( [[1, 7], [5, 6]], TextSpans( result ) );
			Assert.Equal( "zz😀a)", result.Match!.Value );
			Assert.Equal( "a", result.Match.Captures[0].Value );
		}
		var bytes = Encoding.UTF8.GetBytes( input );
		var decoding = new RegularExpressionInputOptions { DecodingMode = Icod.CommandFramework.Text.TextDecodingMode.Utf8 };
		var prepared = RegularExpressionPreparedByteInput.Prepare( bytes, decoding );
		foreach ( var result in new[] { expression.Match( bytes, decoding ), await expression.MatchAsync( bytes, decoding ), expression.Match( prepared ), await expression.MatchAsync( prepared ) } ) {
			AssertSpans( [[1, 9], [7, 8]], ByteSpans( result ) );
			Assert.Equal( Encoding.UTF8.GetBytes( "zz😀a)" ), result.Match!.Value.ToArray() );
			Assert.Equal( "a"u8.ToArray(), result.Match.Captures[0].Value.ToArray() );
		}
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task EquivalentLiteralsKeepExactWorkBudgets( string syntax ) {
		var failures = 0;
		var successes = 0;
		foreach ( var bare in new[] { false, true } ) {
			for ( var budget = 1; budget <= 64; budget++ ) {
				var options = new RegularExpressionOptions { BareGroupParentheses = bare, UnmatchedRightParenIsLiteral = false, MaximumMatchStates = budget };
				var baseline = Provider( syntax ).Compile( String.Concat( Group( bare, "a" ), Close( !bare ), @"*\1" ), options ).Expression!;
				var expression = Provider( syntax ).Compile( String.Concat( Group( bare, "a" ), Close( bare ), @"*\1" ), options with { UnmatchedRightParenIsLiteral = true } ).Expression!;
				var expected = baseline.Match( "xa))a" );
				var actual = expression.Match( "xa))a" );
				Assert.Equal( expected.IsSuccess, actual.IsSuccess );
				Assert.Equal( expected.Diagnostic?.Code, actual.Diagnostic?.Code );
				if ( actual.IsSuccess ) { successes++; await AssertSurfaces( expression, "xa))a", TextSpans( expected ) ); }
				else {
					failures++;
					Assert.Equal( RegularExpressionDiagnosticCode.MatchResourceLimitExceeded, actual.Diagnostic!.Code );
					Assert.Equal( expected.Diagnostic!.Code, expression.Match( "xa))a"u8.ToArray() ).Diagnostic!.Code );
					Assert.Equal( expected.Diagnostic.Code, expression.Match( RegularExpressionPreparedByteInput.Prepare( "xa))a"u8.ToArray() ) ).Diagnostic!.Code );
				}
			}
		}
		Assert.True( failures > 0 && successes > 0 );
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public void RejectedTokensKeepOriginalDiagnosticsAndNoCaptureNumbers( string syntax ) {
		foreach ( var bare in new[] { false, true } ) {
			var options = new RegularExpressionOptions { BareGroupParentheses = bare, UnmatchedRightParenIsLiteral = false };
			var rejected = Provider( syntax ).Compile( String.Concat( "😀a", Close( bare ) ), options ).Diagnostic!;
			Assert.Equal( RegularExpressionDiagnosticCode.UnmatchedClosingSubexpression, rejected.Code );
			Assert.Equal( 3, rejected.PatternIndex );
			var literal = options with { UnmatchedRightParenIsLiteral = true };
			Assert.Equal( 0, Provider( syntax ).Compile( Close( bare ), literal ).Expression!.CaptureCount );
			var reference = Provider( syntax ).Compile( String.Concat( Close( bare ), @"\1" ), literal ).Diagnostic!;
			Assert.Equal( RegularExpressionDiagnosticCode.InvalidBackReference, reference.Code );
			Assert.Equal( Close( bare ).Length, reference.PatternIndex );
			var missing = Provider( syntax ).Compile( String.Concat( bare ? "(" : @"\(", "a" ), literal ).Diagnostic!;
			Assert.Equal( RegularExpressionDiagnosticCode.UnterminatedSubexpression, missing.Code );
			Assert.Equal( 0, missing.PatternIndex );
		}
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task OnlyMatchedGroupsChargeGroupNestingDepth( string syntax ) {
		foreach ( var bare in new[] { false, true } ) {
			var options = new RegularExpressionOptions { BareGroupParentheses = bare, UnmatchedRightParenIsLiteral = true, MaximumNestingDepth = 1 };
			var closer = Close( bare );
			await AssertSurfaces( Provider( syntax ).Compile( String.Concat( closer, closer, closer ), options ).Expression!, ")))", [[0, 3]] );
			await AssertSurfaces( Provider( syntax ).Compile( String.Concat( Group( bare, "a" ), closer ), options ).Expression!, "a)", [[0, 2], [0, 1]] );
			var nested = Provider( syntax ).Compile( Group( bare, Group( bare, "a" ) ), options ).Diagnostic!;
			Assert.Equal( RegularExpressionDiagnosticCode.NestingDepthExceeded, nested.Code );
			Assert.Equal( bare ? 1 : 2, nested.PatternIndex );
		}
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task CancellationLeavesLiteralExpressionsReusable( string syntax ) {
		var options = new RegularExpressionOptions { UnmatchedRightParenIsLiteral = true };
		var pattern = String.Concat( Close( syntax == "Extended" ), "*b" );
		var expression = Provider( syntax ).Compile( pattern, options ).Expression!;
		using var cancellation = new CancellationTokenSource();
		cancellation.Cancel();
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => { _ = await Provider( syntax ).CompileAsync( pattern, options, cancellation.Token ); } );
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => { _ = await expression.MatchAsync( ")b", cancellationToken: cancellation.Token ); } );
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => { _ = await expression.MatchAsync( ")b"u8.ToArray(), cancellationToken: cancellation.Token ); } );
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => { _ = await expression.MatchAsync( RegularExpressionPreparedByteInput.Prepare( ")b"u8.ToArray() ), cancellationToken: cancellation.Token ); } );
		await AssertSurfaces( expression, ")b", [[0, 2]] );
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task ConcurrentCopiesKeepIndependentClosingPolicies( string syntax ) {
		var options = new RegularExpressionOptions { BareGroupParentheses = false, UnmatchedRightParenIsLiteral = true };
		var escaped = Provider( syntax ).Compile( @"\)", options ).Expression!;
		var inactive = Provider( syntax ).Compile( ")", options with { UnmatchedRightParenIsLiteral = false } ).Expression!;
		var input = RegularExpressionPreparedByteInput.Prepare( ")"u8.ToArray() );
		await Task.WhenAll( Enumerable.Range( 0, 32 ).Select( i => Task.Run( async () => {
			AssertSpans( [[0, 1]], ByteSpans( await ( i % 2 == 0 ? escaped : inactive ).MatchAsync( input ) ) );
			Assert.False( Provider( syntax ).Compile( @"\)", options with { UnmatchedRightParenIsLiteral = false } ).IsSuccess );
		} ) ) );
		Assert.True( options.UnmatchedRightParenIsLiteral );
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public async Task StrictProvidersKeepTheirRequiredClosingPolicies( bool extended ) {
		var provider = extended ? (Icod.Expressions.Posix.IPosixRegularExpressionProvider)PosixEreRegularExpressionProvider.Default : PosixBreRegularExpressionProvider.Default;
		await AssertSurfaces( provider.Compile( ")" ).Expression!, ")", [[0, 1]] );
		var escaped = provider.Compile( @"\)" );
		if ( extended ) { await AssertSurfaces( escaped.Expression!, ")", [[0, 1]] ); }
		else { Assert.Equal( RegularExpressionDiagnosticCode.UnmatchedClosingSubexpression, escaped.Diagnostic!.Code ); }
		await AssertSurfaces( provider.Compile( Group( extended, "a" ) ).Expression!, "a", [[0, 1], [0, 1]] );
	}

	private static Stream OpenCorpus() => typeof( GnuUnmatchedParenthesisTests ).Assembly.GetManifestResourceStream( "GnuUnmatchedParenthesisCorpus.jsonl" )
		?? throw new InvalidDataException( "Missing GNU unmatched-parenthesis corpus." );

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
			case "bad-policy": row["unmatchedRightParenIsLiteral"] = 1; break;
			case "missing-policy": row.AsObject().Remove( "unmatchedRightParenIsLiteral" ); break;
			case "null-span": row["expected"]![0] = null; break;
			case "invalid-span": row["expected"]![0] = new JsonArray( 1, 0 ); break;
			case "negative-count": row["captureCount"] = -1; break;
			case "shape": row["captureCount"] = row["captureCount"]!.GetValue<int>() + 1; break;
			case "unknown": row["extra"] = true; break;
			case "unclassified-error": row["expected"] = null; break;
			case "success-diagnostic": row["diagnostic"] = "UnmatchedClosingSubexpression"; row["patternIndex"] = 1; break;
			case "unknown-diagnostic": row["expected"] = null; row["diagnostic"] = "Unknown"; row["patternIndex"] = 1; break;
			case "error-position": row["expected"] = null; row["diagnostic"] = "UnmatchedClosingSubexpression"; row["patternIndex"] = 1000; break;
		}
		var line = row.ToJsonString();
		var json = mutation == "empty" ? "" : mutation == "duplicate" ? String.Concat( line, "\n", line ) : line;
		using var mutated = new MemoryStream( Encoding.UTF8.GetBytes( json ) );
		Assert.Throws<InvalidDataException>( () => GnuUnmatchedParenthesisCorpus.Read( mutated ) );
	}

	private static string Close( bool bare ) => bare ? ")" : @"\)";
	private static string Group( bool bare, string text ) => bare ? String.Concat( "(", text, ")" ) : String.Concat( @"\(", text, @"\)" );
	private static IRegularExpressionProvider Provider( string syntax ) => syntax switch {
		"Basic" => new GnuBasicRegularExpressionProvider( PosixCLocaleRegularExpressionCharacterClassProvider.Instance ),
		"Extended" => new GnuExtendedRegularExpressionProvider( PosixCLocaleRegularExpressionCharacterClassProvider.Instance ),
		_ => new GnuEmacsRegularExpressionProvider( PosixCLocaleRegularExpressionCharacterClassProvider.Instance )
	};
	private static IPreparedCompiledRegularExpression Prepared( ICompiledRegularExpression expression ) => Assert.IsAssignableFrom<IPreparedCompiledRegularExpression>( expression );
}
