using System.Text;
using Icod.CommandFramework.RegularExpressions;
using Icod.CommandFramework.Text;
using Icod.Expressions.Conformance;
using Icod.Expressions.Gnu;
using Icod.Expressions.Posix;
using Xunit;
using static Icod.Expressions.Tests.Conformance.PosixMatchAssertions;

namespace Icod.Expressions.Tests.Conformance;

public sealed class AnchorSearchTests {
	private static readonly RegularExpressionInputOptions Raw = new() { DecodingMode = TextDecodingMode.Bytes };
	public static IEnumerable<object[]> GnuCases() => CByteDomainCases.Profiles.SelectMany( profile => AnchorSearchCases.All.SelectMany( item => new[] { false, true }.Select( newline => new object[] { profile.Name, item.Id, newline } ) ) );
	public static IEnumerable<object[]> StrictCases() => new[] { false, true }.SelectMany( extended => new[] { Locale.C, Locale.CUtf8 }.SelectMany( locale => AnchorSearchCases.All.SelectMany( item => new[] { false, true }.Select( newline => new object[] { extended, locale, item.Id, newline } ) ) ) );
	public static IEnumerable<object[]> CustomCases() => CByteDomainCases.Profiles.SelectMany( profile => new[] { 0, 0x1f600 }.Select( separator => new object[] { profile.Name, separator } ) );
	private static AnchorSearchCase Case( string id ) => Assert.Single( AnchorSearchCases.All, item => item.Id == id );
	private static CByteProfile Profile( string name ) => Assert.Single( CByteDomainCases.Profiles, profile => profile.Name == name );

	[Fact]
	public void InventoryIncludesEmptySubjectsLinesAndNonAsciiBytes() {
		Assert.Equal( 13, AnchorSearchCases.All.Length ); Assert.Equal( 13, AnchorSearchCases.All.Select( item => item.Id ).Distinct().Count() );
		Assert.Equal( 14, AnchorSearchCases.Subjects.Length ); Assert.Equal( 56, AnchorSearchCases.Subjects.Sum( input => input.Length + 1 ) );
		Assert.Empty( AnchorSearchCases.Subjects[0] ); Assert.Contains( AnchorSearchCases.Subjects, input => input.Contains( (byte)0 ) );
		Assert.Contains( AnchorSearchCases.Subjects, input => input.Contains( (byte)255 ) );
	}

	[Theory]
	[MemberData( nameof( GnuCases ) )]
	public async Task CanonicalProfilesKeepAnchorContextAtEveryRawByteStart( string name, string id, bool newline ) {
		var profile = Profile( name ); var item = Case( id );
		foreach ( var folded in new[] { false, true } ) {
			foreach ( var suppress in new[] { false, true } ) {
				var result = GnuRegularExpressionProvider.Default.Compile( item.Pattern( profile.BareGroups ), CByteDomainCases.Options( name ) with { NewlineAnchors = newline, IgnoreCase = folded, SuppressCaptures = suppress } );
				Assert.True( result.IsSuccess, result.Diagnostic?.Message ); Assert.Equal( 1, result.Expression!.CaptureCount );
				foreach ( var input in AnchorSearchCases.Subjects ) {
					var units = input.Select( value => (int)value ).ToArray();
					await AssertBytes( result.Expression, Slice( input ), Raw, Enumerable.Range( 0, input.Length + 1 ).ToArray(),
						( start, exact, flags ) => item.Expected( units, start, exact, flags, newline, folded, suppress, profile.DotNull, profile.DotLf ) );
				}
			}
		}
	}

