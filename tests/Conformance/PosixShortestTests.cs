using System.Text;
using System.Text.Json.Nodes;
using Icod.CommandFramework.RegularExpressions;
using Icod.Expressions.Conformance;
using Icod.Expressions.Bre;
using Icod.Expressions.Ere;
using Xunit;
using static Icod.Expressions.Tests.Conformance.PosixMatchAssertions;

namespace Icod.Expressions.Tests.Conformance;

public sealed class PosixShortestTests {
	private static readonly IReadOnlyList<PosixShortestCase> Corpus = PosixShortestCorpus.Read(
		typeof( PosixShortestTests ).Assembly.GetManifestResourceStream( "PosixShortestCorpus.jsonl" )
			?? throw new InvalidDataException( "Missing shortest corpus." )
	);

	public static IEnumerable<object[]> CaseIds() => Corpus.Select( item => new object[] { item.Id } );

	[Fact]
	public void MixedPairsPreserveModifiersEvidenceAndSelection() {
		var mixed = Corpus.Where( row => row.Id.StartsWith( "mixed-", StringComparison.Ordinal ) ).ToArray();
		Assert.Equal( 88, mixed.Length );
		Assert.Equal( 48, mixed.Count( row => row.Classification == "managed-policy" ) );
		Assert.Equal( 24, mixed.Count( row => row.NativeCheck ) );
		var pairs = mixed.GroupBy( row => row.Id[..row.Id.LastIndexOf( '-' )] ).ToArray();
		Assert.Equal( 44, pairs.Length );
		foreach ( var pair in pairs ) {
			var normal = Assert.Single( pair, row => !row.Minimal );
			var inverted = Assert.Single( pair, row => row.Minimal );
			Assert.Equal( normal.Classification, inverted.Classification );
			Assert.Equal( normal.NativeCheck, inverted.NativeCheck );
			Assert.Equal( normal.Input, inverted.Input );
			AssertSpans( normal.Posix, inverted.Posix );

			// These pairs use no escapes or bracket expressions. Toggle every modifier,
			// including the second question mark of a shortest optional repetition.
			var expected = new StringBuilder();
			var greedy = false;
			var shortest = false;
			var pattern = normal.Pattern;
			for ( var i = 0; i < pattern.Length; i++ ) {
				var symbol = pattern[i];
				Assert.False( symbol is '\\' or '[' );
				expected.Append( symbol );
				if ( symbol is not ( '?' or '+' or '*' or '}' ) ) { continue; }
				if ( i + 1 < pattern.Length && pattern[i + 1] == '?' ) {
					shortest = true;
					i++;
				} else {
					greedy = true;
					expected.Append( '?' );
				}
			}
			Assert.True( shortest && greedy, pair.Key );
			Assert.Equal( expected.ToString(), inverted.Pattern );
		}
	}

	[Theory]
	[MemberData( nameof( CaseIds ) )]
	public async Task ShortestFormsMatchTheClassifiedCorpus( string id ) {
		var item = Assert.Single( Corpus, candidate => candidate.Id == id );
		var compiled = await PosixEreRegularExpressionProvider.Default.CompileAsync( item.Pattern, new() { Minimal = item.Minimal } );
		Assert.True( compiled.IsSuccess, compiled.Diagnostic?.Message );
		Assert.Equal( item.Pattern, compiled.Expression!.Pattern );
		await AssertSurfaces( compiled.Expression, item.Input, item.Posix );
	}

	[Theory]
	[InlineData( "a*?", "aaa?", 4 )]
	[InlineData( @"a\{1,2\}?", "aa?", 3 )]
	public async Task MinimalIsIgnoredByBre( string pattern, string input, int length ) {
		foreach ( var minimal in new[] { false, true } ) {
			var compiled = PosixBreRegularExpressionProvider.Default.Compile( pattern, new() { Minimal = minimal } );
			Assert.True( compiled.IsSuccess, compiled.Diagnostic?.Message );
			await AssertSurfaces( compiled.Expression!, input, [[0, length]] );
			var quoted = PosixBreRegularExpressionProvider.Default.Compile( @"a\?", new() { Minimal = minimal } );
			Assert.True( quoted.IsSuccess, quoted.Diagnostic?.Message );
			await AssertSurfaces( quoted.Expression!, "a?", [[0, 2]] );
		}
	}

