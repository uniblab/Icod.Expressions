using System.Text;
using Icod.CommandFramework.RegularExpressions;

namespace Icod.Expressions.Internal.Posix;

/// <summary>Immutable C.UTF-8 character data shared by strict BRE and ERE expressions.</summary>
internal sealed class CUtf8CharacterClasses : IRegularExpressionCharacterClassProvider {
	internal static CUtf8CharacterClasses Instance { get; } = new();

	private CUtf8CharacterClasses() {
	}

	// Bit order matches the wctype names in tools/PosixConformance/c-utf8-data.c.
	private static int ClassBit( string name ) => name switch {
		"alnum" => 1 << 0,
		"alpha" => 1 << 1,
		"blank" => 1 << 2,
		"cntrl" => 1 << 3,
		"digit" => 1 << 4,
		"graph" => 1 << 5,
		"lower" => 1 << 6,
		"print" => 1 << 7,
		"punct" => 1 << 8,
		"space" => 1 << 9,
		"upper" => 1 << 10,
		"xdigit" => 1 << 11,
		"combining" => 1 << 12,
		"combining_level3" => 1 << 13,
		_ => 0
	};

	// Each run has a constant class mask and a constant offset to the next
	// member of the scalar's case family. Singletons have offset zero.
	private static int FindRun( int value ) {
		var index = CUtf8Data.Starts.BinarySearch( value );
		return index >= 0 ? index : ~index - 1;
	}

	internal static int NextCase( int value ) => value + CUtf8Data.CaseDeltas[FindRun( value )];

	internal static int CaseKey( int value ) {
		// Members are in ascending order. The wrap returns the smallest member.
		var next = NextCase( value );
		while ( next > value ) {
			value = next;
			next = NextCase( value );
		}
		return next;
	}

	public bool IsSupportedClass( string className ) => ClassBit( className ) != 0;

	public bool IsCharacterClass( Rune value, string className, bool ignoreCase ) {
		var bit = ClassBit( className );
		var current = value.Value;
		do {
			var index = FindRun( current );
			if ( ( CUtf8Data.ClassMasks[index] & bit ) != 0 ) {
				return true;
			}
			if ( !ignoreCase ) {
				return false;
			}
			current += CUtf8Data.CaseDeltas[index];
		} while ( current != value.Value );
		return false;
	}

	public bool IsWordCharacter( Rune value ) => value.Value == '_' || IsCharacterClass( value, "alnum", false );

	public int Compare( Rune left, Rune right, bool ignoreCase ) => ignoreCase
		? CaseKey( left.Value ).CompareTo( CaseKey( right.Value ) )
		: left.Value.CompareTo( right.Value )
	;

	public bool AreCharactersEqual( Rune left, Rune right, bool ignoreCase ) =>
		left == right || ( ignoreCase && CaseKey( left.Value ) == CaseKey( right.Value ) );

	public bool AreCollatingElementsEquivalent( Rune left, Rune right, bool ignoreCase ) =>
		AreCharactersEqual( left, right, ignoreCase );
}