	[Theory]
	[MemberData( nameof( StrictCases ) )]
	public async Task StrictGrammarsKeepLineContextAndOriginalSourceCoordinates( bool extended, Locale locale, string id, bool newline ) {
		var item = Case( id ); IPosixRegularExpressionProvider provider = extended ? Ere.Provider.Default : Bre.Provider.Default;
		const string text = "😀\na\né\n\U000f00ff\nA\0\nb\r\n";
		int[] units = [0x1f600, 10, 97, 10, 233, 10, 0xf00ff, 10, 65, 0, 10, 98, 13, 10];
		int[] textOffsets = [0, 2, 3, 4, 5, 6, 7, 9, 10, 11, 12, 13, 14, 15, 16];
		int[] byteOffsets = [0, 4, 5, 6, 7, 9, 10, 14, 15, 16, 17, 18, 19, 20, 21];
		byte[] malformed = [255, 10, 97, 10, 0xf3, 0xb0, 0x83, 0xbf, 10, 254];
		int[] malformedUnits = [-1, 10, 97, 10, 0xf00ff, 10, -2];
		int[] malformedOffsets = [0, 1, 2, 3, 4, 8, 9, 10];
		foreach ( var folded in new[] { false, true } ) {
			foreach ( var suppress in new[] { false, true } ) {
				var result = provider.Compile( item.Pattern( extended ), new() { Locale = locale, NewLineSensitive = newline, IgnoreCase = folded, SuppressCaptures = suppress } );
				Assert.True( result.IsSuccess, result.Diagnostic?.Message ); Assert.Equal( 1, result.Expression!.CaptureCount );
				int[][] Expected( int[] subject, int start, bool exact, int flags ) => item.Expected( subject, start, exact, flags, newline, folded, suppress, false, !newline, !newline );
				await AssertText( result.Expression, text, textOffsets, ( start, exact, flags ) => Expected( units, start, exact, flags ) );
				await AssertBytes( result.Expression, Slice( Encoding.UTF8.GetBytes( text ) ), new(), byteOffsets, ( start, exact, flags ) => Expected( units, start, exact, flags ) );
				foreach ( var input in AnchorSearchCases.Subjects ) {
					var rawUnits = input.Select( value => (int)value ).ToArray();
					await AssertBytes( result.Expression, Slice( input ), Raw, Enumerable.Range( 0, input.Length + 1 ).ToArray(), ( start, exact, flags ) => Expected( rawUnits, start, exact, flags ) );
				}
				foreach ( var policy in new[] { InvalidEncodingPolicy.PreserveBytes, InvalidEncodingPolicy.Replace } ) {
					await AssertBytes( result.Expression, Slice( malformed ), new() { InvalidEncodingPolicy = policy }, malformedOffsets, ( start, exact, flags ) => Expected( malformedUnits, start, exact, flags ) );
				}
			}
		}
	}

	[Theory]
	[MemberData( nameof( CustomCases ) )]
	public async Task CustomSeparatorsKeepTheirScalarAndNulPolicies( string name, int separator ) {
		var profile = Profile( name );
		int[] units = [120, separator, 97, separator, 0, 10, 65, separator, 98, 94, 36];
		var runes = units.Select( value => new Rune( value ) ).ToArray();
		var text = String.Concat( runes.Select( rune => rune.ToString() ) );
		var textOffsets = Boundaries( runes.Select( rune => rune.Utf16SequenceLength ) );
		var byteOffsets = Boundaries( runes.Select( rune => rune.Utf8SequenceLength ) );
		foreach ( var item in AnchorSearchCases.All ) {
			foreach ( var newline in new[] { false, true } ) {
				foreach ( var folded in new[] { false, true } ) {
					foreach ( var suppress in new[] { false, true } ) {
						var result = GnuRegularExpressionProvider.Default.Compile( item.Pattern( profile.BareGroups ), CByteDomainCases.Options( name ) with { NewlineAnchors = newline, IgnoreCase = folded, SuppressCaptures = suppress, LineSeparator = new Rune( separator ) } );
						Assert.True( result.IsSuccess, result.Diagnostic?.Message ); Assert.Equal( 1, result.Expression!.CaptureCount );
						int[][] Expected( int start, bool exact, int flags ) => item.Expected( units, start, exact, flags, newline, folded, suppress, profile.DotNull, profile.DotLf, separator: separator );
						await AssertText( result.Expression, text, textOffsets, Expected );
						await AssertBytes( result.Expression, Slice( Encoding.UTF8.GetBytes( text ) ), new(), byteOffsets, Expected );
					}
				}
			}
		}
	}

