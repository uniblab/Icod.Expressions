using System.Text;
using Icod.CommandFramework.RegularExpressions;
using Icod.CommandFramework.Text;
using Icod.Expressions.Conformance;
using Icod.Expressions.Gnu;
using Icod.Expressions.Posix;
using Xunit;
using static Icod.Expressions.Tests.Conformance.PosixMatchAssertions;

namespace Icod.Expressions.Tests.Conformance;

public sealed class ByteDomainTests {
	private static readonly RegularExpressionInputOptions Raw = new() { DecodingMode = TextDecodingMode.Bytes };
	public static IEnumerable<object[]> GnuCases() => CByteDomainCases.Profiles.SelectMany( profile => CByteDomainCases.Cases( profile ).SelectMany( item => new[] { false, true }.Select( folded => new object[] { profile.Name, item.Id, folded } ) ) );
	public static IEnumerable<object[]> StrictProfiles() => new[] { false, true }.SelectMany( extended => new[] { Locale.C, Locale.CUtf8 }.Select( locale => new object[] { extended, locale } ) );
	public static IEnumerable<object[]> StrictFlags() => StrictProfiles().SelectMany( profile => new[] { false, true }.Select( flag => new object[] { profile[0], profile[1], flag } ) );

	[Fact]
	public void BytePoliciesAccountForEveryCanonicalProfile() {
		Assert.Equal( 13, CByteDomainCases.Profiles.Length );
		foreach ( var profile in CByteDomainCases.Profiles ) {
			var options = CByteDomainCases.Options( profile.Name );
			Assert.Equal( profile.BareGroups, options.BareGroupParentheses );
			Assert.Equal( profile.DotNull, options.DotMatchesNull ); Assert.Equal( profile.DotLf, options.DotMatchesNewline );
			Assert.Equal( profile.References, !options.DisableBackReferences ); Assert.Equal( profile.Intervals, options.RecognizeIntervals );
		}
	}

	[Theory]
	[MemberData( nameof( GnuCases ) )]
	public async Task GnuProfilesQualifyEveryByteWithIndependentCExpectations( string name, string id, bool folded ) {
		var profile = Assert.Single( CByteDomainCases.Profiles, item => item.Name == name );
		var item = Assert.Single( CByteDomainCases.Cases( profile ), item => item.Id == id );
		foreach ( var suppress in new[] { false, true } ) {
			var compiled = GnuRegularExpressionProvider.Default.Compile( item.Pattern( profile ), CByteDomainCases.Options( name ) with { IgnoreCase = folded, SuppressCaptures = suppress } );
			Assert.True( compiled.IsSuccess, compiled.Diagnostic?.Message ); Assert.Equal( 1, compiled.Expression!.CaptureCount );
			for ( var value = 0; value < 256; value++ ) {
				var input = item.Input( (byte)value );
				await AssertBytes( compiled.Expression, input, Raw, item.Expected( profile, (byte)value, folded, suppress ) );
			}
		}
	}

	[Theory]
	[MemberData( nameof( StrictFlags ) )]
	public async Task StrictCapturesKeepOriginalByteAndScalarCoordinates( bool extended, Locale locale, bool lines ) {
		var pattern = extended ? "^x(.)y$" : @"^x\(.\)y$";
		foreach ( var suppress in new[] { false, true } ) {
			var expression = Compile( extended, locale, pattern, new() { NewLineSensitive = lines, SuppressCaptures = suppress } );
			for ( var value = 0; value < 256; value++ ) {
				var text = "x" + (char)value + "y";
				var match = value != 0 && !( lines && value == 10 );
				var expected = !match ? Array.Empty<int[]>() : suppress ? [[0, 3]] : new int[][] { [0, 3], [1, 2] };
				foreach ( var result in new[] { expression.Match( text ), await expression.MatchAsync( text ), ( (IPreparedCompiledRegularExpression)expression ).MatchPrepared( PreparedRegexInput.Prepare( text ), new RegularExpressionMatchOptions() ) } ) {
					AssertSpans( expected, TextSpans( result ) );
					if ( result.Match is not { } found ) { continue; }
					Assert.Equal( text, found.Value );
					foreach ( var capture in found.Captures ) { Assert.Equal( ( (char)value ).ToString(), capture.Value ); }
				}
				await AssertBytes( expression, new byte[] { (byte)'x', (byte)value, (byte)'y' }, Raw, expected );
				var encoded = Encoding.UTF8.GetBytes( text );
				var end = encoded.Length;
				var wide = !match ? Array.Empty<int[]>() : suppress ? [[0, end]] : new int[][] { [0, end], [1, end - 1] };
				await AssertBytes( expression, encoded, new(), wide );
			}
		}
	}

