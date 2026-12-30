using System.Text;
using Icod.Expressions.Internal.Matching;

namespace Icod.Expressions.Internal.Locales.Collation;

// Keep the semantic form of each named construct until variable-width
// membership and transition evaluation are implemented.
internal sealed class LocaleElementTerm( CollatingElement element, bool equivalence ) : BracketExpressionTerm {
	internal CollatingElement Element { get; } = element;
	internal bool IsEquivalence { get; } = equivalence;
	internal override bool Matches( RegexMatchContext context, Rune value ) => throw new NotSupportedException( "Language collation matching is not yet qualified." );
}

internal sealed class LocaleRangeTerm( CollatingElement start, CollatingElement end ) : BracketExpressionTerm {
	internal CollatingElement Start { get; } = start;
	internal CollatingElement End { get; } = end;
	internal override bool Matches( RegexMatchContext context, Rune value ) => throw new NotSupportedException( "Language collation matching is not yet qualified." );
}

// Deliberately not an executable scalar BracketRegexNode. Even a list of
// ordinary literals must not accidentally acquire scalar-only matching.
internal sealed class LocaleBracketNode( List<BracketExpressionTerm> terms, bool negated ) : RegexNode {
	internal IReadOnlyList<BracketExpressionTerm> Terms { get; } = Array.AsReadOnly( terms.ToArray() );
	internal bool IsNegated { get; } = negated;
	internal override IEnumerable<RegexMatchState> Match( RegexMatchContext context, RegexMatchState state ) =>
		throw new NotSupportedException( "Language collation matching is not yet qualified." );
}
