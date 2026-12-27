using System.Text.Json;
using System.Text.Json.Serialization;

namespace Icod.Expressions.Conformance;

internal sealed record PosixDiagnosticCase {
	public required string Id { get; init; }
	public required string Dialect { get; init; }
	public required string Family { get; init; }
	public required string Classification { get; init; }
	public required string[] Sections { get; init; }
	public required string Locale { get; init; }
	public required string Encoding { get; init; }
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
	public required string? GlibcDiagnostic { get; init; }
	public required string? NativeDeviation { get; init; }
}

internal static class PosixDiagnosticCorpus {
	private static readonly HashSet<string> Diagnostics = new( [
		"InvalidInterval", "InvalidRepetitionOperator", "UnsupportedSyntax", "UnterminatedSubexpression",
		"UnmatchedClosingSubexpression", "TrailingEscape", "InvalidBackReference", "InvalidRange",
		"InvalidCharacterClass", "UnsupportedCollatingElement", "UnterminatedBracketExpression"
	], StringComparer.Ordinal );
	private static readonly HashSet<string> NativeDiagnostics = new( [
		"REG_BADPAT", "REG_ECOLLATE", "REG_ECTYPE", "REG_EESCAPE", "REG_ESUBREG", "REG_EBRACK",
		"REG_EPAREN", "REG_EBRACE", "REG_BADBR", "REG_ERANGE", "REG_ESPACE", "REG_BADRPT",
		"REG_EEND", "REG_ESIZE", "REG_ERPAREN"
	], StringComparer.Ordinal );

	internal static IReadOnlyList<PosixDiagnosticCase> Read( Stream source ) {
		var options = new JsonSerializerOptions {
			PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
			UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
		};
		var cases = new List<PosixDiagnosticCase>();
		var ids = new HashSet<string>( StringComparer.Ordinal );
		using var reader = new StreamReader( source );
		while ( reader.ReadLine() is string line ) {
			PosixDiagnosticCase item;
			try {
				item = JsonSerializer.Deserialize<PosixDiagnosticCase>( line, options )
					?? throw new InvalidDataException( "Null diagnostic corpus row." );
			} catch ( JsonException error ) {
				throw new InvalidDataException( "Malformed diagnostic corpus row.", error );
			}
			if ( String.IsNullOrWhiteSpace( item.Id ) || !ids.Add( item.Id ) ||
				item.Dialect is not ( "BRE" or "ERE" ) || item.Locale != "C" || item.Encoding != "ASCII" ||
				item.Pattern is null || item.Input is null ||
				item.Pattern.Any( c => c is '\0' or > '\x7f' ) || item.Input.Any( c => c is '\0' or > '\x7f' ) ||
				!ValidClassification( item ) ) {
				throw new InvalidDataException( $"Invalid diagnostic fixture {item.Id}." );
			}
			ValidateManaged( item.Posix, item.Diagnostic, item.PatternIndex, item );
			ValidateManaged( item.Gnu, item.GnuDiagnostic, item.GnuPatternIndex, item );
			if ( item.Glibc is { } native ) {
				ValidateSpans( native, item.Input.Length );
				if ( item.GlibcDiagnostic is not null ) { throw new InvalidDataException( $"Native success has an error in {item.Id}." ); }
			} else if ( item.GlibcDiagnostic is null || !NativeDiagnostics.Contains( item.GlibcDiagnostic ) ) {
				throw new InvalidDataException( $"Native failure lacks a named observation in {item.Id}." );
			}
			ValidateDifference( item, item.Gnu, item.Deviation );
			ValidateDifference( item, item.Glibc, item.NativeDeviation );
			cases.Add( item );
		}
		if ( cases.Count == 0 ) { throw new InvalidDataException( "Empty diagnostic corpus." ); }
		return cases;
	}

