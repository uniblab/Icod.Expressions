using System.Text.Json;
using System.Text.Json.Serialization;

namespace Icod.Expressions.Conformance;

internal sealed record PosixAnchorCase {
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
}

internal static class PosixAnchorCorpus {
	internal static IReadOnlyList<PosixAnchorCase> Read( Stream source ) {
		var options = new JsonSerializerOptions {
			PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
			UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
		};
		var cases = new List<PosixAnchorCase>();
		var ids = new HashSet<string>( StringComparer.Ordinal );
		using var reader = new StreamReader( source );
		while ( reader.ReadLine() is string line ) {
			var item = JsonSerializer.Deserialize<PosixAnchorCase>( line, options )
				?? throw new InvalidDataException( "Null corpus row." );
			if ( String.IsNullOrWhiteSpace( item.Id ) || !ids.Add( item.Id ) ||
				item.Dialect is not ( "BRE" or "ERE" ) || item.Classification != "standard-required" ||
				item.Locale != "C" || item.Encoding != "ASCII" || item.StartIndex != 0 ||
				item.Sections.Length == 0 || item.Sections.Any( String.IsNullOrWhiteSpace ) ||
				item.Pattern.Any( c => c is '\0' or > '\x7f' ) || item.Input.Any( c => c is '\0' or > '\x7f' ) ) {
				throw new InvalidDataException( $"Invalid anchor fixture {item.Id}." );
			}
			ValidateSpans( item.Posix, item.Input.Length );
			ValidateSpans( item.Gnu, item.Input.Length );
			var differs = !SameSpans( item.Posix, item.Gnu );
			if ( differs != ( item.Deviation == "ere-context-independent-anchors" ) ||
				( item.Deviation is not null && !differs ) || ( differs && item.Dialect != "ERE" ) ) {
				throw new InvalidDataException( $"Unclassified difference in {item.Id}." );
			}
			cases.Add( item );
		}
		if ( cases.Count == 0 ) { throw new InvalidDataException( "Empty anchor corpus." ); }
		return cases;
	}

	internal static bool SameSpans( int[][] left, int[][] right ) =>
		left.Length == right.Length && left.Zip( right ).All( pair => pair.First.SequenceEqual( pair.Second ) );

	internal static void ValidateSpans( int[][] spans, int inputLength ) {
		for ( var index = 0; index < spans.Length; index++ ) {
			var span = spans[index];
			if ( span.Length != 2 ) { throw new InvalidDataException( "Invalid capture span." ); }
			if ( index > 0 && span[0] == -1 && span[1] == -1 ) { continue; }
			if ( span[0] < 0 || span[1] < span[0] || span[1] > inputLength ||
				( index > 0 && ( span[0] < spans[0][0] || span[1] > spans[0][1] ) ) ) {
				throw new InvalidDataException( "Capture outside the subject or whole match." );
			}
		}
	}
}
