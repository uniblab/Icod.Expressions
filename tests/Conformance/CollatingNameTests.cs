using System.Text;
using Icod.CommandFramework.RegularExpressions;
using Icod.CommandFramework.Text;
using Icod.Expressions.Conformance;
using Icod.Expressions.Gnu;
using Icod.Expressions.Posix;
using Xunit;
using static Icod.Expressions.Tests.Conformance.PosixMatchAssertions;
using Code = Icod.CommandFramework.RegularExpressions.RegularExpressionDiagnosticCode;

namespace Icod.Expressions.Tests.Conformance;

public sealed class CollatingNameTests {
	private static readonly RegularExpressionInputOptions Raw = new() { DecodingMode = TextDecodingMode.Bytes };
	public static IEnumerable<object[]> GnuCases() => CByteDomainCases.Profiles.SelectMany( profile => Bits().SelectMany( eq => Bits().SelectMany( negated => Bits().Select( folded => new object[] { profile.Name, eq, negated, folded } ) ) ) );
	public static IEnumerable<object[]> StrictCases() => Bits().SelectMany( extended => Locales().SelectMany( locale => Bits().SelectMany( eq => Bits().SelectMany( negated => Bits().Select( folded => new object[] { extended, locale, eq, negated, folded } ) ) ) ) );
	public static IEnumerable<object[]> DiagnosticCases() => Bits().SelectMany( extended => Locales().SelectMany( locale => Bits().Select( eq => new object[] { extended, locale, eq } ) ) );
	public static IEnumerable<object[]> RangeCases() => Bits().SelectMany( extended => Locales().Select( locale => new object[] { extended, locale } ) );
	public static IEnumerable<object[]> OpaqueCases() => Bits().SelectMany( extended => Locales().SelectMany( locale => new[] { InvalidEncodingPolicy.PreserveBytes, InvalidEncodingPolicy.Replace }.Select( policy => new object[] { extended, locale, policy } ) ) );
	private static bool[] Bits() => [false, true];
	private static Locale[] Locales() => [Locale.C, Locale.CUtf8];
	private static IPosixRegularExpressionProvider Provider( bool extended ) => extended ? Ere.Provider.Default : Bre.Provider.Default;

	[Fact]
	public void InventoryKeepsAsciiNamesAndUnicodePoliciesSeparate() {
		Assert.Equal( Enumerable.Range( 1, 127 ), CollatingNameCases.AsciiNames );
		Assert.Equal( 21, CollatingNameCases.CompactNames.Distinct().Count() );
		Assert.All( CollatingNameCases.CompactNames, name => Assert.Contains( name, CollatingNameCases.AsciiNames ) );
		Assert.Equal( 59, CollatingNameCases.Scalars.Distinct().Count() );
	}

	[Theory]
	[MemberData( nameof( GnuCases ) )]
	public async Task CanonicalNamesCompareOriginalBytesAcrossProfiles( string profileName, bool equivalence, bool negated, bool folded ) {
		var profile = Assert.Single( CByteDomainCases.Profiles, profile => profile.Name == profileName );
		foreach ( var name in CollatingNameCases.CompactNames ) {
			foreach ( var suppress in Bits() ) {
				var result = GnuRegularExpressionProvider.Default.Compile( CollatingNameCases.Pattern( name, equivalence, negated, profile.BareGroups ), CByteDomainCases.Options( profileName ) with { IgnoreCase = folded, SuppressCaptures = suppress } );
				Assert.True( result.IsSuccess, result.Diagnostic?.Message ); Assert.Equal( 1, result.Expression!.CaptureCount );
				for ( var value = 0; value < 256; value++ ) { await AssertBytes( result.Expression, new byte[] { (byte)value }, Raw, CollatingNameCases.Expected( name, value, negated, folded, suppress ) ); }
			}
		}
	}

	[Theory]
	[MemberData( nameof( StrictCases ) )]
	public async Task StrictNamesPreserveLocaleAndOriginalSourceWidths( bool extended, Locale locale, bool equivalence, bool negated, bool folded ) {
		foreach ( var name in CollatingNameCases.Scalars.Where( value => value != 0 ) ) {
			foreach ( var newline in Bits() ) {
				foreach ( var suppress in Bits() ) {
					var pattern = CollatingNameCases.Pattern( name, equivalence, negated, extended, "😀", "!" );
					var expression = await Compile( extended, locale, pattern, folded, newline, suppress );
					foreach ( var value in CollatingNameCases.Scalars ) {
						var rune = new Rune( value ); var input = String.Concat( "😀", rune.ToString(), "!" );
						await AssertText( expression, input, CollatingNameCases.Expected( name, value, negated, folded, suppress, locale == Locale.CUtf8, newline, rune.Utf16SequenceLength, 2, 1 ) );
						await AssertBytes( expression, Slice( Encoding.UTF8.GetBytes( input ) ), new(), CollatingNameCases.Expected( name, value, negated, folded, suppress, locale == Locale.CUtf8, newline, rune.Utf8SequenceLength, 4, 1 ) );
					}
				}
			}
		}
	}

