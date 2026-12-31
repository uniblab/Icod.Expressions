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
