using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Icod.Expressions.Tools.LocaleInventory;

internal static class Program {
	internal const string GlibcRevision = "74f59e9271cbb4071671e5a474e7d4f1622b186f";
	internal const string GnulibRevision = "fb7312fa8d3df29f0ca0678f669b9a5b88a078ec";
	private static readonly string[] Names = ["en_US", "tr_TR", "de_DE", "cs_CZ"];
	private static readonly UTF8Encoding Utf8 = new( false, true );
	private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
	private static readonly Regex Import = new( "^\\s*(copy|include)\\s+\"([^\"]+)\"", RegexOptions.CultureInvariant, TimeSpan.FromSeconds( 1 ) );
	private static readonly Regex Element = new( "^collating-element\\s+<([^>]+)>\\s+from\\s+\"([^\"]+)\"(?:\\s*%.*)?$", RegexOptions.CultureInvariant, TimeSpan.FromSeconds( 1 ) );
	private static readonly Regex Result = new( "^(N|E:REG_[A-Z]+|M:-?[0-9]+,-?[0-9]+(;-?[0-9]+,-?[0-9]+)*)$", RegexOptions.CultureInvariant, TimeSpan.FromSeconds( 1 ) );

	private static async Task<int> Main( string[] args ) {
		using var cancellation = new CancellationTokenSource();
		Console.CancelKeyPress += ( _, e ) => { e.Cancel = true; cancellation.Cancel(); };
		try {
			if ( args is ["sources", var source, var output] ) {
				await SourcesAsync( source, output, cancellation.Token );
			} else if ( args is ["observe", var sourceRoot, var outputRoot, var localeRoot, var libc, var gnulib] ) {
				await ObserveAsync( sourceRoot, outputRoot, localeRoot, libc, gnulib, cancellation.Token );
			} else if ( args is ["verify", var expected, var actual] ) {
				foreach ( var file in new[] { "source-inventory.json", "elements.tsv", "native-capabilities.json" } ) {
					Require( File.ReadAllBytes( Path.Combine( expected, file ) ).AsSpan().SequenceEqual( File.ReadAllBytes( Path.Combine( actual, file ) ) ), String.Concat( "Inventory differs: ", file ) );
				}
				Console.WriteLine( "Source, element and native capability inventories reproduce exactly." );
			} else {
				throw new ArgumentException( "Expected sources SOURCE OUTPUT; observe SOURCE OUTPUT LOCALE_ROOT LIBC_ORACLE GNULIB_ORACLE; or verify EXPECTED ACTUAL." );
			}
			return 0;
		} catch ( Exception error ) when ( error is not OutOfMemoryException ) {
			Console.Error.WriteLine( error.Message );
			return 1;
		}
	}

	private static void Require( bool condition, string message ) {
		if ( !condition ) { throw new InvalidOperationException( message ); }
	}

	private static string Hash( byte[] bytes ) => Convert.ToHexString( SHA256.HashData( bytes ) ).ToLowerInvariant();
	private static string Hex( string value ) => Convert.ToHexString( Utf8.GetBytes( value ) ).ToLowerInvariant();
	private static void WriteJson( string path, object value ) => File.WriteAllText( path, String.Concat( JsonSerializer.Serialize( value, Json ), "\n" ), Utf8 );

	private static async Task<string> RunAsync( string file, IEnumerable<string> arguments, CancellationToken token, string? input = null, string? localeRoot = null ) {
		using var timeout = CancellationTokenSource.CreateLinkedTokenSource( token );
		timeout.CancelAfter( TimeSpan.FromMinutes( 2 ) );
		var start = new ProcessStartInfo( file ) { RedirectStandardOutput = true, RedirectStandardError = true, RedirectStandardInput = true, UseShellExecute = false };
		foreach ( var argument in arguments ) { start.ArgumentList.Add( argument ); }
		start.Environment["LC_ALL"] = "C";
		if ( localeRoot is not null ) { start.Environment["LOCPATH"] = Path.GetFullPath( localeRoot ); }
		using var process = Process.Start( start ) ?? throw new InvalidOperationException( String.Concat( "Cannot start ", file ) );
		try {
			var stdout = process.StandardOutput.ReadToEndAsync( timeout.Token );
			var stderr = process.StandardError.ReadToEndAsync( timeout.Token );
			if ( input is not null ) { await process.StandardInput.WriteAsync( input.AsMemory(), timeout.Token ); }
			process.StandardInput.Close();
			await process.WaitForExitAsync( timeout.Token );
			var text = await stdout;
			var error = await stderr;
			Require( process.ExitCode == 0, String.Concat( file, " exited ", process.ExitCode, ": ", error ) );
			return text.Replace( "\r\n", "\n", StringComparison.Ordinal );
		} finally {
			if ( !process.HasExited ) { process.Kill( entireProcessTree: true ); }
		}
	}

