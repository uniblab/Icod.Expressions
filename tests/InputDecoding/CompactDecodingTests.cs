using System.Text;
using Icod.CommandFramework.RegularExpressions;
using Icod.CommandFramework.Text;
using Icod.Expressions.Internal.Text;
using Icod.Expressions.Tests.Regression;
using Xunit;
using static Icod.Expressions.Tests.Conformance.PosixMatchAssertions;

namespace Icod.Expressions.Tests.InputDecoding;

public sealed class CompactDecodingTests {
	[Theory]
	[InlineData( "ascii" )]
	[InlineData( "bmp" )]
	[InlineData( "unpaired" )]
	[InlineData( "utf8" )]
	[InlineData( "raw" )]
	[InlineData( "replace" )]
	[InlineData( "preserve" )]
	public void OneToOneSourcesAvoidRedundantStorage( string kind ) {
		const int length = 8192;
		var text = new string( kind switch { "bmp" => '界', "unpaired" => '\ud800', _ => 'x' }, length );
		var bytes = kind == "utf8" ? Encoding.UTF8.GetBytes( text ) : Enumerable.Repeat( (byte)0xff, length ).ToArray();
		var options = new RegularExpressionInputOptions {
			DecodingMode = kind == "raw" ? TextDecodingMode.Bytes : TextDecodingMode.Utf8,
			InvalidEncodingPolicy = kind == "replace" ? InvalidEncodingPolicy.Replace : InvalidEncodingPolicy.PreserveBytes
		};
		var isText = kind is "ascii" or "bmp" or "unpaired";
		var expected = kind switch {
			"bmp" => '界', "raw" => 255, "preserve" => 0xf00ff,
			"unpaired" or "replace" => Rune.ReplacementChar.Value, _ => 'x'
		};

		DecodedInput Decode() => isText ? DecodedInput.Decode( text, default ) : DecodedInput.Decode( bytes, options, default );
		DecodedInput Prepare() => isText ? PreparedInput.Prepare( text ).Decoded : PreparedInput.Prepare( bytes, options ).Decoded;
		// One scalar per unit, optional preserved-byte flags and the prepared byte snapshot.
		var budget = ( sizeof( int ) + ( kind == "preserve" ? 1 : 0 ) ) * length + 2048;
		Check( Decode, budget );
		Check( Prepare, budget + ( isText ? 0 : length ) );

		void Check( Func<DecodedInput> create, int allowance ) {
			_ = create();
			var before = GC.GetAllocatedBytesForCurrentThread();
			var input = create();
			var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
			Assert.Equal( length, input.Length );
			Assert.Equal( expected, input[ length - 1 ].Value );
			Assert.Equal( kind == "preserve", input.IsOpaque( length - 1 ) );
			Assert.True( allocated <= allowance, $"Decoding {kind} allocated {allocated} bytes, expected at most {allowance}." );
		}
	}

	[Theory]
	[InlineData( 0 )]
	[InlineData( 1 )]
	[InlineData( 4095 )]
	[InlineData( 4096 )]
	[InlineData( 4097 )]
	[InlineData( 8192 )]
	public void FirstWideUnitKeepsBoundariesBeforeAndAfterIt( int length ) {
		var prefix = new string( 'x', length );
		var text = String.Concat( prefix, "😀aé\0" );
		var utf16 = DecodedInput.Decode( text, default );
		var bytes = Encoding.UTF8.GetBytes( String.Concat( "!", text, "!" ) );
		var utf8 = DecodedInput.Decode( bytes.AsMemory( 1, bytes.Length - 2 ), new(), default );
		AssertMapping( utf16, length, [2, 1, 1, 1] );
		AssertMapping( utf8, length, [4, 1, 2, 1] );
		Assert.Equal( new Rune( 0x1f600 ), utf16[length] );
		Assert.Equal( utf16[length], utf8[length] );
	}

	[Theory]
	[MemberData( nameof( SearchAssertions.Syntaxes ), MemberType = typeof( SearchAssertions ) )]
	public async Task CapturesCrossTheFirstWideUnitOnEverySurface( string syntax, bool bare ) {
		var expression = SearchAssertions.Compile( syntax, bare ? "x(.)x" : @"x\(.\)x" );
		const string text = "pppx😀xé";
		var options = new RegularExpressionMatchOptions { StartIndex = 3 };
		var preparedText = RegularExpressionPreparedStringInput.Prepare( text );
		AssertSpans( [[3, 7], [4, 6]], TextSpans( expression.Match( text, options ) ) );
		AssertSpans( [[3, 7], [4, 6]], TextSpans( await expression.MatchAsync( preparedText, options ) ) );
		Assert.Equal( RegularExpressionDiagnosticCode.InvalidStartIndex,
			expression.Match( preparedText, new() { StartIndex = 5 } ).Diagnostic?.Code );

		var bytes = Encoding.UTF8.GetBytes( String.Concat( "#", text, "#" ) );
		var slice = bytes.AsMemory( 1, bytes.Length - 2 );
		var preparedBytes = RegularExpressionPreparedByteInput.Prepare( slice );
		var search = new RegularExpressionByteMatchOptions { StartByteOffset = 3 };
		AssertSpans( [[3, 9], [4, 8]], ByteSpans( expression.Match( slice, matchOptions: search ) ) );
		Array.Clear( bytes );
		AssertSpans( [[3, 9], [4, 8]], ByteSpans( await expression.MatchAsync( preparedBytes, search ) ) );
		Assert.Equal( RegularExpressionDiagnosticCode.InvalidStartByteOffset,
			expression.Match( preparedBytes, new RegularExpressionByteMatchOptions { StartByteOffset = 7 } ).Diagnostic?.Code );
	}

