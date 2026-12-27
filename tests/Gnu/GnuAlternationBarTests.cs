using System.Text;
using System.Text.Json.Nodes;
using Icod.CommandFramework.RegularExpressions;
using Icod.Expressions.Bre;
using Icod.Expressions.Ere;
using Icod.Expressions.Gnu.Conformance;
using Xunit;
using static Icod.Expressions.Tests.Conformance.PosixMatchAssertions;

namespace Icod.Expressions.Tests.Gnu;

public sealed class GnuAlternationBarTests {
	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task ExplicitPoliciesOverrideEveryProvider( string syntax ) {
		var bare = syntax != "Extended";
		var result = Provider( syntax ).Compile( String.Concat( "a", Bar( bare ), "b" ), new() { BareAlternationBar = bare } );
		Assert.True( result.IsSuccess, result.Diagnostic?.Message );
		await AssertSurfaces( result.Expression!, "b", [[0, 1]] );
	}

	private static readonly IReadOnlyList<GnuAlternationBarCase> Corpus = GnuAlternationBarCorpus.Read( OpenCorpus() );
	public static IEnumerable<object[]> CaseIds() => Corpus.Select( item => new object[] { item.Id } );

	[Theory]
	[MemberData( nameof( CaseIds ) )]
	public async Task ProvidersMatchTheClassifiedCorpus( string id ) {
		var item = Assert.Single( Corpus, row => row.Id == id );
		var result = await Provider( item.Syntax ).CompileAsync( item.Pattern, new() {
			BareAlternationBar = item.BareAlternationBar, LimitedOperators = item.LimitedOperators,
			NewlineIsAlternation = item.NewlineIsAlternation
		} );
		Assert.True( result.IsSuccess, result.Diagnostic?.Message );
		Assert.Equal( item.Pattern, result.Expression!.Pattern );
		Assert.Equal( item.CaptureCount, result.Expression.CaptureCount );
		await AssertSurfaces( result.Expression, item.Input, item.Expected );
	}

