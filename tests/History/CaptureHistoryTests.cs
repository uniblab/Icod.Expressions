using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Icod.CommandFramework.RegularExpressions;
using Icod.CommandFramework.Text;
using Xunit;
using static Icod.Expressions.Tests.Conformance.PosixMatchAssertions;

namespace Icod.Expressions.Tests.History;

public sealed class CaptureHistoryTests {
	private static readonly HistoryCase[] Cases = JsonSerializer.Deserialize<HistoryCase[]>(
		typeof( CaptureHistoryTests ).Assembly.GetManifestResourceStream( "CaptureHistoryBaseline.json" )!,
		HistoryCase.JsonOptions() )!;

	public static IEnumerable<object[]> CaseIds() => Cases.Select( c => new object[] { c.Id } );

	public static IEnumerable<object[]> AllocationCases() {
		foreach ( var (dialect, pattern) in new[] { ("BRE", @"\(a*\)"), ("ERE", "(a*)"), ("ERE", "a*?") } ) {
			foreach ( var mode in new[] { "string", "bytes", "utf8" } ) {
				foreach ( var prepared in new[] { false, true } ) {
					yield return [dialect, pattern, mode, prepared];
				}
			}
		}
	}

	[Theory]
	[MemberData( nameof( AllocationCases ) )]
	public void RepetitionHistoryAllocationsGrowWithInputLength( string dialect, string pattern, string mode, bool prepared ) {
		var expression = new HistoryCase( "", dialect, pattern, false, "" ).Compile();
		long Measure( int length ) {
			var input = new string( 'a', length );
			var bytes = Encoding.ASCII.GetBytes( input );
			var options = new RegularExpressionInputOptions { DecodingMode = mode == "bytes" ? TextDecodingMode.Bytes : TextDecodingMode.Utf8 };
			var textPrepared = PreparedRegexInput.Prepare( input );
			var bytesPrepared = RegularExpressionPreparedByteInput.Prepare( bytes, options );
			int Search() {
				if ( mode == "string" ) {
					var result = prepared ? ((IPreparedCompiledRegularExpression)expression).MatchPrepared( textPrepared, new RegularExpressionMatchOptions() )
						: expression.Match( input );
					if ( !result.IsSuccess ) { throw new InvalidOperationException( result.Diagnostic?.Message ); }
					return result.Match!.Length;
				}
				var byteResult = prepared ? expression.Match( bytesPrepared ) : expression.Match( bytes, options );
				if ( !byteResult.IsSuccess ) { throw new InvalidOperationException( byteResult.Diagnostic?.Message ); }
				return byteResult.Match!.ByteLength;
			}
			var expected = pattern == "a*?" ? 0 : length;
			Assert.Equal( expected, Search() );
			Assert.Equal( expected, Search() );
			var minimum = Int64.MaxValue;
			for ( var repeat = 0; repeat < 3; repeat++ ) {
				var before = GC.GetAllocatedBytesForCurrentThread();
				var matchedLength = Search();
				var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
				Assert.Equal( expected, matchedLength );
				minimum = Math.Min( minimum, allocated );
			}
			return minimum;
		}
		var small = Measure( 512 ); var large = Measure( 1_024 );
		Assert.True( large <= small * 2.75 + 131_072,
			$"Doubling input allocated {large} bytes after {small} for {dialect}, {pattern}, {mode}, prepared={prepared}." );
	}

	[Theory]
	[MemberData( nameof( CaseIds ) )]
	public void SelectionMatchesTheMergedBaseline( string id ) {
		var item = Assert.Single( Cases, c => c.Id == id );
		var expression = item.Compile();
		var prepared = Assert.IsAssignableFrom<IPreparedCompiledRegularExpression>( expression );
		var text = new StringBuilder();
		foreach ( var (input, start) in HistoryCase.Subjects() ) {
			var source = PreparedRegexInput.Prepare( input );
			var bytes = Encoding.ASCII.GetBytes( input );
			var owned = RegularExpressionPreparedByteInput.Prepare( bytes );
			foreach ( var flags in new[] { false, true } ) {
				var options = new RegularExpressionMatchOptions { StartIndex = start, NotBeginningOfLine = flags, NotEndOfLine = flags };
				var byteOptions = new RegularExpressionByteMatchOptions { StartByteOffset = start, NotBeginningOfLine = flags, NotEndOfLine = flags };
				var observed = HistoryCase.Normalize( expression.Match( input, options ) );
				Assert.Equal( observed, HistoryCase.Normalize( prepared.MatchPrepared( source, options ) ) );
				Assert.Equal( observed, HistoryCase.Normalize( expression.Match( bytes, matchOptions: byteOptions ) ) );
				Assert.Equal( observed, HistoryCase.Normalize( expression.Match( owned, byteOptions ) ) );
				Assert.Equal( observed, HistoryCase.Normalize( expression.Match( bytes,
					new() { DecodingMode = TextDecodingMode.Bytes }, byteOptions ) ) );
				text.Append( observed ).Append( '\n' );
			}
		}
		Assert.Equal( item.Digest, Convert.ToHexString( SHA256.HashData( Encoding.UTF8.GetBytes( text.ToString() ) ) ) );
	}

