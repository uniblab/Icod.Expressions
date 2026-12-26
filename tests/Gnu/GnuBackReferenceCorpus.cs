using System.Text.Json;
using System.Text.Json.Serialization;
using Icod.Expressions.Conformance;

namespace Icod.Expressions.Gnu.Conformance;

internal sealed record GnuBackReferenceCase {
	public required string Id { get; init; }
	public required string Syntax { get; init; }
	public required string Classification { get; init; }
	public required string Locale { get; init; }
	public required string Encoding { get; init; }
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

internal static class GnuBackReferenceCorpus {
	internal static IReadOnlyList<GnuBackReferenceCase> Read( Stream source ) {
		var options = new JsonSerializerOptions {
			PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
			UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
		};
		var cases = new List<GnuBackReferenceCase>();
		var ids = new HashSet<string>( StringComparer.Ordinal );
		using var reader = new StreamReader( source );
		while ( reader.ReadLine() is string line ) {
			GnuBackReferenceCase item;
			try {
				item = JsonSerializer.Deserialize<GnuBackReferenceCase>( line, options )
					?? throw new InvalidDataException( "Null GNU backreference-control fixture." );
			} catch ( JsonException error ) { throw new InvalidDataException( "Malformed GNU backreference-control fixture.", error ); }
			if ( String.IsNullOrWhiteSpace( item.Id ) || !ids.Add( item.Id ) ||
				item.Syntax is not ( "Basic" or "Extended" or "Emacs" ) || item.Classification != "gnu-defined" ||
				item.Locale != "C" || item.Encoding != "ASCII" || item.Pattern is null || item.Input is null ||
				item.Pattern.Any( c => c is '\0' or > '\x7f' ) || item.Input.Any( c => c is '\0' or > '\x7f' ) ) {
				throw new InvalidDataException( $"Invalid GNU backreference-control fixture {item.Id}." );
			}
			if ( item.Expected is null ) {
				if ( item.Diagnostic != "InvalidBackReference" ||
					item.PatternIndex is not int position || position < 0 || position >= item.Pattern.Length ) {
					throw new InvalidDataException( $"Unclassified GNU backreference-control error {item.Id}." );
				}
			} else {
				if ( item.Expected.Any( span => span is null ) || item.Diagnostic is not null || item.PatternIndex is not null ) {
					throw new InvalidDataException( $"Inconsistent GNU backreference-control outcome {item.Id}." );
				}
				PosixAnchorCorpus.ValidateSpans( item.Expected, item.Input.Length );
			}
			cases.Add( item );
		}
		if ( cases.Count == 0 ) { throw new InvalidDataException( "Empty GNU backreference-control corpus." ); }
		return cases;
	}
}
