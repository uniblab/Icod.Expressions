namespace Icod.Expressions.Gnu.Conformance;

// These are three independently reviewed contracts. Raw native registers may have
// incomplete or reversed bounds and must never be used as managed capture spans.
internal sealed record GnuCompleteSpanCase(
	string Id, string Pattern, string Input, int[][] Posix, int[][] Gnu, int[][] Native,
	int[][] NativeSuppressed, int Start = 0, bool AtStart = false, bool IgnoreCase = false
);

internal static class GnuCompleteSpanCases {
	private const string Enclosing = @"\(\(a*b*\)\{2,\}\2\)";
	internal static readonly GnuCompleteSpanCase[] All = [
		new( "enclosing", "^" + Enclosing + "$", "baba", [], [[0, 4], [0, 4], [1, 3]], [[0, 4], [0, -1], [0, -1]], [[0, 4]] ),
		new( "open-end", Enclosing, "baba", [[0, 1], [0, 1], [1, 1]], [[0, 4], [0, 4], [1, 3]], [[0, 4], [0, -1], [0, -1]], [[0, 4]] ),
		new( "offset", Enclosing, "xbaba", [[1, 2], [1, 2], [2, 2]], [[1, 5], [1, 5], [2, 4]], [[1, 5], [1, 0], [1, 0]], [[1, 5]], Start: 1, AtStart: true ),
		new( "nested", @"^\(\(\(a*b*\)\{2,\}\3\)\)$", "baba", [], [[0, 4], [0, 4], [0, 4], [1, 3]], [[0, 4], [0, -1], [0, -1], [0, -1]], [[0, 4]] ),
		new( "later", Enclosing + @"\(b\)\3$", "bababb", [[3, 6], [3, 4], [4, 4], [4, 5]], [[0, 6], [0, 4], [1, 3], [-1, -1]], [[0, 6], [0, -1], [0, -1], [-1, -1]], [[0, 6]] ),
		new( "empty-tail", "^" + Enclosing + @"\(a*\)$", "baba", [], [[0, 4], [0, 4], [1, 3], [-1, -1]], [[0, 4], [0, -1], [0, -1], [-1, -1]], [[0, 4]] ),
		new( "absent-tail", "^" + Enclosing + @"\(x\)\{0,1\}$", "baba", [], [[0, 4], [0, 4], [1, 3], [-1, -1]], [[0, 4], [0, -1], [0, -1], [-1, -1]], [[0, 4]] ),
		new( "extra-reference", "^" + Enclosing + @"\2$", "babaab", [], [[0, 6], [0, 6], [1, 3]], [[0, 6], [0, -1], [0, -1]], [[0, 6]] ),
		new( "outer-reference", "^" + Enclosing + @"\1$", "babababa", [], [[0, 8], [0, 4], [1, 3]], [[0, 8], [0, -1], [0, -1]], [[0, 8]] ),
		new( "plain", @"^\(\(ab\)\{2,\}\2\)$", "ababab", [[0, 6], [0, 6], [2, 4]], [[0, 6], [0, 6], [2, 4]], [[0, 6], [0, 6], [2, 4]], [[0, 6]] ),
		new( "empty", @"^\(\(a*\)\)\(x\)\{0,1\}$", "", [[0, 0], [0, 0], [0, 0], [-1, -1]], [[0, 0], [0, 0], [0, 0], [-1, -1]], [[0, 0], [0, 0], [0, 0], [-1, -1]], [[0, 0]] ),
		new( "nonempty", "^" + Enclosing + "$", "bbb", [[0, 3], [0, 3], [3, 3]], [], [], [] ),
		new( "no-match", "^" + Enclosing + "$", "c", [], [], [], [] ),
		new( "bounded", @"^\(\(a*b*\)\{2,3\}\2\)$", "baba", [], [], [], [] ),
		new( "case-fold", "^" + Enclosing + "$", "BABA", [], [[0, 4], [0, 4], [1, 3]], [[0, 4], [0, -1], [0, -1]], [[0, 4]], IgnoreCase: true ),
		new( "exact-zero", Enclosing, "baba", [[0, 1], [0, 1], [1, 1]], [[0, 4], [0, 4], [1, 3]], [[0, 4], [0, -1], [0, -1]], [[0, 4]], AtStart: true )
	];
}
