using Icod.Expressions.Conformance;
using Xunit;
using static Icod.Expressions.Tests.Conformance.PosixMatchAssertions;

namespace Icod.Expressions.Tests.Conformance;

public sealed partial class PosixCLocaleTests {
	// Keep both sides of the letter blocks and the punctuation between them.
	// The release runner substitutes every non-NUL ASCII endpoint.
	private const string Boundaries = "\u0001\t\n\r -09@AZ[\\]^_\u0060az~\u007f";

	[Theory]
	[InlineData( false, false )]
	[InlineData( false, true )]
	[InlineData( true, false )]
	[InlineData( true, true )]
	public void AsciiMembershipMatchesIndependentSets( bool extended, bool ignoreCase ) {
		var checks = new CLocaleChecks( extended, ignoreCase );
		Assert.Equal( 32_000, checks.CheckClassesAndDot() );
		Assert.Equal( 40_320, checks.CheckLiterals( Boundaries ) );
		Assert.Equal( (231, 210, 59_136), checks.CheckRanges( Boundaries ) );
	}

	[Theory]
	[InlineData( false, false )]
	[InlineData( false, true )]
	[InlineData( true, false )]
	[InlineData( true, true )]
	public void CapturesMatchIndependentPartitions( bool ignoreCase, bool newLineSensitive ) {
		Assert.Equal( 2_592, CLocaleChecks.CheckPartitions( ignoreCase, newLineSensitive, exhaustive: false ) );
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public async Task BreReferencesCompareEveryNonNullAsciiPair( bool ignoreCase ) {
		var result = Bre.Provider.Default.Compile( @"^\(.\)\1$", new() { IgnoreCase = ignoreCase } );
		Assert.True( result.IsSuccess, result.Diagnostic?.Message );
		var expression = result.Expression!;
		var hits = 0;
		for ( char first = '\u0001'; first < 128; first++ ) {
			for ( char second = '\u0001'; second < 128; second++ ) {
				var input = new string( [first, second] );
				var expected = first == second || ( ignoreCase && Char.ToUpperInvariant( first ) == Char.ToUpperInvariant( second ) );
				var observed = expression.Match( input );
				Assert.True( observed.IsSuccess && observed.IsMatch == expected,
					$"Unexpected reference result for U+{(int)first:X4} U+{(int)second:X4} with IgnoreCase={ignoreCase}." );
				if ( expected ) {
					Assert.Equal( first.ToString(), Assert.Single( observed.Match!.Captures ).Value );
					await AssertSurfaces( expression, input, [[0, 2], [0, 1]] );
					hits++;
				}
			}
		}
		Assert.Equal( ignoreCase ? 179 : 127, hits );
	}

	// XBD 9.4.7-9.4.9. Anchors belong to their own alternative. For a
	// shared start, the longer literal wins regardless of branch order.
	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public async Task EreAlternativesKeepTheirOwnAnchors( bool lines ) {
		string[] branches = ["a", "ab", "b", "^a", "b$", "^ab$", "^", "$"];
		var inputs = Enumerable.Range( 0, 4 ).SelectMany( Words ).ToArray();
		Assert.Equal( 40, inputs.Length );
		foreach ( var left in branches ) {
			foreach ( var right in branches ) {
				var pattern = String.Concat( left, "|", right );
				var result = Ere.Provider.Default.Compile( pattern, new() { NewLineSensitive = lines } );
				Assert.True( result.IsSuccess, result.Diagnostic?.Message );
				foreach ( var input in inputs ) {
					int[][] expected = [];
					for ( var start = 0; start <= input.Length; start++ ) {
						var length = Math.Max( LengthAt( left, input, start ), LengthAt( right, input, start ) );
						if ( length >= 0 ) {
							expected = [[start, start + length]];
							break;
						}
					}
					await AssertSurfaces( result.Expression!, input, expected );
				}
			}
		}

		int LengthAt( string branch, string input, int start ) {
			var literal = branch.Trim( '^', '$' );
			var end = start + literal.Length;
			if ( !input.AsSpan( start ).StartsWith( literal, StringComparison.Ordinal ) ||
				( branch.StartsWith( '^' ) && start != 0 && !( lines && input[start - 1] == '\n' ) ) ||
				( branch.EndsWith( '$' ) && end != input.Length && !( lines && input[end] == '\n' ) ) ) {
				return -1;
			}
			return literal.Length;
		}

		static IEnumerable<string> Words( int length ) {
			if ( length == 0 ) {
				return [""];
			}
			return Words( length - 1 ).SelectMany( prefix => "ab\n".Select( c => String.Concat( prefix, c ) ) );
		}
	}
}
