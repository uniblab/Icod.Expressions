using System.Text.Json;
using System.Text.Json.Serialization;

namespace Icod.Expressions.Conformance;

internal sealed record PosixGrammarCase {
	public required string Id { get; init; }
	public required string Dialect { get; init; }
	public required string Classification { get; init; }
	public required string[] Sections { get; init; }
	public required string Locale { get; init; }
	public required string Encoding { get; init; }
	public required bool IgnoreCase { get; init; }
	public required bool NewLineSensitive { get; init; }
	public required string Pattern { get; init; }
	public required string Input { get; init; }
	public required int[][]? Posix { get; init; }
	public required string? Diagnostic { get; init; }
	public required int? PatternIndex { get; init; }
	public required string? Policy { get; init; }
	public required int[][]? Gnu { get; init; }
	public required string? GnuDiagnostic { get; init; }
	public required int? GnuPatternIndex { get; init; }
	public required string? Deviation { get; init; }
	public required int[][]? Glibc { get; init; }
	public required string? NativeDeviation { get; init; }
}

internal static class PosixGrammarCorpus {
	private static readonly HashSet<string> Diagnostics = new( [
		"InvalidInterval", "InvalidRepetitionOperator", "UnsupportedSyntax", "UnterminatedSubexpression",
		"UnmatchedClosingSubexpression", "TrailingEscape", "InvalidBackReference"
	], StringComparer.Ordinal );
	private static readonly HashSet<string> Sections = new( [
		"XBD9.1", "XBD9.2", "XBD9.3.2", "XBD9.3.3", "XBD9.3.6", "XBD9.4.2", "XBD9.4.3",
		"XBD9.4.6", "XBD9.4.7", "XBD9.5.2", "XBD9.5.3"
	], StringComparer.Ordinal );
	private static readonly HashSet<string> UndefinedPolicies = new( [
		"reject-malformed-interval", "reject-adjacent-duplication", "reject-empty-expression",
		"reject-unbalanced-group", "reject-escape", "reject-leading-duplication"
	], StringComparer.Ordinal );

	internal static IReadOnlyList<PosixGrammarCase> Read( Stream source ) {
		var options = new JsonSerializerOptions {
			PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
			UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
		};
		var cases = new List<PosixGrammarCase>();
		var ids = new HashSet<string>( StringComparer.Ordinal );
		using var reader = new StreamReader( source );
		while ( reader.ReadLine() is string line ) {
			PosixGrammarCase item;
			try {
				item = JsonSerializer.Deserialize<PosixGrammarCase>( line, options )
					?? throw new InvalidDataException( "Null grammar corpus row." );
			} catch ( JsonException error ) {
				throw new InvalidDataException( "Malformed grammar corpus row.", error );
			}
			if ( String.IsNullOrWhiteSpace( item.Id ) || !ids.Add( item.Id ) ||
				item.Dialect is not ( "BRE" or "ERE" ) || item.Locale != "C" || item.Encoding != "ASCII" ||
				item.Sections is null || item.Sections.Length != 1 || !Sections.Contains( item.Sections[0] ) ||
				item.Pattern is null || item.Input is null ||
				item.Pattern.Any( c => c is '\0' or > '\x7f' ) || item.Input.Any( c => c is '\0' or > '\x7f' ) ||
				!ValidClassification( item ) ) {
				throw new InvalidDataException( $"Invalid grammar fixture {item.Id}." );
			}
			ValidateManaged( item.Posix, item.Diagnostic, item.PatternIndex, item );
			ValidateManaged( item.Gnu, item.GnuDiagnostic, item.GnuPatternIndex, item );
			if ( item.Glibc is { } native ) { ValidateSpans( native, item.Input.Length ); }
			ValidateDeviation( item, item.Gnu, item.Deviation );
			ValidateDeviation( item, item.Glibc, item.NativeDeviation );
			cases.Add( item );
		}
		if ( cases.Count == 0 ) { throw new InvalidDataException( "Empty grammar corpus." ); }
		return cases;
	}

	private static bool ValidClassification( PosixGrammarCase item ) => item.Classification switch {
		"standard-required" => item.Posix is not null && item.Policy is null,
		"standard-invalid" => item.Posix is null && item.Policy is null && item.Dialect == "BRE" &&
			item.Diagnostic == "InvalidBackReference" && item.Sections[0] == "XBD9.3.6",
		"undefined" => item.Posix is null && item.Policy is not null && UndefinedPolicies.Contains( item.Policy ),
		"managed-policy" => item.Posix is null && item.Diagnostic == "InvalidInterval" &&
			item.Policy == "interval-bound-32767" && item.Sections[0] == ( item.Dialect == "BRE" ? "XBD9.3.6" : "XBD9.4.6" ),
		_ => false
	};

	private static void ValidateManaged( int[][]? spans, string? diagnostic, int? patternIndex, PosixGrammarCase item ) {
		if ( spans is { } values ) {
			ValidateSpans( values, item.Input.Length );
			if ( diagnostic is null && patternIndex is null ) { return; }
		} else if ( diagnostic is not null && Diagnostics.Contains( diagnostic ) &&
			patternIndex is >= 0 && patternIndex <= item.Pattern.Length ) { return; }
		throw new InvalidDataException( $"Invalid managed grammar outcome in {item.Id}." );
	}

	private static void ValidateSpans( int[][] spans, int inputLength ) {
		if ( spans.Any( span => span is null ) ) { throw new InvalidDataException( "Null grammar span." ); }
		PosixAnchorCorpus.ValidateSpans( spans, inputLength );
	}

	private static void ValidateDeviation( PosixGrammarCase item, int[][]? observed, string? deviation ) {
		var same = PosixBracketCorpus.SameOutcome( item.Posix, observed );
		if ( same ? deviation is not null : item.Classification != "undefined" || deviation != item.Policy ) {
			throw new InvalidDataException( $"Unclassified grammar difference in {item.Id}." );
		}
	}
}
