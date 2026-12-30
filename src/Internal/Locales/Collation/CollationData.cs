using System.Collections.Frozen;
using System.IO.Compression;
using System.Text;
using Icod.Expressions.Locales;

namespace Icod.Expressions.Internal.Locales.Collation;

// Lazy, immutable, version-bound data. No process locale, current culture,
// native library, input segmentation or whole-string sort key is involved.
internal sealed class CollationData {
	private static readonly Lazy<CollationData> International = new( () => Load( "international", 868, 37428 ) );
	private static readonly Lazy<CollationData> Turkish = new( () => Load( "turkish", 868, 37434 ) );
	private static readonly Lazy<CollationData> Czech = new( () => Load( "czech", 872, 37433 ) );
	private readonly FrozenDictionary<int, CollationWeight> scalars;
	private readonly FrozenDictionary<string, CollatingElement> sequences;
	private readonly FrozenDictionary<(int First, int Second, int Third), CollatingElement> sequenceKeys;
	private readonly byte[] asciiOrder = new byte[128];

	private CollationData( Dictionary<int, CollationWeight> scalars, Dictionary<string, CollatingElement> sequences ) {
		this.scalars = scalars.ToFrozenDictionary();
		this.sequences = sequences.ToFrozenDictionary( StringComparer.Ordinal );
		sequenceKeys = sequences.Values.ToFrozenDictionary( element => SequenceKey( element.Scalars ) );
		// The pinned COLLSEQMB entries for single-byte named GNU endpoints
		// are the ranks of the ASCII subset in wide collation order.
		var rank = 0;
		foreach ( var scalar in Enumerable.Range( 0, 128 ).OrderBy( value => scalars[value].Order ) ) {
			asciiOrder[scalar] = (byte)rank++;
		}
	}

	internal static CollationData ForProfile( Profile profile ) {
		if ( ReferenceEquals( profile, Profiles.EnUsUtf8 ) || ReferenceEquals( profile, Profiles.DeDeUtf8 ) ) { return International.Value; }
		if ( ReferenceEquals( profile, Profiles.TrTrUtf8 ) ) { return Turkish.Value; }
		if ( ReferenceEquals( profile, Profiles.CsCzUtf8 ) ) { return Czech.Value; }
		throw new NotSupportedException( "No language collation data is registered for the profile." );
	}

	internal int ScalarCount => scalars.Count;
	internal int SingleByteOrder( Rune scalar ) => asciiOrder[scalar.Value];
	internal int SequenceCount => sequences.Count;
	internal IEnumerable<CollatingElement> Elements => scalars.Select( pair => ScalarElement( pair.Key, pair.Value ) ).Concat( sequences.Values );
	internal CollatingElement? Find( Rune scalar ) => scalars.TryGetValue( scalar.Value, out var weight ) ? ScalarElement( scalar.Value, weight ) : null;

	private static CollatingElement ScalarElement( int value, CollationWeight weight ) => new( [new Rune( value )], weight.Order, weight.PrimaryClass, weight.Rule );
	internal bool TryFindWeight( ReadOnlySpan<Rune> values, out CollationWeight weight ) {
		if ( values.Length == 1 ) { return scalars.TryGetValue( values[0].Value, out weight ); }
		if ( values.Length is 2 or 3 && sequenceKeys.TryGetValue( SequenceKey( values ), out var element ) ) {
			weight = element.Weight;
			return true;
		}
		weight = default;
		return false;
	}

	private static (int, int, int) SequenceKey( ReadOnlySpan<Rune> values ) =>
		(values[0].Value, values[1].Value, values.Length == 3 ? values[2].Value : -1);

	internal CollatingElement? Find( string name ) {
		// All pinned names consist of at most 3 valid scalars (6 UTF-16 units).
		// Do not normalize names or allocate a decoded sequence on a miss.
		if ( name.Length is < 1 or > 6 ) { return null; }
		if ( Rune.DecodeFromUtf16( name, out var scalar, out var width ) == System.Buffers.OperationStatus.Done && width == name.Length ) {
			return Find( scalar );
		}
		return sequences.GetValueOrDefault( name );
	}

	private static CollationData Load( string dataset, int sequenceCount, int classCount ) {
		using var resource = typeof( CollationData ).Assembly.GetManifestResourceStream( "LocaleCollation." + dataset + ".br" )
			?? throw new InvalidDataException( "Missing pinned collation resource." );
		using var decompressed = new BrotliStream( resource, CompressionMode.Decompress );
		using var reader = new BinaryReader( decompressed, Encoding.UTF8 );
		const int scalarCount = 50711;
		if ( reader.ReadInt32() != 1 || reader.ReadInt32() != scalarCount || reader.ReadInt32() != sequenceCount ) {
			throw new InvalidDataException( "Unexpected collation resource header." );
		}
		var scalars = new Dictionary<int, CollationWeight>( scalarCount );
		var sequences = new Dictionary<string, CollatingElement>( sequenceCount, StringComparer.Ordinal );
		var orders = new HashSet<int>();
		var primaryClasses = new HashSet<int>();
		var previousScalar = 0;
		var order = 0;
		var primary = 0;
		for ( var i = 0; i < scalarCount + sequenceCount; i++ ) {
			Rune[]? values = null;
			if ( i < scalarCount ) {
				var delta = reader.Read7BitEncodedInt();
				if ( delta < 0 || (i > 0 && delta == 0) ) { throw new InvalidDataException( "Unordered scalar data." ); }
				previousScalar = checked(previousScalar + delta);
				if ( !Rune.IsValid( previousScalar ) ) { throw new InvalidDataException( "Invalid scalar data." ); }
			} else {
				var count = reader.ReadByte();
				if ( count is < 2 or > 3 ) { throw new InvalidDataException( "Unexpected collating sequence length." ); }
				values = new Rune[count];
				for ( var j = 0; j < count; j++ ) { values[j] = new Rune( reader.Read7BitEncodedInt() ); }
			}
			order = checked(order + ReadDelta( reader ));
			primary = checked(primary + ReadDelta( reader ));
			var rule = reader.ReadByte();
			if ( order < 0 || !orders.Add( order ) || primary < 0 || primary >= classCount || rule >= 128 ) {
				throw new InvalidDataException( "Invalid order, primary class or rule." );
			}
			primaryClasses.Add( primary );
			if ( values is null ) {
				scalars.Add( previousScalar, new( order, primary, rule ) );
			} else {
				var element = new CollatingElement( values, order, primary, rule );
				sequences.Add( element.Name, element );
			}
		}
		if ( primaryClasses.Count != classCount || decompressed.ReadByte() != -1 ) { throw new InvalidDataException( "Incomplete or trailing collation data." ); }
		return new( scalars, sequences );
	}

	private static int ReadDelta( BinaryReader reader ) {
		var value = reader.Read7BitEncodedInt();
		if ( value < 0 ) { throw new InvalidDataException( "Invalid collation delta." ); }
		return (value >> 1) ^ -(value & 1);
	}
}
