using System.Buffers;
using System.Globalization;
using System.Text;
using Icod.CommandFramework.RegularExpressions;
using Icod.CommandFramework.Text;

namespace Icod.Expressions.Internal.Text;

/// <summary>
/// Provides decoded matching units and an exact mapping back to the authoritative source representation.
/// </summary>
internal sealed class DecodedInput {
	private const int PreservedInvalidByteRuneBase = 0xF0000;
	private readonly Rune[] runes;
	private readonly bool[]? opaqueUnits;
	// The first mapped offset is also its unit index. Earlier boundaries are identical.
	private readonly int[]? sourceIndices;

	private DecodedInput(
		string? textSource,
		ReadOnlyMemory<byte> byteSource,
		Rune[] runes,
		int count,
		List<int>? indices = null,
		bool[]? opaqueUnits = null
	) {
		// Prepared inputs keep only the occupied units, even for four-byte scalars.
		if ( count < runes.Length ) {
			Array.Resize( ref runes, count );
			if ( opaqueUnits is not null ) { Array.Resize( ref opaqueUnits, count ); }
		}
		TextSource = textSource;
		ByteSource = byteSource;
		this.runes = runes;
		this.opaqueUnits = opaqueUnits;
		sourceIndices = indices?.ToArray();
	}

	/// <summary>Gets the authoritative string source for string matching.</summary>
	internal string? TextSource { get; }

	/// <summary>Gets the authoritative byte source for byte-preserving matching.</summary>
	internal ReadOnlyMemory<byte> ByteSource { get; }

	/// <summary>Gets the decoded matching-unit count.</summary>
	internal int Length => runes.Length;

	/// <summary>Gets one decoded matching unit.</summary>
	internal Rune this[ int index ] => runes[ index ];

	/// <summary>Gets whether one unit represents an opaque malformed source byte.</summary>
	internal bool IsOpaque( int index ) => opaqueUnits is not null && opaqueUnits[ index ];

	/// <summary>Gets the source UTF-16 index or byte offset for a matching-unit boundary.</summary>
	internal int GetSourceIndex( int unitIndex ) {
		if ( sourceIndices is null || unitIndex <= sourceIndices[0] ) { return unitIndex; }
		return sourceIndices[ unitIndex - sourceIndices[0] ];
	}

	/// <summary>Attempts to map an exact source boundary to a matching-unit index.</summary>
	internal bool TryGetUnitIndex( int sourceIndex, out int unitIndex ) {
		if ( sourceIndex < 0 || sourceIndex > ( sourceIndices?[^1] ?? Length ) ) {
			unitIndex = -1;
			return false;
		}
		if ( sourceIndices is null || sourceIndex <= sourceIndices[0] ) {
			unitIndex = sourceIndex;
			return true;
		}
		var result = Array.BinarySearch( sourceIndices, sourceIndex );
		unitIndex = result < 0 ? -1 : sourceIndices[0] + result;
		return unitIndex >= 0;
	}

	// A wide scalar consumes at least two positions, leaving room for both
	// ends of that scalar and the remaining one-to-one boundaries.
	private static List<int> BeginMapping( int length, int start ) => new( length - start ) { start };

	/// <summary>Decodes a string into Unicode-scalar matching units while retaining UTF-16 boundaries.</summary>
	internal static DecodedInput Decode( string source, CancellationToken cancellationToken ) {
		var runes = new Rune[ source.Length ];
		List<int>? indices = null;
		var count = 0;
		// Until the first surrogate, UTF-16 and matching units advance together.
		while ( count < source.Length ) {
			cancellationToken.ThrowIfCancellationRequested();
			if ( !Rune.TryCreate( source[count], out runes[count] ) ) { break; }
			count++;
		}
		var utf16Index = count;
		while ( utf16Index < source.Length ) {
			cancellationToken.ThrowIfCancellationRequested();
			var status = Rune.DecodeFromUtf16( source.AsSpan( utf16Index ), out var value, out var consumed );
			if ( status != OperationStatus.Done ) {
				value = Rune.ReplacementChar;
				consumed = 1;
			}
			runes[count++] = value;
			if ( consumed > 1 ) { indices ??= BeginMapping( source.Length, utf16Index ); }
			utf16Index += consumed;
			indices?.Add( utf16Index );
		}
		return new( source, ReadOnlyMemory<byte>.Empty, runes, count, indices );
	}

	/// <summary>Decodes authoritative bytes according to the explicit byte/text policy.</summary>
	internal static DecodedInput Decode(
		ReadOnlyMemory<byte> source,
		RegularExpressionInputOptions options,
		CancellationToken cancellationToken
	) {
		var span = source.Span;
		var runes = new Rune[ span.Length ];
		var raw = options.DecodingMode == TextDecodingMode.Bytes;
		var count = 0;
		// Raw bytes and the initial ASCII run of UTF-8 need only widening.
		while ( count < span.Length && ( raw || span[count] < 0x80 ) ) {
			cancellationToken.ThrowIfCancellationRequested();
			runes[count] = new Rune( span[count] );
			count++;
		}

		List<int>? indices = null;
		bool[]? opaqueUnits = null;
		var byteIndex = count;
		while ( byteIndex < span.Length ) {
			cancellationToken.ThrowIfCancellationRequested();
			var status = Rune.DecodeFromUtf8( span[ byteIndex.. ], out var value, out var consumed );
			if ( status != OperationStatus.Done ) {
				// The policy consumes one invalid byte even for a truncated sequence.
				consumed = 1;
				var invalidByte = span[ byteIndex ];
				switch ( options.InvalidEncodingPolicy ) {
					case InvalidEncodingPolicy.PreserveBytes:
						value = new Rune( PreservedInvalidByteRuneBase + invalidByte );
						opaqueUnits ??= new bool[ span.Length ];
						opaqueUnits[count] = true;
						break;
					case InvalidEncodingPolicy.Replace:
						value = Rune.ReplacementChar;
						break;
					case InvalidEncodingPolicy.Throw:
						throw new DecoderFallbackException(
							string.Concat(
								"Invalid UTF-8 input at byte offset ",
								byteIndex.ToString( CultureInfo.InvariantCulture ),
								"."
							),
							[ invalidByte ],
							byteIndex
						);
					default:
						throw new InvalidOperationException( "Unknown invalid-encoding policy." );
				}
			}
			runes[count++] = value;
			if ( consumed > 1 ) { indices ??= BeginMapping( span.Length, byteIndex ); }
			byteIndex += consumed;
			indices?.Add( byteIndex );
		}
		return new( null, source, runes, count, indices, opaqueUnits );
	}
}
