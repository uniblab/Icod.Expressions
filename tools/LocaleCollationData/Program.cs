using System.Buffers.Binary;
using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

// Maintenance only. Interpret the pinned localedef LC_COLLATE binary format,
// not a general locale file or the host's string-sort API.
if ( args.Length != 3 ) { throw new ArgumentException( "Expected repository root, private locale root, output directory." ); }
var root = args[0];
var input = args[1];
var output = args[2];
Directory.CreateDirectory( output );
const string revision = "74f59e9271cbb4071671e5a474e7d4f1622b186f";
string Hash( byte[] data ) => Convert.ToHexStringLower( SHA256.HashData( data ) );
string FileHash( string path ) => Hash( File.ReadAllBytes( Path.Combine( root, path ) ) );
var inventory = "tools/LocaleInventory/reference/";
var sourceElements = File.ReadLines( Path.Combine( root, inventory, "elements.tsv" ) ).Skip( 1 ).Select( line => line.Split( '\t' ) ).ToArray();
using var native = JsonDocument.Parse( File.ReadAllBytes( Path.Combine( root, inventory, "native-capabilities.json" ) ) );
var entries = new List<object>();
foreach ( var name in new[] { "en_US", "de_DE", "tr_TR", "cs_CZ" } ) {
    var canonical = name + ".UTF-8";
    var reference = "icod_" + revision + "_" + canonical;
    var bytes = File.ReadAllBytes( Path.Combine( input, reference, "LC_COLLATE" ) );
    var run = native.RootElement.GetProperty( "runs" ).EnumerateArray().Single( entry =>
        entry.GetProperty( "locale" ).GetString() == canonical && entry.GetProperty( "engine" ).GetString() == "glibc" );
    // Enforce the exact input artifacts recorded by the prior native inventory.
    string Expected( string file ) => run.GetProperty( "compiledFiles" ).EnumerateArray().Single( entry => entry.GetProperty( "path" ).GetString() == file ).GetProperty( "sha256" ).GetString()!;
    var expected = Expected( "LC_COLLATE" );
    if ( Hash( bytes ) != expected || Hash( File.ReadAllBytes( Path.Combine( input, reference, "LC_CTYPE" ) ) ) != Expected( "LC_CTYPE" ) || run.GetProperty( "referenceName" ).GetString() != reference ) { throw new InvalidDataException( "Unpinned compiled locale." ); }
    var data = new LocaleFile( bytes );
    var compiled = data.Symbols();
    var declared = sourceElements.Where( row => row[0].EndsWith( "iso14651_t1_common", StringComparison.Ordinal ) || name == "cs_CZ" ).ToDictionary(
        row => row[2], row => new UTF8Encoding( false, true ).GetString( Convert.FromHexString( row[3] ) ), StringComparer.Ordinal );
    if ( compiled.Count != declared.Count || compiled.Any( e => !declared.TryGetValue( e.Identifier, out var sequence ) || sequence != e.Sequence ) ) { throw new InvalidDataException( "Compiled and source element inventories differ." ); }
    var records = new List<(string Sequence, int Order, string Primary, int Rule)>();
    for ( var scalar = 0; scalar <= 0x10ffff; scalar++ ) {
        if ( !Rune.IsValid( scalar ) ) { continue; }
        var order = data.Order( scalar );
        if ( order < 0 ) { continue; }
        var sequence = new Rune( scalar ).ToString();
        var (primary, rule) = data.Primary( sequence );
        records.Add( (sequence, order, primary, rule) );
    }
    foreach ( var e in compiled.OrderBy( element => element.Sequence, StringComparer.Ordinal ) ) {
        var (primary, rule) = data.Primary( e.Sequence );
        records.Add( (e.Sequence, e.Order, primary, rule) );
    }
    if ( records.Select( e => e.Sequence ).Distinct( StringComparer.Ordinal ).Count() != records.Count || records.Select( e => e.Order ).Distinct().Count() != records.Count ) { throw new InvalidDataException( "Conflicting elements or order positions." ); }
    // Equivalence IDs preserve equality of the complete first-level weight
    // vector, not the first integer of that vector. Retain the rule separately.
    var classes = new Dictionary<string, int>( StringComparer.Ordinal );
    using var raw = new MemoryStream();
    using var semantic = new MemoryStream();
    using var semanticWriter = new BinaryWriter( semantic, Encoding.UTF8, true );
    using ( var writer = new BinaryWriter( raw, Encoding.UTF8, true ) ) {
        writer.Write( 1 );
        writer.Write( records.Count - compiled.Count );
        writer.Write( compiled.Count );
        var previousScalar = 0;
        var previousOrder = 0;
        var previousClass = 0;
        foreach ( var e in records ) {
            var scalars = e.Sequence.EnumerateRunes().Select( r => r.Value ).ToArray();
            if ( !classes.TryGetValue( e.Primary, out var key ) ) { classes.Add( e.Primary, key = classes.Count ); }
            semanticWriter.Write( scalars.Length );
            foreach ( var scalar in scalars ) { semanticWriter.Write( scalar ); }
            semanticWriter.Write( e.Order );
            semanticWriter.Write( key );
            semanticWriter.Write( e.Rule );
            if ( scalars.Length == 1 ) {
                writer.Write7BitEncodedInt( scalars[0] - previousScalar );
                previousScalar = scalars[0];
            } else {
                writer.Write( (byte)scalars.Length );
                foreach ( var scalar in scalars ) { writer.Write7BitEncodedInt( scalar ); }
            }
            writer.Write7BitEncodedInt( ZigZag( e.Order - previousOrder ) );
            writer.Write7BitEncodedInt( ZigZag( key - previousClass ) );
            writer.Write( (byte)e.Rule );
            previousOrder = e.Order;
            previousClass = key;
        }
    }
    var rawBytes = raw.ToArray();
    var dataset = name is "en_US" or "de_DE" ? "international" : name == "tr_TR" ? "turkish" : "czech";
    var artifact = dataset + ".br";
    var path = Path.Combine( output, artifact );
    using var compressed = new MemoryStream();
    using ( var encoder = new BrotliStream( compressed, CompressionLevel.SmallestSize, true ) ) { encoder.Write( rawBytes ); }
    var encoded = compressed.ToArray();
    if ( name == "de_DE" && !File.ReadAllBytes( path ).AsSpan().SequenceEqual( encoded ) ) { throw new InvalidDataException( "Shared locale data differs." ); }
    File.WriteAllBytes( path, encoded );
    entries.Add( new { name = canonical, profileId = canonical + "@glibc-2.41-" + revision + "+posix-gnu-v1", compiledSha256 = expected, artifact, scalarCount = records.Count - compiled.Count,
        elementCount = compiled.Count, maxScalars = compiled.Max( e => e.Sequence.EnumerateRunes().Count() ), equivalenceCount = classes.Count, semanticSha256 = Hash( semantic.ToArray() ), rawBytes = rawBytes.Length, rawSha256 = Hash( rawBytes ), compressedBytes = encoded.Length, compressedSha256 = Hash( encoded ) } );
    Console.WriteLine( $"{canonical}: {records.Count - compiled.Count} scalars, {compiled.Count} sequences, {classes.Count} primary classes, {encoded.Length} bytes" );
}
var manifest = new {
    schemaVersion = 1, sourceRevision = revision, templateOrigin = "unidata-9.0.0.txt with pinned glibc tailorings", characterUnicodeVersion = "16.0.0",
    referenceRuntime = "Debian glibc 2.41-12+deb13u6 Linux x64", localedefOptions = "--no-archive --no-warnings=ascii; pinned UTF-8 charmap and I18NPATH",
    sourceInventorySha256 = FileHash( inventory + "source-inventory.json" ), elementInventorySha256 = FileHash( inventory + "elements.tsv" ), nativeInventorySha256 = FileHash( inventory + "native-capabilities.json" ),
    generatorSha256 = FileHash( "tools/LocaleCollationData/Program.cs" ), wrapperSha256 = FileHash( "tools/LocaleCollationData/run.sh" ),
    nativeProbesSha256 = FileHash( "tools/LocaleCollationData/native-probes.tsv" ), nativeVerifierSha256 = FileHash( "tools/LocaleCollationData/verify-native.sh" ), nativeOracleSha256 = FileHash( "tools/LocaleInventory/oracle.c" ), entries
};
File.WriteAllText( Path.Combine( output, "collation-data.json" ), JsonSerializer.Serialize( manifest, new JsonSerializerOptions { WriteIndented = true } ) + "\n", new UTF8Encoding( false ) );

