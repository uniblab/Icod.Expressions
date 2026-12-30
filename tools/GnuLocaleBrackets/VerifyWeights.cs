// Maintenance only. Read the pinned x86-64 LC_COLLATE byte tables independently
// of the wide-character generator. Verify the equivalence partition in both directions.
using System.Buffers.Binary;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

if ( args.Length != 1 ) { throw new ArgumentException( "Expected the private locale root." ); }
const string directory = "src/Internal/Locales/Collation";
using var manifest = JsonDocument.Parse( File.ReadAllBytes( Path.Combine( directory, "collation-data.json" ) ) );
var revision = manifest.RootElement.GetProperty( "sourceRevision" ).GetString();
foreach ( var entry in manifest.RootElement.GetProperty( "entries" ).EnumerateArray() ) {
	var name = entry.GetProperty( "name" ).GetString();
	var bytes = Verified( Path.Combine( args[0], $"icod_{revision}_{name}", "LC_COLLATE" ), entry, "compiledSha256" );
	var compressed = Verified( Path.Combine( directory, entry.GetProperty( "artifact" ).GetString()! ), entry, "compressedSha256" );
	var table = new ByteTable( bytes );
	using var stream = new BrotliStream( new MemoryStream( compressed ), CompressionMode.Decompress );
	using var reader = new BinaryReader( stream );
	var scalars = entry.GetProperty( "scalarCount" ).GetInt32();
	var sequences = entry.GetProperty( "elementCount" ).GetInt32();
	if ( reader.ReadInt32() != 1 || reader.ReadInt32() != scalars || reader.ReadInt32() != sequences ) {
		throw new InvalidDataException( "Unexpected collation resource." );
	}
	var managed = new Dictionary<(int Rule, int Group), string>();
	var native = new Dictionary<(int Rule, string Primary), int>();
	var scalar = 0;
	var group = 0;
	for ( var i = 0; i < scalars + sequences; i++ ) {
		string spelling;
		if ( i < scalars ) {
			scalar += reader.Read7BitEncodedInt();
			spelling = new Rune( scalar ).ToString();
		} else {
			spelling = String.Concat( Enumerable.Range( 0, reader.ReadByte() ).Select( _ => new Rune( reader.Read7BitEncodedInt() ).ToString() ) );
		}
		reader.Read7BitEncodedInt(); // order delta
		var delta = reader.Read7BitEncodedInt();
		group += (delta >> 1) ^ -(delta & 1);
		var rule = reader.ReadByte();
		if ( spelling is "\0" or "\u0001" ) {
			if ( table.SingleByteIndex( (byte)scalar ) != 0 ) { throw new InvalidDataException( "Unexpected control weight." ); }
			continue;
		}
		var (byteRule, primary) = table.Lookup( Encoding.UTF8.GetBytes( spelling ) );
		if ( byteRule != rule || (managed.TryGetValue( (rule, group), out var vector ) && vector != primary)
			|| (native.TryGetValue( (rule, primary), out var id ) && id != group) ) {
			throw new InvalidDataException( $"Different equivalence partitions in {name} for {spelling}." );
		}
		managed[(rule, group)] = primary;
		native[(rule, primary)] = group;
	}
	if ( stream.ReadByte() != -1 ) { throw new InvalidDataException( "Trailing collation data." ); }
	Console.WriteLine( $"{name} verified {scalars - 2 + sequences} weighted entries in {native.Count} GNU equivalence classes." );
}

static byte[] Verified( string path, JsonElement entry, string field ) {
	var bytes = File.ReadAllBytes( path );
	if ( Convert.ToHexStringLower( SHA256.HashData( bytes ) ) != entry.GetProperty( field ).GetString() ) {
		throw new InvalidDataException( $"Unpinned file {path}." );
	}
	return bytes;
}

sealed class ByteTable( byte[] data ) {
	private int Offset( int section ) => BinaryPrimitives.ReadInt32LittleEndian( data.AsSpan( 8 + 4 * section ) );
	private ReadOnlySpan<byte> Section( int section ) => data.AsSpan( Offset( section ), Offset( section + 1 ) - Offset( section ) );

	public int SingleByteIndex( byte value ) => BinaryPrimitives.ReadInt32LittleEndian( Section( 2 )[(4 * value)..] );

	public (int Rule, string Vector) Lookup( ReadOnlySpan<byte> input ) {
		var index = SingleByteIndex( input[0] );
		if ( index < 0 ) { index = Resolve( -index, input[1..] ); }
		else if ( input.Length > 1 ) { throw new InvalidDataException( "Missing byte sequence." ); }
		if ( index <= 0 ) { throw new InvalidDataException( "Missing primary weight." ); }
		var weights = Section( 3 )[(index & 0xffffff)..];
		return (index >> 24, Convert.ToHexString( weights.Slice( 1, weights[0] ) ));
	}

	// Entries in EXTRAMB store an exact suffix or the inclusive endpoints of
	// a range indexing INDIRECTMB. Each record starts on a four-byte boundary.
	private int Resolve( int offset, ReadOnlySpan<byte> suffix ) {
		var extra = Section( 4 );
		while ( offset < extra.Length ) {
			var index = BinaryPrimitives.ReadInt32LittleEndian( extra[offset..] );
			var size = extra[offset + 4];
			var first = extra.Slice( offset + 5, size );
			if ( size == suffix.Length ) {
				if ( index >= 0 && first.SequenceEqual( suffix ) ) { return index; }
				if ( index < 0 && suffix.SequenceCompareTo( first ) >= 0
					&& suffix.SequenceCompareTo( extra.Slice( offset + 5 + size, size ) ) <= 0 ) {
					var distance = 0;
					for ( var i = 0; i < size; i++ ) { distance = checked(distance * 256 + suffix[i] - first[i]); }
					return BinaryPrimitives.ReadInt32LittleEndian( Section( 5 )[checked(4 * (distance - index))..] );
				}
			}
			if ( size == 0 ) { break; }
			offset = (offset + 5 + (index < 0 ? 2 : 1) * size + 3) & ~3;
		}
		throw new InvalidDataException( "Missing exact byte suffix." );
	}
}