	[Theory]
	[InlineData( InvalidEncodingPolicy.PreserveBytes )]
	[InlineData( InvalidEncodingPolicy.Replace )]
	public void MalformedBytesOnBothSidesOfWideScalarsRetainTheirIdentity( InvalidEncodingPolicy policy ) {
		byte[] source = [0xff, 0x61, 0xff, .. "\U000f00ff"u8, 0xff, .. "é"u8, 0xe2, 0x82, 0xff];
		var options = new RegularExpressionInputOptions { InvalidEncodingPolicy = policy };
		var input = DecodedInput.Decode( source.AsMemory( 1, source.Length - 2 ), options, default );
		AssertMapping( input, 0, [1, 1, 4, 1, 2, 1, 1] );
		Assert.Equal( 0xf00ff, input[2].Value );
		Assert.False( input.IsOpaque( 2 ) );
		var preserve = policy == InvalidEncodingPolicy.PreserveBytes;
		foreach ( var i in new[] { 1, 3, 5, 6 } ) {
			Assert.Equal( preserve, input.IsOpaque( i ) );
			var original = input.ByteSource.Span[ input.GetSourceIndex( i ) ];
			Assert.Equal( preserve ? 0xf0000 + original : Rune.ReplacementChar.Value, input[i].Value );
		}
	}

	[Fact]
	public void LateFirstWideUnitDoesNotAllocateAPrefixMap() {
		const int length = 8192;
		var text = String.Concat( new string( 'x', length ), "😀" );
		var bytes = Encoding.UTF8.GetBytes( text );
		var options = new RegularExpressionInputOptions();
		Check( () => DecodedInput.Decode( text, default ) );
		Check( () => DecodedInput.Decode( bytes, options, default ) );

		static void Check( Func<DecodedInput> create ) {
			_ = create();
			var before = GC.GetAllocatedBytesForCurrentThread();
			var input = create();
			var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
			Assert.Equal( length + 1, input.Length );
			Assert.Equal( 0x1f600, input[length].Value );
			// Allow source-sized and trimmed scalar buffers, but no full boundary table.
			Assert.True( allocated < 2 * sizeof( int ) * length + 2048, $"Late wide unit allocated {allocated} bytes." );
		}
	}

	[Fact]
	public void OneToOneBoundariesRejectInvalidOffsetsWithoutWrapping() {
		var text = DecodedInput.Decode( "a\ud800z", default );
		var bytes = DecodedInput.Decode( "abc"u8.ToArray(), new(), default );
		var raw = DecodedInput.Decode( new byte[] { 255, 0, 128 }, new() { DecodingMode = TextDecodingMode.Bytes }, default );
		foreach ( var input in new[] { text, bytes, raw } ) { AssertMapping( input, 3, [] ); }
	}

	[Theory]
	[InlineData( "\U000f00ff", 4, 8 )]
	[InlineData( "x\U000f00ff", 3, 8 )]
	[InlineData( "\U000f00ffy", 4, 9 )]
	[InlineData( "x\U000f00ffy", 3, 9 )]
	public void PreservedBytesNeverSupplyTheFirstOrLaterLiteralUnits( string pattern, int start, int end ) {
		byte[] subject = [120, 255, 121, .. "x\U000f00ffy"u8];
		var expression = SearchAssertions.Compile( "ERE", pattern );
		var prepared = RegularExpressionPreparedByteInput.Prepare( subject );
		AssertSpans( [[start, end]], ByteSpans( expression.Match( subject ) ) );
		AssertSpans( [[start, end]], ByteSpans( expression.Match( prepared ) ) );
		AssertSpans( [], ByteSpans( expression.Match( prepared, new RegularExpressionByteMatchOptions {
			StartByteOffset = pattern[0] == 'x' ? 0 : 1, RequireMatchAtStart = true
		} ) ) );
	}

	private static void AssertMapping( DecodedInput input, int prefix, int[] widths ) {
		Assert.Equal( prefix + widths.Length, input.Length );
		var offset = 0;
		for ( var i = 0; i <= input.Length; i++ ) {
			Assert.True( input.TryGetUnitIndex( offset, out var unit ) );
			Assert.Equal( i, unit );
			Assert.Equal( offset, input.GetSourceIndex( i ) );
			if ( i == input.Length ) { break; }
			var width = i < prefix ? 1 : widths[i - prefix];
			for ( var j = 1; j < width; j++ ) {
				Assert.False( input.TryGetUnitIndex( offset + j, out var split ) );
				Assert.Equal( -1, split );
			}
			offset += width;
		}
		foreach ( var bad in new[] { Int32.MinValue, -1, offset + 1, Int32.MaxValue } ) {
			Assert.False( input.TryGetUnitIndex( bad, out var invalid ) );
			Assert.Equal( -1, invalid );
		}
	}
}
