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

public sealed class GnuCharacterClassTests {
	private static readonly IReadOnlyList<GnuCharacterClassCase> Corpus = GnuCharacterClassCorpus.Read( OpenCorpus() );
	private static readonly string[] ClassNames = ["alnum", "alpha", "blank", "cntrl", "digit", "graph", "lower", "print", "punct", "space", "upper", "xdigit"];
	public static IEnumerable<object[]> CaseIds() => Corpus.Select( item => new object[] { item.Id } );

	[Theory]
	[MemberData( nameof( CaseIds ) )]
	public async Task ProvidersMatchTheClassifiedCorpus( string id ) {
		var item = Assert.Single( Corpus, row => row.Id == id );
		var result = await Provider( item.Syntax ).CompileAsync( item.Pattern, new() {
			RecognizeCharacterClasses = item.RecognizeCharacterClasses, SuppressCaptures = item.SuppressCaptures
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
	public void OptionsRecognizeClassesByDefault() {
		var options = new RegularExpressionOptions();
		Assert.True( options.RecognizeCharacterClasses );
		Assert.True( RegularExpressionOptions.GnuExprCompatibility.RecognizeCharacterClasses );
		Assert.True( RegularExpressionOptions.GnuExtendedCompatibility.RecognizeCharacterClasses );
		Assert.True( RegularExpressionOptions.GnuEmacsCompatibility.RecognizeCharacterClasses );
		var disabled = options with { RecognizeCharacterClasses = false };
		Assert.False( disabled.RecognizeCharacterClasses );
		Assert.True( options.RecognizeCharacterClasses );
		Assert.True( ( disabled with { RecognizeCharacterClasses = true } ).RecognizeCharacterClasses );
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task ClassesCanBeDisabledInEveryProvider( string syntax ) {
		var provider = Provider( syntax );
		var result = provider.Compile( "[[:digit:]]", new() { RecognizeCharacterClasses = false } );
		Assert.True( result.IsSuccess, result.Diagnostic?.Message );
		await AssertSurfaces( result.Expression!, "d]", [[0, 2]] );
		var unknown = provider.Compile( "[[:bogus:]]", new() { RecognizeCharacterClasses = false } );
		Assert.True( unknown.IsSuccess, unknown.Diagnostic?.Message );
		await AssertSurfaces( unknown.Expression!, "b]", [[0, 2]] );
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task MembershipAgreesWithIndependentAsciiDefinitions( string syntax ) {
		foreach ( var name in ClassNames ) {
			foreach ( var recognize in new[] { false, true } ) {
				foreach ( var ignoreCase in new[] { false, true } ) {
					var expression = Provider( syntax ).Compile( String.Concat( "[[:", name, ":]]" ), new() {
						RecognizeCharacterClasses = recognize, IgnoreCase = ignoreCase
					} ).Expression!;
					for ( var value = 0; value < 128; value++ ) {
						int[][] expected;
						if ( recognize ) {
							expected = IsClassMember( name, value, ignoreCase ) ? [[0, 1]] : IsClassMember( name, ']', ignoreCase ) ? [[1, 2]] : [];
						} else {
							var members = String.Concat( "[:", name, ":" );
							var member = members.Any( c => ignoreCase ? FoldAscii( c ) == FoldAscii( value ) : c == value );
							expected = member ? [[0, 2]] : [];
						}
						await AssertSurfaces( expression, String.Concat( (char)value, "]" ), expected );
					}
				}
			}
		}
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public void LiteralizedClassesAgreeWithIndependentSearch( string syntax ) {
		var expression = Provider( syntax ).Compile( "[[:alpha:]]", new() { RecognizeCharacterClasses = false } ).Expression!;
		for ( var length = 0; length <= 6; length++ ) {
			for ( var bits = 0; bits < 1 << length; bits++ ) {
				var input = new string( Enumerable.Range( 0, length ).Select( i => ( bits & ( 1 << i ) ) == 0 ? 'a' : ']' ).ToArray() );
				var prepared = PreparedRegexInput.Prepare( input );
				for ( var start = 0; start <= length; start++ ) {
					foreach ( var atStart in new[] { false, true } ) {
						var position = input.IndexOf( "a]", start, StringComparison.Ordinal );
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
	public async Task CollationRangesAndGnuEscapesRemainIndependent( string syntax ) {
		foreach ( var enabled in new[] { false, true } ) {
			var options = new RegularExpressionOptions { RecognizeCharacterClasses = enabled };
			foreach ( var pattern in new[] { "[[.a.]]", "[[=a=]]", "[a-c]" } ) {
				await AssertSurfaces( Provider( syntax ).Compile( pattern, options ).Expression!, "a", [[0, 1]] );
			}
			await AssertSurfaces( Provider( syntax ).Compile( @"\w\W\s\S", options ).Expression!, "a! x", [[0, 4]] );
			var diagnostic = Provider( syntax ).Compile( "[[.ab.]]", options ).Diagnostic!;
			Assert.Equal( RegularExpressionDiagnosticCode.UnsupportedCollatingElement, diagnostic.Code );
		}
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task QuotingAndOtherSyntaxControlsCompose( string syntax ) {
		foreach ( var enabled in new[] { false, true } ) {
			foreach ( var quote in new[] { false, true } ) {
				var expression = Provider( syntax ).Compile( @"[\[:alpha:]]", new() {
					RecognizeCharacterClasses = enabled, BackslashEscapeInBrackets = quote
				} ).Expression!;
				await AssertSurfaces( expression, "a]", [[0, enabled && !quote ? 1 : 2]] );
			}
			var pattern = String.Concat( "zz", Group( syntax, "[[:alpha:]]" ), @"\1", "\nq" );
			var options = new RegularExpressionOptions { RecognizeCharacterClasses = enabled, NewlineIsAlternation = true,
				SuppressCaptures = true, IgnoreCase = true, LimitedOperators = true, DisableGnuOperators = true,
				ContextIndependentAnchors = true, DotMatchesNewline = true, NegatedBracketExcludesNewline = false, NewLineSensitive = true };
			var combined = Provider( syntax ).Compile( pattern, options ).Expression!;
			Assert.Equal( 1, combined.CaptureCount );
			await AssertSurfaces( combined, "zzA]a]q", enabled ? [[6, 7]] : [[0, 6]] );
		}
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task ValuesAndCoordinatesRetainOriginalInput( string syntax ) {
		const string input = "xzz😀é]";
		var expression = Provider( syntax ).Compile( String.Concat( "zz😀", Group( syntax, "[[:é:]]" ) ), new() { RecognizeCharacterClasses = false } ).Expression!;
		foreach ( var result in new[] { expression.Match( input ), await expression.MatchAsync( input ),
			Prepared( expression ).MatchPrepared( PreparedRegexInput.Prepare( input ), new RegularExpressionMatchOptions() ) } ) {
			AssertSpans( [[1, 7], [5, 7]], TextSpans( result ) );
			Assert.Equal( "zz😀é]", result.Match!.Value );
			Assert.Equal( "é]", result.Match.Captures[0].Value );
		}
		var bytes = Encoding.UTF8.GetBytes( input );
		var decoding = new RegularExpressionInputOptions { DecodingMode = TextDecodingMode.Utf8 };
		var prepared = RegularExpressionPreparedByteInput.Prepare( bytes, decoding );
		foreach ( var result in new[] { expression.Match( bytes, decoding ), await expression.MatchAsync( bytes, decoding ), expression.Match( prepared ), await expression.MatchAsync( prepared ) } ) {
			AssertSpans( [[1, 10], [7, 10]], ByteSpans( result ) );
			Assert.Equal( Encoding.UTF8.GetBytes( "zz😀é]" ), result.Match!.Value.ToArray() );
			Assert.Equal( Encoding.UTF8.GetBytes( "é]" ), result.Match.Captures[0].Value.ToArray() );
		}
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task EquivalentLiteralSetsKeepExactWorkBudgets( string syntax ) {
		var failures = 0;
		var successes = 0;
		for ( var budget = 1; budget <= 64; budget++ ) {
			var options = new RegularExpressionOptions { MaximumMatchStates = budget };
			var baseline = Provider( syntax ).Compile( String.Concat( Group( syntax, "[alph:[]]" ), @"\1" ), options ).Expression!;
			var expression = Provider( syntax ).Compile( String.Concat( Group( syntax, "[[:alpha:]]" ), @"\1" ), options with { RecognizeCharacterClasses = false } ).Expression!;
			var expected = baseline.Match( "a]a]" );
			var actual = expression.Match( "a]a]" );
			Assert.Equal( expected.IsSuccess, actual.IsSuccess );
			Assert.Equal( expected.Diagnostic?.Code, actual.Diagnostic?.Code );
			if ( actual.IsSuccess ) {
				successes++;
				await AssertSurfaces( expression, "a]a]", TextSpans( expected ) );
			} else {
				failures++;
				Assert.Equal( RegularExpressionDiagnosticCode.MatchResourceLimitExceeded, actual.Diagnostic!.Code );
				Assert.Equal( expected.Diagnostic!.Code, expression.Match( "a]a]"u8.ToArray() ).Diagnostic!.Code );
				Assert.Equal( expected.Diagnostic.Code, expression.Match( RegularExpressionPreparedByteInput.Prepare( "a]a]"u8.ToArray() ) ).Diagnostic!.Code );
			}
		}
		Assert.True( failures > 0 && successes > 0 );
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task DisabledClassesBypassNamedClassProviderQueries( string syntax ) {
		var probe = new ClassProbe();
		var provider = Provider( syntax, probe );
		var literal = provider.Compile( "[[:alpha:]]", new() { RecognizeCharacterClasses = false } ).Expression!;
		await AssertSurfaces( literal, "a]", [[0, 2]] );
		Assert.Equal( 0, probe.ValidationCalls );
		Assert.Equal( 0, probe.MatchCalls );
		await AssertSurfaces( provider.Compile( "[[:alpha:]]" ).Expression!, "a]", [[0, 1]] );
		Assert.True( probe.ValidationCalls > 0 && probe.MatchCalls > 0 );
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task CancellationAndDiagnosticsRemainReusable( string syntax ) {
		var options = new RegularExpressionOptions { RecognizeCharacterClasses = false };
		var expression = Provider( syntax ).Compile( "[[:alpha:]]", options ).Expression!;
		using var cancellation = new CancellationTokenSource();
		cancellation.Cancel();
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => { _ = await Provider( syntax ).CompileAsync( "[[:alpha:]]", options, cancellation.Token ); } );
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => { _ = await expression.MatchAsync( "a]", cancellationToken: cancellation.Token ); } );
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => { _ = await expression.MatchAsync( RegularExpressionPreparedByteInput.Prepare( "a]"u8.ToArray() ), cancellationToken: cancellation.Token ); } );
		var diagnostic = Provider( syntax ).Compile( "😀[[:bogus:]]", options with { RecognizeCharacterClasses = true } ).Diagnostic!;
		Assert.Equal( RegularExpressionDiagnosticCode.InvalidCharacterClass, diagnostic.Code );
		Assert.Equal( 3, diagnostic.PatternIndex );
		await AssertSurfaces( expression, "a]", [[0, 2]] );
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task ConcurrentCopiesKeepIndependentClassPolicies( string syntax ) {
		var options = new RegularExpressionOptions();
		var full = Provider( syntax ).Compile( "[[:alpha:]]", options ).Expression!;
		var literal = Provider( syntax ).Compile( full.Pattern, options with { RecognizeCharacterClasses = false } ).Expression!;
		var input = RegularExpressionPreparedByteInput.Prepare( "a]"u8.ToArray() );
		await Task.WhenAll( Enumerable.Range( 0, 32 ).Select( i => Task.Run( async () => {
			AssertSpans( i % 2 == 0 ? [[0, 1]] : [[0, 2]], ByteSpans( await ( i % 2 == 0 ? full : literal ).MatchAsync( input ) ) );
		} ) ) );
		Assert.True( options.RecognizeCharacterClasses );
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public async Task StrictProvidersKeepRequiredCharacterClasses( bool extended ) {
		var provider = extended ? (Icod.Expressions.Posix.IPosixRegularExpressionProvider)PosixEreRegularExpressionProvider.Default : PosixBreRegularExpressionProvider.Default;
		await AssertSurfaces( provider.Compile( "[[:digit:]]" ).Expression!, "d7]", [[1, 2]] );
		Assert.Equal( RegularExpressionDiagnosticCode.InvalidCharacterClass, provider.Compile( "[[:bogus:]]" ).Diagnostic!.Code );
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
		var row = JsonNode.Parse( reader.ReadLine()! )!;
		switch ( mutation ) {
			case "empty-id": row["id"] = ""; break;
			case "syntax": row["syntax"] = "Awk"; break;
			case "classification": row["classification"] = "standard-required"; break;
			case "locale": row["locale"] = "en_US.UTF-8"; break;
			case "encoding": row["encoding"] = "UTF-8"; break;
			case "non-ascii": row["pattern"] = "é"; break;
			case "nul": row["input"] = "\0"; break;
			case "bad-policy": row["recognizeCharacterClasses"] = 1; break;
			case "missing-policy": row.AsObject().Remove( "recognizeCharacterClasses" ); break;
			case "null-span": row["expected"]![0] = null; break;
			case "invalid-span": row["expected"]![0] = new JsonArray( 1, 0 ); break;
			case "negative-count": row["captureCount"] = -1; break;
			case "shape": row["captureCount"] = 1; break;
			case "unknown": row["extra"] = true; break;
			case "unclassified-error": row["expected"] = null; break;
			case "success-diagnostic": row["diagnostic"] = "InvalidCharacterClass"; row["patternIndex"] = 1; break;
			case "unknown-diagnostic": row["expected"] = null; row["diagnostic"] = "Unknown"; row["patternIndex"] = 1; break;
			case "error-position": row["expected"] = null; row["diagnostic"] = "UnterminatedBracketExpression"; row["patternIndex"] = 1000; break;
		}
		var line = row.ToJsonString();
		var json = mutation == "empty" ? "" : mutation == "duplicate" ? String.Concat( line, "\n", line ) : line;
		using var mutated = new MemoryStream( Encoding.UTF8.GetBytes( json ) );
		Assert.Throws<InvalidDataException>( () => GnuCharacterClassCorpus.Read( mutated ) );
	}

	private static bool IsClassMember( string name, int value, bool ignoreCase ) {
		var letter = value is >= 'A' and <= 'Z' or >= 'a' and <= 'z';
		var digit = value is >= '0' and <= '9';
		return name switch {
			"alnum" => letter || digit, "alpha" => letter, "blank" => value is ' ' or '\t',
			"cntrl" => value is >= 0 and <= 31 or 127, "digit" => digit, "graph" => value is >= 33 and <= 126,
			"lower" => ignoreCase ? letter : value is >= 'a' and <= 'z', "print" => value is >= 32 and <= 126,
			"punct" => value is >= 33 and <= 126 && !letter && !digit, "space" => value is ' ' or '\t' or '\n' or '\v' or '\f' or '\r',
			"upper" => ignoreCase ? letter : value is >= 'A' and <= 'Z',
			"xdigit" => digit || value is >= 'a' and <= 'f' or >= 'A' and <= 'F', _ => false
		};
	}
	private static int FoldAscii( int value ) => value is >= 'a' and <= 'z' ? value - ( 'a' - 'A' ) : value;
	private static Stream OpenCorpus() => typeof( GnuCharacterClassTests ).Assembly.GetManifestResourceStream( "GnuCharacterClassCorpus.jsonl" )
		?? throw new InvalidDataException( "Missing GNU character-class corpus." );
	private static string Group( string syntax, string text ) => syntax == "Extended" ? String.Concat( "(", text, ")" ) : String.Concat( @"\(", text, @"\)" );
	private static IRegularExpressionProvider Provider( string syntax, IRegularExpressionCharacterClassProvider? classes = null ) => syntax switch {
		"Basic" => new GnuBasicRegularExpressionProvider( classes ?? PosixCLocaleRegularExpressionCharacterClassProvider.Instance ),
		"Extended" => new GnuExtendedRegularExpressionProvider( classes ?? PosixCLocaleRegularExpressionCharacterClassProvider.Instance ),
		_ => new GnuEmacsRegularExpressionProvider( classes ?? PosixCLocaleRegularExpressionCharacterClassProvider.Instance )
	};
	private static IPreparedCompiledRegularExpression Prepared( ICompiledRegularExpression expression ) => Assert.IsAssignableFrom<IPreparedCompiledRegularExpression>( expression );
	private sealed class ClassProbe : IRegularExpressionCharacterClassProvider {
		private static readonly IRegularExpressionCharacterClassProvider Inner = PosixCLocaleRegularExpressionCharacterClassProvider.Instance;
		internal int ValidationCalls { get; private set; }
		internal int MatchCalls { get; private set; }
		public bool IsSupportedClass( string name ) { this.ValidationCalls++; return Inner.IsSupportedClass( name ); }
		public bool IsCharacterClass( Rune value, string name, bool ignoreCase ) { this.MatchCalls++; return Inner.IsCharacterClass( value, name, ignoreCase ); }
		public bool IsWordCharacter( Rune value ) => Inner.IsWordCharacter( value );
		public int Compare( Rune left, Rune right, bool ignoreCase ) => Inner.Compare( left, right, ignoreCase );
		public bool AreCharactersEqual( Rune left, Rune right, bool ignoreCase ) => Inner.AreCharactersEqual( left, right, ignoreCase );
		public bool AreCollatingElementsEquivalent( Rune left, Rune right, bool ignoreCase ) => Inner.AreCollatingElementsEquivalent( left, right, ignoreCase );
	}
}
