using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Icod.Expressions.Conformance;

namespace Icod.Expressions.Gnu.Conformance;

internal sealed record GnuProfileDefinition {
	public required string Name { get; init; }
	public required string Macro { get; init; }
	public required string Mask { get; init; }
	public required string[] Bits { get; init; }
	public required string? AliasOf { get; init; }
	internal ulong NumericMask => UInt64.Parse( Mask, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture );
}

internal sealed record GnuProfileManifest {
	public required string SourceRevision { get; init; }
	public required string SourcePath { get; init; }
	public required GnuProfileDefinition[] Profiles { get; init; }
}

internal static class GnuCanonicalProfileManifest {
	internal const string Revision = "fb7312fa8d3df29f0ca0678f669b9a5b88a078ec";
	internal static readonly IReadOnlyDictionary<string, string> Macros = new Dictionary<string, string>( StringComparer.Ordinal ) {
		["Emacs"] = "EMACS", ["Awk"] = "AWK", ["GnuAwk"] = "GNU_AWK", ["PosixAwk"] = "POSIX_AWK",
		["Grep"] = "GREP", ["Egrep"] = "EGREP", ["PosixEgrep"] = "POSIX_EGREP", ["Ed"] = "ED", ["Sed"] = "SED",
		["PosixBasic"] = "POSIX_BASIC", ["PosixMinimalBasic"] = "POSIX_MINIMAL_BASIC",
		["PosixExtended"] = "POSIX_EXTENDED", ["PosixMinimalExtended"] = "POSIX_MINIMAL_EXTENDED"
	};
	internal static readonly IReadOnlyDictionary<string, ulong> Bits = new Dictionary<string, ulong>( StringComparer.Ordinal ) {
		["RE_BACKSLASH_ESCAPE_IN_LISTS"] = 1UL << 0, ["RE_BK_PLUS_QM"] = 1UL << 1, ["RE_CHAR_CLASSES"] = 1UL << 2,
		["RE_CONTEXT_INDEP_ANCHORS"] = 1UL << 3, ["RE_CONTEXT_INDEP_OPS"] = 1UL << 4, ["RE_CONTEXT_INVALID_OPS"] = 1UL << 5,
		["RE_DOT_NEWLINE"] = 1UL << 6, ["RE_DOT_NOT_NULL"] = 1UL << 7, ["RE_HAT_LISTS_NOT_NEWLINE"] = 1UL << 8,
		["RE_INTERVALS"] = 1UL << 9, ["RE_LIMITED_OPS"] = 1UL << 10, ["RE_NEWLINE_ALT"] = 1UL << 11,
		["RE_NO_BK_BRACES"] = 1UL << 12, ["RE_NO_BK_PARENS"] = 1UL << 13, ["RE_NO_BK_REFS"] = 1UL << 14,
		["RE_NO_BK_VBAR"] = 1UL << 15, ["RE_NO_EMPTY_RANGES"] = 1UL << 16, ["RE_UNMATCHED_RIGHT_PAREN_ORD"] = 1UL << 17,
		["RE_NO_GNU_OPS"] = 1UL << 19, ["RE_INVALID_INTERVAL_ORD"] = 1UL << 21, ["RE_ICASE"] = 1UL << 22,
		["RE_CONTEXT_INVALID_DUP"] = 1UL << 24, ["RE_NO_SUB"] = 1UL << 25
	};
	internal static JsonSerializerOptions JsonOptions() => new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow };
	internal static GnuProfileManifest Read( Stream source ) {
		GnuProfileManifest manifest;
		try { manifest = JsonSerializer.Deserialize<GnuProfileManifest>( source, JsonOptions() ) ?? throw new InvalidDataException( "Null GNU profile manifest." ); }
		catch ( JsonException error ) { throw new InvalidDataException( "Malformed GNU profile manifest.", error ); }
		if ( manifest.SourceRevision != Revision || manifest.SourcePath != "lib/regex.h" || manifest.Profiles is not { Length: 13 } ) {
			throw new InvalidDataException( "GNU profile source or inventory differs." );
		}
		var names = new HashSet<string>( StringComparer.Ordinal );
		foreach ( var item in manifest.Profiles ) {
			if ( item is null || item.Name is null || !Macros.TryGetValue( item.Name, out var macro ) || !names.Add( item.Name ) ||
				item.Macro != String.Concat( "RE_SYNTAX_", macro ) || item.Bits is null || item.Bits.Distinct( StringComparer.Ordinal ).Count() != item.Bits.Length ||
				item.Bits.Any( bit => bit is null || !Bits.ContainsKey( bit ) ) ||
				!UInt64.TryParse( item.Mask, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var mask ) ||
				item.Bits.Aggregate( 0UL, ( value, bit ) => value | Bits[bit] ) != mask ) {
				throw new InvalidDataException( "Invalid GNU profile composition." );
			}
			var alias = item.Name switch { "Ed" or "Sed" => "PosixBasic", "PosixEgrep" => "Egrep", _ => null };
			if ( item.AliasOf != alias ) { throw new InvalidDataException( "Invalid GNU profile alias." ); }
		}
		foreach ( var item in manifest.Profiles.Where( item => item.AliasOf is not null ) ) {
			if ( item.NumericMask != manifest.Profiles.Single( target => target.Name == item.AliasOf ).NumericMask ) {
				throw new InvalidDataException( "GNU alias composition differs from its target." );
			}
		}
		return manifest;
	}
}

