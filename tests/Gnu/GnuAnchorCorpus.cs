using System.Text.Json;
using System.Text.Json.Serialization;
using Icod.Expressions.Conformance;

namespace Icod.Expressions.Gnu.Conformance;

internal sealed record GnuAnchorCase {
	public required string Id { get; init; }
	public required string Syntax { get; init; }
	public required string Classification { get; init; }
	public required string Locale { get; init; }
	public required string Encoding { get; init; }
	public required bool ContextIndependentAnchors { get; init; }
	public required bool BackslashEscapeInBrackets { get; init; }
	public required bool NewlineIsAlternation { get; init; }
	public required bool NewLineSensitive { get; init; }
	public required string Pattern { get; init; }
	public required string Input { get; init; }
	public required int[][] Expected { get; init; }
}

internal static class GnuAnchorCorpus {
	internal static IReadOnlyList<GnuAnchorCase> Read( Stream source ) {
		var options = new JsonSerializerOptions {
			PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
			UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
		};
		var cases = new List<GnuAnchorCase>();
		var ids = new HashSet<string>( StringComparer.Ordinal );
		using var reader = new StreamReader( source );
		while ( reader.ReadLine() is string line ) {
			GnuAnchorCase item;
			try {
				item = JsonSerializer.Deserialize<GnuAnchorCase>( line, options )
					?? throw new InvalidDataException( "Null GNU anchor fixture." );
			} catch ( JsonException error ) { throw new InvalidDataException( "Malformed GNU anchor fixture.", error ); }
			if ( String.IsNullOrWhiteSpace( item.Id ) || !ids.Add( item.Id ) ||
				item.Syntax is not ( "Basic" or "Extended" or "Emacs" ) || item.Classification != "gnu-defined" ||
				item.Locale != "C" || item.Encoding != "ASCII" || item.Pattern is null || item.Input is null ||
				item.Pattern.Any( c => c is '\0' or > '\x7f' ) || item.Input.Any( c => c is '\0' or > '\x7f' ) ||
				item.Expected is null || item.Expected.Any( span => span is null ) ) {
				throw new InvalidDataException( $"Invalid GNU anchor fixture {item.Id}." );
			}
			PosixAnchorCorpus.ValidateSpans( item.Expected, item.Input.Length );
			cases.Add( item );
		}
		if ( cases.Count == 0 ) { throw new InvalidDataException( "Empty GNU anchor corpus." ); }
		return cases;
	}
}
