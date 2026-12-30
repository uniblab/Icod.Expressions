using System.Text;
using Icod.Expressions.Internal.Matching;

namespace Icod.Expressions.Internal.Locales.Collation;

// A locale term consumes a complete sequence rather than merely deciding
// membership of the next scalar. Range/equivalence membership uses the
// original declared set and then its component-wise simple-case closure.
internal abstract class LocaleTerm : BracketExpressionTerm {
	internal abstract int MaximumWidth { get; }
	internal abstract bool MatchesSequence( RegexMatchContext context, ReadOnlySpan<Rune> values );
	protected abstract bool Contains( CollationWeight candidate );

	internal override bool Matches( RegexMatchContext context, Rune value ) {
		Span<Rune> scalar = stackalloc Rune[1] { value };
		return MatchesSequence( context, scalar );
	}

	protected bool MatchesDeclared( RegexMatchContext context, ReadOnlySpan<Rune> values ) {
		var classes = (LanguageCharacterClasses)context.CharacterClassProvider;
		if ( !context.Options.IgnoreCase ) {
			context.RegisterState();
			return classes.Data.TryFindWeight( values, out var candidate ) && Contains( candidate );
		}
		Span<Rune> variant = stackalloc Rune[3];
		return Visit( context, classes, values, variant[..values.Length], 0 );
	}

	private bool Visit( RegexMatchContext context, LanguageCharacterClasses classes, ReadOnlySpan<Rune> values, Span<Rune> variant, int index ) {
		// At most 4^3 complete variants, with every traversal step charged.
		context.RegisterState();
		if ( index == values.Length ) {
			return classes.Data.TryFindWeight( variant, out var candidate ) && Contains( candidate );
		}
		var original = values[index];
		var current = original;
		for ( var count = 0; count < 4; count++ ) {
			variant[index] = current;
			if ( Visit( context, classes, values, variant, index + 1 ) ) { return true; }
			current = new Rune( classes.Profile.Read( current ).Next );
			if ( current == original ) { break; }
		}
		return false;
	}
}

internal sealed class LocaleElementTerm( CollatingElement element, bool equivalence ) : LocaleTerm {
	internal CollatingElement Element { get; } = element;
	internal bool IsEquivalence { get; } = equivalence;
	internal override int MaximumWidth => IsEquivalence ? 3 : Element.Scalars.Length;
	protected override bool Contains( CollationWeight candidate ) => candidate.PrimaryClass == Element.PrimaryClass;

	internal override bool MatchesSequence( RegexMatchContext context, ReadOnlySpan<Rune> values ) {
		if ( IsEquivalence ) { return MatchesDeclared( context, values ); }
		var expected = Element.Scalars;
		if ( values.Length != expected.Length ) { return false; }
		for ( var i = 0; i < values.Length; i++ ) {
			context.RegisterState();
			if ( !context.CharacterClassProvider.AreCharactersEqual( expected[i], values[i], context.Options.IgnoreCase ) ) { return false; }
		}
		return true;
	}
}

internal sealed class LocaleRangeTerm( CollatingElement start, CollatingElement end ) : LocaleTerm {
	internal CollatingElement Start { get; } = start;
	internal CollatingElement End { get; } = end;
	internal override int MaximumWidth => 3;
	protected override bool Contains( CollationWeight candidate ) => candidate.Order >= Start.Order && candidate.Order <= End.Order;
	internal override bool MatchesSequence( RegexMatchContext context, ReadOnlySpan<Rune> values ) => MatchesDeclared( context, values );
}

// All eligible widths are successors; duplicate members of a list do not
// duplicate a width. Negation is deliberately a one-unit scalar complement.
internal sealed class LocaleBracketNode : RegexNode {
	private readonly int maximumWidth;

	internal LocaleBracketNode( List<BracketExpressionTerm> terms, bool negated ) {
		Terms = Array.AsReadOnly( terms.ToArray() );
		IsNegated = negated;
		maximumWidth = negated ? 1 : Terms.Max( term => term is LocaleTerm locale ? locale.MaximumWidth : 1 );
	}

	internal IReadOnlyList<BracketExpressionTerm> Terms { get; }
	internal bool IsNegated { get; }

	internal override IEnumerable<RegexMatchState> Match( RegexMatchContext context, RegexMatchState state ) {
		context.CancellationToken.ThrowIfCancellationRequested();
		var available = Math.Min( maximumWidth, context.Input.Length - state.Position );
		for ( var width = 1; width <= available; width++ ) {
			context.RegisterState();
			var opaque = context.Input.IsOpaque( state.Position + width - 1 );
			// Longer candidates would also contain the opaque unit.
			if ( opaque && !IsNegated ) { yield break; }
			var any = !opaque && MatchesWidth( context, state.Position, width );
			if ( IsNegated && ( context.Options.NegatedBracketExcludesNewline ?? context.Options.NewLineSensitive ) && IsLineSeparator( context, state.Position ) ) {
				yield break;
			}
			if ( IsNegated ? !any : any ) {
				context.RegisterState();
				yield return state.WithPosition( state.Position + width );
			}
		}
	}

	private bool MatchesWidth( RegexMatchContext context, int position, int width ) {
		Span<Rune> values = stackalloc Rune[3];
		for ( var i = 0; i < width; i++ ) { values[i] = context.Input[position + i]; }
		foreach ( var term in Terms ) {
			context.RegisterState();
			if ( term is LocaleTerm locale ) {
				if ( width <= locale.MaximumWidth && locale.MatchesSequence( context, values[..width] ) ) { return true; }
			} else if ( width == 1 && term.Matches( context, values[0] ) ) {
				return true;
			}
		}
		return false;
	}
}
