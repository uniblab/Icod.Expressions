using System.Text.Json;
using System.Text.Json.Serialization;
using Icod.Expressions.Conformance;

namespace Icod.Expressions.Gnu.Conformance;

internal sealed record GnuCharacterClassCase {
	public required string Id { get; init; }
	public required string Syntax { get; init; }
	public required string Classification { get; init; }
	public required string Locale { get; init; }
	public required string Encoding { get; init; }
	public required bool RecognizeCharacterClasses { get; init; }
	public required bool SuppressCaptures { get; init; }
	public required int CaptureCount { get; init; }
	public required string Pattern { get; init; }
	public required string Input { get; init; }
	public required int[][]? Expected { get; init; }
	public required string? Diagnostic { get; init; }
	public required int? PatternIndex { get; init; }
}

internal static class GnuCharacterClassCorpus {
	internal static IReadOnlyList<GnuCharacterClassCase> Read( Stream source ) {
		var options = new JsonSerializerOptions {
			PropertyNamingPolicy = JsonNamingPolicy.CamelCase, UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
		};
		var cases = new List<GnuCharacterClassCase>();
		var ids = new HashSet<string>( StringComparer.Ordinal );
		using var reader = new StreamReader( source );
		while ( reader.ReadLine() is string line ) {
			GnuCharacterClassCase item;
			try {
				item = JsonSerializer.Deserialize<GnuCharacterClassCase>( line, options )
					?? throw new InvalidDataException( "Null GNU character-class fixture." );
			} catch ( JsonException error ) { throw new InvalidDataException( "Malformed GNU character-class fixture.", error ); }
			if ( String.IsNullOrWhiteSpace( item.Id ) || !ids.Add( item.Id ) ||
				item.Syntax is not ( "Basic" or "Extended" or "Emacs" ) || item.Classification != "gnu-defined" ||
				item.Locale != "C" || item.Encoding != "ASCII" || item.CaptureCount < 0 || item.Pattern is null || item.Input is null ||
				item.Pattern.Any( c => c is '\0' or > '\x7f' ) || item.Input.Any( c => c is '\0' or > '\x7f' ) ) {
				throw new InvalidDataException( $"Invalid GNU character-class fixture {item.Id}." );
			}
			if ( item.Expected is null ) {
				if ( item.Diagnostic is not ( "InvalidCharacterClass" or "UnterminatedBracketExpression" ) ||
					item.PatternIndex is not int position || position < 0 || position >= item.Pattern.Length ||
					( item.Diagnostic == "InvalidCharacterClass" && !item.RecognizeCharacterClasses ) ) {
					throw new InvalidDataException( $"Unclassified GNU character-class error in {item.Id}." );
				}
			} else {
				if ( item.Expected.Any( span => span is null ) || item.Diagnostic is not null || item.PatternIndex is not null ||
					( item.Expected.Length > 0 && item.Expected.Length != ( item.SuppressCaptures ? 1 : item.CaptureCount + 1 ) ) ) {
					throw new InvalidDataException( $"Inconsistent GNU character-class outcome in {item.Id}." );
				}
				PosixAnchorCorpus.ValidateSpans( item.Expected, item.Input.Length );
			}
			cases.Add( item );
		}
		if ( cases.Count == 0 ) { throw new InvalidDataException( "Empty GNU character-class corpus." ); }
		return cases;
	}
}
