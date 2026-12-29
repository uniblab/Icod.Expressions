using System.Text;
using Icod.CommandFramework.RegularExpressions;
using Icod.CommandFramework.Text;
using Icod.Expressions.Conformance;
using Icod.Expressions.Gnu;
using Icod.Expressions.Posix;
using Xunit;
using static Icod.Expressions.Tests.Conformance.PosixMatchAssertions;

namespace Icod.Expressions.Tests.Conformance;

public sealed class WordDomainTests {
	private static readonly RegularExpressionInputOptions Raw = new() { DecodingMode = TextDecodingMode.Bytes };
	public static IEnumerable<object[]> Profiles() => CByteDomainCases.Profiles.Select( profile => new object[] { profile.Name } );
	public static IEnumerable<object[]> ByteCases() => CByteDomainCases.Profiles.SelectMany( profile => WordDomainCases.All.SelectMany( item => new[] { false, true }.Select( folded => new object[] { profile.Name, item.Id, folded } ) ) );
	public static IEnumerable<object[]> SearchCases() => CByteDomainCases.Profiles.SelectMany( profile => WordDomainCases.Assertions.Select( token => new object[] { profile.Name, token } ) );
	public static IEnumerable<object[]> StrictCases() => new[] { false, true }.SelectMany( extended => new[] { Locale.C, Locale.CUtf8 }.SelectMany( locale => WordDomainCases.Escapes.Concat( ['q', 'Q'] ).Select( token => new object[] { extended, locale, token } ) ) );
	private static CByteProfile Profile( string name ) => Assert.Single( CByteDomainCases.Profiles, profile => profile.Name == name );
	private static string Group( CByteProfile profile, string pattern ) => profile.BareGroups ? $"({pattern})" : $@"\({pattern}\)";
	private static ICompiledRegularExpression Compile( CByteProfile profile, string pattern, bool folded = false, bool suppress = false, int limit = int.MaxValue ) {
		var result = GnuRegularExpressionProvider.Default.Compile( pattern, CByteDomainCases.Options( profile.Name ) with { IgnoreCase = folded, SuppressCaptures = suppress, MaximumMatchStates = limit } );
		Assert.True( result.IsSuccess, result.Diagnostic?.Message ); return result.Expression!;
	}

	[Fact]
	public void InventorySeparatesEnabledOperatorsFromLiteralProfiles() {
		Assert.Equal( 50, WordDomainCases.All.Length ); Assert.Equal( 50, WordDomainCases.All.Select( item => item.Id ).Distinct().Count() );
		Assert.Equal( 13, CByteDomainCases.Profiles.Length );
		foreach ( var profile in CByteDomainCases.Profiles ) { Assert.Equal( !WordDomainCases.Enabled( profile ), CByteDomainCases.Options( profile.Name ).DisableGnuOperators ); }
	}

	[Theory]
	[MemberData( nameof( ByteCases ) )]
	public async Task OperatorsMatchIndependentTruthTablesForEveryByte( string name, string id, bool folded ) {
		var profile = Profile( name ); var item = Assert.Single( WordDomainCases.All, item => item.Id == id );
		foreach ( var suppress in new[] { false, true } ) {
			var expression = Compile( profile, item.Pattern( profile ), folded, suppress ); Assert.Equal( 1, expression.CaptureCount );
			for ( var value = 0; value < 256; value++ ) { await AssertBytes( expression, item.Input( (byte)value ), Raw, item.Expected( profile, value, folded, suppress ) ); }
		}
	}

	[Theory]
	[MemberData( nameof( Profiles ) )]
	public async Task Utf8ScalarsRetainAsciiWordPolicyAndOriginalCaptures( string name ) {
		var profile = Profile( name );
		foreach ( var item in WordDomainCases.All ) {
			foreach ( var folded in new[] { false, true } ) {
				foreach ( var suppress in new[] { false, true } ) {
					var expression = Compile( profile, item.Pattern( profile ), folded, suppress );
					foreach ( var scalar in WordDomainCases.Scalars ) {
						var text = item.Text( scalar ); var rune = new Rune( scalar );
						var expected = item.Expected( profile, scalar, folded, suppress, rune.Utf16SequenceLength );
						foreach ( var result in new[] { expression.Match( text ), await expression.MatchAsync( text ), ( (IPreparedCompiledRegularExpression)expression ).MatchPrepared( PreparedRegexInput.Prepare( text ), new RegularExpressionMatchOptions() ) } ) {
							AssertSpans( expected, TextSpans( result ) );
							if ( result.Match is not { } match ) { continue; }
							Assert.Equal( text, match.Value ); foreach ( var capture in match.Captures ) { Assert.Equal( rune.ToString(), capture.Value ); }
						}
						await AssertBytes( expression, Encoding.UTF8.GetBytes( text ), new(), item.Expected( profile, scalar, folded, suppress, rune.Utf8SequenceLength ) );
					}
				}
			}
		}
	}