	private static string DecodeSequence( string value ) {
		var result = new StringBuilder();
		for ( var index = 0; index < value.Length; ) {
			if ( value[index] == '<' ) {
				var end = value.IndexOf( '>', index );
				Require( end > index + 2 && value[index + 1] == 'U', "Unrecognized element scalar name." );
				var scalar = Int32.Parse( value.AsSpan( index + 2, end - index - 2 ), NumberStyles.HexNumber, CultureInfo.InvariantCulture );
				Require( Rune.IsValid( scalar ), "Non-scalar collating element." );
				result.Append( new Rune( scalar ).ToString() );
				index = end + 1;
			} else {
				Require( value[index] is not '/' and not '\\', "Unrecognized escaped element sequence." );
				var status = Rune.DecodeFromUtf16( value.AsSpan( index ), out var rune, out var consumed );
				Require( status == System.Buffers.OperationStatus.Done, "Malformed element sequence." );
				result.Append( rune.ToString() );
				index += consumed;
			}
		}
		Require( result.Length > 0, "Empty collating element." );
		return result.ToString();
	}

	private static async Task<SourceReport> SourcesAsync( string source, string output, CancellationToken token ) {
		source = Path.GetFullPath( source );
		output = Path.GetFullPath( output );
		Require( ( await RunAsync( "git", ["-C", source, "rev-parse", "HEAD"], token ) ).Trim() == GlibcRevision, "Wrong glibc source revision." );
		Require( String.IsNullOrWhiteSpace( await RunAsync( "git", ["-C", source, "status", "--porcelain", "--untracked-files=no"], token ) ), "Modified glibc source checkout." );
		var tree = ( await RunAsync( "git", ["-C", source, "ls-tree", "-r", "HEAD"], token ) ).Split( '\n', StringSplitOptions.RemoveEmptyEntries )
			.Select( line => line.Split( '\t' ) ).ToDictionary( fields => fields[1], fields => fields[0].Split( ' ' )[2], StringComparer.Ordinal );
		var files = new SortedDictionary<string, SourceFile>( StringComparer.Ordinal );
		var imports = new List<Dependency>();
		var elements = new List<CollatingElement>();
		byte[] ReadPinned( string path, string role ) {
			Require( tree.TryGetValue( path, out var blob ), String.Concat( "Untracked input: ", path ) );
			var bytes = File.ReadAllBytes( Path.Combine( source, path ) );
			using var gitHash = IncrementalHash.CreateHash( HashAlgorithmName.SHA1 );
			gitHash.AppendData( Encoding.ASCII.GetBytes( String.Concat( "blob ", bytes.Length.ToString( CultureInfo.InvariantCulture ), "\0" ) ) );
			gitHash.AppendData( bytes );
			Require( Convert.ToHexString( gitHash.GetHashAndReset() ).ToLowerInvariant() == blob, String.Concat( "Input differs from pinned blob: ", path ) );
			var text = Utf8.GetString( bytes );
			var notice = text.Contains( "does not claim any copyright interest", StringComparison.Ordinal )
				? "glibc-locale-fsf-no-copyright-interest-notice"
				: path.EndsWith( "unicode-license.txt", StringComparison.Ordinal )
					? "Unicode-License-V3"
					: "see-upstream-notices-and-license-review"
			;
			files[path] = new( path, role, bytes.Length, blob!, Hash( bytes ), notice );
			return bytes;
		}
		void Visit( string path, HashSet<string> closure ) {
			if ( !closure.Add( path ) ) { return; }
			if ( files.ContainsKey( path ) ) {
				foreach ( var dependency in imports.Where( item => item.From == path ).ToArray() ) { Visit( dependency.To, closure ); }
				return;
			}
			var lines = Utf8.GetString( ReadPinned( path, "localedef-whole-file-closure" ) ).Split( '\n' );
			for ( var index = 0; index < lines.Length; index++ ) {
				var line = lines[index].Trim();
				if ( line.StartsWith( '%') || line.Length == 0 ) { continue; }
				var import = Import.Match( line );
				if ( import.Success ) {
					var name = import.Groups[2].Value;
					Require( name.All( character => Char.IsAsciiLetterOrDigit( character ) || character is '_' or '-' ), "Unsafe dependency name." );
					var next = String.Concat( "localedata/locales/", name );
					imports.Add( new( path, index + 1, import.Groups[1].Value, next ) );
					Visit( next, closure );
				} else {
					Require( !line.StartsWith( "copy ", StringComparison.Ordinal ) && !line.StartsWith( "include ", StringComparison.Ordinal ) && !line.StartsWith( "repertoiremap", StringComparison.Ordinal ), "Unrecognized input directive." );
				}
				if ( line.StartsWith( "collating-element", StringComparison.Ordinal ) ) {
					var element = Element.Match( line );
					Require( element.Success, "Unrecognized collating-element declaration." );
					var sequence = DecodeSequence( element.Groups[2].Value );
					elements.Add( new( path, index + 1, element.Groups[1].Value, Hex( sequence ), sequence.EnumerateRunes().Count() ) );
				}
			}
		}
		var profiles = new List<LocaleSource>();
		foreach ( var name in Names ) {
			var closure = new HashSet<string>( StringComparer.Ordinal );
			Visit( String.Concat( "localedata/locales/", name ), closure );
			var selected = elements.Where( element => closure.Contains( element.Path ) ).ToArray();
			Require( selected.Select( element => element.Name ).Distinct( StringComparer.Ordinal ).Count() == selected.Length, "Duplicate source element name." );
			profiles.Add( new( String.Concat( name, ".UTF-8" ), closure.Order( StringComparer.Ordinal ).ToArray(), selected.Length, selected.Max( element => element.Scalars ) ) );
		}
		ReadPinned( "localedata/charmaps/UTF-8", "localedef-charmap" );
		foreach ( var name in new[] { "UnicodeData.txt", "DerivedCoreProperties.txt", "EastAsianWidth.txt", "HangulSyllableType.txt", "unicode-license.txt", "Makefile", "gen_unicode_ctype.py", "utf8_gen.py", "gen_translit_combining.py" } ) {
			ReadPinned( String.Concat( "localedata/unicode-gen/", name ), "derivation-and-notices-not-executed" );
		}
		foreach ( var name in new[] { "COPYING", "COPYING.LIB", "LICENSES" } ) { ReadPinned( name, "upstream-license-context" ); }
		var sortedElements = elements.OrderBy( element => element.Path, StringComparer.Ordinal ).ThenBy( element => element.Line ).ToArray();
		var elementText = String.Concat( "source\tline\tidentifier\tutf8Hex\tscalars\n", String.Join( '\n', sortedElements.Select( element => String.Join( '\t', element.Path, element.Line, element.Name, element.Utf8Hex, element.Scalars ) ) ), "\n" );
		var report = new SourceReport(
			1, GlibcRevision,
			"whole-file copy/include closure; conservative, not a collation interpreter",
			"16.0.0",
			"14.0.0 identification fields are stale; Makefile and UCD inputs identify 16.0.0",
			"iso14651_t1_common: unidata-9.0.0.txt marker plus pinned tailorings",
			files.Values.ToArray(),
			imports.OrderBy( item => item.From, StringComparer.Ordinal ).ThenBy( item => item.Line ).ToArray(),
			profiles.ToArray(), Hash( Utf8.GetBytes( elementText ) )
		);
		Directory.CreateDirectory( output );
		File.WriteAllText( Path.Combine( output, "elements.tsv" ), elementText, Utf8 );
		WriteJson( Path.Combine( output, "source-inventory.json" ), report );
		Console.WriteLine( String.Concat( "Pinned inputs: ", files.Count, "; source elements: ", elements.Count, "." ) );
		return report;
	}

