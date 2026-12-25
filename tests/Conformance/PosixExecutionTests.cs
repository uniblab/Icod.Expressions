using System.Text;
using System.Text.Json.Nodes;
using Icod.CommandFramework.RegularExpressions;
using Icod.CommandFramework.Text;
using Icod.Expressions.Bre;
using Icod.Expressions.Conformance;
using Icod.Expressions.Ere;
using Icod.Expressions.Posix;
using Xunit;
using static Icod.Expressions.Tests.Conformance.PosixMatchAssertions;

namespace Icod.Expressions.Tests.Conformance;

public sealed class PosixExecutionTests {
	private static readonly IReadOnlyList<PosixExecutionCase> Corpus = PosixExecutionCorpus.Read( OpenCorpus() );
	public static IEnumerable<object[]> CaseIds() => Corpus.Select( item => new object[] { item.Id } );

	[Theory]
	[MemberData( nameof( CaseIds ) )]
	public async Task StrictExecutionMatchesStandardCases( string id ) {
		var item = Assert.Single( Corpus, row => row.Id == id );
		var expression = Provider( item.Dialect == "ERE" ).Compile( item.Pattern,
			new() { NewLineSensitive = item.NewLineSensitive } ).Expression!;
		await AssertAscii( expression, item.Input, item.Posix, item.NotBeginningOfLine, item.NotEndOfLine );
	}

	[Theory]
	[MemberData( nameof( CaseIds ) )]
	public async Task GnuExecutionMatchesSharedCases( string id ) {
		var item = Assert.Single( Corpus, row => row.Id == id );
		IRegularExpressionProvider provider = item.Dialect == "ERE"
			? new GnuExtendedRegularExpressionProvider( PosixCLocaleRegularExpressionCharacterClassProvider.Instance )
			: new GnuBasicRegularExpressionProvider( PosixCLocaleRegularExpressionCharacterClassProvider.Instance );
		var expression = provider.Compile( item.Pattern, new() { NewLineSensitive = item.NewLineSensitive } ).Expression!;
		await AssertAscii( expression, item.Input, item.Posix, item.NotBeginningOfLine, item.NotEndOfLine );
	}

	[Theory]
	[InlineData( false, false )]
	[InlineData( false, true )]
	[InlineData( true, false )]
	[InlineData( true, true )]
	public async Task ExecutionFlagsSuppressSubjectEdges( bool extended, bool beginning ) {
		var expression = Provider( extended ).Compile( beginning ? "^a" : "a$" ).Expression!;
		await AssertAscii( expression, "a", [], beginning, !beginning );
	}

	[Fact]
	public void DefaultFlagsPreserveExistingOptions() {
		Assert.False( new RegularExpressionMatchOptions().NotBeginningOfLine );
		Assert.False( new RegularExpressionMatchOptions().NotEndOfLine );
		Assert.False( new RegularExpressionByteMatchOptions().NotBeginningOfLine );
		Assert.False( new RegularExpressionByteMatchOptions().NotEndOfLine );
	}

