using System.Text;
using Icod.CommandFramework.RegularExpressions;
using Icod.CommandFramework.Text;
using Icod.Expressions.Conformance;
using Icod.Expressions.Gnu;
using Icod.Expressions.Gnu.Conformance;
using Xunit;

namespace Icod.Expressions.Tests.Regression;

internal static class SearchAssertions {
	public static IEnumerable<object[]> Syntaxes() {
		yield return ["BRE", false];
		yield return ["ERE", true];
		foreach ( var profile in CByteDomainCases.Profiles ) { yield return [profile.Name, profile.BareGroups]; }
	}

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

	internal static void AssertCheapAcrossInputs( ICompiledRegularExpression expression, string text ) {
		var prepared = RegularExpressionPreparedStringInput.Prepare( text );
		var bytes = Encoding.UTF8.GetBytes( text );
		AssertCheapMiss( () => expression.Match( text ) is { IsSuccess: true, IsMatch: false }, 64 * 1024 );
		AssertCheapMiss( () => expression.Match( prepared ) is { IsSuccess: true, IsMatch: false }, 8192 );
		foreach ( var mode in new[] { TextDecodingMode.Bytes, TextDecodingMode.Utf8 } ) {
			var options = new RegularExpressionInputOptions { DecodingMode = mode };
			var owned = RegularExpressionPreparedByteInput.Prepare( bytes, options );
			AssertCheapMiss( () => expression.Match( bytes, options ) is { IsSuccess: true, IsMatch: false }, 64 * 1024 );
			AssertCheapMiss( () => expression.Match( owned ) is { IsSuccess: true, IsMatch: false }, 8192 );
		}
	}

	internal static void AssertCheapMiss( Func<bool> missed, long allowance ) {
		var bytes = MeasureSearchAllocations( missed );
		Assert.True( bytes.Median <= allowance,
			$"The failed search allocated {bytes} bytes (min, median, max). Expected a median of at most {allowance}." );
	}

	// One outlier must not decide the allocation check. Validate every search,
	// including the warmup, with the assertion outside the measured interval.
	internal static (long Minimum, long Median, long Maximum) MeasureSearchAllocations( Func<bool> search ) {
		Assert.True( search() );
		Span<long> samples = stackalloc long[3];
		for ( var i = 0; i < samples.Length; i++ ) {
			var before = GC.GetAllocatedBytesForCurrentThread();
			var success = search();
			samples[i] = GC.GetAllocatedBytesForCurrentThread() - before;
			Assert.True( success );
		}
		samples.Sort();
		return (samples[0], samples[1], samples[2]);
	}
}