	private static async Task ObserveAsync( string source, string output, string localeRoot, string libc, string gnulib, CancellationToken token ) {
		var inventory = await SourcesAsync( source, output, token );
		var root = FindRepositoryRoot();
		var descriptions = new Dictionary<string, string[]>( StringComparer.Ordinal );
		foreach ( var (engine, oracle) in new[] { ("glibc", libc), ("included-gnulib", gnulib) } ) {
			var description = (await RunAsync( oracle, ["--describe"], token )).Split( '\n', StringSplitOptions.RemoveEmptyEntries );
			Require( description.Contains( String.Concat( "engine\t", engine ), StringComparer.Ordinal ) && description.Contains( "libc\t2.41", StringComparer.Ordinal ), "Wrong native oracle build identity." );
			Require( description.Contains( "bit-no-bk-parens\t2000", StringComparer.Ordinal ) && description.Contains( "bit-icase\t400000", StringComparer.Ordinal ), "Incompatible GNU syntax-bit layout." );
			descriptions.Add( engine, description );
		}
		using var profilesJson = JsonDocument.Parse( File.ReadAllText( Path.Combine( root, "tests/Gnu/canonical-profiles.json" ) ) );
		Require( profilesJson.RootElement.GetProperty( "sourceRevision" ).GetString() == GnulibRevision, "Wrong GNU profile revision." );
		var profiles = profilesJson.RootElement.GetProperty( "profiles" ).EnumerateArray().Select( item => (Name: item.GetProperty( "name" ).GetString()!, Mask: item.GetProperty( "mask" ).GetString()!) ).ToArray();
		Require( profiles.Length == 13 && profiles.Select( item => item.Name ).Distinct( StringComparer.Ordinal ).Count() == 13, "Expected thirteen distinct GNU profiles." );
		var elements = File.ReadAllLines( Path.Combine( output, "elements.tsv" ) ).Skip( 1 ).Select( line => line.Split( '\t' ) ).ToArray();
		var runs = new List<object>();
		foreach ( var locale in inventory.Profiles ) {
			var referenceName = String.Concat( "icod_", GlibcRevision, "_", locale.Name );
			var localeDirectory = Path.Combine( localeRoot, referenceName );
			Require( File.Exists( Path.Combine( localeDirectory, "LC_CTYPE" ) ) && File.Exists( Path.Combine( localeDirectory, "LC_COLLATE" ) ), "Missing private locale categories." );
			var binary = Path.Combine( Path.GetFullPath( output ), String.Concat( locale.Name, ".ctype.bin" ) );
			var characterSummary = await RunAsync( libc, [referenceName, "--ctype", binary], token, localeRoot: localeRoot );
			Require( new FileInfo( binary ).Length == 1112064L * 12, "Incomplete scalar inventory." );
			var compiledFiles = Directory.EnumerateFiles( localeDirectory, "*", SearchOption.AllDirectories ).Order( StringComparer.Ordinal )
				.Select( path => new { Path = Path.GetRelativePath( localeDirectory, path ).Replace( '\\', '/' ), Sha256 = Hash( File.ReadAllBytes( path ) ) } ).ToArray();
			var localeElements = elements.Where( element => locale.Inputs.Contains( element[0], StringComparer.Ordinal ) ).ToArray();
			foreach ( var (engine, oracle) in new[] { ("glibc", libc), ("included-gnulib", gnulib) } ) {
				var probes = new List<Probe>();
				foreach ( var api in new[] { "bre", "ere" } ) { AddFeatures( probes, api, api, "0", api == "bre" ); }
				foreach ( var profile in profiles ) { AddFeatures( probes, profile.Name, "gnu", profile.Mask, ( Convert.ToUInt64( profile.Mask, 16 ) & (1UL << 13) ) == 0 ); }
				foreach ( var element in localeElements ) {
					var sequence = Utf8.GetString( Convert.FromHexString( element[3] ) );
					foreach ( var (spelling, name) in new[] { ("identifier", element[2]), ("sequence", sequence) } ) {
						probes.Add( new( String.Concat( "element-", spelling, "-", element[2] ), "gnu", profiles.Single( profile => profile.Name == "PosixBasic" ).Mask, false, String.Concat( "[[.", name, ".]]" ), sequence, String.Concat( "element-", spelling ) ) );
					}
				}
				var requests = String.Concat( String.Join( '\n', probes.Select( (probe, index) => String.Join( '\t', index, probe.Api, probe.Mask, probe.IgnoreCase ? "1" : "0", Hex( probe.Pattern ), Hex( probe.Subject ) ) ) ), "\n" );
				var observed = ( await RunAsync( oracle, [referenceName], token, requests, localeRoot ) ).Split( '\n', StringSplitOptions.RemoveEmptyEntries );
				Require( observed.Length == probes.Count, "Incomplete native output." );
				var rows = observed.Select( (line, index) => {
					var fields = line.Split( '\t' );
					Require( fields.Length == 2 && fields[0] == index.ToString( CultureInfo.InvariantCulture ), "Out-of-order native output." );
					Require( Result.IsMatch( fields[1] ) && fields[1] != "E:REG_OTHER", "Unrecognized native result." );
					return new Observation( probes[index].Id, probes[index].Group, fields[1] );
				} ).ToArray();
				var features = rows.Where( row => row.Group == "feature" ).ToDictionary( row => row.Id, row => row.Result, StringComparer.Ordinal );
				var probesById = probes.ToDictionary( probe => probe.Id, StringComparer.Ordinal );
				var elementResults = new List<object>();
				foreach ( var spelling in new[] { "identifier", "sequence" } ) {
					var selected = rows.Where( row => row.Group == String.Concat( "element-", spelling ) ).ToArray();
					var transcript = String.Concat( String.Join( '\n', selected.Select( row => String.Concat( row.Id, "\t", row.Result ) ) ), "\n" );
					File.WriteAllText( Path.Combine( output, String.Concat( locale.Name, ".", engine, ".", spelling, ".tsv" ) ), transcript, Utf8 );
					elementResults.Add( new {
						Spelling = spelling,
						Count = selected.Length,
						TranscriptSha256 = Hash( Utf8.GetBytes( transcript ) ),
						Results = selected.GroupBy( row => row.Result ).OrderBy( group => group.Key, StringComparer.Ordinal ).ToDictionary( group => group.Key, group => group.Count() ),
						UnexpectedWidths = selected.Where( row => row.Result.StartsWith( "M:", StringComparison.Ordinal ) && row.Result != String.Concat( "M:0,", Utf8.GetByteCount( probesById[row.Id].Subject ) ) ).Select( row => row.Id ).ToArray()
					} );
				}
				runs.Add( new {
					Locale = locale.Name, ReferenceName = referenceName, Engine = engine, Observations = probes.Count,
					Features = features, Elements = elementResults,
					CtypeSha256 = Hash( File.ReadAllBytes( binary ) ),
					CharacterSummary = characterSummary.Split( '\n', StringSplitOptions.RemoveEmptyEntries ),
					CompiledFiles = compiledFiles
				} );
			}
			File.Delete( binary );
		}
		WriteJson( Path.Combine( output, "native-capabilities.json" ), new {
			SchemaVersion = 1, GlibcSourceRevision = GlibcRevision, GnulibRevision,
			ReferenceRuntime = (await RunAsync( "ldd", ["--version"], token )).Split( '\n' )[0],
			Localedef = (await RunAsync( "localedef", ["--version"], token )).Split( '\n' )[0],
			Compiler = (await RunAsync( Environment.GetEnvironmentVariable( "CC" ) ?? "cc", ["--version"], token )).Split( '\n' )[0],
			Architecture = System.Runtime.InteropServices.RuntimeInformation.OSArchitecture.ToString(),
			OracleSourceSha256 = Hash( File.ReadAllBytes( Path.Combine( root, "tools/LocaleInventory/oracle.c" ) ) ),
			ToolSourceSha256 = Hash( File.ReadAllBytes( Path.Combine( root, "tools/LocaleInventory/Program.cs" ) ) ),
			BuildScriptSha256 = Hash( File.ReadAllBytes( Path.Combine( root, "tools/LocaleInventory/run.sh" ) ) ),
			ProfileDefinitionsSha256 = Hash( File.ReadAllBytes( Path.Combine( root, "tests/Gnu/canonical-profiles.json" ) ) ),
			OracleDescriptions = descriptions, Runs = runs
		} );
		Console.WriteLine( "Native observations recorded for four locales, two builds and fifteen API/profile paths." );
	}

