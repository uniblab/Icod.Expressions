using System.Text;
using System.Text.Json.Nodes;
using Icod.CommandFramework.RegularExpressions;
using Icod.Expressions.Bre;
using Icod.Expressions.Ere;
using Icod.Expressions.Gnu.Conformance;
using Xunit;
using static Icod.Expressions.Tests.Conformance.PosixMatchAssertions;

namespace Icod.Expressions.Tests.Gnu;

public sealed class GnuInvalidIntervalTests {
	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task ExplicitPoliciesOverrideEveryProvider( string syntax ) {
		var ordinary = syntax != "Extended";
		var result = Provider( syntax ).Compile( String.Concat( "a", Interval( syntax == "Extended", "x" ) ), new() { InvalidIntervalIsOrdinary = ordinary } );
		if ( ordinary ) { Assert.True( result.IsSuccess, result.Diagnostic?.Message ); await AssertSurfaces( result.Expression!, "a{x}", [[0, 4]] ); }
		else { Assert.False( result.IsSuccess ); Assert.Equal( RegularExpressionDiagnosticCode.InvalidInterval, result.Diagnostic!.Code ); Assert.Equal( 1, result.Diagnostic.PatternIndex ); }
	}

	private static readonly IReadOnlyList<GnuInvalidIntervalCase> Corpus = GnuInvalidIntervalCorpus.Read( OpenCorpus() );
	public static IEnumerable<object[]> CaseIds() => Corpus.Select( item => new object[] { item.Id } );

