using System.Text;
using Icod.CommandFramework.RegularExpressions;
using Icod.CommandFramework.Text;
using Icod.Expressions.Internal.Text;
using Xunit;

namespace Icod.Expressions.Tests.Text;

public sealed class DecodedInputTests {
	[Fact]
	public void EmptySourcesHaveOneBoundary() {
		AssertBoundaries( DecodedInput.Decode( string.Empty, default ), 0 );
		AssertBoundaries( DecodedInput.Decode( ReadOnlyMemory<byte>.Empty, new(), default ), 0 );
		AssertBoundaries( PreparedInput.Prepare( ReadOnlyMemory<byte>.Empty, new() { DecodingMode = TextDecodingMode.Bytes } ).Decoded, 0 );
	}

	[Fact]
	public void TextMapsSurrogatePairsAndRetainsUnpairedCodeUnits() {
		const string source = "a😀\ud800é\udc00";
		var input = DecodedInput.Decode( source, default );
		Assert.Same( source, input.TextSource );
		AssertBoundaries( input, 0, 1, 3, 4, 5, 6 );
		Assert.Equal( 0x1f600, input[ 1 ].Value );
		Assert.Equal( Rune.ReplacementChar, input[ 2 ] );
		Assert.Equal( Rune.ReplacementChar, input[ 4 ] );
		Assert.False( input.IsOpaque( 2 ) );
	}

	[Fact]
	public void Utf8MapsEveryWidthRelativeToTheSuppliedSlice() {
		ReadOnlyMemory<byte> source = "##a¢€😀\0!"u8.ToArray().AsMemory( 2, 11 );
		var input = DecodedInput.Decode( source, new(), default );
		Assert.Equal( source, input.ByteSource );
		AssertBoundaries( input, 0, 1, 3, 6, 10, 11 );
		Assert.Equal( 0x1f600, input[ 3 ].Value );
		Assert.Equal( 0, input[ 4 ].Value );
	}

	[Fact]
	public void RawBytesAreIndependentNonOpaqueUnits() {
		var bytes = Enumerable.Range( 0, 256 ).Select( value => (byte)value ).ToArray();
		var input = DecodedInput.Decode( bytes, new() {
			DecodingMode = TextDecodingMode.Bytes, InvalidEncodingPolicy = InvalidEncodingPolicy.Throw
		}, default );
		AssertBoundaries( input, Enumerable.Range( 0, 257 ).ToArray() );
		for ( var i = 0; i < bytes.Length; i++ ) {
			Assert.Equal( i, input[ i ].Value );
			Assert.False( input.IsOpaque( i ) );
		}
	}

	[Fact]
	public void PreservedBytesStayDistinctFromPrivateUseScalars() {
		byte[] bytes = [ 0x80, .. "\U000F0080"u8, 0xe2, 0x82 ];
		var input = DecodedInput.Decode( bytes, new(), default );
		AssertBoundaries( input, 0, 1, 5, 6, 7 );
		Assert.True( input.IsOpaque( 0 ) );
		Assert.False( input.IsOpaque( 1 ) );
		Assert.Equal( 0xf0080, input[ 1 ].Value );
		Assert.True( input.IsOpaque( 2 ) );
		Assert.True( input.IsOpaque( 3 ) );
	}

	[Fact]
	public void ReplacementAdvancesOneByteAtATime() {
		byte[] bytes = [ 0xe2, 0x82, .. "é"u8 ];
		var input = DecodedInput.Decode( bytes, new() { InvalidEncodingPolicy = InvalidEncodingPolicy.Replace }, default );
		AssertBoundaries( input, 0, 1, 2, 4 );
		for ( var i = 0; i < 2; i++ ) {
			Assert.Equal( Rune.ReplacementChar, input[ i ] );
			Assert.False( input.IsOpaque( i ) );
		}
		Assert.Equal( new Rune( 'é' ), input[ 2 ] );
	}

