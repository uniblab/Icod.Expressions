using Icod.CommandFramework.RegularExpressions;
using Icod.Expressions.Internal.Matching;

namespace Icod.Expressions.Internal.Parsing;

/// <summary>
/// Carries the parsed expression or the first controlled diagnostic.
/// </summary>
/// <param name="Expression">The expression value.</param>
/// <param name="CaptureCount">The capture count value.</param>
/// <param name="Diagnostic">The diagnostic value.</param>
/// <param name="HasMinimalRepetitions">Whether the syntax contains a shortest repetition.</param>
internal sealed record ParseResult(
	RegexNode? Expression,
	int CaptureCount,
	RegularExpressionDiagnostic? Diagnostic,
	bool HasMinimalRepetitions = false
);
