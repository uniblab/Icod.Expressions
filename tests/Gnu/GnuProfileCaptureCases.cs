namespace Icod.Expressions.Gnu.Conformance;

internal sealed record GnuProfileCaptureCase(
	string Id, string Basic, string Extended, string Input, int[][] Managed, int[][] Native,
	int[][] NativeSuppressed, int Start = 0, bool AtStart = false, bool IgnoreCase = false
) {
	internal string Pattern( GnuRegexOptions options ) => options.BareGroupParentheses ? Extended : Basic;
}

internal sealed record GnuProfileSyntaxCase( string Id, string Profile, string Pattern, string Input, int[][] Expected );

internal static class GnuProfileCaptureCases {
	// Explicit inventory, including aliases. Awk and PosixMinimalExtended have literal digits.
	internal static readonly string[] ReferenceProfiles = ["Emacs", "GnuAwk", "PosixAwk", "Grep", "Egrep", "PosixEgrep", "Ed", "Sed", "PosixBasic", "PosixMinimalBasic", "PosixExtended"];
	internal static GnuRegexOptions Profile( string name ) => (GnuRegexOptions)typeof(GnuRegexProfiles).GetProperty( name )!.GetValue( null )!;
	// Interval spellings also work in profiles without the + and ? operators.
	internal static IEnumerable<(string Pattern, string Input, int[][] Expected)> RepeatedSpans( GnuRegexOptions profile ) {
		var bare = profile.BareGroupParentheses;
		yield return (bare ? @"(a{1,}){1,}\1" : @"\(a\{1,\}\)\{1,\}\1", "aaa", [[0, 2], [0, 1]]);
		yield return (bare ? @"(a{0,1}){2,}b\1" : @"\(a\{0,1\}\)\{2,\}b\1", "aaab", [[0, 4], [2, 3]]);
		yield return (bare ? @"(a{0,1}){2}\1" : @"\(a\{0,1\}\)\{2\}\1", "baaa", []);
		yield return (bare ? @"((a*)b){0,1}\2" : @"\(\(a*\)b\)\{0,1\}\2", "ab", []);
		yield return (bare ? @"((a{0,1})(b{0,1})){1,}\1" : @"\(\(a\{0,1\}\)\(b\{0,1\}\)\)\{1,\}\1", "bb", [[0, 2], [0, 1], [0, 0], [0, 1]]);
	}

