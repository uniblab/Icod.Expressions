using System.Text;

namespace Icod.CommandFramework.RegularExpressions;

/// <summary>Controls GNU regular-expression compilation and matching.</summary>
public sealed record RegularExpressionOptions {
	/// <summary>
	/// Gets the GNU Coreutils <c>expr</c> compilation profile.
	/// It accepts empty reverse-collating ranges and the repetition contexts enabled by <c>expr</c>.
	/// </summary>
	public static RegularExpressionOptions GnuExprCompatibility => new() {
		AllowEmptyRanges = true,
		AllowInvalidRepetitionOperators = true
	};

	/// <summary>
	/// Gets the permissive GNU extended-expression profile used by search consumers such as GNU <c>grep -E</c>.
	/// It retains GNU invalid-duplicate compatibility while selecting unescaped ERE operators.
	/// </summary>
	public static RegularExpressionOptions GnuExtendedCompatibility => new() {
		Syntax = GnuRegularExpressionSyntax.Extended,
		AllowInvalidRepetitionOperators = true
	};

	/// <summary>
	/// Gets the GNU Emacs compilation profile used by GNU <c>ptx</c>.
	/// It uses unescaped plus and question-mark repetition operators and the permissive Gnulib repetition contexts of <c>RE_SYNTAX_EMACS</c>.
	/// </summary>
	public static RegularExpressionOptions GnuEmacsCompatibility => new() {
		Syntax = GnuRegularExpressionSyntax.Emacs,
		AllowEmptyRanges = true,
		AllowInvalidRepetitionOperators = true
	};
	/// <summary>Gets or initializes the GNU operator syntax profile.</summary>
	public GnuRegularExpressionSyntax Syntax { get; init; }

	/// <summary>Gets or initializes whether backslash quotes the next character inside GNU brackets. Defaults to false.</summary>
	public bool BackslashEscapeInBrackets { get; init; }

	/// <summary>Gets or initializes whether unescaped caret and dollar are anchors in every GNU expression context. Defaults to false.</summary>
	public bool ContextIndependentAnchors { get; init; }

	/// <summary>Gets or initializes whether otherwise-unattached GNU repetition tokens are skipped rather than treated as literals. Null preserves the selected profile policy. Rejection policies take precedence.</summary>
	public bool? ContextIndependentOperators { get; init; }

	/// <summary>Gets or initializes whether otherwise-unattached GNU repetition tokens are rejected. Null preserves the existing leading-operator policy.</summary>
	public bool? RejectLeadingOperators { get; init; }

	/// <summary>Gets or initializes whether a leading interval or a star/interval token following a repetition is rejected. Null preserves the existing duplicate-repetition policy. Plus and question-mark suffixes remain operators under an explicit policy.</summary>
	public bool? RejectInvalidDuplicate { get; init; }

	/// <summary>Gets or initializes whether GNU escapes from backslash-one through backslash-nine match literal digits instead of backreferences. Defaults to false.</summary>
	public bool DisableBackReferences { get; init; }

	/// <summary>Gets or initializes whether GNU character-class, word-boundary and subject-boundary escapes match literal characters instead of operators. Defaults to false.</summary>
	public bool DisableGnuOperators { get; init; }

	/// <summary>Gets or initializes whether returned matches omit numbered captures. Whole-match data and compiled capture counts remain available, and matching still tracks captures internally. Defaults to false.</summary>
	public bool SuppressCaptures { get; init; }

	/// <summary>Gets or initializes whether plus, question mark and vertical bar are GNU literals instead of operators. Pattern LF alternation is independent. Defaults to false.</summary>
	public bool LimitedOperators { get; init; }

	/// <summary>Gets or initializes whether an unescaped LF outside brackets separates GNU pattern alternatives. Defaults to false.</summary>
	public bool NewlineIsAlternation { get; init; }

	/// <summary>Gets or initializes whether literal and back-reference comparisons ignore case.</summary>
	public bool IgnoreCase { get; init; }

	/// <summary>Gets or initializes whether GNU brackets recognize POSIX named character classes. Defaults to true. Disabling classes leaves ranges, collating/equivalence constructs and GNU class escapes available.</summary>
	public bool RecognizeCharacterClasses { get; init; } = true;

	/// <summary>Gets or initializes whether GNU braces in the selected syntax recognize interval repetitions. Defaults to true. Disabling intervals makes their braces ordinary literals without changing other repetition operators.</summary>
	public bool RecognizeIntervals { get; init; } = true;

