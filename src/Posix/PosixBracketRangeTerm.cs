using System.Text;

namespace Icod.CommandFramework.RegularExpressions;

// The strict providers use C-locale ordinal ranges. Case closure must preserve
// the original members, including punctuation between ASCII letter blocks.
internal sealed class PosixBracketRangeTerm( Rune start, Rune end ) : BracketExpressionTerm {
	internal override bool Matches( RegexMatchContext context, Rune value ) {
		var scalar = value.Value;
		if ( Contains( scalar ) ) { return true; }
		if ( !context.Options.IgnoreCase ) { return false; }
		return scalar switch {
			>= 'A' and <= 'Z' => Contains( scalar + ( 'a' - 'A' ) ),
			>= 'a' and <= 'z' => Contains( scalar - ( 'a' - 'A' ) ),
			_ => false
		};
	}

	private bool Contains( int scalar ) => start.Value <= scalar && scalar <= end.Value;
}