	internal static readonly GnuProfileCaptureCase[] All = [
		new( "fixed-empty", @"\(a*\)\{2\}\1", @"(a*){2}\1", "aaa", [], [], [[0, 0]] ),
		new( "empty-input", @"\(a*\)\{2\}\1", @"(a*){2}\1", "", [], [], [[0, 0]] ),
		new( "fixed-nonempty", @"\(a\)\{2\}\1", @"(a){2}\1", "aaa", [[0, 3], [1, 2]], [[0, 3], [1, 2]], [[0, 3]] ),
		new( "bounded-empty", @"\(a*\)\{2,3\}\1", @"(a*){2,3}\1", "aaaa", [], [], [[0, 0]] ),
		new( "variable-anchored", @"^\(a*b*\)\{2,\}\1$", @"^(a*b*){2,}\1$", "baba", [[0, 4], [1, 3]], [[0, 4], [1, 3]], [[0, 4]] ),
		new( "variable-later", @"\(a*b*\)\{2,\}\1", @"(a*b*){2,}\1", "babababa", [[0, 8], [3, 5]], [[0, 8], [3, 5]], [[0, 8]] ),
		new( "consecutive", @"^\(a*b*\)\{2,\}\1\1$", @"^(a*b*){2,}\1\1$", "babaab", [[0, 6], [1, 3]], [[0, 6], [1, 3]], [[0, 6]] ),
		new( "later-group", @"\(a*b*\)\{2,\}\1\1\(b\)\2$", @"(a*b*){2,}\1\1(b)\2$", "baaabb", [[0, 6], [1, 2], [-1, -1]], [[0, 6], [1, 2], [-1, -1]], [[0, 6]] ),
		new( "consuming-suffix", @"\(a*b*\)\{2,\}\1a*\1$", @"(a*b*){2,}\1a*\1$", "babababa", [[0, 8], [3, 5]], [[0, 8], [3, 5]], [[0, 8]] ),
		new( "offset", @"\(a*b*\)\{2,\}\1", @"(a*b*){2,}\1", "xbabababa!", [[1, 9], [4, 6]], [[1, 9], [4, 6]], [[1, 9]], Start: 1, AtStart: true ),
		new( "nonnullable-later", @"\(a\)\{2,\}\1\1\(b\)\2$", @"(a){2,}\1\1(b)\2$", "aaaabb", [[0, 6], [1, 2], [4, 5]], [[0, 6], [1, 2], [4, 5]], [[0, 6]] ),
		new( "repeated-alias", @"^\(\(a*b*\)\)\{2,\}\2$", @"^((a*b*)){2,}\2$", "baba", [[0, 4], [1, 3], [1, 3]], [[0, 4], [1, 3], [1, 3]], [[0, 4]] ),
		new( "enclosing", @"^\(\(a*b*\)\{2,\}\2\)$", @"^((a*b*){2,}\2)$", "baba", [[0, 4], [0, 4], [1, 3]], [[0, 4], [0, -1], [0, -1]], [[0, 4]] ),
		new( "outer-reference", @"^\(\(a*b*\)\{2,\}\2\)\1$", @"^((a*b*){2,}\2)\1$", "babababa", [[0, 8], [0, 4], [1, 3]], [[0, 8], [0, -1], [0, -1]], [[0, 8]] ),
		new( "nested-enclosing", @"^\(\(\(a*b*\)\{2,\}\3\)\)$", @"^(((a*b*){2,}\3))$", "baba", [[0, 4], [0, 4], [0, 4], [1, 3]], [[0, 4], [0, -1], [0, -1], [0, -1]], [[0, 4]] ),
		new( "enclosing-offset", @"\(\(a*b*\)\{2,\}\2\)", @"((a*b*){2,}\2)", "xbaba", [[1, 5], [1, 5], [2, 4]], [[1, 5], [1, 0], [1, 0]], [[1, 5]], Start: 1, AtStart: true ),
		new( "empty-and-absent", @"^\(\(a*\)\)\(x\)\{0,1\}$", @"^((a*))(x){0,1}$", "", [[0, 0], [0, 0], [0, 0], [-1, -1]], [[0, 0], [0, 0], [0, 0], [-1, -1]], [[0, 0]] ),
		new( "folded", @"^\(\(a*b*\)\{2,\}\2\)$", @"^((a*b*){2,}\2)$", "BABA", [[0, 4], [0, 4], [1, 3]], [[0, 4], [0, -1], [0, -1]], [[0, 4]], IgnoreCase: true ),
		new( "no-match", @"^\(\(a*b*\)\{2,\}\2\)$", @"^((a*b*){2,}\2)$", "c", [], [], [] ),
		new( "bounded-run", @"^\(a*b*\)\{2,3\}\1$", @"^(a*b*){2,3}\1$", "baba", [], [], [] )
	];
	internal static readonly GnuProfileCaptureCase[] Alternatives = [
		new( "alternating", @"\(a*\|b*\)\{2,\}\1\1", @"(a*|b*){2,}\1\1", "baaaa", [[0, 4], [0, 0]], [[0, 4], [0, 0]], [[0, 4]] ),
		new( "alternating-offset", @"\(a*\|b*\)\{2,\}\1\1", @"(a*|b*){2,}\1\1", "xbaaaa", [[1, 5], [1, 1]], [[1, 5], [1, 1]], [[1, 5]], Start: 1, AtStart: true )
	];
	internal static readonly GnuProfileSyntaxCase[] Literals = [
		new( "minimal-basic-literal-bar", "PosixMinimalBasic", @"\(a*\|b*\)\1", "||", [[0, 2], [0, 1]] ),
		new( "awk-literal-interval", "Awk", @"(a*){2}\1", "aa{2}1", [[0, 6], [0, 2]] ),
		new( "awk-reference-miss", "Awk", @"(a*)\1", "aaaa", [] ),
		new( "awk-literal-digit", "Awk", @"(a*)\1", "aa1", [[0, 3], [0, 2]] ),
		new( "awk-star-repeat", "Awk", @"(a)*\1", "aa1", [[0, 3], [1, 2]] ),
		new( "minimal-literal-digit", "PosixMinimalExtended", @"(a*){2}\1", "aa1", [[0, 3], [2, 2]] ),
		new( "minimal-reference-miss", "PosixMinimalExtended", @"(a*){2}\1", "aaa", [] ),
		new( "minimal-nonempty", "PosixMinimalExtended", @"(a){2}\1", "aa1", [[0, 3], [1, 2]] ),
		new( "minimal-group-only", "PosixMinimalExtended", @"(a*){2}", "aaa", [[0, 3], [3, 3]] )
	];
	internal static IEnumerable<string> SearchPatterns( GnuRegexOptions options ) {
		var group = options.BareGroupParentheses ? "(a*b*){2,}" : @"\(a*b*\)\{2,\}";
		yield return group + @"\1";
		yield return group + @"\1\1";
		yield return "a*" + group + @"\1\1";
		yield return group + @"\1\1" + ( options.BareGroupParentheses ? "(b)" : @"\(b\)" ) + @"\2$";
	}
}
