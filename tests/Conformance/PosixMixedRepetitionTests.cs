using System.Text;
using Icod.CommandFramework.RegularExpressions;
using Icod.Expressions.Conformance;
using Icod.Expressions.Ere;
using Icod.Expressions.Posix;
using Xunit;
using static Icod.Expressions.Tests.Conformance.PosixMatchAssertions;

namespace Icod.Expressions.Tests.Conformance;

public sealed class PosixMixedRepetitionTests {
	private static IEnumerable<string> Subjects( int maxLength ) {
		for ( var value = 1; value < ( 1 << ( maxLength + 1 ) ); value++ ) {
			// The leading bit preserves the length, including the empty subject.
			yield return Convert.ToString( value, 2 )[1..].Replace( '0', 'a' ).Replace( '1', 'b' );
		}
	}

	[Theory]
	[InlineData( true, "" )]
	[InlineData( true, "a" )]
	[InlineData( true, "b" )]
	[InlineData( false, "" )]
	[InlineData( false, "a" )]
	[InlineData( false, "b" )]
	public void BoundedNestingAgreesWithIndependentPartitions( bool innerShortest, string suffix ) {
		// Independently list the 14 ways to consume one to three blocks of one
		// or two 'a' characters. Zero means that the block is absent.
		var blocks = from first in new[] { 1, 2 }
			from second in new[] { 0, 1, 2 }
			from third in new[] { 0, 1, 2 }
			where second != 0 || third == 0
			select ( first, second, third, width: first + second + third );
		// A shortest inner block prefers smaller widths chronologically. When
		// all shared widths tie, continuing beats stopping (longer whole match).
		// A shortest parent instead minimizes the total before greedy blocks.
		var ranked = innerShortest
			? blocks.OrderBy( b => b.first ).ThenBy( b => b.second == 0 ? 3 : b.second ).ThenBy( b => b.third == 0 ? 3 : b.third )
			: blocks.OrderBy( b => b.width ).ThenByDescending( b => b.first ).ThenByDescending( b => b.second );
		var choices = ranked.Select( b => (
			text: String.Concat( new string( 'a', b.width ), suffix ), b.width,
			last: b.third != 0 ? b.third : b.second != 0 ? b.second : b.first
		) ).ToArray();
		Assert.Equal( 14, choices.Length );

		int[][] Expected( string input, int offset, bool atStart ) {
			for ( var start = offset; start <= ( atStart ? offset : input.Length ); start++ ) {
				foreach ( var choice in choices ) {
					if ( input.AsSpan( start ).StartsWith( choice.text, StringComparison.Ordinal ) ) {
						var end = start + choice.width;
						return [[start, start + choice.text.Length], [end - choice.last, end]];
					}
				}
			}
			return [];
		}

		const string inner = "(a{1,2}?){1,3}";
		const string outer = "(a{1,2}){1,3}?";
		var provider = PosixEreRegularExpressionProvider.Default;
		var direct = provider.Compile( String.Concat( innerShortest ? inner : outer, suffix ) ).Expression!;
		var inverse = provider.Compile( String.Concat( innerShortest ? outer : inner, suffix ), new() { Minimal = true } ).Expression!;
		foreach ( var input in Subjects( 6 ) ) {
			var prepared = RegularExpressionPreparedByteInput.Prepare( Encoding.ASCII.GetBytes( input ) );
			for ( var offset = 0; offset <= input.Length; offset++ ) {
				foreach ( var atStart in new[] { false, true } ) {
					var expected = Expected( input, offset, atStart );
					var text = direct.Match( input, new() { StartIndex = offset, RequireMatchAtStart = atStart } );
					var bytes = inverse.Match( prepared, new() { StartByteOffset = offset, RequireMatchAtStart = atStart } );
					AssertSpans( expected, TextSpans( text ) );
					AssertSpans( expected, ByteSpans( bytes ) );
				}
			}
		}
	}

