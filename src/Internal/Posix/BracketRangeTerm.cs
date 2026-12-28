using System.Text;
using Icod.Expressions.Internal.Matching;
using Icod.Expressions.Internal.Text;

namespace Icod.Expressions.Internal.Posix;

// Both locales preserve the original ordinal interval. Case closure may add
// members outside it, including non-ASCII counterparts of ASCII letters.
internal sealed class BracketRangeTerm( Rune start, Rune end ) : BracketExpressionTerm {
	internal override bool Matches( RegexMatchContext context, Rune value ) {
		var scalar = value.Value;
		if ( Contains( scalar ) ) { return true; }
		if ( !context.Options.IgnoreCase ) { return false; }
		if ( context.CharacterClassProvider is CUtf8CharacterClasses ) {
			for ( var other = CUtf8CharacterClasses.NextCase( scalar ); other != scalar; other = CUtf8CharacterClasses.NextCase( other ) ) {
				if ( Contains( other ) ) { return true; }
			}
			return false;
		}
		return Contains( AsciiCharacter.ToUpper( scalar ) ) || Contains( AsciiCharacter.ToLower( scalar ) );
	}

	private bool Contains( int scalar ) => start.Value <= scalar && scalar <= end.Value;
}
