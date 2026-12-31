using System.Text;
using Icod.CommandFramework.RegularExpressions;
using Icod.Expressions.Internal.Locales;

namespace Icod.Expressions.Locales;

/// <summary>An immutable, versioned locale descriptor and pinned scalar data. Check capabilities before compiling a pattern.</summary>
public sealed class Profile {
	private readonly DataKind dataKind;
	private static readonly string[] Names = [
		"alnum", "alpha", "blank", "cntrl", "digit", "graph", "lower", "print",
		"punct", "space", "upper", "xdigit", "combining", "combining_level3"
	];
	internal Profile( string name, DataKind kind, string policy, Capabilities compilation ) {
		Name = name; dataKind = kind; PolicyRevision = policy;
		Version = String.Concat( DataRevision, "+", policy );
		Id = String.Concat( name, "@", Version );
		Capabilities = Capabilities.CharacterClasses | Capabilities.SimpleCaseMappings | Capabilities.CaseClosure | compilation;
		CharacterClassNames = Array.AsReadOnly( kind == DataKind.Ascii ? Names[..12] : Names.ToArray() );
	}

	/// <summary>Gets the exact canonical locale name.</summary>
	public string Name { get; }
	/// <summary>Gets the stable canonical-name and version identity.</summary>
	public string Id { get; }
	/// <summary>Gets the pinned data and managed-policy version.</summary>
	public string Version { get; }
	/// <summary>Gets the source-data revision, independent of the host's installed locales.</summary>
	public string DataRevision => CharacterData.Revision;
	/// <summary>Gets the source commit recorded by the data provenance manifest.</summary>
	public string SourceRevision => CharacterData.SourceRevision;
	/// <summary>Gets the managed comparison-policy revision.</summary>
	public string PolicyRevision { get; }
	/// <summary>Gets the Unicode character-data version, or null for invariant ASCII.</summary>
	public string? UnicodeVersion => dataKind == DataKind.Ascii ? null : "16.0.0";
	/// <summary>Gets the SHA-256 of the uncompressed native class/simple-mapping stream.</summary>
	public string CharacterDataSha256 => CharacterData.RawHash( dataKind );
	/// <summary>Gets the SHA-256 of class masks and independently verified managed case-family minima.</summary>
	public string CaseClosureSha256 => CharacterData.ClosureHash( dataKind );
	/// <summary>Gets the qualified data and compilation surfaces. Character data does not imply collation or matching support.</summary>
	public Capabilities Capabilities { get; }
	/// <summary>Gets the immutable list of exact, lowercase class names available for scalar queries.</summary>
	public IReadOnlyList<string> CharacterClassNames { get; }

	/// <summary>Tests an exact class name without culture-based normalization.</summary>
	/// <param name="className">The lowercase class name, such as <c>alpha</c>, without delimiters.</param>
	/// <returns>True if the name appears in <see cref="CharacterClassNames"/>.</returns>
	public bool IsSupportedClass( string className ) {
		ArgumentNullException.ThrowIfNull( className );
		return ClassBit( className ) != 0;
	}
	private int ClassBit( string name ) {
		for ( var bit = 0; bit < CharacterClassNames.Count; bit++ ) {
			if ( String.Equals( name, CharacterClassNames[bit], StringComparison.Ordinal ) ) { return 1 << bit; }
		}
		return 0;
	}
	/// <summary>Tests a character against a named class using the profile's pinned data.</summary>
	/// <param name="value">The Unicode scalar to test.</param>
	/// <param name="className">The lowercase class name without delimiters.</param>
	/// <param name="ignoreCase">Also test characters in the same managed case family.</param>
	/// <returns>True for membership. Unknown class names return false.</returns>
	public bool IsCharacterClass( Rune value, string className, bool ignoreCase = false ) {
		ArgumentNullException.ThrowIfNull( className );
		var bit = ClassBit( className );
		if ( bit == 0 ) { return false; }
		var current = value.Value;
		for ( var count = 0; count < 4; count++ ) {
			var data = CharacterData.Read( dataKind, current );
			if ( ( data.Mask & bit ) != 0 ) { return true; }
			if ( !ignoreCase || data.Next == value.Value ) { return false; }
			current = data.Next;
		}
		return false;
	}
	/// <summary>Applies the locale's simple uppercase mapping.</summary>
	/// <param name="value">The Unicode scalar to map.</param>
	/// <returns>One uppercase scalar, or the original scalar if it has no mapping.</returns>
	public Rune ToUpper( Rune value ) => new( Read( value ).Upper );
	/// <summary>Applies the locale's simple lowercase mapping.</summary>
	/// <param name="value">The Unicode scalar to map.</param>
	/// <returns>One lowercase scalar, or the original scalar if it has no mapping.</returns>
	public Rune ToLower( Rune value ) => new( Read( value ).Lower );
	/// <summary>Tests membership in the same managed case family. GNU matching has its own case rules.</summary>
	/// <param name="left">The first scalar.</param>
	/// <param name="right">The second scalar.</param>
	/// <returns>True for identical scalars or scalars connected by the locale's simple case mappings in either direction.</returns>
	public bool AreCaseEquivalent( Rune left, Rune right ) => CaseKey( left.Value ) == CaseKey( right.Value );
	internal int CaseKey( int scalar ) {
		var current = scalar;
		var minimum = scalar;
		for ( var count = 0; count < 4; count++ ) {
			current = CharacterData.Read( dataKind, current ).Next;
			minimum = Math.Min( minimum, current );
			if ( current == scalar ) { break; }
		}
		return minimum;
	}
	internal CharacterData.ScalarData Read( Rune value ) => CharacterData.Read( dataKind, value.Value );
	internal IRegularExpressionCharacterClassProvider StrictProvider() {
		if ( ( Capabilities & Capabilities.StrictPosixMatching ) == 0 ) {
			throw new NotSupportedException( String.Concat( "Locale profile '", Name, "' provides character data only; collation and strict matching are not available." ) );
		}
		if ( ReferenceEquals( this, Profiles.C ) ) { return PosixCLocaleRegularExpressionCharacterClassProvider.Instance; }
		if ( Name == Profiles.CUtf8.Name ) { return Internal.Posix.CUtf8CharacterClasses.Instance; }
		return new Internal.Locales.Collation.LanguageCharacterClasses( this );
	}
	internal IRegularExpressionCharacterClassProvider GnuProvider() {
		if ( ( Capabilities & Capabilities.GnuMatching ) == 0 ) {
			throw new NotSupportedException( String.Concat( "Locale profile '", Name, "' has no qualified GNU matching policy." ) );
		}
		if ( ReferenceEquals( this, Profiles.C ) ) { return PosixCLocaleRegularExpressionCharacterClassProvider.Instance; }
		if ( ReferenceEquals( this, Profiles.CUtf8 ) ) { return new Internal.Gnu.CUtf8CharacterClasses( this ); }
		return new Internal.Gnu.LanguageCharacterClasses( this );
	}
}
