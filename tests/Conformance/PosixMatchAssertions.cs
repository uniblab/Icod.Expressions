using System.Text;
using Icod.CommandFramework.RegularExpressions;
using Icod.CommandFramework.Text;
using Icod.Expressions.Conformance;
using Xunit;

namespace Icod.Expressions.Tests.Conformance;

internal static class PosixMatchAssertions {
	internal static async Task AssertSurfaces( ICompiledRegularExpression expression, string input, int[][] expected, int start = 0, bool atStart = false ) {
		var textSearch = start == 0 && !atStart ? null : new RegularExpressionMatchOptions { StartIndex = start, RequireMatchAtStart = atStart };
		var byteSearch = start == 0 && !atStart ? null : new RegularExpressionByteMatchOptions { StartByteOffset = start, RequireMatchAtStart = atStart };
		AssertSpans( expected, TextSpans( expression.Match( input, textSearch ) ) );
		AssertSpans( expected, TextSpans( await expression.MatchAsync( input, textSearch ) ) );
		var prepared = RegularExpressionPreparedStringInput.Prepare( input );
		AssertSpans( expected, TextSpans( expression.Match( prepared, textSearch ) ) );
		AssertSpans( expected, TextSpans( await expression.MatchAsync( prepared, textSearch ) ) );
		var bytes = Encoding.ASCII.GetBytes( input );
		foreach ( var mode in new[] { TextDecodingMode.Bytes, TextDecodingMode.Utf8 } ) {
			var options = new RegularExpressionInputOptions { DecodingMode = mode };
			AssertSpans( expected, ByteSpans( expression.Match( bytes, options, byteSearch ) ) );
			AssertSpans( expected, ByteSpans( await expression.MatchAsync( bytes, options, byteSearch ) ) );
			var owned = RegularExpressionPreparedByteInput.Prepare( bytes, options );
			AssertSpans( expected, ByteSpans( expression.Match( owned, byteSearch ) ) );
			AssertSpans( expected, ByteSpans( await expression.MatchAsync( owned, byteSearch ) ) );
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
