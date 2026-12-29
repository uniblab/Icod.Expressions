using System.Text;
using Icod.CommandFramework.RegularExpressions;
using Icod.CommandFramework.Text;
using Icod.Expressions.Conformance;
using Icod.Expressions.Gnu;
using Icod.Expressions.Posix;
using Xunit;
using static Icod.Expressions.Tests.Conformance.PosixMatchAssertions;

namespace Icod.Expressions.Tests.Conformance;

public sealed class BracketDomainTests {
	private static readonly RegularExpressionInputOptions Raw = new() { DecodingMode = TextDecodingMode.Bytes };
	public static IEnumerable<object[]> GnuCases() => CByteDomainCases.Profiles.SelectMany( profile => BracketDomainCases.All.SelectMany( item => new[] { false, true }.Select( folded => new object[] { profile.Name, item.Id, folded } ) ) );
	public static IEnumerable<object[]> StrictCases() => new[] { false, true }.SelectMany( extended => new[] { Locale.C, Locale.CUtf8 }.SelectMany( locale => BracketDomainCases.All.Select( item => new object[] { extended, locale, item.Id } ) ) );
	public static IEnumerable<object[]> RawCases() => new[] { false, true }.SelectMany( extended => new[] { Locale.C, Locale.CUtf8 }.SelectMany( locale => new[] { false, true }.Select( folded => new object[] { extended, locale, folded } ) ) );
	public static IEnumerable<object[]> MalformedCases() => new[] { false, true }.SelectMany( extended => new[] { Locale.C, Locale.CUtf8 }.SelectMany( locale => new[] { InvalidEncodingPolicy.PreserveBytes, InvalidEncodingPolicy.Replace }.Select( policy => new object[] { extended, locale, policy } ) ) );
	private static BracketDomainCase Case( string id ) => Assert.Single( BracketDomainCases.All, item => item.Id == id );
	private static IPosixRegularExpressionProvider Provider( bool extended ) => extended ? Ere.Provider.Default : Bre.Provider.Default;

	[Fact]
	public void InventorySeparatesProfileQuotingAndFoldedRangePolicies() {
		Assert.Equal( 62, BracketDomainCases.All.Length ); Assert.Equal( 62, BracketDomainCases.All.Select( item => item.Id ).Distinct().Count() );
		Assert.Equal( 58, BracketDomainCases.Scalars.Length );
		foreach ( var profile in CByteDomainCases.Profiles ) {
			Assert.Equal( BracketDomainCases.Quoted( profile.Name ), CByteDomainCases.Options( profile.Name ).BackslashEscapeInBrackets );
			Assert.Equal( profile.Name == "Emacs", CByteDomainCases.Options( profile.Name ).AllowEmptyRanges );
		}
		Assert.Equal( 192, CByteDomainCases.Profiles.Sum( profile => BracketDomainCases.All.Sum( item => new[] { false, true }.Count( folded => item.Error( BracketDomainCases.Quoted( profile.Name ), folded, false, profile.Name == "Emacs" ) is not null ) * 2 ) ) );
	}

	[Theory]
	[MemberData( nameof( GnuCases ) )]
	public async Task CanonicalProfilesMatchIndependentBracketSetsForEveryByte( string name, string id, bool folded ) {
		var profile = Assert.Single( CByteDomainCases.Profiles, profile => profile.Name == name ); var item = Case( id ); var quoted = BracketDomainCases.Quoted( name );
		foreach ( var suppress in new[] { false, true } ) {
			var result = GnuRegularExpressionProvider.Default.Compile( item.Pattern( profile.BareGroups ), CByteDomainCases.Options( name ) with { IgnoreCase = folded, SuppressCaptures = suppress } );
			var error = item.Error( quoted, folded, false, name == "Emacs" );
			if ( error is not null ) { AssertFailure( result, error.Value, profile.BareGroups ? 2 : 3 ); continue; }
			Assert.True( result.IsSuccess, result.Diagnostic?.Message ); Assert.Equal( 1, result.Expression!.CaptureCount );
			for ( var value = 0; value < 256; value++ ) { await AssertBytes( result.Expression, item.Input( (byte)value, quoted ), Raw, item.Expected( value, quoted, folded, suppress ) ); }
		}
	}

