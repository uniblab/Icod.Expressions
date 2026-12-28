using System.Text;
using Icod.Expressions.Internal.Matching;
using Icod.Expressions.Internal.Text;

namespace Icod.Expressions.Internal.Posix;

// The strict providers use C-locale ordinal ranges. Case closure must preserve
// the original members, including punctuation between ASCII letter blocks.
internal sealed class BracketRangeTerm( Rune start, Rune end ) : BracketExpressionTerm {
	internal override bool Matches( RegexMatchContext context, Rune value ) {
		var scalar = value.Value;
		if ( Contains( scalar ) ) { return true; }
		if ( !context.Options.IgnoreCase ) { return false; }
		return Contains( AsciiCharacter.ToUpper( scalar ) ) || Contains( AsciiCharacter.ToLower( scalar ) );
	}

	private bool Contains( int scalar ) => start.Value <= scalar && scalar <= end.Value;
}
