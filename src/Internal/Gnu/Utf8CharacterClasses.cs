using System.Text;
using Icod.CommandFramework.RegularExpressions;
using Icod.Expressions.Locales;

namespace Icod.Expressions.Internal.Gnu;

// The GNU UTF-8 path compares the locale's directed uppercase mappings.
// Keep the original input and its offsets intact, including for references.
internal abstract class Utf8CharacterClasses( Profile profile ) : IRegularExpressionCharacterClassProvider {
	internal Profile Profile { get; } = profile;

	internal Rune Project( Rune value, bool ignoreCase ) => ignoreCase ? Profile.ToUpper( value ) : value;

	public bool AreCharactersEqual( Rune left, Rune right, bool ignoreCase ) =>
		left == right || (ignoreCase && Profile.ToUpper( left ) == Profile.ToUpper( right ));

	public bool IsWordCharacter( Rune value ) => value.Value == '_' || Profile.IsCharacterClass( value, "alnum" );

	public bool IsSupportedClass( string className ) =>
		className is not ("combining" or "combining_level3") && Profile.IsSupportedClass( className );

	public bool IsCharacterClass( Rune value, string className, bool ignoreCase ) {
		if ( ignoreCase && className is "upper" or "lower" ) { className = "alpha"; }
		return IsSupportedClass( className ) && Profile.IsCharacterClass( Project( value, ignoreCase ), className );
	}

	internal bool NameTooLong( ReadOnlySpan<char> content, bool fold ) {
		// The native 32-byte bracket name buffer includes the terminator.
		var bytes = 0;
		foreach ( var scalar in content.EnumerateRunes() ) {
			bytes += Project( scalar, fold ).Utf8SequenceLength;
			if ( bytes >= 32 ) { return true; }
		}
		return false;
	}

	public abstract int Compare( Rune left, Rune right, bool ignoreCase );
	public abstract bool AreCollatingElementsEquivalent( Rune left, Rune right, bool ignoreCase );
}

// glibc C.UTF-8 accepts multibyte literals but has only a single-byte
// collation order. The parser checks the projected endpoints and names.
internal sealed class CUtf8CharacterClasses( Profile profile ) : Utf8CharacterClasses( profile ) {
	internal bool HasByteOrder( Rune scalar, bool ignoreCase ) => Project( scalar, ignoreCase ).IsAscii;

	public override int Compare( Rune left, Rune right, bool ignoreCase ) =>
		Project( left, ignoreCase ).Value.CompareTo( Project( right, ignoreCase ).Value );

	public override bool AreCollatingElementsEquivalent( Rune left, Rune right, bool ignoreCase ) =>
		AreCharactersEqual( left, right, ignoreCase );
}
