namespace Icod.Expressions.Gnu;

/// <summary>Supplies immutable named language configurations from the pinned Gnulib header. Names denote syntax configurations, not application emulation or strict POSIX contracts.</summary>
public static class GnuRegexProfiles {
	/// <summary>Identifies the upstream revision used for all canonical profile compositions.</summary>
	public const string GnulibRevision = "fb7312fa8d3df29f0ca0678f669b9a5b88a078ec";

	/// <summary>Gets RE_SYNTAX_POSIX_BASIC.</summary>
	public static GnuRegexOptions PosixBasic { get; } = new();

	/// <summary>Gets RE_SYNTAX_POSIX_MINIMAL_BASIC, whose limited operators replace escaped plus/question mark and invalid-duplicate rejection.</summary>
	public static GnuRegexOptions PosixMinimalBasic { get; } = PosixBasic with {
		BackslashPlusQuestionMark = false, LimitedOperators = true, RejectInvalidDuplicate = false
	};

	/// <summary>Gets RE_SYNTAX_POSIX_EXTENDED, including independent anchors and GNU numeric references.</summary>
	public static GnuRegexOptions PosixExtended { get; } = PosixBasic with {
		BackslashPlusQuestionMark = false, ContextIndependentAnchors = true, ContextIndependentOperators = true,
		BareIntervalBraces = true, BareGroupParentheses = true, BareAlternationBar = true,
		RejectLeadingOperators = true, UnmatchedRightParenIsLiteral = true, RejectInvalidDuplicate = false
	};

	/// <summary>Gets RE_SYNTAX_POSIX_MINIMAL_EXTENDED, with context-dependent operators and numeric references disabled.</summary>
	public static GnuRegexOptions PosixMinimalExtended { get; } = PosixExtended with {
		ContextIndependentOperators = false, DisableBackReferences = true
	};

	/// <summary>Gets RE_SYNTAX_EMACS at the pinned revision, including classes and escaped intervals.</summary>
	public static GnuRegexOptions Emacs { get; } = PosixBasic with {
		BackslashPlusQuestionMark = false, DotMatchesNewline = false, DotMatchesNull = true,
		AllowEmptyRanges = true, RejectInvalidDuplicate = false
	};

	/// <summary>Gets RE_SYNTAX_AWK, with bracket quoting, bare groups/bars, disabled intervals and disabled numeric/GNU operators.</summary>
	public static GnuRegexOptions Awk { get; } = PosixBasic with {
		BackslashEscapeInBrackets = true, BackslashPlusQuestionMark = false, RecognizeIntervals = false,
		BareGroupParentheses = true, BareAlternationBar = true, DisableBackReferences = true,
		ContextIndependentAnchors = true, UnmatchedRightParenIsLiteral = true, DisableGnuOperators = true,
		RejectInvalidDuplicate = false
	};

	/// <summary>Gets RE_SYNTAX_GNU_AWK, preserving NUL matches and ordinary leading/malformed interval contexts.</summary>
	public static GnuRegexOptions GnuAwk { get; } = PosixExtended with {
		BackslashEscapeInBrackets = true, InvalidIntervalIsOrdinary = true, DotMatchesNull = true,
		ContextIndependentOperators = false, RejectLeadingOperators = false
	};

	/// <summary>Gets RE_SYNTAX_POSIX_AWK, with bracket quoting, malformed-interval fallback and GNU operators disabled.</summary>
	public static GnuRegexOptions PosixAwk { get; } = PosixExtended with {
		BackslashEscapeInBrackets = true, DisableGnuOperators = true, InvalidIntervalIsOrdinary = true
	};

	/// <summary>Gets RE_SYNTAX_GREP, with pattern LF alternatives, NUL dot matching and invalid-duplicate rejection disabled.</summary>
	public static GnuRegexOptions Grep { get; } = PosixBasic with {
		NewlineIsAlternation = true, RejectInvalidDuplicate = false, DotMatchesNull = true
	};

	/// <summary>Gets RE_SYNTAX_EGREP, with pattern LF alternatives, malformed-interval fallback and leading rejection disabled.</summary>
	public static GnuRegexOptions Egrep { get; } = PosixExtended with {
		InvalidIntervalIsOrdinary = true, NewlineIsAlternation = true, RejectLeadingOperators = false, DotMatchesNull = true
	};

	/// <summary>Gets RE_SYNTAX_POSIX_EGREP, the pinned alias of Egrep.</summary>
	public static GnuRegexOptions PosixEgrep => Egrep;

	/// <summary>Gets RE_SYNTAX_ED, the pinned alias of PosixBasic.</summary>
	public static GnuRegexOptions Ed => PosixBasic;

	/// <summary>Gets RE_SYNTAX_SED, the pinned alias of PosixBasic.</summary>
	public static GnuRegexOptions Sed => PosixBasic;
}
