using System.Text.Json;
using System.Text.Json.Serialization;
using Icod.Expressions.Conformance;

namespace Icod.Expressions.Gnu.Conformance;

internal sealed record GnuAlternationBarCase {
	public required string Id { get; init; }
	public required string Syntax { get; init; }
	public required string Classification { get; init; }
	public required string Locale { get; init; }
	public required string Encoding { get; init; }
	public required bool? BareAlternationBar { get; init; }
	public required bool LimitedOperators { get; init; }
	public required bool NewlineIsAlternation { get; init; }
	public required int CaptureCount { get; init; }
	public required string Pattern { get; init; }
	public required string Input { get; init; }
	public required int[][] Expected { get; init; }
}

internal static class GnuAlternationBarCorpus {
	internal static IReadOnlyList<GnuAlternationBarCase> Read( Stream source ) {
		var options = new JsonSerializerOptions {
			PropertyNamingPolicy = JsonNamingPolicy.CamelCase, UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
		};
		var cases = new List<GnuAlternationBarCase>();
		var ids = new HashSet<string>( StringComparer.Ordinal );
		using var reader = new StreamReader( source );
		while ( reader.ReadLine() is string line ) {
			GnuAlternationBarCase item;
			try {
				item = JsonSerializer.Deserialize<GnuAlternationBarCase>( line, options )
					?? throw new InvalidDataException( "Null GNU alternation-bar fixture." );
			} catch ( JsonException error ) { throw new InvalidDataException( "Malformed GNU alternation-bar fixture.", error ); }
			if ( String.IsNullOrWhiteSpace( item.Id ) || !ids.Add( item.Id ) ||
				item.Syntax is not ( "Basic" or "Extended" or "Emacs" ) || item.Classification != "gnu-defined" ||
				item.Locale != "C" || item.Encoding != "ASCII" || item.CaptureCount < 0 || item.Pattern is null || item.Input is null ||
				item.Pattern.Any( c => c is '\0' or > '\x7f' ) || item.Input.Any( c => c is '\0' or > '\x7f' ) ||
				item.Expected is null || item.Expected.Any( span => span is null ) ||
				( item.Expected.Length > 0 && item.Expected.Length != item.CaptureCount + 1 ) ) {
				throw new InvalidDataException( $"Invalid GNU alternation-bar fixture {item.Id}." );
			}
			PosixAnchorCorpus.ValidateSpans( item.Expected, item.Input.Length );
			cases.Add( item );
		}
		if ( cases.Count == 0 ) { throw new InvalidDataException( "Empty GNU alternation-bar corpus." ); }
		return cases;
	}
}