	private static int[] Boundaries( IEnumerable<int> widths ) {
		var offsets = new List<int> { 0 }; foreach ( var width in widths ) { offsets.Add( offsets[^1] + width ); } return offsets.ToArray();
	}
	private static ReadOnlyMemory<byte> Slice( byte[] input ) {
		byte[] buffer = [10, ..input, 10]; return buffer.AsMemory( 1, input.Length );
	}
	private static async Task AssertText( ICompiledRegularExpression expression, string input, int[] offsets, Func<int, bool, int, int[][]> expected ) {
		var prepared = PreparedRegexInput.Prepare( input ); var matcher = Assert.IsAssignableFrom<IPreparedCompiledRegularExpression>( expression );
		for ( var flags = 0; flags < 4; flags++ ) {
			for ( var start = -1; start <= input.Length + 1; start++ ) {
				foreach ( var exact in new[] { false, true } ) {
					var options = new RegularExpressionMatchOptions { StartIndex = start, RequireMatchAtStart = exact, NotBeginningOfLine = ( flags & 1 ) != 0, NotEndOfLine = ( flags & 2 ) != 0 };
					var position = Array.IndexOf( offsets, start );
					foreach ( var result in new[] { expression.Match( input, options ), await expression.MatchAsync( input, options ), matcher.MatchPrepared( prepared, options ) } ) {
						if ( position < 0 ) { Assert.False( result.IsSuccess ); Assert.Equal( RegularExpressionDiagnosticCode.InvalidStartIndex, result.Diagnostic?.Code ); continue; }
						AssertSpans( AnchorSearchCases.Project( expected( position, exact, flags ), offsets ), TextSpans( result ) );
						if ( result.Match is not { } match ) { continue; }
						Assert.Equal( input.Substring( match.Index, match.Length ), match.Value );
						foreach ( var capture in match.Captures ) { Assert.True( capture.Success ); Assert.Equal( input.Substring( capture.Index, capture.Length ), capture.Value ); }
					}
				}
			}
		}
	}
	private static async Task AssertBytes( ICompiledRegularExpression expression, ReadOnlyMemory<byte> input, RegularExpressionInputOptions decoding, int[] offsets, Func<int, bool, int, int[][]> expected ) {
		var prepared = RegularExpressionPreparedByteInput.Prepare( input, decoding );
		for ( var flags = 0; flags < 4; flags++ ) {
			for ( var start = -1; start <= input.Length + 1; start++ ) {
				foreach ( var exact in new[] { false, true } ) {
					var options = new RegularExpressionByteMatchOptions { StartByteOffset = start, RequireMatchAtStart = exact, NotBeginningOfLine = ( flags & 1 ) != 0, NotEndOfLine = ( flags & 2 ) != 0 };
					var position = Array.IndexOf( offsets, start );
					var spans = position < 0 ? [] : AnchorSearchCases.Project( expected( position, exact, flags ), offsets );
					foreach ( var result in new[] { expression.Match( input, decoding, options ), await expression.MatchAsync( input, decoding, options ), expression.Match( prepared, options ), await expression.MatchAsync( prepared, options ) } ) {
						if ( position < 0 ) { Assert.False( result.IsSuccess ); Assert.Equal( RegularExpressionDiagnosticCode.InvalidStartByteOffset, result.Diagnostic?.Code ); continue; }
						var observed = ByteSpans( result );
						if ( !PosixAnchorCorpus.SameSpans( spans, observed ) ) { throw new Xunit.Sdk.XunitException( $"Input {Convert.ToHexString( input.Span )}, flags={flags}, start={start}, exact={exact}: expected {System.Text.Json.JsonSerializer.Serialize( spans )}, observed {System.Text.Json.JsonSerializer.Serialize( observed )}." ); }
						if ( result.Match is not { } match ) { continue; }
						Assert.Equal( input.Slice( match.ByteIndex, match.ByteLength ).ToArray(), match.Value.ToArray() );
						foreach ( var capture in match.Captures ) { Assert.True( capture.Success ); Assert.Equal( input.Slice( capture.ByteIndex, capture.ByteLength ).ToArray(), capture.Value.ToArray() ); }
					}
				}
			}
		}
	}
}
