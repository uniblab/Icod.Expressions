using System.Text;
using Icod.CommandFramework.RegularExpressions;
using Icod.CommandFramework.Text;
using Icod.Expressions.Internal.Matching;
using Icod.Expressions.Internal.Parsing;
using Icod.Expressions.Internal.Text;
using Xunit;
using static Icod.Expressions.Tests.Conformance.PosixMatchAssertions;

namespace Icod.Expressions.Tests.Locales;

public sealed class LocaleOperationTests {
	private const string Symbol = "[[.L·.]]";
	private const string BothWidths = "[L[.L·.]]";
	private static readonly RegularExpressionInputOptions Raw = new() { DecodingMode = TextDecodingMode.Bytes };

	public static IEnumerable<object[]> Compositions() => LocaleDialect.Compositions();
	public static IEnumerable<object[]> Syntaxes() => LocaleDialect.Syntaxes.Select( name => new object[] { name } );

	// Null means the search exhausted its budget. An empty span list is a completed miss.
	private static void CheckText( RegularExpressionMatchResult result, int[][]? expected ) {
		if ( expected is null ) {
			Assert.False( result.IsSuccess );
			Assert.Null( result.Match );
			Assert.Equal( RegularExpressionDiagnosticCode.MatchResourceLimitExceeded, result.Diagnostic?.Code );
			return;
		}
		AssertSpans( expected, TextSpans( result ) );
	}

	private static void CheckBytes( RegularExpressionByteMatchResult result, int[][]? expected ) {
		if ( expected is null ) {
			Assert.False( result.IsSuccess );
			Assert.Null( result.Match );
			Assert.Equal( RegularExpressionDiagnosticCode.MatchResourceLimitExceeded, result.Diagnostic?.Code );
			return;
		}
		AssertSpans( expected, ByteSpans( result ) );
	}

	// These probes use only Latin-1 scalars, so the raw and text coordinates coincide.
	private sealed class Subject {
		private readonly string text;
		private readonly RegularExpressionPreparedStringInput prepared;
		private readonly byte[] utf8;
		private readonly byte[] raw;
		private readonly RegularExpressionPreparedByteInput preparedRaw;
		internal RegularExpressionPreparedByteInput PreparedUtf8 { get; }

		internal Subject( string text ) {
			this.text = text;
			prepared = RegularExpressionPreparedStringInput.Prepare( text );
			utf8 = Encoding.UTF8.GetBytes( text );
			raw = Encoding.Latin1.GetBytes( text );
			Assert.Equal( text, Encoding.Latin1.GetString( raw ) );
			PreparedUtf8 = RegularExpressionPreparedByteInput.Prepare( utf8 );
			preparedRaw = RegularExpressionPreparedByteInput.Prepare( raw, Raw );
		}

		internal async Task Check( ICompiledRegularExpression expression, int[][]? expected, int start = 0, bool exact = false ) {
			var search = new RegularExpressionMatchOptions { StartIndex = start, RequireMatchAtStart = exact };
			CheckText( expression.Match( text, search ), expected );
			CheckText( await expression.MatchAsync( text, search ), expected );
			CheckText( expression.Match( prepared, search ), expected );
			CheckText( await expression.MatchAsync( prepared, search ), expected );
			await Bytes( raw, preparedRaw, start, expected );
			await Bytes( utf8, PreparedUtf8, Offset( start ), expected?.Select( span => span.Select( Offset ).ToArray() ).ToArray() );

			int Offset( int index ) => Encoding.UTF8.GetByteCount( text.AsSpan( 0, index ) );

			async Task Bytes( byte[] source, RegularExpressionPreparedByteInput owned, int offset, int[][]? spans ) {
				var options = new RegularExpressionByteMatchOptions { StartByteOffset = offset, RequireMatchAtStart = exact };
				CheckBytes( expression.Match( source, owned.InputOptions, options ), spans );
				CheckBytes( await expression.MatchAsync( source, owned.InputOptions, options ), spans );
				CheckBytes( expression.Match( owned, options ), spans );
				CheckBytes( await expression.MatchAsync( owned, options ), spans );
			}
		}
	}

