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

public sealed class GnuOperatorTests {
	private static readonly IReadOnlyList<GnuOperatorCase> Corpus = GnuOperatorCorpus.Read( OpenCorpus() );
	public static IEnumerable<object[]> CaseIds() => Corpus.Select( item => new object[] { item.Id } );

	[Theory]
	[MemberData( nameof( CaseIds ) )]
	public async Task ProvidersMatchTheClassifiedCorpus( string id ) {
		var item = Assert.Single( Corpus, row => row.Id == id );
		var compiled = await Provider( item.Syntax ).CompileAsync( item.Pattern, new() {
			DisableGnuOperators = item.DisableGnuOperators, DisableBackReferences = item.DisableBackReferences,
			LimitedOperators = item.LimitedOperators, ContextIndependentAnchors = item.ContextIndependentAnchors,
			BackslashEscapeInBrackets = item.BackslashEscapeInBrackets,
			NewlineIsAlternation = item.NewlineIsAlternation, NewLineSensitive = item.NewLineSensitive
		} );
		if ( item.Expected is null ) {
			Assert.False( compiled.IsSuccess );
			Assert.Null( compiled.Expression );
			Assert.Equal( item.Diagnostic, compiled.Diagnostic!.Code.ToString() );
			Assert.Equal( item.PatternIndex, compiled.Diagnostic.PatternIndex );
			return;
		}
		Assert.True( compiled.IsSuccess, compiled.Diagnostic?.Message );
		await AssertSurfaces( compiled.Expression!, item.Input, item.Expected );
	}

