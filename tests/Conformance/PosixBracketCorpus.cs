using System.Text.Json;
using System.Text.Json.Serialization;

namespace Icod.Expressions.Conformance;

internal sealed record PosixBracketCase {
	public required string Id { get; init; }
	public required string Dialect { get; init; }
	public required string Classification { get; init; }
	public required string[] Sections { get; init; }
	public required string? Policy { get; init; }
	public required string Locale { get; init; }
	public required string Encoding { get; init; }
	public required bool IgnoreCase { get; init; }
	public required bool NewLineSensitive { get; init; }
	public required string Pattern { get; init; }
	public required string Input { get; init; }
	public required int[][]? Posix { get; init; }
	public required string? Diagnostic { get; init; }
	public required int? PatternIndex { get; init; }
	public required int[][]? Gnu { get; init; }
	public required string? GnuDiagnostic { get; init; }
	public required int? GnuPatternIndex { get; init; }
	public required string? Deviation { get; init; }
	public required int[][]? Glibc { get; init; }
	public required string? NativeDeviation { get; init; }
}

internal static class PosixBracketCorpus {
	private static readonly HashSet<string> Diagnostics = new( [
		"UnterminatedBracketExpression", "InvalidCharacterClass", "InvalidRange", "UnsupportedCollatingElement"
	], StringComparer.Ordinal );
	internal static IReadOnlyList<PosixBracketCase> Read( Stream source ) {
		var options = new JsonSerializerOptions {
			PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
			UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
		};
		var cases = new List<PosixBracketCase>();
		var ids = new HashSet<string>( StringComparer.Ordinal );
		using var reader = new StreamReader( source );
		while ( reader.ReadLine() is string line ) {
			PosixBracketCase item;
			try {
				item = JsonSerializer.Deserialize<PosixBracketCase>( line, options )
					?? throw new InvalidDataException( "Null bracket corpus row." );
			} catch ( JsonException error ) {
				throw new InvalidDataException( "Malformed bracket corpus row.", error );
			}
			if ( String.IsNullOrWhiteSpace( item.Id ) || !ids.Add( item.Id ) ||
				item.Dialect is not ( "BRE" or "ERE" ) ||
				item.Locale != "C" || item.Encoding != "ASCII" ||
				item.Sections is null || item.Pattern is null || item.Input is null ||
				item.Pattern.Any( c => c is '\0' or > '\x7f' ) || item.Input.Any( c => c is '\0' or > '\x7f' ) ||
				!ValidClassification( item ) ) {
				throw new InvalidDataException( $"Invalid bracket fixture {item.Id}." );
			}
			ValidateManaged( item.Posix, item.Diagnostic, item.PatternIndex, item );
			ValidateManaged( item.Gnu, item.GnuDiagnostic, item.GnuPatternIndex, item );
			if ( item.Glibc is { } native ) { ValidateSpans( native, item.Input.Length ); }
			ValidateDeviation( item, item.Gnu, item.Deviation );
			ValidateDeviation( item, item.Glibc, item.NativeDeviation );
			cases.Add( item );
		}
		if ( cases.Count == 0 ) { throw new InvalidDataException( "Empty bracket corpus." ); }
		return cases;
	}

	internal static bool SameOutcome( int[][]? left, int[][]? right ) => left is null || right is null
		? left is null && right is null : PosixAnchorCorpus.SameSpans( left, right );

	private static bool ValidClassification( PosixBracketCase item ) => item.Classification switch {
		"standard-required" => item.Posix is not null && item.Policy is null &&
			( item.Sections.SequenceEqual( new[] { "XBD4.1", "XBD9.3.5" } ) ||
				( item.Dialect == "BRE" && item.Sections.SequenceEqual( new[] { "XBD9.3.2" } ) ) ),
		"standard-invalid" => item.Posix is null && item.Policy is null &&
			item.Diagnostic == "UnsupportedCollatingElement" &&
			item.Sections.SequenceEqual( new[] { "XBD9.3.5", "XBD7.3.2.6" } ),
		"undefined" => item.Posix is null && ( item.Policy switch {
			"reject-malformed-bracket" => item.Diagnostic == "UnterminatedBracketExpression" &&
				item.Sections.SequenceEqual( new[] { "XBD9.1", item.Dialect == "BRE" ? "XBD9.3.3" : "XBD9.4.3", "XBD9.3.5" } ),
			"reject-character-class" => item.Diagnostic == "InvalidCharacterClass" &&
				item.Sections.SequenceEqual( new[] { "XBD9.1", "XBD9.3.5" } ),
			"reject-class-range-endpoint" => item.Diagnostic == "InvalidRange" &&
				item.Sections.SequenceEqual( new[] { "XBD9.1", "XBD9.3.5" } ),
			_ => false
		} ),
		"unspecified" => item.Posix is null && item.Diagnostic == "InvalidRange" &&
			item.Policy is "reject-empty-range" or "reject-equivalence-range-endpoint" &&
			item.Sections.SequenceEqual( new[] { "XBD9.3.5" } ),
		"implementation-defined" => item.Dialect == "BRE" && item.Posix is not null &&
			item.Policy == "bre-literal-escape-choice" && item.Sections.SequenceEqual( new[] { "XBD9.3.2" } ),
		_ => false
	};

	private static void ValidateSpans( int[][] spans, int inputLength ) {
		if ( spans.Any( span => span is null ) ) { throw new InvalidDataException( "Null bracket span." ); }
		PosixAnchorCorpus.ValidateSpans( spans, inputLength );
	}

	private static void ValidateManaged( int[][]? spans, string? diagnostic, int? patternIndex, PosixBracketCase item ) {
		if ( spans is { } values ) {
			ValidateSpans( values, item.Input.Length );
			if ( diagnostic is null && patternIndex is null ) { return; }
		} else if ( diagnostic is not null && Diagnostics.Contains( diagnostic ) &&
			patternIndex is >= 0 && patternIndex <= item.Pattern.Length ) { return; }
		throw new InvalidDataException( $"Invalid managed bracket outcome in {item.Id}." );
	}

	private static void ValidateDeviation( PosixBracketCase item, int[][]? observed, string? deviation ) {
		if ( SameOutcome( item.Posix, observed ) ? deviation is not null : deviation switch {
			"case-folded-ranges" => item.Classification != "standard-required",
			"bre-literal-escape-choice" => item.Classification != "implementation-defined",
			"empty-range-policy" => item.Classification != "unspecified" || item.Policy != "reject-empty-range",
			_ => true
		} ) { throw new InvalidDataException( $"Unclassified bracket difference in {item.Id}." ); }
	}
}
