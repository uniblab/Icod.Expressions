using System.Text.Json;
using Icod.CommandFramework.RegularExpressions;
using Icod.Expressions.Posix;
using Xunit;
using Code = Icod.CommandFramework.RegularExpressions.RegularExpressionDiagnosticCode;
using static Icod.Expressions.Tests.Conformance.PosixMatchAssertions;

namespace Icod.Expressions.Tests.Conformance;

public sealed partial class PosixCLocaleTests {
	private static IPosixRegularExpressionProvider Provider( bool extended ) =>
		extended ? Ere.Provider.Default : Bre.Provider.Default;

	private static ICompiledRegularExpression Compile( bool extended, string pattern, bool minimal = false ) {
		var result = Provider( extended ).Compile( pattern, new() { Minimal = minimal } );
		Assert.True( result.IsSuccess, $"{JsonSerializer.Serialize( pattern )} failed with {result.Diagnostic}." );
		Assert.Null( result.Diagnostic );
		return Assert.IsAssignableFrom<ICompiledRegularExpression>( result.Expression );
	}

	private static void Reject( bool extended, string pattern, Code code, int offset, bool minimal = false ) {
		var result = Provider( extended ).Compile( pattern, new() { Minimal = minimal } );
		Assert.True( !result.IsSuccess && result.Expression is null && result.Diagnostic is { } error
			&& error.Code == code && error.PatternIndex == offset && !String.IsNullOrWhiteSpace( error.Message ),
			$"Expected {code} at {offset} for {JsonSerializer.Serialize( pattern )}, got {result.Diagnostic}." );
	}

