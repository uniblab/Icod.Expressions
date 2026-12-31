using Icod.CommandFramework.RegularExpressions;
using Icod.Expressions.Gnu;
using Icod.Expressions.Locales;
using Xunit;

namespace Icod.Expressions.Tests.InputDecoding;

public sealed class PreparedStringInputTests {
	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public async Task SuccessiveLiteralMatchesAllocateInProportionToMatchCount( bool useAsync ) {
		var expression = Ere.Provider.Default.Compile( "a" ).Expression!;
		await Scan( 32 );
		var small = await Scan( 256 );
		var large = await Scan( 512 );
		Assert.True( large < 3 * small, $"Doubling the scan allocated {large} bytes after {small} bytes." );

		async Task<long> Scan( int length ) {
			var input = RegularExpressionPreparedStringInput.Prepare( new string( 'a', length ) );
			var before = GC.GetAllocatedBytesForCurrentThread();
			for ( var start = 0; start < input.Length; start++ ) {
				var options = new RegularExpressionMatchOptions { StartIndex = start };
				var result = useAsync ? await expression.MatchAsync( input, options ) : expression.Match( input, options );
				if ( result.Match?.Index != start ) { throw new InvalidOperationException( "Unexpected match position." ); }
			}
			return GC.GetAllocatedBytesForCurrentThread() - before;
		}
	}

	[Fact]
	public async Task SuccessiveSearchesKeepOriginalUtf16Coordinates() {
		var input = RegularExpressionPreparedStringInput.Prepare( "a😀bb" );
		var expression = Ere.Provider.Default.Compile( "([a-z]*)" ).Expression!;
		Assert.Equal( 5, input.Length );
		foreach ( var (start, expected) in new[] { (0, "a"), (1, ""), (3, "bb"), (5, "") } ) {
			var options = new RegularExpressionMatchOptions { StartIndex = start, RequireMatchAtStart = true };
			foreach ( var result in new[] { expression.Match( input, options ), await expression.MatchAsync( input, options ) } ) {
				var match = Assert.IsType<RegularExpressionMatch>( result.Match );
				Assert.Equal( (start, expected.Length, expected), (match.Index, match.Length, match.Value) );
				var group = Assert.Single( match.Captures );
				Assert.True( group.Success );
				Assert.Equal( (start, expected.Length, expected), (group.Index, group.Length, group.Value) );
			}
		}
		var empty = RegularExpressionPreparedStringInput.Prepare( String.Empty );
		Assert.Equal( 0, empty.Length );
		Assert.Equal( String.Empty, expression.Match( empty ).Match!.Value );
	}

	[Theory]
	[InlineData( -1 )]
	[InlineData( 2 )]
	[InlineData( 5 )]
	public async Task InvalidStartsKeepTheStringDiagnostic( int start ) {
		const string source = "a😀b";
		var input = RegularExpressionPreparedStringInput.Prepare( source );
		var expression = Bre.Provider.Default.Compile( "b" ).Expression!;
		var options = new RegularExpressionMatchOptions { StartIndex = start };
		var expected = expression.Match( source, options ).Diagnostic;
		Assert.Equal( RegularExpressionDiagnosticCode.InvalidStartIndex, expected!.Code );
		Assert.Equal( expected, expression.Match( input, options ).Diagnostic );
		Assert.Equal( expected, ( await expression.MatchAsync( input, options ) ).Diagnostic );
		Assert.Equal( 3, expression.Match( input ).Match!.Index );
	}

	[Fact]
	public async Task UnpairedSurrogatesKeepTheirSourceValues() {
		const string source = "\ud800😀\udc00";
		var input = RegularExpressionPreparedStringInput.Prepare( source );
		var expression = Ere.Provider.Default.Compile( "(\ufffd)(.)(\ufffd)" ).Expression!;
		var match = ( await expression.MatchAsync( input ) ).Match!;
		Assert.Equal( source, match.Value );
		Assert.Equal( 4, input.Length );
		Assert.Equal( new[] { "\ud800", "😀", "\udc00" }, match.Captures.Select( capture => capture.Value ) );
		Assert.Equal( new[] { 0, 1, 3 }, match.Captures.Select( capture => capture.Index ) );
	}

