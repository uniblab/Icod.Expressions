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

public sealed class GnuAnchorTests {
	private static readonly IReadOnlyList<GnuAnchorCase> Corpus = GnuAnchorCorpus.Read( OpenCorpus() );
	public static IEnumerable<object[]> CaseIds() => Corpus.Select( item => new object[] { item.Id } );

	[Theory]
	[MemberData( nameof( CaseIds ) )]
	public async Task ProvidersMatchTheClassifiedCorpus( string id ) {
		var item = Assert.Single( Corpus, row => row.Id == id );
		var compiled = await Provider( item.Syntax ).CompileAsync( item.Pattern, new() {
			ContextIndependentAnchors = item.ContextIndependentAnchors, BackslashEscapeInBrackets = item.BackslashEscapeInBrackets,
			NewlineIsAlternation = item.NewlineIsAlternation, NewLineSensitive = item.NewLineSensitive
		} );
		Assert.True( compiled.IsSuccess, compiled.Diagnostic?.Message );
		await AssertSurfaces( compiled.Expression!, item.Input, item.Expected );
	}

	[Fact]
	public void OptionsDefaultToContextDependentAnchors() {
		Assert.False( new RegularExpressionOptions().ContextIndependentAnchors );
		Assert.False( RegularExpressionOptions.GnuExprCompatibility.ContextIndependentAnchors );
		Assert.False( RegularExpressionOptions.GnuExtendedCompatibility.ContextIndependentAnchors );
		Assert.False( RegularExpressionOptions.GnuEmacsCompatibility.ContextIndependentAnchors );
		var original = new RegularExpressionOptions();
		Assert.True( ( original with { ContextIndependentAnchors = true } ).ContextIndependentAnchors );
		Assert.False( original.ContextIndependentAnchors );
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task MidBranchAnchorsUseZeroWidthAssertions( string syntax ) {
		var provider = Provider( syntax );
		await AssertSurfaces( provider.Compile( "a$\n^b", new() { ContextIndependentAnchors = true, NewLineSensitive = true } ).Expression!, "a\nb", [[0, 3]] );
		await AssertSurfaces( provider.Compile( "a^b", new() { ContextIndependentAnchors = true } ).Expression!, "a^b", [] );
		await AssertSurfaces( provider.Compile( "a^b" ).Expression!, "a^b", [[0, 3]] );
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public void AnchorsAgreeWithIndependentLineEnumeration( string syntax ) {
		var expression = Provider( syntax ).Compile( "^^a$$", new() { ContextIndependentAnchors = true, NewLineSensitive = true } ).Expression!;
		for ( var length = 0; length <= 6; length++ ) {
			for ( var bits = 0; bits < 1 << length; bits++ ) {
				var input = new string( Enumerable.Range( 0, length ).Select( index => ( bits & ( 1 << index ) ) == 0 ? 'a' : '\n' ).ToArray() );
				var prepared = PreparedRegexInput.Prepare( input );
				for ( var start = 0; start <= length; start++ ) {
					foreach ( var atStart in new[] { false, true } ) {
						var positions = Enumerable.Range( start, length - start ).Where( index => input[index] == 'a' &&
							( index == 0 || input[index - 1] == '\n' ) && ( index + 1 == length || input[index + 1] == '\n' ) &&
							( !atStart || index == start ) ).ToArray();
						int[][] expected = positions.Length == 0 ? [] : [[positions[0], positions[0] + 1]];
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
	public async Task LineSeparatorsAndBoundaryFlagsRemainIndependent( string syntax ) {
		var provider = Provider( syntax );
		var options = new RegularExpressionOptions { ContextIndependentAnchors = true, NewLineSensitive = true, LineSeparator = new Rune( '|' ), IgnoreCase = true };
		var expression = provider.Compile( "^^a$$", options ).Expression!;
		var flags = new RegularExpressionMatchOptions { NotBeginningOfLine = true, NotEndOfLine = true };
		AssertSpans( [[2, 3]], TextSpans( await expression.MatchAsync( "x|A|x", flags ) ) );
		AssertSpans( [[2, 3]], ByteSpans( await expression.MatchAsync( RegularExpressionPreparedByteInput.Prepare( "x|A|x"u8.ToArray() ),
			new() { NotBeginningOfLine = true, NotEndOfLine = true } ) ) );
		Assert.False( expression.Match( "A", new() { NotBeginningOfLine = true } ).IsMatch );
		Assert.False( expression.Match( "A", new() { NotEndOfLine = true } ).IsMatch );
		await AssertSurfaces( provider.Compile( "a$\n^b", options with { NewLineSensitive = false } ).Expression!, "a\nb", [] );
		await AssertSurfaces( provider.Compile( syntax == "Extended" ? @"a$\|^b" : "a$|^b", options ).Expression!, "A|b", [[0, 3]] );
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task CoordinatesAndValuesRetainOriginalInput( string syntax ) {
		const string input = "x\n😀A\nx";
		var pattern = syntax == "Extended" ? "^^(😀a)$$" : "^^\\(😀a\\)$$";
		var expression = Provider( syntax ).Compile( pattern, new() { ContextIndependentAnchors = true, NewLineSensitive = true, IgnoreCase = true } ).Expression!;
		foreach ( var result in new[] { expression.Match( input ), await expression.MatchAsync( input ),
			Prepared( expression ).MatchPrepared( PreparedRegexInput.Prepare( input ), new RegularExpressionMatchOptions() ) } ) {
			AssertSpans( [[2, 5], [2, 5]], TextSpans( result ) );
			Assert.Equal( "😀A", result.Match!.Value );
			Assert.Equal( "😀A", result.Match.Captures[0].Value );
		}
		var bytes = Encoding.UTF8.GetBytes( input );
		var inputOptions = new RegularExpressionInputOptions { DecodingMode = TextDecodingMode.Utf8 };
		var prepared = RegularExpressionPreparedByteInput.Prepare( bytes, inputOptions );
		foreach ( var result in new[] { expression.Match( bytes, inputOptions ), await expression.MatchAsync( bytes, inputOptions ),
			expression.Match( prepared ), await expression.MatchAsync( prepared ) } ) {
			AssertSpans( [[2, 7], [2, 7]], ByteSpans( result ) );
			Assert.Equal( Encoding.UTF8.GetBytes( "😀A" ), result.Match!.Value.ToArray() );
			Assert.Equal( Encoding.UTF8.GetBytes( "😀A" ), result.Match.Captures[0].Value.ToArray() );
		}
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task DiagnosticsLimitsAndCancellationRetainTheirContracts( string syntax ) {
		var provider = Provider( syntax );
		var options = new RegularExpressionOptions { ContextIndependentAnchors = true, MaximumMatchStates = 1 };
		var invalid = provider.Compile( "😀a^[", options );
		Assert.Equal( RegularExpressionDiagnosticCode.UnterminatedBracketExpression, invalid.Diagnostic!.Code );
		Assert.Equal( 4, invalid.Diagnostic.PatternIndex );
		var limited = provider.Compile( "^^a*b$$", options ).Expression!;
		Assert.Equal( RegularExpressionDiagnosticCode.MatchResourceLimitExceeded, limited.Match( "aaab" ).Diagnostic!.Code );
		var prepared = RegularExpressionPreparedByteInput.Prepare( "aaab"u8.ToArray() );
		Assert.Equal( RegularExpressionDiagnosticCode.MatchResourceLimitExceeded, limited.Match( prepared ).Diagnostic!.Code );
		var expression = provider.Compile( "^^a*b$$", options with { MaximumMatchStates = 1000 } ).Expression!;
		using var cancellation = new CancellationTokenSource();
		cancellation.Cancel();
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => { _ = await provider.CompileAsync( "^^a", options, cancellation.Token ); } );
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => { _ = await expression.MatchAsync( "aaab", cancellationToken: cancellation.Token ); } );
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => { _ = await expression.MatchAsync( prepared, cancellationToken: cancellation.Token ); } );
		await AssertSurfaces( expression, "aaab", [[0, 4]] );
	}

	[Theory]
	[InlineData( "Basic" )]
	[InlineData( "Extended" )]
	[InlineData( "Emacs" )]
	public async Task ConcurrentOptionCopiesKeepIndependentMeanings( string syntax ) {
		var original = new RegularExpressionOptions();
		var literal = Provider( syntax ).Compile( "a^b", original ).Expression!;
		var anchors = Provider( syntax ).Compile( "a^b", original with { ContextIndependentAnchors = true } ).Expression!;
		var input = RegularExpressionPreparedByteInput.Prepare( "a^b"u8.ToArray() );
		await Task.WhenAll( Enumerable.Range( 0, 32 ).Select( number => Task.Run( async () => {
			var enabled = number % 2 == 0;
			AssertSpans( enabled ? [] : [[0, 3]], ByteSpans( await ( enabled ? anchors : literal ).MatchAsync( input ) ) );
		} ) ) );
	}

	[Fact]
	public async Task StrictProvidersKeepTheirOwnAnchorGrammars() {
		await AssertSurfaces( PosixBreRegularExpressionProvider.Default.Compile( "a^b" ).Expression!, "a^b", [[0, 3]] );
		await AssertSurfaces( PosixEreRegularExpressionProvider.Default.Compile( "a^b" ).Expression!, "a^b", [] );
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
			case "missing-flag": row.AsObject().Remove( "contextIndependentAnchors" ); break;
			case "null-span": row["expected"] = JsonNode.Parse( "[null]" ); break;
			case "span": row["expected"] = JsonNode.Parse( "[[0,99]]" ); break;
			case "unknown": row["unexpected"] = true; break;
			case "flag-type": row["contextIndependentAnchors"] = "false"; break;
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
		Assert.Throws<InvalidDataException>( () => GnuAnchorCorpus.Read( mutated ) );
	}

	private static Stream OpenCorpus() => typeof( GnuAnchorTests ).Assembly.GetManifestResourceStream( "GnuAnchorCorpus.jsonl" )
		?? throw new InvalidDataException( "Missing GNU anchor corpus." );
	private static IPreparedCompiledRegularExpression Prepared( ICompiledRegularExpression expression ) =>
		Assert.IsAssignableFrom<IPreparedCompiledRegularExpression>( expression );
	private static IRegularExpressionProvider Provider( string syntax ) => syntax switch {
		"Basic" => new GnuBasicRegularExpressionProvider( PosixCLocaleRegularExpressionCharacterClassProvider.Instance ),
		"Extended" => new GnuExtendedRegularExpressionProvider( PosixCLocaleRegularExpressionCharacterClassProvider.Instance ),
		_ => new GnuEmacsRegularExpressionProvider( PosixCLocaleRegularExpressionCharacterClassProvider.Instance )
	};
}
