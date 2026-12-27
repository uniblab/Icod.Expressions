using System.Text;
using System.Text.Json.Nodes;
using Icod.CommandFramework.RegularExpressions;
using Icod.CommandFramework.Text;
using Icod.Expressions.Bre;
using Icod.Expressions.Ere;
using Icod.Expressions.Gnu;
using Icod.Expressions.Gnu.Conformance;
using Xunit;
using static Icod.Expressions.Tests.Conformance.PosixMatchAssertions;

namespace Icod.Expressions.Tests.Gnu;

public sealed class GnuBackReferenceTests {
	private static readonly IReadOnlyList<GnuBackReferenceCase> Corpus = GnuBackReferenceCorpus.Read( OpenCorpus() );
	public static IEnumerable<object[]> CaseIds() => Corpus.Select( item => new object[] { item.Id } );

	[Theory]
	[MemberData( nameof( CaseIds ) )]
	public async Task ProvidersMatchTheClassifiedCorpus( string id ) {
		var item = Assert.Single( Corpus, row => row.Id == id );
		var compiled = await Provider( item.Syntax ).CompileAsync( item.Pattern, new() {
			DisableBackReferences = item.DisableBackReferences, LimitedOperators = item.LimitedOperators,
			ContextIndependentAnchors = item.ContextIndependentAnchors, BackslashEscapeInBrackets = item.BackslashEscapeInBrackets,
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
	public void OptionsDefaultToBackReferences() {
		Assert.False( new RegularExpressionOptions().DisableBackReferences );
		Assert.False( RegularExpressionOptions.GnuExprCompatibility.DisableBackReferences );
		Assert.False( RegularExpressionOptions.GnuExtendedCompatibility.DisableBackReferences );
		Assert.False( RegularExpressionOptions.GnuEmacsCompatibility.DisableBackReferences );
		var original = new RegularExpressionOptions();
		Assert.True( ( original with { DisableBackReferences = true } ).DisableBackReferences );
		Assert.False( original.DisableBackReferences );
	}

	[Theory]
	[InlineData( "Basic", @"😀\(a\)\|b\1", 10 )]
	[InlineData( "Extended", @"😀(a)|b\1", 7 )]
	[InlineData( "Emacs", @"😀\(a\)\|b\1", 10 )]
	public async Task SiblingReferencesFailAtTheOriginalBackslash( string syntax, string pattern, int position ) {
		var provider = Provider( syntax );
		foreach ( var suppress in new[] { false, true } ) {
			var options = new RegularExpressionOptions { SuppressCaptures = suppress };
			AssertInvalidReference( provider.Compile( pattern, options ), position );
			AssertInvalidReference( await provider.CompileAsync( pattern, options ), position );
		}
	}

	[Theory]
	[InlineData( true, true )]
	[InlineData( true, false )]
	[InlineData( false, true )]
	[InlineData( false, false )]
	public async Task OnlyActiveAlternationSeparatesReferenceScopes( bool bareGroups, bool bareBar ) {
		var provider = GnuRegularExpressionProvider.Default;
		var options = GnuRegexProfiles.PosixExtended with {
			BareGroupParentheses = bareGroups, BareAlternationBar = bareBar
		};
		var group = bareGroups ? "(a)" : @"\(a\)";
		var active = bareBar ? "|" : @"\|";
		var literal = bareBar ? @"\|" : "|";
		var prefix = String.Concat( group, active, "b" );
		var invalid = String.Concat( prefix, @"\1" );
		AssertInvalidReference( provider.Compile( invalid, options ), prefix.Length );
		await AssertSurfaces( provider.Compile( invalid, options with { DisableBackReferences = true } ).Expression!,
			"b1", [[0, 2], [-1, -1]] );
		await AssertSurfaces( provider.Compile( String.Concat( group, literal, @"b\1" ), options ).Expression!,
			"a|ba", [[0, 4], [0, 1]] );

		var limited = options with { LimitedOperators = true, NewlineIsAlternation = true };
		await AssertSurfaces( provider.Compile( invalid, limited ).Expression!, "a|ba", [[0, 4], [0, 1]] );
		AssertInvalidReference( await provider.CompileAsync( String.Concat( group, "\nb", @"\1" ), limited ), group.Length + 2 );
	}

	[Fact]
	public async Task CompletedAlternationExposesEveryBranchWithoutInventingParticipation() {
		var provider = GnuExtendedRegularExpressionProvider.Default;
		var middle = provider.Compile( @"((a)|(b)|(c))\3" ).Expression!;
		await AssertSurfaces( middle, "bb", [[0, 2], [0, 1], [-1, -1], [0, 1], [-1, -1]] );
		await AssertSurfaces( middle, "cc", [] );
		var final = provider.Compile( @"((a)|(b)|(c))\4" ).Expression!;
		await AssertSurfaces( final, "cc", [[0, 2], [0, 1], [-1, -1], [-1, -1], [0, 1]] );
	}

	[Fact]
	public void AlternationScopesIncludeTheNinthReference() {
		var provider = GnuExtendedRegularExpressionProvider.Default;
		const string groups = "(a)(b)(c)(d)(e)(f)(g)(h)(i)";
		AssertInvalidReference( provider.Compile( String.Concat( groups, @"|x\9" ) ), groups.Length + 2 );
		var expression = provider.Compile( String.Concat( groups, @"(x|\9)" ) ).Expression!;
		Assert.Equal( "abcdefghii", expression.Match( "abcdefghii" ).Match?.Value );
	}

	[Fact]
	public void LaterCaptureNumbersCannotMakeAnUnavailableFirstGroupVisible() {
		// Group 33 must not alias the still-open group 1.
		var prefix = String.Concat( "(", String.Concat( Enumerable.Repeat( "(a)", 32 ) ) );
		AssertInvalidReference( GnuExtendedRegularExpressionProvider.Default.Compile( String.Concat( prefix, @"\1)" ) ), prefix.Length );
	}

	[Fact]
	public async Task StrictBreKeepsLiteralBarsAndStrictEreRejectsReferences() {
		var literal = PosixBreRegularExpressionProvider.Default.Compile( @"\(a\)\|b\1" ).Expression!;
		await AssertSurfaces( literal, "a|ba", [[0, 4], [0, 1]] );
		AssertInvalidReference( PosixEreRegularExpressionProvider.Default.Compile( @"(a)\1|b" ), 3 );
	}

	private static void AssertInvalidReference( RegularExpressionCompileResult result, int position ) {
		Assert.False( result.IsSuccess );
		Assert.Null( result.Expression );
		Assert.Equal( RegularExpressionDiagnosticCode.InvalidBackReference, result.Diagnostic!.Code );
		Assert.Equal( position, result.Diagnostic.PatternIndex );
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task ReferencesBecomeLiteralDigits( string syntax ) {
		var provider = Provider( syntax );
		var compiled = provider.Compile( @"\1", new() { DisableBackReferences = true } );
		Assert.True( compiled.IsSuccess, compiled.Diagnostic?.Message );
		await AssertSurfaces( compiled.Expression!, "x1", [[1, 2]] );
		var pattern = String.Concat( Group( syntax, "a" ), @"\1" );
		await AssertSurfaces( provider.Compile( pattern, new() { DisableBackReferences = true } ).Expression!, "a1", [[0, 2], [0, 1]] );
		await AssertSurfaces( provider.Compile( pattern ).Expression!, "aa", [[0, 2], [0, 1]] );
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public void DigitEscapesAgreeWithIndependentSearch( string syntax ) {
		foreach ( var digit in "123456789" ) {
			var literal = String.Concat( "a", digit );
			var expression = Provider( syntax ).Compile( String.Concat( @"a\", digit ), new() { DisableBackReferences = true } ).Expression!;
			for ( var length = 0; length <= 6; length++ ) {
				for ( var bits = 0; bits < 1 << length; bits++ ) {
					var input = new string( Enumerable.Range( 0, length ).Select( index => ( bits & ( 1 << index ) ) == 0 ? 'a' : digit ).ToArray() );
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
			DisableBackReferences = true, LimitedOperators = true, NewlineIsAlternation = true, BackslashEscapeInBrackets = true,
			ContextIndependentAnchors = true, NewLineSensitive = true, LineSeparator = new Rune( ':' ), IgnoreCase = true
		};
		var pattern = String.Concat( "zz\n^^", Group( syntax, @"[\a]" ), @"\1", Plus( syntax ), "$$" );
		var expression = provider.Compile( pattern, options ).Expression!;
		var flags = new RegularExpressionMatchOptions { NotBeginningOfLine = true, NotEndOfLine = true };
		AssertSpans( [[2, 5], [2, 3]], TextSpans( await expression.MatchAsync( "x:A1+:x", flags ) ) );
		AssertSpans( [[2, 5], [2, 3]], ByteSpans( await expression.MatchAsync( RegularExpressionPreparedByteInput.Prepare( "x:A1+:x"u8.ToArray() ),
			new() { NotBeginningOfLine = true, NotEndOfLine = true } ) ) );
		await AssertSurfaces( provider.Compile( pattern, options with { NewlineIsAlternation = false } ).Expression!, "x:A1+:x", [] );
		await AssertSurfaces( provider.Compile( @"\w", options ).Expression!, "+1", [[1, 2]] );
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task CoordinatesAndValuesRetainOriginalInput( string syntax ) {
		const string input = "x😀A1";
		var pattern = String.Concat( "😀", Group( syntax, "a" ), @"\1" );
		var expression = Provider( syntax ).Compile( pattern, new() { DisableBackReferences = true, IgnoreCase = true } ).Expression!;
		foreach ( var result in new[] { expression.Match( input ), await expression.MatchAsync( input ),
			Prepared( expression ).MatchPrepared( PreparedRegexInput.Prepare( input ), new RegularExpressionMatchOptions() ) } ) {
			AssertSpans( [[1, 5], [3, 4]], TextSpans( result ) );
			Assert.Equal( "😀A1", result.Match!.Value );
			Assert.Equal( "A", result.Match.Captures[0].Value );
		}
		var bytes = Encoding.UTF8.GetBytes( input );
		var inputOptions = new RegularExpressionInputOptions { DecodingMode = TextDecodingMode.Utf8 };
		var prepared = RegularExpressionPreparedByteInput.Prepare( bytes, inputOptions );
		foreach ( var result in new[] { expression.Match( bytes, inputOptions ), await expression.MatchAsync( bytes, inputOptions ),
			expression.Match( prepared ), await expression.MatchAsync( prepared ) } ) {
			AssertSpans( [[1, 7], [5, 6]], ByteSpans( result ) );
			Assert.Equal( Encoding.UTF8.GetBytes( "😀A1" ), result.Match!.Value.ToArray() );
			Assert.Equal( "A"u8.ToArray(), result.Match.Captures[0].Value.ToArray() );
		}
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task DiagnosticsLimitsAndCancellationRetainTheirContracts( string syntax ) {
		var provider = Provider( syntax );
		var options = new RegularExpressionOptions { DisableBackReferences = true, MaximumMatchStates = 1 };
		var invalid = provider.Compile( @"😀\1[", options );
		Assert.Equal( RegularExpressionDiagnosticCode.UnterminatedBracketExpression, invalid.Diagnostic!.Code );
		Assert.Equal( 4, invalid.Diagnostic.PatternIndex );
		var trailing = provider.Compile( @"😀\1\", options );
		Assert.Equal( RegularExpressionDiagnosticCode.TrailingEscape, trailing.Diagnostic!.Code );
		Assert.Equal( 4, trailing.Diagnostic.PatternIndex );
		const string pattern = @"a*\1";
		var limited = provider.Compile( pattern, options ).Expression!;
		Assert.Equal( RegularExpressionDiagnosticCode.MatchResourceLimitExceeded, limited.Match( "aaa1" ).Diagnostic!.Code );
		var prepared = RegularExpressionPreparedByteInput.Prepare( "aaa1"u8.ToArray() );
		Assert.Equal( RegularExpressionDiagnosticCode.MatchResourceLimitExceeded, limited.Match( prepared ).Diagnostic!.Code );
		var expression = provider.Compile( pattern, options with { MaximumMatchStates = 1000 } ).Expression!;
		using var cancellation = new CancellationTokenSource();
		cancellation.Cancel();
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => { _ = await provider.CompileAsync( pattern, options, cancellation.Token ); } );
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => { _ = await expression.MatchAsync( "aaa1", cancellationToken: cancellation.Token ); } );
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => { _ = await expression.MatchAsync( prepared, cancellationToken: cancellation.Token ); } );
		await AssertSurfaces( expression, "aaa1", [[0, 4]] );
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task ConcurrentOptionCopiesKeepIndependentMeanings( string syntax ) {
		var original = new RegularExpressionOptions();
		var pattern = String.Concat( Group( syntax, "a" ), @"\1" );
		var references = Provider( syntax ).Compile( pattern, original ).Expression!;
		var digits = Provider( syntax ).Compile( pattern, original with { DisableBackReferences = true } ).Expression!;
		var input = RegularExpressionPreparedByteInput.Prepare( "a1"u8.ToArray() );
		await Task.WhenAll( Enumerable.Range( 0, 32 ).Select( number => Task.Run( async () => {
			var disabled = number % 2 == 0;
			AssertSpans( disabled ? [[0, 2], [0, 1]] : [], ByteSpans( await ( disabled ? digits : references ).MatchAsync( input ) ) );
		} ) ) );
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task LiteralDigitsRemainRepeatable( string syntax ) {
		var provider = Provider( syntax );
		var options = new RegularExpressionOptions { DisableBackReferences = true };
		await AssertSurfaces( provider.Compile( @"\1*", options ).Expression!, "111", [[0, 3]] );
		await AssertSurfaces( provider.Compile( String.Concat( @"\2", syntax == "Extended" ? "{2}" : @"\{2\}" ), options ).Expression!, "222", [[0, 2]] );
		await AssertSurfaces( provider.Compile( String.Concat( @"\3", Plus( syntax ) ), options ).Expression!, "333", [[0, 3]] );
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public async Task StrictProvidersKeepTheirOwnReferenceGrammars( bool extended ) {
		if ( extended ) {
			var compiled = PosixEreRegularExpressionProvider.Default.Compile( @"(a)\1" );
			Assert.False( compiled.IsSuccess );
			Assert.Equal( RegularExpressionDiagnosticCode.InvalidBackReference, compiled.Diagnostic!.Code );
			return;
		}
		var expression = PosixBreRegularExpressionProvider.Default.Compile( @"\(a\)\1" ).Expression!;
		await AssertSurfaces( expression, "aa", [[0, 2], [0, 1]] );
		await AssertSurfaces( expression, "a1", [] );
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
			case "missing-flag": row.AsObject().Remove( "disableBackReferences" ); break;
			case "null-span": row["expected"] = JsonNode.Parse( "[null]" ); break;
			case "span": row["expected"] = JsonNode.Parse( "[[0,99]]" ); break;
			case "unknown": row["unexpected"] = true; break;
			case "flag-type": row["disableBackReferences"] = "false"; break;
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
		Assert.Throws<InvalidDataException>( () => GnuBackReferenceCorpus.Read( mutated ) );
	}


	private static string Plus( string syntax ) => syntax == "Basic" ? @"\+" : "+";
	private static string Group( string syntax, string pattern ) => syntax == "Extended"
		? String.Concat( "(", pattern, ")" )
		: String.Concat( @"\(", pattern, @"\)" );
	private static Stream OpenCorpus() => typeof( GnuBackReferenceTests ).Assembly.GetManifestResourceStream( "GnuBackReferenceCorpus.jsonl" )
		?? throw new InvalidDataException( "Missing GNU backreference-control corpus." );
	private static IPreparedCompiledRegularExpression Prepared( ICompiledRegularExpression expression ) =>
		Assert.IsAssignableFrom<IPreparedCompiledRegularExpression>( expression );
	private static IRegularExpressionProvider Provider( string syntax ) => syntax switch {
		"Basic" => new GnuBasicRegularExpressionProvider( PosixCLocaleRegularExpressionCharacterClassProvider.Instance ),
		"Extended" => new GnuExtendedRegularExpressionProvider( PosixCLocaleRegularExpressionCharacterClassProvider.Instance ),
		_ => new GnuEmacsRegularExpressionProvider( PosixCLocaleRegularExpressionCharacterClassProvider.Instance )
	};
}
