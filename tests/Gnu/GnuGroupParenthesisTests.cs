using System.Text;
using System.Text.Json.Nodes;
using Icod.CommandFramework.RegularExpressions;
using Icod.Expressions.Bre;
using Icod.Expressions.Ere;
using Icod.Expressions.Gnu.Conformance;
using Xunit;
using static Icod.Expressions.Tests.Conformance.PosixMatchAssertions;

namespace Icod.Expressions.Tests.Gnu;

public sealed class GnuGroupParenthesisTests {
	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task ExplicitPoliciesOverrideEveryProvider( string syntax ) {
		var bare = syntax != "Extended";
		var result = Provider( syntax ).Compile( Group( bare, "ab" ), new() { BareGroupParentheses = bare } );
		Assert.True( result.IsSuccess, result.Diagnostic?.Message );
		Assert.Equal( 1, result.Expression!.CaptureCount );
		await AssertSurfaces( result.Expression, "ab", [[0, 2], [0, 2]] );
	}

	private static readonly IReadOnlyList<GnuGroupParenthesisCase> Corpus = GnuGroupParenthesisCorpus.Read( OpenCorpus() );
	public static IEnumerable<object[]> CaseIds() => Corpus.Select( item => new object[] { item.Id } );

	[Theory]
	[MemberData( nameof( CaseIds ) )]
	public async Task ProvidersMatchTheClassifiedCorpus( string id ) {
		var item = Assert.Single( Corpus, row => row.Id == id );
		var result = await Provider( item.Syntax ).CompileAsync( item.Pattern, new() {
			BareGroupParentheses = item.BareGroupParentheses, SuppressCaptures = item.SuppressCaptures,
			NewlineIsAlternation = item.NewlineIsAlternation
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
		Assert.Null( options.BareGroupParentheses );
		Assert.Null( RegularExpressionOptions.GnuExprCompatibility.BareGroupParentheses );
		Assert.Null( RegularExpressionOptions.GnuExtendedCompatibility.BareGroupParentheses );
		Assert.Null( RegularExpressionOptions.GnuEmacsCompatibility.BareGroupParentheses );
		var bare = options with { BareGroupParentheses = true };
		Assert.True( bare.BareGroupParentheses );
		Assert.False( ( bare with { BareGroupParentheses = false } ).BareGroupParentheses );
		Assert.Null( ( bare with { BareGroupParentheses = null } ).BareGroupParentheses );
		Assert.Null( options.BareGroupParentheses );
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public void GroupCapturesAgreeWithIndependentSearch( string syntax ) {
		foreach ( var bare in new[] { false, true } ) {
			var expression = Provider( syntax ).Compile( String.Concat( Group( bare, "a*" ), "b" ), new() { BareGroupParentheses = bare } ).Expression!;
			for ( var length = 0; length <= 6; length++ ) {
				for ( var bits = 0; bits < 1 << length; bits++ ) {
					var input = String.Concat( Enumerable.Range( 0, length ).Select( i => ( bits & ( 1 << i ) ) == 0 ? "a" : "b" ) );
					var prepared = PreparedRegexInput.Prepare( input );
					for ( var start = 0; start <= input.Length; start++ ) {
						foreach ( var atStart in new[] { false, true } ) {
							int[][] expected = [];
							for ( var candidate = start; candidate < input.Length; candidate++ ) {
								var end = candidate;
								while ( end < input.Length && input[end] == 'a' ) { end++; }
								if ( end < input.Length && input[end] == 'b' ) { expected = [[candidate, end + 1], [candidate, end]]; break; }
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
	public async Task InactiveAndMixedParenthesesRetainLiteralBinding( string syntax ) {
		foreach ( var bare in new[] { false, true } ) {
			var options = new RegularExpressionOptions { BareGroupParentheses = bare };
			var literal = Provider( syntax ).Compile( Group( !bare, "a" ), options ).Expression!;
			Assert.Equal( 0, literal.CaptureCount );
			await AssertSurfaces( literal, "(a)", [[0, 3]] );
			await AssertSurfaces( Provider( syntax ).Compile( String.Concat( Group( !bare, "a" ), "*" ), options ).Expression!, "(a)))", [[0, 5]] );
			await AssertSurfaces( Provider( syntax ).Compile( Group( !bare, "a*" ), options ).Expression!, "(aaa)", [[0, 5]] );
			var mixed = Provider( syntax ).Compile( Group( bare, Group( !bare, "a" ) ), options ).Expression!;
			Assert.Equal( 1, mixed.CaptureCount );
			await AssertSurfaces( mixed, "(a)", [[0, 3], [0, 3]] );
			await AssertSurfaces( Provider( syntax ).Compile( "[()]", options ).Expression!, ")", [[0, 1]] );
		}
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task OtherOperatorsAndCaptureControlsCompose( string syntax ) {
		foreach ( var bare in new[] { false, true } ) {
			var options = new RegularExpressionOptions { BareGroupParentheses = bare };
			var pattern = String.Concat( Group( bare, "ab" ), @"\1" );
			await AssertSurfaces( Provider( syntax ).Compile( pattern, options ).Expression!, "abab", [[0, 4], [0, 2]] );
			var suppressed = Provider( syntax ).Compile( pattern, options with { SuppressCaptures = true } ).Expression!;
			Assert.Equal( 1, suppressed.CaptureCount );
			await AssertSurfaces( suppressed, "abab", [[0, 4]] );
			await AssertSurfaces( Provider( syntax ).Compile( pattern, options with { DisableBackReferences = true } ).Expression!, "ab1", [[0, 3], [0, 2]] );
			await AssertSurfaces( Provider( syntax ).Compile( pattern, options with { IgnoreCase = true } ).Expression!, "abAB", [[0, 4], [0, 2]] );
			await AssertSurfaces( Provider( syntax ).Compile( Group( bare, "[[:digit:]]" ), options ).Expression!, "1", [[0, 1], [0, 1]] );
			await AssertSurfaces( Provider( syntax ).Compile( Group( bare, String.Concat( "a", syntax == "Extended" ? "|" : @"\|", "b" ) ), options ).Expression!, "b", [[0, 1], [0, 1]] );
			await AssertSurfaces( Provider( syntax ).Compile( Group( bare, "a\nb" ), options with { NewlineIsAlternation = true, LimitedOperators = true } ).Expression!, "b", [[0, 1], [0, 1]] );
			foreach ( var escapedPlus in new[] { false, true } ) {
				await AssertSurfaces( Provider( syntax ).Compile( String.Concat( Group( bare, "a" ), escapedPlus ? @"\+" : "+" ), options with { BackslashPlusQuestionMark = escapedPlus } ).Expression!, "aaa", [[0, 3], [2, 3]] );
			}
			foreach ( var bareBraces in new[] { false, true } ) {
				await AssertSurfaces( Provider( syntax ).Compile( String.Concat( Group( bare, "a" ), bareBraces ? "{2}" : @"\{2\}" ), options with { BareIntervalBraces = bareBraces } ).Expression!, "aa", [[0, 2], [1, 2]] );
			}
		}
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task CaptureNumberingAndClosedReferenceScopesRemainStable( string syntax ) {
		foreach ( var bare in new[] { false, true } ) {
			var options = new RegularExpressionOptions { BareGroupParentheses = bare };
			var nested = Provider( syntax ).Compile( String.Concat( Group( bare, String.Concat( Group( bare, "a" ), "b" ) ), @"\2\1" ), options ).Expression!;
			Assert.Equal( 2, nested.CaptureCount );
			await AssertSurfaces( nested, "abaab", [[0, 5], [0, 2], [0, 1]] );
			var letters = "abcdefghi";
			var pattern = String.Concat( String.Concat( letters.Select( c => Group( bare, c.ToString() ) ) ), @"\1\2\3\4\5\6\7\8\9" );
			var nine = Provider( syntax ).Compile( pattern, options ).Expression!;
			Assert.Equal( 9, nine.CaptureCount );
			int[][] expected = [[0, 18], ..Enumerable.Range( 0, 9 ).Select( i => new[] { i, i + 1 } )];
			await AssertSurfaces( nine, String.Concat( letters, letters ), expected );
			var self = Provider( syntax ).Compile( Group( bare, @"a\1" ), options ).Diagnostic!;
			Assert.Equal( RegularExpressionDiagnosticCode.InvalidBackReference, self.Code );
			Assert.Equal( ( bare ? 1 : 2 ) + 1, self.PatternIndex );
		}
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task ValuesAndCoordinatesRetainOriginalInput( string syntax ) {
		const string input = "xzz😀aab";
		var bare = syntax != "Extended";
		var expression = Provider( syntax ).Compile( String.Concat( "zz😀", Group( bare, "aa" ), "b" ), new() { BareGroupParentheses = bare } ).Expression!;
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
			var baseline = Provider( syntax ).Compile( String.Concat( Group( normal, "a*" ), @"\1b" ), options ).Expression!;
			var expression = Provider( syntax ).Compile( String.Concat( Group( !normal, "a*" ), @"\1b" ), options with { BareGroupParentheses = !normal } ).Expression!;
			var expected = baseline.Match( "xaab" );
			var actual = expression.Match( "xaab" );
			Assert.Equal( expected.IsSuccess, actual.IsSuccess );
			Assert.Equal( expected.Diagnostic?.Code, actual.Diagnostic?.Code );
			if ( actual.IsSuccess ) { successes++; await AssertSurfaces( expression, "xaab", TextSpans( expected ) ); }
			else {
				failures++;
				Assert.Equal( RegularExpressionDiagnosticCode.MatchResourceLimitExceeded, actual.Diagnostic!.Code );
				Assert.Equal( expected.Diagnostic!.Code, expression.Match( "xaab"u8.ToArray() ).Diagnostic!.Code );
				Assert.Equal( expected.Diagnostic.Code, expression.Match( RegularExpressionPreparedByteInput.Prepare( "xaab"u8.ToArray() ) ).Diagnostic!.Code );
			}
		}
		Assert.True( failures > 0 && successes > 0 );
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task UnmatchedParenthesesRetainProfilePolicies( string syntax ) {
		foreach ( var bare in new[] { false, true } ) {
			var options = new RegularExpressionOptions { BareGroupParentheses = bare };
			var open = bare ? "(" : @"\(";
			var close = bare ? ")" : @"\)";
			var missing = Provider( syntax ).Compile( String.Concat( "😀", open, "a" ), options ).Diagnostic!;
			Assert.Equal( RegularExpressionDiagnosticCode.UnterminatedSubexpression, missing.Code );
			Assert.Equal( 2, missing.PatternIndex );
			foreach ( var permissive in new[] { false, true } ) {
				var result = Provider( syntax ).Compile( String.Concat( "😀", close ), options with { AllowInvalidRepetitionOperators = permissive } );
				if ( syntax == "Extended" ) {
					Assert.True( result.IsSuccess );
					Assert.Equal( "😀)", result.Expression!.Match( "😀)" ).Match!.Value );
				} else {
					Assert.Equal( RegularExpressionDiagnosticCode.UnmatchedClosingSubexpression, result.Diagnostic!.Code );
					Assert.Equal( 2, result.Diagnostic.PatternIndex );
				}
			}
			await AssertSurfaces( Provider( syntax ).Compile( Group( bare, "a" ), options ).Expression!, "a", [[0, 1], [0, 1]] );
		}
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task OnlyActiveGroupsChargeNestingDepth( string syntax ) {
		foreach ( var bare in new[] { false, true } ) {
			var options = new RegularExpressionOptions { BareGroupParentheses = bare, MaximumNestingDepth = 1 };
			var nested = Provider( syntax ).Compile( Group( bare, Group( bare, "a" ) ), options ).Diagnostic!;
			Assert.Equal( RegularExpressionDiagnosticCode.NestingDepthExceeded, nested.Code );
			Assert.Equal( bare ? 1 : 2, nested.PatternIndex );
			var literal = Provider( syntax ).Compile( Group( !bare, Group( !bare, "a" ) ), options ).Expression!;
			Assert.Equal( 0, literal.CaptureCount );
			await AssertSurfaces( literal, "((a))", [[0, 5]] );
			var mixed = Provider( syntax ).Compile( Group( bare, Group( !bare, "a" ) ), options ).Expression!;
			await AssertSurfaces( mixed, "(a)", [[0, 3], [0, 3]] );
		}
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task CancellationAndDiagnosticsRemainReusable( string syntax ) {
		var bare = syntax != "Extended";
		var options = new RegularExpressionOptions { BareGroupParentheses = bare };
		var pattern = Group( bare, "aa" );
		var expression = Provider( syntax ).Compile( pattern, options ).Expression!;
		using var cancellation = new CancellationTokenSource();
		cancellation.Cancel();
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => { _ = await Provider( syntax ).CompileAsync( pattern, options, cancellation.Token ); } );
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => { _ = await expression.MatchAsync( "aaa", cancellationToken: cancellation.Token ); } );
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => { _ = await expression.MatchAsync( "aaa"u8.ToArray(), cancellationToken: cancellation.Token ); } );
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => { _ = await expression.MatchAsync( RegularExpressionPreparedByteInput.Prepare( "aaa"u8.ToArray() ), cancellationToken: cancellation.Token ); } );
		var invalid = Provider( syntax ).Compile( @"😀\1", options ).Diagnostic!;
		Assert.Equal( RegularExpressionDiagnosticCode.InvalidBackReference, invalid.Code );
		Assert.Equal( 2, invalid.PatternIndex );
		await AssertSurfaces( expression, "aaa", [[0, 2], [0, 2]] );
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task ConcurrentCopiesKeepIndependentSpellingPolicies( string syntax ) {
		var options = new RegularExpressionOptions { BareGroupParentheses = false };
		var escaped = Provider( syntax ).Compile( @"\(aa\)", options ).Expression!;
		var bare = Provider( syntax ).Compile( @"\(aa\)", options with { BareGroupParentheses = true } ).Expression!;
		var input = RegularExpressionPreparedByteInput.Prepare( "aaa"u8.ToArray() );
		await Task.WhenAll( Enumerable.Range( 0, 32 ).Select( i => Task.Run( async () => {
			AssertSpans( i % 2 == 0 ? [[0, 2], [0, 2]] : [], ByteSpans( await ( i % 2 == 0 ? escaped : bare ).MatchAsync( input ) ) );
		} ) ) );
		Assert.False( options.BareGroupParentheses );
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public async Task StrictProvidersKeepTheirRequiredSpellings( bool extended ) {
		var provider = extended ? (Icod.Expressions.Posix.IPosixRegularExpressionProvider)PosixEreRegularExpressionProvider.Default : PosixBreRegularExpressionProvider.Default;
		var active = provider.Compile( Group( extended, "aa" ) ).Expression!;
		Assert.Equal( 1, active.CaptureCount );
		await AssertSurfaces( active, "aaa", [[0, 2], [0, 2]] );
		var literal = provider.Compile( Group( !extended, "aa" ) ).Expression!;
		Assert.Equal( 0, literal.CaptureCount );
		await AssertSurfaces( literal, "(aa)", [[0, 4]] );
	}

	private static Stream OpenCorpus() => typeof( GnuGroupParenthesisTests ).Assembly.GetManifestResourceStream( "GnuGroupParenthesisCorpus.jsonl" )
		?? throw new InvalidDataException( "Missing GNU group-parenthesis corpus." );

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
			case "bad-policy": row["bareGroupParentheses"] = 1; break;
			case "missing-policy": row.AsObject().Remove( "bareGroupParentheses" ); break;
			case "null-span": row["expected"]![0] = null; break;
			case "invalid-span": row["expected"]![0] = new JsonArray( 1, 0 ); break;
			case "negative-count": row["captureCount"] = -1; break;
			case "shape": row["captureCount"] = row["captureCount"]!.GetValue<int>() + 1; break;
			case "unknown": row["extra"] = true; break;
			case "unclassified-error": row["expected"] = null; break;
			case "success-diagnostic": row["diagnostic"] = "UnterminatedSubexpression"; row["patternIndex"] = 1; break;
			case "unknown-diagnostic": row["expected"] = null; row["diagnostic"] = "Unknown"; row["patternIndex"] = 1; break;
			case "error-position": row["expected"] = null; row["diagnostic"] = "UnmatchedClosingSubexpression"; row["patternIndex"] = 1000; break;
		}
		var line = row.ToJsonString();
		var json = mutation == "empty" ? "" : mutation == "duplicate" ? String.Concat( line, "\n", line ) : line;
		using var mutated = new MemoryStream( Encoding.UTF8.GetBytes( json ) );
		Assert.Throws<InvalidDataException>( () => GnuGroupParenthesisCorpus.Read( mutated ) );
	}

	private static string Group( bool bare, string text ) => bare ? String.Concat( "(", text, ")" ) : String.Concat( @"\(", text, @"\)" );
	private static IRegularExpressionProvider Provider( string syntax ) => syntax switch {
		"Basic" => new GnuBasicRegularExpressionProvider( PosixCLocaleRegularExpressionCharacterClassProvider.Instance ),
		"Extended" => new GnuExtendedRegularExpressionProvider( PosixCLocaleRegularExpressionCharacterClassProvider.Instance ),
		_ => new GnuEmacsRegularExpressionProvider( PosixCLocaleRegularExpressionCharacterClassProvider.Instance )
	};
	private static IPreparedCompiledRegularExpression Prepared( ICompiledRegularExpression expression ) => Assert.IsAssignableFrom<IPreparedCompiledRegularExpression>( expression );
}
