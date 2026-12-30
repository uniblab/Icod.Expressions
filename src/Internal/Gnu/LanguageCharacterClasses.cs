using System.Text;
using Icod.CommandFramework.RegularExpressions;
using Icod.Expressions.Internal.Locales.Collation;
using Icod.Expressions.Locales;

namespace Icod.Expressions.Internal.Gnu;

// The GNU UTF-8 path compares the locale's directed uppercase mappings.
// Keep the original input and its offsets intact, including for references.
internal sealed class LanguageCharacterClasses( Profile profile ) : IRegularExpressionCharacterClassProvider {
	internal Profile Profile { get; } = profile;
	internal CollationData Data { get; } = CollationData.ForProfile( profile );

	internal Rune Project( Rune value, bool ignoreCase ) => ignoreCase ? Profile.ToUpper( value ) : value;

	// In all four pinned TABLEMBs, NUL and SOH have a zero weight index.
	// Neither can represent or join a GNU equivalence class. SOH retains
	// its ordinary literal, symbol and range semantics.
	internal static bool HasByteWeight( Rune value ) => value.Value > 1;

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

	internal CollatingElement? Resolve( string spelling, bool symbol, bool ignoreCase ) {
		if ( ignoreCase ) {
			var folded = new StringBuilder( spelling.Length );
			foreach ( var scalar in spelling.EnumerateRunes() ) { folded.Append( Profile.ToUpper( scalar ) ); }
			spelling = folded.ToString();
		}
		var element = Data.Find( spelling );
		if ( element is null || element.Scalars[0].Value == 0 ) { return null; }
		if ( !symbol && !HasByteWeight( element.Scalars[0] ) ) { return null; }
		// A single-byte symbol is a literal fallback. Multibyte spellings
		// require an entry in the collating-symbol table.
		if ( symbol && element.Scalars.Length == 1 && !element.Scalars[0].IsAscii ) { return null; }
		return element;
	}

	public int Compare( Rune left, Rune right, bool ignoreCase ) =>
		throw new NotSupportedException( "GNU language ranges require the original endpoint kind." );

	public bool AreCollatingElementsEquivalent( Rune left, Rune right, bool ignoreCase ) =>
		throw new NotSupportedException( "GNU language equivalence requires the complete input element." );
}