	// XBD 9.3.2 and 9.4.2. Supply a preceding atom so BRE \{ starts an interval.
	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public async Task EveryAsciiEscapeHasAnExplicitInterpretation( bool extended ) {
		const string common = @".[]*^$\";
		for ( var value = 1; value <= 127; value++ ) {
			var c = (char)value;
			var pattern = String.Concat( @"x\", c );
			if ( common.Contains( c ) || ( extended ? "(){}+?|" : "+?|" ).Contains( c ) ) {
				// The three BRE operator escapes take the implementation-defined literal choice.
				var expression = Compile( extended, pattern );
				await AssertSurfaces( expression, String.Concat( "x", c ), [[0, 2]] );
				await AssertSurfaces( expression, "x", [] );
			} else {
				// Only missing BRE references are standard-invalid. The other errors
				// pin the library's rejection of incomplete or undefined syntax.
				var code = c switch {
					>= '1' and <= '9' => Code.InvalidBackReference,
					'(' when !extended => Code.UnterminatedSubexpression,
					')' when !extended => Code.UnmatchedClosingSubexpression,
					'{' when !extended => Code.InvalidInterval,
					_ => Code.UnsupportedSyntax
				};
				Reject( extended, pattern, code, 1 );
			}
		}
	}

	// XBD 9.3.6. Test every digit on both sides of the closing delimiter.
	[Theory]
	[InlineData( 1 )]
	[InlineData( 2 )]
	[InlineData( 3 )]
	[InlineData( 4 )]
	[InlineData( 5 )]
	[InlineData( 6 )]
	[InlineData( 7 )]
	[InlineData( 8 )]
	[InlineData( 9 )]
	public async Task BreReferencesRequireTheNumberedGroupToHaveClosed( int number ) {
		const string alphabet = "abcdefghij";
		var reference = String.Concat( "\\", (char)( '0' + number ) );
		var prefix = "^";
		for ( var closed = 0; closed <= alphabet.Length; closed++ ) {
			var pattern = String.Concat( prefix, reference, "0$" );
			if ( closed < number ) {
				Reject( false, pattern, Code.InvalidBackReference, prefix.Length );
			} else {
				var input = String.Concat( alphabet[..closed], alphabet[number - 1], "0" );
				int[][] expected = [[0, input.Length], ..Enumerable.Range( 0, closed ).Select( i => new[] { i, i + 1 } )];
				var expression = Compile( false, pattern );
				await AssertSurfaces( expression, input, expected );
				await AssertSurfaces( expression, String.Concat( alphabet[..closed], "z0" ), [] );
			}
			if ( closed == number - 1 ) {
				var open = String.Concat( prefix, @"\(x\(y\)" );
				Reject( false, String.Concat( open, reference, @"\)$" ), Code.InvalidBackReference, open.Length );
				Reject( false, String.Concat( prefix, reference, @"\(x\)$" ), Code.InvalidBackReference, prefix.Length );
			}
			if ( closed < alphabet.Length ) {
				prefix = String.Concat( prefix, @"\(", alphabet[closed], @"\)" );
			}
		}
	}

	// XBD 9.4.3 and 9.4.6. One suffix is a modifier. Any further
	// duplication, or a duplication without an atom, has undefined behavior.
	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public async Task EreRepetitionsAllowExactlyOneModifier( bool minimal ) {
		(string Token, int Short, int Long)[] repetitions = [
			("*", 0, 4), ("+", 1, 4), ("?", 0, 1), ("{2}", 2, 2), ("{2,}", 2, 4), ("{1,3}", 1, 3)
		];
		foreach ( var (token, shortest, longest) in repetitions ) {
			foreach ( var prefix in new[] { "", "b|", "^", "$", "(" } ) {
				var pattern = String.Concat( prefix, token, prefix == "(" ? "a)" : "a" );
				Reject( true, pattern, Code.InvalidRepetitionOperator, prefix.Length, minimal );
			}
			foreach ( var modified in new[] { false, true } ) {
				var pattern = String.Concat( "a", token, modified ? "?" : "" );
				var length = minimal != modified ? shortest : longest;
				await AssertSurfaces( Compile( true, pattern, minimal ), "aaaa", [[0, length]] );
				foreach ( var next in repetitions ) {
					if ( !modified && next.Token == "?" ) {
						continue;
					}
					Reject( true, String.Concat( pattern, next.Token ), Code.InvalidRepetitionOperator, pattern.Length, minimal );
				}
			}
		}
	}

	[Fact]
	public async Task BreLeadingStarsAreLiteralsAndAdjacentDuplicationsAreRejected() {
		string[] repetitions = ["*", @"\{2\}", @"\{2,\}", @"\{1,3\}"];
		foreach ( var prefix in new[] { "", "^", @"\(", @"\(^" } ) {
			var grouped = prefix.Contains( '(' );
			var suffix = grouped ? @"\)" : "";
			var expression = Compile( false, String.Concat( prefix, "**", suffix ) );
			await AssertSurfaces( expression, "***", grouped ? [[0, 3], [0, 3]] : [[0, 3]] );
			foreach ( var interval in repetitions[1..] ) {
				Reject( false, String.Concat( prefix, interval, "a", suffix ), Code.InvalidRepetitionOperator, prefix.Length );
			}
		}
		foreach ( var first in repetitions ) {
			foreach ( var second in repetitions ) {
				Reject( false, String.Concat( "a", first, second ), Code.InvalidRepetitionOperator, 1 + first.Length );
			}
		}
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public async Task IntervalFieldsDistinguishSyntaxFromTheManagedBound( bool extended ) {
		var opener = extended ? "xy{" : @"xy\{";
		var closer = extended ? "}" : @"\}";
		// Empty upper bounds are valid. Empty lower bounds, signs, whitespace,
		// extra commas and descending bounds violate the interval grammar.
		(string Text, int? Value)[] fields = [
			("", null), ("0", 0), ("01", 1), ("2", 2), (" 1", null),
			("1 ", null), ("+1", null), ("-1", null), ("1,", null), ("x", null)
		];
		foreach ( var (lower, minimum) in fields ) {
			foreach ( var (upper, maximum) in fields ) {
				var pattern = String.Concat( opener, lower, ",", upper, closer );
				var bound = upper == "" ? Int32.MaxValue : maximum;
				if ( minimum is not int min || bound is not int max || max < min ) {
					Reject( extended, pattern, Code.InvalidInterval, 2 );
				} else {
					var expression = Compile( extended, pattern );
					for ( var length = 0; length <= 3; length++ ) {
						var input = String.Concat( "x", new string( 'y', length ) );
						int[][] expected = length < min ? [] : [[0, 1 + Math.Min( max, length )]];
						await AssertSurfaces( expression, input, expected );
					}
				}
			}
		}
		foreach ( var value in new[] { "32768", "00032768", "2147483648", new string( '9', 40 ) } ) {
			foreach ( var field in new[] { value, String.Concat( value, "," ), String.Concat( "0,", value ) } ) {
				Reject( extended, String.Concat( opener, field, closer ), Code.InvalidInterval, 2 );
			}
		}
	}
}