	[Theory]
	[MemberData( nameof( DiagnosticCases ) )]
	public async Task InnerDelimiterFailuresRetainTheirOwnUtf16Offsets( bool extended, Locale locale, bool equivalence ) {
		var delimiter = equivalence ? "=" : "."; var other = equivalence ? "." : "=";
		var token = CollatingNameCases.Term( 97, equivalence );
		(string Body, Code Code, int Offset)[] errors = [
			("[", Code.UnterminatedBracketExpression, 0),
			(String.Concat( "[[", delimiter ), Code.UnterminatedBracketExpression, 1),
			(String.Concat( "[", token[..^1] ), Code.UnterminatedBracketExpression, 1),
			(String.Concat( "[", token ), Code.UnterminatedBracketExpression, 0),
			(String.Concat( "[[", delimiter, "a", other, "]]" ), Code.UnterminatedBracketExpression, 1),
			(String.Concat( "[[", delimiter, delimiter, "]]" ), Code.UnsupportedCollatingElement, 1),
			(String.Concat( "[[", delimiter, "ab", delimiter, "]]" ), Code.UnsupportedCollatingElement, 1),
			(String.Concat( "[[", delimiter, "e\u0301", delimiter, "]]" ), Code.UnsupportedCollatingElement, 1),
			(String.Concat( "[[", delimiter, "😀a", delimiter, "]]" ), Code.UnsupportedCollatingElement, 1)
		];
		foreach ( var item in errors ) { await Reject( extended, locale, CollatingNameCases.Wrap( item.Body, extended, "😀" ), item.Code, ( extended ? 4 : 5 ) + item.Offset ); }
		if ( equivalence ) {
			await Reject( extended, locale, CollatingNameCases.Wrap( String.Concat( "[", token, "-z]" ), extended, "😀" ), Code.InvalidRange, ( extended ? 4 : 5 ) + 6 );
			await Reject( extended, locale, CollatingNameCases.Wrap( String.Concat( "[a-", token, "]" ), extended, "😀" ), Code.InvalidRange, ( extended ? 4 : 5 ) + 8 );
		}
	}

	[Theory]
	[MemberData( nameof( RangeCases ) )]
	public async Task CollatingRangeEndpointsUseOriginalScalarOrder( bool extended, Locale locale ) {
		(int Start, int End)[] pairs = [(1, 127), (93, 91), (45, 93), (90, 97), (97, 90), (233, 255), (181, 255), (0x1f600, 0xf00ff), (0xf00ff, 0x1f600), (0x1f600, 0x1f600)];
		foreach ( var pair in pairs ) {
			foreach ( var folded in Bits() ) {
				foreach ( var negated in Bits() ) {
					foreach ( var suppress in Bits() ) {
						var body = String.Concat( negated ? "[^" : "[", CollatingNameCases.Term( pair.Start, false ), "-", CollatingNameCases.Term( pair.End, false ), "]" );
						var pattern = CollatingNameCases.Wrap( body, extended, "😀", "!" );
						if ( pair.Start > pair.End ) { await Reject( extended, locale, pattern, Code.InvalidRange, extended ? 4 : 5, folded ); continue; }
						var expression = await Compile( extended, locale, pattern, folded, false, suppress );
						foreach ( var value in CollatingNameCases.Scalars ) {
							var member = BracketDomainCases.Counterparts( value, folded, locale == Locale.CUtf8 ).Any( other => pair.Start <= other && other <= pair.End );
							var rune = new Rune( value ); var text = String.Concat( "😀", rune.ToString(), "!" );
							await AssertText( expression, text, member == negated ? [] : CollatingNameCases.Spans( rune.Utf16SequenceLength, suppress, 2, 1 ) );
							await AssertBytes( expression, Encoding.UTF8.GetBytes( text ), new(), member == negated ? [] : CollatingNameCases.Spans( rune.Utf8SequenceLength, suppress, 4, 1 ) );
						}
					}
				}
			}
		}
	}

