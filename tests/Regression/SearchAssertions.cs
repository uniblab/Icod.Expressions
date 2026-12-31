using Icod.CommandFramework.RegularExpressions;
using Icod.Expressions.Gnu;
using Icod.Expressions.Gnu.Conformance;
using Xunit;

namespace Icod.Expressions.Tests.Regression;

internal static class SearchAssertions {
	internal static ICompiledRegularExpression Compile( string syntax, string pattern, int limit = int.MaxValue ) {
		var result = syntax switch {
			"BRE" => Bre.Provider.Default.Compile( pattern, new() { MaximumMatchStates = limit } ),
			"ERE" => Ere.Provider.Default.Compile( pattern, new() { MaximumMatchStates = limit } ),
			_ => GnuRegularExpressionProvider.Default.Compile( pattern,
				GnuProfileCaptureCases.Profile( syntax ) with { MaximumMatchStates = limit } )
		};
		Assert.True( result.IsSuccess, result.Diagnostic?.Message );
		return result.Expression!;
	}

	// Inputs, preparation and JIT warmup are outside the measured search. Allow
	// generous room for decoding, but no state frontier for every candidate start.
	internal static void AssertCheapMiss( Func<bool> missed, long allowance ) {
		Assert.True( missed() );
		var before = GC.GetAllocatedBytesForCurrentThread();
		var success = missed();
		var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
		Assert.True( success );
		Assert.True( allocated <= allowance, $"The failed search allocated {allocated} bytes." );
	}
}
