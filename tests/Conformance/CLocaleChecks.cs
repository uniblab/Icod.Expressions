using System.Text.Json;
using Icod.CommandFramework.RegularExpressions;
using Icod.CommandFramework.Text;
using Icod.Expressions.Posix;

namespace Icod.Expressions.Conformance;

// Shared by the bounded xUnit checks and tools/PosixCLocale. Expected sets
// are computed from ASCII values without the engine's character provider.
internal sealed partial class CLocaleChecks( bool extended, bool ignoreCase ) {
	private static readonly string[] ClassNames = [
		"alnum", "alpha", "blank", "cntrl", "digit", "graph",
		"lower", "print", "punct", "space", "upper", "xdigit"
	];
	private static readonly RegularExpressionInputOptions Raw = new() { DecodingMode = TextDecodingMode.Bytes };
	private static readonly Subject[] Subjects = Enumerable.Range( 0, 128 ).Select( i => new Subject( (char)i ) ).ToArray();

	private sealed class Subject {
		internal Subject( char value ) {
			Value = value;
			Text = value.ToString();
			Bytes = [(byte)value];
			PreparedRaw = RegularExpressionPreparedByteInput.Prepare( Bytes, Raw );
			PreparedUtf8 = RegularExpressionPreparedByteInput.Prepare( Bytes );
		}

		internal char Value { get; }
		internal string Text { get; }
		internal byte[] Bytes { get; }
		internal RegularExpressionPreparedByteInput PreparedRaw { get; }
		internal RegularExpressionPreparedByteInput PreparedUtf8 { get; }
	}

	private IPosixRegularExpressionProvider Provider => extended ? Ere.Provider.Default : Bre.Provider.Default;

	private ICompiledRegularExpression Compile( string pattern, bool lines = false ) {
		var result = Provider.Compile( pattern, new() { IgnoreCase = ignoreCase, NewLineSensitive = lines } );
		return result.Expression ?? throw new InvalidOperationException(
			$"Could not compile {JsonSerializer.Serialize( pattern )} for {Provider.GetType().FullName} with IgnoreCase={ignoreCase}, NewLineSensitive={lines}. {result.Diagnostic}" );
	}

	private static bool InClass( string name, char value ) => name switch {
		"alnum" => Char.IsAsciiLetterOrDigit( value ),
		"alpha" => Char.IsAsciiLetter( value ),
		"blank" => value is '\t' or ' ',
		"cntrl" => value < ' ' || value == 127,
		"digit" => Char.IsAsciiDigit( value ),
		"graph" => value is >= '!' and <= '~',
		"lower" => Char.IsAsciiLetterLower( value ),
		"print" => value is >= ' ' and <= '~',
		"punct" => value is >= '!' and <= '~' && !Char.IsAsciiLetterOrDigit( value ),
		"space" => value is ' ' or >= '\t' and <= '\r',
		"upper" => Char.IsAsciiLetterUpper( value ),
		"xdigit" => Char.IsAsciiHexDigit( value ),
		_ => throw new ArgumentOutOfRangeException( nameof( name ) )
	};

	private char Counterpart( char value ) =>
		ignoreCase && Char.IsAsciiLetter( value ) ? (char)( value ^ 0x20 ) : value;

	internal int CheckClassesAndDot() {
		var comparisons = 0;
		foreach ( var lines in new[] { false, true } ) {
			comparisons += CheckAtom( ".", lines, c => c != 0 && !( lines && c == '\n' ) );
			foreach ( var name in ClassNames ) {
				bool Member( char c ) => InClass( name, c ) || InClass( name, Counterpart( c ) );
				comparisons += CheckAtom( $"[[:{name}:]]", lines, Member );
				comparisons += CheckAtom( $"[^[:{name}:]]", lines, c => !Member( c ) && !( lines && c == '\n' ) );
			}
		}
		return comparisons;
	}

