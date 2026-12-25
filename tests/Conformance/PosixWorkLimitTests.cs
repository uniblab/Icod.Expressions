using System.Text;
using Icod.CommandFramework.RegularExpressions;
using Icod.CommandFramework.Text;
using Icod.Expressions.Bre;
using Icod.Expressions.Ere;
using Icod.Expressions.Posix;
using Xunit;

namespace Icod.Expressions.Tests.Conformance;

public sealed class PosixWorkLimitTests {
	public static IEnumerable<object[]> NoMatchPatterns() {
		foreach ( var extended in new[] { false, true } ) {
			foreach ( var pattern in new[] { "z", "[z]", "z.*", "^z", extended ? "z{1,2}" : @"z\{1,2\}", @"z\+" } ) {
				yield return [extended, pattern];
			}
		}
	}

	[Theory]
	[MemberData( nameof( NoMatchPatterns ) )]
	public async Task FailedStartsConsumeBudget( bool extended, string pattern ) {
		var expression = Compile( extended, pattern, 2 );
		await AssertAsciiSurfaces( expression, "aaaaaaaa", null );
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public async Task ExhaustedSearchChargesEveryStart( bool extended ) {
		for ( var length = 0; length <= 32; length++ ) {
			var input = new string( 'a', length );
			await AssertAsciiSurfaces( Compile( extended, "z", length + 1 ), input, [] );
			if ( length > 0 ) { await AssertAsciiSurfaces( Compile( extended, "z", length ), input, null ); }
		}
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public async Task SuccessfulSearchChargesFailedStartsAndTransition( bool extended ) {
		await AssertAsciiSurfaces( Compile( extended, "z", 5 ), "aaaaz", null );
		await AssertAsciiSurfaces( Compile( extended, "z", 6 ), "aaaaz", [[4, 5]] );
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public async Task SearchStartAndAnchoringLimitCandidateCount( bool extended ) {
		await AssertAsciiSurfaces( Compile( extended, "z", 3 ), "aaaaaz", null, start: 3 );
		await AssertAsciiSurfaces( Compile( extended, "z", 4 ), "aaaaaz", [[5, 6]], start: 3 );
		await AssertAsciiSurfaces( Compile( extended, "z", 1 ), "aaaaaz", [], start: 3, atStart: true );
		await AssertAsciiSurfaces( Compile( extended, "z", 1 ), "aaaaaz", null, start: 5, atStart: true );
		await AssertAsciiSurfaces( Compile( extended, "z", 2 ), "aaaaaz", [[5, 6]], start: 5, atStart: true );
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public async Task EmptyMatchesStillChargeInitialState( bool extended ) {
		await AssertAsciiSurfaces( Compile( extended, "$", 4 ), "aaa", null );
		await AssertAsciiSurfaces( Compile( extended, "$", 5 ), "aaa", [[3, 3]] );
		var pattern = extended ? "a{0}" : @"a\{0\}";
		await AssertAsciiSurfaces( Compile( extended, pattern, 1 ), "a", null );
		await AssertAsciiSurfaces( Compile( extended, pattern, 2 ), "a", [[0, 0]] );
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public async Task UnicodeAndByteModesUseTheirMatchingUnits( bool extended ) {
		const string input = "😀😀z";
		var bytes = Encoding.UTF8.GetBytes( input );
		var limited = Compile( extended, "z", 3 );
		var enough = Compile( extended, "z", 4 );
		AssertText( limited.Match( input ), null );
		AssertText( await limited.MatchAsync( input ), null );
		AssertText( Prepared( limited ).MatchPrepared( PreparedRegexInput.Prepare( input ), new RegularExpressionMatchOptions() ), null );
		AssertText( enough.Match( input ), [[4, 5]] );
		AssertText( await enough.MatchAsync( input ), [[4, 5]] );
		AssertText( Prepared( enough ).MatchPrepared( PreparedRegexInput.Prepare( input ), new RegularExpressionMatchOptions() ), [[4, 5]] );
		await AssertByteSurfaces( limited, bytes, new(), null );
		await AssertByteSurfaces( enough, bytes, new(), [[8, 9]] );
		var raw = new RegularExpressionInputOptions { DecodingMode = TextDecodingMode.Bytes };
		await AssertByteSurfaces( Compile( extended, "z", 9 ), bytes, raw, null );
		await AssertByteSurfaces( Compile( extended, "z", 10 ), bytes, raw, [[8, 9]] );
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public async Task MalformedUtf8RetainsPolicyBeforeBudget( bool extended ) {
		byte[] input = [0xff, 0xfe, (byte)'z'];
		foreach ( var policy in new[] { InvalidEncodingPolicy.PreserveBytes, InvalidEncodingPolicy.Replace } ) {
			var options = new RegularExpressionInputOptions { InvalidEncodingPolicy = policy };
			await AssertByteSurfaces( Compile( extended, "z", 3 ), input, options, null );
			await AssertByteSurfaces( Compile( extended, "z", 4 ), input, options, [[2, 3]] );
		}
		var throwing = new RegularExpressionInputOptions { InvalidEncodingPolicy = InvalidEncodingPolicy.Throw };
		var expression = Compile( extended, "z", 1 );
		Assert.Throws<DecoderFallbackException>( () => expression.Match( input, throwing ) );
		await Assert.ThrowsAsync<DecoderFallbackException>( async () => { _ = await expression.MatchAsync( input, throwing ); } );
		Assert.Throws<DecoderFallbackException>( () => RegularExpressionPreparedByteInput.Prepare( input, throwing ) );
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public async Task InvalidSourceOffsetsKeepDiagnostics( bool extended ) {
		var expression = Compile( extended, "z", 1 );
		foreach ( var offset in new[] { -1, 1, 99 } ) {
			var options = new RegularExpressionMatchOptions { StartIndex = offset };
			Assert.Equal( RegularExpressionDiagnosticCode.InvalidStartIndex, expression.Match( "😀z", options ).Diagnostic!.Code );
			Assert.Equal( RegularExpressionDiagnosticCode.InvalidStartIndex, ( await expression.MatchAsync( "😀z", options ) ).Diagnostic!.Code );
			Assert.Equal( RegularExpressionDiagnosticCode.InvalidStartIndex,
				Prepared( expression ).MatchPrepared( PreparedRegexInput.Prepare( "😀z" ), options ).Diagnostic!.Code );
			var byteOptions = new RegularExpressionByteMatchOptions { StartByteOffset = offset };
			var input = Encoding.UTF8.GetBytes( "😀z" );
			Assert.Equal( RegularExpressionDiagnosticCode.InvalidStartByteOffset, expression.Match( input, matchOptions: byteOptions ).Diagnostic!.Code );
			Assert.Equal( RegularExpressionDiagnosticCode.InvalidStartByteOffset,
				( await expression.MatchAsync( RegularExpressionPreparedByteInput.Prepare( input ), byteOptions ) ).Diagnostic!.Code );
		}
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public async Task BudgetResetsForSequentialCalls( bool extended ) {
		var expression = Compile( extended, "z", 2 );
		for ( var repeat = 0; repeat < 3; repeat++ ) {
			await AssertAsciiSurfaces( expression, "aaaa", null );
			await AssertAsciiSurfaces( expression, "z", [[0, 1]] );
		}
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public async Task CancellationPrecedesBudgetFailure( bool extended ) {
		var expression = Compile( extended, "z", 1 );
		var input = RegularExpressionPreparedByteInput.Prepare( "aaaa"u8.ToArray() );
		using var cancellation = new CancellationTokenSource();
		cancellation.Cancel();
		Assert.ThrowsAny<OperationCanceledException>( () => expression.Match( "aaaa", cancellationToken: cancellation.Token ) );
		Assert.ThrowsAny<OperationCanceledException>( () => Prepared( expression ).MatchPrepared(
			PreparedRegexInput.Prepare( "aaaa" ), new RegularExpressionMatchOptions(), cancellation.Token ) );
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => {
			_ = await expression.MatchAsync( input, cancellationToken: cancellation.Token );
		} );
		await AssertAsciiSurfaces( expression, "aaaa", null );
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public async Task ConcurrentPreparedSearchesUseIndependentBudgets( bool extended ) {
		var expression = Compile( extended, "z", 2 );
		var found = RegularExpressionPreparedByteInput.Prepare( "z"u8.ToArray() );
		var missed = RegularExpressionPreparedByteInput.Prepare( "aaaa"u8.ToArray() );
		await Task.WhenAll( Enumerable.Range( 0, 32 ).Select( number => Task.Run( async () => {
			var shouldMatch = number % 2 == 0;
			var result = await expression.MatchAsync( shouldMatch ? found : missed );
			AssertBytes( result, shouldMatch ? [[0, 1]] : null );
		} ) ) );
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public async Task GnuFiniteLimitsKeepFrozenBehavior( bool extended ) {
		IRegularExpressionProvider provider = extended ? GnuExtendedRegularExpressionProvider.Default : GnuBasicRegularExpressionProvider.Default;
		var expression = provider.Compile( "z", new() { MaximumMatchStates = 1 } ).Expression!;
		await AssertAsciiSurfaces( expression, "aaaa", [] );
		await AssertAsciiSurfaces( expression, "z", [[0, 1]] );
	}

	private static ICompiledRegularExpression Compile( bool extended, string pattern, int budget ) {
		IPosixRegularExpressionProvider provider = extended ? PosixEreRegularExpressionProvider.Default : PosixBreRegularExpressionProvider.Default;
		var result = provider.Compile( pattern, new() { MaximumMatchStates = budget } );
		Assert.True( result.IsSuccess, result.Diagnostic?.Message );
		return result.Expression!;
	}

	private static async Task AssertAsciiSurfaces( ICompiledRegularExpression expression, string input, int[][]? expected, int start = 0, bool atStart = false ) {
		var options = new RegularExpressionMatchOptions { StartIndex = start, RequireMatchAtStart = atStart };
		AssertText( expression.Match( input, options ), expected );
		AssertText( await expression.MatchAsync( input, options ), expected );
		AssertText( Prepared( expression ).MatchPrepared( PreparedRegexInput.Prepare( input ), options ), expected );
		foreach ( var mode in new[] { TextDecodingMode.Bytes, TextDecodingMode.Utf8 } ) {
			await AssertByteSurfaces( expression, Encoding.ASCII.GetBytes( input ), new() { DecodingMode = mode }, expected,
				new() { StartByteOffset = start, RequireMatchAtStart = atStart } );
		}
	}

	private static async Task AssertByteSurfaces( ICompiledRegularExpression expression, byte[] input, RegularExpressionInputOptions options,
		int[][]? expected, RegularExpressionByteMatchOptions? matchOptions = null ) {
		AssertBytes( expression.Match( input, options, matchOptions ), expected );
		AssertBytes( await expression.MatchAsync( input, options, matchOptions ), expected );
		var prepared = RegularExpressionPreparedByteInput.Prepare( input, options );
		AssertBytes( expression.Match( prepared, matchOptions ), expected );
		AssertBytes( await expression.MatchAsync( prepared, matchOptions ), expected );
	}

	private static void AssertText( RegularExpressionMatchResult result, int[][]? expected ) {
		if ( expected is null ) {
			Assert.False( result.IsSuccess );
			Assert.Null( result.Match );
			Assert.Equal( RegularExpressionDiagnosticCode.MatchResourceLimitExceeded, result.Diagnostic!.Code );
			return;
		}
		PosixMatchAssertions.AssertSpans( expected, PosixMatchAssertions.TextSpans( result ) );
	}

	private static void AssertBytes( RegularExpressionByteMatchResult result, int[][]? expected ) {
		if ( expected is null ) {
			Assert.False( result.IsSuccess );
			Assert.Null( result.Match );
			Assert.Equal( RegularExpressionDiagnosticCode.MatchResourceLimitExceeded, result.Diagnostic!.Code );
			return;
		}
		PosixMatchAssertions.AssertSpans( expected, PosixMatchAssertions.ByteSpans( result ) );
	}

	private static IPreparedCompiledRegularExpression Prepared( ICompiledRegularExpression expression ) =>
		Assert.IsAssignableFrom<IPreparedCompiledRegularExpression>( expression );
}
