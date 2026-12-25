using System.Text;
using Icod.CommandFramework.RegularExpressions;
using Icod.CommandFramework.Text;
using Icod.Expressions.Conformance;
using Xunit;

namespace Icod.Expressions.Tests.Conformance;

internal static class PosixMatchAssertions {
	internal static async Task AssertSurfaces( ICompiledRegularExpression expression, string input, int[][] expected ) {
		AssertSpans( expected, TextSpans( expression.Match( input ) ) );
		AssertSpans( expected, TextSpans( await expression.MatchAsync( input ) ) );
		var prepared = Assert.IsAssignableFrom<IPreparedCompiledRegularExpression>( expression );
		AssertSpans( expected, TextSpans( prepared.MatchPrepared( PreparedRegexInput.Prepare( input ), new RegularExpressionMatchOptions() ) ) );
		var bytes = Encoding.ASCII.GetBytes( input );
		foreach ( var mode in new[] { TextDecodingMode.Bytes, TextDecodingMode.Utf8 } ) {
			var options = new RegularExpressionInputOptions { DecodingMode = mode };
			AssertSpans( expected, ByteSpans( expression.Match( bytes, options ) ) );
			AssertSpans( expected, ByteSpans( await expression.MatchAsync( bytes, options ) ) );
			var owned = RegularExpressionPreparedByteInput.Prepare( bytes, options );
			AssertSpans( expected, ByteSpans( expression.Match( owned ) ) );
			AssertSpans( expected, ByteSpans( await expression.MatchAsync( owned ) ) );
		}
	}

	internal static void AssertSpans( int[][] expected, int[][] observed ) =>
		Assert.True( PosixAnchorCorpus.SameSpans( expected, observed ),
			$"Expected {System.Text.Json.JsonSerializer.Serialize( expected )}, got {System.Text.Json.JsonSerializer.Serialize( observed )}." );

	internal static int[][] TextSpans( RegularExpressionMatchResult result ) {
		Assert.True( result.IsSuccess, result.Diagnostic?.Message );
		return result.Match is not { } match ? [] : [
			[match.Index, match.Index + match.Length],
			..match.Captures.Select( c => c.Success ? new[] { c.Index, c.Index + c.Length } : [-1, -1] )
		];
	}

	internal static int[][] ByteSpans( RegularExpressionByteMatchResult result ) {
		Assert.True( result.IsSuccess, result.Diagnostic?.Message );
		return result.Match is not { } match ? [] : [
			[match.ByteIndex, match.ByteIndex + match.ByteLength],
			..match.Captures.Select( c => c.Success ? new[] { c.ByteIndex, c.ByteIndex + c.ByteLength } : [-1, -1] )
		];
	}
}
