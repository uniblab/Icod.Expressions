namespace Icod.Expressions.Gnu.Conformance;

internal sealed record GnuRepeatedCaptureCase(
	string Id, string Pattern, string Input, int[][] Expected, int[][]? NativeSuppressed = null,
	bool IgnoreCase = false, string Profile = "PosixBasic", int Start = 0, bool AtStart = false
) {
	internal int[][] Whole => Expected.Length == 0 ? [] : [Expected[0]];
}

internal static class GnuRepeatedCaptureCases {
	private const string Twice = @"\(a*\)\{2\}";
	private const string OptionalTail = @"^\(a\?\)\{2,\}\1$";
	private const string AlternatingTail = @"^\(a\|aa\)\{2,3\}\1$";
	private const string RunTail = @"^\(a*b*\)\{2,\}\1$";
	private const string RunSearch = @"\(a*b*\)\{2,\}\1";
	private const string SearchTail = @"\(a\?\)\{2,\}\1";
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
		new( "ed-alias", Twice + @"\1", "aaa", [], [[0, 0]], Profile: "Ed" ),
		new( "optional-tail-three", OptionalTail, "aaa", [[0, 3], [2, 3]] ),
		new( "optional-tail-four", OptionalTail, "aaaa", [[0, 4], [3, 4]] ),
		new( "optional-tail-five", OptionalTail, "aaaaa", [[0, 5], [4, 5]] ),
		new( "bounded-alternatives-five", AlternatingTail, "aaaaa", [] ),
		new( "open-alternatives-five", @"^\(a\|aa\)\{2,\}\1$", "aaaaa", [] ),
		new( "runs-baba", RunTail, "baba", [[0, 4], [1, 3]] ),
		new( "runs-baaba", RunTail, "baaba", [[0, 5], [1, 4]] ),
		new( "runs-ababa", RunTail, "ababa", [[0, 5], [2, 4]] ),
		new( "runs-bbaba", RunTail, "bbaba", [[0, 5], [2, 4]] ),
		new( "runs-babba", RunTail, "babba", [[0, 5], [1, 4]] ),
		new( "bounded-alternatives-four", AlternatingTail, "aaaa", [[0, 4], [2, 3]] ),
		new( "bounded-runs", @"^\(a*b*\)\{2,3\}\1$", "baba", [] ),
		new( "three-required-runs", @"^\(a*b*\)\{3,\}\1$", "bababa", [[0, 6], [3, 5]] ),
		new( "second-register-tail", @"^\(x\)\(a*b*\)\{2,\}\2$", "xbaba", [[0, 5], [0, 1], [2, 4]] ),
		new( "aliased-tail", @"^\(\(a*b*\)\)\{2,\}\2$", "baba", [[0, 4], [1, 3], [1, 3]] ),
		new( "tail-with-suffix", @"^x\(a*b*\)\{2,\}\1z$", "xbabaz", [[0, 6], [2, 4]] ),
		new( "tail-then-second-reference", @"^\(a*b*\)\{2,\}\1\1$", "babaab", [[0, 6], [1, 3]] ),
		new( "extended-optional-tail", @"^(a?){2,}\1$", "aaaa", [[0, 4], [3, 4]], Profile: "PosixExtended" )
	];

	internal static readonly GnuRepeatedCaptureCase[] Searches = [
		new( "reject-first-start", SearchTail, "zaaaa!", [], [[0, 0]] ),
		new( "resume-at-one", SearchTail, "zaaaa!", [[1, 5], [4, 5]], Start: 1 ),
		new( "require-zero", SearchTail, "zaaaa!", [], [[0, 0]], AtStart: true ),
		new( "require-one", SearchTail, "zaaaa!", [[1, 5], [4, 5]], Start: 1, AtStart: true ),
		new( "start-at-end", SearchTail, "zaaaa!", [], [[6, 6]], Start: 6 ),
		new( "bounded-interval", @"\(a\?\)\{2,3\}\1", "zaaaa!", [], [[0, 0]] ),
		new( "partial-run", SearchTail, "aazaaaa!", [], [[0, 0]] ),
		new( "suffix-allows-retry", SearchTail + "b", "zaaaab", [[1, 6], [4, 5]] ),
		new( "suffix-at-first-start", SearchTail + "b", "bzaaaab", [], [[0, 1]] ),
		new( "suffix-at-intermediate-start", SearchTail + "b", "zbzaaaab", [], [[1, 2]] ),
		new( "end-anchor-allows-retry", SearchTail + "$", "zaaaa", [[1, 5], [4, 5]] ),
		new( "consumed-prefix-allows-retry", "x" + SearchTail, "xzaaxaaaa!", [[4, 9], [8, 9]] ),
		new( "same-start-shorter-alternative", SearchTail + @"xyz\|x", "xyzaaaa", [[0, 1], [-1, -1]], [[0, 3]] ),
		new( "later-alternative", SearchTail + @"\|b", "zbaaaa!", [], [[0, 0]] ),
		new( "same-start-empty-alternative", SearchTail + @"\|", "zaaa!", [[0, 0], [-1, -1]] ),
		new( "nonempty-group-allows-retry", @"\(a\|aa\)\{2,3\}\1b", "aaaaabaaaab", [[1, 6], [3, 4]] ),
		new( "reference-after-literal", SearchTail + @"x\1", "xzaaaaxaaaa", [[2, 8], [5, 6]] ),
		new( "references-at-same-position", SearchTail + @"\1", "zaaaa!", [], [[0, 0]] ),
		new( "earlier-register", @"\(\)\1\(a\?\)\{2,\}\2", "zaaaa!", [], [[0, 0]] ),
		new( "aliased-register-after-literal", @"\(\(a\?\)\)\{2,\}\2x\1", "xzaaaaxaaaa", [[2, 8], [5, 6], [5, 6]] ),
		new( "nullable-prefix", "x*" + SearchTail, "zzaaaa!", [], [[0, 0]] ),
		new( "word-boundary-allows-retry", @"\b" + SearchTail, "!aaa", [[1, 4], [3, 4]] ),
		new( "case-folded-search", SearchTail, "zAAAA!", [], [[0, 0]], IgnoreCase: true ),
		new( "case-folded-offset", SearchTail, "zAAAA!", [[1, 5], [4, 5]], IgnoreCase: true, Start: 1 ),
		new( "extended-profile", @"(a?){2,}\1", "zaaaa!", [], [[0, 0]], Profile: "PosixExtended" ),
		new( "sed-profile", SearchTail, "zaaaa!", [], [[0, 0]], Profile: "Sed" )
	];

	internal static readonly GnuRepeatedCaptureCase[] Composed = [
		new( "separated-aaab", SearchTail + @"b\1", "aaab", [[0, 4], [2, 3]] ),
		new( "separated-aaaab", SearchTail + @"b\1", "aaaab", [[0, 5], [3, 4]] ),
		new( "separated-baaab", SearchTail + @"b\1", "baaab", [[1, 5], [3, 4]] ),
		new( "separated-aaabb", SearchTail + @"b\1", "aaabb", [[0, 4], [2, 3]] ),
		new( "adjacent-aaa", SearchTail + @"\1", "aaa", [[0, 3], [2, 3]] ),
		new( "adjacent-aaaa", SearchTail + @"\1", "aaaa", [[0, 4], [3, 4]] ),
		new( "adjacent-aaab", SearchTail + @"\1", "aaab", [[0, 3], [2, 3]] ),
		new( "adjacent-aaaaa", SearchTail + @"\1", "aaaaa", [[0, 5], [4, 5]] ),
		new( "adjacent-aaaba", SearchTail + @"\1", "aaaba", [[0, 3], [2, 3]] ),
		new( "adjacent-aaaab", SearchTail + @"\1", "aaaab", [[0, 4], [3, 4]] ),
		new( "adjacent-aaabb", SearchTail + @"\1", "aaabb", [[0, 3], [2, 3]] ),
		new( "overlap-aaa", "a*" + SearchTail, "aaa", [], [[0, 0]] ),
		new( "overlap-aaaa", "a*" + SearchTail, "aaaa", [], [[0, 0]] ),
		new( "overlap-aaab", "a*" + SearchTail, "aaab", [], [[0, 0]] ),
		new( "overlap-aaaaa", "a*" + SearchTail, "aaaaa", [], [[0, 0]] ),
		new( "overlap-aaaba", "a*" + SearchTail, "aaaba", [], [[0, 0]] ),
		new( "overlap-aaaab", "a*" + SearchTail, "aaaab", [], [[0, 0]] ),
		new( "overlap-aaabb", "a*" + SearchTail, "aaabb", [], [[0, 0]] ),
		new( "overlap-suffix-aaab", "a*" + SearchTail + "b", "aaab", [], [[3, 4]] ),
		new( "overlap-suffix-aaaba", "a*" + SearchTail + "b", "aaaba", [], [[3, 4]] ),
		new( "overlap-suffix-aaaab", "a*" + SearchTail + "b", "aaaab", [], [[4, 5]] ),
		new( "overlap-suffix-aaabb", "a*" + SearchTail + "b", "aaabb", [], [[3, 4]] ),
		new( "consuming-second", SearchTail + @"b\1", "aaaba", [[0, 5], [2, 3]] ),
		new( "multiple-after-separator", SearchTail + @"b\1\1$", "aaaba", [[0, 5], [2, 3]] ),
		new( "later-group-required", SearchTail + @"\(b\)\2\1", "aaabba", [[0, 6], [2, 3], [-1, -1]] ),
		new( "different-structural-span", RunSearch + @"c\1$", "babaca", [[0, 6], [1, 3]] ),
		new( "reported-span-cannot-satisfy", RunSearch + @"c\1$", "babacab", [] ),
		new( "structural-empty-with-runs", RunSearch + @"c\1$", "babac", [[0, 5], [1, 3]] ),
		new( "later-ab-in-register", RunSearch + @"\1", "bababab", [[0, 7], [3, 5]] ),
		new( "later-ab-at-end", RunSearch + @"\1$", "bababab", [[0, 7], [3, 5]] ),
		new( "references-share-capture", RunSearch + @"\1$", "bababaaaa", [[0, 9], [3, 5]] ),
		new( "earlier-ab-at-end", RunSearch + @"\1$", "bababa", [[0, 6], [1, 3]] ),
		new( "different-final-iteration", RunSearch + @"\1$", "babaaba", [[0, 7], [1, 3]] ),
		new( "repeated-later-ab", RunSearch + @"\1", "babababab", [[0, 9], [5, 7]] ),
		new( "later-ba-in-register", @"\(b*a*\)\{2,\}\1\1", "abababa", [[0, 7], [3, 5]] ),
		new( "later-ab-after-start", RunSearch + @"\1$", "zbababab", [[1, 8], [4, 6]], Start: 1, AtStart: true ),
		new( "two-alias-registers", @"\(\(a*b*\)\)\{2,\}\1\2$", "bababab", [[0, 7], [3, 5], [3, 5]] ),
		new( "unanchored-before-trailer", RunSearch + @"\1", "babababx", [[0, 7], [3, 5]] ),
		new( "end-anchor-after-trailer", RunSearch + @"\1$", "babababx", [], [[8, 8]] ),
		new( "group-after-register-retry", RunSearch + @"\1\(x\)", "babababx", [[0, 8], [3, 5], [-1, -1]] ),
		new( "consuming-path-before-cycle", RunSearch + @"\1$", "babaaa", [[0, 6], [3, 4]] ),
		new( "cycle-after-suffix-failure", RunSearch + @"b\1$", "babaab", [[0, 6], [1, 3]] ),
		new( "two-interval-registers", SearchTail + @"x\(b\?\)\{2,\}\2z\1\2$", "aaaxbbbzab", [[0, 10], [2, 3], [-1, -1]] ),
		new( "frozen-later-group", SearchTail + @"\(b\)\1", "aaab", [[0, 4], [2, 3], [-1, -1]] ),
		new( "earlier-group-preserved", @"\(x\)\(a\?\)\{2,\}\2b\1\2", "xaaabx", [[0, 6], [0, 1], [3, 4]] ),
		new( "direct-alias", @"\(\(a\?\)\)\{2,\}\2b\1", "aaab", [[0, 4], [2, 3], [2, 3]] ),
		new( "disjoint-prefix", "b*" + SearchTail, "baaaa", [[0, 5], [4, 5]] ),
		new( "limited-overlap", @"a\?\(a\?\)\{2,\}\1", "aaaa", [[0, 4], [3, 4]] ),
		new( "bounded-overlap", @"a*\(a\?\)\{2,3\}\1", "aaaaa", [], [[0, 0]] ),
		new( "bounded-second", @"\(a\?\)\{2,3\}\1\1", "aaaaa", [[0, 5], [2, 3]] ),
		new( "nonnullable-prefix-control", @"a*\(b\)\{2,\}\1", "aaabbb", [[0, 6], [4, 5]] ),
		new( "three-required", @"\(a\?\)\{3,\}\1\1", "aaaa", [[0, 4], [3, 4]] ),
		new( "overlap-beyond-start", "a*" + SearchTail, "zzaaaa", [], [[2, 2]], Start: 2, AtStart: true ),
		new( "restart-with-second", SearchTail + @"\1", "zaaaa!", [[1, 5], [4, 5]], Start: 1, AtStart: true ),
		new( "folded-interval", SearchTail + @"b\1", "aAAbA", [[0, 5], [2, 3]], IgnoreCase: true ),
		new( "extended-spelling", @"(a?){2,}\1\1", "aaa", [[0, 3], [2, 3]], Profile: "PosixExtended" ),
		new( "sed-alias", "a*" + SearchTail, "aaaa", [], [[0, 0]], Profile: "Sed" )
	];

	internal static readonly string[] ConsecutiveRunReferences = [RunSearch + @"\1", RunSearch + @"\1$"];

	// Exercise the original fourteen compositions and their prefix, suffix and alias controls.
	internal static readonly string[] ComposedPatterns = [
		SearchTail + "b", SearchTail + @"b\1", SearchTail + @"\1", SearchTail + "$",
		SearchTail + "a*", SearchTail + "b*", SearchTail + @"b\|a", SearchTail + @"b\|ba", SearchTail + @"\|b",
		"a" + SearchTail, "a" + SearchTail + "b", "a*" + SearchTail, "a*" + SearchTail + "b", @"\(\)\1\(a\?\)\{2,\}\2",
		SearchTail + @"b\1\1$", SearchTail + @"\(b\)\1", SearchTail + @"\(b\)\2\1", SearchTail + @"b\1$",
		..ConsecutiveRunReferences, RunSearch + @"b\1$", RunSearch + @"b\1",
		@"\(\(a\?\)\)\{2,\}\1b\2", @"a\?" + SearchTail, "b*" + SearchTail, @"\(a*\)\(a\?\)\{2,\}\2",
		@"a*\(a\?\)\{2,3\}\1", @"a*\(a\|aa\)\{2,3\}\1", @"a*\(b\)\{2,\}\1",
		@"\(a\|b\|\)\{2,\}\1b\1$", @"\(a\?\)\{3,\}\1b\1$", @"\(a\?\)\{2,3\}\1b\1$"
	];
}
