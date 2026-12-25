using System.Text.Json;
using System.Text.Json.Serialization;

namespace Icod.Expressions.Conformance;

internal sealed record PosixExecutionCase {
	public required string Id { get; init; }
	public required string Dialect { get; init; }
	public required string Classification { get; init; }
	public required string[] Sections { get; init; }
	public required string Locale { get; init; }
	public required string Encoding { get; init; }
	public required bool NewLineSensitive { get; init; }
	public required bool NotBeginningOfLine { get; init; }
	public required bool NotEndOfLine { get; init; }
	public required string Pattern { get; init; }
	public required string Input { get; init; }
	public required int[][] Posix { get; init; }
}

internal static class PosixExecutionCorpus {
	internal static IReadOnlyList<PosixExecutionCase> Read( Stream source ) {
		var options = new JsonSerializerOptions {
			PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
			UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
		};
		var cases = new List<PosixExecutionCase>();
		var ids = new HashSet<string>( StringComparer.Ordinal );
		using var reader = new StreamReader( source );
		while ( reader.ReadLine() is string line ) {
			PosixExecutionCase item;
			try {
				item = JsonSerializer.Deserialize<PosixExecutionCase>( line, options )
					?? throw new InvalidDataException( "Null execution fixture." );
			} catch ( JsonException error ) { throw new InvalidDataException( "Malformed execution fixture.", error ); }
			if ( String.IsNullOrWhiteSpace( item.Id ) || !ids.Add( item.Id ) ||
				item.Dialect is not ( "BRE" or "ERE" ) || item.Classification != "standard-required" ||
				item.Sections is null || !item.Sections.SequenceEqual( new[] { "XSH.regexec" } ) ||
				item.Locale != "C" || item.Encoding != "ASCII" || item.Pattern is null || item.Input is null ||
				item.Pattern.Any( c => c is '\0' or > '\x7f' ) || item.Input.Any( c => c is '\0' or > '\x7f' ) ||
				item.Posix is null || item.Posix.Any( span => span is null ) ) {
				throw new InvalidDataException( $"Invalid execution fixture {item.Id}." );
			}
			PosixAnchorCorpus.ValidateSpans( item.Posix, item.Input.Length );
			cases.Add( item );
		}
		if ( cases.Count == 0 ) { throw new InvalidDataException( "Empty execution corpus." ); }
		return cases;
	}
}