	[Theory]
	[MemberData( nameof( StrictCases ) )]
	public async Task StrictBracketsKeepTheirLocaleAndSourceValueContracts( bool extended, Locale locale, string id ) {
		var item = Case( id ); const string prefix = "😀"; const string suffix = "é";
		foreach ( var folded in new[] { false, true } ) {
			foreach ( var newline in new[] { false, true } ) {
				foreach ( var suppress in new[] { false, true } ) {
					var expression = await CompileStrict( item, extended, locale, folded, newline, suppress, prefix, suffix );
					if ( expression is null ) { continue; }
					foreach ( var scalar in BracketDomainCases.Scalars ) {
						var rune = new Rune( scalar ); var text = prefix + item.Text( scalar, false ) + suffix;
						await AssertText( expression, text, item.Expected( scalar, false, folded, suppress, true, locale == Locale.CUtf8, newline, rune.Utf16SequenceLength, 2, 1 ) );
						await AssertBytes( expression, Slice( Encoding.UTF8.GetBytes( text ) ), new(), item.Expected( scalar, false, folded, suppress, true, locale == Locale.CUtf8, newline, rune.Utf8SequenceLength, 4, 2 ) );
					}
				}
			}
		}
	}

	[Theory]
	[MemberData( nameof( RawCases ) )]
	public async Task StrictRawByteBracketsFollowOriginalRangeAndCaseRules( bool extended, Locale locale, bool folded ) {
		foreach ( var item in BracketDomainCases.All ) {
			foreach ( var newline in new[] { false, true } ) {
				foreach ( var suppress in new[] { false, true } ) {
					var expression = await CompileStrict( item, extended, locale, folded, newline, suppress, "x", "y" );
					if ( expression is null ) { continue; }
					for ( var value = 0; value < 256; value++ ) {
						byte[] input = [120, ..item.Input( (byte)value, false ), 121];
						await AssertBytes( expression, Slice( input ), Raw, item.Expected( value, false, folded, suppress, true, locale == Locale.CUtf8, newline, prefix: 1, suffix: 1 ) );
					}
				}
			}
		}
	}

	[Theory]
	[MemberData( nameof( MalformedCases ) )]
	public async Task MalformedUtf8BracketsRetainDecodedMembershipAndOriginalBytes( bool extended, Locale locale, InvalidEncodingPolicy policy ) {
		foreach ( var item in BracketDomainCases.All ) {
			foreach ( var folded in new[] { false, true } ) {
				foreach ( var suppress in new[] { false, true } ) {
					var expression = await CompileStrict( item, extended, locale, folded, false, suppress, "x", "y" );
					if ( expression is null ) { continue; }
					byte[] input = [120, ..item.Input( 255, false ), 121];
					await AssertBytes( expression, Slice( input ), new() { InvalidEncodingPolicy = policy }, item.Expected( policy == InvalidEncodingPolicy.PreserveBytes ? -1 : 0xfffd, false, folded, suppress, true, locale == Locale.CUtf8, prefix: 1, suffix: 1 ) );
				}
			}
		}
	}

	private static async Task<ICompiledRegularExpression?> CompileStrict( BracketDomainCase item, bool extended, Locale locale, bool folded, bool newline, bool suppress, string prefix, string suffix ) {
		var provider = Provider( extended ); var pattern = item.Pattern( extended, prefix, suffix ); var options = new PosixRegularExpressionOptions { Locale = locale, IgnoreCase = folded, NewLineSensitive = newline, SuppressCaptures = suppress };
		var results = new[] { provider.Compile( pattern, options ), await provider.CompileAsync( pattern, options ) };
		var error = item.Error( false, folded, true );
		foreach ( var result in results ) {
			if ( error is not null ) { AssertFailure( result, error.Value, prefix.Length + ( extended ? 2 : 3 ) ); }
			else { Assert.True( result.IsSuccess, result.Diagnostic?.Message ); Assert.Equal( 1, result.Expression!.CaptureCount ); }
		}
		return error is null ? results[0].Expression : null;
	}
	private static void AssertFailure( RegularExpressionCompileResult result, RegularExpressionDiagnosticCode code, int index ) {
		Assert.False( result.IsSuccess ); Assert.Null( result.Expression ); Assert.Equal( code, result.Diagnostic?.Code ); Assert.Equal( index, result.Diagnostic?.PatternIndex );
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
			var observed = ByteSpans( result );
			if ( !PosixAnchorCorpus.SameSpans( expected, observed ) ) { throw new Xunit.Sdk.XunitException( $"Input {Convert.ToHexString( input.Span )}: expected {System.Text.Json.JsonSerializer.Serialize( expected )}, observed {System.Text.Json.JsonSerializer.Serialize( observed )}." ); }
			if ( result.Match is not { } match ) { continue; }
			Assert.Equal( input.ToArray(), match.Value.ToArray() );
			foreach ( var capture in match.Captures ) { Assert.True( capture.Success ); Assert.Equal( input.Slice( capture.ByteIndex, capture.ByteLength ).ToArray(), capture.Value.ToArray() ); }
		}
	}
}
