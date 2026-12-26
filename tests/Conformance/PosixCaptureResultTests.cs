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

public sealed class PosixCaptureResultTests {
	private static readonly IReadOnlyList<PosixCaptureResultCase> Corpus = PosixCaptureResultCorpus.Read( Open( "PosixCaptureResultCorpus.jsonl" ) );
	private static readonly IReadOnlyList<PosixCaptureCase> Captures = PosixCaptureCorpus.Read( Open( "PosixCaptureCorpus.jsonl" ) );
	private static readonly IReadOnlyList<PosixShortestCase> Shortest = PosixShortestCorpus.Read( Open( "PosixShortestCorpus.jsonl" ) );
	public static IEnumerable<object[]> CaseIds() => Corpus.Select( item => new object[] { item.Id } );
	public static IEnumerable<object[]> CaptureIds() => Captures.Select( item => new object[] { item.Id } );
	public static IEnumerable<object[]> ShortestIds() => Shortest.Select( item => new object[] { item.Id } );

	[Theory]
	[MemberData( nameof( CaseIds ) )]
	public async Task ProvidersMatchThePairedCorpus( string id ) {
		var item = Assert.Single( Corpus, row => row.Id == id );
		var result = await Provider( item.Dialect == "ERE" ).CompileAsync( item.Pattern, new() {
			SuppressCaptures = item.SuppressCaptures, IgnoreCase = item.IgnoreCase, NewLineSensitive = item.NewLineSensitive
		} );
		Assert.True( result.IsSuccess, result.Diagnostic?.Message );
		Assert.Equal( item.CaptureCount, result.Expression!.CaptureCount );
		await AssertFlags( result.Expression, item.Input, item.Posix, new() {
			NotBeginningOfLine = item.NotBeginningOfLine, NotEndOfLine = item.NotEndOfLine
		} );
	}

	[Theory]
	[MemberData( nameof( CaptureIds ) )]
	public async Task CaptureSelectionKeepsTheStandardWholeMatch( string id ) {
		var item = Assert.Single( Captures, row => row.Id == id );
		var provider = Provider( item.Dialect == "ERE" );
		var full = provider.Compile( item.Pattern ).Expression!;
		var expression = provider.Compile( item.Pattern, new() { SuppressCaptures = true } ).Expression!;
		Assert.Equal( full.CaptureCount, expression.CaptureCount );
		await AssertSurfaces( expression, item.Input, item.Posix.Take( 1 ).ToArray() );
	}

	[Theory]
	[MemberData( nameof( ShortestIds ) )]
	public async Task ShortestAndMinimalKeepTheClassifiedWholeMatch( string id ) {
		var item = Assert.Single( Shortest, row => row.Id == id );
		var options = new PosixRegularExpressionOptions { Minimal = item.Minimal };
		var full = Provider( true ).Compile( item.Pattern, options ).Expression!;
		var expression = Provider( true ).Compile( item.Pattern, options with { SuppressCaptures = true } ).Expression!;
		Assert.Equal( full.CaptureCount, expression.CaptureCount );
		await AssertSurfaces( expression, item.Input, item.Posix.Take( 1 ).ToArray() );
	}

