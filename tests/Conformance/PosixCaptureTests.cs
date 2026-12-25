using System.Text;
using System.Text.Json.Nodes;
using Icod.CommandFramework.RegularExpressions;
using Icod.CommandFramework.Text;
using Icod.Expressions.Conformance;
using Icod.Expressions.Bre;
using Icod.Expressions.Ere;
using Icod.Expressions.Posix;
using Xunit;

namespace Icod.Expressions.Tests.Conformance;

public sealed class PosixCaptureTests {
	private static readonly IReadOnlyList<PosixCaptureCase> Corpus = PosixCaptureCorpus.Read(
		typeof( PosixCaptureTests ).Assembly.GetManifestResourceStream( "PosixCaptureCorpus.jsonl" )
			?? throw new InvalidDataException( "Missing POSIX capture corpus." )
	);

	public static IEnumerable<object[]> CaseIds() => Corpus.Select( item => new object[] { item.Id } );

	[Theory]
	[MemberData( nameof( CaseIds ) )]
	public async Task PosixCapturesMatchTheStandardsColumn( string id ) {
		var item = Assert.Single( Corpus, candidate => candidate.Id == id );
		IPosixRegularExpressionProvider provider = item.Dialect == "BRE"
			? PosixBreRegularExpressionProvider.Default : PosixEreRegularExpressionProvider.Default;
		var compiled = await provider.CompileAsync( item.Pattern );
		Assert.True( compiled.IsSuccess, compiled.Diagnostic?.Message );
		await AssertSurfaces( compiled.Expression!, item.Input, item.Posix );
	}

	[Theory]
	[MemberData( nameof( CaseIds ) )]
	public async Task GnuCapturesKeepTheRecordedColumn( string id ) {
		var item = Assert.Single( Corpus, candidate => candidate.Id == id );
		IRegularExpressionProvider provider = item.Dialect == "BRE"
			? new GnuBasicRegularExpressionProvider( PosixCLocaleRegularExpressionCharacterClassProvider.Instance )
			: new GnuExtendedRegularExpressionProvider( PosixCLocaleRegularExpressionCharacterClassProvider.Instance );
		var compiled = await provider.CompileAsync( item.Pattern );
		Assert.True( compiled.IsSuccess, compiled.Diagnostic?.Message );
		await AssertSurfaces( compiled.Expression!, item.Input, item.Gnu );
	}

	[Fact]
	public async Task RepeatedAlternativesPreferLongestIterationsBeforeReportingTheLast() {
		foreach ( var pattern in new[] { "(a|aa)*", "(aa|a)*" } ) {
			var expression = PosixEreRegularExpressionProvider.Default.Compile( pattern ).Expression!;
			for ( var length = 0; length <= 8; length++ ) {
				int[] last = length == 0 ? [-1, -1] : [length - ( length % 2 == 0 ? 2 : 1 ), length];
				await AssertSurfaces( expression, new string( 'a', length ), [[0, length], last] );
			}
		}
	}

	[Fact]
	public async Task EveryShortBinarySubjectReportsChildrenOnlyWithinTheLastParent() {
		var expression = PosixEreRegularExpressionProvider.Default.Compile( "((a)|b)*" ).Expression!;
		for ( var length = 0; length <= 6; length++ ) {
			for ( var bits = 0; bits < ( 1 << length ); bits++ ) {
				var input = new string( Enumerable.Range( 0, length )
					.Select( bit => ( bits & ( 1 << bit ) ) == 0 ? 'a' : 'b' ).ToArray() );
				int[] last = length == 0 ? [-1, -1] : [length - 1, length];
				int[] child = length > 0 && input[^1] == 'a' ? last : [-1, -1];
				await AssertSurfaces( expression, input, [[0, length], last, child] );
			}
		}
	}

	[Theory]
	[InlineData( 1 )]
	[InlineData( 2 )]
	[InlineData( 3 )]
	[InlineData( 4 )]
	public async Task RequiredEmptyIterationsTerminateAndSupplyTheFinalCapture( int minimum ) {
		var expression = PosixEreRegularExpressionProvider.Default.Compile( $"(a*){{{minimum}}}" ).Expression!;
		foreach ( var input in new[] { "", "aaa" } ) {
			await AssertSurfaces( expression, input, [[0, input.Length], [minimum == 1 ? 0 : input.Length, input.Length]] );
		}
	}