	[Theory]
	[InlineData( "a*??", 3 )]
	[InlineData( "a+?*", 3 )]
	[InlineData( "a??+", 3 )]
	[InlineData( "a{1,2}??", 7 )]
	[InlineData( "a{2}?{3}", 5 )]
	[InlineData( "a**?", 2 )]
	[InlineData( "?a", 0 )]
	[InlineData( "a+?+?", 3 )]
	public void ExtraDuplicationSymbolsAreRejected( string pattern, int index ) {
		foreach ( var minimal in new[] { false, true } ) {
			var result = PosixEreRegularExpressionProvider.Default.Compile( pattern, new() { Minimal = minimal } );
			Assert.Equal( RegularExpressionDiagnosticCode.InvalidRepetitionOperator, result.Diagnostic!.Code );
			Assert.Equal( index, result.Diagnostic.PatternIndex );
		}
	}

	[Theory]
	[InlineData( "a*?" )]
	[InlineData( "a+?" )]
	[InlineData( "a??" )]
	[InlineData( "a{1,2}?" )]
	public void GnuRepetitionSyntaxRemainsSeparate( string pattern ) {
		var result = GnuExtendedRegularExpressionProvider.Default.Compile( pattern );
		Assert.Equal( RegularExpressionDiagnosticCode.InvalidRepetitionOperator, result.Diagnostic!.Code );
	}

	[Fact]
	public async Task ShorterMatchesPreserveAuthoritativeCoordinates() {
		var expression = PosixEreRegularExpressionProvider.Default.Compile( "😀(a+?)(a*)" ).Expression!;
		const string input = "x😀aaa";
		var options = new RegularExpressionMatchOptions { StartIndex = 1, RequireMatchAtStart = true };
		int[][] expected = [[1, 6], [3, 4], [4, 6]];
		AssertSpans( expected, TextSpans( expression.Match( input, options ) ) );
		AssertSpans( expected, TextSpans( await expression.MatchAsync( input, options ) ) );
		var prepared = Assert.IsAssignableFrom<IPreparedCompiledRegularExpression>( expression );
		AssertSpans( expected, TextSpans( prepared.MatchPrepared( PreparedRegexInput.Prepare( input ), options ) ) );
		var bytes = Encoding.UTF8.GetBytes( input );
		var byteOptions = new RegularExpressionByteMatchOptions { StartByteOffset = 1, RequireMatchAtStart = true };
		int[][] expectedBytes = [[1, 8], [5, 6], [6, 8]];
		AssertSpans( expectedBytes, ByteSpans( expression.Match( bytes, matchOptions: byteOptions ) ) );
		AssertSpans( expectedBytes, ByteSpans( await expression.MatchAsync( bytes, matchOptions: byteOptions ) ) );
		AssertSpans( expectedBytes, ByteSpans( expression.Match( RegularExpressionPreparedByteInput.Prepare( bytes ), byteOptions ) ) );
		Assert.Equal( RegularExpressionDiagnosticCode.InvalidStartByteOffset,
			expression.Match( bytes, matchOptions: new() { StartByteOffset = 3 } ).Diagnostic!.Code );
	}