	private static bool ValidClassification( PosixDiagnosticCase item ) {
		var basic = item.Dialect == "BRE";
		var grammar = basic ? "XBD9.5.2" : "XBD9.5.3";
		var ordinary = basic ? "XBD9.3.2" : "XBD9.4.2";
		var repetition = basic ? "XBD9.3.6" : "XBD9.4.6";
		if ( item.Family == "control" ) {
			return item.Classification == "standard-required" && item.Policy is null && item.Posix is not null &&
				item.Sections is { Length: 1 } && ( item.Sections[0] == "XBD9.3.5" ||
				item.Sections[0] == grammar || item.Sections[0] == ordinary || item.Sections[0] == repetition ||
				!basic && item.Sections[0] == "XBD9.4.3" );
		}
		if ( item.Posix is not null ) { return false; }
		return item.Family switch {
			"backreference" => basic && Is( "standard-invalid", null, "InvalidBackReference", ["XBD9.3.6"] ),
			"collating-element" => Is( "standard-invalid", null, "UnsupportedCollatingElement", ["XBD9.3.5", "XBD7.3.2.6"] ),
			"malformed-bracket" => Is( "undefined", "reject-malformed-bracket", "UnterminatedBracketExpression",
				["XBD9.1", basic ? "XBD9.3.3" : "XBD9.4.3", "XBD9.3.5"] ),
			"character-class" => Is( "undefined", "reject-character-class", "InvalidCharacterClass", ["XBD9.1", "XBD9.3.5"] ),
			"empty-collating-element" => Is( "undefined", "reject-empty-collating-element", "UnsupportedCollatingElement", ["XBD9.1", "XBD9.3.5"] ),
			"class-range-endpoint" or "chained-range" => Is( "undefined", String.Concat( "reject-", item.Family ), "InvalidRange", ["XBD9.1", "XBD9.3.5"] ),
			"empty-range" or "equivalence-range-endpoint" => Is( "unspecified", String.Concat( "reject-", item.Family ), "InvalidRange", ["XBD9.3.5"] ),
			"unbalanced-group" => ( item.Diagnostic == "UnterminatedSubexpression" ||
				basic && item.Diagnostic == "UnmatchedClosingSubexpression" ) &&
				Is( "undefined", "reject-unbalanced-group", item.Diagnostic, ["XBD9.1", grammar] ),
			"escape" => item.Diagnostic is "TrailingEscape" or "UnsupportedSyntax" &&
				Is( "undefined", "reject-escape", item.Diagnostic, ["XBD9.1", ordinary] ),
			"ere-reference" => !basic && Is( "undefined", "reject-ere-reference", "InvalidBackReference", ["XBD9.1", ordinary] ),
			"malformed-interval" => Is( "undefined", "reject-malformed-interval", "InvalidInterval", ["XBD9.1", repetition] ),
			"interval-bound" => Is( "managed-policy", "interval-bound-32767", "InvalidInterval", [repetition] ),
			"empty-expression" => Is( "undefined", "reject-empty-expression", "UnsupportedSyntax", ["XBD9.1", grammar] ),
			"leading-duplication" => !basic && Is( "undefined", "reject-leading-duplication", "InvalidRepetitionOperator", ["XBD9.1", "XBD9.4.3"] ),
			"adjacent-duplication" => Is( "undefined", "reject-adjacent-duplication", "InvalidRepetitionOperator", ["XBD9.1", repetition] ),
			_ => false
		};

		bool Is( string classification, string? policy, string diagnostic, string[] sections ) =>
			item.Classification == classification && item.Policy == policy && item.Diagnostic == diagnostic &&
			item.Sections is not null && item.Sections.SequenceEqual( sections );
	}

	private static void ValidateManaged( int[][]? spans, string? diagnostic, int? index, PosixDiagnosticCase item ) {
		if ( spans is { } values ) {
			ValidateSpans( values, item.Input.Length );
			if ( diagnostic is null && index is null ) { return; }
		} else if ( diagnostic is not null && Diagnostics.Contains( diagnostic ) && index is >= 0 && index <= item.Pattern.Length ) { return; }
		throw new InvalidDataException( $"Invalid managed diagnostic outcome in {item.Id}." );
	}

	private static void ValidateSpans( int[][] spans, int inputLength ) {
		if ( spans.Any( span => span is null ) ) { throw new InvalidDataException( "Null diagnostic span." ); }
		PosixAnchorCorpus.ValidateSpans( spans, inputLength );
	}

	private static void ValidateDifference( PosixDiagnosticCase item, int[][]? observed, string? deviation ) {
		var same = PosixBracketCorpus.SameOutcome( item.Posix, observed );
		if ( same ) {
			if ( deviation is null ) { return; }
		} else if ( item.Policy is not null ) {
			if ( deviation == item.Policy ) { return; }
		} else if ( item.Classification == "standard-required" && item.Dialect == "ERE" &&
			item.Pattern == "ab*?" && deviation == "issue8-shortest-modifier" ) {
			return;
		}
		throw new InvalidDataException( $"Unclassified diagnostic difference in {item.Id}." );
	}
}