	[Fact]
	public void OptionsDefaultToReturnedCaptures() {
		var options = new PosixRegularExpressionOptions();
		Assert.False( options.SuppressCaptures );
		Assert.True( ( options with { SuppressCaptures = true } ).SuppressCaptures );
		Assert.False( options.SuppressCaptures );
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public async Task ValuesAndCoordinatesRetainOriginalInput( bool extended ) {
		const string input = "x😀aA";
		var pattern = String.Concat( "😀", Group( extended, "aa" ) );
		var expression = Provider( extended ).Compile( pattern, new() { SuppressCaptures = true, IgnoreCase = true } ).Expression!;
		var preparedText = PreparedRegexInput.Prepare( input );
		foreach ( var result in new[] { expression.Match( input ), await expression.MatchAsync( input ),
			Prepared( expression ).MatchPrepared( preparedText, new RegularExpressionMatchOptions() ) } ) {
			AssertSpans( [[1, 5]], TextSpans( result ) );
			Assert.Equal( "😀aA", result.Match!.Value );
		}
		var bytes = Encoding.UTF8.GetBytes( input );
		var inputOptions = new RegularExpressionInputOptions { DecodingMode = TextDecodingMode.Utf8 };
		var prepared = RegularExpressionPreparedByteInput.Prepare( bytes, inputOptions );
		foreach ( var result in new[] { expression.Match( bytes, inputOptions ), await expression.MatchAsync( bytes, inputOptions ),
			expression.Match( prepared ), await expression.MatchAsync( prepared ) } ) {
			AssertSpans( [[1, 7]], ByteSpans( result ) );
			Assert.Equal( Encoding.UTF8.GetBytes( "😀aA" ), result.Match!.Value.ToArray() );
		}
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public async Task SearchOffsetsAndBoundaryFlagsCompose( bool extended ) {
		var expression = Provider( extended ).Compile( String.Concat( "^", Group( extended, "a" ), "$" ),
			new() { SuppressCaptures = true, NewLineSensitive = true } ).Expression!;
		await AssertFlags( expression, "a\na\na", [[2, 3]], new() { StartIndex = 1, NotBeginningOfLine = true, NotEndOfLine = true } );
		await AssertFlags( expression, "a\na\na", [], new() { StartIndex = 1, RequireMatchAtStart = true } );
		await AssertFlags( expression, "a\na\na", [[2, 3]], new() { StartIndex = 2, RequireMatchAtStart = true } );
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public async Task ExactWorkBudgetsRetainInternalSelection( bool extended ) {
		var pattern = extended ? "(a|aa)(a*)" : @"\(a*\)\1";
		var failures = 0;
		var successes = 0;
		for ( var budget = 1; budget <= 128; budget++ ) {
			var options = new PosixRegularExpressionOptions { MaximumMatchStates = budget };
			var full = Provider( extended ).Compile( pattern, options ).Expression!;
			var suppressed = Provider( extended ).Compile( pattern, options with { SuppressCaptures = true } ).Expression!;
			var baseline = full.Match( "aaaa" );
			var actual = suppressed.Match( "aaaa" );
			Assert.Equal( baseline.IsSuccess, actual.IsSuccess );
			Assert.Equal( baseline.Diagnostic?.Code, actual.Diagnostic?.Code );
			if ( actual.IsSuccess ) {
				successes++;
				AssertSpans( [[0, 4]], TextSpans( actual ) );
				await AssertSurfaces( suppressed, "aaaa", [[0, 4]] );
			} else {
				failures++;
				Assert.Equal( RegularExpressionDiagnosticCode.MatchResourceLimitExceeded, actual.Diagnostic!.Code );
				Assert.Equal( baseline.Diagnostic!.Code, suppressed.Match( "aaaa"u8.ToArray() ).Diagnostic!.Code );
				Assert.Equal( baseline.Diagnostic.Code, suppressed.Match( RegularExpressionPreparedByteInput.Prepare( "aaaa"u8.ToArray() ) ).Diagnostic!.Code );
				Assert.Equal( baseline.Diagnostic.Code, Prepared( suppressed ).MatchPrepared( PreparedRegexInput.Prepare( "aaaa" ), new RegularExpressionMatchOptions() ).Diagnostic!.Code );
			}
		}
		Assert.True( failures > 0 && successes > 0 );
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public async Task CancellationLeavesReusableExpressionsIndependent( bool extended ) {
		var options = new PosixRegularExpressionOptions { SuppressCaptures = true };
		var pattern = Group( extended, "a" );
		var expression = Provider( extended ).Compile( pattern, options ).Expression!;
		using var cancellation = new CancellationTokenSource();
		cancellation.Cancel();
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => { _ = await Provider( extended ).CompileAsync( pattern, options, cancellation.Token ); } );
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => { _ = await expression.MatchAsync( "a", cancellationToken: cancellation.Token ); } );
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => { _ = await expression.MatchAsync( RegularExpressionPreparedByteInput.Prepare( "a"u8.ToArray() ), cancellationToken: cancellation.Token ); } );
		await AssertSurfaces( expression, "a", [[0, 1]] );
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public async Task ConcurrentOptionsKeepIndependentResults( bool extended ) {
		var provider = Provider( extended );
		var pattern = Group( extended, "a" );
		var full = provider.Compile( pattern ).Expression!;
		var suppressed = provider.Compile( pattern, new() { SuppressCaptures = true } ).Expression!;
		var input = RegularExpressionPreparedByteInput.Prepare( "a"u8.ToArray() );
		await Task.WhenAll( Enumerable.Range( 0, 32 ).Select( i => Task.Run( async () => {
			AssertSpans( i % 2 == 0 ? [[0, 1]] : [[0, 1], [0, 1]],
				ByteSpans( await ( i % 2 == 0 ? suppressed : full ).MatchAsync( input ) ) );
		} ) ) );
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public void StrictGrammarAndDiagnosticsRemainUnchanged( bool extended ) {
		var provider = Provider( extended );
		foreach ( var pattern in new[] { @"\w", @"😀\1", Group( extended, "a" )[..^1], "[z-a]" } ) {
			var full = provider.Compile( pattern );
			var suppressed = provider.Compile( pattern, new() { SuppressCaptures = true } );
			Assert.False( full.IsSuccess );
			Assert.False( suppressed.IsSuccess );
			Assert.Equal( full.Diagnostic!.Code, suppressed.Diagnostic!.Code );
			Assert.Equal( full.Diagnostic.PatternIndex, suppressed.Diagnostic.PatternIndex );
		}
		Assert.Throws<ArgumentOutOfRangeException>( () => provider.Compile( "a", new() { SuppressCaptures = true, MaximumMatchStates = 0 } ) );
		Assert.Throws<ArgumentOutOfRangeException>( () => provider.Compile( "a", new() { SuppressCaptures = true, MaximumNestingDepth = 0 } ) );
	}

	[Fact]
	public void BreReferencesAgreeWithIndependentEnumeration() {
		var expression = Provider( false ).Compile( @"\(a\)\1", new() { SuppressCaptures = true } ).Expression!;
		for ( var length = 0; length <= 6; length++ ) {
			for ( var bits = 0; bits < 1 << length; bits++ ) {
				var input = new string( Enumerable.Range( 0, length ).Select( index => ( bits & ( 1 << index ) ) == 0 ? 'a' : 'b' ).ToArray() );
				for ( var start = 0; start <= length; start++ ) {
					foreach ( var atStart in new[] { false, true } ) {
						var position = input.IndexOf( "aa", start, StringComparison.Ordinal );
						int[][] expected = position < 0 || ( atStart && position != start ) ? [] : [[position, position + 2]];
						AssertSpans( expected, TextSpans( expression.Match( input, new() { StartIndex = start, RequireMatchAtStart = atStart } ) ) );
					}
				}
			}
		}
	}

	[Theory]
	[InlineData( "negative-count" )]
	[InlineData( "shape" )]
	[InlineData( "dialect" )]
	[InlineData( "classification" )]
	[InlineData( "sections" )]
	[InlineData( "locale" )]
	[InlineData( "encoding" )]
	[InlineData( "non-ascii" )]
	[InlineData( "nul" )]
	[InlineData( "unknown" )]
	[InlineData( "missing" )]
	[InlineData( "same-policy" )]
	[InlineData( "inconsistent" )]
	[InlineData( "duplicate" )]
	[InlineData( "null-span" )]
	[InlineData( "reversed-span" )]
	[InlineData( "unclassified-native" )]
	[InlineData( "invalid-native-category" )]
	public void CorpusRejectsMalformedEvidence( string mutation ) {
		using var source = Open( "PosixCaptureResultCorpus.jsonl" );
		using var reader = new StreamReader( source );
		var first = JsonNode.Parse( reader.ReadLine()! )!;
		var second = JsonNode.Parse( reader.ReadLine()! )!;
		switch ( mutation ) {
			case "negative-count": first["captureCount"] = -1; break;
			case "shape": first["captureCount"] = 2; break;
			case "dialect": first["dialect"] = "GNU"; break;
			case "classification": first["classification"] = "managed-policy"; break;
			case "sections": first["sections"] = new JsonArray( "XBD9.1" ); break;
			case "locale": first["locale"] = "en_US.UTF-8"; break;
			case "encoding": first["encoding"] = "UTF-8"; break;
			case "non-ascii": first["pattern"] = "é"; break;
			case "nul": first["input"] = "\0"; break;
			case "unknown": first["extra"] = true; break;
			case "missing": first.AsObject().Remove( "suppressCaptures" ); break;
			case "same-policy": second["suppressCaptures"] = false; second["posix"] = first["posix"]!.DeepClone(); break;
			case "inconsistent": second["ignoreCase"] = true; break;
			case "duplicate": second["id"] = first["id"]!.DeepClone(); break;
			case "null-span": first["posix"]![0] = null; break;
			case "reversed-span": first["posix"]![0] = new JsonArray( 1, 0 ); break;
			case "unclassified-native": first["macos"] = new JsonArray(); break;
			case "invalid-native-category": first["macos"] = new JsonArray(); first["macosDeviation"] = "case-insensitive-backreference"; break;
		}
		using var mutated = new MemoryStream( Encoding.UTF8.GetBytes( String.Concat( first.ToJsonString(), "\n", second.ToJsonString(), "\n" ) ) );
		Assert.Throws<InvalidDataException>( () => PosixCaptureResultCorpus.Read( mutated ) );
	}

	private static async Task AssertFlags( ICompiledRegularExpression expression, string input, int[][] expected, RegularExpressionMatchOptions options ) {
		AssertSpans( expected, TextSpans( expression.Match( input, options ) ) );
		AssertSpans( expected, TextSpans( await expression.MatchAsync( input, options ) ) );
		AssertSpans( expected, TextSpans( Prepared( expression ).MatchPrepared( PreparedRegexInput.Prepare( input ), options ) ) );
		foreach ( var mode in new[] { TextDecodingMode.Bytes, TextDecodingMode.Utf8 } ) {
			var bytes = Encoding.ASCII.GetBytes( input );
			var inputOptions = new RegularExpressionInputOptions { DecodingMode = mode };
			var byteOptions = new RegularExpressionByteMatchOptions { StartByteOffset = options.StartIndex,
				RequireMatchAtStart = options.RequireMatchAtStart, NotBeginningOfLine = options.NotBeginningOfLine, NotEndOfLine = options.NotEndOfLine };
			AssertSpans( expected, ByteSpans( expression.Match( bytes, inputOptions, byteOptions ) ) );
			AssertSpans( expected, ByteSpans( await expression.MatchAsync( bytes, inputOptions, byteOptions ) ) );
			var prepared = RegularExpressionPreparedByteInput.Prepare( bytes, inputOptions );
			AssertSpans( expected, ByteSpans( expression.Match( prepared, byteOptions ) ) );
			AssertSpans( expected, ByteSpans( await expression.MatchAsync( prepared, byteOptions ) ) );
		}
	}
	private static Stream Open( string name ) => typeof( PosixCaptureResultTests ).Assembly.GetManifestResourceStream( name )
		?? throw new InvalidDataException( String.Concat( "Missing resource ", name ) );
	private static IPosixRegularExpressionProvider Provider( bool extended ) => extended ? PosixEreRegularExpressionProvider.Default : PosixBreRegularExpressionProvider.Default;
	private static string Group( bool extended, string text ) => extended ? String.Concat( "(", text, ")" ) : String.Concat( @"\(", text, @"\)" );
	private static IPreparedCompiledRegularExpression Prepared( ICompiledRegularExpression expression ) => Assert.IsAssignableFrom<IPreparedCompiledRegularExpression>( expression );
}
