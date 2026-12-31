using System.Text;
using Icod.CommandFramework.RegularExpressions;
using Icod.Expressions.Gnu;
using Icod.Expressions.Posix;
using Xunit;
using static Icod.Expressions.Tests.Conformance.PosixMatchAssertions;

namespace Icod.Expressions.Tests.History;

public sealed class RepetitionStorageTests {
	private static ICompiledRegularExpression Compile( string syntax, string pattern, int budget = int.MaxValue ) {
		var options = new PosixRegularExpressionOptions { MaximumMatchStates = budget, Minimal = syntax == "Minimal" };
		var result = syntax switch {
			"BRE" => Bre.Provider.Default.Compile( pattern, options ),
			"ERE" or "Minimal" => Ere.Provider.Default.Compile( pattern, options ),
			"GNU" => GnuRegularExpressionProvider.Default.Compile( pattern, GnuRegexProfiles.PosixExtended with { MaximumMatchStates = budget } ),
			_ => throw new ArgumentOutOfRangeException( nameof( syntax ) )
		};
		Assert.True( result.IsSuccess, result.Diagnostic?.Message );
		return result.Expression!;
	}

	// Same 2,683 partitions as the nested repetition benchmark. Measure only a
	// warmed search. A shortest child leaves a pair at the end, a greedy one a single.
	[Theory]
	[InlineData( "BRE", @"^\(a\{1,2\}\)\{2,13\}b$", 18 )]
	[InlineData( "ERE", "^(a{1,2}){2,13}b$", 18 )]
	[InlineData( "ERE", "^(a{1,2}?){2,13}b$", 17 )]
	[InlineData( "ERE", "^(a{1,2}){2,13}?b$", 18 )]
	[InlineData( "Minimal", "^(a{1,2}){2,13}?b$", 17 )]
	[InlineData( "Minimal", "^(a{1,2}?){2,13}b$", 18 )]
	public void AmbiguousGroupsStayWithinAllocationBound( string syntax, string pattern, int lastStart ) {
		var expression = Compile( syntax, pattern, 4_000_000 );
		var subject = RegularExpressionPreparedByteInput.Prepare( "aaaaaaaaaaaaaaaaaaab"u8.ToArray() );
		AssertAllocation( expression, subject, [[0, 20], [lastStart, 19]], 22 * 1024 * 1024 );
	}

	[Theory]
	[InlineData( "BRE" )]
	[InlineData( "ERE" )]
	[InlineData( "GNU" )]
	public void LongConsumingRunsAvoidPerPositionSets( string syntax ) {
		var subject = RegularExpressionPreparedByteInput.Prepare( Encoding.ASCII.GetBytes( String.Concat( new string( 'a', 8192 ), "b" ) ) );
		AssertAllocation( Compile( syntax, "^a*b$" ), subject, [[0, 8193]], 3 * 1024 * 1024 );
	}

	[Theory]
	[InlineData( "(a*)", 2048 )]
	[InlineData( "(a*?)", 0 )]
	public void CapturedPrefixesStayWithinAllocationBound( string pattern, int end ) {
		var subject = RegularExpressionPreparedByteInput.Prepare( Encoding.ASCII.GetBytes( new string( 'a', 2048 ) ) );
		AssertAllocation( Compile( "ERE", pattern ), subject, [[0, end], [0, end]], 1800 * 1024 );
	}

	private static void AssertAllocation( ICompiledRegularExpression expression, RegularExpressionPreparedByteInput subject,
		int[][] expected, long limit ) {
		var options = new RegularExpressionByteMatchOptions { RequireMatchAtStart = true };
		AssertSpans( expected, ByteSpans( expression.Match( subject, options ) ) );
		var before = GC.GetAllocatedBytesForCurrentThread();
		var result = expression.Match( subject, options );
		var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
		AssertSpans( expected, ByteSpans( result ) );
		Assert.True( allocated <= limit, $"Allocated {allocated} bytes, limit {limit}." );
	}

