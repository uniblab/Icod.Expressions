using System.Text.Json;
using System.Text.Json.Serialization;

namespace Icod.Expressions.Conformance;

internal sealed record PosixCaptureCase {
	public required string Id { get; init; }
	public required string Dialect { get; init; }
	public required string Classification { get; init; }
	public required string[] Sections { get; init; }
	public required string Locale { get; init; }
	public required string Encoding { get; init; }
	public required int StartIndex { get; init; }
	public required bool NewLineSensitive { get; init; }
	public required string Pattern { get; init; }
	public required string Input { get; init; }
	public required int[][] Posix { get; init; }
	public required int[][] Gnu { get; init; }
	public required string? Deviation { get; init; }
	public required int[][] Glibc { get; init; }
	public required string? NativeDeviation { get; init; }
}

internal static class PosixCaptureCorpus {
	internal static IReadOnlyList<PosixCaptureCase> Read( Stream source ) {
		var options = new JsonSerializerOptions {
			PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
			UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
		};
		var cases = new List<PosixCaptureCase>();
		var ids = new HashSet<string>( StringComparer.Ordinal );
		using var reader = new StreamReader( source );
		while ( reader.ReadLine() is string line ) {
			var item = JsonSerializer.Deserialize<PosixCaptureCase>( line, options )
				?? throw new InvalidDataException( "Null capture corpus row." );
			if ( String.IsNullOrWhiteSpace( item.Id ) || !ids.Add( item.Id ) ||
				item.Dialect is not ( "BRE" or "ERE" ) || item.Classification != "standard-required" ||
				item.Locale != "C" || item.Encoding != "ASCII" || item.StartIndex != 0 || item.NewLineSensitive ||
				!item.Sections.SequenceEqual( new[] { "XBD9.1", "XSH.regexec" } ) ||
				item.Pattern.Any( c => c is '\0' or > '\x7f' ) || item.Input.Any( c => c is '\0' or > '\x7f' ) ) {
				throw new InvalidDataException( $"Invalid capture fixture {item.Id}." );
			}
			PosixAnchorCorpus.ValidateSpans( item.Posix, item.Input.Length );
			PosixAnchorCorpus.ValidateSpans( item.Gnu, item.Input.Length );
			PosixAnchorCorpus.ValidateSpans( item.Glibc, item.Input.Length );
			ValidateDeviation( item.Id, item.Posix, item.Gnu, item.Deviation );
			ValidateDeviation( item.Id, item.Posix, item.Glibc, item.NativeDeviation );
			cases.Add( item );
		}
		if ( cases.Count == 0 ) { throw new InvalidDataException( "Empty capture corpus." ); }
		return cases;
	}

	private static void ValidateDeviation( string id, int[][] expected, int[][] observed, string? deviation ) {
		var same = PosixAnchorCorpus.SameSpans( expected, observed );
		if ( same ? deviation is not null : deviation is not ( "posix-subpattern-selection" or "repeated-capture-scope" ) ) {
			throw new InvalidDataException( $"Unclassified capture difference in {id}." );
		}
	}
}