	[Fact]
	public void ThrowReportsFirstInvalidByteInSlice() {
		byte[] source = [ 0xff, .. "é"u8, 0xed, 0xa0, 0x80 ];
		var exception = Assert.Throws<DecoderFallbackException>( () =>
			DecodedInput.Decode( source.AsMemory( 1 ), new() { InvalidEncodingPolicy = InvalidEncodingPolicy.Throw }, default )
		);
		Assert.Equal( 2, exception.Index );
		Assert.Equal( new byte[] { 0xed }, exception.BytesUnknown );
	}

	[Fact]
	public void PreparationOwnsBytesAndReusesImmutableText() {
		const string text = "a😀";
		var bytes = Encoding.UTF8.GetBytes( text );
		var input = PreparedInput.Prepare( bytes );
		Array.Clear( bytes );
		Assert.False( input.IsText );
		Assert.Equal( text, Encoding.UTF8.GetString( input.Decoded.ByteSource.Span ) );
		AssertBoundaries( input.Decoded, 0, 1, 5 );
		var prepared = PreparedInput.Prepare( text );
		Assert.True( prepared.IsText );
		Assert.Same( text, prepared.Decoded.TextSource );
		AssertBoundaries( prepared.Decoded, 0, 1, 3 );
	}

	[Fact]
	public void CancellationPrecedesDecoding() {
		using var cancellation = new CancellationTokenSource();
		cancellation.Cancel();
		var token = cancellation.Token;
		Assert.ThrowsAny<OperationCanceledException>( () => DecodedInput.Decode( "a", token ) );
		Assert.ThrowsAny<OperationCanceledException>( () =>
			DecodedInput.Decode( new byte[] { 0xff }, new() { InvalidEncodingPolicy = InvalidEncodingPolicy.Throw }, token )
		);
		Assert.ThrowsAny<OperationCanceledException>( () =>
			DecodedInput.Decode( new byte[] { 0xff }, new() { DecodingMode = TextDecodingMode.Bytes }, token )
		);
	}

	[Fact]
	public void AsciiPredicatesAndCaseMappingsAreBounded() {
		for ( var i = 0; i <= byte.MaxValue; i++ ) {
			var ch = (char)i;
			Assert.Equal( char.IsAsciiLetter( ch ), AsciiCharacter.IsLetter( i ) );
			Assert.Equal( char.IsAsciiDigit( ch ), AsciiCharacter.IsDigit( i ) );
			Assert.Equal( char.IsAsciiHexDigit( ch ), AsciiCharacter.IsHexDigit( i ) );
			Assert.Equal( ch < 128 ? (int)char.ToUpperInvariant( ch ) : i, AsciiCharacter.ToUpper( i ) );
			Assert.Equal( ch < 128 ? (int)char.ToLowerInvariant( ch ) : i, AsciiCharacter.ToLower( i ) );
		}
		foreach ( var scalar in new[] { 0x130, 0x212a, 0xff21, 0x10428, 0x10ffff } ) {
			Assert.False( AsciiCharacter.IsLetter( scalar ) );
			Assert.False( AsciiCharacter.IsDigit( scalar ) );
			Assert.False( AsciiCharacter.IsHexDigit( scalar ) );
			Assert.Equal( scalar, AsciiCharacter.ToUpper( scalar ) );
			Assert.Equal( scalar, AsciiCharacter.ToLower( scalar ) );
		}
	}

	private static void AssertBoundaries( DecodedInput input, params int[] offsets ) {
		Assert.Equal( offsets.Length - 1, input.Length );
		for ( var i = 0; i < offsets.Length; i++ ) {
			Assert.Equal( offsets[ i ], input.GetSourceIndex( i ) );
		}
		for ( var offset = -1; offset <= offsets[ ^1 ] + 1; offset++ ) {
			var expected = Array.IndexOf( offsets, offset );
			Assert.Equal( expected >= 0, input.TryGetUnitIndex( offset, out var unit ) );
			Assert.Equal( expected, unit );
		}
	}
}