	// Smallest successful budgets on d041a20 (#501). Missing uses of one shortest
	// operator can coexist with any number of matching occurrences of that operator.
	public static IEnumerable<object[]> Boundaries() {
		static object[] Case( string syntax, string pattern, string input, int budget, int[][] spans ) =>
			[syntax, pattern, input, budget, spans];

		yield return Case( "ERE", "^(a{1,2}?){1,3}", "aaaa", 256, [[0, 3], [2, 3]] );
		yield return Case( "ERE", "^(a{1,2}?){1,3}b$", "aaaab", 204, [[0, 5], [2, 4]] );
		yield return Case( "ERE", "^(a{1,2}){1,3}?b$", "aaaab", 166, [[0, 5], [2, 4]] );
		// The losing paths have three occurrences. Only one (then two) can
		// survive, so the final elimination pass must charge fewer keys.
		yield return Case( "ERE", "^(a+?.){1,3}", "aabaaaa", 212, [[0, 2], [0, 2]] );
		yield return Case( "ERE", "^(a+?.){1,3}", "aaaabaaa", 446, [[0, 4], [2, 4]] );
		yield return Case( "ERE", "^(a??){1,3}a", "aa", 117, [[0, 2], [0, 1]] );
		yield return Case( "ERE", "^(a*?b|a){1,3}", "aaaba", 261, [[0, 5], [4, 5]] );
		yield return Case( "ERE", "^(a+?b)?(a*b*)", "aaa", 98, [[0, 3], [-1, -1], [0, 3]] );
		yield return Case( "ERE", "^(a{1,2}?|aa){1,3}", "aaaaaa", 1148, [[0, 6], [4, 6]] );
		yield return Case( "ERE", "^(a*?)?(a*)", "aaa", 245, [[0, 3], [0, 0], [0, 3]] );
		yield return Case( "ERE", "^(a{1,2}?){1,3}(aa|a)", "aaaaa", 550, [[0, 5], [2, 3], [3, 5]] );
		yield return Case( "ERE", "^(a.*?b|a.*b)", "a1b2b", 132, [[0, 5], [0, 5]] );
		yield return Case( "ERE", "^((a+?)|a)+b$", "aaaab", 1862, [[0, 5], [3, 4], [3, 4]] );
		yield return Case( "ERE", "^((a??)(a??))*b$", "aaab", 2473, [[0, 4], [2, 3], [2, 2], [2, 3]] );
		yield return Case( "ERE", "^(a+?)?(a*)(a*?)", "aa", 248, [[0, 0], [-1, -1], [0, 0], [0, 0]] );
		yield return Case( "ERE", "^((a?)*)*b$", "aaab", 3896, [[0, 4], [0, 3], [2, 3]] );
		yield return Case( "ERE", "^(a*)*", "", 27, [[0, 0], [0, 0]] );
		yield return Case( "BRE", @"^\(a*\)*\1b$", "b", 35, [[0, 1], [0, 0]] );
		yield return Case( "BRE", @"^\(a*\)\{2,5\}\1b$", "aaab", 533, [[0, 4], [3, 3]] );
		yield return Case( "GNU", "^((a?)*)*b$", "b", 33, [[0, 1], [0, 0], [0, 0]] );
		yield return Case( "GNU", "^(a?){2,5}b$", "b", 11, [[0, 1], [0, 0]] );
		yield return Case( "GNU", @"^(a?){2,5}\1b$", "b", 8, [] );
		yield return Case( "GNU", @"^(a?){1,2}\1b$", "aab", 24, [[0, 3], [0, 1]] );
		yield return Case( "GNU", @"^(a?){1,2}\1b$", "b", 10, [[0, 1], [0, 0]] );
		yield return Case( "GNU", "^(a|aa)*b$", "b", 5, [[0, 1], [-1, -1]] );
	}

	[Theory]
	[MemberData( nameof( Boundaries ) )]
	public async Task SelectionAndStateChargesSurviveStreaming( string syntax, string pattern, string input, int budget, int[][] spans ) {
		await AssertSurfaces( Compile( syntax, pattern ), input, spans, atStart: true );
		await AssertSurfaces( Compile( syntax, pattern, budget ), input, spans, atStart: true );
		var limited = Compile( syntax, pattern, budget - 1 );
		var text = limited.Match( input, new() { RequireMatchAtStart = true } );
		Assert.Equal( RegularExpressionDiagnosticCode.MatchResourceLimitExceeded, text.Diagnostic?.Code );
		var bytes = RegularExpressionPreparedByteInput.Prepare( Encoding.ASCII.GetBytes( input ) );
		var prepared = limited.Match( bytes, new RegularExpressionByteMatchOptions { RequireMatchAtStart = true } );
		Assert.Equal( RegularExpressionDiagnosticCode.MatchResourceLimitExceeded, prepared.Diagnostic?.Code );
	}
}
