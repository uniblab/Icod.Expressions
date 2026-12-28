using Xunit;
using Code = Icod.CommandFramework.RegularExpressions.RegularExpressionDiagnosticCode;
using static Icod.Expressions.Tests.Conformance.PosixMatchAssertions;

namespace Icod.Expressions.Tests.Conformance;

public sealed partial class PosixCLocaleTests {
	// XBD 9.3.5 and 9.4.5. A nonempty symbol absent from LC_COLLATE
	// is invalid even in a negated list or at either end of a range.
	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public void MissingCollatingSymbolsAreInvalidInEveryListPosition( bool extended ) {
		foreach ( var prefix in new[] { "p[", "p[^" } ) {
			foreach ( var (before, after) in new[] { ("", "x"), ("x", ""), ("", "-z"), ("a-", "") } ) {
				var pattern = String.Concat( prefix, before, "[.ch.]", after, "]" );
				Reject( extended, pattern, Code.UnsupportedCollatingElement, prefix.Length + before.Length );
			}
		}
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public async Task IncompleteListTermsReportTheUnclosedDelimiter( bool extended ) {
		foreach ( var opener in new[] { "p[", "p[^" } ) {
			foreach ( var token in new[] { "[:alpha:]", "[.a.]", "[=a=]" } ) {
				var pattern = String.Concat( opener, token, "]" );
				for ( var length = opener.Length; length < pattern.Length; length++ ) {
					var innerIncomplete = length >= opener.Length + 2 && length < opener.Length + token.Length;
					Reject( extended, pattern[..length], Code.UnterminatedBracketExpression, innerIncomplete ? opener.Length : 1 );
				}
				await AssertSurfaces( Compile( extended, pattern ), "pa", opener == "p[" ? [[0, 2]] : [] );
			}
		}
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public async Task BracketEdgesAndAmbiguousDelimitersKeepDistinctMeanings( bool extended ) {
		(string Body, string Members)[] lists = [
			("]a-", "]a-"), ("%--", "%&'()*+,-"), ("--@", "-./0123456789:;<=>?@"),
			// XBD 9.3.5 item 8 leaves these three interpretations unspecified.
			// With only one enclosing pair of brackets we choose a literal list.
			(".a.", ".a"), ("=a=", "=a"), (":digit:", ":digit")
		];
		foreach ( var (body, members) in lists ) {
			foreach ( var negate in new[] { false, true } ) {
				var pattern = String.Concat( negate ? "[^" : "[", body, "]" );
				var expression = Compile( extended, pattern );
				for ( var value = 1; value < 128; value++ ) {
					int[][] expected = members.Contains( (char)value ) != negate ? [[0, 1]] : [];
					await AssertSurfaces( expression, ( (char)value ).ToString(), expected );
				}
			}
		}
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public void RangeEndpointPoliciesApplyToBothListKinds( bool extended ) {
		foreach ( var prefix in new[] { "p[", "p[^" } ) {
			// Class endpoints and chained ranges are undefined, equivalence
			// endpoints are unspecified. All three are rejected by the library.
			foreach ( var endpoint in new[] { "[:digit:]", "[=a=]" } ) {
				Reject( extended, String.Concat( prefix, endpoint, "-z]" ), Code.InvalidRange, prefix.Length + endpoint.Length );
				Reject( extended, String.Concat( prefix, "a-", endpoint, "]" ), Code.InvalidRange, prefix.Length + 2 + endpoint.Length );
			}
			Reject( extended, String.Concat( prefix, "a-m-z]" ), Code.InvalidRange, prefix.Length + 3 );
		}
	}
}