	[Fact]
	public void OptionsPreserveProviderDefaults() {
		var options = new RegularExpressionOptions();
		Assert.Null( options.BareAlternationBar );
		Assert.Null( RegularExpressionOptions.GnuExprCompatibility.BareAlternationBar );
		Assert.Null( RegularExpressionOptions.GnuExtendedCompatibility.BareAlternationBar );
		Assert.Null( RegularExpressionOptions.GnuEmacsCompatibility.BareAlternationBar );
		var bare = options with { BareAlternationBar = true };
		Assert.True( bare.BareAlternationBar );
		Assert.False( ( bare with { BareAlternationBar = false } ).BareAlternationBar );
		Assert.Null( ( bare with { BareAlternationBar = null } ).BareAlternationBar );
		Assert.Null( options.BareAlternationBar );
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public void AlternativesAgreeWithIndependentLiteralSearch( string syntax ) {
		foreach ( var bare in new[] { false, true } ) {
			foreach ( var branches in new[] { new[] { "a", "aa" }, new[] { "ab", "b" }, new[] { "", "aa" } } ) {
				var expression = Provider( syntax ).Compile( String.Join( Bar( bare ), branches ), new() { BareAlternationBar = bare } ).Expression!;
				for ( var length = 0; length <= 6; length++ ) {
					for ( var bits = 0; bits < 1 << length; bits++ ) {
						var input = String.Concat( Enumerable.Range( 0, length ).Select( i => ( bits & ( 1 << i ) ) == 0 ? "a" : "b" ) );
						var prepared = PreparedRegexInput.Prepare( input );
						for ( var start = 0; start <= input.Length; start++ ) {
							foreach ( var atStart in new[] { false, true } ) {
								int[][] expected = [];
								for ( var candidate = start; candidate <= input.Length; candidate++ ) {
									var matched = branches.Where( branch => input.AsSpan( candidate ).StartsWith( branch.AsSpan(), StringComparison.Ordinal ) )
										.Select( branch => branch.Length ).DefaultIfEmpty( -1 ).Max();
									if ( matched >= 0 ) { expected = [[candidate, candidate + matched]]; break; }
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
	public async Task InactiveBarsRetainLiteralOperatorBinding( string syntax ) {
		foreach ( var bare in new[] { false, true } ) {
			var options = new RegularExpressionOptions { BareAlternationBar = bare };
			await AssertSurfaces( Provider( syntax ).Compile( String.Concat( "a", Bar( !bare ), "b" ), options ).Expression!, "a|b", [[0, 3]] );
			await AssertSurfaces( Provider( syntax ).Compile( String.Concat( "a", Bar( !bare ), "*" ), options ).Expression!, "a|||", [[0, 4]] );
			await AssertSurfaces( Provider( syntax ).Compile( String.Concat( "a", Bar( !bare ), "b*" ), options ).Expression!, "a|bbb", [[0, 5]] );
			await AssertSurfaces( Provider( syntax ).Compile( "[|]", options ).Expression!, "|", [[0, 1]] );
		}
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task LimitedOperatorsDisableBarsWhileLfRemainsIndependent( string syntax ) {
		foreach ( var policy in new bool?[] { null, false, true } ) {
			foreach ( var bare in new[] { false, true } ) {
				var options = new RegularExpressionOptions { BareAlternationBar = policy, LimitedOperators = true };
				var pattern = String.Concat( "a", Bar( bare ), "b" );
				await AssertSurfaces( Provider( syntax ).Compile( pattern, options ).Expression!, "a|b", [[0, 3]] );
				await AssertSurfaces( Provider( syntax ).Compile( pattern, options ).Expression!, "b", [] );
				await AssertSurfaces( Provider( syntax ).Compile( String.Concat( pattern, "\nq" ), options with { NewlineIsAlternation = true } ).Expression!, "q", [[0, 1]] );
				await AssertSurfaces( Provider( syntax ).Compile( "[|\n]", options with { NewlineIsAlternation = true } ).Expression!, "\n", [[0, 1]] );
			}
		}
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task GroupingReferencesAndRepetitionSpellingsCompose( string syntax ) {
		foreach ( var bare in new[] { false, true } ) {
			foreach ( var bareGroups in new[] { false, true } ) {
				var options = new RegularExpressionOptions { BareAlternationBar = bare, BareGroupParentheses = bareGroups };
				var pattern = String.Concat( Group( bareGroups, String.Concat( "a", Bar( bare ), "ab" ) ), @"\1" );
				await AssertSurfaces( Provider( syntax ).Compile( pattern, options ).Expression!, "abab", [[0, 4], [0, 2]] );
				var suppressed = Provider( syntax ).Compile( pattern, options with { SuppressCaptures = true } ).Expression!;
				Assert.Equal( 1, suppressed.CaptureCount );
				await AssertSurfaces( suppressed, "abab", [[0, 4]] );
				await AssertSurfaces( Provider( syntax ).Compile( pattern, options with { DisableBackReferences = true } ).Expression!, "ab1", [[0, 3], [0, 2]] );
				await AssertSurfaces( Provider( syntax ).Compile( pattern, options with { IgnoreCase = true } ).Expression!, "abAB", [[0, 4], [0, 2]] );
				await AssertSurfaces( Provider( syntax ).Compile( Group( bareGroups, String.Concat( "[[:digit:]]", Bar( bare ), "x" ) ), options ).Expression!, "x", [[0, 1], [0, 1]] );
				foreach ( var escapedPlus in new[] { false, true } ) {
					await AssertSurfaces( Provider( syntax ).Compile( String.Concat( "q", Bar( bare ), "a", escapedPlus ? @"\+" : "+" ), options with { BackslashPlusQuestionMark = escapedPlus } ).Expression!, "aaa", [[0, 3]] );
				}
				foreach ( var bareBraces in new[] { false, true } ) {
					await AssertSurfaces( Provider( syntax ).Compile( String.Concat( "q", Bar( bare ), "a", bareBraces ? "{2}" : @"\{2\}" ), options with { BareIntervalBraces = bareBraces } ).Expression!, "aa", [[0, 2]] );
				}
			}
		}
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task AnchorContextsAndLfTokenLengthsRemainIndependent( string syntax ) {
		foreach ( var bare in new[] { false, true } ) {
			var options = new RegularExpressionOptions { BareAlternationBar = bare };
			await AssertSurfaces( Provider( syntax ).Compile( String.Concat( "^a$", Bar( bare ), "^b$" ), options ).Expression!, "b", [[0, 1]] );
			await AssertSurfaces( Provider( syntax ).Compile( String.Concat( "a$", Bar( !bare ), "^b" ), options ).Expression!, "a$|^b", [[0, 5]] );
			foreach ( var bareGroups in new[] { false, true } ) {
				await AssertSurfaces( Provider( syntax ).Compile( Group( bareGroups, String.Concat( "a$", Bar( bare ), "^b" ) ), options with { BareGroupParentheses = bareGroups } ).Expression!, "b", [[0, 1], [0, 1]] );
			}
			var mixed = String.Concat( "q", Bar( bare ), "a\nb" );
			await AssertSurfaces( Provider( syntax ).Compile( mixed, options with { NewlineIsAlternation = true } ).Expression!, "b", [[0, 1]] );
			await AssertSurfaces( Provider( syntax ).Compile( mixed, options ).Expression!, "a\nb", [[0, 3]] );
		}
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task ValuesAndCoordinatesRetainOriginalInput( string syntax ) {
		const string input = "xzz😀aab";
		var bare = syntax != "Extended";
		var expression = Provider( syntax ).Compile( String.Concat( "zz😀", Group( syntax == "Extended", String.Concat( "qq", Bar( bare ), "aa" ) ), "b" ), new() { BareAlternationBar = bare } ).Expression!;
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
			var baseline = Provider( syntax ).Compile( String.Concat( Group( normal, String.Concat( "a", Bar( normal ), "aa" ) ), @"\1b" ), options ).Expression!;
			var expression = Provider( syntax ).Compile( String.Concat( Group( normal, String.Concat( "a", Bar( !normal ), "aa" ) ), @"\1b" ), options with { BareAlternationBar = !normal } ).Expression!;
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
	public async Task EmptyBranchesDoNotAddGroupNesting( string syntax ) {
		foreach ( var bare in new[] { false, true } ) {
			var options = new RegularExpressionOptions { BareAlternationBar = bare, MaximumNestingDepth = 1 };
			await AssertSurfaces( Provider( syntax ).Compile( String.Concat( "a", Bar( bare ), Bar( bare ), "b" ), options ).Expression!, "x", [[0, 0]] );
			var group = Group( syntax == "Extended", String.Concat( "a", Bar( bare ), "b" ) );
			await AssertSurfaces( Provider( syntax ).Compile( group, options ).Expression!, "b", [[0, 1], [0, 1]] );
			var nested = Provider( syntax ).Compile( Group( syntax == "Extended", group ), options ).Diagnostic!;
			Assert.Equal( RegularExpressionDiagnosticCode.NestingDepthExceeded, nested.Code );
			Assert.Equal( syntax == "Extended" ? 1 : 2, nested.PatternIndex );
		}
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task CancellationAndOriginalDiagnosticsRemainReusable( string syntax ) {
		var bare = syntax != "Extended";
		var options = new RegularExpressionOptions { BareAlternationBar = bare };
		var pattern = String.Concat( "a", Bar( bare ), "b" );
		var expression = Provider( syntax ).Compile( pattern, options ).Expression!;
		using var cancellation = new CancellationTokenSource();
		cancellation.Cancel();
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => { _ = await Provider( syntax ).CompileAsync( pattern, options, cancellation.Token ); } );
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => { _ = await expression.MatchAsync( "b", cancellationToken: cancellation.Token ); } );
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => { _ = await expression.MatchAsync( "b"u8.ToArray(), cancellationToken: cancellation.Token ); } );
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => { _ = await expression.MatchAsync( RegularExpressionPreparedByteInput.Prepare( "b"u8.ToArray() ), cancellationToken: cancellation.Token ); } );
		var invalid = Provider( syntax ).Compile( String.Concat( "😀a", Bar( bare ), @"\1" ), options ).Diagnostic!;
		Assert.Equal( RegularExpressionDiagnosticCode.InvalidBackReference, invalid.Code );
		Assert.Equal( 3 + Bar( bare ).Length, invalid.PatternIndex );
		await AssertSurfaces( expression, "b", [[0, 1]] );
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task ConcurrentCopiesKeepIndependentSpellingPolicies( string syntax ) {
		var options = new RegularExpressionOptions { BareAlternationBar = true };
		var bare = Provider( syntax ).Compile( "a|b", options ).Expression!;
		var escaped = Provider( syntax ).Compile( "a|b", options with { BareAlternationBar = false } ).Expression!;
		var input = RegularExpressionPreparedByteInput.Prepare( "b"u8.ToArray() );
		await Task.WhenAll( Enumerable.Range( 0, 32 ).Select( i => Task.Run( async () => {
			AssertSpans( i % 2 == 0 ? [[0, 1]] : [], ByteSpans( await ( i % 2 == 0 ? bare : escaped ).MatchAsync( input ) ) );
		} ) ) );
		Assert.True( options.BareAlternationBar );
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public async Task StrictProvidersKeepTheirRequiredAlternationGrammar( bool extended ) {
		var provider = extended ? (Icod.Expressions.Posix.IPosixRegularExpressionProvider)PosixEreRegularExpressionProvider.Default : PosixBreRegularExpressionProvider.Default;
		await AssertSurfaces( provider.Compile( "a|b" ).Expression!, extended ? "b" : "a|b", extended ? [[0, 1]] : [[0, 3]] );
		await AssertSurfaces( provider.Compile( @"a\|b" ).Expression!, "a|b", [[0, 3]] );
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
	[InlineData( "null-result" )]
	[InlineData( "null-span" )]
	[InlineData( "invalid-span" )]
	[InlineData( "negative-count" )]
	[InlineData( "shape" )]
	[InlineData( "unknown" )]
	[InlineData( "missing-expected" )]
	[InlineData( "bad-limited" )]
	[InlineData( "missing-limited" )]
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
			case "bad-policy": row["bareAlternationBar"] = 1; break;
			case "missing-policy": row.AsObject().Remove( "bareAlternationBar" ); break;
			case "null-result": row["expected"] = null; break;
			case "null-span": row["expected"]![0] = null; break;
			case "invalid-span": row["expected"]![0] = new JsonArray( 1, 0 ); break;
			case "negative-count": row["captureCount"] = -1; break;
			case "shape": row["captureCount"] = row["captureCount"]!.GetValue<int>() + 1; break;
			case "unknown": row["extra"] = true; break;
			case "missing-expected": row.AsObject().Remove( "expected" ); break;
			case "bad-limited": row["limitedOperators"] = "true"; break;
			case "missing-limited": row.AsObject().Remove( "limitedOperators" ); break;
		}
		var line = row.ToJsonString();
		var json = mutation == "empty" ? "" : mutation == "duplicate" ? String.Concat( line, "\n", line ) : line;
		using var mutated = new MemoryStream( Encoding.UTF8.GetBytes( json ) );
		Assert.Throws<InvalidDataException>( () => GnuAlternationBarCorpus.Read( mutated ) );
	}

	private static Stream OpenCorpus() => typeof( GnuAlternationBarTests ).Assembly.GetManifestResourceStream( "GnuAlternationBarCorpus.jsonl" )
		?? throw new InvalidDataException( "Missing GNU alternation-bar corpus." );

	private static string Bar( bool bare ) => bare ? "|" : @"\|";
	private static string Group( bool bare, string text ) => bare ? String.Concat( "(", text, ")" ) : String.Concat( @"\(", text, @"\)" );
	private static IRegularExpressionProvider Provider( string syntax ) => syntax switch {
		"Basic" => new GnuBasicRegularExpressionProvider( PosixCLocaleRegularExpressionCharacterClassProvider.Instance ),
		"Extended" => new GnuExtendedRegularExpressionProvider( PosixCLocaleRegularExpressionCharacterClassProvider.Instance ),
		_ => new GnuEmacsRegularExpressionProvider( PosixCLocaleRegularExpressionCharacterClassProvider.Instance )
	};
	private static IPreparedCompiledRegularExpression Prepared( ICompiledRegularExpression expression ) => Assert.IsAssignableFrom<IPreparedCompiledRegularExpression>( expression );
}
