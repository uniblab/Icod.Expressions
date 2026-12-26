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

public sealed class GnuLimitedTests {
	private static readonly IReadOnlyList<GnuLimitedCase> Corpus = GnuLimitedCorpus.Read( OpenCorpus() );
	public static IEnumerable<object[]> CaseIds() => Corpus.Select( item => new object[] { item.Id } );

	[Theory]
	[MemberData( nameof( CaseIds ) )]
	public async Task ProvidersMatchTheClassifiedCorpus( string id ) {
		var item = Assert.Single( Corpus, row => row.Id == id );
		var compiled = await Provider( item.Syntax ).CompileAsync( item.Pattern, new() {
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
	public void OptionsDefaultToFullOperators() {
		Assert.False( new RegularExpressionOptions().LimitedOperators );
		Assert.False( RegularExpressionOptions.GnuExprCompatibility.LimitedOperators );
		Assert.False( RegularExpressionOptions.GnuExtendedCompatibility.LimitedOperators );
		Assert.False( RegularExpressionOptions.GnuEmacsCompatibility.LimitedOperators );
		var original = new RegularExpressionOptions();
		Assert.True( ( original with { LimitedOperators = true } ).LimitedOperators );
		Assert.False( original.LimitedOperators );
	}


	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task LimitedOperatorsUseLiteralPunctuation( string syntax ) {
		var provider = Provider( syntax );
		var expression = provider.Compile( String.Concat( "a", Plus( syntax ) ), new() { LimitedOperators = true } ).Expression!;
		await AssertSurfaces( expression, "a+", [[0, 2]] );
		await AssertSurfaces( expression, "aa", [] );
		await AssertSurfaces( provider.Compile( String.Concat( "a", Plus( syntax ) ) ).Expression!, "aa", [[0, 2]] );
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public void LiteralPunctuationAgreesWithIndependentSearch( string syntax ) {
		foreach ( var punctuation in new[] { '+', '?', '|' } ) {
			var pattern = punctuation switch {
				'+' => String.Concat( "a", Plus( syntax ) ),
				'?' => String.Concat( "a", syntax == "Basic" ? @"\?" : "?" ),
				_ => String.Concat( "a", syntax == "Extended" ? "|" : @"\|" )
			};
			var expression = Provider( syntax ).Compile( pattern, new() { LimitedOperators = true } ).Expression!;
			for ( var length = 0; length <= 6; length++ ) {
				for ( var bits = 0; bits < 1 << length; bits++ ) {
					var input = new string( Enumerable.Range( 0, length ).Select( index => ( bits & ( 1 << index ) ) == 0 ? 'a' : punctuation ).ToArray() );
					var prepared = PreparedRegexInput.Prepare( input );
					for ( var start = 0; start <= length; start++ ) {
						foreach ( var atStart in new[] { false, true } ) {
							var position = input.IndexOf( String.Concat( "a", punctuation ), start, StringComparison.Ordinal );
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
	public async Task LfAlternationAndBracketQuotingRemainIndependent( string syntax ) {
		var provider = Provider( syntax );
		var options = new RegularExpressionOptions {
			LimitedOperators = true, NewlineIsAlternation = true, BackslashEscapeInBrackets = true,
			ContextIndependentAnchors = true, NewLineSensitive = true, LineSeparator = new Rune( ':' ), IgnoreCase = true
		};
		var pattern = String.Concat( "zz", Plus( syntax ), "\n^^[\\a]", syntax == "Extended" ? "|" : @"\|", "b$$" );
		var expression = provider.Compile( pattern, options ).Expression!;
		var flags = new RegularExpressionMatchOptions { NotBeginningOfLine = true, NotEndOfLine = true };
		AssertSpans( [[2, 5]], TextSpans( await expression.MatchAsync( "x:A|b:x", flags ) ) );
		AssertSpans( [[2, 5]], ByteSpans( await expression.MatchAsync( RegularExpressionPreparedByteInput.Prepare( "x:A|b:x"u8.ToArray() ),
			new() { NotBeginningOfLine = true, NotEndOfLine = true } ) ) );
		await AssertSurfaces( provider.Compile( pattern, options with { NewlineIsAlternation = false } ).Expression!, "x:A|b:x", [] );
		await AssertSurfaces( provider.Compile( @"\w", options ).Expression!, "+a", [[1, 2]] );
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task CoordinatesAndValuesRetainOriginalInput( string syntax ) {
		const string input = "x😀A+?|";
		var literal = String.Concat( "a", Plus( syntax ), syntax == "Basic" ? @"\?" : "?", syntax == "Extended" ? "|" : @"\|" );
		var pattern = String.Concat( "😀", Group( syntax, literal ) );
		var expression = Provider( syntax ).Compile( pattern, new() { LimitedOperators = true, IgnoreCase = true } ).Expression!;
		foreach ( var result in new[] { expression.Match( input ), await expression.MatchAsync( input ),
			Prepared( expression ).MatchPrepared( PreparedRegexInput.Prepare( input ), new RegularExpressionMatchOptions() ) } ) {
			AssertSpans( [[1, 7], [3, 7]], TextSpans( result ) );
			Assert.Equal( "😀A+?|", result.Match!.Value );
			Assert.Equal( "A+?|", result.Match.Captures[0].Value );
		}
		var bytes = Encoding.UTF8.GetBytes( input );
		var inputOptions = new RegularExpressionInputOptions { DecodingMode = TextDecodingMode.Utf8 };
		var prepared = RegularExpressionPreparedByteInput.Prepare( bytes, inputOptions );
		foreach ( var result in new[] { expression.Match( bytes, inputOptions ), await expression.MatchAsync( bytes, inputOptions ),
			expression.Match( prepared ), await expression.MatchAsync( prepared ) } ) {
			AssertSpans( [[1, 9], [5, 9]], ByteSpans( result ) );
			Assert.Equal( Encoding.UTF8.GetBytes( "😀A+?|" ), result.Match!.Value.ToArray() );
			Assert.Equal( Encoding.UTF8.GetBytes( "A+?|" ), result.Match.Captures[0].Value.ToArray() );
		}
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task DiagnosticsLimitsAndCancellationRetainTheirContracts( string syntax ) {
		var provider = Provider( syntax );
		var options = new RegularExpressionOptions { LimitedOperators = true, MaximumMatchStates = 1 };
		var invalid = provider.Compile( String.Concat( "😀a", Plus( syntax ), "[" ), options );
		Assert.Equal( RegularExpressionDiagnosticCode.UnterminatedBracketExpression, invalid.Diagnostic!.Code );
		Assert.Equal( syntax == "Basic" ? 5 : 4, invalid.Diagnostic.PatternIndex );
		var pattern = String.Concat( "a*", Plus( syntax ), "b" );
		var limited = provider.Compile( pattern, options ).Expression!;
		Assert.Equal( RegularExpressionDiagnosticCode.MatchResourceLimitExceeded, limited.Match( "aaa+b" ).Diagnostic!.Code );
		var prepared = RegularExpressionPreparedByteInput.Prepare( "aaa+b"u8.ToArray() );
		Assert.Equal( RegularExpressionDiagnosticCode.MatchResourceLimitExceeded, limited.Match( prepared ).Diagnostic!.Code );
		var expression = provider.Compile( pattern, options with { MaximumMatchStates = 1000 } ).Expression!;
		using var cancellation = new CancellationTokenSource();
		cancellation.Cancel();
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => { _ = await provider.CompileAsync( pattern, options, cancellation.Token ); } );
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => { _ = await expression.MatchAsync( "aaa+b", cancellationToken: cancellation.Token ); } );
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => { _ = await expression.MatchAsync( prepared, cancellationToken: cancellation.Token ); } );
		await AssertSurfaces( expression, "aaa+b", [[0, 5]] );
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task ConcurrentOptionCopiesKeepIndependentMeanings( string syntax ) {
		var original = new RegularExpressionOptions();
		var pattern = String.Concat( "a", Plus( syntax ) );
		var full = Provider( syntax ).Compile( pattern, original ).Expression!;
		var limited = Provider( syntax ).Compile( pattern, original with { LimitedOperators = true } ).Expression!;
		var input = RegularExpressionPreparedByteInput.Prepare( "a+"u8.ToArray() );
		await Task.WhenAll( Enumerable.Range( 0, 32 ).Select( number => Task.Run( async () => {
			var enabled = number % 2 == 0;
			AssertSpans( enabled ? [[0, 2]] : [[0, 1]], ByteSpans( await ( enabled ? limited : full ).MatchAsync( input ) ) );
		} ) ) );
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task EnabledLiteralOperatorsRemainRepeatable( string syntax ) {
		var provider = Provider( syntax );
		var options = new RegularExpressionOptions { LimitedOperators = true };
		var star = provider.Compile( String.Concat( Plus( syntax ), "*" ), options ).Expression!;
		var interval = provider.Compile( String.Concat( Plus( syntax ), syntax == "Extended" ? "{2}" : @"\{2\}" ), options ).Expression!;
		await AssertSurfaces( star, "+++", [[0, 3]] );
		await AssertSurfaces( interval, "+++", [[0, 2]] );
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public async Task StrictProvidersKeepTheirOwnOperatorGrammars( bool extended ) {
		var expression = extended ? PosixEreRegularExpressionProvider.Default.Compile( "a+" ).Expression!
			: PosixBreRegularExpressionProvider.Default.Compile( @"a\+" ).Expression!;
		await AssertSurfaces( expression, "a+", extended ? [[0, 1]] : [[0, 2]] );
		await AssertSurfaces( expression, "aa", extended ? [[0, 2]] : [] );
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
		var row = JsonNode.Parse( reader.ReadLine()! )!;
		switch ( mutation ) {
			case "classification": row["classification"] = "standard-required"; break;
			case "syntax": row["syntax"] = "Awk"; break;
			case "locale": row["locale"] = "en_US.UTF-8"; break;
			case "encoding": row["encoding"] = "UTF-8"; break;
			case "non-ascii": row["pattern"] = "é"; break;
			case "nul": row["input"] = "\0"; break;
			case "missing-flag": row.AsObject().Remove( "limitedOperators" ); break;
			case "null-span": row["expected"] = JsonNode.Parse( "[null]" ); break;
			case "span": row["expected"] = JsonNode.Parse( "[[0,99]]" ); break;
			case "unknown": row["unexpected"] = true; break;
			case "flag-type": row["limitedOperators"] = "false"; break;
			case "null-outcome": row["expected"] = null; break;
			case "error-without-diagnostic": row["expected"] = null; row["patternIndex"] = 0; break;
			case "diagnostic-with-match": row["diagnostic"] = "InvalidRepetitionOperator"; break;
			case "error-index":
			case "error-position":
				row["expected"] = null;
				row["diagnostic"] = "InvalidRepetitionOperator";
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
		Assert.Throws<InvalidDataException>( () => GnuLimitedCorpus.Read( mutated ) );
	}

	private static string Plus( string syntax ) => syntax == "Basic" ? @"\+" : "+";
	private static string Group( string syntax, string pattern ) => syntax == "Extended"
		? String.Concat( "(", pattern, ")" )
		: String.Concat( @"\(", pattern, @"\)" );
	private static Stream OpenCorpus() => typeof( GnuLimitedTests ).Assembly.GetManifestResourceStream( "GnuLimitedCorpus.jsonl" )
		?? throw new InvalidDataException( "Missing GNU limited-operator corpus." );
	private static IPreparedCompiledRegularExpression Prepared( ICompiledRegularExpression expression ) =>
		Assert.IsAssignableFrom<IPreparedCompiledRegularExpression>( expression );
	private static IRegularExpressionProvider Provider( string syntax ) => syntax switch {
		"Basic" => new GnuBasicRegularExpressionProvider( PosixCLocaleRegularExpressionCharacterClassProvider.Instance ),
		"Extended" => new GnuExtendedRegularExpressionProvider( PosixCLocaleRegularExpressionCharacterClassProvider.Instance ),
		_ => new GnuEmacsRegularExpressionProvider( PosixCLocaleRegularExpressionCharacterClassProvider.Instance )
	};
}