	[Fact]
	public void OptionsDefaultToGnuOperators() {
		Assert.False( new RegularExpressionOptions().DisableGnuOperators );
		Assert.False( RegularExpressionOptions.GnuExprCompatibility.DisableGnuOperators );
		Assert.False( RegularExpressionOptions.GnuExtendedCompatibility.DisableGnuOperators );
		Assert.False( RegularExpressionOptions.GnuEmacsCompatibility.DisableGnuOperators );
		var original = new RegularExpressionOptions();
		Assert.True( ( original with { DisableGnuOperators = true } ).DisableGnuOperators );
		Assert.False( original.DisableGnuOperators );
	}




	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task OperatorsBecomeLiteralCharacters( string syntax ) {
		var provider = Provider( syntax );
		var options = new RegularExpressionOptions { DisableGnuOperators = true };
		await AssertSurfaces( provider.Compile( @"\w", options ).Expression!, "a", [] );
		var pattern = Group( syntax, @"\w" );
		await AssertSurfaces( provider.Compile( pattern, options ).Expression!, "aw", [[1, 2], [1, 2]] );
		await AssertSurfaces( provider.Compile( pattern ).Expression!, "aw", [[0, 1], [0, 1]] );
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public void LiteralOperatorsAgreeWithIndependentSearch( string syntax ) {
		foreach ( var symbol in String.Concat( "wWsS<>bB", (char)0x60, "'" ) ) {
			var literal = String.Concat( "x", symbol );
			var expression = Provider( syntax ).Compile( String.Concat( @"x\", symbol ), new() { DisableGnuOperators = true } ).Expression!;
			for ( var length = 0; length <= 6; length++ ) {
				for ( var bits = 0; bits < 1 << length; bits++ ) {
					var input = new string( Enumerable.Range( 0, length ).Select( index => ( bits & ( 1 << index ) ) == 0 ? 'x' : symbol ).ToArray() );
					var prepared = PreparedRegexInput.Prepare( input );
					for ( var start = 0; start <= length; start++ ) {
						foreach ( var atStart in new[] { false, true } ) {
							var position = input.IndexOf( literal, start, StringComparison.Ordinal );
							int[][] expected = position < 0 || ( atStart && position != start ) ? [] : [[position, position + 2]];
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
	public async Task OtherSyntaxControlsRemainIndependent( string syntax ) {
		var provider = Provider( syntax );
		var options = new RegularExpressionOptions {
			DisableGnuOperators = true, DisableBackReferences = true, LimitedOperators = true,
			NewlineIsAlternation = true, BackslashEscapeInBrackets = true, ContextIndependentAnchors = true,
			NewLineSensitive = true, LineSeparator = new Rune( ':' ), IgnoreCase = true
		};
		var pattern = String.Concat( "zz\n^^", Group( syntax, @"[\w]\s" ), @"\1", Plus( syntax ), "$$" );
		var expression = provider.Compile( pattern, options ).Expression!;
		var flags = new RegularExpressionMatchOptions { NotBeginningOfLine = true, NotEndOfLine = true };
		AssertSpans( [[2, 6], [2, 4]], TextSpans( await expression.MatchAsync( "x:WS1+:x", flags ) ) );
		AssertSpans( [[2, 6], [2, 4]], ByteSpans( await expression.MatchAsync( RegularExpressionPreparedByteInput.Prepare( "x:WS1+:x"u8.ToArray() ),
			new() { NotBeginningOfLine = true, NotEndOfLine = true } ) ) );
		await AssertSurfaces( provider.Compile( pattern, options with { NewlineIsAlternation = false } ).Expression!, "x:WS1+:x", [] );
		await AssertSurfaces( provider.Compile( @"\w", options with { DisableGnuOperators = false } ).Expression!, "a", [[0, 1]] );
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task CoordinatesAndValuesRetainOriginalInput( string syntax ) {
		const string input = "x😀SW";
		var pattern = String.Concat( "😀", Group( syntax, @"\s\W" ) );
		var expression = Provider( syntax ).Compile( pattern, new() { DisableGnuOperators = true, IgnoreCase = true } ).Expression!;
		foreach ( var result in new[] { expression.Match( input ), await expression.MatchAsync( input ),
			Prepared( expression ).MatchPrepared( PreparedRegexInput.Prepare( input ), new RegularExpressionMatchOptions() ) } ) {
			AssertSpans( [[1, 5], [3, 5]], TextSpans( result ) );
			Assert.Equal( "😀SW", result.Match!.Value );
			Assert.Equal( "SW", result.Match.Captures[0].Value );
		}
		var bytes = Encoding.UTF8.GetBytes( input );
		var inputOptions = new RegularExpressionInputOptions { DecodingMode = TextDecodingMode.Utf8 };
		var prepared = RegularExpressionPreparedByteInput.Prepare( bytes, inputOptions );
		foreach ( var result in new[] { expression.Match( bytes, inputOptions ), await expression.MatchAsync( bytes, inputOptions ),
			expression.Match( prepared ), await expression.MatchAsync( prepared ) } ) {
			AssertSpans( [[1, 7], [5, 7]], ByteSpans( result ) );
			Assert.Equal( Encoding.UTF8.GetBytes( "😀SW" ), result.Match!.Value.ToArray() );
			Assert.Equal( "SW"u8.ToArray(), result.Match.Captures[0].Value.ToArray() );
		}
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task DiagnosticsLimitsAndCancellationRetainTheirContracts( string syntax ) {
		var provider = Provider( syntax );
		var options = new RegularExpressionOptions { DisableGnuOperators = true, MaximumMatchStates = 1 };
		var invalid = provider.Compile( @"😀\b[", options );
		Assert.Equal( RegularExpressionDiagnosticCode.UnterminatedBracketExpression, invalid.Diagnostic!.Code );
		Assert.Equal( 4, invalid.Diagnostic.PatternIndex );
		var trailing = provider.Compile( @"😀\b\", options );
		Assert.Equal( RegularExpressionDiagnosticCode.TrailingEscape, trailing.Diagnostic!.Code );
		Assert.Equal( 4, trailing.Diagnostic.PatternIndex );
		const string pattern = @"w*\b";
		var limited = provider.Compile( pattern, options ).Expression!;
		Assert.Equal( RegularExpressionDiagnosticCode.MatchResourceLimitExceeded, limited.Match( "wwb" ).Diagnostic!.Code );
		var prepared = RegularExpressionPreparedByteInput.Prepare( "wwb"u8.ToArray() );
		Assert.Equal( RegularExpressionDiagnosticCode.MatchResourceLimitExceeded, limited.Match( prepared ).Diagnostic!.Code );
		var expression = provider.Compile( pattern, options with { MaximumMatchStates = 1000 } ).Expression!;
		using var cancellation = new CancellationTokenSource();
		cancellation.Cancel();
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => { _ = await provider.CompileAsync( pattern, options, cancellation.Token ); } );
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => { _ = await expression.MatchAsync( "wwb", cancellationToken: cancellation.Token ); } );
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => { _ = await expression.MatchAsync( prepared, cancellationToken: cancellation.Token ); } );
		await AssertSurfaces( expression, "wwb", [[0, 3]] );
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task ConcurrentOptionCopiesKeepIndependentMeanings( string syntax ) {
		var original = new RegularExpressionOptions();
		var pattern = Group( syntax, @"\w" );
		var operators = Provider( syntax ).Compile( pattern, original ).Expression!;
		var literals = Provider( syntax ).Compile( pattern, original with { DisableGnuOperators = true } ).Expression!;
		var input = RegularExpressionPreparedByteInput.Prepare( "a"u8.ToArray() );
		await Task.WhenAll( Enumerable.Range( 0, 32 ).Select( number => Task.Run( async () => {
			var disabled = number % 2 == 0;
			AssertSpans( disabled ? [] : [[0, 1], [0, 1]], ByteSpans( await ( disabled ? literals : operators ).MatchAsync( input ) ) );
		} ) ) );
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task LiteralOperatorsRemainRepeatable( string syntax ) {
		var provider = Provider( syntax );
		var options = new RegularExpressionOptions { DisableGnuOperators = true };
		await AssertSurfaces( provider.Compile( @"\b*", options ).Expression!, "bbb", [[0, 3]] );
		await AssertSurfaces( provider.Compile( String.Concat( @"\<", syntax == "Extended" ? "{2}" : @"\{2\}" ), options ).Expression!, "<<<", [[0, 2]] );
		await AssertSurfaces( provider.Compile( String.Concat( @"\", (char)0x60, Plus( syntax ) ), options ).Expression!, new string( (char)0x60, 3 ), [[0, 3]] );
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public async Task StrictProvidersKeepTheirOwnEscapeGrammars( bool extended ) {
		var compiled = extended ? PosixEreRegularExpressionProvider.Default.Compile( @"\w" )
			: PosixBreRegularExpressionProvider.Default.Compile( @"\w" );
		Assert.False( compiled.IsSuccess );
		Assert.Equal( RegularExpressionDiagnosticCode.UnsupportedSyntax, compiled.Diagnostic!.Code );
		var expression = extended ? PosixEreRegularExpressionProvider.Default.Compile( "[[:alnum:]]" ).Expression!
			: PosixBreRegularExpressionProvider.Default.Compile( "[[:alnum:]]" ).Expression!;
		await AssertSurfaces( expression, "a", [[0, 1]] );
	}

	[Theory]
	[InlineData( "classification" )]
	[InlineData( "syntax" )]
	[InlineData( "locale" )]
	[InlineData( "encoding" )]
	[InlineData( "non-ascii" )]
	[InlineData( "nul" )]
	[InlineData( "missing-flag" )]
	[InlineData( "null-span" )]
	[InlineData( "span" )]
	[InlineData( "duplicate" )]
	[InlineData( "empty" )]
	[InlineData( "malformed" )]
	[InlineData( "null" )]
	[InlineData( "unknown" )]
	[InlineData( "flag-type" )]
	[InlineData( "null-outcome" )]
	[InlineData( "error-without-diagnostic" )]
	[InlineData( "diagnostic-with-match" )]
	[InlineData( "error-index" )]
	[InlineData( "error-position" )]
	public void CorpusRejectsMalformedEvidence( string mutation ) {
		using var source = OpenCorpus();
		using var reader = new StreamReader( source );
		JsonNode row;
		do { row = JsonNode.Parse( reader.ReadLine()! )!; } while ( row["expected"] is null );
		switch ( mutation ) {
			case "classification": row["classification"] = "standard-required"; break;
			case "syntax": row["syntax"] = "Awk"; break;
			case "locale": row["locale"] = "en_US.UTF-8"; break;
			case "encoding": row["encoding"] = "UTF-8"; break;
			case "non-ascii": row["pattern"] = "é"; break;
			case "nul": row["input"] = "\0"; break;
			case "missing-flag": row.AsObject().Remove( "disableGnuOperators" ); break;
			case "null-span": row["expected"] = JsonNode.Parse( "[null]" ); break;
			case "span": row["expected"] = JsonNode.Parse( "[[0,99]]" ); break;
			case "unknown": row["unexpected"] = true; break;
			case "flag-type": row["disableGnuOperators"] = "false"; break;
			case "null-outcome": row["expected"] = null; break;
			case "error-without-diagnostic": row["expected"] = null; row["patternIndex"] = 0; break;
			case "diagnostic-with-match": row["diagnostic"] = "InvalidBackReference"; break;
			case "error-index":
			case "error-position":
				row["expected"] = null;
				row["diagnostic"] = "InvalidBackReference";
				row["patternIndex"] = mutation == "error-index" ? -1 : row["pattern"]!.GetValue<string>().Length;
				break;
		}
		var first = row.ToJsonString();
		var text = mutation switch {
			"duplicate" => String.Concat( first, "\n", first ),
			"empty" => String.Empty,
			"null" => "null",
			"malformed" => "{",
			_ => first
		};
		using var mutated = new MemoryStream( Encoding.UTF8.GetBytes( text ) );
		Assert.Throws<InvalidDataException>( () => GnuOperatorCorpus.Read( mutated ) );
	}



	private static string Plus( string syntax ) => syntax == "Basic" ? @"\+" : "+";
	private static string Group( string syntax, string pattern ) => syntax == "Extended"
		? String.Concat( "(", pattern, ")" )
		: String.Concat( @"\(", pattern, @"\)" );
	private static Stream OpenCorpus() => typeof( GnuOperatorTests ).Assembly.GetManifestResourceStream( "GnuOperatorCorpus.jsonl" )
		?? throw new InvalidDataException( "Missing GNU operator-control corpus." );
	private static IPreparedCompiledRegularExpression Prepared( ICompiledRegularExpression expression ) =>
		Assert.IsAssignableFrom<IPreparedCompiledRegularExpression>( expression );
	private static IRegularExpressionProvider Provider( string syntax ) => syntax switch {
		"Basic" => new GnuBasicRegularExpressionProvider( PosixCLocaleRegularExpressionCharacterClassProvider.Instance ),
		"Extended" => new GnuExtendedRegularExpressionProvider( PosixCLocaleRegularExpressionCharacterClassProvider.Instance ),
		_ => new GnuEmacsRegularExpressionProvider( PosixCLocaleRegularExpressionCharacterClassProvider.Instance )
	};
}
