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

public sealed class GnuDotNewlineTests {
	private static readonly IReadOnlyList<GnuDotNewlineCase> Corpus = GnuDotNewlineCorpus.Read( OpenCorpus() );
	public static IEnumerable<object[]> CaseIds() => Corpus.Select( item => new object[] { item.Id } );

	[Theory]
	[MemberData( nameof( CaseIds ) )]
	public async Task ProvidersMatchTheClassifiedCorpus( string id ) {
		var item = Assert.Single( Corpus, row => row.Id == id );
		var result = await Provider( item.Syntax ).CompileAsync( item.Pattern, new() {
			DotMatchesNewline = item.DotMatchesNewline, NewLineSensitive = item.NewLineSensitive,
			NewlineIsAlternation = item.NewlineIsAlternation, SuppressCaptures = item.SuppressCaptures
		} );
		Assert.True( result.IsSuccess, result.Diagnostic?.Message );
		Assert.Equal( item.CaptureCount, result.Expression!.CaptureCount );
		await AssertSurfaces( result.Expression, item.Input, item.Expected );
	}

	[Fact]
	public void OptionsPreserveInheritedPoliciesByDefault() {
		var options = new RegularExpressionOptions();
		Assert.Null( options.DotMatchesNewline );
		Assert.Null( RegularExpressionOptions.GnuExprCompatibility.DotMatchesNewline );
		Assert.Null( RegularExpressionOptions.GnuExtendedCompatibility.DotMatchesNewline );
		Assert.Null( RegularExpressionOptions.GnuEmacsCompatibility.DotMatchesNewline );
		Assert.True( ( options with { DotMatchesNewline = true } ).DotMatchesNewline );
		Assert.False( ( options with { DotMatchesNewline = false } ).DotMatchesNewline );
		Assert.Null( options.DotMatchesNewline );
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task ExplicitPoliciesOverrideEveryProvider( string syntax ) {
		var provider = Provider( syntax );
		await AssertSurfaces( provider.Compile( ".", new() { DotMatchesNewline = true, NewLineSensitive = true } ).Expression!, "\n", [[0, 1]] );
		await AssertSurfaces( provider.Compile( ".", new() { DotMatchesNewline = false, NewLineSensitive = false } ).Expression!, "\n", [] );
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public void WholeMatchesAgreeWithIndependentEnumeration( string syntax ) {
		foreach ( var lineSensitive in new[] { false, true } ) {
			foreach ( var policy in new bool?[] { null, false, true } ) {
				var allow = policy ?? ( syntax != "Emacs" && !lineSensitive );
				var expression = Provider( syntax ).Compile( "a.*a", new() { DotMatchesNewline = policy, NewLineSensitive = lineSensitive } ).Expression!;
				for ( var length = 0; length <= 6; length++ ) {
					for ( var bits = 0; bits < 1 << length; bits++ ) {
						var input = new string( Enumerable.Range( 0, length ).Select( i => ( bits & ( 1 << i ) ) == 0 ? 'a' : '\n' ).ToArray() );
						var prepared = PreparedRegexInput.Prepare( input );
						for ( var start = 0; start <= length; start++ ) {
							var first = -1;
							var last = -1;
							for ( var begin = start; begin < length; begin++ ) {
								if ( input[begin] != 'a' ) { continue; }
								for ( var end = begin + 1; end < length; end++ ) {
									if ( !allow && input[end] == '\n' ) { break; }
									if ( input[end] == 'a' ) { last = end; }
								}
								if ( last >= 0 ) { first = begin; break; }
							}
							foreach ( var atStart in new[] { false, true } ) {
								int[][] expected = first < 0 || ( atStart && first != start ) ? [] : [[first, last + 1]];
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
	public async Task AnchorsAndBracketsKeepIndependentLineRules( string syntax ) {
		var provider = Provider( syntax );
		foreach ( var policy in new[] { false, true } ) {
			var options = new RegularExpressionOptions { DotMatchesNewline = policy, NewLineSensitive = true, LineSeparator = new Rune( ':' ) };
			var expression = provider.Compile( String.Concat( "^", Group( syntax, "a.b" ), "$" ), options ).Expression!;
			var flags = new RegularExpressionMatchOptions { NotBeginningOfLine = true, NotEndOfLine = true };
			AssertSpans( policy ? [[2, 5], [2, 5]] : [], TextSpans( await expression.MatchAsync( "x:a:b:y", flags ) ) );
			AssertSpans( policy ? [[2, 5], [2, 5]] : [], ByteSpans( await expression.MatchAsync( RegularExpressionPreparedByteInput.Prepare( "x:a:b:y"u8.ToArray() ),
				new() { NotBeginningOfLine = true, NotEndOfLine = true } ) ) );
			await AssertSurfaces( provider.Compile( "[^x]", options ).Expression!, ":", [] );
			await AssertSurfaces( provider.Compile( "[:]", options ).Expression!, ":", [[0, 1]] );
			await AssertSurfaces( provider.Compile( String.Concat( "^", Group( syntax, "a.b" ), "$" ), options with { NewLineSensitive = false } ).Expression!, "x:a:b:y", [] );
		}
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task CustomSeparatorsAndNullPolicyStayIndependent( string syntax ) {
		foreach ( var separator in new[] { new Rune( ':' ), new Rune( 0 ), new Rune( 0x1f600 ) } ) {
			foreach ( var policy in new bool?[] { null, false, true } ) {
				foreach ( var lineSensitive in new[] { false, true } ) {
					foreach ( var nulls in new[] { false, true } ) {
						var input = separator.ToString();
						var allow = ( policy ?? ( syntax != "Emacs" && !lineSensitive ) ) && ( separator.Value != 0 || syntax == "Emacs" || nulls );
						var expression = Provider( syntax ).Compile( ".", new() { DotMatchesNewline = policy, NewLineSensitive = lineSensitive,
							LineSeparator = separator, DotMatchesNull = nulls } ).Expression!;
						AssertSpans( allow ? [[0, input.Length]] : [], TextSpans( expression.Match( input ) ) );
						var bytes = Encoding.UTF8.GetBytes( input );
						var decoding = new RegularExpressionInputOptions { DecodingMode = TextDecodingMode.Utf8 };
						AssertSpans( allow ? [[0, bytes.Length]] : [], ByteSpans( await expression.MatchAsync( bytes, decoding ) ) );
						AssertSpans( allow ? [[0, bytes.Length]] : [], ByteSpans( expression.Match( RegularExpressionPreparedByteInput.Prepare( bytes, decoding ) ) ) );
						AssertSpans( [[0, 1]], TextSpans( expression.Match( "\n" ) ) );
					}
				}
			}
		}
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task ValuesAndCoordinatesRetainOriginalInput( string syntax ) {
		const string input = "xzz😀A";
		var expression = Provider( syntax ).Compile( String.Concat( "zz", Group( syntax, "." ), "." ), new() {
			DotMatchesNewline = true, NewLineSensitive = true, LineSeparator = new Rune( 0x1f600 )
		} ).Expression!;
		foreach ( var result in new[] { expression.Match( input ), await expression.MatchAsync( input ),
			Prepared( expression ).MatchPrepared( PreparedRegexInput.Prepare( input ), new RegularExpressionMatchOptions() ) } ) {
			AssertSpans( [[1, 6], [3, 5]], TextSpans( result ) );
			Assert.Equal( "zz😀A", result.Match!.Value );
			Assert.Equal( "😀", result.Match.Captures[0].Value );
		}
		var bytes = Encoding.UTF8.GetBytes( input );
		var decoding = new RegularExpressionInputOptions { DecodingMode = TextDecodingMode.Utf8 };
		var prepared = RegularExpressionPreparedByteInput.Prepare( bytes, decoding );
		foreach ( var result in new[] { expression.Match( bytes, decoding ), await expression.MatchAsync( bytes, decoding ), expression.Match( prepared ), await expression.MatchAsync( prepared ) } ) {
			AssertSpans( [[1, 8], [3, 7]], ByteSpans( result ) );
			Assert.Equal( Encoding.UTF8.GetBytes( "zz😀A" ), result.Match!.Value.ToArray() );
			Assert.Equal( Encoding.UTF8.GetBytes( "😀" ), result.Match.Captures[0].Value.ToArray() );
		}
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task OtherSyntaxAndCaptureControlsCompose( string syntax ) {
		var pattern = String.Concat( "zz", Group( syntax, "." ), @"\1", "\nq" );
		foreach ( var policy in new[] { false, true } ) {
			var expression = Provider( syntax ).Compile( pattern, new() { DotMatchesNewline = policy, NewLineSensitive = true,
				LineSeparator = new Rune( ':' ), NewlineIsAlternation = true, SuppressCaptures = true, LimitedOperators = true,
				ContextIndependentAnchors = true, BackslashEscapeInBrackets = true, DisableGnuOperators = true, IgnoreCase = true } ).Expression!;
			Assert.Equal( 1, expression.CaptureCount );
			await AssertSurfaces( expression, "zz::q", policy ? [[0, 4]] : [[4, 5]] );
		}
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task EquivalentPoliciesKeepExactWorkBudgets( string syntax ) {
		var failures = 0;
		var successes = 0;
		foreach ( var lineSensitive in new[] { false, true } ) {
			for ( var budget = 1; budget <= 64; budget++ ) {
				var options = new RegularExpressionOptions { NewLineSensitive = lineSensitive, MaximumMatchStates = budget };
				var baseline = Provider( syntax ).Compile( String.Concat( Group( syntax, ".*" ), "a" ), options ).Expression!;
				var expression = Provider( syntax ).Compile( baseline.Pattern, options with { DotMatchesNewline = syntax != "Emacs" && !lineSensitive } ).Expression!;
				var expected = baseline.Match( "aa\na" );
				var actual = expression.Match( "aa\na" );
				Assert.Equal( expected.IsSuccess, actual.IsSuccess );
				Assert.Equal( expected.Diagnostic?.Code, actual.Diagnostic?.Code );
				if ( actual.IsSuccess ) {
					successes++;
					await AssertSurfaces( expression, "aa\na", TextSpans( expected ) );
				} else {
					failures++;
					Assert.Equal( RegularExpressionDiagnosticCode.MatchResourceLimitExceeded, actual.Diagnostic!.Code );
					Assert.Equal( expected.Diagnostic!.Code, expression.Match( "aa\na"u8.ToArray() ).Diagnostic!.Code );
					Assert.Equal( expected.Diagnostic.Code, expression.Match( RegularExpressionPreparedByteInput.Prepare( "aa\na"u8.ToArray() ) ).Diagnostic!.Code );
				}
			}
		}
		Assert.True( failures > 0 && successes > 0 );
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task CancellationAndDiagnosticsRemainReusable( string syntax ) {
		var options = new RegularExpressionOptions { DotMatchesNewline = true };
		var expression = Provider( syntax ).Compile( ".", options ).Expression!;
		using var cancellation = new CancellationTokenSource();
		cancellation.Cancel();
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => { _ = await Provider( syntax ).CompileAsync( ".", options, cancellation.Token ); } );
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => { _ = await expression.MatchAsync( "\n", cancellationToken: cancellation.Token ); } );
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => { _ = await expression.MatchAsync( RegularExpressionPreparedByteInput.Prepare( "\n"u8.ToArray() ), cancellationToken: cancellation.Token ); } );
		var invalid = Provider( syntax ).Compile( @"😀\1", options );
		Assert.Equal( RegularExpressionDiagnosticCode.InvalidBackReference, invalid.Diagnostic!.Code );
		Assert.Equal( 2, invalid.Diagnostic.PatternIndex );
		await AssertSurfaces( expression, "\n", [[0, 1]] );
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task ConcurrentCopiesKeepIndependentDotPolicies( string syntax ) {
		var options = new RegularExpressionOptions();
		var full = Provider( syntax ).Compile( Group( syntax, "." ), options with { DotMatchesNewline = false } ).Expression!;
		var suppressed = Provider( syntax ).Compile( full.Pattern, options with { DotMatchesNewline = true, SuppressCaptures = true } ).Expression!;
		var input = RegularExpressionPreparedByteInput.Prepare( "\na"u8.ToArray() );
		await Task.WhenAll( Enumerable.Range( 0, 32 ).Select( i => Task.Run( async () => {
			AssertSpans( i % 2 == 0 ? [[0, 1]] : [[1, 2], [1, 2]], ByteSpans( await ( i % 2 == 0 ? suppressed : full ).MatchAsync( input ) ) );
		} ) ) );
		Assert.Null( options.DotMatchesNewline );
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public async Task StrictProvidersKeepRegNewlineCoupling( bool extended ) {
		foreach ( var lineSensitive in new[] { false, true } ) {
			var provider = extended ? (Icod.Expressions.Posix.IPosixRegularExpressionProvider)PosixEreRegularExpressionProvider.Default : PosixBreRegularExpressionProvider.Default;
			foreach ( var pattern in new[] { ".", "[^x]" } ) {
				await AssertSurfaces( provider.Compile( pattern, new() { NewLineSensitive = lineSensitive } ).Expression!, "\n", lineSensitive ? [] : [[0, 1]] );
			}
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
	[InlineData( "null-spans" )]
	[InlineData( "null-span" )]
	[InlineData( "invalid-span" )]
	[InlineData( "negative-count" )]
	[InlineData( "shape" )]
	[InlineData( "unknown" )]
	[InlineData( "null-row" )]
	[InlineData( "empty" )]
	public void CorpusRejectsMalformedEvidence( string mutation ) {
		using var source = OpenCorpus();
		using var reader = new StreamReader( source );
		var row = JsonNode.Parse( reader.ReadLine()! )!;
		switch ( mutation ) {
			case "empty-id": row["id"] = ""; break;
			case "syntax": row["syntax"] = "Awk"; break;
			case "classification": row["classification"] = "standard-required"; break;
			case "locale": row["locale"] = "en_US.UTF-8"; break;
			case "encoding": row["encoding"] = "UTF-8"; break;
			case "non-ascii": row["pattern"] = "é"; break;
			case "nul": row["input"] = "\0"; break;
			case "bad-policy": row["dotMatchesNewline"] = 1; break;
			case "missing-policy": row.AsObject().Remove( "dotMatchesNewline" ); break;
			case "null-spans": row["expected"] = null; break;
			case "null-span": row["expected"]![0] = null; break;
			case "invalid-span": row["expected"]![0] = new JsonArray( 1, 0 ); break;
			case "negative-count": row["captureCount"] = -1; break;
			case "shape": row["captureCount"] = 1; break;
			case "unknown": row["extra"] = true; break;
		}
		var line = row.ToJsonString();
		var json = mutation switch { "duplicate" => String.Concat( line, "\n", line ), "null-row" => "null", "empty" => "", _ => line };
		using var mutated = new MemoryStream( Encoding.UTF8.GetBytes( json ) );
		Assert.Throws<InvalidDataException>( () => GnuDotNewlineCorpus.Read( mutated ) );
	}

	private static Stream OpenCorpus() => typeof( GnuDotNewlineTests ).Assembly.GetManifestResourceStream( "GnuDotNewlineCorpus.jsonl" )
		?? throw new InvalidDataException( "Missing GNU dot/newline corpus." );
	private static string Group( string syntax, string text ) => syntax == "Extended" ? String.Concat( "(", text, ")" ) : String.Concat( @"\(", text, @"\)" );
	private static IRegularExpressionProvider Provider( string syntax ) => syntax switch {
		"Basic" => new GnuBasicRegularExpressionProvider( PosixCLocaleRegularExpressionCharacterClassProvider.Instance ),
		"Extended" => new GnuExtendedRegularExpressionProvider( PosixCLocaleRegularExpressionCharacterClassProvider.Instance ),
		_ => new GnuEmacsRegularExpressionProvider( PosixCLocaleRegularExpressionCharacterClassProvider.Instance )
	};
	private static IPreparedCompiledRegularExpression Prepared( ICompiledRegularExpression expression ) => Assert.IsAssignableFrom<IPreparedCompiledRegularExpression>( expression );
}
