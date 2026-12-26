using System.Text.Json;
using System.Text.Json.Serialization;

namespace Icod.Expressions.Conformance;

internal sealed record PosixCaptureResultCase {
	public required string Id { get; init; }
	public required string Pair { get; init; }
	public required string Dialect { get; init; }
	public required string Classification { get; init; }
	public required string[] Sections { get; init; }
	public required string Locale { get; init; }
	public required string Encoding { get; init; }
	public required bool SuppressCaptures { get; init; }
	public required int CaptureCount { get; init; }
	public required bool IgnoreCase { get; init; }
	public required bool NewLineSensitive { get; init; }
	public required bool NotBeginningOfLine { get; init; }
	public required bool NotEndOfLine { get; init; }
	public required string Pattern { get; init; }
	public required string Input { get; init; }
	public required int[][] Posix { get; init; }
	public required int[][]? Macos { get; init; }
	public required string? MacosDeviation { get; init; }
}

internal static class PosixCaptureResultCorpus {
	internal static IReadOnlyList<PosixCaptureResultCase> Read( Stream source ) {
		var options = new JsonSerializerOptions {
			PropertyNamingPolicy = JsonNamingPolicy.CamelCase, UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
		};
		var cases = new List<PosixCaptureResultCase>();
		var ids = new HashSet<string>( StringComparer.Ordinal );
		using var reader = new StreamReader( source );
		while ( reader.ReadLine() is string line ) {
			PosixCaptureResultCase item;
			try {
				item = JsonSerializer.Deserialize<PosixCaptureResultCase>( line, options )
					?? throw new InvalidDataException( "Null capture-result fixture." );
			} catch ( JsonException error ) { throw new InvalidDataException( "Malformed capture-result fixture.", error ); }
			if ( String.IsNullOrWhiteSpace( item.Id ) || !ids.Add( item.Id ) || String.IsNullOrWhiteSpace( item.Pair ) ||
				item.Dialect is not ( "BRE" or "ERE" ) || item.Classification != "standard-required" ||
				item.Sections is null || !item.Sections.SequenceEqual( new[] { "XSH.regcomp", "XSH.regexec" } ) ||
				item.Locale != "C" || item.Encoding != "ASCII" || item.CaptureCount < 0 ||
				item.Pattern is null || item.Input is null || item.Pattern.Any( c => c is '\0' or > '\x7f' ) ||
				item.Input.Any( c => c is '\0' or > '\x7f' ) || item.Posix is null || item.Posix.Any( span => span is null ) ) {
				throw new InvalidDataException( $"Invalid capture-result fixture {item.Id}." );
			}
			PosixAnchorCorpus.ValidateSpans( item.Posix, item.Input.Length );
			if ( item.Posix.Length > 0 && item.Posix.Length != ( item.SuppressCaptures ? 1 : item.CaptureCount + 1 ) ) {
				throw new InvalidDataException( $"Invalid capture-result shape in {item.Id}." );
			}
			if ( item.Macos is { } native ) {
				if ( native.Any( span => span is null ) ) { throw new InvalidDataException( $"Null native spans in {item.Id}." ); }
				PosixAnchorCorpus.ValidateSpans( native, item.Input.Length );
				if ( item.MacosDeviation != "case-insensitive-backreference" || item.Dialect != "BRE" || !item.IgnoreCase ||
					!Enumerable.Range( '1', 9 ).Any( digit => item.Pattern.Contains( String.Concat( "\\", (char)digit ), StringComparison.Ordinal ) ) ||
					native.Length != 0 || item.Posix.Length == 0 ) {
					throw new InvalidDataException( $"Unclassified macOS capture-result difference in {item.Id}." );
				}
			} else if ( item.MacosDeviation is not null ) {
				throw new InvalidDataException( $"Missing native observation in {item.Id}." );
			}
			cases.Add( item );
		}
		if ( cases.Count == 0 ) { throw new InvalidDataException( "Empty capture-result corpus." ); }
		foreach ( var pair in cases.GroupBy( item => item.Pair, StringComparer.Ordinal ) ) {
			var rows = pair.ToArray();
			if ( rows.Length != 2 || rows[0].SuppressCaptures == rows[1].SuppressCaptures ||
				rows[0].Dialect != rows[1].Dialect || rows[0].Pattern != rows[1].Pattern || rows[0].Input != rows[1].Input ||
				rows[0].CaptureCount != rows[1].CaptureCount || rows[0].IgnoreCase != rows[1].IgnoreCase ||
				rows[0].NewLineSensitive != rows[1].NewLineSensitive || rows[0].NotBeginningOfLine != rows[1].NotBeginningOfLine ||
				rows[0].NotEndOfLine != rows[1].NotEndOfLine ||
				rows[0].MacosDeviation != rows[1].MacosDeviation ||
				!PosixAnchorCorpus.SameSpans( ( rows[0].Macos ?? rows[0].Posix ).Take( 1 ).ToArray(), ( rows[1].Macos ?? rows[1].Posix ).Take( 1 ).ToArray() ) ||
				!PosixAnchorCorpus.SameSpans( rows[0].Posix.Take( 1 ).ToArray(), rows[1].Posix.Take( 1 ).ToArray() ) ) {
				throw new InvalidDataException( $"Incomplete or inconsistent capture-result pair {pair.Key}." );
			}
		}
		return cases;
	}
}
