using System.Text.Json;
using System.Text.Json.Serialization;
using Icod.Expressions.Conformance;

namespace Icod.Expressions.Gnu.Conformance;

internal sealed record GnuLimitedCase {
	public required string Id { get; init; }
	public required string Syntax { get; init; }
	public required string Classification { get; init; }
	public required string Locale { get; init; }
	public required string Encoding { get; init; }
	public required bool LimitedOperators { get; init; }
	public required bool ContextIndependentAnchors { get; init; }
	public required bool BackslashEscapeInBrackets { get; init; }
	public required bool NewlineIsAlternation { get; init; }
	public required bool NewLineSensitive { get; init; }
	public required string Pattern { get; init; }
	public required string Input { get; init; }
	public required int[][]? Expected { get; init; }
	public required string? Diagnostic { get; init; }
	public required int? PatternIndex { get; init; }
}

internal static class GnuLimitedCorpus {
	internal static IReadOnlyList<GnuLimitedCase> Read( Stream source ) {
		var options = new JsonSerializerOptions {
			PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
			UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
		};
		var cases = new List<GnuLimitedCase>();
		var ids = new HashSet<string>( StringComparer.Ordinal );
		using var reader = new StreamReader( source );
		while ( reader.ReadLine() is string line ) {
			GnuLimitedCase item;
			try {
				item = JsonSerializer.Deserialize<GnuLimitedCase>( line, options )
					?? throw new InvalidDataException( "Null GNU limited-operator fixture." );
			} catch ( JsonException error ) { throw new InvalidDataException( "Malformed GNU limited-operator fixture.", error ); }
			if ( String.IsNullOrWhiteSpace( item.Id ) || !ids.Add( item.Id ) ||
				item.Syntax is not ( "Basic" or "Extended" or "Emacs" ) || item.Classification != "gnu-defined" ||
				item.Locale != "C" || item.Encoding != "ASCII" || item.Pattern is null || item.Input is null ||
				item.Pattern.Any( c => c is '\0' or > '\x7f' ) || item.Input.Any( c => c is '\0' or > '\x7f' ) ) {
				throw new InvalidDataException( $"Invalid GNU limited-operator fixture {item.Id}." );
			}
			if ( item.Expected is null ) {
				if ( item.Diagnostic != "InvalidRepetitionOperator" ||
					item.PatternIndex is not int position || position < 0 || position >= item.Pattern.Length ) {
					throw new InvalidDataException( $"Unclassified GNU limited-operator error {item.Id}." );
				}
			} else {
				if ( item.Expected.Any( span => span is null ) || item.Diagnostic is not null || item.PatternIndex is not null ) {
					throw new InvalidDataException( $"Inconsistent GNU limited-operator outcome {item.Id}." );
				}
				PosixAnchorCorpus.ValidateSpans( item.Expected, item.Input.Length );
			}
			cases.Add( item );
		}
		if ( cases.Count == 0 ) { throw new InvalidDataException( "Empty GNU limited-operator corpus." ); }
		return cases;
	}
}