	private static string FindRepositoryRoot() {
		for ( var directory = new DirectoryInfo( Environment.CurrentDirectory ); directory is not null; directory = directory.Parent ) {
			if ( File.Exists( Path.Combine( directory.FullName, "Icod.Expressions.csproj" ) ) ) { return directory.FullName; }
		}
		throw new InvalidOperationException( "Run from the repository root." );
	}

	private static void AddFeatures( List<Probe> probes, string label, string api, string mask, bool basic ) {
		void Add( string id, string pattern, string subject, bool fold = false ) => probes.Add( new( String.Concat( label, "/", id ), api, mask, fold, pattern, subject, "feature" ) );
		Add( "alpha-e-acute", "[[:alpha:]]", "é" );
		Add( "alpha-unicode16", "[[:alpha:]]", "\u1C89" );
		Add( "digit-arabic", "[[:digit:]]", "٣" );
		Add( "extra-combining", "[[:combining:]]", "\u0301" );
		Add( "literal-accent", "e", "é" );
		Add( "equivalence-accent", "[[=e=]]", "é" );
		Add( "equivalence-composed", "[[=é=]]", "e\u0301" );
		Add( "range-accent", "[a-z]", "é" );
		Add( "symbol-scalar", "[[.é.]]", "é" );
		Add( "symbol-ch-identifier", "[[.c-h.]]", "ch" );
		Add( "symbol-ch-sequence", "[[.ch.]]", "ch" );
		Add( "negated-symbol-ch", "[^[.ch.]]", "ch" );
		Add( "dot-ch", "^.$", "ch" );
		Add( "fold-I-i", "I", "i", true );
		Add( "fold-I-dotless", "I", "ı", true );
		Add( "fold-i-dotted", "i", "İ", true );
		Add( "fold-sharp-s", "ß", "ẞ", true );
		Add( "fold-sharp-s-expansion", "ß", "ss", true );
		Add( "fold-kelvin", "k", "K", true );
		var open = basic ? "\\(" : "(";
		var close = basic ? "\\)" : ")";
		Add( "capture-ch", String.Concat( open, "[[.ch.]]", close ), "xch" );
		Add( "capture-supplementary", String.Concat( open, ".", close ), "\U00010428" );
		Add( "reference-I-dotless", String.Concat( "^", open, "I", close, "\\1$" ), "Iı", true );
	}

	internal sealed record SourceFile( string Path, string Role, int Bytes, string GitBlob, string Sha256, string Notice );
	internal sealed record Dependency( string From, int Line, string Directive, string To );
	internal sealed record CollatingElement( string Path, int Line, string Name, string Utf8Hex, int Scalars );
	internal sealed record LocaleSource( string Name, string[] Inputs, int Elements, int MaximumElementScalars );
	internal sealed record SourceReport( int SchemaVersion, string Revision, string Scope, string CharacterDataVersion, string VersionDiscrepancy, string CollationProvenance, SourceFile[] Files, Dependency[] Dependencies, LocaleSource[] Profiles, string ElementsSha256 );
	private sealed record Probe( string Id, string Api, string Mask, bool IgnoreCase, string Pattern, string Subject, string Group );
	private sealed record Observation( string Id, string Group, string Result );
}
