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
	private readonly bool[] opaqueUnits;
	private readonly int[] sourceIndices;

	private DecodedInput(
		string? textSource,
		ReadOnlyMemory<byte> byteSource,
		Rune[] runes,
		bool[] opaqueUnits,
		int[] sourceIndices
	) {
		TextSource = textSource;
		ByteSource = byteSource;
		this.runes = runes;
		this.opaqueUnits = opaqueUnits;
		this.sourceIndices = sourceIndices;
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
	internal bool IsOpaque( int index ) => opaqueUnits[ index ];

	/// <summary>Gets the source UTF-16 index or byte offset for a matching-unit boundary.</summary>
	internal int GetSourceIndex( int unitIndex ) => sourceIndices[ unitIndex ];

	/// <summary>Attempts to map an exact source boundary to a matching-unit index.</summary>
	internal bool TryGetUnitIndex( int sourceIndex, out int unitIndex ) {
		if ( 0 > sourceIndex || sourceIndices[ ^1 ] < sourceIndex ) {
			unitIndex = -1;
			return false;
		}
		var result = Array.BinarySearch( sourceIndices, sourceIndex );
		if ( 0 > result ) {
			unitIndex = -1;
			return false;
		}
		unitIndex = result;
		return true;
	}

	/// <summary>Decodes a string into Unicode-scalar matching units while retaining UTF-16 boundaries.</summary>
	internal static DecodedInput Decode( string source, CancellationToken cancellationToken ) {
		var runes = new List<Rune>( source.Length );
		var indices = new List<int>( source.Length + 1 );
		var utf16Index = 0;
		while ( source.Length > utf16Index ) {
			cancellationToken.ThrowIfCancellationRequested();
			indices.Add( utf16Index );
			var status = Rune.DecodeFromUtf16(
				source.AsSpan( utf16Index ),
				out var value,
				out var consumed
			);
			if ( OperationStatus.Done != status ) {
				value = Rune.ReplacementChar;
				consumed = 1;
			}
			runes.Add( value );
			utf16Index += consumed;
		}
		indices.Add( source.Length );
		return new(
			source,
			ReadOnlyMemory<byte>.Empty,
			[ .. runes ],
			new bool[ runes.Count ],
			[ .. indices ]
		);
	}

	/// <summary>Decodes authoritative bytes according to the explicit byte/text policy.</summary>
	internal static DecodedInput Decode(
		ReadOnlyMemory<byte> source,
		RegularExpressionInputOptions options,
		CancellationToken cancellationToken
	) {
		var span = source.Span;
		if ( TextDecodingMode.Bytes == options.DecodingMode ) {
			var byteRunes = new Rune[ span.Length ];
			var byteOpaqueUnits = new bool[ span.Length ];
			var byteIndices = new int[ span.Length + 1 ];
			for ( var byteInputIndex = 0; span.Length > byteInputIndex; byteInputIndex++ ) {
				cancellationToken.ThrowIfCancellationRequested();
				byteRunes[ byteInputIndex ] = new Rune( span[ byteInputIndex ] );
				byteIndices[ byteInputIndex ] = byteInputIndex;
			}
			byteIndices[ ^1 ] = span.Length;
			return new(
				null,
				source,
				byteRunes,
				byteOpaqueUnits,
				byteIndices
			);
		}

		var runes = new List<Rune>( span.Length );
		var opaqueUnits = new List<bool>( span.Length );
		var indices = new List<int>( span.Length + 1 );
		var byteIndex = 0;
		while ( span.Length > byteIndex ) {
			cancellationToken.ThrowIfCancellationRequested();
			indices.Add( byteIndex );
			var status = Rune.DecodeFromUtf8(
				span[ byteIndex.. ],
				out var value,
				out var consumed
			);
			if ( OperationStatus.Done == status ) {
				runes.Add( value );
				opaqueUnits.Add( false );
				byteIndex += consumed;
				continue;
			}
			var invalidByte = span[ byteIndex ];
			switch ( options.InvalidEncodingPolicy ) {
				case InvalidEncodingPolicy.PreserveBytes:
					runes.Add( new Rune( PreservedInvalidByteRuneBase + invalidByte ) );
					opaqueUnits.Add( true );
					byteIndex++;
					break;
				case InvalidEncodingPolicy.Replace:
					runes.Add( Rune.ReplacementChar );
					opaqueUnits.Add( false );
					byteIndex++;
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
		indices.Add( span.Length );
		return new( null, source, [ .. runes ], [ .. opaqueUnits ], [ .. indices ] );
	}
}