	[Theory]
	[MemberData( nameof( CaseIds ) )]
	public void StateBudgetsMatchTheMergedBaseline( string id ) {
		var item = Assert.Single( Cases, c => c.Id == id );
		Assert.True( item.Budget > 1 );
		var expression = item.Compile( item.Budget );
		const string input = "aaaaaa";
		var expected = HistoryCase.Normalize( item.Compile().Match( input ) );
		Assert.Equal( expected, HistoryCase.Normalize( expression.Match( input ) ) );
		var prepared = Assert.IsAssignableFrom<IPreparedCompiledRegularExpression>( expression );
		Assert.Equal( expected, HistoryCase.Normalize( prepared.MatchPrepared( PreparedRegexInput.Prepare( input ), new RegularExpressionMatchOptions() ) ) );
		Assert.Equal( expected, HistoryCase.Normalize( expression.Match( Encoding.ASCII.GetBytes( input ) ) ) );
		var owned = RegularExpressionPreparedByteInput.Prepare( Encoding.ASCII.GetBytes( input ) );
		Assert.Equal( expected, HistoryCase.Normalize( expression.Match( owned ) ) );
		var limited = item.Compile( item.Budget - 1 );
		Assert.Equal( RegularExpressionDiagnosticCode.MatchResourceLimitExceeded, limited.Match( input ).Diagnostic!.Code );
		Assert.Equal( RegularExpressionDiagnosticCode.MatchResourceLimitExceeded, limited.Match( owned ).Diagnostic!.Code );
	}

	[Theory]
	[InlineData( "BRE" )]
	[InlineData( "ERE" )]
	public async Task RepeatedScopesKeepOriginalCoordinates( string dialect ) {
		var pattern = dialect == "ERE" ? "((a*)b)*" : @"\(\(a*\)b\)*";
		var expression = new HistoryCase( "", dialect, pattern, false, "" ).Compile();
		const string input = "😀aaabb";
		var options = new RegularExpressionMatchOptions { StartIndex = 2, RequireMatchAtStart = true };
		int[][] expected = [[2, 7], [6, 7], [6, 6]];
		AssertSpans( expected, TextSpans( expression.Match( input, options ) ) );
		AssertSpans( expected, TextSpans( await expression.MatchAsync( input, options ) ) );
		var bytes = Encoding.UTF8.GetBytes( input );
		var byteOptions = new RegularExpressionByteMatchOptions { StartByteOffset = 4, RequireMatchAtStart = true };
		int[][] byteSpans = [[4, 9], [8, 9], [8, 8]];
		AssertSpans( byteSpans, ByteSpans( expression.Match( bytes, matchOptions: byteOptions ) ) );
		AssertSpans( byteSpans, ByteSpans( await expression.MatchAsync( RegularExpressionPreparedByteInput.Prepare( bytes ), byteOptions ) ) );
	}

	[Theory]
	[InlineData( "(a*)" )]
	[InlineData( "(a*?)" )]
	public async Task CancelledSearchLeavesReusableHistoryIndependent( string pattern ) {
		var expression = new HistoryCase( "", "ERE", pattern, false, "" ).Compile();
		const string input = "aaaa";
		var bytes = RegularExpressionPreparedByteInput.Prepare( Encoding.ASCII.GetBytes( input ) );
		using var cancellation = new CancellationTokenSource(); cancellation.Cancel();
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => {
			_ = await expression.MatchAsync( input, cancellationToken: cancellation.Token );
		} );
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => {
			_ = await expression.MatchAsync( bytes, cancellationToken: cancellation.Token );
		} );
		int[][] expected = pattern == "(a*)" ? [[0, 4], [0, 4]] : [[0, 0], [0, 0]];
		AssertSpans( expected, TextSpans( expression.Match( input ) ) );
		AssertSpans( expected, ByteSpans( expression.Match( bytes ) ) );
	}

	[Theory]
	[InlineData( "(a*)" )]
	[InlineData( "(a*?)" )]
	public async Task ConcurrentSearchesKeepIndependentTraceViews( string pattern ) {
		var expression = new HistoryCase( "", "ERE", pattern, false, "" ).Compile();
		await Task.WhenAll( Enumerable.Range( 0, 32 ).Select( length => Task.Run( async () => {
			var input = new string( 'a', length );
			var expected = pattern == "(a*)" ? length : 0;
			var text = await expression.MatchAsync( input );
			var bytes = await expression.MatchAsync( RegularExpressionPreparedByteInput.Prepare( Encoding.ASCII.GetBytes( input ) ) );
			Assert.Equal( expected, text.Match!.Length );
			Assert.Equal( expected, Assert.Single( text.Match.Captures ).Length );
			Assert.Equal( expected, bytes.Match!.ByteLength );
			Assert.Equal( expected, Assert.Single( bytes.Match.Captures ).ByteLength );
		} ) ) );
	}
}