	[Theory]
	[InlineData( 0 )]
	[InlineData( 1 )]
	[InlineData( 2 )]
	public async Task GnuSubjectAndWordAssertionsKeepTheirMeanings( int profile ) {
		foreach ( var pattern in new[] { @"\`a\'", @"\ba\b" } ) {
			var expression = Gnu( profile ).Compile( pattern ).Expression!;
			await AssertAscii( expression, "a", [[0, 1]], true, true );
		}
		await AssertAscii( Gnu( profile ).Compile( "a" ).Expression!, "xa", [[1, 2]], true, true );
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public async Task SearchOffsetsDoNotRedefineSubjectBoundaries( bool extended ) {
		var expression = Provider( extended ).Compile( "^a$", new() { NewLineSensitive = true } ).Expression!;
		await AssertAscii( expression, "x\na\nb", [[2, 3]], true, true, start: 2, atStart: true );
		await AssertAscii( expression, "xa", [], false, false, start: 1, atStart: true );
		await AssertAscii( expression, "\na", [], true, true, start: 1, atStart: true );
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public async Task FlagsPreserveUtf16AndSourceByteCoordinates( bool extended ) {
		const string input = "😀\na\n😀";
		var expression = Provider( extended ).Compile( "^a$", new() { NewLineSensitive = true } ).Expression!;
		var options = new RegularExpressionMatchOptions { StartIndex = 3, RequireMatchAtStart = true,
			NotBeginningOfLine = true, NotEndOfLine = true };
		int[][] text = [[3, 4]];
		AssertSpans( text, TextSpans( expression.Match( input, options ) ) );
		AssertSpans( text, TextSpans( await expression.MatchAsync( input, options ) ) );
		AssertSpans( text, TextSpans( Prepared( expression ).MatchPrepared( PreparedRegexInput.Prepare( input ), options ) ) );
		foreach ( var mode in new[] { TextDecodingMode.Bytes, TextDecodingMode.Utf8 } ) {
			await AssertBytes( expression, Encoding.UTF8.GetBytes( input ), [[5, 6]],
				new() { DecodingMode = mode }, new() { StartByteOffset = 5, RequireMatchAtStart = true,
					NotBeginningOfLine = true, NotEndOfLine = true } );
		}
	}

	[Theory]
	[InlineData( 0 )]
	[InlineData( 1 )]
	[InlineData( 2 )]
	public async Task GnuCustomSeparatorsRetainInternalBoundaries( int profile ) {
		var expression = Gnu( profile ).Compile( "^a$", new() { NewLineSensitive = true, LineSeparator = new Rune( '|' ) } ).Expression!;
		await AssertAscii( expression, "|a|", [[1, 2]], true, true );
		await AssertAscii( expression, "a", [], true, true );
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public async Task ConcurrentPreparedSearchesKeepIndependentFlags( bool extended ) {
		var expression = Provider( extended ).Compile( "^a$" ).Expression!;
		var input = RegularExpressionPreparedByteInput.Prepare( "a"u8.ToArray() );
		await Task.WhenAll( Enumerable.Range( 0, 32 ).Select( number => Task.Run( async () => {
			var suppress = number % 2 == 0;
			var result = await expression.MatchAsync( input, new() { NotBeginningOfLine = suppress, NotEndOfLine = suppress } );
			AssertSpans( suppress ? [] : [[0, 1]], ByteSpans( result ) );
		} ) ) );
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public async Task CancellationAndFiniteBudgetsStillApply( bool extended ) {
		var expression = Provider( extended ).Compile( "^", new() { MaximumMatchStates = 1 } ).Expression!;
		var options = new RegularExpressionMatchOptions { NotBeginningOfLine = true, NotEndOfLine = true };
		Assert.Equal( RegularExpressionDiagnosticCode.MatchResourceLimitExceeded, expression.Match( "aaa", options ).Diagnostic!.Code );
		AssertSpans( [], TextSpans( expression.Match( "aaa", options with { RequireMatchAtStart = true } ) ) );
		using var cancellation = new CancellationTokenSource();
		cancellation.Cancel();
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => {
			_ = await expression.MatchAsync( "aaa", options, cancellation.Token );
		} );
		var byteOptions = new RegularExpressionByteMatchOptions { NotBeginningOfLine = true, NotEndOfLine = true };
		Assert.Equal( RegularExpressionDiagnosticCode.MatchResourceLimitExceeded,
			( await expression.MatchAsync( RegularExpressionPreparedByteInput.Prepare( "aaa"u8.ToArray() ), byteOptions ) ).Diagnostic!.Code );
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public async Task InvalidOffsetsKeepPositioningDiagnostics( bool extended ) {
		var expression = Provider( extended ).Compile( "^a$" ).Expression!;
		var text = new RegularExpressionMatchOptions { StartIndex = 1, NotBeginningOfLine = true, NotEndOfLine = true };
		Assert.Equal( RegularExpressionDiagnosticCode.InvalidStartIndex, expression.Match( "😀a", text ).Diagnostic!.Code );
		Assert.Equal( RegularExpressionDiagnosticCode.InvalidStartIndex,
			Prepared( expression ).MatchPrepared( PreparedRegexInput.Prepare( "😀a" ), text ).Diagnostic!.Code );
		var bytes = new RegularExpressionByteMatchOptions { StartByteOffset = 1, NotBeginningOfLine = true, NotEndOfLine = true };
		Assert.Equal( RegularExpressionDiagnosticCode.InvalidStartByteOffset,
			( await expression.MatchAsync( RegularExpressionPreparedByteInput.Prepare( Encoding.UTF8.GetBytes( "😀a" ) ), bytes ) ).Diagnostic!.Code );
	}

	[Theory]
	[InlineData( "classification" )]
	[InlineData( "sections" )]
	[InlineData( "span" )]
	[InlineData( "flag-type" )]
	[InlineData( "missing-flag" )]
	[InlineData( "duplicate" )]
	[InlineData( "empty" )]
	[InlineData( "null" )]
	public void CorpusRejectsMalformedEvidence( string mutation ) {
		using var source = OpenCorpus();
		using var reader = new StreamReader( source );
		var row = JsonNode.Parse( reader.ReadLine()! )!;
		switch ( mutation ) {
			case "classification": row["classification"] = "unspecified"; break;
			case "sections": row["sections"] = null; break;
			case "span": row["posix"] = JsonNode.Parse( "[[0,99]]" ); break;
			case "flag-type": row["notEndOfLine"] = "true"; break;
			case "missing-flag": row.AsObject().Remove( "notBeginningOfLine" ); break;
		}
		var text = row.ToJsonString();
		text = mutation switch {
			"duplicate" => String.Concat( text, "\n", text ),
			"empty" => String.Empty,
			"null" => "null",
			_ => text
		};
		using var mutated = new MemoryStream( Encoding.UTF8.GetBytes( text ) );
		Assert.Throws<InvalidDataException>( () => PosixExecutionCorpus.Read( mutated ) );
	}

	private static async Task AssertAscii( ICompiledRegularExpression expression, string input, int[][] expected,
		bool notBeginningOfLine, bool notEndOfLine, int start = 0, bool atStart = false ) {
		var options = new RegularExpressionMatchOptions { StartIndex = start, RequireMatchAtStart = atStart,
			NotBeginningOfLine = notBeginningOfLine, NotEndOfLine = notEndOfLine };
		AssertSpans( expected, TextSpans( expression.Match( input, options ) ) );
		AssertSpans( expected, TextSpans( await expression.MatchAsync( input, options ) ) );
		AssertSpans( expected, TextSpans( Prepared( expression ).MatchPrepared( PreparedRegexInput.Prepare( input ), options ) ) );
		foreach ( var mode in new[] { TextDecodingMode.Bytes, TextDecodingMode.Utf8 } ) {
			await AssertBytes( expression, Encoding.ASCII.GetBytes( input ), expected, new() { DecodingMode = mode },
				new() { StartByteOffset = start, RequireMatchAtStart = atStart,
					NotBeginningOfLine = notBeginningOfLine, NotEndOfLine = notEndOfLine } );
		}
	}

	private static async Task AssertBytes( ICompiledRegularExpression expression, byte[] input, int[][] expected,
		RegularExpressionInputOptions inputOptions, RegularExpressionByteMatchOptions options ) {
		AssertSpans( expected, ByteSpans( expression.Match( input, inputOptions, options ) ) );
		AssertSpans( expected, ByteSpans( await expression.MatchAsync( input, inputOptions, options ) ) );
		var prepared = RegularExpressionPreparedByteInput.Prepare( input, inputOptions );
		AssertSpans( expected, ByteSpans( expression.Match( prepared, options ) ) );
		AssertSpans( expected, ByteSpans( await expression.MatchAsync( prepared, options ) ) );
	}

	private static Stream OpenCorpus() => typeof( PosixExecutionTests ).Assembly.GetManifestResourceStream( "PosixExecutionCorpus.jsonl" )
		?? throw new InvalidDataException( "Missing execution corpus." );
	private static IPreparedCompiledRegularExpression Prepared( ICompiledRegularExpression expression ) =>
		Assert.IsAssignableFrom<IPreparedCompiledRegularExpression>( expression );
	private static IPosixRegularExpressionProvider Provider( bool extended ) => extended
		? PosixEreRegularExpressionProvider.Default : PosixBreRegularExpressionProvider.Default;
	private static IRegularExpressionProvider Gnu( int profile ) => profile switch {
		0 => GnuBasicRegularExpressionProvider.Default,
		1 => GnuExtendedRegularExpressionProvider.Default,
		_ => GnuEmacsRegularExpressionProvider.Default
	};
}
