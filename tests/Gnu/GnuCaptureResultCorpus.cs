using System.Text.Json;
using System.Text.Json.Serialization;
using Icod.Expressions.Conformance;

namespace Icod.Expressions.Gnu.Conformance;

internal sealed record GnuCaptureResultCase {
	public required string Id { get; init; }
	public required string Syntax { get; init; }
	public required string Classification { get; init; }
	public required string Locale { get; init; }
	public required string Encoding { get; init; }
	public required bool SuppressCaptures { get; init; }
	public required int CaptureCount { get; init; }
	public required bool DisableGnuOperators { get; init; }
	public required bool DisableBackReferences { get; init; }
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

internal static class GnuCaptureResultCorpus {
	internal static IReadOnlyList<GnuCaptureResultCase> Read( Stream source ) {
		var options = new JsonSerializerOptions {
			PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
			UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
		};
		var cases = new List<GnuCaptureResultCase>();
		var ids = new HashSet<string>( StringComparer.Ordinal );
		using var reader = new StreamReader( source );
		while ( reader.ReadLine() is string line ) {
			GnuCaptureResultCase item;
			try {
				item = JsonSerializer.Deserialize<GnuCaptureResultCase>( line, options )
					?? throw new InvalidDataException( "Null GNU capture-result fixture." );
			} catch ( JsonException error ) { throw new InvalidDataException( "Malformed GNU capture-result fixture.", error ); }
			if ( String.IsNullOrWhiteSpace( item.Id ) || !ids.Add( item.Id ) ||
				item.Syntax is not ( "Basic" or "Extended" or "Emacs" ) || item.Classification != "gnu-defined" ||
				item.Locale != "C" || item.Encoding != "ASCII" || item.CaptureCount < 0 || item.Pattern is null || item.Input is null ||
				item.Pattern.Any( c => c is '\0' or > '\x7f' ) || item.Input.Any( c => c is '\0' or > '\x7f' ) ) {
				throw new InvalidDataException( $"Invalid GNU capture-result fixture {item.Id}." );
			}
			if ( item.Expected is null ) {
				if ( item.Diagnostic is not ( "InvalidBackReference" or "TrailingEscape" or "UnterminatedBracketExpression" or "UnterminatedSubexpression" ) ||
					item.PatternIndex is not int position || position < 0 || position >= item.Pattern.Length ) {
					throw new InvalidDataException( $"Unclassified GNU capture-result error {item.Id}." );
				}
			} else {
				if ( item.Expected.Any( span => span is null ) || item.Diagnostic is not null || item.PatternIndex is not null ) {
					throw new InvalidDataException( $"Inconsistent GNU capture-result outcome {item.Id}." );
				}
				PosixAnchorCorpus.ValidateSpans( item.Expected, item.Input.Length );
				if ( item.Expected.Length > 0 && item.Expected.Length != ( item.SuppressCaptures ? 1 : item.CaptureCount + 1 ) ) {
					throw new InvalidDataException( $"Invalid capture-result shape {item.Id}." );
				}
			}
			cases.Add( item );
		}
		if ( cases.Count == 0 ) { throw new InvalidDataException( "Empty GNU capture-result corpus." ); }
		return cases;
	}
}