	[Theory]
	[InlineData( Locale.C, false )]
	[InlineData( Locale.C, true )]
	[InlineData( Locale.CUtf8, false )]
	[InlineData( Locale.CUtf8, true )]
	public async Task BreReferencesCompareDecodedUnitsAndRetainCapturedWidths( Locale locale, bool folded ) {
		var expression = Compile( false, locale, @"^\(.\)\1$", new() { IgnoreCase = folded } );
		for ( var value = 0; value < 256; value++ ) {
			foreach ( var other in new[] { value, value ^ 0x20 } ) {
				// Only these Latin-1 ranges have case partners at XOR 0x20.
				// Sharp S and y-diaeresis have other partners; multiplication and division are not letters.
				var latin1Case = value is >= 0xc0 and <= 0xd6 or >= 0xd8 and <= 0xde or >= 0xe0 and <= 0xf6 or >= 0xf8 and <= 0xfe;
				var equal = value == other || folded && ( CByteDomainCases.Letter( (byte)value ) || locale == Locale.CUtf8 && latin1Case );
				var match = value != 0 && equal;
				await AssertBytes( expression, new byte[] { (byte)value, (byte)other }, Raw, match ? [[0, 2], [0, 1]] : [] );
				var input = Encoding.UTF8.GetBytes( new string( [(char)value, (char)other] ) );
				var firstWidth = value < 128 ? 1 : 2;
				await AssertBytes( expression, input, new(), match ? [[0, input.Length], [0, firstWidth]] : [] );
			}
		}
	}

	[Theory]
	[MemberData( nameof( StrictFlags ) )]
	public async Task MalformedByteCapturesKeepPreserveAndReplacementContracts( bool extended, Locale locale, bool replace ) {
		var pattern = extended ? "^(.)(.)$" : @"^\(.\)\1$";
		var expression = Compile( extended, locale, pattern, new() { IgnoreCase = true } );
		var decoding = new RegularExpressionInputOptions { InvalidEncodingPolicy = replace ? InvalidEncodingPolicy.Replace : InvalidEncodingPolicy.PreserveBytes };
		for ( var value = 128; value < 256; value++ ) {
			foreach ( var other in new[] { value, value ^ 0x20 } ) {
				byte[] envelope = [0xc3, 0xa9, (byte)value, (byte)other, 0xff];
				var expected = extended ? new int[][] { [0, 2], [0, 1], [1, 2] } : value == other || replace ? [[0, 2], [0, 1]] : [];
				await AssertBytes( expression, envelope.AsMemory( 2, 2 ), decoding, expected );
			}
		}
	}

	[Theory]
	[MemberData( nameof( StrictProfiles ) )]
	public async Task EveryMalformedFirstByteReportsItsOwnSliceOffset( bool extended, Locale locale ) {
		var expression = Compile( extended, locale, ".", new() );
		var decoding = new RegularExpressionInputOptions { InvalidEncodingPolicy = InvalidEncodingPolicy.Throw };
		for ( var value = 128; value < 256; value++ ) {
			byte[] envelope = [0xff, (byte)'x', (byte)value, 0xfe];
			var input = envelope.AsMemory( 1, 2 );
			Check( Assert.Throws<DecoderFallbackException>( () => expression.Match( input, decoding ) ) );
			Check( await Assert.ThrowsAsync<DecoderFallbackException>( async () => await expression.MatchAsync( input, decoding ) ) );
			Check( Assert.Throws<DecoderFallbackException>( () => RegularExpressionPreparedByteInput.Prepare( input, decoding ) ) );
			void Check( DecoderFallbackException error ) { Assert.Equal( 1, error.Index ); Assert.Equal( new byte[] { (byte)value }, error.BytesUnknown ); }
		}
	}

	private static ICompiledRegularExpression Compile( bool extended, Locale locale, string pattern, PosixRegularExpressionOptions options ) {
		IPosixRegularExpressionProvider provider = extended ? Ere.Provider.Default : Bre.Provider.Default;
		var result = provider.Compile( pattern, options with { Locale = locale } );
		Assert.True( result.IsSuccess, result.Diagnostic?.Message ); return result.Expression!;
	}
	private static async Task AssertBytes( ICompiledRegularExpression expression, ReadOnlyMemory<byte> input, RegularExpressionInputOptions decoding, int[][] expected ) {
		var prepared = RegularExpressionPreparedByteInput.Prepare( input, decoding );
		foreach ( var result in new[] { expression.Match( input, decoding ), await expression.MatchAsync( input, decoding ), expression.Match( prepared ), await expression.MatchAsync( prepared ) } ) {
			AssertSpans( expected, ByteSpans( result ) );
			if ( result.Match is not { } match ) { continue; }
			Assert.Equal( input.Slice( match.ByteIndex, match.ByteLength ).ToArray(), match.Value.ToArray() );
			foreach ( var capture in match.Captures ) {
				Assert.True( capture.Success ); Assert.True( capture.ByteIndex >= match.ByteIndex );
				Assert.InRange( capture.ByteLength, 0, match.ByteIndex + match.ByteLength - capture.ByteIndex );
				Assert.Equal( input.Slice( capture.ByteIndex, capture.ByteLength ).ToArray(), capture.Value.ToArray() );
			}
		}
	}
}