	[Theory]
	[InlineData( "+", "*" )]
	[InlineData( "*", "+" )]
	[InlineData( "?", "{1,2}" )]
	[InlineData( "{1,2}", "{0,2}" )]
	[InlineData( "{0,2}", "{2}" )]
	[InlineData( "+", "{2,}" )]
	public void ReversingEveryModifierPreservesSpansAtEveryOffset( string inner, string outer ) {
		string[] shapes = [
			"(a@)#", "(a@)#b", "(a@)#a", "(a@|b)#", "((a@)b)#",
			"((a|aa)@)#", "(a@)#(a|b)", "^(a@)#$", "(a@)#|aa", "((a@)#)"
		];
		var provider = PosixEreRegularExpressionProvider.Default;
		foreach ( var shape in shapes ) {
			string Pattern( bool innerShortest ) => shape
				.Replace( "@", innerShortest ? String.Concat( inner, "?" ) : inner )
				.Replace( "#", innerShortest ? outer : String.Concat( outer, "?" ) );
			foreach ( var innerShortest in new[] { false, true } ) {
				var direct = provider.Compile( Pattern( innerShortest ) ).Expression!;
				var inverse = provider.Compile( Pattern( !innerShortest ), new() { Minimal = true } ).Expression!;
				var bounded = provider.Compile( direct.Pattern, new() { MaximumMatchStates = 1_000_000 } ).Expression!;
				foreach ( var input in Subjects( 5 ) ) {
					var bytes = Encoding.ASCII.GetBytes( input );
					var prepared = RegularExpressionPreparedByteInput.Prepare( bytes );
					for ( var offset = 0; offset <= input.Length; offset++ ) {
						var textOptions = new RegularExpressionMatchOptions { StartIndex = offset };
						var byteOptions = new RegularExpressionByteMatchOptions { StartByteOffset = offset };
						var expected = TextSpans( direct.Match( input, textOptions ) );
						if ( !PosixAnchorCorpus.SameSpans( expected, TextSpans( inverse.Match( input, textOptions ) ) ) ||
							!PosixAnchorCorpus.SameSpans( expected, TextSpans( bounded.Match( input, textOptions ) ) ) ||
							!PosixAnchorCorpus.SameSpans( expected, ByteSpans( direct.Match( bytes, matchOptions: byteOptions ) ) ) ||
							!PosixAnchorCorpus.SameSpans( expected, ByteSpans( inverse.Match( prepared, byteOptions ) ) ) ) {
							Assert.Fail( $"Selection changed for {direct.Pattern} / {inverse.Pattern} on '{input}' at {offset}." );
						}
					}
				}
			}
		}
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public async Task NestedSelectionKeepsLineFlagsLimitsAndCancellation( bool minimal ) {
		var pattern = minimal ? "^((a+)+?)b$" : "^((a+?)+)b$";
		var options = new PosixRegularExpressionOptions { Minimal = minimal, NewLineSensitive = true, MaximumMatchStates = 10_000 };
		var provider = PosixEreRegularExpressionProvider.Default;
		var expression = provider.Compile( pattern, options ).Expression!;
		var limited = provider.Compile( pattern, options with { MaximumMatchStates = 5 } ).Expression!;
		const string input = "x\naaab\ny";
		var prepared = RegularExpressionPreparedByteInput.Prepare( Encoding.ASCII.GetBytes( input ) );
		var flags = new RegularExpressionByteMatchOptions {
			StartByteOffset = 2, RequireMatchAtStart = true, NotBeginningOfLine = true, NotEndOfLine = true
		};
		Assert.Equal( RegularExpressionDiagnosticCode.MatchResourceLimitExceeded,
			( await limited.MatchAsync( prepared, flags ) ).Diagnostic!.Code );
		using var cancellation = new CancellationTokenSource();
		cancellation.Cancel();
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => {
			_ = await expression.MatchAsync( prepared, flags, cancellation.Token );
		} );
		int[][] expected = [[2, 6], [2, 5], [4, 5]];
		AssertSpans( expected, ByteSpans( await expression.MatchAsync( prepared, flags ) ) );
		AssertSpans( expected, TextSpans( expression.Match( input, new() {
			StartIndex = 2, RequireMatchAtStart = true, NotBeginningOfLine = true, NotEndOfLine = true
		} ) ) );
		AssertSpans( [], ByteSpans( expression.Match( prepared, flags with { StartByteOffset = 3 } ) ) );
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public async Task NestedCapturesKeepSourceUnitsAndValues( bool minimal ) {
		const string input = "x😀😀b";
		var bytes = Encoding.UTF8.GetBytes( input );
		var prepared = RegularExpressionPreparedByteInput.Prepare( bytes );
		var pattern = minimal ? "(😀+)+?b" : "(😀+?)+b";
		var expression = PosixEreRegularExpressionProvider.Default.Compile( pattern, new() { Minimal = minimal } ).Expression!;
		var text = await expression.MatchAsync( input, new() { StartIndex = 1 } );
		AssertSpans( [[1, 6], [3, 5]], TextSpans( text ) );
		Assert.Equal( "😀", Assert.Single( text.Match!.Captures ).Value );
		var offset = new RegularExpressionByteMatchOptions { StartByteOffset = 1 };
		foreach ( var result in new[] { expression.Match( bytes, matchOptions: offset ), await expression.MatchAsync( prepared, offset ) } ) {
			AssertSpans( [[1, 10], [5, 9]], ByteSpans( result ) );
			Assert.Equal( Encoding.UTF8.GetBytes( "😀" ), Assert.Single( result.Match!.Captures ).Value.ToArray() );
		}
	}
}
