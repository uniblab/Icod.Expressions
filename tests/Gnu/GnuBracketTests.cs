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

public sealed class GnuBracketTests {
	private static readonly IReadOnlyList<GnuBracketCase> Corpus = GnuBracketCorpus.Read( OpenCorpus() );
	public static IEnumerable<object[]> CaseIds() => Corpus.Select( item => new object[] { item.Id } );

	[Theory]
	[MemberData( nameof( CaseIds ) )]
	public async Task ProvidersMatchClassifiedBracketCases( string id ) {
		var item = Assert.Single( Corpus, row => row.Id == id );
		var result = await Provider( item.Syntax ).CompileAsync( item.Pattern, new() {
			BackslashEscapeInBrackets = item.BackslashEscapeInBrackets,
			NewlineIsAlternation = item.NewlineIsAlternation, NewLineSensitive = item.NewLineSensitive
		} );
		if ( item.Expected is null ) {
			Assert.False( result.IsSuccess );
			Assert.Null( result.Expression );
			Assert.Equal( item.Diagnostic, result.Diagnostic!.Code.ToString() );
			Assert.Equal( item.PatternIndex, result.Diagnostic.PatternIndex );
		} else {
			Assert.True( result.IsSuccess, result.Diagnostic?.Message );
			await AssertSurfaces( result.Expression!, item.Input, item.Expected );
		}
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task QuotesExcludeTheBackslashMember( string syntax ) {
		var expression = Provider( syntax ).Compile( @"[\a]", new() { BackslashEscapeInBrackets = true } ).Expression!;
		await AssertSurfaces( expression, @"\a", [[1, 2]] );
	}

	[Fact]
	public void DefaultsKeepLiteralBackslashes() {
		Assert.False( new RegularExpressionOptions().BackslashEscapeInBrackets );
		Assert.False( RegularExpressionOptions.GnuExprCompatibility.BackslashEscapeInBrackets );
		Assert.False( RegularExpressionOptions.GnuExtendedCompatibility.BackslashEscapeInBrackets );
		Assert.False( RegularExpressionOptions.GnuEmacsCompatibility.BackslashEscapeInBrackets );
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task MembershipAgreesWithIndependentAsciiSets( string syntax ) {
		foreach ( var enabled in new[] { false, true } ) {
			var expression = Provider( syntax ).Compile( @"[a\-c]", new() { BackslashEscapeInBrackets = enabled } ).Expression!;
			for ( var value = 1; value <= 127; value++ ) {
				var matches = enabled ? value is 'a' or '-' or 'c' : value == 'a' || value is >= '\\' and <= 'c';
				await AssertSurfaces( expression, ( (char)value ).ToString(), matches ? [[0, 1]] : [] );
			}
		}
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task QuotingAndLineOptionsComposeIndependently( string syntax ) {
		var options = new RegularExpressionOptions { BackslashEscapeInBrackets = true, NewlineIsAlternation = true,
			NewLineSensitive = true, LineSeparator = new Rune( '|' ), IgnoreCase = true };
		var provider = Provider( syntax );
		var expression = provider.Compile( "^z$\n^[\\a]$", options ).Expression!;
		AssertSpans( [[2, 3]], TextSpans( await expression.MatchAsync( "x|A|x",
			new() { NotBeginningOfLine = true, NotEndOfLine = true } ) ) );
		await AssertSurfaces( expression, "\\", [] );
		await AssertSurfaces( provider.Compile( "^z$\n^[\\a]$", options with { BackslashEscapeInBrackets = false } ).Expression!, "\\", [[0, 1]] );
		await AssertSurfaces( provider.Compile( "[\\\n]\nx", options ).Expression!, "x", [[0, 1]] );
		await AssertSurfaces( provider.Compile( @"\w[\a]", options ).Expression!, "Za", [[0, 2]] );
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task CoordinatesAndValuesRetainOriginalInput( string syntax ) {
		const string input = "x😀aA";
		var pattern = syntax == "Extended" ? "zz\n😀([\\a])\\1" : "zz\n😀\\([\\a]\\)\\1";
		var expression = Provider( syntax ).Compile( pattern, new() {
			BackslashEscapeInBrackets = true, NewlineIsAlternation = true, IgnoreCase = true
		} ).Expression!;
		foreach ( var result in new[] { expression.Match( input ), await expression.MatchAsync( input ),
			Prepared( expression ).MatchPrepared( PreparedRegexInput.Prepare( input ), new RegularExpressionMatchOptions() ) } ) {
			AssertSpans( [[1, 5], [3, 4]], TextSpans( result ) );
			Assert.Equal( "😀aA", result.Match!.Value );
			Assert.Equal( "a", result.Match.Captures[0].Value );
		}
		var bytes = Encoding.UTF8.GetBytes( input );
		var inputOptions = new RegularExpressionInputOptions { DecodingMode = TextDecodingMode.Utf8 };
		var prepared = RegularExpressionPreparedByteInput.Prepare( bytes, inputOptions );
		foreach ( var result in new[] { expression.Match( bytes, inputOptions ), await expression.MatchAsync( bytes, inputOptions ),
			expression.Match( prepared ), await expression.MatchAsync( prepared ) } ) {
			AssertSpans( [[1, 7], [5, 6]], ByteSpans( result ) );
			Assert.Equal( Encoding.UTF8.GetBytes( "😀aA" ), result.Match!.Value.ToArray() );
			Assert.Equal( "a"u8.ToArray(), result.Match.Captures[0].Value.ToArray() );
		}
		// A quoted supplementary scalar consumes one matching unit, not one surrogate.
		var scalar = Provider( syntax ).Compile( "[\\😀]", new() { BackslashEscapeInBrackets = true } ).Expression!;
		AssertSpans( [[0, 2]], TextSpans( scalar.Match( "😀" ) ) );
		AssertSpans( [[0, 4]], ByteSpans( await scalar.MatchAsync( RegularExpressionPreparedByteInput.Prepare( Encoding.UTF8.GetBytes( "😀" ) ) ) ) );
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task DiagnosticsKeepOriginalUtf16Offsets( string syntax ) {
		foreach ( var pattern in new[] { "😀[\\]", "😀[a\\" } ) {
			var options = new RegularExpressionOptions { BackslashEscapeInBrackets = true };
			foreach ( var result in new[] { Provider( syntax ).Compile( pattern, options ), await Provider( syntax ).CompileAsync( pattern, options ) } ) {
				Assert.False( result.IsSuccess );
				Assert.Null( result.Expression );
				Assert.Equal( RegularExpressionDiagnosticCode.UnterminatedBracketExpression, result.Diagnostic!.Code );
				Assert.Equal( 2, result.Diagnostic.PatternIndex );
			}
		}
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task CancellationAndFiniteLimitsRemainEffective( string syntax ) {
		var options = new RegularExpressionOptions { BackslashEscapeInBrackets = true, NewlineIsAlternation = true,
			IgnoreCase = true, MaximumMatchStates = 1 };
		var provider = Provider( syntax );
		var limited = provider.Compile( "zz\n[\\a]*b", options ).Expression!;
		var prepared = RegularExpressionPreparedByteInput.Prepare( "AAAb"u8.ToArray() );
		Assert.Equal( RegularExpressionDiagnosticCode.MatchResourceLimitExceeded, limited.Match( "AAAb" ).Diagnostic!.Code );
		Assert.Equal( RegularExpressionDiagnosticCode.MatchResourceLimitExceeded, limited.Match( prepared ).Diagnostic!.Code );
		var expression = provider.Compile( "zz\n[\\a]*b", options with { MaximumMatchStates = 1000 } ).Expression!;
		using var cancellation = new CancellationTokenSource();
		cancellation.Cancel();
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => { _ = await expression.MatchAsync( "AAAb", cancellationToken: cancellation.Token ); } );
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => { _ = await expression.MatchAsync( prepared, cancellationToken: cancellation.Token ); } );
		await AssertSurfaces( expression, "AAAb", [[0, 4]] );
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task ConcurrentOptionCopiesKeepIndependentMeanings( string syntax ) {
		var options = new RegularExpressionOptions();
		var provider = Provider( syntax );
		var literal = provider.Compile( @"[\a]", options ).Expression!;
		var quoted = provider.Compile( @"[\a]", options with { BackslashEscapeInBrackets = true } ).Expression!;
		Assert.False( options.BackslashEscapeInBrackets );
		var input = RegularExpressionPreparedByteInput.Prepare( "\\"u8.ToArray() );
		await Task.WhenAll( Enumerable.Range( 0, 32 ).Select( number => Task.Run( async () => {
			var enabled = number % 2 == 0;
			AssertSpans( enabled ? [] : [[0, 1]], ByteSpans( await ( enabled ? quoted : literal ).MatchAsync( input ) ) );
		} ) ) );
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public async Task StrictProvidersKeepLiteralBracketBackslashes( bool extended ) {
		var expression = extended ? PosixEreRegularExpressionProvider.Default.Compile( @"[\a]" ).Expression!
			: PosixBreRegularExpressionProvider.Default.Compile( @"[\a]" ).Expression!;
		await AssertSurfaces( expression, "\\", [[0, 1]] );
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
	[InlineData( "unclassified-error" )]
	[InlineData( "spurious-diagnostic" )]
	[InlineData( "missing-error-position" )]
	[InlineData( "bad-error-position" )]
	[InlineData( "unknown-error" )]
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
			case "missing-flag": row.AsObject().Remove( "backslashEscapeInBrackets" ); break;
			case "null-span": row["expected"] = JsonNode.Parse( "[null]" ); break;
			case "span": row["expected"] = JsonNode.Parse( "[[0,99]]" ); break;
			case "unknown": row["unexpected"] = true; break;
			case "flag-type": row["backslashEscapeInBrackets"] = "false"; break;
			case "unclassified-error": row["expected"] = null; break;
			case "spurious-diagnostic": row["diagnostic"] = "InvalidRange"; break;
			case "missing-error-position": row["expected"] = null; row["diagnostic"] = "InvalidRange"; break;
			case "bad-error-position": row["expected"] = null; row["diagnostic"] = "InvalidRange"; row["patternIndex"] = 99; break;
			case "unknown-error": row["expected"] = null; row["diagnostic"] = "TrailingEscape"; row["patternIndex"] = 0; break;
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
		Assert.Throws<InvalidDataException>( () => GnuBracketCorpus.Read( mutated ) );
	}

	private static Stream OpenCorpus() => typeof( GnuBracketTests ).Assembly.GetManifestResourceStream( "GnuBracketCorpus.jsonl" )
		?? throw new InvalidDataException( "Missing GNU bracket corpus." );
	private static IPreparedCompiledRegularExpression Prepared( ICompiledRegularExpression expression ) =>
		Assert.IsAssignableFrom<IPreparedCompiledRegularExpression>( expression );
	private static IRegularExpressionProvider Provider( string syntax ) => syntax switch {
		"Basic" => new GnuBasicRegularExpressionProvider( PosixCLocaleRegularExpressionCharacterClassProvider.Instance ),
		"Extended" => new GnuExtendedRegularExpressionProvider( PosixCLocaleRegularExpressionCharacterClassProvider.Instance ),
		_ => new GnuEmacsRegularExpressionProvider( PosixCLocaleRegularExpressionCharacterClassProvider.Instance )
	};
}
