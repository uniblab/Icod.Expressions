using System.Text;
using System.Text.Json.Nodes;
using Icod.CommandFramework.RegularExpressions;
using Icod.Expressions.Bre;
using Icod.Expressions.Ere;
using Icod.Expressions.Gnu.Conformance;
using Xunit;
using static Icod.Expressions.Tests.Conformance.PosixMatchAssertions;

namespace Icod.Expressions.Tests.Gnu;

public sealed class GnuRepetitionContextTests {
	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task IndependentOperatorsOverrideEveryProvider( string syntax ) {
		var options = new RegularExpressionOptions { ContextIndependentOperators = true, RejectLeadingOperators = false, RejectInvalidDuplicate = false };
		await AssertSurfaces( Compile( syntax, "*a", options ), "*a", [[1, 2]] );
		await AssertSurfaces( Compile( syntax, "*a", options with { ContextIndependentOperators = false } ), "*a", [[0, 2]] );
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task LeadingRejectionOverridesEveryProvider( string syntax ) {
		var options = new RegularExpressionOptions { ContextIndependentOperators = false, RejectLeadingOperators = true, RejectInvalidDuplicate = false };
		var result = Provider( syntax ).Compile( "*a", options );
		Assert.False( result.IsSuccess ); Assert.Equal( RegularExpressionDiagnosticCode.InvalidRepetitionOperator, result.Diagnostic!.Code );
		Assert.Equal( 0, result.Diagnostic.PatternIndex );
		await AssertSurfaces( Compile( syntax, "*a", options with { RejectLeadingOperators = false } ), "*a", [[0, 2]] );
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task InvalidDuplicatePolicyOverridesEveryProvider( string syntax ) {
		var options = new RegularExpressionOptions { ContextIndependentOperators = false, RejectLeadingOperators = false, RejectInvalidDuplicate = true, BackslashPlusQuestionMark = false };
		await AssertSurfaces( Compile( syntax, "a*+", options ), "aaa", [[0, 3]] );
		Assert.Equal( RegularExpressionDiagnosticCode.InvalidRepetitionOperator, Provider( syntax ).Compile( "a**", options ).Diagnostic!.Code );
		await AssertSurfaces( Compile( syntax, "a**", options with { RejectInvalidDuplicate = false } ), "aaa", [[0, 3]] );
	}

	private static readonly IReadOnlyList<GnuRepetitionContextCase> Corpus = GnuRepetitionContextCorpus.Read( OpenCorpus() );
	public static IEnumerable<object[]> CaseIds() => Corpus.Select( item => new object[] { item.Id } );

	[Theory]
	[MemberData( nameof( CaseIds ) )]
	public async Task ProvidersMatchTheClassifiedCorpus( string id ) {
		var item = Assert.Single( Corpus, row => row.Id == id );
		var result = await Provider( item.Syntax ).CompileAsync( item.Pattern, new() {
			ContextIndependentOperators = item.ContextIndependentOperators, RejectLeadingOperators = item.RejectLeadingOperators,
			RejectInvalidDuplicate = item.RejectInvalidDuplicate, BackslashPlusQuestionMark = !item.BareOperatorSpelling,
			BareIntervalBraces = item.BareOperatorSpelling, BareGroupParentheses = item.BareOperatorSpelling, BareAlternationBar = item.BareOperatorSpelling,
			NewlineIsAlternation = item.NewlineIsAlternation, ContextIndependentAnchors = item.ContextIndependentAnchors,
			LimitedOperators = item.LimitedOperators, RecognizeIntervals = item.RecognizeIntervals,
			InvalidIntervalIsOrdinary = item.InvalidIntervalIsOrdinary, DisableBackReferences = item.DisableBackReferences, SuppressCaptures = item.SuppressCaptures
		} );
		if ( item.Expected is null ) {
			Assert.False( result.IsSuccess ); Assert.Null( result.Expression );
			Assert.Equal( item.Diagnostic, result.Diagnostic!.Code.ToString() ); Assert.Equal( item.PatternIndex, result.Diagnostic.PatternIndex );
			return;
		}
		Assert.True( result.IsSuccess, result.Diagnostic?.Message );
		Assert.Equal( item.Pattern, result.Expression!.Pattern ); Assert.Equal( item.CaptureCount, result.Expression.CaptureCount );
		await AssertSurfaces( result.Expression, item.Input, item.Expected );
	}

	[Fact]
	public void OptionsAndPresetsKeepNullOverrides() {
		foreach ( var options in new[] { new RegularExpressionOptions(), RegularExpressionOptions.GnuExprCompatibility, RegularExpressionOptions.GnuExtendedCompatibility, RegularExpressionOptions.GnuEmacsCompatibility } ) {
			Assert.Null( options.ContextIndependentOperators ); Assert.Null( options.RejectLeadingOperators ); Assert.Null( options.RejectInvalidDuplicate );
			var copy = options with { ContextIndependentOperators = true, RejectLeadingOperators = false, RejectInvalidDuplicate = true };
			Assert.True( copy.ContextIndependentOperators ); Assert.False( copy.RejectLeadingOperators ); Assert.True( copy.RejectInvalidDuplicate );
			Assert.Null( ( copy with { ContextIndependentOperators = null } ).ContextIndependentOperators );
			Assert.Null( options.ContextIndependentOperators );
		}
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task NullPoliciesRetainLegacyResults( string syntax ) {
		var defaults = new RegularExpressionOptions { BackslashPlusQuestionMark = false, BareIntervalBraces = true };
		if ( syntax != "Extended" ) { await AssertSurfaces( Compile( syntax, "*a", defaults ), "*a", [[0, 2]] ); }
		else { Assert.Equal( RegularExpressionDiagnosticCode.InvalidRepetitionOperator, Provider( syntax ).Compile( "*a", defaults ).Diagnostic!.Code ); }
		if ( syntax == "Emacs" ) { await AssertSurfaces( Compile( syntax, "a**", defaults ), "aaa", [[0, 3]] ); }
		else { Assert.Equal( RegularExpressionDiagnosticCode.InvalidRepetitionOperator, Provider( syntax ).Compile( "a**", defaults ).Diagnostic!.Code ); }
		if ( syntax == "Extended" ) { Assert.Equal( RegularExpressionDiagnosticCode.InvalidRepetitionOperator, Provider( syntax ).Compile( "a*+", defaults ).Diagnostic!.Code ); }
		else { await AssertSurfaces( Compile( syntax, "a*+", defaults ), "aaa", [[0, 3]] ); }
		var permissive = defaults with { AllowInvalidRepetitionOperators = true };
		await AssertSurfaces( Compile( syntax, "*a", permissive ), "*a", syntax == "Extended" ? [[1, 2]] : [[0, 2]] );
		await AssertSurfaces( Compile( syntax, "a**", permissive ), "aaa", [[0, 3]] );
		await AssertSurfaces( Compile( syntax, "a*+", permissive ), "aaa", [[0, 3]] );
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task PartialOverridesRetainUnselectedPolicies( string syntax ) {
		var defaults = new RegularExpressionOptions();
		var rejecting = Provider( syntax ).Compile( "*a", defaults with { RejectLeadingOperators = true } );
		Assert.False( rejecting.IsSuccess ); Assert.Equal( 0, rejecting.Diagnostic!.PatternIndex );
		var accepting = defaults with { RejectLeadingOperators = false };
		await AssertSurfaces( Compile( syntax, "*a", accepting ), "*a", syntax == "Extended" ? [[1, 2]] : [[0, 2]] );
		var independent = defaults with { ContextIndependentOperators = true };
		if ( syntax == "Extended" ) { Assert.False( Provider( syntax ).Compile( "*a", independent ).IsSuccess ); }
		else { await AssertSurfaces( Compile( syntax, "*a", independent ), "*a", [[1, 2]] ); }
		var duplicate = defaults with { RejectInvalidDuplicate = false };
		await AssertSurfaces( Compile( syntax, "a**", duplicate ), "aaa", [[0, 3]] );
		if ( syntax == "Extended" ) { Assert.False( Provider( syntax ).Compile( "*a", duplicate ).IsSuccess ); }
		else { await AssertSurfaces( Compile( syntax, "*a", duplicate ), "*a", [[0, 2]] ); }
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public void LiteralAndIgnoredSearchesAgreeWithIndependentEnumeration( string syntax ) {
		foreach ( var ignore in new[] { false, true } ) {
			var options = ContextOptions() with { ContextIndependentOperators = ignore };
			var expression = Compile( syntax, "*a", options );
			for ( var length = 0; length <= 6; length++ ) {
				for ( var bits = 0; bits < 1 << length; bits++ ) {
					var input = String.Concat( Enumerable.Range( 0, length ).Select( i => ( bits & ( 1 << i ) ) == 0 ? "*a" : "a" ) );
					var prepared = PreparedRegexInput.Prepare( input );
					for ( var start = 0; start <= input.Length; start++ ) {
						foreach ( var atStart in new[] { false, true } ) {
							var literal = ignore ? "a" : "*a";
							var position = input.IndexOf( literal, start, StringComparison.Ordinal );
							int[][] expected = position < 0 || atStart && position != start ? [] : [[position, position + literal.Length]];
							var match = new RegularExpressionMatchOptions { StartIndex = start, RequireMatchAtStart = atStart };
							AssertSpans( expected, TextSpans( expression.Match( input, match ) ) );
							AssertSpans( expected, TextSpans( Prepared( expression ).MatchPrepared( prepared, match ) ) );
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
	public void DuplicateLanguagesAgreeWithIndependentEnumeration( string syntax ) {
		var options = ContextOptions() with { BackslashPlusQuestionMark = false, BareIntervalBraces = true };
		foreach ( var pattern in new[] { "a*+", "a+*", "a??", "a{2}+" } ) {
			var expression = Compile( syntax, pattern, options );
			for ( var length = 0; length <= 6; length++ ) {
				for ( var bits = 0; bits < 1 << length; bits++ ) {
					var input = new string( Enumerable.Range( 0, length ).Select( i => ( bits & ( 1 << i ) ) == 0 ? 'a' : 'b' ).ToArray() );
					for ( var start = 0; start <= input.Length; start++ ) {
						var position = start;
						var count = 0;
						while ( position + count < input.Length && input[position + count] == 'a' ) { count++; }
						if ( pattern == "a{2}+" ) {
							while ( count < 2 && position < input.Length ) {
								position++; count = 0;
								while ( position + count < input.Length && input[position + count] == 'a' ) { count++; }
							}
							count -= count % 2;
						} else if ( pattern == "a??" ) { count = Math.Min( count, 1 ); }
						int[][] expected = pattern == "a{2}+" && count == 0 ? [] : [[position, position + count]];
						AssertSpans( expected, TextSpans( expression.Match( input, new() { StartIndex = start } ) ) );
					}
				}
			}
		}
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task IndependentSpellingsAndDisabledOperatorsCompose( string syntax ) {
		for ( var bits = 0; bits < 16; bits++ ) {
			var barePlus = ( bits & 1 ) != 0; var bareBrace = ( bits & 2 ) != 0; var bareGroup = ( bits & 4 ) != 0; var bareBar = ( bits & 8 ) != 0;
			var plus = barePlus ? "+" : @"\+"; var interval = Interval( bareBrace, "2" );
			var options = ContextOptions() with { BackslashPlusQuestionMark = !barePlus, BareIntervalBraces = bareBrace, BareGroupParentheses = bareGroup, BareAlternationBar = bareBar };
			await AssertSurfaces( Compile( syntax, String.Concat( Group( bareGroup, "a" ), plus, bareBar ? "|" : @"\|", "b" ), options ), "aaa", [[0, 3], [2, 3]] );
			await AssertSurfaces( Compile( syntax, String.Concat( "a", interval, plus ), options ), "aaaaa", [[0, 4]] );
			var limited = options with { ContextIndependentOperators = true, RejectLeadingOperators = true, RejectInvalidDuplicate = true, LimitedOperators = true };
			await AssertSurfaces( Compile( syntax, String.Concat( plus, "a" ), limited ), "+a", [[0, 2]] );
			await AssertSurfaces( Compile( syntax, interval, limited with { RecognizeIntervals = false } ), "{2}", [[0, 3]] );
			await AssertSurfaces( Compile( syntax, "a\nb", limited with { NewlineIsAlternation = true } ), "b", [[0, 1]] );
		}
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task GroupsReferencesSuppressionAndFallbackCompose( string syntax ) {
		foreach ( var bare in new[] { false, true } ) {
			var options = ContextOptions() with { ContextIndependentOperators = true, BareGroupParentheses = bare, BareIntervalBraces = bare, InvalidIntervalIsOrdinary = true };
			var pattern = String.Concat( Group( bare, "*a" ), @"\1" );
			await AssertSurfaces( Compile( syntax, pattern, options ), "aa", [[0, 2], [0, 1]] );
			var suppressed = Compile( syntax, pattern, options with { SuppressCaptures = true } );
			Assert.Equal( 1, suppressed.CaptureCount ); await AssertSurfaces( suppressed, "aa", [[0, 2]] );
			await AssertSurfaces( Compile( syntax, pattern, options with { DisableBackReferences = true } ), "a1", [[0, 2], [0, 1]] );
			await AssertSurfaces( Compile( syntax, pattern, options with { IgnoreCase = true } ), "aA", [[0, 2], [0, 1]] );
			await AssertSurfaces( Compile( syntax, String.Concat( "a*", Interval( bare, "x" ) ), options ), "aa{x}", [[0, 5]] );
			var invalid = Provider( syntax ).Compile( String.Concat( "a*", Interval( bare, "x" ) ), options with { RejectInvalidDuplicate = true } );
			Assert.Equal( RegularExpressionDiagnosticCode.InvalidRepetitionOperator, invalid.Diagnostic!.Code ); Assert.Equal( 2, invalid.Diagnostic.PatternIndex );
		}
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task ValuesAndCoordinatesRetainOriginalInput( string syntax ) {
		foreach ( var ignore in new[] { false, true } ) {
			var input = ignore ? "xzz😀aa" : "xzz😀*a*a";
			var options = ContextOptions() with { ContextIndependentOperators = ignore, BareGroupParentheses = true };
			var expression = Compile( syntax, "zz😀(*a)\\1", options );
			int[][] text = ignore ? [[1, 7], [5, 6]] : [[1, 9], [5, 7]];
			foreach ( var result in new[] { expression.Match( input ), await expression.MatchAsync( input ), Prepared( expression ).MatchPrepared( PreparedRegexInput.Prepare( input ), new RegularExpressionMatchOptions() ) } ) {
				AssertSpans( text, TextSpans( result ) ); Assert.Equal( input[1..], result.Match!.Value ); Assert.Equal( ignore ? "a" : "*a", result.Match.Captures[0].Value );
			}
			var bytes = Encoding.UTF8.GetBytes( input );
			var decoding = new RegularExpressionInputOptions { DecodingMode = Icod.CommandFramework.Text.TextDecodingMode.Utf8 };
			var prepared = RegularExpressionPreparedByteInput.Prepare( bytes, decoding );
			int[][] byteSpans = ignore ? [[1, 9], [7, 8]] : [[1, 11], [7, 9]];
			foreach ( var result in new[] { expression.Match( bytes, decoding ), await expression.MatchAsync( bytes, decoding ), expression.Match( prepared ), await expression.MatchAsync( prepared ) } ) {
				AssertSpans( byteSpans, ByteSpans( result ) ); Assert.Equal( bytes[1..], result.Match!.Value.ToArray() ); Assert.Equal( Encoding.UTF8.GetBytes( ignore ? "a" : "*a" ), result.Match.Captures[0].Value.ToArray() );
			}
		}
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public void EquivalentPatternsKeepExactWorkBudgets( string syntax ) {
		foreach ( var ignored in new[] { false, true } ) {
			var failures = 0; var successes = 0;
			for ( var budget = 1; budget <= 64; budget++ ) {
				var options = ContextOptions() with { ContextIndependentOperators = ignored, BareGroupParentheses = true, MaximumMatchStates = budget };
				var pattern = ignored ? "*(a)\\1" : "*a";
				var baseline = ignored ? "(a)\\1" : @"\*a";
				var input = ignored ? "xaa" : "x*a";
				var original = Compile( syntax, baseline, options ); var expression = Compile( syntax, pattern, options );
				var result = original.Match( input ); var observed = expression.Match( input );
				Assert.Equal( result.IsSuccess, observed.IsSuccess ); Assert.Equal( result.Diagnostic, observed.Diagnostic );
				var prepared = Prepared( expression ).MatchPrepared( PreparedRegexInput.Prepare( input ), new RegularExpressionMatchOptions() );
				Assert.Equal( observed.IsSuccess, prepared.IsSuccess ); Assert.Equal( observed.Diagnostic, prepared.Diagnostic );
				if ( result.IsSuccess ) { successes++; AssertSpans( TextSpans( result ), TextSpans( observed ) ); AssertSpans( TextSpans( observed ), TextSpans( prepared ) ); }
				else { failures++; Assert.Equal( RegularExpressionDiagnosticCode.MatchResourceLimitExceeded, result.Diagnostic!.Code ); }
			}
			Assert.True( failures > 0 ); Assert.True( successes > 0 );
		}
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task SkippedTokensAndDuplicateDepthRemainBounded( string syntax ) {
		var options = ContextOptions() with { ContextIndependentOperators = true, MaximumNestingDepth = 1 };
		await AssertSurfaces( Compile( syntax, String.Concat( new string( '*', 10_000 ), "a" ), options ), "a", [[0, 1]] );
		var depth = Provider( syntax ).Compile( "a***", options with { MaximumNestingDepth = 2 } );
		Assert.Equal( RegularExpressionDiagnosticCode.NestingDepthExceeded, depth.Diagnostic!.Code ); Assert.Equal( 3, depth.Diagnostic.PatternIndex );
		foreach ( var bare in new[] { false, true } ) {
			var contextual = options with { BareGroupParentheses = bare, UnmatchedRightParenIsLiteral = true };
			var close = bare ? ")" : @"\)";
			await AssertSurfaces( Compile( syntax, String.Concat( Group( bare, "*" ), close, "b" ), contextual ), ")b", [[0, 2], [0, 1]] );
			var rejected = Provider( syntax ).Compile( Group( bare, "*" ), contextual with { UnmatchedRightParenIsLiteral = false } );
			Assert.Equal( RegularExpressionDiagnosticCode.UnmatchedClosingSubexpression, rejected.Diagnostic!.Code ); Assert.Equal( bare ? 2 : 3, rejected.Diagnostic.PatternIndex );
		}
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task CancellationAndDiagnosticsRetainOriginalPositions( string syntax ) {
		var options = ContextOptions() with { ContextIndependentAnchors = true, RejectLeadingOperators = true };
		var result = Provider( syntax ).Compile( "😀^*a", options );
		Assert.Equal( RegularExpressionDiagnosticCode.InvalidRepetitionOperator, result.Diagnostic!.Code ); Assert.Equal( 3, result.Diagnostic.PatternIndex );
		using var cancelled = new CancellationTokenSource(); cancelled.Cancel();
		Assert.Throws<OperationCanceledException>( () => Provider( syntax ).Compile( "*a", options, cancelled.Token ) );
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => await Provider( syntax ).CompileAsync( "*a", options, cancelled.Token ) );
		var expression = Compile( syntax, "*a", ContextOptions() with { ContextIndependentOperators = true } );
		Assert.Throws<OperationCanceledException>( () => expression.Match( "a", cancellationToken: cancelled.Token ) );
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => await expression.MatchAsync( "a", cancellationToken: cancelled.Token ) );
		var bytes = RegularExpressionPreparedByteInput.Prepare( "a"u8.ToArray() );
		Assert.Throws<OperationCanceledException>( () => expression.Match( bytes, cancellationToken: cancelled.Token ) );
		await AssertSurfaces( expression, "a", [[0, 1]] );
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task ConcurrentCopiesKeepIndependentContextPolicies( string syntax ) {
		var source = ContextOptions();
		await Task.WhenAll( Enumerable.Range( 0, 24 ).Select( async i => {
			var ignore = i % 2 == 0;
			var options = source with { ContextIndependentOperators = ignore, RejectLeadingOperators = i % 3 == 0 };
			var compiled = await Provider( syntax ).CompileAsync( "*a", options );
			if ( options.RejectLeadingOperators == true ) { Assert.False( compiled.IsSuccess ); Assert.Equal( 0, compiled.Diagnostic!.PatternIndex ); }
			else { Assert.True( compiled.IsSuccess ); await AssertSurfaces( compiled.Expression!, "*a", ignore ? [[1, 2]] : [[0, 2]] ); }
		} ) );
		Assert.False( source.ContextIndependentOperators ); Assert.False( source.RejectLeadingOperators ); Assert.False( source.RejectInvalidDuplicate );
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public async Task StrictProvidersKeepTheirOwnContextRules( bool extended ) {
		var provider = extended ? (Icod.Expressions.Posix.IPosixRegularExpressionProvider)PosixEreRegularExpressionProvider.Default : PosixBreRegularExpressionProvider.Default;
		if ( extended ) { Assert.Equal( RegularExpressionDiagnosticCode.InvalidRepetitionOperator, provider.Compile( "*a" ).Diagnostic!.Code ); }
		else { await AssertSurfaces( provider.Compile( "*a" ).Expression!, "*a", [[0, 2]] ); }
		Assert.Equal( RegularExpressionDiagnosticCode.InvalidRepetitionOperator, provider.Compile( "a**" ).Diagnostic!.Code );
		Assert.Equal( RegularExpressionDiagnosticCode.InvalidRepetitionOperator, provider.Compile( extended ? "{2}" : @"\{2\}" ).Diagnostic!.Code );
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
	[InlineData( "missing-leading" )]
	[InlineData( "missing-duplicate" )]
	[InlineData( "bad-leading" )]
	[InlineData( "bad-duplicate" )]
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
			case "bad-policy": row["contextIndependentOperators"] = 1; break;
			case "missing-policy": row.AsObject().Remove( "contextIndependentOperators" ); break;
			case "missing-leading": row.AsObject().Remove( "rejectLeadingOperators" ); break;
			case "missing-duplicate": row.AsObject().Remove( "rejectInvalidDuplicate" ); break;
			case "bad-leading": row["rejectLeadingOperators"] = 1; break;
			case "bad-duplicate": row["rejectInvalidDuplicate"] = "false"; break;
			case "null-span": row["expected"]![0] = null; break;
			case "invalid-span": row["expected"]![0] = new JsonArray( 1, 0 ); break;
			case "negative-count": row["captureCount"] = -1; break;
			case "shape": row["captureCount"] = row["captureCount"]!.GetValue<int>() + 1; break;
			case "unknown": row["extra"] = true; break;
			case "unclassified-error": row["expected"] = null; break;
			case "success-diagnostic": row["diagnostic"] = "InvalidRepetitionOperator"; row["patternIndex"] = 1; break;
			case "unknown-diagnostic": row["expected"] = null; row["diagnostic"] = "Unknown"; row["patternIndex"] = 1; break;
			case "error-position": row["expected"] = null; row["diagnostic"] = "InvalidRepetitionOperator"; row["patternIndex"] = 1000; break;
		}
		var line = row.ToJsonString();
		var json = mutation == "empty" ? "" : mutation == "duplicate" ? String.Concat( line, "\n", line ) : line;
		using var mutated = new MemoryStream( Encoding.UTF8.GetBytes( json ) );
		Assert.Throws<InvalidDataException>( () => GnuRepetitionContextCorpus.Read( mutated ) );
	}


	private static RegularExpressionOptions ContextOptions() => new() { ContextIndependentOperators = false, RejectLeadingOperators = false, RejectInvalidDuplicate = false };
	private static string Interval( bool bare, string text ) => bare ? String.Concat( "{", text, "}" ) : String.Concat( @"\{", text, @"\}" );
	private static string Group( bool bare, string text ) => bare ? String.Concat( "(", text, ")" ) : String.Concat( @"\(", text, @"\)" );
	private static ICompiledRegularExpression Compile( string syntax, string pattern, RegularExpressionOptions options ) {
		var compiled = Provider( syntax ).Compile( pattern, options ); Assert.True( compiled.IsSuccess, compiled.Diagnostic?.Message ); return compiled.Expression!;
	}

	private static Stream OpenCorpus() => typeof( GnuRepetitionContextTests ).Assembly.GetManifestResourceStream( "GnuRepetitionContextCorpus.jsonl" )
		?? throw new InvalidDataException( "Missing GNU repetition-context corpus." );
	private static IRegularExpressionProvider Provider( string syntax ) => syntax switch {
		"Basic" => new GnuBasicRegularExpressionProvider( PosixCLocaleRegularExpressionCharacterClassProvider.Instance ),
		"Extended" => new GnuExtendedRegularExpressionProvider( PosixCLocaleRegularExpressionCharacterClassProvider.Instance ),
		_ => new GnuEmacsRegularExpressionProvider( PosixCLocaleRegularExpressionCharacterClassProvider.Instance )
	};
	private static IPreparedCompiledRegularExpression Prepared( ICompiledRegularExpression expression ) => Assert.IsAssignableFrom<IPreparedCompiledRegularExpression>( expression );
}
