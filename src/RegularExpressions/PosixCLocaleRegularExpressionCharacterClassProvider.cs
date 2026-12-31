using System.Text;
using Icod.Expressions.Internal.Text;

namespace Icod.CommandFramework.RegularExpressions;

/// <summary>Implements POSIX regular-expression classification and collation for the invariant C locale.</summary>
public sealed class PosixCLocaleRegularExpressionCharacterClassProvider : IRegularExpressionCharacterClassProvider {
	private static readonly HashSet<string> SupportedClasses = new(
		[
			"alnum",
			"alpha",
			"blank",
			"cntrl",
			"digit",
			"graph",
			"lower",
			"print",
			"punct",
			"space",
			"upper",
			"xdigit"
		],
		StringComparer.Ordinal
	);

	private PosixCLocaleRegularExpressionCharacterClassProvider() {
	}

	/// <summary>Gets the reusable C-locale provider.</summary>
	public static PosixCLocaleRegularExpressionCharacterClassProvider Instance { get; } = new();

	/// <summary>Checks a class name using an ordinal, case-sensitive comparison.</summary>
	/// <param name="className">The invariant lower-case class name.</param>
	/// <returns><see langword="true"/> when the class is supported.</returns>
	public bool IsSupportedClass( string className ) {
		ArgumentNullException.ThrowIfNull( className );
		return SupportedClasses.Contains( className );
	}

	/// <summary>Tests an ASCII character class in the C locale.</summary>
	/// <param name="value">The Unicode scalar.</param>
	/// <param name="className">The invariant lower-case class name.</param>
	/// <param name="ignoreCase">Whether case distinctions are ignored.</param>
	/// <returns><see langword="true"/> when the scalar belongs to the class.</returns>
	public bool IsCharacterClass( Rune value, string className, bool ignoreCase ) {
		ArgumentNullException.ThrowIfNull( className );
		var scalar = value.Value;
		return className switch {
			"alnum" => AsciiCharacter.IsLetter( scalar ) || AsciiCharacter.IsDigit( scalar ),
			"alpha" => AsciiCharacter.IsLetter( scalar ),
			"blank" => scalar is ' ' or '\t',
			"cntrl" => scalar is >= 0 and <= 0x1f or 0x7f,
			"digit" => AsciiCharacter.IsDigit( scalar ),
			"graph" => scalar is >= 0x21 and <= 0x7e,
			"lower" => ignoreCase ? AsciiCharacter.IsLetter( scalar ) : scalar is >= 'a' and <= 'z',
			"print" => scalar is >= 0x20 and <= 0x7e,
			"punct" => scalar is >= 0x21 and <= 0x7e
				&& !AsciiCharacter.IsLetter( scalar )
				&& !AsciiCharacter.IsDigit( scalar ),
			"space" => scalar is ' ' or '\t' or '\n' or '\v' or '\f' or '\r',
			"upper" => ignoreCase ? AsciiCharacter.IsLetter( scalar ) : scalar is >= 'A' and <= 'Z',
			"xdigit" => AsciiCharacter.IsHexDigit( scalar ),
			_ => false
		};
	}

	/// <summary>Tests for an ASCII letter, digit or underscore.</summary>
	/// <param name="value">The Unicode scalar.</param>
	/// <returns><see langword="true"/> for alphanumeric scalars and underscore.</returns>
	public bool IsWordCharacter( Rune value ) => value.Value is '_'
		|| AsciiCharacter.IsLetter( value.Value )
		|| AsciiCharacter.IsDigit( value.Value );

	/// <summary>Orders scalar values numerically, optionally folding ASCII letters to uppercase.</summary>
	/// <param name="left">The left scalar.</param>
	/// <param name="right">The right scalar.</param>
	/// <param name="ignoreCase">Whether comparison ignores case.</param>
	/// <returns>A negative value if left sorts first, zero for a tie, or a positive value if right sorts first.</returns>
	public int Compare( Rune left, Rune right, bool ignoreCase ) {
		var leftValue = ignoreCase ? AsciiCharacter.ToUpper( left.Value ) : left.Value;
		var rightValue = ignoreCase ? AsciiCharacter.ToUpper( right.Value ) : right.Value;
		return leftValue.CompareTo( rightValue );
	}

	/// <summary>Tests scalar equality with optional ASCII case folding.</summary>
	/// <param name="left">The left scalar.</param>
	/// <param name="right">The right scalar.</param>
	/// <param name="ignoreCase">Whether comparison ignores case.</param>
	/// <returns><see langword="true"/> when the characters are equal.</returns>
	public bool AreCharactersEqual( Rune left, Rune right, bool ignoreCase ) => 0 == Compare( left, right, ignoreCase );

	/// <summary>Tests C-locale equivalence, which uses the same comparison as literal equality.</summary>
	/// <param name="left">The left scalar.</param>
	/// <param name="right">The right scalar.</param>
	/// <param name="ignoreCase">Whether comparison ignores case.</param>
	/// <returns><see langword="true"/> when the collating elements are equivalent.</returns>
	public bool AreCollatingElementsEquivalent( Rune left, Rune right, bool ignoreCase ) => 0 == Compare( left, right, ignoreCase );
}
