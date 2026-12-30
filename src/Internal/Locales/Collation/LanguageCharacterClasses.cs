using System.Text;
using Icod.CommandFramework.RegularExpressions;
using Icod.Expressions.Locales;

namespace Icod.Expressions.Internal.Locales.Collation;

// Strict language-profile character policy. The scalar interface supplies
// literal, class, word and backreference semantics, not sequence collation.
internal sealed class LanguageCharacterClasses( Profile profile ) : IRegularExpressionCharacterClassProvider {
	internal Profile Profile { get; } = profile;
	internal CollationData Data { get; } = CollationData.ForProfile( profile );

	public bool IsSupportedClass( string className ) => Profile.IsSupportedClass( className );
	public bool IsCharacterClass( Rune value, string className, bool ignoreCase ) => Profile.IsCharacterClass( value, className, ignoreCase );
	public bool IsWordCharacter( Rune value ) => value.Value == '_' || Profile.IsCharacterClass( value, "alnum" );
	public bool AreCharactersEqual( Rune left, Rune right, bool ignoreCase ) => left == right || ( ignoreCase && Profile.AreCaseEquivalent( left, right ) );

	// The named-profile parser must preserve the original element endpoints.
	// A scalar comparison cannot implement ranges or sequence equivalence.
	public int Compare( Rune left, Rune right, bool ignoreCase ) => throw new NotSupportedException( "Language ranges require declared collating-element positions." );
	public bool AreCollatingElementsEquivalent( Rune left, Rune right, bool ignoreCase ) => throw new NotSupportedException( "Language equivalence requires declared collating elements." );
}
