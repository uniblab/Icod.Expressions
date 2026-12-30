using System.Text;
using Icod.Expressions.Internal.Locales.Collation;
using Icod.Expressions.Locales;

namespace Icod.Expressions.Internal.Gnu;

internal sealed class LanguageCharacterClasses( Profile profile ) : Utf8CharacterClasses( profile ) {
	internal CollationData Data { get; } = CollationData.ForProfile( profile );

	// In all four pinned TABLEMBs, NUL and SOH have a zero weight index.
	// Neither can represent or join a GNU equivalence class. SOH retains
	// its ordinary literal, symbol and range semantics.
	internal static bool HasByteWeight( Rune value ) => value.Value > 1;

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

	public override int Compare( Rune left, Rune right, bool ignoreCase ) =>
		throw new NotSupportedException( "GNU language ranges require the original endpoint kind." );

	public override bool AreCollatingElementsEquivalent( Rune left, Rune right, bool ignoreCase ) =>
		throw new NotSupportedException( "GNU language equivalence requires the complete input element." );
}