	[Theory]
	[MemberData( nameof( OpaqueCases ) )]
	public async Task NamedScalarsKeepOpaqueBytesAndReplacementUnitsDistinct( bool extended, Locale locale, InvalidEncodingPolicy policy ) {
		foreach ( var name in new[] { 255, 0xfffd, 0xf00ff } ) {
			foreach ( var equivalence in Bits() ) {
				foreach ( var negated in Bits() ) {
					foreach ( var folded in Bits() ) {
						foreach ( var suppress in Bits() ) {
							var expression = await Compile( extended, locale, CollatingNameCases.Pattern( name, equivalence, negated, extended, "x", "y" ), folded, false, suppress );
							var input = Slice( new byte[] { 120, 255, 121 } );
							await AssertBytes( expression, input, Raw, CollatingNameCases.Expected( name, 255, negated, folded, suppress, locale == Locale.CUtf8, prefix: 1, suffix: 1 ) );
							await AssertBytes( expression, input, new() { InvalidEncodingPolicy = policy }, CollatingNameCases.Expected( name, policy == InvalidEncodingPolicy.PreserveBytes ? -1 : 0xfffd, negated, folded, suppress, locale == Locale.CUtf8, prefix: 1, suffix: 1 ) );
							await AssertBytes( expression, Encoding.UTF8.GetBytes( "x\U000f00ffy" ), new(), CollatingNameCases.Expected( name, 0xf00ff, negated, folded, suppress, locale == Locale.CUtf8, width: 4, prefix: 1, suffix: 1 ) );
						}
					}
				}
			}
		}
	}

	private static async Task<ICompiledRegularExpression> Compile( bool extended, Locale locale, string pattern, bool folded, bool newline, bool suppress ) {
		var options = new PosixRegularExpressionOptions { Locale = locale, IgnoreCase = folded, NewLineSensitive = newline, SuppressCaptures = suppress };
		var provider = Provider( extended ); var results = new[] { provider.Compile( pattern, options ), await provider.CompileAsync( pattern, options ) };
		foreach ( var result in results ) { Assert.True( result.IsSuccess, result.Diagnostic?.Message ); Assert.Equal( 1, result.Expression!.CaptureCount ); }
		return results[0].Expression!;
	}
	private static async Task Reject( bool extended, Locale locale, string pattern, Code code, int index, bool folded = false ) {
		var provider = Provider( extended ); var options = new PosixRegularExpressionOptions { Locale = locale, IgnoreCase = folded };
		foreach ( var result in new[] { provider.Compile( pattern, options ), await provider.CompileAsync( pattern, options ) } ) { Assert.False( result.IsSuccess ); Assert.Null( result.Expression ); Assert.Equal( code, result.Diagnostic?.Code ); Assert.Equal( index, result.Diagnostic?.PatternIndex ); }
	}
	private static ReadOnlyMemory<byte> Slice( byte[] input ) { byte[] buffer = [93, ..input, 93]; return buffer.AsMemory( 1, input.Length ); }
	private static async Task AssertText( ICompiledRegularExpression expression, string input, int[][] expected ) {
		var prepared = Assert.IsAssignableFrom<IPreparedCompiledRegularExpression>( expression );
		foreach ( var result in new[] { expression.Match( input ), await expression.MatchAsync( input ), prepared.MatchPrepared( PreparedRegexInput.Prepare( input ), new RegularExpressionMatchOptions() ) } ) {
			AssertSpans( expected, TextSpans( result ) ); if ( result.Match is not { } match ) { continue; }
			Assert.Equal( input, match.Value ); foreach ( var capture in match.Captures ) { Assert.True( capture.Success ); Assert.Equal( input.Substring( capture.Index, capture.Length ), capture.Value ); }
		}
	}
	private static async Task AssertBytes( ICompiledRegularExpression expression, ReadOnlyMemory<byte> input, RegularExpressionInputOptions decoding, int[][] expected ) {
		var prepared = RegularExpressionPreparedByteInput.Prepare( input, decoding );
		foreach ( var result in new[] { expression.Match( input, decoding ), await expression.MatchAsync( input, decoding ), expression.Match( prepared ), await expression.MatchAsync( prepared ) } ) {
			var observed = ByteSpans( result ); if ( !PosixAnchorCorpus.SameSpans( expected, observed ) ) { throw new Xunit.Sdk.XunitException( $"Input {Convert.ToHexString( input.Span )}: expected {System.Text.Json.JsonSerializer.Serialize( expected )}, observed {System.Text.Json.JsonSerializer.Serialize( observed )}." ); }
			if ( result.Match is not { } match ) { continue; }
			Assert.Equal( input.ToArray(), match.Value.ToArray() ); foreach ( var capture in match.Captures ) { Assert.True( capture.Success ); Assert.Equal( input.Slice( capture.ByteIndex, capture.ByteLength ).ToArray(), capture.Value.ToArray() ); }
		}
	}
}
