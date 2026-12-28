namespace Icod.Expressions.Conformance;

internal enum CaptureDifference { None, CaseClosure, SubpatternSelection, RepeatedCaptureScope }

// Spans are half-open UTF-8 byte offsets, starting with the whole match.
// [] means no match. [-1, -1] is a nonparticipating numbered capture.
internal sealed record PosixCUtf8CaptureCase(
	string Id, string Dialect, string Pattern, string Input, bool IgnoreCase,
	int[][] ManagedBytes, int[][] GlibcBytes, CaptureDifference Difference = CaptureDifference.None
);

internal static class PosixCUtf8CaptureCorpus {
	internal static readonly PosixCUtf8CaptureCase[] Cases = [
		new( "bre-latin-fold", "BRE", @"\(é\)\1", "xéÉ", true,
			[[1, 5], [1, 3]], [[1, 5], [1, 3]] ),
		new( "bre-supplementary-fold", "BRE", @"\(𐐨\)\1", "x𐐨𐐀", true,
			[[1, 9], [1, 5]], [[1, 9], [1, 5]] ),
		new( "bre-kelvin-literal", "BRE", @"\(k\)\1", "xKk", true,
			[[1, 5], [1, 4]], [], CaptureDifference.CaseClosure ),
		new( "bre-wider-reference", "BRE", @"^\(.\)\1$", "kK", true,
			[[0, 4], [0, 1]], [], CaptureDifference.CaseClosure ),
		new( "bre-narrower-reference", "BRE", @"^\(.\)\1$", "Kk", true,
			[[0, 4], [0, 3]], [], CaptureDifference.CaseClosure ),
		new( "bre-sensitive-reference", "BRE", @"\(é\)\1", "xéÉ", false,
			[], [] ),
		new( "bre-retry", "BRE", @"\(é\)\1", "😀é!éé", false,
			[[7, 11], [7, 9]], [[7, 11], [7, 9]] ),
		new( "bre-sequence-fold", "BRE", @"^\(é𐐀\)\1$", "é𐐀É𐐨", true,
			[[0, 12], [0, 6]], [[0, 12], [0, 6]] ),
		new( "bre-two-registers", "BRE", @"^\(.\)\(.\)\2\1$", "é𐐨𐐀É", true,
			[[0, 12], [0, 2], [2, 6]], [[0, 12], [0, 2], [2, 6]] ),
		new( "bre-empty-reference", "BRE", @"^\(é*\)\1界$", "界", false,
			[[0, 3], [0, 0]], [[0, 3], [0, 0]] ),
		new( "bre-absent-reference", "BRE", @"^\(é\)\{0,1\}\1界$", "界", false,
			[], [] ),
		new( "bre-repeated-parent-reference", "BRE", @"^\(é\(界\)*\)*\2$", "é界é界", false,
			[], [[0, 10], [5, 7], [2, 5]], CaptureDifference.RepeatedCaptureScope ),
		new( "bre-combining-sequence", "BRE", "^\\(e\u0301\\)\\1$", "e\u0301e\u0301", false,
			[[0, 6], [0, 3]], [[0, 6], [0, 3]] ),
		new( "bre-no-normalization", "BRE", "^\\(e\u0301\\)\\1$", "e\u0301é", true,
			[], [] ),
		new( "ere-adjacent-repetitions", "ERE", "(é*)(é*)", "éé", false,
			[[0, 4], [0, 4], [4, 4]], [[0, 4], [0, 4], [4, 4]] ),
		new( "ere-short-alternative-first", "ERE", "(é|éé)(é*)", "éé", false,
			[[0, 4], [0, 4], [4, 4]], [[0, 4], [0, 2], [2, 4]], CaptureDifference.SubpatternSelection ),
		new( "ere-repeated-parent", "ERE", "(é(a)?)+", "xéaé", false,
			[[1, 6], [4, 6], [-1, -1]], [[1, 6], [4, 6], [3, 4]], CaptureDifference.RepeatedCaptureScope ),
		new( "ere-empty-after-supplementary", "ERE", "(𐐨?)(a?)", "𐐨", false,
			[[0, 4], [0, 4], [4, 4]], [[0, 4], [0, 4], [4, 4]] ),
		new( "ere-disjoint-repetitions", "ERE", "^(é+)(𐐨+)$", "éé𐐨𐐨", false,
			[[0, 12], [0, 4], [4, 12]], [[0, 12], [0, 4], [4, 12]] ),
		new( "ere-long-alternative-first", "ERE", "(éé|é)(é*)", "éé", false,
			[[0, 4], [0, 4], [4, 4]], [[0, 4], [0, 4], [4, 4]] ),
		new( "ere-earliest-start", "ERE", "(é|𐐨𐐨)", "xé𐐨𐐨", false,
			[[1, 3], [1, 3]], [[1, 3], [1, 3]] ),
		new( "ere-absent-branch", "ERE", "(é|(𐐨))", "é", false,
			[[0, 2], [0, 2], [-1, -1]], [[0, 2], [0, 2], [-1, -1]] ),
		new( "ere-final-empty-child", "ERE", "^((é*)𐐨)+$", "é𐐨𐐨", false,
			[[0, 10], [6, 10], [6, 6]], [[0, 10], [6, 10], [6, 6]] ),
		new( "ere-combining-captures", "ERE", "^(e)(\u0301)$", "e\u0301", false,
			[[0, 3], [0, 1], [1, 3]], [[0, 3], [0, 1], [1, 3]] ),
		new( "ere-retry", "ERE", "(é)(𐐨)", "😀é!é𐐨", false,
			[[7, 13], [7, 9], [9, 13]], [[7, 13], [7, 9], [9, 13]] ),
		new( "ere-sensitive-literals", "ERE", "(é)(𐐨)", "😀É𐐀", false,
			[], [] )
	];
}
