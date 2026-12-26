using System.Text.Json;
using System.Text.Json.Serialization;
using Icod.Expressions.Conformance;

namespace Icod.Expressions.Gnu.Conformance;

internal sealed record GnuIntervalBraceCase {
	public required string Id { get; init; }
	public required string Syntax { get; init; }
	public required string Classification { get; init; }
	public required string Locale { get; init; }
	public required string Encoding { get; init; }
	public required bool? BareIntervalBraces { get; init; }
	public required bool RecognizeIntervals { get; init; }
	public required bool NewlineIsAlternation { get; init; }
	public required bool SuppressCaptures { get; init; }
	public required int CaptureCount { get; init; }
	public required string Pattern { get; init; }
	public required string Input { get; init; }
	public required int[][]? Expected { get; init; }
	public required string? Diagnostic { get; init; }
	public required int? PatternIndex { get; init; }
}

internal static class GnuIntervalBraceCorpus {
	internal static IReadOnlyList<GnuIntervalBraceCase> Read( Stream source ) {
		var options = new JsonSerializerOptions {
			PropertyNamingPolicy = JsonNamingPolicy.CamelCase, UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
		};
		var cases = new List<GnuIntervalBraceCase>();
		var ids = new HashSet<string>( StringComparer.Ordinal );
		using var reader = new StreamReader( source );
		while ( reader.ReadLine() is string line ) {
			GnuIntervalBraceCase item;
			try {
				item = JsonSerializer.Deserialize<GnuIntervalBraceCase>( line, options )
					?? throw new InvalidDataException( "Null GNU interval-brace fixture." );
			} catch ( JsonException error ) { throw new InvalidDataException( "Malformed GNU interval-brace fixture.", error ); }
			if ( String.IsNullOrWhiteSpace( item.Id ) || !ids.Add( item.Id ) ||
				item.Syntax is not ( "Basic" or "Extended" or "Emacs" ) || item.Classification != "gnu-defined" ||
				item.Locale != "C" || item.Encoding != "ASCII" || item.CaptureCount < 0 || item.Pattern is null || item.Input is null ||
				item.Pattern.Any( c => c is '\0' or > '\x7f' ) || item.Input.Any( c => c is '\0' or > '\x7f' ) ) {
				throw new InvalidDataException( $"Invalid GNU interval-brace fixture {item.Id}." );
			}
			if ( item.Expected is null ) {
				if ( item.Diagnostic is not ( "InvalidInterval" or "InvalidRepetitionOperator" ) ||
					item.PatternIndex is not int position || position < 0 || position >= item.Pattern.Length ||
					( item.Diagnostic == "InvalidInterval" && !item.RecognizeIntervals ) ) {
					throw new InvalidDataException( $"Unclassified GNU interval-brace error in {item.Id}." );
				}
			} else {
				if ( item.Expected.Any( span => span is null ) || item.Diagnostic is not null || item.PatternIndex is not null ||
					( item.Expected.Length > 0 && item.Expected.Length != ( item.SuppressCaptures ? 1 : item.CaptureCount + 1 ) ) ) {
					throw new InvalidDataException( $"Inconsistent GNU interval-brace outcome in {item.Id}." );
				}
				PosixAnchorCorpus.ValidateSpans( item.Expected, item.Input.Length );
			}
			cases.Add( item );
		}
		if ( cases.Count == 0 ) { throw new InvalidDataException( "Empty GNU interval-brace corpus." ); }
		return cases;
	}
}