	[Theory]
	[MemberData( nameof( Compositions ) )]
	public async Task FiniteBudgetsDistinguishFailedStartsFromCollationWork( string syntax, string language ) {
		var dialect = new LocaleDialect( syntax, language );
		var strict = syntax is "BRE" or "ERE";
		var literal = dialect.Compile( "z", limit: 1 );
		var text = new Subject( "ééz" );
		// Strict providers charge the root at each start. GNU charges the successful literal transition.
		await text.Check( literal, strict ? null : [[2, 3]] );
		await text.Check( literal, [], exact: true );
		await text.Check( dialect.Compile( "z", limit: 2 ), [[2, 3]], start: 2, exact: true );
		await text.Check( dialect.Compile( "z", limit: 3 ), strict ? null : [[2, 3]] );
		await text.Check( dialect.Compile( "z", limit: 4 ), [[2, 3]] );

		// Strict examines widths one and two. GNU probes the ASCII branch and the longest element.
		var cost = strict ? 8 : 6;
		var symbol = new Subject( "L·" );
		await symbol.Check( dialect.Compile( Symbol, limit: cost - 1 ), null );
		await symbol.Check( dialect.Compile( Symbol, limit: cost ), [[0, 2]] );
		var retries = new Subject( new string( 'x', 80 ) + "L·" );
		foreach ( var pattern in new[] { Symbol, "[[=L·=]]", "[[.L·.]-[.L·.]]" } ) {
			var bounded = dialect.Compile( pattern, fold: true, limit: 64 );
			await retries.Check( bounded, null );
			await retries.Check( bounded, [], exact: true );
			await retries.Check( bounded, [[80, 82]], start: 80 );
			await retries.Check( dialect.Compile( pattern, fold: true ), [[80, 82]] );
		}
	}

	[Theory]
	[MemberData( nameof( Compositions ) )]
	public async Task SuppressionAndSourceWidthPreserveTheCompletionThreshold( string syntax, string language ) {
		var dialect = new LocaleDialect( syntax, language );
		var digit = syntax is "Awk" or "PosixMinimalExtended";
		var suffix = syntax == "ERE" ? Symbol : @"\1";
		var pattern = "^(" + BothWidths + ")" + suffix + "$";
		var input = digit ? "L·1" : "L·L·";
		var subject = new Subject( input );
		var completed = false;
		for ( var limit = 1; limit <= 64; limit++ ) {
			var expression = dialect.Compile( pattern, limit: limit );
			// Only the location of the transition is implementation-dependent. Assert the
			// result on both sides, require monotonicity and compare all other paths to it.
			var success = expression.Match( input ).IsSuccess;
			if ( limit == 1 ) { Assert.False( success ); }
			if ( completed ) { Assert.True( success ); }
			completed = success;
			await subject.Check( expression, success ? [[0, input.Length], [0, 2]] : null );
			var suppressed = dialect.Compile( pattern, suppress: true, limit: limit );
			await subject.Check( suppressed, success ? [[0, input.Length]] : null );
		}
		Assert.True( completed );
	}

	[Theory]
	[MemberData( nameof( Compositions ) )]
	public void NestingLimitsKeepTheOriginalGroupPosition( string syntax, string language ) {
		var dialect = new LocaleDialect( syntax, language );
		var pattern = "😀(" + Symbol + "(a))";
		var escaped = syntax is "BRE" or "Emacs" or "Grep" or "Ed" or "Sed" or "PosixBasic" or "PosixMinimalBasic";
		var failed = dialect.TryCompile( pattern, depth: 1 );
		Assert.False( failed.IsSuccess );
		Assert.Null( failed.Expression );
		Assert.Equal( RegularExpressionDiagnosticCode.NestingDepthExceeded, failed.Diagnostic?.Code );
		Assert.Equal( escaped ? 12 : 11, failed.Diagnostic!.PatternIndex );
		var exact = dialect.TryCompile( pattern, depth: 2 );
		Assert.True( exact.IsSuccess, exact.Diagnostic?.Message );
		AssertSpans( [[0, 5], [2, 5], [4, 5]], TextSpans( exact.Expression!.Match( "😀L·a" ) ) );
		Assert.Throws<ArgumentOutOfRangeException>( () => dialect.TryCompile( pattern, depth: 0 ) );
		Assert.Throws<ArgumentOutOfRangeException>( () => dialect.TryCompile( pattern, limit: 0 ) );
	}

	[Theory]
	[MemberData( nameof( Compositions ) )]
	public async Task CancellationPrecedesDecodingOffsetsAndStateLimits( string syntax, string language ) {
		var dialect = new LocaleDialect( syntax, language );
		using var source = new CancellationTokenSource();
		source.Cancel();
		var token = source.Token;
		var expression = dialect.Compile( Symbol, limit: 1 );
		var input = "L·"u8.ToArray();
		var prepared = RegularExpressionPreparedByteInput.Prepare( input );
		var text = RegularExpressionPreparedStringInput.Prepare( "L·" );
		var split = new RegularExpressionByteMatchOptions { StartByteOffset = 2 };
		var throwing = new RegularExpressionInputOptions { InvalidEncodingPolicy = InvalidEncodingPolicy.Throw };
		byte[] malformed = [0xff];
		Cancelled( () => dialect.TryCompile( "[", token: token ) );
		Cancelled( () => expression.Match( "L·", cancellationToken: token ) );
		Cancelled( () => expression.Match( text, new RegularExpressionMatchOptions { StartIndex = -1 }, token ) );
		Cancelled( () => expression.Match( malformed, throwing, cancellationToken: token ) );
		Cancelled( () => expression.Match( prepared, split, token ) );
		await CancelledAsync( async () => { _ = await expression.MatchAsync( "L·", cancellationToken: token ); } );
		await CancelledAsync( async () => { _ = await expression.MatchAsync( text, cancellationToken: token ); } );
		await CancelledAsync( async () => { _ = await expression.MatchAsync( input, Raw, cancellationToken: token ); } );
		await CancelledAsync( async () => { _ = await expression.MatchAsync( malformed, throwing, cancellationToken: token ); } );
		await CancelledAsync( async () => { _ = await expression.MatchAsync( prepared, cancellationToken: token ); } );
		Assert.Throws<DecoderFallbackException>( () => expression.Match( malformed, throwing ) );
		Assert.Equal( RegularExpressionDiagnosticCode.InvalidStartByteOffset, expression.Match( prepared, split ).Diagnostic?.Code );
		CheckBytes( expression.Match( prepared ), null );
		CheckBytes( await dialect.Compile( Symbol ).MatchAsync( prepared ), [[0, 3]] );

		void Cancelled( Action action ) => Assert.Equal( token, Assert.ThrowsAny<OperationCanceledException>( action ).CancellationToken );
		async Task CancelledAsync( Func<Task> action ) =>
			Assert.Equal( token, (await Assert.ThrowsAnyAsync<OperationCanceledException>( action )).CancellationToken );
	}