internal sealed record GnuCanonicalProfileCase {
	public required string Id { get; init; }
	public required string Profile { get; init; }
	public required string Classification { get; init; }
	public required string Locale { get; init; }
	public required string Encoding { get; init; }
	public required bool NewlineAnchors { get; init; }
	public required bool IgnoreCase { get; init; }
	public required bool SuppressCaptures { get; init; }
	public required int CaptureCount { get; init; }
	public required string Pattern { get; init; }
	public required string Input { get; init; }
	public required int[][]? Expected { get; init; }
	public required string? Diagnostic { get; init; }
	public required int? PatternIndex { get; init; }
}

internal static class GnuCanonicalProfileCorpus {
	internal static IReadOnlyList<GnuCanonicalProfileCase> Read( Stream source ) {
		var cases = new List<GnuCanonicalProfileCase>(); var ids = new HashSet<string>( StringComparer.Ordinal );
		using var reader = new StreamReader( source );
		while ( reader.ReadLine() is string line ) {
			GnuCanonicalProfileCase item;
			try { item = JsonSerializer.Deserialize<GnuCanonicalProfileCase>( line, GnuCanonicalProfileManifest.JsonOptions() ) ?? throw new InvalidDataException( "Null GNU profile fixture." ); }
			catch ( JsonException error ) { throw new InvalidDataException( "Malformed GNU profile fixture.", error ); }
			if ( String.IsNullOrWhiteSpace( item.Id ) || !ids.Add( item.Id ) || item.Profile is null || !GnuCanonicalProfileManifest.Macros.ContainsKey( item.Profile ) ||
				item.Classification != "gnu-defined" || item.Locale != "C" || item.Encoding != "ASCII" || item.CaptureCount < 0 ||
				item.Pattern is null || item.Input is null || item.Pattern.Any( c => c > '\x7f' ) || item.Input.Any( c => c > '\x7f' ) ) {
				throw new InvalidDataException( "Invalid GNU profile fixture identity or scope." );
			}
			if ( item.Expected is null ) {
				if ( item.Diagnostic is not ( "InvalidInterval" or "InvalidRepetitionOperator" or "UnterminatedSubexpression" or
					"UnmatchedClosingSubexpression" or "InvalidBackReference" or "InvalidCharacterClass" or "InvalidRange" or "UnterminatedBracketExpression" ) ||
					item.PatternIndex is not int position || position < 0 || position >= item.Pattern.Length ) { throw new InvalidDataException( "Unclassified GNU profile error." ); }
			} else {
				if ( item.Diagnostic is not null || item.PatternIndex is not null || item.Expected.Any( span => span is null ) ||
					( item.Expected.Length > 0 && item.Expected.Length != ( item.SuppressCaptures ? 1 : item.CaptureCount + 1 ) ) ) {
					throw new InvalidDataException( "Inconsistent GNU profile result shape." );
				}
				PosixAnchorCorpus.ValidateSpans( item.Expected, item.Input.Length );
			}
			cases.Add( item );
		}
		if ( cases.Count == 0 ) { throw new InvalidDataException( "Empty GNU profile corpus." ); }
		return cases;
	}
}
