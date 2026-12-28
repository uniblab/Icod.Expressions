namespace Icod.Expressions.Conformance;

internal enum NativeOutcome { Match, NoMatch, InvalidClass, InvalidCollation }
internal enum LocaleDifference { None, ExtraClass, CaseClosure, UncasedLetter, MultibyteCollation }

// The managed result and the glibc 2.41 observation are independent columns.
// Patterns have no captures and are anchored to the complete UTF-8 subject.
internal sealed record PosixCUtf8Case(
	string Id, string Atom, string Input, bool IgnoreCase, bool Matches, NativeOutcome Glibc,
	LocaleDifference Difference = LocaleDifference.None
) {
	internal string Pattern => String.Concat( "^", Atom, "$" );
}

internal static class PosixCUtf8Corpus {
	internal static readonly PosixCUtf8Case[] Cases = [
		new( "latin-alpha", "[[:alpha:]]", "é", false, true, NativeOutcome.Match ),
		new( "cjk-alnum", "[[:alnum:]]", "中", false, true, NativeOutcome.Match ),
		new( "arabic-alpha", "[[:alpha:]]", "٣", false, true, NativeOutcome.Match ),
		new( "arabic-digit", "[[:digit:]]", "٣", false, false, NativeOutcome.NoMatch ),
		new( "ascii-digit", "[[:digit:]]", "3", false, true, NativeOutcome.Match ),
		new( "fullwidth-hex", "[[:xdigit:]]", "Ａ", false, false, NativeOutcome.NoMatch ),
		new( "ascii-hex", "[[:xdigit:]]", "A", false, true, NativeOutcome.Match ),
		new( "em-blank", "[[:blank:]]", "\u2003", false, true, NativeOutcome.Match ),
		new( "em-space", "[[:space:]]", "\u2003", false, true, NativeOutcome.Match ),
		new( "nbsp-space", "[[:space:]]", "\u00a0", false, false, NativeOutcome.NoMatch ),
		new( "nbsp-punct", "[[:punct:]]", "\u00a0", false, true, NativeOutcome.Match ),
		new( "line-control", "[[:cntrl:]]", "\u2028", false, true, NativeOutcome.Match ),
		new( "line-print", "[[:print:]]", "\u2028", false, false, NativeOutcome.NoMatch ),
		new( "emoji-print", "[[:print:]]", "😀", false, true, NativeOutcome.Match ),
		new( "emoji-graph", "[[:graph:]]", "😀", false, true, NativeOutcome.Match ),
		new( "emoji-punct", "[[:punct:]]", "😀", false, true, NativeOutcome.Match ),
		new( "unassigned-graph", "[[:graph:]]", "\u0378", false, false, NativeOutcome.NoMatch ),
		new( "combining-punct", "[[:punct:]]", "\u0301", false, true, NativeOutcome.Match ),
		new( "combining", "[[:combining:]]", "\u0301", false, true, NativeOutcome.InvalidClass, LocaleDifference.ExtraClass ),
		new( "level-three", "[[:combining_level3:]]", "\u0334", false, true, NativeOutcome.InvalidClass, LocaleDifference.ExtraClass ),
		new( "below-level-three", "[[:combining_level3:]]", "\u0301", false, false, NativeOutcome.InvalidClass, LocaleDifference.ExtraClass ),
		new( "greek-upper", "[[:upper:]]", "Ω", false, true, NativeOutcome.Match ),
		new( "greek-lower", "[[:lower:]]", "Ω", false, false, NativeOutcome.NoMatch ),
		new( "greek-fold", "[[:lower:]]", "Ω", true, true, NativeOutcome.Match ),
		new( "deseret-upper", "[[:upper:]]", "𐐀", false, true, NativeOutcome.Match ),
		new( "deseret-lower", "[[:lower:]]", "𐐨", false, true, NativeOutcome.Match ),
		new( "uncased-upper", "[[:upper:]]", "中", true, false, NativeOutcome.Match, LocaleDifference.UncasedLetter ),
		new( "uncased-lower", "[[:lower:]]", "中", true, false, NativeOutcome.Match, LocaleDifference.UncasedLetter ),
		new( "negated-alpha", "[^[:alpha:]]", "é", false, false, NativeOutcome.NoMatch ),
		new( "sensitive", "é", "É", false, false, NativeOutcome.NoMatch ),
		new( "folded", "é", "É", true, true, NativeOutcome.Match ),
		new( "decomposed", "é", "e\u0301", true, false, NativeOutcome.NoMatch ),
		new( "deseret-fold", "𐐀", "𐐨", true, true, NativeOutcome.Match ),
		new( "final-sigma", "σ", "ς", true, true, NativeOutcome.Match ),
		new( "long-s", "s", "ſ", true, true, NativeOutcome.Match ),
		new( "kelvin", "k", "K", true, true, NativeOutcome.NoMatch, LocaleDifference.CaseClosure ),
		new( "dotted-i", "i", "İ", true, true, NativeOutcome.NoMatch, LocaleDifference.CaseClosure ),
		new( "dotless-i", "I", "ı", true, true, NativeOutcome.Match ),
		new( "sharp-s", "ß", "ẞ", true, true, NativeOutcome.NoMatch, LocaleDifference.CaseClosure ),
		new( "no-expansion", "ß", "ss", true, false, NativeOutcome.NoMatch ),
		new( "negated-k", "[^k]", "K", true, false, NativeOutcome.Match, LocaleDifference.CaseClosure ),
		new( "ascii-range", "[A-Z]", "K", true, true, NativeOutcome.NoMatch, LocaleDifference.CaseClosure ),
		new( "ascii-interval", "[A-z]", "_", false, true, NativeOutcome.Match ),
		new( "accent-range", "[é-ê]", "Ê", true, true, NativeOutcome.InvalidCollation, LocaleDifference.MultibyteCollation ),
		new( "greek-range", "[Ω-ω]", "Ω", false, true, NativeOutcome.InvalidCollation, LocaleDifference.MultibyteCollation ),
		new( "symbol", "[[.é.]]", "é", false, true, NativeOutcome.InvalidCollation, LocaleDifference.MultibyteCollation ),
		new( "equivalent", "[[=É=]]", "é", true, true, NativeOutcome.InvalidCollation, LocaleDifference.MultibyteCollation ),
		new( "accent-significant", "[[=e=]]", "é", true, false, NativeOutcome.NoMatch ),
		new( "ascii-equivalent", "[[=a=]]", "A", true, true, NativeOutcome.Match ),
		new( "ascii-symbol", "[[.a.]]", "a", false, true, NativeOutcome.Match )
	];
}
