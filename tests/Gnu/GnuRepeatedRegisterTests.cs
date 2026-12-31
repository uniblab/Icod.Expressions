using Icod.CommandFramework.RegularExpressions;
using Icod.Expressions.Gnu;
using Icod.Expressions.Gnu.Conformance;
using Icod.Expressions.Tests.Conformance;
using Xunit;

namespace Icod.Expressions.Tests.Gnu;

public sealed class GnuRepeatedRegisterTests {
	public static IEnumerable<object[]> Profiles() => GnuProfileCaptureCases.ReferenceProfiles.Select( name => new object[] { name } );
	public static IEnumerable<object[]> IncompletePatterns() => GnuIncompleteRegisterCases.All
		.Select( item => item.Pattern ).Distinct().Select( pattern => new object[] { pattern } );

	[Theory]
	[InlineData( "(aa|a){0,2}", 1 )]
	[InlineData( "(aa|a){1,3}", 0 )]
	public Task NestedOptionsPreferMoreCopiesOnlyAfterTheRequiredPrefix( string pattern, int start ) {
		var expression = GnuRegularExpressionProvider.Default.Compile( pattern, GnuRegexProfiles.PosixExtended ).Expression!;
		return CompleteSpanCaptureTests.AssertResults( expression, "aa", [[0, 2], [start, 2]], 0, 0, false );
	}

	[Fact]
	public async Task RegisterSelectionStaysLocalToEachSearch() {
		var expression = GnuRegularExpressionProvider.Default.Compile( @"(a*)*\1", GnuRegexProfiles.PosixExtended ).Expression!;
		await Task.WhenAll( Enumerable.Range( 0, 6 ).Select( index => Task.Run( async () => {
			var length = 1 + index % 3;
			var input = String.Concat( "x", new string( 'a', length ) );
			int[] group = length switch { 1 => [1, 1], 2 => [1, 2], _ => [2, 3] };
			await CompleteSpanCaptureTests.AssertResults( expression, input, [[1, length + 1], group], 1, 1, true );
		} ) ) );
	}

	[Theory]
	[MemberData( nameof( IncompletePatterns ) )]
	public async Task IncompleteNativeRegistersHaveIndependentCompleteSpans( string pattern ) {
		foreach ( var suppress in new[] { false, true } ) {
			var options = GnuRegexProfiles.PosixExtended with { SuppressCaptures = suppress };
			var compiled = GnuRegularExpressionProvider.Default.Compile( pattern, options );
			Assert.True( compiled.IsSuccess, compiled.Diagnostic?.Message );
			foreach ( var fixture in GnuIncompleteRegisterCases.All.Where( item => item.Pattern == pattern ) ) {
				Assert.Equal( fixture.Native[0], fixture.Managed[0] );
				Assert.Contains( fixture.Native, span => span[0] >= 0 && span[1] == -1 );
				var expected = suppress ? fixture.Managed.Take( 1 ).ToArray() : fixture.Managed;
				foreach ( var input in fixture.Inputs ) {
					await CompleteSpanCaptureTests.AssertResults( compiled.Expression!, input, expected, 0, 0, false );
				}
			}
		}
	}

	[Theory]
	[InlineData( @"(a?)*\1(b)", 1, 2, -1, -1 )]
	[InlineData( @"(a*)*\1(b)", 0, 1, 2, 3 )]
	public Task LaterGroupsDependOnWhetherTheRegisterWalkReachedThem( string pattern, int start, int end, int laterStart, int laterEnd ) {
		var expression = GnuRegularExpressionProvider.Default.Compile( pattern, GnuRegexProfiles.PosixExtended ).Expression!;
		return CompleteSpanCaptureTests.AssertResults( expression, "aab", [[0, 3], [start, end], [laterStart, laterEnd]], 0, 0, false );
	}

	[Fact]
	public Task RestoredRegistersRetainOriginalUtf16AndUtf8Offsets() {
		var expression = GnuRegularExpressionProvider.Default.Compile( @"(😀*){2,3}", GnuRegexProfiles.PosixExtended ).Expression!;
		return CompleteSpanCaptureTests.AssertResults( expression, "é😀😀", [[1, 5], [1, 5]], 1, 2, true, [[2, 10], [2, 10]] );
	}