	/// <summary>Gets or initializes whether malformed GNU interval fields fall back to ordinary pattern text. Null preserves the selected profile's existing fallback rules. Empty intervals, reversed bounds and oversized well-formed bounds remain errors.</summary>
	public bool? InvalidIntervalIsOrdinary { get; init; }

	/// <summary>Gets or initializes whether GNU plus and question mark use escaped rather than bare operator spelling. Null preserves the selected syntax's defaults. Limited-operator mode still disables both operators.</summary>
	public bool? BackslashPlusQuestionMark { get; init; }

	/// <summary>Gets or initializes whether GNU interval repetitions use bare rather than escaped braces. Null preserves the selected syntax's defaults. Interval recognition remains independently selectable.</summary>
	public bool? BareIntervalBraces { get; init; }

	/// <summary>Gets or initializes whether GNU capturing groups use bare rather than escaped parentheses. Null preserves the selected syntax's defaults. Unmatched-parenthesis handling is independently selectable.</summary>
	public bool? BareGroupParentheses { get; init; }

	/// <summary>Gets or initializes whether GNU alternation uses a bare rather than escaped vertical bar. Null preserves the selected syntax's defaults. Limited-operator mode disables bar alternation; pattern LF alternation remains independent.</summary>
	public bool? BareAlternationBar { get; init; }

	/// <summary>Gets or initializes whether an unmatched active GNU closing parenthesis is literal rather than a compile error. Null preserves the selected syntax's defaults. Matched group delimiters are unaffected.</summary>
	public bool? UnmatchedRightParenIsLiteral { get; init; }

	/// <summary>Gets or initializes whether dot matches the configured line separator. Null preserves the syntax and line-sensitivity defaults; true includes the separator and false excludes it. NUL exclusions still apply independently.</summary>
	public bool? DotMatchesNewline { get; init; }

	/// <summary>Gets or initializes whether negated brackets exclude the configured line separator. Null preserves the line-sensitivity default; false removes only the implicit separator exclusion, without changing explicit bracket membership.</summary>
	public bool? NegatedBracketExcludesNewline { get; init; }

	/// <summary>
	/// Gets or initializes whether the configured <see cref="LineSeparator"/> delimits logical lines for anchors, dot, and negated bracket expressions.
	/// The selected syntax profile supplies dot defaults; <see cref="DotMatchesNewline"/> and <see cref="NegatedBracketExcludesNewline"/> override their respective policies without changing anchors.
	/// </summary>
	public bool NewLineSensitive { get; init; }

	/// <summary>
	/// Gets or initializes the Unicode scalar used for logical line boundaries and the dot and negated-bracket policies. Defaults to LF.
	/// </summary>
	public Rune LineSeparator { get; init; } = new( '\n' );

	/// <summary>
	/// Gets or initializes whether the dot operator may match NUL in GNU Basic and Extended syntax.
	/// GNU Basic and Extended syntax exclude NUL by default; byte-record consumers such as GNU Sed <c>--null-data</c> may opt in explicitly.
	/// If NUL is the selected line separator, the dot/newline policy applies as well. Emacs retains its existing NUL behavior.
	/// </summary>
	public bool DotMatchesNull { get; init; }

	/// <summary>
	/// Gets or initializes whether otherwise-invalid adjacent repetition operators and interval operators without a preceding expression are accepted.
	/// GNU <c>expr</c> enables this compatibility behavior by clearing Gnulib's <c>RE_CONTEXT_INVALID_DUP</c> syntax bit.
	/// This legacy switch bundles profile policies; the nullable repetition-context options override their respective policies.
	/// </summary>
	public bool AllowInvalidRepetitionOperators { get; init; }

	/// <summary>
	/// Gets or initializes whether reverse-collating bracket ranges are accepted as empty ranges.
	/// GNU <c>expr</c> enables this compatibility behavior; strict POSIX basic syntax does not.
	/// </summary>
	public bool AllowEmptyRanges { get; init; }

	/// <summary>
	/// Gets or initializes the maximum permitted parenthesized-subexpression and adjacent-repetition nesting depth.
	/// </summary>
	public int MaximumNestingDepth { get; init; } = 256;

	/// <summary>
	/// Gets or initializes the positive GNU work budget shared across one search.
	/// Failed literal comparisons incur no separate charge for the attempted start.
	/// A value of <see cref="int.MaxValue"/> disables the practical limit.
	/// </summary>
	public int MaximumMatchStates { get; init; } = int.MaxValue;
}