	internal int CheckLiterals( string endpoints ) {
		var comparisons = 0;
		var special = extended ? @".[]*^$\(){}+?|" : @".[]*^$\";
		foreach ( var c in endpoints ) {
			var literal = special.Contains( c ) ? String.Concat( "\\", c ) : c.ToString();
			foreach ( var pattern in new[] { literal, $"[[.{c}.]]", $"[[={c}=]]" } ) {
				comparisons += CheckAtom( pattern, false, value => c == value || c == Counterpart( value ) );
			}
		}
		return comparisons;
	}

	// Collating symbols allow even a hyphen or closing bracket in either position.
	// Compare original endpoints before adding case counterparts to the set.
	internal (int Ordered, int Reversed, int Comparisons) CheckRanges( string endpoints ) {
		var ordered = 0;
		var reversed = 0;
		var comparisons = 0;
		var options = new PosixRegularExpressionOptions { IgnoreCase = ignoreCase };
		foreach ( var start in endpoints ) {
			foreach ( var end in endpoints ) {
				var pattern = $"[[.{start}.]-[.{end}.]]";
				if ( start > end ) {
					var result = Provider.Compile( pattern, options );
					if ( result.IsSuccess || result.Expression is not null ||
						result.Diagnostic is not { Code: RegularExpressionDiagnosticCode.InvalidRange, PatternIndex: 0 } ) {
						throw new InvalidOperationException( $"Expected InvalidRange at 0 for {Provider.GetType().FullName} {JsonSerializer.Serialize( pattern )} with IgnoreCase={ignoreCase}. Got {result.Diagnostic}." );
					}
					reversed++;
					continue;
				}
				ordered++;
				var positive = Compile( pattern );
				var inverse = pattern.Insert( 1, "^" );
				var negative = Compile( inverse );
				foreach ( var subject in Subjects ) {
					bool Contains( char c ) => start <= c && c <= end;
					var expected = Contains( subject.Value ) || Contains( Counterpart( subject.Value ) );
					CheckByteSpan( positive.Match( subject.PreparedRaw ), expected, pattern, subject.Value, "prepared raw" );
					CheckByteSpan( negative.Match( subject.PreparedRaw ), !expected, inverse, subject.Value, "prepared raw" );
					comparisons += 2;
				}
			}
		}
		return (ordered, reversed, comparisons);
	}

	private int CheckAtom( string pattern, bool lines, Func<char, bool> member ) {
		var expression = Compile( pattern, lines );
		var comparisons = 0;
		foreach ( var subject in Subjects ) {
			var value = subject.Value;
			var expected = member( value );
			var text = expression.Match( subject.Text );
			if ( !text.IsSuccess || text.IsMatch != expected || ( expected && text.Match is not { Index: 0, Length: 1 } ) ) {
				throw Mismatch( pattern, value, "text", expected, lines );
			}
			CheckByteSpan( expression.Match( subject.Bytes, Raw ), expected, pattern, value, "raw", lines );
			CheckByteSpan( expression.Match( subject.PreparedRaw ), expected, pattern, value, "prepared raw", lines );
			CheckByteSpan( expression.Match( subject.Bytes ), expected, pattern, value, "UTF-8", lines );
			CheckByteSpan( expression.Match( subject.PreparedUtf8 ), expected, pattern, value, "prepared UTF-8", lines );
			comparisons += 5;
		}
		return comparisons;
	}

	private void CheckByteSpan( RegularExpressionByteMatchResult result, bool expected, string pattern, char value, string surface, bool lines = false ) {
		if ( !result.IsSuccess || result.IsMatch != expected || ( expected && result.Match is not { ByteIndex: 0, ByteLength: 1 } ) ) {
			throw Mismatch( pattern, value, surface, expected, lines );
		}
	}

	private InvalidOperationException Mismatch( string pattern, char value, string surface, bool expected, bool lines ) =>
		new( $"Expected match={expected} for {Provider.GetType().FullName} {JsonSerializer.Serialize( pattern )} on {surface} U+{(int)value:X4} with IgnoreCase={ignoreCase}, NewLineSensitive={lines}." );
}