	[Fact]
	public async Task SelectionPreservesUtf16AndUtf8CoordinatesAtNonzeroSearchStarts() {
		var expression = PosixEreRegularExpressionProvider.Default.Compile( "(a|aa)(a*)" ).Expression!;
		const string input = "😀aaa";
		var options = new RegularExpressionMatchOptions { StartIndex = 2, RequireMatchAtStart = true };
		int[][] expected = [[2, 5], [2, 4], [4, 5]];
		AssertSpans( expected, TextSpans( expression.Match( input, options ) ) );
		AssertSpans( expected, TextSpans( await expression.MatchAsync( input, options ) ) );
		var prepared = Assert.IsAssignableFrom<IPreparedCompiledRegularExpression>( expression );
		AssertSpans( expected, TextSpans( prepared.MatchPrepared( PreparedRegexInput.Prepare( input ), options ) ) );
		var bytes = Encoding.UTF8.GetBytes( input );
		var byteOptions = new RegularExpressionByteMatchOptions { StartByteOffset = 4, RequireMatchAtStart = true };
		int[][] expectedBytes = [[4, 7], [4, 6], [6, 7]];
		AssertSpans( expectedBytes, ByteSpans( expression.Match( bytes, matchOptions: byteOptions ) ) );
		AssertSpans( expectedBytes, ByteSpans( await expression.MatchAsync( bytes, matchOptions: byteOptions ) ) );
		var owned = RegularExpressionPreparedByteInput.Prepare( bytes );
		AssertSpans( expectedBytes, ByteSpans( expression.Match( owned, byteOptions ) ) );
		AssertSpans( expectedBytes, ByteSpans( await expression.MatchAsync( owned, byteOptions ) ) );
		Assert.Equal( RegularExpressionDiagnosticCode.InvalidStartIndex,
			expression.Match( input, new() { StartIndex = 1 } ).Diagnostic!.Code );
		Assert.Equal( RegularExpressionDiagnosticCode.InvalidStartByteOffset,
			expression.Match( bytes, matchOptions: new() { StartByteOffset = 1 } ).Diagnostic!.Code );
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public async Task ParseRankingHonorsWorkLimitsOnSuccessfulAndFailingSearches( bool successful ) {
		var input = successful ? "aaaaaaaab" : "aaaaaaaa";
		var limited = PosixEreRegularExpressionProvider.Default.Compile( "(a|aa)*b", new() { MaximumMatchStates = 10 } ).Expression!;
		var prepared = Assert.IsAssignableFrom<IPreparedCompiledRegularExpression>( limited );
		Assert.Equal( RegularExpressionDiagnosticCode.MatchResourceLimitExceeded, limited.Match( input ).Diagnostic!.Code );
		Assert.Equal( RegularExpressionDiagnosticCode.MatchResourceLimitExceeded,
			prepared.MatchPrepared( PreparedRegexInput.Prepare( input ), new RegularExpressionMatchOptions() ).Diagnostic!.Code );
		var bytes = Encoding.ASCII.GetBytes( input );
		Assert.Equal( RegularExpressionDiagnosticCode.MatchResourceLimitExceeded, limited.Match( bytes ).Diagnostic!.Code );
		Assert.Equal( RegularExpressionDiagnosticCode.MatchResourceLimitExceeded,
			( await limited.MatchAsync( RegularExpressionPreparedByteInput.Prepare( bytes ) ) ).Diagnostic!.Code );
		var enough = PosixEreRegularExpressionProvider.Default.Compile( "(a|aa)*b", new() { MaximumMatchStates = 100_000 } ).Expression!;
		await AssertSurfaces( enough, input, successful ? [[0, 9], [6, 8]] : [] );
	}

	[Fact]
	public async Task CancellationDoesNotMutateReusableCaptureState() {
		var expression = PosixEreRegularExpressionProvider.Default.Compile( "((a)|b)*" ).Expression!;
		var bytes = RegularExpressionPreparedByteInput.Prepare( Encoding.ASCII.GetBytes( "ab" ) );
		using var cancellation = new CancellationTokenSource();
		cancellation.Cancel();
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => {
			_ = await expression.MatchAsync( bytes, cancellationToken: cancellation.Token );
		} );
		await AssertSurfaces( expression, "ab", [[0, 2], [1, 2], [-1, -1]] );
	}

