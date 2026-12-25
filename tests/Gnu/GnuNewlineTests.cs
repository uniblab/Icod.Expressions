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

public sealed class GnuNewlineTests {
	private static readonly IReadOnlyList<GnuNewlineCase> Corpus = GnuNewlineCorpus.Read( OpenCorpus() );
	public static IEnumerable<object[]> CaseIds() => Corpus.Select( item => new object[] { item.Id } );

	[Theory]
	[MemberData( nameof( CaseIds ) )]
	public async Task ProvidersMatchTheClassifiedCorpus( string id ) {
		var item = Assert.Single( Corpus, row => row.Id == id );
		var compiled = await Provider( item.Syntax ).CompileAsync( item.Pattern,
			new() { NewlineIsAlternation = item.NewlineIsAlternation, NewLineSensitive = item.NewLineSensitive } );
		Assert.True( compiled.IsSuccess, compiled.Diagnostic?.Message );
		await AssertSurfaces( compiled.Expression!, item.Input, item.Expected );
	}

	[Fact]
	public void OptionsDefaultToLiteralLf() {
		Assert.False( new RegularExpressionOptions().NewlineIsAlternation );
		Assert.False( RegularExpressionOptions.GnuExprCompatibility.NewlineIsAlternation );
		Assert.False( RegularExpressionOptions.GnuExtendedCompatibility.NewlineIsAlternation );
		Assert.False( RegularExpressionOptions.GnuEmacsCompatibility.NewlineIsAlternation );
		var original = new RegularExpressionOptions();
		Assert.True( ( original with { NewlineIsAlternation = true } ).NewlineIsAlternation );
		Assert.False( original.NewlineIsAlternation );
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public void AlternationAgreesWithIndependentSearchEnumeration( string syntax ) {
		var expression = Provider( syntax ).Compile( "ab\nba", new() { NewlineIsAlternation = true } ).Expression!;
		for ( var length = 0; length <= 6; length++ ) {
			for ( var bits = 0; bits < 1 << length; bits++ ) {
				var input = new string( Enumerable.Range( 0, length ).Select( index => ( bits & ( 1 << index ) ) == 0 ? 'a' : 'b' ).ToArray() );
				var prepared = PreparedRegexInput.Prepare( input );
				for ( var start = 0; start <= length; start++ ) {
					foreach ( var atStart in new[] { false, true } ) {
						var positions = new[] { input.IndexOf( "ab", start, StringComparison.Ordinal ), input.IndexOf( "ba", start, StringComparison.Ordinal ) }
							.Where( index => index >= 0 && ( !atStart || index == start ) ).ToArray();
						int[][] expected = positions.Length == 0 ? [] : [[positions.Min(), positions.Min() + 2]];
						var options = new RegularExpressionMatchOptions { StartIndex = start, RequireMatchAtStart = atStart };
						AssertSpans( expected, TextSpans( expression.Match( input, options ) ) );
						AssertSpans( expected, TextSpans( Prepared( expression ).MatchPrepared( prepared, options ) ) );
					}
				}
			}
		}
	}

	[Theory]
	[InlineData( "Basic", false )]
	[InlineData( "Basic", true )]
	[InlineData( "Extended", false )]
	[InlineData( "Extended", true )]
	[InlineData( "Emacs", false )]
	[InlineData( "Emacs", true )]
	public async Task PrefixOptimizationsNeverRequireTheFirstAlternative( string syntax, bool general ) {
		var expression = Provider( syntax ).Compile( general ? "zz.\nb$" : "zz\nb", new() { NewlineIsAlternation = true } ).Expression!;
		await AssertSurfaces( expression, general ? "b" : "bzz", [[0, 1]] );
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task PatternLfAndInputLineControlsAreIndependent( string syntax ) {
		var provider = Provider( syntax );
		var options = new RegularExpressionOptions { NewlineIsAlternation = true, NewLineSensitive = true, LineSeparator = new Rune( '|' ) };
		var expression = provider.Compile( "^a$\n^b$", options ).Expression!;
		var result = await expression.MatchAsync( "x|b|x", new() { NotBeginningOfLine = true, NotEndOfLine = true } );
		AssertSpans( [[2, 3]], TextSpans( result ) );
		await AssertSurfaces( provider.Compile( "^a$\n^b$", options with { NewlineIsAlternation = false } ).Expression!, "x|b|x", [] );
		await AssertSurfaces( provider.Compile( "a\rb\nc", options ).Expression!, "a\rb", [[0, 3]] );
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task CoordinatesAndValuesRetainOriginalInput( string syntax ) {
		const string input = "x😀aA";
		var pattern = syntax == "Extended" ? "zz\n😀(a)\\1" : "zz\n😀\\(a\\)\\1";
		var expression = Provider( syntax ).Compile( pattern, new() { NewlineIsAlternation = true, IgnoreCase = true } ).Expression!;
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
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task CancellationAndFiniteLimitsApplyToEveryAlternative( string syntax ) {
		var options = new RegularExpressionOptions { NewlineIsAlternation = true, IgnoreCase = true, MaximumMatchStates = 1 };
		var provider = Provider( syntax );
		var limited = provider.Compile( "z\na*b", options ).Expression!;
		var prepared = RegularExpressionPreparedByteInput.Prepare( "AAAb"u8.ToArray() );
		Assert.Equal( RegularExpressionDiagnosticCode.MatchResourceLimitExceeded, limited.Match( "AAAb" ).Diagnostic!.Code );
		Assert.Equal( RegularExpressionDiagnosticCode.MatchResourceLimitExceeded, limited.Match( prepared ).Diagnostic!.Code );
		var expression = provider.Compile( "z\na*b", options with { MaximumMatchStates = 1000 } ).Expression!;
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
		var provider = Provider( syntax );
		var original = new RegularExpressionOptions();
		var literal = provider.Compile( "aa\nb", original ).Expression!;
		var alternatives = provider.Compile( "aa\nb", original with { NewlineIsAlternation = true } ).Expression!;
		var input = RegularExpressionPreparedByteInput.Prepare( "b"u8.ToArray() );
		await Task.WhenAll( Enumerable.Range( 0, 32 ).Select( number => Task.Run( async () => {
			var enabled = number % 2 == 0;
			AssertSpans( enabled ? [[0, 1]] : [], ByteSpans( await ( enabled ? alternatives : literal ).MatchAsync( input ) ) );
		} ) ) );
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public async Task StrictProvidersKeepLiteralPatternLf( bool extended ) {
		var expression = extended ? PosixEreRegularExpressionProvider.Default.Compile( "a\nb" ).Expression!
			: PosixBreRegularExpressionProvider.Default.Compile( "a\nb" ).Expression!;
		await AssertSurfaces( expression, "a\nb", [[0, 3]] );
		await AssertSurfaces( expression, "b", [] );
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
			case "missing-flag": row.AsObject().Remove( "newlineIsAlternation" ); break;
			case "null-span": row["expected"] = JsonNode.Parse( "[null]" ); break;
			case "span": row["expected"] = JsonNode.Parse( "[[0,99]]" ); break;
			case "unknown": row["unexpected"] = true; break;
			case "flag-type": row["newlineIsAlternation"] = "false"; break;
			case "null-outcome": row["expected"] = null; break;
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
		Assert.Throws<InvalidDataException>( () => GnuNewlineCorpus.Read( mutated ) );
	}

	private static Stream OpenCorpus() => typeof( GnuNewlineTests ).Assembly.GetManifestResourceStream( "GnuNewlineCorpus.jsonl" )
		?? throw new InvalidDataException( "Missing GNU newline corpus." );
	private static IPreparedCompiledRegularExpression Prepared( ICompiledRegularExpression expression ) =>
		Assert.IsAssignableFrom<IPreparedCompiledRegularExpression>( expression );
	private static IRegularExpressionProvider Provider( string syntax ) => syntax switch {
		"Basic" => new GnuBasicRegularExpressionProvider( PosixCLocaleRegularExpressionCharacterClassProvider.Instance ),
		"Extended" => new GnuExtendedRegularExpressionProvider( PosixCLocaleRegularExpressionCharacterClassProvider.Instance ),
		_ => new GnuEmacsRegularExpressionProvider( PosixCLocaleRegularExpressionCharacterClassProvider.Instance )
	};
}
