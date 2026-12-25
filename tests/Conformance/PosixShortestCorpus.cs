using System.Text.Json;
using System.Text.Json.Serialization;

namespace Icod.Expressions.Conformance;

internal sealed record PosixShortestCase {
	public required string Id { get; init; }
	public required string Classification { get; init; }
	public required string[] Sections { get; init; }
	public required string Locale { get; init; }
	public required string Encoding { get; init; }
	public required bool Minimal { get; init; }
	public required string Pattern { get; init; }
	public required string Input { get; init; }
	public required int[][] Posix { get; init; }
	public required bool NativeCheck { get; init; }
	public int[][]? NativeObservation { get; init; }
	public string? NativeDeviation { get; init; }
}

internal static class PosixShortestCorpus {
	internal static IReadOnlyList<PosixShortestCase> Read( Stream source ) {
		var options = new JsonSerializerOptions {
			PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
			UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
		};
		var cases = new List<PosixShortestCase>();
		var ids = new HashSet<string>( StringComparer.Ordinal );
		using var reader = new StreamReader( source );
		while ( reader.ReadLine() is string line ) {
			var item = JsonSerializer.Deserialize<PosixShortestCase>( line, options )
				?? throw new InvalidDataException( "Null shortest corpus row." );
			if ( String.IsNullOrWhiteSpace( item.Id ) || !ids.Add( item.Id ) ||
				item.Classification is not ( "standard-required" or "managed-policy" ) ||
				( item.Classification == "managed-policy" && item.NativeCheck ) ||
				item.Locale != "C" || item.Encoding != "ASCII" ||
				!item.Sections.SequenceEqual( new[] { "XBD9.4.6", "XSH.regcomp" } ) ||
				item.Pattern.Any( c => c is '\0' or > '\x7f' ) || item.Input.Any( c => c is '\0' or > '\x7f' ) ) {
				throw new InvalidDataException( $"Invalid shortest fixture {item.Id}." );
			}
			PosixAnchorCorpus.ValidateSpans( item.Posix, item.Input.Length );
			if ( item.NativeObservation is { } observed ) {
				PosixAnchorCorpus.ValidateSpans( observed, item.Input.Length );
				if ( !item.NativeCheck || item.NativeDeviation != "native-shortest-capture-selection" ||
					PosixAnchorCorpus.SameSpans( item.Posix, observed ) ) {
					throw new InvalidDataException( $"Invalid native shortest difference in {item.Id}." );
				}
			} else if ( item.NativeDeviation is not null ) {
				throw new InvalidDataException( $"Missing native shortest observation in {item.Id}." );
			}
			cases.Add( item );
		}
		if ( cases.Count == 0 ) { throw new InvalidDataException( "Empty shortest corpus." ); }
		return cases;
	}
}
