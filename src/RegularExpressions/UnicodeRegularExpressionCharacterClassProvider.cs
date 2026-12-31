using System.Globalization;
using System.Text;

namespace Icod.CommandFramework.RegularExpressions;

/// <summary>Implements POSIX-style classes and scalar collation with .NET Unicode and culture data.</summary>
public sealed class UnicodeRegularExpressionCharacterClassProvider : IRegularExpressionCharacterClassProvider {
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

	private readonly CompareInfo compareInfo;

	/// <summary>Initializes a provider using the supplied culture.</summary>
	/// <param name="culture">The culture whose collation rules are used.</param>
	public UnicodeRegularExpressionCharacterClassProvider( CultureInfo culture ) {
		ArgumentNullException.ThrowIfNull( culture );
		Culture = culture;
		compareInfo = culture.CompareInfo;
	}

	/// <summary>Gets a provider using <see cref="CultureInfo.CurrentCulture"/>.</summary>
	public static UnicodeRegularExpressionCharacterClassProvider CurrentCulture => new( CultureInfo.CurrentCulture );

	/// <summary>Gets an invariant provider suitable for deterministic tests and culture-neutral commands.</summary>
	public static UnicodeRegularExpressionCharacterClassProvider InvariantCulture { get; } = new( CultureInfo.InvariantCulture );

	/// <summary>Gets the culture used for collation.</summary>
	public CultureInfo Culture { get; }

	/// <summary>Checks a class name using an ordinal, case-sensitive comparison.</summary>
	/// <param name="className">The invariant lower-case class name.</param>
	/// <returns><see langword="true"/> when the class is supported.</returns>
	public bool IsSupportedClass( string className ) {
		ArgumentNullException.ThrowIfNull( className );
		return SupportedClasses.Contains( className );
	}

	/// <summary>Tests a named class using .NET Unicode character data.</summary>
	/// <param name="value">The Unicode scalar.</param>
	/// <param name="className">The invariant lower-case class name.</param>
	/// <param name="ignoreCase">Whether case distinctions are ignored.</param>
	/// <returns><see langword="true"/> when the scalar belongs to the class.</returns>
	public bool IsCharacterClass( Rune value, string className, bool ignoreCase ) {
		ArgumentNullException.ThrowIfNull( className );
		var category = Rune.GetUnicodeCategory( value );
		return className switch {
			"alnum" => Rune.IsLetterOrDigit( value ),
			"alpha" => Rune.IsLetter( value ),
			"blank" => value.Value is '\t' || category is UnicodeCategory.SpaceSeparator,
			"cntrl" => category is UnicodeCategory.Control,
			"digit" => category is UnicodeCategory.DecimalDigitNumber,
			"graph" => IsGraphical( value, category ),
			"lower" => ignoreCase ? Rune.IsLetter( value ) : Rune.IsLower( value ),
			"print" => IsPrintable( value, category ),
			"punct" => IsGraphical( value, category ) && !Rune.IsLetterOrDigit( value ),
			"space" => Rune.IsWhiteSpace( value ),
			"upper" => ignoreCase ? Rune.IsLetter( value ) : Rune.IsUpper( value ),
			"xdigit" => IsHexadecimalDigit( value ),
			_ => false
		};
	}

	/// <summary>Tests for a Unicode letter, decimal digit or underscore.</summary>
	/// <param name="value">The Unicode scalar.</param>
	/// <returns><see langword="true"/> for alphanumeric scalars and underscore.</returns>
	public bool IsWordCharacter( Rune value ) => value.Value is '_' || Rune.IsLetterOrDigit( value );

	/// <summary>Orders the scalars using the provider's culture.</summary>
	/// <param name="left">The left scalar.</param>
	/// <param name="right">The right scalar.</param>
	/// <param name="ignoreCase">Whether comparison ignores case.</param>
	/// <returns>A negative value if left sorts first, zero for a tie, or a positive value if right sorts first.</returns>
	public int Compare( Rune left, Rune right, bool ignoreCase ) => compareInfo.Compare(
		left.ToString(),
		right.ToString(),
		ignoreCase ? CompareOptions.IgnoreCase : CompareOptions.None
	);

	/// <summary>Tests exact scalar equality or, when ignoring case, equality under the provider's culture.</summary>
	/// <param name="left">The left scalar.</param>
	/// <param name="right">The right scalar.</param>
	/// <param name="ignoreCase">Whether comparison ignores case.</param>
	/// <returns><see langword="true"/> when the characters are equal.</returns>
	public bool AreCharactersEqual( Rune left, Rune right, bool ignoreCase ) => ignoreCase
		? 0 == compareInfo.Compare( left.ToString(), right.ToString(), CompareOptions.IgnoreCase )
		: left == right;

	/// <summary>Tests equivalence using the provider's culture while ignoring nonspacing marks.</summary>
	/// <param name="left">The left scalar.</param>
	/// <param name="right">The right scalar.</param>
	/// <param name="ignoreCase">Whether comparison ignores case.</param>
	/// <returns><see langword="true"/> when the collating elements are equivalent.</returns>
	public bool AreCollatingElementsEquivalent( Rune left, Rune right, bool ignoreCase ) {
		var compareOptions = CompareOptions.IgnoreNonSpace;
		if ( ignoreCase ) {
			compareOptions |= CompareOptions.IgnoreCase;
		}
		return 0 == compareInfo.Compare( left.ToString(), right.ToString(), compareOptions );
	}

	private static bool IsGraphical( Rune value, UnicodeCategory category ) =>
		IsPrintable( value, category ) && !Rune.IsWhiteSpace( value );

	private static bool IsPrintable( Rune value, UnicodeCategory category ) =>
		0 != value.Value
		&& category is not UnicodeCategory.Control
		&& category is not UnicodeCategory.Format
		&& category is not UnicodeCategory.Surrogate
		&& category is not UnicodeCategory.OtherNotAssigned;

	private static bool IsHexadecimalDigit( Rune value ) => value.Value is >= '0' and <= '9'
		or >= 'a' and <= 'f'
		or >= 'A' and <= 'F';
}
