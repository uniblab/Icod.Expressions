using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Icod.Expressions.Tools.LocaleCharacterData;

internal static class Program {
	private const string Revision = "74f59e9271cbb4071671e5a474e7d4f1622b186f";
	private const string LanguagePolicy = "posix-gnu-v1";
	private const int Limit = 0x110000;
	private static readonly UTF8Encoding Utf8 = new( false, true );
	private static readonly string[] Names = ["C", "C.UTF-8", "en_US.UTF-8", "tr_TR.UTF-8", "de_DE.UTF-8", "cs_CZ.UTF-8"];

	private static int Main( string[] args ) {
		try {
			if ( args is not [var input, var output] ) { throw new ArgumentException( "Usage: LocaleCharacterData INPUT_DIRECTORY OUTPUT_DIRECTORY" ); }
			Generate( Path.GetFullPath( input ), Path.GetFullPath( output ) );
			return 0;
		} catch ( Exception error ) when ( error is not OutOfMemoryException ) {
			Console.Error.WriteLine( error.Message );
			return 1;
		}
	}

	private static string Hash( byte[] bytes ) => Convert.ToHexString( SHA256.HashData( bytes ) ).ToLowerInvariant();
	private static void Require( bool condition, string message ) {
		if ( !condition ) { throw new InvalidOperationException( message ); }
	}
	private static bool Valid( int value ) => Rune.IsValid( value );
	private static void Generate( string input, string output ) {
		var root = Environment.CurrentDirectory;
		using var native = JsonDocument.Parse( File.ReadAllText( Path.Combine( root, "tools/LocaleInventory/reference/native-capabilities.json" ) ) );
		Require( native.RootElement.GetProperty( "glibcSourceRevision" ).GetString() == Revision, "Wrong native source revision." );
		var expected = native.RootElement.GetProperty( "runs" ).EnumerateArray().Where( item => item.GetProperty( "engine" ).GetString() == "glibc" )
			.ToDictionary( item => item.GetProperty( "locale" ).GetString()!, item => item.GetProperty( "ctypeSha256" ).GetString()!, StringComparer.Ordinal );
		expected.Add( "C.UTF-8", expected["en_US.UTF-8"] );
		expected.Add( "C", "ef55dee5af75ec0cb803a2415efca287fc909f12ada31c0a7bb30bd78df7696f" );
		var datasets = new Dictionary<string, Snapshot>( StringComparer.Ordinal );
		var entries = new List<object>();
		var previousEntries = new List<object>();
		Directory.CreateDirectory( output );
		foreach ( var name in Names ) {
			var bytes = File.ReadAllBytes( Path.Combine( input, String.Concat( name, ".bin" ) ) );
			Require( bytes.Length == 1112064 * 12, "Truncated or oversized scalar stream." );
			var rawHash = Hash( bytes );
			if ( expected.TryGetValue( name, out var digest ) ) { Require( digest == rawHash, String.Concat( "Pinned raw digest differs: ", name ) ); }
			var snapshot = Read( bytes );
			var closure = File.ReadAllBytes( Path.Combine( input, String.Concat( name, ".families" ) ) );
			Require( closure.Length == 1112064 * 5, "Incomplete native closure stream." );
			var generatedClosure = new byte[closure.Length];
			var offset = 0;
			for ( var value = 0; value < Limit; value++ ) {
				if ( !Valid( value ) ) { continue; }
				generatedClosure[offset++] = (byte)snapshot.Masks[value];
				generatedClosure[offset++] = (byte)(snapshot.Masks[value] >> 8);
				var key = snapshot.Keys[value];
				generatedClosure[offset++] = (byte)key;
				generatedClosure[offset++] = (byte)(key >> 8);
				generatedClosure[offset++] = (byte)(key >> 16);
			}
			Require( closure.AsSpan().SequenceEqual( generatedClosure ), String.Concat( "Native case components differ: ", name ) );
			var dataset = name == "C" ? "Ascii" : name == "tr_TR.UTF-8" ? "Turkish" : "International";
			if ( datasets.TryGetValue( dataset, out var previous ) ) { Require( previous.RawHash == rawHash, "Shared data differs." ); }
			else {
				snapshot.RawHash = rawHash;
				datasets.Add( dataset, snapshot );
				Write( output, dataset, snapshot, Hash( closure ) );
			}
			var revision = String.Concat( "glibc-2.41-", Revision );
			object Entry( string policy, int capabilities ) => new {
				Name = name, Id = String.Concat( name, "@", revision, "+", policy ), DataRevision = revision, PolicyRevision = policy,
				Aliases = name == "C" ? new[] { "POSIX" } : name == "C.UTF-8" ? new[] { "C.utf8" } : Array.Empty<string>(),
				Capabilities = capabilities,
				UnicodeVersion = name == "C" ? null : "16.0.0",
				Dataset = dataset, RawSha256 = rawHash, CaseClosureSha256 = Hash( closure ), snapshot.MaximumFamilySize
			};
			if ( name == "C" ) { entries.Add( Entry( "c-v1", 31 ) ); }
			else if ( name == "C.UTF-8" ) {
				entries.Add( Entry( "c-utf8-v2", 31 ) );
				previousEntries.Add( Entry( "c-utf8-v1", 15 ) );
			}
			else {
				entries.Add( Entry( LanguagePolicy, 31 ) );
				previousEntries.Add( Entry( "scalar-v1", 7 ) );
			}
		}
		var options = new JsonSerializerOptions { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
		var report = new {
			SchemaVersion = 1, SourceRevision = Revision, UnicodeVersion = "16.0.0", PolicyRevision = LanguagePolicy,
			SourceInventorySha256 = Hash( File.ReadAllBytes( Path.Combine( root, "tools/LocaleInventory/reference/source-inventory.json" ) ) ),
			NativeInventorySha256 = Hash( File.ReadAllBytes( Path.Combine( root, "tools/LocaleInventory/reference/native-capabilities.json" ) ) ),
			GeneratorSha256 = Hash( File.ReadAllBytes( Path.Combine( root, "tools/LocaleCharacterData/Program.cs" ) ) ),
			OracleSha256 = Hash( File.ReadAllBytes( Path.Combine( root, "tools/LocaleCharacterData/oracle.c" ) ) ),
			ExtraSourceInput = new { Path = "localedata/locales/C", GitBlob = "fc0614e551519c6b162379bf672b428dba21c12a", Sha256 = "7c6bb259437cd28eb89287206c06fa86b5f68d48688d4d12725859d2dc2eeb24" },
			Entries = entries, PreviousEntries = previousEntries,
			Artifacts = datasets.Keys.Select( name => new { Path = String.Concat( name, "Data.g.cs" ), Sha256 = Hash( File.ReadAllBytes( Path.Combine( output, String.Concat( name, "Data.g.cs" ) ) ) ) } ).ToArray()
		};
		File.WriteAllText( Path.Combine( output, "character-data.json" ), String.Concat( JsonSerializer.Serialize( report, options ), "\n" ), Utf8 );
		Console.WriteLine( "Six scalar snapshots agree with native data; three immutable datasets generated." );
	}

	private static Snapshot Read( byte[] bytes ) {
		var data = new Snapshot();
		var edges = new Dictionary<int, HashSet<int>>();
		void Connect( int left, int right ) {
			if ( left == right ) { return; }
			if ( !edges.TryGetValue( left, out var forward ) ) { edges.Add( left, forward = [] ); }
			if ( !edges.TryGetValue( right, out var reverse ) ) { edges.Add( right, reverse = [] ); }
			forward.Add( right ); reverse.Add( left );
		}
		var offset = 0;
		for ( var value = 0; value < Limit; value++ ) {
			data.Upper[value] = data.Lower[value] = data.Next[value] = data.Keys[value] = value;
			if ( !Valid( value ) ) { continue; }
			var mask = BinaryPrimitives.ReadInt32LittleEndian( bytes.AsSpan( offset, 4 ) );
			var upper = BinaryPrimitives.ReadInt32LittleEndian( bytes.AsSpan( offset + 4, 4 ) );
			var lower = BinaryPrimitives.ReadInt32LittleEndian( bytes.AsSpan( offset + 8, 4 ) );
			Require( (mask & ~0x3fff) == 0 && Valid( upper ) && Valid( lower ), "Invalid class mask or simple scalar mapping." );
			data.Masks[value] = mask; data.Upper[value] = upper; data.Lower[value] = lower;
			Connect( value, upper ); Connect( value, lower );
			offset += 12;
		}
		// Independent of the native minimum-root union-find: traverse the
		// undirected mapping graph and sort each connected component.
		var visited = new HashSet<int>();
		foreach ( var start in edges.Keys.Order() ) {
			if ( !visited.Add( start ) ) { continue; }
			var members = new List<int>();
			var queue = new Queue<int>(); queue.Enqueue( start );
			while ( queue.TryDequeue( out var current ) ) {
				members.Add( current );
				foreach ( var neighbor in edges[current] ) { if ( visited.Add( neighbor ) ) { queue.Enqueue( neighbor ); } }
			}
			members.Sort();
			data.MaximumFamilySize = Math.Max( data.MaximumFamilySize, members.Count );
			for ( var index = 0; index < members.Count; index++ ) {
				data.Keys[members[index]] = members[0];
				data.Next[members[index]] = members[(index + 1) % members.Count];
			}
		}
		Require( data.MaximumFamilySize <= 4, "Case-family bound changed; review runtime traversal." );
		return data;
	}

	private static void Write( string output, string name, Snapshot data, string closureHash ) {
		var starts = new List<int>(); var masks = new List<int>(); var upper = new List<int>(); var lower = new List<int>(); var next = new List<int>();
		for ( var value = 0; value < Limit; value++ ) {
			var u = data.Upper[value] - value; var l = data.Lower[value] - value; var n = data.Next[value] - value;
			if ( starts.Count == 0 || masks[^1] != data.Masks[value] || upper[^1] != u || lower[^1] != l || next[^1] != n ) {
				starts.Add( value ); masks.Add( data.Masks[value] ); upper.Add( u ); lower.Add( l ); next.Add( n );
			}
		}
		var text = new StringBuilder( "// <auto-generated/>\n// Pinned glibc 2.41 / Unicode 16.0.0. See character-data.json and Unicode notice.\nnamespace Icod.Expressions.Internal.Locales;\n\n" );
		text.Append( "internal static class " ).Append( name ).Append( "Data {\n" );
		text.Append( "\tinternal const string RawSha256 = \"" ).Append( data.RawHash ).Append( "\";\n" );
		text.Append( "\tinternal const string ClosureSha256 = \"" ).Append( closureHash ).Append( "\";\n" );
		foreach ( var (label, values) in new[] { ("Starts", starts), ("Masks", masks), ("Upper", upper), ("Lower", lower), ("Next", next) } ) {
			text.Append( "\tinternal static ReadOnlySpan<int> " ).Append( label ).Append( " => [\n" );
			for ( var index = 0; index < values.Count; index++ ) {
				if ( index % 16 == 0 ) { text.Append( "\t\t" ); }
				text.Append( values[index].ToString( System.Globalization.CultureInfo.InvariantCulture ) ).Append( ',' );
				text.Append( index % 16 == 15 || index + 1 == values.Count ? '\n' : ' ' );
			}
			text.Append( "\t];\n" );
		}
		text.Append( "}\n" );
		File.WriteAllText( Path.Combine( output, String.Concat( name, "Data.g.cs" ) ), text.ToString(), Utf8 );
	}
	private sealed class Snapshot {
		internal int[] Masks { get; } = new int[Limit];
		internal int[] Upper { get; } = new int[Limit];
		internal int[] Lower { get; } = new int[Limit];
		internal int[] Next { get; } = new int[Limit];
		internal int[] Keys { get; } = new int[Limit];
		internal int MaximumFamilySize { get; set; } = 1;
		internal string RawHash { get; set; } = "";
	}
}