	[Theory]
	[MemberData( nameof( Compositions ) )]
	public async Task CancellationBetweenBracketWidthsAbandonsThePartialMatch( string syntax, string language ) {
		var dialect = new LocaleDialect( syntax, language );
		var strict = syntax is "BRE" or "ERE";
		var options = dialect.GnuOptions?.ToCompilationOptions() ?? new RegularExpressionOptions {
			Syntax = syntax == "ERE" ? GnuRegularExpressionSyntax.Extended : GnuRegularExpressionSyntax.Basic
		};
		IRegularExpressionCharacterClassProvider classes = strict
			? new Internal.Locales.Collation.LanguageCharacterClasses( dialect.Profile )
			: new Internal.Gnu.LanguageCharacterClasses( dialect.Profile );
		var parser = new Parser( BothWidths, options, classes, default, strictPosix: strict );
		var node = Assert.IsAssignableFrom<RegexNode>( parser.Parse().Expression );
		var input = DecodedInput.Decode( "L·", default );
		IEnumerable<RegexMatchState> Candidates( CancellationToken token ) =>
			node.Match( new RegexMatchContext( input, options, classes, false, false, token ), new RegexMatchState( 0, 0 ) );

		// Pause the real iterator at a deterministic point without timers or production hooks.
		using var source = new CancellationTokenSource();
		using var cursor = Candidates( source.Token ).GetEnumerator();
		Assert.True( cursor.MoveNext() );
		Assert.Equal( 1, cursor.Current.Position );
		source.Cancel();
		Assert.Equal( source.Token, Assert.ThrowsAny<OperationCanceledException>( () => cursor.MoveNext() ).CancellationToken );
		Assert.Equal( new[] { 1, 2 }, Candidates( default ).Select( candidate => candidate.Position ).ToArray() );

		// The first width fits this budget. Completing the second width does not.
		var subject = new Subject( "L·" );
		await subject.Check( dialect.Compile( BothWidths, limit: strict ? 4 : 3 ), null );
		await subject.Check( dialect.Compile( BothWidths ), [[0, 2]] );
	}

	[Theory]
	[MemberData( nameof( Syntaxes ) )]
	public async Task ConcurrentSearchesKeepProfilesBudgetsAndCancellationIndependent( string syntax ) {
		var subject = new Subject( new string( 'I', 80 ) + "iL·IL·" );
		var start = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
		var jobs = new List<Task>();
		foreach ( var language in GnuLocaleCorpus.Languages ) {
			var dialect = new LocaleDialect( syntax, language );
			foreach ( var suppress in new[] { false, true } ) {
				var expression = dialect.Compile( "I(" + Symbol + ")", fold: true, suppress: suppress, limit: 64 );
				var hit = language == "tr_TR" ? 83 : 80;
				int[][] expected = suppress ? [[hit, hit + 3]] : [[hit, hit + 3], [hit + 1, hit + 3]];
				jobs.Add( Run( () => subject.Check( expression, expected, start: 80 ) ) );
				jobs.Add( Run( () => subject.Check( expression, hit == 80 ? expected : [], start: 80, exact: true ) ) );
				jobs.Add( Run( () => subject.Check( expression, null ) ) );
				jobs.Add( Run( () => subject.Check( expression, [], exact: true ) ) );
				jobs.Add( Run( async () => {
					using var source = new CancellationTokenSource();
					source.Cancel();
					var error = await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => {
						_ = await expression.MatchAsync( subject.PreparedUtf8, cancellationToken: source.Token );
					} );
					Assert.Equal( source.Token, error.CancellationToken );
					await subject.Check( expression, expected, start: 80 );
				} ) );
			}
		}
		start.SetResult();
		await Task.WhenAll( jobs );

		async Task Run( Func<Task> probe ) {
			await start.Task;
			await Task.Run( probe );
		}
	}
}