	[Fact]
	public async Task OneSubjectSupportsConcurrentExpressionsAndLocales() {
		var input = RegularExpressionPreparedStringInput.Prepare( "😀iıI" );
		var basic = Bre.Provider.Default.Compile( @"\(I\)", new() { IgnoreCase = true } ).Expression!;
		var extended = GnuRegularExpressionProvider.ForLocale( Profiles.TrTrUtf8 ).Compile(
			"(I)", GnuRegexProfiles.PosixExtended with { IgnoreCase = true } ).Expression!;
		await Task.WhenAll( Enumerable.Range( 0, 32 ).Select( index => Task.Run( async () => {
			var expression = index % 2 == 0 ? basic : extended;
			var options = new RegularExpressionMatchOptions { StartIndex = index % 4 < 2 ? 2 : 4 };
			var expected = options.StartIndex == 4 ? (4, "I") : index % 2 == 0 ? (2, "i") : (3, "ı");
			var match = ( await expression.MatchAsync( input, options ) ).Match!;
			Assert.Equal( expected, (match.Index, Assert.Single( match.Captures ).Value) );
		} ) ) );
	}

	[Fact]
	public async Task CancellationDoesNotInvalidateThePreparedSubject() {
		using var cancelled = new CancellationTokenSource();
		cancelled.Cancel();
		var token = cancelled.Token;
		Assert.ThrowsAny<OperationCanceledException>( () => RegularExpressionPreparedStringInput.Prepare( "", token ) );
		var expression = Ere.Provider.Default.Compile( "a" ).Expression!;
		var input = RegularExpressionPreparedStringInput.Prepare( "a" );
		var options = new RegularExpressionMatchOptions { StartIndex = -1 };
		Assert.ThrowsAny<OperationCanceledException>( () => expression.Match( input, options, token ) );
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => await expression.MatchAsync( input, options, token ) );
		Assert.True( expression.Match( input ).IsMatch );
	}

	[Fact]
	public async Task NullArgumentsFailAtThePublicBoundary() {
		var expression = Ere.Provider.Default.Compile( "a" ).Expression!;
		var input = RegularExpressionPreparedStringInput.Prepare( "a" );
		ICompiledRegularExpression missing = null!;
		RegularExpressionPreparedStringInput absent = null!;
		Assert.Throws<ArgumentNullException>( "source", () => RegularExpressionPreparedStringInput.Prepare( null! ) );
		Assert.Throws<ArgumentNullException>( "expression", () => missing.Match( input ) );
		Assert.Throws<ArgumentNullException>( "input", () => expression.Match( absent ) );
		await Assert.ThrowsAsync<ArgumentNullException>( "expression", async () => await missing.MatchAsync( input ) );
		await Assert.ThrowsAsync<ArgumentNullException>( "input", async () => await expression.MatchAsync( absent ) );
	}

	[Fact]
	public async Task ExternalImplementationsReceiveTheOriginalStringOptionsAndToken() {
		using var cancellation = new CancellationTokenSource();
		var source = new string( 'a', 10 );
		var input = RegularExpressionPreparedStringInput.Prepare( source );
		var options = new RegularExpressionMatchOptions { StartIndex = 3 };
		var expression = new ExternalExpression( source, options, cancellation.Token );
		Assert.Same( expression.SyncResult, expression.Match( input, options, cancellation.Token ) );
		Assert.Same( expression.AsyncResult, await expression.MatchAsync( input, options, cancellation.Token ) );
	}

	private sealed class ExternalExpression( string source, RegularExpressionMatchOptions expected, CancellationToken token )
		: ICompiledRegularExpression {
		public string Pattern => "z";
		public int CaptureCount => 0;
		internal RegularExpressionMatchResult SyncResult { get; } = RegularExpressionMatchResult.Succeeded( null );
		internal RegularExpressionMatchResult AsyncResult { get; } = RegularExpressionMatchResult.Succeeded( null );

		public RegularExpressionMatchResult Match( string input, RegularExpressionMatchOptions? options = null,
			CancellationToken cancellationToken = default ) {
			Check( input, options, cancellationToken );
			return SyncResult;
		}

		public async ValueTask<RegularExpressionMatchResult> MatchAsync( string input, RegularExpressionMatchOptions? options = null,
			CancellationToken cancellationToken = default ) {
			await Task.Yield();
			Check( input, options, cancellationToken );
			return AsyncResult;
		}

		private void Check( string input, RegularExpressionMatchOptions? options, CancellationToken cancellationToken ) {
			Assert.Same( source, input );
			Assert.Same( expected, options );
			Assert.Equal( token, cancellationToken );
		}

		public RegularExpressionByteMatchResult Match( ReadOnlyMemory<byte> input, RegularExpressionInputOptions? inputOptions = null,
			RegularExpressionByteMatchOptions? matchOptions = null, CancellationToken cancellationToken = default ) => throw new NotSupportedException();

		public ValueTask<RegularExpressionByteMatchResult> MatchAsync( ReadOnlyMemory<byte> input, RegularExpressionInputOptions? inputOptions = null,
			RegularExpressionByteMatchOptions? matchOptions = null, CancellationToken cancellationToken = default ) => throw new NotSupportedException();
	}
}
