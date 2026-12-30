using System.Text;
using Icod.Expressions.Internal.Locales.Collation;
using Icod.Expressions.Internal.Matching;

namespace Icod.Expressions.Internal.Gnu;

internal abstract class CollationTerm : BracketExpressionTerm {
	internal abstract bool Accepts( CollationWeight weight );

	internal override bool Matches( RegexMatchContext context, Rune value ) {
		var classes = (LanguageCharacterClasses)context.CharacterClassProvider;
		return classes.Data.TryFindWeight( [value], out var weight ) && Accepts( weight );
	}
}

internal sealed class SymbolTerm( int order ) : CollationTerm {
	internal override bool Accepts( CollationWeight weight ) => weight.Order == order;
}

internal sealed class EquivalenceTerm( CollationWeight representative ) : CollationTerm {
	internal override bool Matches( RegexMatchContext context, Rune value ) =>
		LanguageCharacterClasses.HasByteWeight( value ) && base.Matches( context, value );

	internal override bool Accepts( CollationWeight weight ) =>
		weight.Rule == representative.Rule && weight.PrimaryClass == representative.PrimaryClass;
}

internal sealed class RangeTerm( int start, int end ) : CollationTerm {
	internal override bool Accepts( CollationWeight weight ) => start <= weight.Order && weight.Order <= end;
}

// glibc can take a single-byte branch and a complex bracket branch at the
// same input position. The latter tests one longest declared input element.
// Multibyte literals and character classes take priority on that branch.
internal sealed class LanguageBracket : RegexNode {
	private readonly BracketExpressionTerm[] terms;
	private readonly bool negated;
	private readonly bool complex;
	private readonly bool shorthand;

	internal LanguageBracket( List<BracketExpressionTerm> terms, bool negated, bool shorthand = false ) {
		this.terms = terms.ToArray();
		this.negated = negated;
		this.shorthand = shorthand;
		complex = negated || terms.Any( term => term is CollationTerm or BracketCharacterClassTerm
			or BracketLiteralTerm { Literal.IsAscii: false } );
	}

	internal override IEnumerable<RegexMatchState> Match( RegexMatchContext context, RegexMatchState state ) {
		context.CancellationToken.ThrowIfCancellationRequested();
		var position = state.Position;
		if ( position >= context.Input.Length ) { yield break; }
		context.RegisterState();
		if ( negated && !shorthand && (context.Options.NegatedBracketExcludesNewline ?? context.Options.NewLineSensitive)
			&& IsLineSeparator( context, position ) ) { yield break; }
		if ( context.Input.IsOpaque( position ) ) {
			if ( negated ) {
				context.RegisterState();
				yield return state.WithPosition( position + 1 );
			}
			yield break;
		}
		var classes = (LanguageCharacterClasses)context.CharacterClassProvider;
		var first = classes.Project( context.Input[position], context.Options.IgnoreCase );
		var scalarAccepted = first.IsAscii && SimpleMembership( context, first ) != negated;
		if ( scalarAccepted ) {
			context.RegisterState();
			yield return state.WithPosition( position + 1 );
		}
		if ( !complex ) { yield break; }
		var width = ElementWidth( context, classes, first, position, out var weight );
		if ( first.IsAscii && width == 1 ) { yield break; }

		var accepted = ComplexMembership( context, first, weight, width );
		var consumed = negated ? (accepted == 0 ? width : 0) : accepted;
		if ( consumed > 0 && !(consumed == 1 && scalarAccepted) ) {
			context.RegisterState();
			yield return state.WithPosition( position + consumed );
		}
	}

	private bool SimpleMembership( RegexMatchContext context, Rune first ) {
		foreach ( var term in terms ) {
			context.RegisterState();
			if ( term.Matches( context, first ) ) { return true; }
		}
		return false;
	}

	private int ComplexMembership( RegexMatchContext context, Rune first, CollationWeight? weight, int width ) {
		var matchesElement = false;
		foreach ( var term in terms ) {
			context.RegisterState();
			if ( term is CollationTerm collation ) {
				if ( weight.HasValue && collation.Accepts( weight.Value ) ) { matchesElement = true; }
			} else if ( term is BracketCharacterClassTerm or BracketLiteralTerm { Literal.IsAscii: false }
				&& term.Matches( context, first ) ) {
				return 1;
			}
		}
		return matchesElement ? width : 0;
	}

	private static int ElementWidth( RegexMatchContext context, LanguageCharacterClasses classes, Rune first, int position,
		out CollationWeight? weight ) {
		Span<Rune> values = stackalloc Rune[3];
		values[0] = first;
		var length = 1;
		while ( length < values.Length && position + length < context.Input.Length ) {
			context.RegisterState();
			if ( context.Input.IsOpaque( position + length ) ) { break; }
			values[length] = classes.Project( context.Input[position + length], context.Options.IgnoreCase );
			length++;
		}
		for ( var width = length; width > 0; width-- ) {
			context.RegisterState();
			if ( classes.Data.TryFindWeight( values[..width], out var candidate ) ) {
				weight = candidate;
				return width;
			}
		}
		weight = null;
		return 1;
	}
}
