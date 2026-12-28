namespace Icod.Expressions.Gnu.Conformance;

internal sealed record GnuRepeatedCaptureCase(
	string Id, string Pattern, string Input, int[][] Expected, int[][]? NativeSuppressed = null,
	bool IgnoreCase = false, string Profile = "PosixBasic"
) {
	internal int[][] Whole => Expected.Length == 0 ? [] : [Expected[0]];
}

internal static class GnuRepeatedCaptureCases {
	private const string Twice = @"\(a*\)\{2\}";
	internal static readonly GnuRepeatedCaptureCase[] All = [
		new( "repeated-empty", Twice + @"\1", "aaa", [], [[0, 0]] ),
		new( "empty-subject", Twice + @"\1", "", [], [[0, 0]] ),
		new( "absent-letter", Twice + @"\1", "AAA", [], [[0, 0]] ),
		new( "ignore-case", Twice + @"\1", "AAA", [], [[0, 0]], IgnoreCase: true ),
		new( "anchored", "^" + Twice + @"\1$", "aaa", [] ),
		new( "delayed-reference", Twice + @"x\1", "aaaxaaa", [] ),
		new( "three-copies", @"\([ab]*\)\{3\}\1", "abaaba", [], [[0, 0]] ),
		new( "open-upper-bound", @"\(.*\)\{2,\}\1", "abcabc", [], [[0, 0]] ),
		new( "finite-upper-bound", @"\(a*\)\{2,3\}\1", "aaaa", [], [[0, 0]] ),
		new( "empty-group", @"\(\)\{2\}\1", "", [], [[0, 0]] ),
		new( "second-register", @"^\(x\)\(a*\)\{2\}\2$", "xaaa", [] ),
		new( "nested-register", @"\(\(a*\)\)\{2\}\2", "aaa", [], [[0, 0]] ),
		new( "repeated-subpattern", @"\(\(ab\)*\)\{2\}\1", "abababab", [], [[0, 0]] ),
		new( "single-empty-reference", @"\(a*\)\1", "z", [[0, 0], [0, 0]] ),
		new( "single-nonempty-reference", @"\(a*\)\1", "aaaa", [[0, 4], [0, 2]] ),
		new( "nonempty-interval", @"\(a\)\{2\}\1", "aaa", [[0, 3], [1, 2]] ),
		new( "nullable-distinct-close", @"^\(a\?\)\{2\}\1$", "aaa", [[0, 3], [1, 2]] ),
		new( "nullable-shared-close", @"^\(a\?\)\{2\}\1$", "aa", [] ),
		new( "capture-only", Twice, "aaa", [[0, 3], [3, 3]] ),
		new( "optional-reference", Twice + @"\1\?", "aaa", [[0, 3], [3, 3]] ),
		new( "other-alternative", Twice + @"\1\|a", "aaa", [[0, 1], [-1, -1]] ),
		new( "other-register", Twice + @"b\(a\)\2", "aaabaa", [[0, 6], [3, 3], [4, 5]] ),
		new( "extended-spelling", @"(a*){2}\1", "aaa", [], [[0, 0]], Profile: "PosixExtended" ),
		new( "sed-alias", Twice + @"\1", "aaa", [], [[0, 0]], Profile: "Sed" ),
		new( "ed-alias", Twice + @"\1", "aaa", [], [[0, 0]], Profile: "Ed" )
	];
}
