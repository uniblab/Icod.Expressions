using System.Text.Json;
using System.Text.Json.Serialization;

namespace Icod.Expressions.Conformance;

internal sealed record PosixCaseFoldingCase {
	public required string Id { get; init; }
	public required string Pair { get; init; }
	public required string Dialect { get; init; }
	public required string Classification { get; init; }
	public required string[] Sections { get; init; }
	public required string Locale { get; init; }
	public required string Encoding { get; init; }
	public required bool IgnoreCase { get; init; }
	public required bool NewLineSensitive { get; init; }
	public required bool NotBeginningOfLine { get; init; }
	public required bool NotEndOfLine { get; init; }
	public required string Pattern { get; init; }
	public required string Input { get; init; }
	public required int[][] Posix { get; init; }
	public required int[][] Gnu { get; init; }
	public required int[][] Glibc { get; init; }
	public required string? Deviation { get; init; }
	public required string? NativeDeviation { get; init; }
}

internal static class PosixCaseFoldingCorpus {
	internal static IReadOnlyList<PosixCaseFoldingCase> Read( Stream source ) {
		var options = new JsonSerializerOptions {
			PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
			UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
		};
		var cases = new List<PosixCaseFoldingCase>();
		var ids = new HashSet<string>( StringComparer.Ordinal );
		using var reader = new StreamReader( source );
		while ( reader.ReadLine() is string line ) {
			PosixCaseFoldingCase item;
			try {
				item = JsonSerializer.Deserialize<PosixCaseFoldingCase>( line, options )
					?? throw new InvalidDataException( "Null case-folding fixture." );
			} catch ( JsonException error ) { throw new InvalidDataException( "Malformed case-folding fixture.", error ); }
			if ( String.IsNullOrWhiteSpace( item.Id ) || !ids.Add( item.Id ) || String.IsNullOrWhiteSpace( item.Pair ) ||
				item.Dialect is not ( "BRE" or "ERE" ) || item.Classification != "standard-required" ||
				item.Sections is null || !item.Sections.SequenceEqual( new[] { "XBD4.1", "XBD9.1", "XBD9.2", "XBD9.3.5",
					item.Dialect == "BRE" ? "XBD9.3.6" : "XBD9.4.6" } ) ||
				item.Locale != "C" || item.Encoding != "ASCII" || item.Pattern is null || item.Input is null ||
				item.Pattern.Any( c => c is '\0' or > '\x7f' ) || item.Input.Any( c => c is '\0' or > '\x7f' ) ) {
				throw new InvalidDataException( $"Invalid case-folding fixture {item.Id}." );
			}
			foreach ( var spans in new[] { item.Posix, item.Gnu, item.Glibc } ) {
				if ( spans is null || spans.Any( span => span is null ) ) { throw new InvalidDataException( $"Null spans in {item.Id}." ); }
				PosixAnchorCorpus.ValidateSpans( spans, item.Input.Length );
			}
			ValidateDeviation( item, item.Gnu, item.Deviation );
			ValidateDeviation( item, item.Glibc, item.NativeDeviation );
			cases.Add( item );
		}
		if ( cases.Count == 0 ) { throw new InvalidDataException( "Empty case-folding corpus." ); }
		foreach ( var pair in cases.GroupBy( item => item.Pair, StringComparer.Ordinal ) ) {
			var rows = pair.ToArray();
			if ( rows.Length != 2 || rows[0].IgnoreCase == rows[1].IgnoreCase ||
				rows[0].Dialect != rows[1].Dialect || rows[0].Pattern != rows[1].Pattern || rows[0].Input != rows[1].Input ||
				rows[0].NewLineSensitive != rows[1].NewLineSensitive ||
				rows[0].NotBeginningOfLine != rows[1].NotBeginningOfLine || rows[0].NotEndOfLine != rows[1].NotEndOfLine ) {
				throw new InvalidDataException( $"Incomplete or inconsistent case pair {pair.Key}." );
			}
		}
		return cases;
	}

	private static void ValidateDeviation( PosixCaseFoldingCase item, int[][] observed, string? deviation ) {
		var same = PosixAnchorCorpus.SameSpans( item.Posix, observed );
		var allowed = deviation switch {
			"subpattern-selection" => item.Dialect == "ERE" && item.IgnoreCase,
			"repeated-capture-scope" => item.Dialect == "BRE" && item.IgnoreCase,
			"empty-repeated-backreference" => item.Dialect == "BRE" && item.Pair == "bre-required-empty" && observed.Length == 0,
			_ => false
		};
		if ( same ? deviation is not null : !allowed ) {
			throw new InvalidDataException( $"Unclassified case-folding difference in {item.Id}." );
		}
	}
}