	[Fact]
	public async Task ConcurrentMatchesKeepIndependentCaptureHistories() {
		var expression = PosixEreRegularExpressionProvider.Default.Compile( "((a)|b)*" ).Expression!;
		var inputs = new[] { "ab", "ba", "aa", "bb" }.Select( input =>
			( Input: input, Bytes: RegularExpressionPreparedByteInput.Prepare( Encoding.ASCII.GetBytes( input ) ) ) ).ToArray();
		await Task.WhenAll( Enumerable.Range( 0, 32 ).Select( index => Task.Run( async () => {
			var item = inputs[index % inputs.Length];
			int[] child = item.Input[^1] == 'a' ? [1, 2] : [-1, -1];
			AssertSpans( [[0, 2], [1, 2], child], ByteSpans( await expression.MatchAsync( item.Bytes ) ) );
		} ) ) );
	}

	[Theory]
	[InlineData( "nativeDeviation" )]
	[InlineData( "deviation" )]
	[InlineData( "sections" )]
	[InlineData( "posix" )]
	[InlineData( "unexpected" )]
	public void CorpusRejectsUnclassifiedOrMalformedEvidence( string property ) {
		using var source = typeof( PosixCaptureTests ).Assembly.GetManifestResourceStream( "PosixCaptureCorpus.jsonl" )!;
		using var reader = new StreamReader( source );
		var row = JsonNode.Parse( reader.ReadLine()! )!;
		row[property] = property switch {
			"nativeDeviation" or "deviation" => null,
			"sections" => JsonNode.Parse( "[\"other\"]" ),
			"posix" => JsonNode.Parse( "[[0,999]]" ),
			_ => JsonValue.Create( true )
		};
		using var mutated = new MemoryStream( Encoding.UTF8.GetBytes( row.ToJsonString() ) );
		if ( property == "unexpected" ) {
			Assert.Throws<System.Text.Json.JsonException>( () => PosixCaptureCorpus.Read( mutated ) );
		} else {
			Assert.Throws<InvalidDataException>( () => PosixCaptureCorpus.Read( mutated ) );
		}
	}

	private static async Task AssertSurfaces( ICompiledRegularExpression expression, string input, int[][] expected ) {
		AssertSpans( expected, TextSpans( expression.Match( input ) ) );
		AssertSpans( expected, TextSpans( await expression.MatchAsync( input ) ) );
		var prepared = Assert.IsAssignableFrom<IPreparedCompiledRegularExpression>( expression );
		AssertSpans( expected, TextSpans( prepared.MatchPrepared( PreparedRegexInput.Prepare( input ), new RegularExpressionMatchOptions() ) ) );
		var bytes = Encoding.ASCII.GetBytes( input );
		foreach ( var mode in new[] { TextDecodingMode.Bytes, TextDecodingMode.Utf8 } ) {
			var options = new RegularExpressionInputOptions { DecodingMode = mode };
			AssertSpans( expected, ByteSpans( expression.Match( bytes, options ) ) );
			AssertSpans( expected, ByteSpans( await expression.MatchAsync( bytes, options ) ) );
			var owned = RegularExpressionPreparedByteInput.Prepare( bytes, options );
			AssertSpans( expected, ByteSpans( expression.Match( owned ) ) );
			AssertSpans( expected, ByteSpans( await expression.MatchAsync( owned ) ) );
		}
	}

	private static void AssertSpans( int[][] expected, int[][] observed ) =>
		Assert.True( PosixAnchorCorpus.SameSpans( expected, observed ),
			$"Expected {System.Text.Json.JsonSerializer.Serialize( expected )}, got {System.Text.Json.JsonSerializer.Serialize( observed )}." );

	private static int[][] TextSpans( RegularExpressionMatchResult result ) {
		Assert.True( result.IsSuccess, result.Diagnostic?.Message );
		return result.Match is not { } match ? [] : [
			[match.Index, match.Index + match.Length],
			..match.Captures.Select( c => c.Success ? new[] { c.Index, c.Index + c.Length } : [-1, -1] )
		];
	}

	private static int[][] ByteSpans( RegularExpressionByteMatchResult result ) {
		Assert.True( result.IsSuccess, result.Diagnostic?.Message );
		return result.Match is not { } match ? [] : [
			[match.ByteIndex, match.ByteIndex + match.ByteLength],
			..match.Captures.Select( c => c.Success ? new[] { c.ByteIndex, c.ByteIndex + c.ByteLength } : [-1, -1] )
		];
	}
}
