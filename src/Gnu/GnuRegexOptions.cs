using System.Text;
using Icod.CommandFramework.RegularExpressions;

namespace Icod.Expressions.Gnu;

/// <summary>Controls the independent GNU language policies and managed execution limits. Defaults to the pinned Gnulib PosixBasic configuration.</summary>
public sealed record GnuRegexOptions {
	/// <summary>Gets or initializes whether backslash quotes the next character inside bracket expressions. Defaults to false.</summary>
	public bool BackslashEscapeInBrackets { get; init; }

	/// <summary>Gets or initializes whether plus and question mark use escaped operator spellings. Defaults to true.</summary>
	public bool BackslashPlusQuestionMark { get; init; } = true;

	/// <summary>Gets or initializes whether bracket expressions recognize POSIX named character classes. Defaults to true.</summary>
	public bool RecognizeCharacterClasses { get; init; } = true;

	/// <summary>Gets or initializes whether caret and dollar are anchors at every unescaped position outside brackets. Defaults to false.</summary>
	public bool ContextIndependentAnchors { get; init; }

	/// <summary>Gets or initializes whether otherwise-unattached repetition tokens are skipped, subject to rejection policies. Defaults to false.</summary>
	public bool ContextIndependentOperators { get; init; }

	/// <summary>Gets or initializes whether otherwise-unattached repetition tokens are rejected. Defaults to false.</summary>
	public bool RejectLeadingOperators { get; init; }

	/// <summary>Gets or initializes whether dot includes the configured line separator. Defaults to true.</summary>
	public bool DotMatchesNewline { get; init; } = true;

	/// <summary>Gets or initializes whether dot includes NUL, subject to the independent line-separator policy. Defaults to false.</summary>
	public bool DotMatchesNull { get; init; }

	/// <summary>Gets or initializes whether negated brackets exclude the configured line separator. Defaults to false.</summary>
	public bool NegatedBracketExcludesNewline { get; init; }

	/// <summary>Gets or initializes whether the selected brace spelling recognizes interval repetitions. Defaults to true.</summary>
	public bool RecognizeIntervals { get; init; } = true;

	/// <summary>Gets or initializes whether plus, question mark and alternation bar are ordinary characters. Defaults to false.</summary>
	public bool LimitedOperators { get; init; }

	/// <summary>Gets or initializes whether a pattern LF separates alternatives outside brackets. Defaults to false.</summary>
	public bool NewlineIsAlternation { get; init; }

	/// <summary>Gets or initializes whether interval braces use bare rather than escaped spellings. Defaults to false.</summary>
	public bool BareIntervalBraces { get; init; }

	/// <summary>Gets or initializes whether group parentheses use bare rather than escaped spellings. Defaults to false.</summary>
	public bool BareGroupParentheses { get; init; }

	/// <summary>Gets or initializes whether escaped digits one through nine are literal rather than numeric references. Defaults to false.</summary>
	public bool DisableBackReferences { get; init; }

	/// <summary>Gets or initializes whether alternation uses a bare rather than escaped bar. Defaults to false.</summary>
	public bool BareAlternationBar { get; init; }

	/// <summary>Gets or initializes whether reverse-collating ranges are accepted as empty sets. Defaults to false.</summary>
	public bool AllowEmptyRanges { get; init; }

	/// <summary>Gets or initializes whether an otherwise-unmatched active closing parenthesis is literal. Defaults to false.</summary>
	public bool UnmatchedRightParenIsLiteral { get; init; }

	/// <summary>Gets or initializes whether GNU word, space and boundary escapes are literal characters. Defaults to false.</summary>
	public bool DisableGnuOperators { get; init; }

	/// <summary>Gets or initializes whether malformed interval fields roll back to ordinary pattern parsing. Defaults to false.</summary>
	public bool InvalidIntervalIsOrdinary { get; init; }

	/// <summary>Gets or initializes whether literal, class and reference comparisons ignore case according to the character provider. Defaults to false.</summary>
	public bool IgnoreCase { get; init; }

	/// <summary>Gets or initializes whether a leading interval or a star/interval token after another repetition is rejected. Defaults to true.</summary>
	public bool RejectInvalidDuplicate { get; init; } = true;

	/// <summary>Gets or initializes whether numbered captures are omitted from returned results while matching retains their internal state. Defaults to false.</summary>
	public bool SuppressCaptures { get; init; }

	/// <summary>Gets or initializes whether the configured separator supplies additional beginning/end line boundaries. Dot and negated brackets have independent policies. Defaults to false.</summary>
	public bool NewlineAnchors { get; init; }

	/// <summary>Gets or initializes the managed logical line separator. Defaults to LF; native profile qualification uses LF.</summary>
	public Rune LineSeparator { get; init; } = new( '\n' );

	/// <summary>Gets or initializes the maximum group and adjacent-repetition nesting depth. Defaults to 256.</summary>
	public int MaximumNestingDepth { get; init; } = 256;

	/// <summary>Gets or initializes the positive GNU work budget shared across one search. The default is <see cref="int.MaxValue"/>.</summary>
	/// <remarks>GNU counts matching work across retries. A failed literal comparison incurs no separate charge for the attempted start.</remarks>
	public int MaximumMatchStates { get; init; } = int.MaxValue;

	internal RegularExpressionOptions ToCompilationOptions() => new() {
		Syntax = GnuRegularExpressionSyntax.Basic,
		BackslashEscapeInBrackets = BackslashEscapeInBrackets,
		BackslashPlusQuestionMark = BackslashPlusQuestionMark,
		RecognizeCharacterClasses = RecognizeCharacterClasses,
		ContextIndependentAnchors = ContextIndependentAnchors,
		ContextIndependentOperators = ContextIndependentOperators,
		RejectLeadingOperators = RejectLeadingOperators,
		DotMatchesNewline = DotMatchesNewline,
		DotMatchesNull = DotMatchesNull,
		NegatedBracketExcludesNewline = NegatedBracketExcludesNewline,
		RecognizeIntervals = RecognizeIntervals,
		LimitedOperators = LimitedOperators,
		NewlineIsAlternation = NewlineIsAlternation,
		BareIntervalBraces = BareIntervalBraces,
		BareGroupParentheses = BareGroupParentheses,
		DisableBackReferences = DisableBackReferences,
		BareAlternationBar = BareAlternationBar,
		AllowEmptyRanges = AllowEmptyRanges,
		UnmatchedRightParenIsLiteral = UnmatchedRightParenIsLiteral,
		DisableGnuOperators = DisableGnuOperators,
		InvalidIntervalIsOrdinary = InvalidIntervalIsOrdinary,
		IgnoreCase = IgnoreCase,
		RejectInvalidDuplicate = RejectInvalidDuplicate,
		SuppressCaptures = SuppressCaptures,
		NewLineSensitive = NewlineAnchors, LineSeparator = LineSeparator,
		MaximumNestingDepth = MaximumNestingDepth, MaximumMatchStates = MaximumMatchStates
	};
}
