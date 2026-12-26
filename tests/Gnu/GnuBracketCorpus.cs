using System.Text.Json;
using System.Text.Json.Serialization;
using Icod.Expressions.Conformance;

namespace Icod.Expressions.Gnu.Conformance;

internal sealed record GnuBracketCase {
	public required string Id { get; init; }
	public required string Syntax { get; init; }
	public required string Classification { get; init; }
	public required string Locale { get; init; }
	public required string Encoding { get; init; }
	public required bool BackslashEscapeInBrackets { get; init; }
	public required bool NewlineIsAlternation { get; init; }
	public required bool NewLineSensitive { get; init; }
	public required string Pattern { get; init; }
	public required string Input { get; init; }
	public required int[][]? Expected { get; init; }
	public required string? Diagnostic { get; init; }
	public required int? PatternIndex { get; init; }
}

internal static class GnuBracketCorpus {
	internal static IReadOnlyList<GnuBracketCase> Read( Stream source ) {
		var options = new JsonSerializerOptions {
			PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
			UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
		};
		var cases = new List<GnuBracketCase>();
		var ids = new HashSet<string>( StringComparer.Ordinal );
		using var reader = new StreamReader( source );
		while ( reader.ReadLine() is string line ) {
			GnuBracketCase item;
			try {
				item = JsonSerializer.Deserialize<GnuBracketCase>( line, options )
					?? throw new InvalidDataException( "Null GNU bracket fixture." );
			} catch ( JsonException error ) { throw new InvalidDataException( "Malformed GNU bracket fixture.", error ); }
			if ( String.IsNullOrWhiteSpace( item.Id ) || !ids.Add( item.Id ) ||
				item.Syntax is not ( "Basic" or "Extended" or "Emacs" ) || item.Classification != "gnu-defined" ||
				item.Locale != "C" || item.Encoding != "ASCII" || item.Pattern is null || item.Input is null ||
				item.Pattern.Any( c => c is '\0' or > '\x7f' ) || item.Input.Any( c => c is '\0' or > '\x7f' ) ) {
				throw new InvalidDataException( $"Invalid GNU bracket fixture {item.Id}." );
			}
			if ( item.Expected is null ) {
				if ( item.Diagnostic is not ( "InvalidRange" or "UnterminatedBracketExpression" ) ||
					item.PatternIndex is not int position || position < 0 || position >= item.Pattern.Length ) {
					throw new InvalidDataException( $"Unclassified GNU bracket error {item.Id}." );
				}
			} else {
				if ( item.Expected.Any( span => span is null ) || item.Diagnostic is not null || item.PatternIndex is not null ) {
					throw new InvalidDataException( $"Inconsistent GNU bracket outcome {item.Id}." );
				}
				PosixAnchorCorpus.ValidateSpans( item.Expected, item.Input.Length );
			}
			cases.Add( item );
		}
		if ( cases.Count == 0 ) { throw new InvalidDataException( "Empty GNU bracket corpus." ); }
		return cases;
	}
}
