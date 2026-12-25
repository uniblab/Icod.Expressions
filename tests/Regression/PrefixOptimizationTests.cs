using System.Text;
using Icod.CommandFramework.RegularExpressions;
using Icod.CommandFramework.Text;
using Xunit;

namespace Icod.Expressions.Tests.Regression;

public sealed class PrefixOptimizationTests {
	[Theory]
	[InlineData( false, @"a\?b", "b", 0, "b" )]
	[InlineData( false, @"a\?b", "bab", 0, "b" )]
	[InlineData( false, @"a\?b", "ab", 0, "ab" )]
	[InlineData( false, @"ab\?", "a", 0, "a" )]
	[InlineData( false, @"a\?", "", 0, "" )]
	[InlineData( false, @"a\?", "ba", 0, "" )]
	[InlineData( false, @"a\+\?b", "b", 0, "b" )]
	[InlineData( false, @"a\?b", "😀bab", 2, "b" )]
	[InlineData( false, @"a\?b", "ébab", 1, "b" )]
	[InlineData( true, "a+?b", "b", 0, "b" )]
	[InlineData( true, "a+?b", "bab", 0, "b" )]
	[InlineData( true, "a+*b", "b", 0, "b" )]
	[InlineData( true, "a+{0,1}b", "bab", 0, "b" )]
	[InlineData( true, "a+?b", "😀bab", 2, "b" )]
	public async Task OptionalPrefixesPreserveEarliestStart(
		bool extended, string pattern, string input, int index, string expected
	) {
		var expression = Compile( extended, pattern );
		AssertText( expression.Match( input ), index, expected );
		AssertText( await expression.MatchAsync( input ), index, expected );
		var prepared = Assert.IsAssignableFrom<IPreparedCompiledRegularExpression>( expression );
		AssertText( prepared.MatchPrepared( PreparedRegexInput.Prepare( input ), new RegularExpressionMatchOptions() ), index, expected );

		var bytes = Encoding.UTF8.GetBytes( input );
		var byteIndex = Encoding.UTF8.GetByteCount( input.AsSpan( 0, index ) );
		var expectedBytes = Encoding.UTF8.GetBytes( expected );
		foreach ( var decoding in new[] { TextDecodingMode.Bytes, TextDecodingMode.Utf8 } ) {
			var options = new RegularExpressionInputOptions { DecodingMode = decoding };
			AssertBytes( expression.Match( bytes, options ), byteIndex, expectedBytes );
			AssertBytes( await expression.MatchAsync( bytes, options ), byteIndex, expectedBytes );
			var owned = RegularExpressionPreparedByteInput.Prepare( bytes, options );
			AssertBytes( expression.Match( owned ), byteIndex, expectedBytes );
			AssertBytes( await expression.MatchAsync( owned ), byteIndex, expectedBytes );
		}
	}

	[Theory]
	[InlineData( false, @"a\?" )]
	[InlineData( false, @"ab\?" )]
	[InlineData( false, @"a\?b" )]
	[InlineData( false, @"ab\?a" )]
	[InlineData( false, @"a\+\?b" )]
	[InlineData( true, "a+?b" )]
	[InlineData( true, "a+*b" )]
	[InlineData( true, "a+{0,1}b" )]
	[InlineData( false, @"a\{0,1\}" )]
	[InlineData( false, @"ab\{0,1\}" )]
	[InlineData( false, @"a\{0,1\}b" )]
	[InlineData( false, @"ab\{0,1\}a" )]
	[InlineData( true, "a?" )]
	[InlineData( true, "ab?" )]
	[InlineData( true, "a?b" )]
	[InlineData( true, "ab?a" )]
	public void SearchesAgreeWithEveryStartPosition( bool extended, string pattern ) {
		var expression = Compile( extended, pattern );
		var limited = Compile( extended, pattern, 100_000 );
		foreach ( var input in Subjects() ) {
			RegularExpressionMatch? expected = null;
			for ( var start = 0; start <= input.Length; start++ ) {
				var anchored = expression.Match( input, new() { StartIndex = start, RequireMatchAtStart = true } );
				Assert.True( anchored.IsSuccess );
				if ( anchored.IsMatch ) {
					expected = anchored.Match;
					break;
				}
			}
			var actual = expression.Match( input );
			Assert.True( actual.IsSuccess );
			Assert.Equal( expected is not null, actual.IsMatch );
			Assert.Equal( expected?.Index, actual.Match?.Index );
			Assert.Equal( expected?.Value, actual.Match?.Value );
			var bounded = limited.Match( input );
			Assert.True( bounded.IsSuccess );
			Assert.Equal( expected?.Index, bounded.Match?.Index );
			Assert.Equal( expected?.Value, bounded.Match?.Value );
		}
	}