	[Theory]
	[MemberData( nameof( CaseIds ) )]
	public async Task ProvidersMatchTheClassifiedCorpus( string id ) {
		var item = Assert.Single( Corpus, row => row.Id == id );
		var result = await Provider( item.Syntax ).CompileAsync( item.Pattern, new() {
			InvalidIntervalIsOrdinary = item.InvalidIntervalIsOrdinary, BareIntervalBraces = item.BareIntervalBraces,
			DisableBackReferences = item.DisableBackReferences, SuppressCaptures = item.SuppressCaptures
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
	public void OptionsPreserveInheritedFallback() {
		var options = new RegularExpressionOptions();
		Assert.Null( options.InvalidIntervalIsOrdinary );
		Assert.Null( RegularExpressionOptions.GnuExprCompatibility.InvalidIntervalIsOrdinary );
		Assert.Null( RegularExpressionOptions.GnuExtendedCompatibility.InvalidIntervalIsOrdinary );
		Assert.Null( RegularExpressionOptions.GnuEmacsCompatibility.InvalidIntervalIsOrdinary );
		var literal = options with { InvalidIntervalIsOrdinary = true };
		Assert.True( literal.InvalidIntervalIsOrdinary );
		Assert.False( ( literal with { InvalidIntervalIsOrdinary = false } ).InvalidIntervalIsOrdinary );
		Assert.Null( ( literal with { InvalidIntervalIsOrdinary = null } ).InvalidIntervalIsOrdinary );
		Assert.Null( options.InvalidIntervalIsOrdinary );
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task InheritedAndDisabledIntervalPoliciesStayCompatible( string syntax ) {
		foreach ( var bare in new[] { false, true } ) {
			var options = new RegularExpressionOptions { BareIntervalBraces = bare };
			var inherited = Provider( syntax ).Compile( String.Concat( "a", Interval( bare, "x" ) ), options );
			if ( syntax == "Extended" ) { await AssertSurfaces( inherited.Expression!, "a{x}", [[0, 4]] ); }
			else { Assert.Equal( RegularExpressionDiagnosticCode.InvalidInterval, inherited.Diagnostic!.Code ); }
			var leading = Provider( syntax ).Compile( Interval( bare, "x" ), options );
			if ( syntax == "Basic" ) { Assert.Equal( RegularExpressionDiagnosticCode.InvalidRepetitionOperator, leading.Diagnostic!.Code ); }
			else { await AssertSurfaces( leading.Expression!, "{x}", [[0, 3]] ); }
			foreach ( var policy in new bool?[] { null, false, true } ) {
				var disabled = options with { InvalidIntervalIsOrdinary = policy, RecognizeIntervals = false };
				await AssertSurfaces( Provider( syntax ).Compile( String.Concat( "a", Interval( bare, "x" ) ), disabled ).Expression!, "a{x}", [[0, 4]] );
				await AssertSurfaces( Provider( syntax ).Compile( String.Concat( "a", Interval( bare, "3,2" ) ), disabled ).Expression!, "a{3,2}", [[0, 6]] );
			}
		}
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public void LiteralFallbackAgreesWithIndependentSearch( string syntax ) {
		foreach ( var bare in new[] { false, true } ) {
			var expression = Provider( syntax ).Compile( String.Concat( "a", Interval( bare, "x" ) ), new() { BareIntervalBraces = bare, InvalidIntervalIsOrdinary = true } ).Expression!;
			for ( var length = 0; length <= 6; length++ ) {
				for ( var bits = 0; bits < 1 << length; bits++ ) {
					var input = String.Concat( Enumerable.Range( 0, length ).Select( i => ( bits & ( 1 << i ) ) == 0 ? "a{x}" : "x" ) );
					var prepared = PreparedRegexInput.Prepare( input );
					for ( var start = 0; start <= input.Length; start++ ) {
						foreach ( var atStart in new[] { false, true } ) {
							var position = input.IndexOf( "a{x}", start, StringComparison.Ordinal );
							int[][] expected = position < 0 || atStart && position != start ? [] : [[position, position + 4]];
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
	public async Task FallbackKeepsFollowingOperatorBindingAndNesting( string syntax ) {
		foreach ( var bare in new[] { false, true } ) {
			var options = new RegularExpressionOptions { BareIntervalBraces = bare, InvalidIntervalIsOrdinary = true, MaximumNestingDepth = 1 };
			await AssertSurfaces( Provider( syntax ).Compile( String.Concat( "a", Interval( bare, "*x" ) ), options ).Expression!, "ax}", [[0, 3]] );
			await AssertSurfaces( Provider( syntax ).Compile( String.Concat( "a", Interval( bare, "1*" ) ), options ).Expression!, "a{}", [[0, 3]] );
			await AssertSurfaces( Provider( syntax ).Compile( String.Concat( "a", Interval( bare, "[x]" ) ), options ).Expression!, "a{x}", [[0, 4]] );
			var nested = String.Concat( "a", bare ? "{" : @"\{", Interval( bare, "2" ), bare ? "}" : @"\}" );
			await AssertSurfaces( Provider( syntax ).Compile( nested, options ).Expression!, "a{{}", [[0, 4]] );
		}
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task GroupsReferencesAndSyntaxControlsCompose( string syntax ) {
		foreach ( var bare in new[] { false, true } ) {
			var options = new RegularExpressionOptions { BareIntervalBraces = bare, InvalidIntervalIsOrdinary = true };
			var group = Group( syntax, String.Concat( "a", Interval( bare, "x" ) ) );
			var pattern = String.Concat( group, @"\1" );
			await AssertSurfaces( Provider( syntax ).Compile( pattern, options ).Expression!, "a{x}a{x}", [[0, 8], [0, 4]] );
			var suppressed = Provider( syntax ).Compile( pattern, options with { SuppressCaptures = true } ).Expression!;
			Assert.Equal( 1, suppressed.CaptureCount );
			await AssertSurfaces( suppressed, "a{x}a{x}", [[0, 8]] );
			await AssertSurfaces( Provider( syntax ).Compile( pattern, options with { DisableBackReferences = true } ).Expression!, "a{x}1", [[0, 5], [0, 4]] );
			foreach ( var bareBar in new[] { false, true } ) {
				var body = String.Concat( "x", bareBar ? "|" : @"\|", "b" );
				await AssertSurfaces( Provider( syntax ).Compile( String.Concat( "a", Interval( bare, body ) ), options with { BareAlternationBar = bareBar } ).Expression!, "b}", [[0, 2]] );
			}
			await AssertSurfaces( Provider( syntax ).Compile( String.Concat( "a", Interval( bare, "x\nb" ) ), options with { NewlineIsAlternation = true, LimitedOperators = true } ).Expression!, "b}", [[0, 2]] );
		}
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task NumericTokensAndPermanentBoundErrorsStayDistinct( string syntax ) {
		foreach ( var bare in new[] { false, true } ) {
			foreach ( var ordinary in new[] { false, true } ) {
				var options = new RegularExpressionOptions { BareIntervalBraces = bare, InvalidIntervalIsOrdinary = ordinary };
				foreach ( var field in new[] { "", "3,2", "32768", "1,,2" } ) {
					var invalid = Provider( syntax ).Compile( String.Concat( "a", Interval( bare, field ) ), options ).Diagnostic!;
					Assert.Equal( RegularExpressionDiagnosticCode.InvalidInterval, invalid.Code );
					Assert.Equal( 1, invalid.PatternIndex );
				}
				for ( var minimum = 0; minimum <= 3; minimum++ ) {
					for ( var maximum = minimum; maximum <= 4; maximum++ ) {
						var field = String.Concat( minimum, @"\,", maximum );
						await AssertSurfaces( Provider( syntax ).Compile( String.Concat( "a", Interval( bare, field ) ), options ).Expression!, "aaaaa", [[0, maximum]] );
					}
				}
				var zeros = String.Concat( new string( '0', 1000 ), "2" );
				await AssertSurfaces( Provider( syntax ).Compile( String.Concat( "a", Interval( bare, zeros ) ), options ).Expression!, "aaa", [[0, 2]] );
				await AssertSurfaces( Provider( syntax ).Compile( String.Concat( "a", Interval( bare, @"\2" ) ), options with { DisableBackReferences = true } ).Expression!, "aaa", [[0, 2]] );
			}
		}
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task ValuesAndCoordinatesRetainOriginalInput( string syntax ) {
		const string input = "xzz😀a{x}b";
		var bare = syntax != "Extended";
		var expression = Provider( syntax ).Compile( String.Concat( "zz😀", Group( syntax, "a" ), Interval( bare, "x" ), "b" ), new() { BareIntervalBraces = bare, InvalidIntervalIsOrdinary = true } ).Expression!;
		foreach ( var result in new[] { expression.Match( input ), await expression.MatchAsync( input ), Prepared( expression ).MatchPrepared( PreparedRegexInput.Prepare( input ), new RegularExpressionMatchOptions() ) } ) {
			AssertSpans( [[1, 10], [5, 6]], TextSpans( result ) );
			Assert.Equal( "zz😀a{x}b", result.Match!.Value );
			Assert.Equal( "a", result.Match.Captures[0].Value );
		}
		var bytes = Encoding.UTF8.GetBytes( input );
		var decoding = new RegularExpressionInputOptions { DecodingMode = Icod.CommandFramework.Text.TextDecodingMode.Utf8 };
		var prepared = RegularExpressionPreparedByteInput.Prepare( bytes, decoding );
		foreach ( var result in new[] { expression.Match( bytes, decoding ), await expression.MatchAsync( bytes, decoding ), expression.Match( prepared ), await expression.MatchAsync( prepared ) } ) {
			AssertSpans( [[1, 12], [7, 8]], ByteSpans( result ) );
			Assert.Equal( Encoding.UTF8.GetBytes( "zz😀a{x}b" ), result.Match!.Value.ToArray() );
			Assert.Equal( "a"u8.ToArray(), result.Match.Captures[0].Value.ToArray() );
		}
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task EquivalentLiteralFieldsKeepExactWorkBudgets( string syntax ) {
		var failures = 0;
		var successes = 0;
		foreach ( var bare in new[] { false, true } ) {
			for ( var budget = 1; budget <= 64; budget++ ) {
				var options = new RegularExpressionOptions { BareIntervalBraces = bare, InvalidIntervalIsOrdinary = false, MaximumMatchStates = budget };
				var baseline = Provider( syntax ).Compile( String.Concat( Group( syntax, String.Concat( "a", Interval( !bare, "x" ) ) ), @"\1" ), options ).Expression!;
				var expression = Provider( syntax ).Compile( String.Concat( Group( syntax, String.Concat( "a", Interval( bare, "x" ) ) ), @"\1" ), options with { InvalidIntervalIsOrdinary = true } ).Expression!;
				var expected = baseline.Match( "xa{x}a{x}" );
				var actual = expression.Match( "xa{x}a{x}" );
				Assert.Equal( expected.IsSuccess, actual.IsSuccess );
				Assert.Equal( expected.Diagnostic?.Code, actual.Diagnostic?.Code );
				if ( actual.IsSuccess ) { successes++; await AssertSurfaces( expression, "xa{x}a{x}", TextSpans( expected ) ); }
				else {
					failures++;
					Assert.Equal( RegularExpressionDiagnosticCode.MatchResourceLimitExceeded, actual.Diagnostic!.Code );
					Assert.Equal( expected.Diagnostic!.Code, expression.Match( "xa{x}a{x}"u8.ToArray() ).Diagnostic!.Code );
					Assert.Equal( expected.Diagnostic.Code, expression.Match( RegularExpressionPreparedByteInput.Prepare( "xa{x}a{x}"u8.ToArray() ) ).Diagnostic!.Code );
				}
			}
		}
		Assert.True( failures > 0 && successes > 0 );
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task LeadingAndAdjacentContextsRetainTheirOwnPolicies( string syntax ) {
		foreach ( var bare in new[] { false, true } ) {
			foreach ( var ordinary in new[] { false, true } ) {
				var options = new RegularExpressionOptions { BareIntervalBraces = bare, InvalidIntervalIsOrdinary = ordinary };
				foreach ( var field in new[] { "2", "x" } ) {
					var leading = Provider( syntax ).Compile( Interval( bare, field ), options );
					if ( syntax == "Emacs" ) { await AssertSurfaces( leading.Expression!, String.Concat( "{", field, "}" ), [[0, 3]] ); }
					else { Assert.Equal( RegularExpressionDiagnosticCode.InvalidRepetitionOperator, leading.Diagnostic!.Code ); Assert.Equal( 0, leading.Diagnostic.PatternIndex ); }
				}
				var adjacent = Provider( syntax ).Compile( String.Concat( "a*", Interval( bare, "x" ) ), options );
				if ( syntax == "Basic" ) { Assert.Equal( RegularExpressionDiagnosticCode.InvalidRepetitionOperator, adjacent.Diagnostic!.Code ); }
				else if ( ordinary ) { await AssertSurfaces( adjacent.Expression!, "aa{x}", [[0, 5]] ); }
				else { Assert.Equal( RegularExpressionDiagnosticCode.InvalidInterval, adjacent.Diagnostic!.Code ); }
				var permissive = Provider( syntax ).Compile( String.Concat( "a*", Interval( bare, "x" ) ), options with { AllowInvalidRepetitionOperators = true } );
				if ( ordinary ) { await AssertSurfaces( permissive.Expression!, "aa{x}", [[0, 5]] ); }
				else { Assert.Equal( RegularExpressionDiagnosticCode.InvalidInterval, permissive.Diagnostic!.Code ); }
			}
		}
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task CancellationAndOriginalDiagnosticsRemainReusable( string syntax ) {
		var bare = syntax != "Extended";
		var options = new RegularExpressionOptions { BareIntervalBraces = bare, InvalidIntervalIsOrdinary = true };
		var pattern = String.Concat( "a", Interval( bare, "x" ) );
		var expression = Provider( syntax ).Compile( pattern, options ).Expression!;
		using var cancellation = new CancellationTokenSource();
		cancellation.Cancel();
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => { _ = await Provider( syntax ).CompileAsync( pattern, options, cancellation.Token ); } );
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => { _ = await expression.MatchAsync( "a{x}", cancellationToken: cancellation.Token ); } );
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => { _ = await expression.MatchAsync( "a{x}"u8.ToArray(), cancellationToken: cancellation.Token ); } );
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => { _ = await expression.MatchAsync( RegularExpressionPreparedByteInput.Prepare( "a{x}"u8.ToArray() ), cancellationToken: cancellation.Token ); } );
		var rejected = Provider( syntax ).Compile( String.Concat( "😀a", Interval( bare, "x" ) ), options with { InvalidIntervalIsOrdinary = false } ).Diagnostic!;
		Assert.Equal( RegularExpressionDiagnosticCode.InvalidInterval, rejected.Code );
		Assert.Equal( 3, rejected.PatternIndex );
		var overflow = Provider( syntax ).Compile( String.Concat( "😀a", Interval( bare, "32768" ) ), options ).Diagnostic!;
		Assert.Equal( RegularExpressionDiagnosticCode.InvalidInterval, overflow.Code );
		Assert.Equal( 3, overflow.PatternIndex );
		await AssertSurfaces( expression, "a{x}", [[0, 4]] );
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task ConcurrentCopiesKeepIndependentFallbackPolicies( string syntax ) {
		var options = new RegularExpressionOptions { InvalidIntervalIsOrdinary = true };
		var pattern = String.Concat( "a", Interval( syntax == "Extended", "x" ) );
		var expression = Provider( syntax ).Compile( pattern, options ).Expression!;
		var input = RegularExpressionPreparedByteInput.Prepare( "a{x}"u8.ToArray() );
		await Task.WhenAll( Enumerable.Range( 0, 32 ).Select( i => Task.Run( async () => {
			AssertSpans( [[0, 4]], ByteSpans( await expression.MatchAsync( input ) ) );
			Assert.False( Provider( syntax ).Compile( pattern, options with { InvalidIntervalIsOrdinary = false } ).IsSuccess );
		} ) ) );
		Assert.True( options.InvalidIntervalIsOrdinary );
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public async Task StrictProvidersKeepRequiredIntervalErrors( bool extended ) {
		var provider = extended ? (Icod.Expressions.Posix.IPosixRegularExpressionProvider)PosixEreRegularExpressionProvider.Default : PosixBreRegularExpressionProvider.Default;
		await AssertSurfaces( provider.Compile( String.Concat( "a", Interval( extended, "2" ) ) ).Expression!, "aaa", [[0, 2]] );
		foreach ( var field in new[] { "x", "", "3,2", "32768" } ) {
			Assert.Equal( RegularExpressionDiagnosticCode.InvalidInterval, provider.Compile( String.Concat( "a", Interval( extended, field ) ) ).Diagnostic!.Code );
		}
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
			case "bad-policy": row["invalidIntervalIsOrdinary"] = 1; break;
			case "missing-policy": row.AsObject().Remove( "invalidIntervalIsOrdinary" ); break;
			case "null-span": row["expected"]![0] = null; break;
			case "invalid-span": row["expected"]![0] = new JsonArray( 1, 0 ); break;
			case "negative-count": row["captureCount"] = -1; break;
			case "shape": row["captureCount"] = row["captureCount"]!.GetValue<int>() + 1; break;
			case "unknown": row["extra"] = true; break;
			case "unclassified-error": row["expected"] = null; break;
			case "success-diagnostic": row["diagnostic"] = "InvalidInterval"; row["patternIndex"] = 1; break;
			case "unknown-diagnostic": row["expected"] = null; row["diagnostic"] = "Unknown"; row["patternIndex"] = 1; break;
			case "error-position": row["expected"] = null; row["diagnostic"] = "InvalidRepetitionOperator"; row["patternIndex"] = 1000; break;
		}
		var line = row.ToJsonString();
		var json = mutation == "empty" ? "" : mutation == "duplicate" ? String.Concat( line, "\n", line ) : line;
		using var mutated = new MemoryStream( Encoding.UTF8.GetBytes( json ) );
		Assert.Throws<InvalidDataException>( () => GnuInvalidIntervalCorpus.Read( mutated ) );
	}

	private static Stream OpenCorpus() => typeof( GnuInvalidIntervalTests ).Assembly.GetManifestResourceStream( "GnuInvalidIntervalCorpus.jsonl" )
		?? throw new InvalidDataException( "Missing GNU invalid-interval corpus." );

	private static string Interval( bool bare, string text ) => bare ? String.Concat( "{", text, "}" ) : String.Concat( @"\{", text, @"\}" );
	private static string Group( string syntax, string text ) => syntax == "Extended" ? String.Concat( "(", text, ")" ) : String.Concat( @"\(", text, @"\)" );
	private static IRegularExpressionProvider Provider( string syntax ) => syntax switch {
		"Basic" => new GnuBasicRegularExpressionProvider( PosixCLocaleRegularExpressionCharacterClassProvider.Instance ),
		"Extended" => new GnuExtendedRegularExpressionProvider( PosixCLocaleRegularExpressionCharacterClassProvider.Instance ),
		_ => new GnuEmacsRegularExpressionProvider( PosixCLocaleRegularExpressionCharacterClassProvider.Instance )
	};
	private static IPreparedCompiledRegularExpression Prepared( ICompiledRegularExpression expression ) => Assert.IsAssignableFrom<IPreparedCompiledRegularExpression>( expression );
}