	[Theory]
	[InlineData( "a*?", 0, 6 )]
	[InlineData( "a+?", 1, 6 )]
	[InlineData( "a??", 0, 1 )]
	[InlineData( "a{1,3}?", 1, 3 )]
	public async Task BoundedSuffixSearchAgreesWithIndependentLengthEnumeration( string repetition, int minimum, int maximum ) {
		var expressions = new[] {
			PosixEreRegularExpressionProvider.Default.Compile( String.Concat( repetition, "b" ) ).Expression!,
			PosixEreRegularExpressionProvider.Default.Compile( String.Concat( repetition[..^1], "b" ), new() { Minimal = true } ).Expression!
		};
		for ( var length = 0; length <= 6; length++ ) {
			for ( var bits = 0; bits < ( 1 << length ); bits++ ) {
				var input = new string( Enumerable.Range( 0, length )
					.Select( bit => ( bits & ( 1 << bit ) ) == 0 ? 'a' : 'b' ).ToArray() );
				int[][] expected = [];
				for ( var start = 0; start < length && expected.Length == 0; start++ ) {
					for ( var count = minimum; count <= maximum && start + count < length; count++ ) {
						if ( input[start + count] == 'b' && input.Skip( start ).Take( count ).All( c => c == 'a' ) ) {
							expected = [[start, start + count + 1]];
							break;
						}
					}
				}
				foreach ( var expression in expressions ) { await AssertSurfaces( expression, input, expected ); }
			}
		}
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public async Task QualificationHonorsWorkLimits( bool match ) {
		var input = match ? "aaaaaaaab" : "aaaaaaaa";
		var limited = PosixEreRegularExpressionProvider.Default.Compile( "(a|aa)*?b", new() { MaximumMatchStates = 10 } ).Expression!;
		Assert.Equal( RegularExpressionDiagnosticCode.MatchResourceLimitExceeded, limited.Match( input ).Diagnostic!.Code );
		Assert.Equal( RegularExpressionDiagnosticCode.MatchResourceLimitExceeded,
			( await limited.MatchAsync( RegularExpressionPreparedByteInput.Prepare( Encoding.ASCII.GetBytes( input ) ) ) ).Diagnostic!.Code );
		var enough = PosixEreRegularExpressionProvider.Default.Compile( "(a|aa)*?b", new() { MaximumMatchStates = 100_000 } ).Expression!;
		await AssertSurfaces( enough, input, match ? [[0, 9], [6, 8]] : [] );
	}

	[Fact]
	public async Task CancelledSearchCanReusePreparedInput() {
		var expression = PosixEreRegularExpressionProvider.Default.Compile( "(a+?)(a*)" ).Expression!;
		var input = RegularExpressionPreparedByteInput.Prepare( Encoding.ASCII.GetBytes( "aaa" ) );
		using var cancellation = new CancellationTokenSource();
		cancellation.Cancel();
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => {
			_ = await expression.MatchAsync( input, cancellationToken: cancellation.Token );
		} );
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => {
			_ = await PosixEreRegularExpressionProvider.Default.CompileAsync( "a*?", cancellationToken: cancellation.Token );
		} );
		AssertSpans( [[0, 3], [0, 1], [1, 3]], ByteSpans( await expression.MatchAsync( input ) ) );
	}

	[Fact]
	public async Task ConcurrentMatchesKeepIndependentShortestCandidates() {
		var expression = PosixEreRegularExpressionProvider.Default.Compile( "(a+?)(a*)" ).Expression!;
		var inputs = Enumerable.Range( 1, 4 ).Select( length =>
			RegularExpressionPreparedByteInput.Prepare( Encoding.ASCII.GetBytes( new string( 'a', length ) ) ) ).ToArray();
		await Task.WhenAll( Enumerable.Range( 0, 32 ).Select( index => Task.Run( async () => {
			var length = index % inputs.Length + 1;
			AssertSpans( [[0, length], [0, 1], [1, length]], ByteSpans( await expression.MatchAsync( inputs[length - 1] ) ) );
		} ) ) );
	}

	[Theory]
	[InlineData( "classification" )]
	[InlineData( "nativeCheck" )]
	[InlineData( "posix" )]
	public void CorpusRejectsInvalidEvidence( string property ) {
		using var source = typeof( PosixShortestTests ).Assembly.GetManifestResourceStream( "PosixShortestCorpus.jsonl" )!;
		using var reader = new StreamReader( source );
		var row = JsonNode.Parse( reader.ReadLine()! )!;
		if ( property == "nativeCheck" ) { row["classification"] = "managed-policy"; }
		else if ( property == "classification" ) { row[property] = "unspecified-as-required"; }
		else { row[property] = JsonNode.Parse( "[[0,999]]" ); }
		using var mutated = new MemoryStream( Encoding.UTF8.GetBytes( row.ToJsonString() ) );
		Assert.Throws<InvalidDataException>( () => PosixShortestCorpus.Read( mutated ) );
	}
}