	[Theory]
	[MemberData( nameof( SearchCases ) )]
	public async Task BoundarySearchesKeepFullSubjectContextAndDecodedOffsets( string name, char token ) {
		var profile = Profile( name );
		// The third unit is an opaque FF byte. The fifth is the real U+F00FF scalar.
		int[] units = [233, 97, -1, 98, 0xf00ff, 99, 32, 66, 60, 62, 96, 39, 0, 10];
		int[] offsets = [0, 2, 3, 4, 5, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18];
		byte[] input = [0xc3, 0xa9, 97, 0xff, 98, 0xf3, 0xb0, 0x83, 0xbf, 99, 32, 66, 60, 62, 96, 39, 0, 10];
		foreach ( var policy in new[] { InvalidEncodingPolicy.PreserveBytes, InvalidEncodingPolicy.Replace } ) {
			var decoding = new RegularExpressionInputOptions { InvalidEncodingPolicy = policy };
			var prepared = RegularExpressionPreparedByteInput.Prepare( input, decoding );
			foreach ( var folded in new[] { false, true } ) {
				foreach ( var suppress in new[] { false, true } ) {
					var expression = Compile( profile, Group( profile, String.Concat( "\\", token ) ), folded, suppress );
					foreach ( var flags in new[] { false, true } ) {
						for ( var start = -1; start <= input.Length + 1; start++ ) {
							foreach ( var exact in new[] { false, true } ) {
								var options = new RegularExpressionByteMatchOptions { StartByteOffset = start, RequireMatchAtStart = exact, NotBeginningOfLine = flags, NotEndOfLine = flags };
								foreach ( var result in new[] { expression.Match( input, decoding, options ), await expression.MatchAsync( input, decoding, options ), expression.Match( prepared, options ), await expression.MatchAsync( prepared, options ) } ) {
									if ( !offsets.Contains( start ) ) { Assert.False( result.IsSuccess ); Assert.Equal( RegularExpressionDiagnosticCode.InvalidStartByteOffset, result.Diagnostic!.Code ); continue; }
									int[][] expected = [];
									for ( var position = 0; position < offsets.Length; position++ ) {
										var offset = offsets[position]; if ( offset < start || exact && offset != start ) { continue; }
										var enabled = WordDomainCases.Enabled( profile );
										var matches = enabled ? WordDomainCases.Assertion( token, position > 0 && WordDomainCases.Word( units[position - 1] ), position < units.Length && WordDomainCases.Word( units[position] ), position == 0, position == units.Length )
											: position < units.Length && WordDomainCases.Literal( units[position], token, folded );
										if ( !matches ) { continue; }
										var end = enabled ? offset : offsets[position + 1]; expected = suppress ? [[offset, end]] : [[offset, end], [offset, end]]; break;
									}
									AssertByteResult( result, input, expected );
								}
							}
						}
					}
				}
			}
		}
	}

	[Theory]
	[MemberData( nameof( StrictCases ) )]
	public async Task StrictGrammarsKeepGnuEscapesOutsideTheirLanguage( bool extended, Locale locale, char token ) {
		IPosixRegularExpressionProvider provider = extended ? Ere.Provider.Default : Bre.Provider.Default;
		var options = new PosixRegularExpressionOptions { Locale = locale };
		var pattern = String.Concat( "😀\\", token );
		foreach ( var result in new[] { provider.Compile( pattern, options ), await provider.CompileAsync( pattern, options ) } ) {
			Assert.False( result.IsSuccess ); Assert.Equal( RegularExpressionDiagnosticCode.UnsupportedSyntax, result.Diagnostic!.Code ); Assert.Equal( 2, result.Diagnostic.PatternIndex );
		}
		var literal = String.Concat( "😀", token ); var expression = provider.Compile( literal, options ).Expression!;
		AssertSpans( [[0, literal.Length]], TextSpans( expression.Match( literal ) ) );
		var bytes = Encoding.UTF8.GetBytes( literal ); await AssertBytes( expression, bytes, new(), [[0, bytes.Length]] );
	}

	[Theory]
	[MemberData( nameof( Profiles ) )]
	public async Task BoundaryCapturesRespectWorkLimitsCancellationAndReuse( string name ) {
		var profile = Profile( name ); var pattern = Group( profile, @"\b" );
		var input = WordDomainCases.Enabled( profile ) ? "a" : "b";
		var limited = Compile( profile, pattern, limit: 1 ); Assert.Equal( RegularExpressionDiagnosticCode.MatchResourceLimitExceeded, limited.Match( input ).Diagnostic?.Code );
		var expression = Compile( profile, pattern ); using var cancelled = new CancellationTokenSource(); cancelled.Cancel();
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => await expression.MatchAsync( input, cancellationToken: cancelled.Token ) );
		await Task.WhenAll( Enumerable.Range( 0, 8 ).Select( index => Task.Run( async () => {
			var success = index % 2 == 0; var result = await expression.MatchAsync( success ? input : " " );
			AssertSpans( !success ? [] : WordDomainCases.Enabled( profile ) ? [[0, 0], [0, 0]] : [[0, 1], [0, 1]], TextSpans( result ) );
		} ) ) );
	}

	private static async Task AssertBytes( ICompiledRegularExpression expression, ReadOnlyMemory<byte> input, RegularExpressionInputOptions decoding, int[][] expected ) {
		var prepared = RegularExpressionPreparedByteInput.Prepare( input, decoding );
		foreach ( var result in new[] { expression.Match( input, decoding ), await expression.MatchAsync( input, decoding ), expression.Match( prepared ), await expression.MatchAsync( prepared ) } ) { AssertByteResult( result, input, expected ); }
	}
	private static void AssertByteResult( RegularExpressionByteMatchResult result, ReadOnlyMemory<byte> input, int[][] expected ) {
		var observed = ByteSpans( result );
		if ( !PosixAnchorCorpus.SameSpans( expected, observed ) ) { throw new Xunit.Sdk.XunitException( $"Input {Convert.ToHexString( input.Span )}: expected {System.Text.Json.JsonSerializer.Serialize( expected )}, observed {System.Text.Json.JsonSerializer.Serialize( observed )}." ); }
		if ( result.Match is not { } match ) { return; }
		Assert.Equal( input.Slice( match.ByteIndex, match.ByteLength ).ToArray(), match.Value.ToArray() );
		foreach ( var capture in match.Captures ) { Assert.True( capture.Success ); Assert.Equal( input.Slice( capture.ByteIndex, capture.ByteLength ).ToArray(), capture.Value.ToArray() ); }
	}
}