static int ZigZag( int value ) => (value << 1) ^ (value >> 31);

sealed class LocaleFile {
    private readonly byte[] bytes;
    private readonly int[] offsets;
    public LocaleFile( byte[] bytes ) {
        this.bytes = bytes;
        if ( Read( bytes, 0 ) != 0x20051017 || Read( bytes, 4 ) != 19 ) { throw new InvalidDataException( "Unsupported LC_COLLATE format." ); }
        offsets = Enumerable.Range( 0, 19 ).Select( i => Read( bytes, 8 + i * 4 ) ).Append( bytes.Length ).ToArray();
        if ( offsets[0] < 84 || !offsets.SequenceEqual( offsets.Order() ) || Word( 0, 0 ) != 4 || !Section( 18 ).SequenceEqual( "UTF-8\0"u8 ) ) { throw new InvalidDataException( "Unexpected LC_COLLATE layout." ); }
    }
    private ReadOnlySpan<byte> Section( int section ) => bytes.AsSpan( offsets[section], offsets[section + 1] - offsets[section] );
    private static int Read( ReadOnlySpan<byte> span, int offset ) => BinaryPrimitives.ReadInt32LittleEndian( span.Slice( offset, 4 ) );
    private int Word( int section, int word ) => Read( Section( section ), checked(word * 4) );
    // The two wide-character tables use a three-level sparse index.
    private int Lookup( int section, int scalar, int missing ) {
        var table = Section( section );
        var highShift = Read( table, 0 );
        var lowShift = Read( table, 8 );
        if ( highShift is < 1 or > 21 || lowShift is < 1 or > 21 ) { throw new InvalidDataException( "Invalid index shifts." ); }
        var high = scalar >> highShift;
        if ( high >= Read( table, 4 ) ) { return missing; }
        var middle = Read( table, 20 + high * 4 );
        if ( middle == 0 ) { return missing; }
        var leaf = Read( table, middle + 4 * ((scalar >> lowShift) & Read( table, 12 )) );
        return leaf == 0 ? missing : Read( table, leaf + 4 * (scalar & Read( table, 16 )) );
    }
    public int Order( int scalar ) => Lookup( 17, scalar, -1 );
    public (string Primary, int Rule) Primary( string sequence ) {
        var scalars = sequence.EnumerateRunes().Select( r => r.Value ).ToArray();
        var index = Lookup( 9, scalars[0], 0 );
        if ( sequence == "\0" && index == 0 ) { return ("NUL", 0); }
        if ( index < 0 ) {
            var at = -index;
            var found = false;
            for ( var attempt = 0; attempt < 4096; attempt++ ) {
                var candidate = Word( 11, at++ );
                var count = Word( 11, at++ );
                if ( count is < 0 or > 2 || (candidate < 0 && count == 0) ) { throw new InvalidDataException( "Unexpected contraction encoding." ); }
                if ( count != scalars.Length - 1 ) { at += count * (candidate < 0 ? 2 : 1); continue; }
                var matches = true;
                for ( var i = 0; i < count; i++ ) {
                    if ( candidate >= 0 || i < count - 1 ) { matches &= scalars[i + 1] == Word( 11, at + i ); }
                    else { matches &= scalars[i + 1] >= Word( 11, at + i ) && scalars[i + 1] <= Word( 11, at + count + i ); }
                }
                if ( matches ) {
                    index = candidate >= 0 ? candidate : Word( 12, -candidate + scalars[^1] - Word( 11, at + count - 1 ) );
                    found = true; break;
                }
                at += count * (candidate < 0 ? 2 : 1);
            }
            if ( !found ) { throw new InvalidDataException( "Missing exact contraction." ); }
        } else if ( scalars.Length != 1 ) { throw new InvalidDataException( "Missing sequence." ); }
        if ( index <= 0 ) { throw new InvalidDataException( $"Missing weight for declared element {Convert.ToHexString( Encoding.UTF8.GetBytes( sequence ) )}." ); }
        var position = index & 0xffffff;
        var countWeights = Word( 10, position );
        if ( countWeights is < 0 or > 32 ) { throw new InvalidDataException( "Unexpected primary weight length." ); }
        var primary = Convert.ToHexString( Section( 10 ).Slice( (position + 1) * 4, countWeights * 4 ) );
        return (primary, index >> 24);
    }
    public List<(string Identifier, string Sequence, int Order)> Symbols() {
        var result = new List<(string, string, int)>();
        var extra = Section( 15 );
        var encoding = new UTF8Encoding( false, true );
        for ( var i = 0; i < Word( 13, 0 ); i++ ) {
            if ( Word( 14, 2 * i ) == 0 ) { continue; }
            var at = Word( 14, 2 * i + 1 );
            var n = extra[at++];
            var name = encoding.GetString( extra.Slice( at, n ) );
            at += n;
            n = extra[at++];
            var sequence = encoding.GetString( extra.Slice( at, n ) );
            at = (at + n + 3) & ~3;
            var count = Read( extra, at + 4 );
            if ( count is < 2 or > 3 ) { throw new InvalidDataException( "Unsupported element length." ); }
            var wide = String.Concat( Enumerable.Range( 0, count ).Select( j => new Rune( Word( 15, at / 4 + 2 + j ) ).ToString() ) );
            if ( wide != sequence ) { throw new InvalidDataException( "Disagreeing element encodings." ); }
            result.Add( (name, sequence, Read( extra, at + 8 + count * 4 )) );
        }
        return result;
    }
}