	[Theory]
	[InlineData( false, @"a\?\(b\)", "😀bab", 2 )]
	[InlineData( true, "a+?(b)", "😀bab", 2 )]
	public void SearchOffsetsPreserveCaptures( bool extended, string pattern, string input, int start ) {
		var expression = Compile( extended, pattern );
		var result = expression.Match( input, new() { StartIndex = start } );
		AssertText( result, start, "b" );
		var capture = Assert.Single( result.Match!.Captures );
		Assert.True( capture.Success );
		Assert.Equal( start, capture.Index );
		Assert.Equal( "b", capture.Value );
		var bytes = Encoding.UTF8.GetBytes( input );
		var offset = Encoding.UTF8.GetByteCount( input.AsSpan( 0, start ) );
		var options = new RegularExpressionByteMatchOptions { StartByteOffset = offset };
		foreach ( var match in new[] {
			expression.Match( bytes, matchOptions: options ),
			expression.Match( RegularExpressionPreparedByteInput.Prepare( bytes ), options )
		} ) {
			AssertBytes( match, offset, [(byte)'b'] );
			var byteCapture = Assert.Single( match.Match!.Captures );
			Assert.True( byteCapture.Success );
			Assert.Equal( offset, byteCapture.ByteIndex );
			Assert.Equal( new byte[] { (byte)'b' }, byteCapture.Value.ToArray() );
		}
	}

	private static ICompiledRegularExpression Compile( bool extended, string pattern, int limit = int.MaxValue ) {
		IRegularExpressionProvider provider = extended
			? new GnuExtendedRegularExpressionProvider( PosixCLocaleRegularExpressionCharacterClassProvider.Instance )
			: new GnuBasicRegularExpressionProvider( PosixCLocaleRegularExpressionCharacterClassProvider.Instance );
		var options = ( extended ? RegularExpressionOptions.GnuExtendedCompatibility : new RegularExpressionOptions() )
			with { MaximumMatchStates = limit };
		var compiled = provider.Compile( pattern, options );
		Assert.True( compiled.IsSuccess, compiled.Diagnostic?.Message );
		return compiled.Expression!;
	}

	private static IEnumerable<string> Subjects() {
		for ( var length = 0; length <= 5; length++ ) {
			for ( var bits = 0; bits < ( 1 << length ); bits++ ) {
				var characters = new char[length];
				for ( var index = 0; index < length; index++ ) {
					characters[index] = ( bits & ( 1 << index ) ) == 0 ? 'a' : 'b';
				}
				yield return new string( characters );
			}
		}
	}

	private static void AssertText( RegularExpressionMatchResult result, int index, string expected ) {
		Assert.True( result.IsSuccess );
		Assert.True( result.IsMatch );
		Assert.Equal( index, result.Match!.Index );
		Assert.Equal( expected.Length, result.Match.Length );
		Assert.Equal( expected, result.Match.Value );
	}

	private static void AssertBytes( RegularExpressionByteMatchResult result, int index, byte[] expected ) {
		Assert.True( result.IsSuccess );
		Assert.True( result.IsMatch );
		Assert.Equal( index, result.Match!.ByteIndex );
		Assert.Equal( expected.Length, result.Match.ByteLength );
		Assert.Equal( expected, result.Match.Value.ToArray() );
	}
}
