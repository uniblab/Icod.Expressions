namespace Icod.Expressions.Internal.Text;

/// <summary>ASCII classification and simple case pairs for integer scalar values.</summary>
internal static class AsciiCharacter {
	internal static bool IsLetter( int value ) => value is >= 'A' and <= 'Z' or >= 'a' and <= 'z';

	internal static bool IsDigit( int value ) => value is >= '0' and <= '9';

	internal static bool IsHexDigit( int value ) => IsDigit( value ) || value is >= 'A' and <= 'F' or >= 'a' and <= 'f';

	internal static int ToUpper( int value ) => value is >= 'a' and <= 'z'
		? value - ( 'a' - 'A' )
		: value
	;

	internal static int ToLower( int value ) => value is >= 'A' and <= 'Z'
		? value + ( 'a' - 'A' )
		: value
	;
}