	[Fact]
	public async Task SuppressionRetainsTheRegisterWalkBudgetAndCancellation() {
		const string pattern = @"(a?)*\1";
		var input = new string( 'a', 2048 );
		foreach ( var suppress in new[] { false, true } ) {
			var options = GnuRegexProfiles.PosixExtended with { SuppressCaptures = suppress };
			var expression = GnuRegularExpressionProvider.Default.Compile( pattern, options with { MaximumMatchStates = 200_000 } ).Expression!;
			var result = await expression.MatchAsync( input );
			Assert.True( result.IsSuccess, result.Diagnostic?.Message );
			Assert.Equal( input.Length, result.Match!.Length );
			if ( suppress ) { Assert.Empty( result.Match.Captures ); }
			else { Assert.Equal( input.Length - 1, Assert.Single( result.Match.Captures ).Index ); }
			var limited = GnuRegularExpressionProvider.Default.Compile( pattern, options with { MaximumMatchStates = 1 } ).Expression!;
			Assert.Equal( RegularExpressionDiagnosticCode.MatchResourceLimitExceeded, limited.Match( input ).Diagnostic!.Code );
			using var cancelled = new CancellationTokenSource();
			cancelled.Cancel();
			await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => await expression.MatchAsync( input, cancellationToken: cancelled.Token ) );
		}
	}

	[Theory]
	[MemberData( nameof( Profiles ) )]
	public async Task OptionalCopiesAndReferencesSelectCompleteRegisters( string name ) {
		var profile = GnuProfileCaptureCases.Profile( name );
		foreach ( var (basic, extended, input, expected) in Cases ) {
			foreach ( var suppress in new[] { false, true } ) {
				var options = profile with { SuppressCaptures = suppress };
				var compiled = await GnuRegularExpressionProvider.Default.CompileAsync( options.BareGroupParentheses ? extended : basic, options );
				Assert.True( compiled.IsSuccess, compiled.Diagnostic?.Message );
				await CompleteSpanCaptureTests.AssertResults( compiled.Expression!, input, suppress ? expected.Take( 1 ).ToArray() : expected, 0, 0, false );
			}
		}
	}

	private static readonly (string Basic, string Extended, string Input, int[][] Expected)[] Cases = [
		(@"\(a*\)\{2\}", @"(a*){2}", "aaa", [[0, 3], [3, 3]]),
		(@"\(a*\)\{2,3\}", @"(a*){2,3}", "aaa", [[0, 3], [0, 3]]),
		(@"\(a*\)\{2,\}", @"(a*){2,}", "aaa", [[0, 3], [0, 3]]),
		(@"\(a*\)\{2,4\}", @"(a*){2,4}", "aaa", [[0, 3], [3, 3]]),
		(@"\(a\{1,\}\)\{0,2\}", @"(a{1,}){0,2}", "aaa", [[0, 3], [2, 3]]),
		(@"\(\(a\)*\)\{2\}\2", @"((a)*){2}\2", "aaa", [[0, 3], [1, 2], [1, 2]]),
		(@"\(a\{0,1\}\)*\1", @"(a{0,1})*\1", "aa", [[0, 2], [1, 2]]),
		(@"\(a*\)*\1", @"(a*)*\1", "a", [[0, 1], [0, 0]]),
		(@"\(a*b\{0,1\}\)*b\1", @"(a*b{0,1})*b\1", "aaba", [[0, 4], [0, 0]]),
		(@"\(\(a\{0,1\}\)\(b\{0,1\}\)\)\{2,3\}\2", @"((a{0,1})(b{0,1})){2,3}\2", "ab", [[0, 2], [1, 2], [1, 1], [1, 2]]),
		(@"\(\(a\{0,1\}\)\(b\{0,1\}\)\)\{1,\}\1", @"((a{0,1})(b{0,1})){1,}\1", "ba", [[0, 2], [0, 1], [0, 0], [0, 1]])
	];
}
