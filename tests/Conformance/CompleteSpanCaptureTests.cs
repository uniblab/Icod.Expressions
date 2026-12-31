using System.Text;
using Icod.CommandFramework.RegularExpressions;
using Icod.CommandFramework.Text;
using Icod.Expressions.Gnu;
using Icod.Expressions.Gnu.Conformance;
using Icod.Expressions.Posix;
using Xunit;
using static Icod.Expressions.Tests.Conformance.PosixMatchAssertions;

namespace Icod.Expressions.Tests.Conformance;

public sealed class CompleteSpanCaptureTests {
	public static IEnumerable<object[]> CaseIds() => GnuCompleteSpanCases.All.Select( item => new object[] { item.Id } );

	[Theory]
	[MemberData( nameof( CaseIds ) )]
	public async Task StrictBreUsesItsIndependentCaptureSelection( string id ) {
		var item = Assert.Single( GnuCompleteSpanCases.All, item => item.Id == id );
		foreach ( var suppress in new[] { false, true } ) {
			var compiled = Bre.Provider.Default.Compile( item.Pattern, new PosixRegularExpressionOptions { IgnoreCase = item.IgnoreCase, SuppressCaptures = suppress } );
			Assert.True( compiled.IsSuccess, compiled.Diagnostic?.Message );
			await AssertResults( compiled.Expression!, item.Input, suppress ? item.Posix.Take( 1 ).ToArray() : item.Posix, item.Start, item.Start, item.AtStart );
		}
	}

	[Theory]
	[MemberData( nameof( CaseIds ) )]
	public async Task GnuReturnsCompleteSpansWithIndependentParticipation( string id ) {
		var item = Assert.Single( GnuCompleteSpanCases.All, item => item.Id == id );
		foreach ( var suppress in new[] { false, true } ) {
			var options = GnuRegexProfiles.PosixBasic with { IgnoreCase = item.IgnoreCase, SuppressCaptures = suppress };
			var compiled = GnuRegularExpressionProvider.Default.Compile( item.Pattern, options );
			Assert.True( compiled.IsSuccess, compiled.Diagnostic?.Message );
			await AssertResults( compiled.Expression!, item.Input, suppress ? item.Gnu.Take( 1 ).ToArray() : item.Gnu, item.Start, item.Start, item.AtStart );
		}
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public async Task EnclosingSpansUseOriginalUtf16AndUtf8Coordinates( bool gnu ) {
		const string pattern = @"\(\(😀*b*\)\{2,\}\2\)$";
		const string input = "éb😀b😀";
		var compiled = gnu ? GnuRegularExpressionProvider.Default.Compile( pattern, GnuRegexProfiles.PosixBasic ) : Bre.Provider.Default.Compile( pattern );
		Assert.True( compiled.IsSuccess, compiled.Diagnostic?.Message );
		await AssertResults( compiled.Expression!, input, gnu ? [[1, 7], [1, 7], [2, 5]] : [], 1, 2, true,
			gnu ? [[2, 12], [2, 12], [3, 8]] : [] );
	}

	internal static async Task AssertResults( ICompiledRegularExpression expression, string input, int[][] expected, int textStart, int byteStart, bool atStart, int[][]? byteExpected = null ) {
		var textOptions = new RegularExpressionMatchOptions { StartIndex = textStart, RequireMatchAtStart = atStart };
		var prepared = RegularExpressionPreparedStringInput.Prepare( input );
		foreach ( var result in new[] { expression.Match( input, textOptions ), await expression.MatchAsync( input, textOptions ),
			expression.Match( prepared, textOptions ), await expression.MatchAsync( prepared, textOptions ) } ) {
			AssertSpans( expected, TextSpans( result ) );
			if ( result.Match is not { } match ) { continue; }
			Assert.Equal( input.Substring( match.Index, match.Length ), match.Value );
			foreach ( var capture in match.Captures ) {
				if ( !capture.Success ) { Assert.Equal( -1, capture.Index ); Assert.Equal( 0, capture.Length ); Assert.Null( capture.Value ); continue; }
				Assert.InRange( capture.Index, match.Index, match.Index + match.Length );
				Assert.InRange( capture.Length, 0, match.Index + match.Length - capture.Index );
				Assert.Equal( input.Substring( capture.Index, capture.Length ), capture.Value );
			}
		}
		var bytes = Encoding.UTF8.GetBytes( input );
		var byteOptions = new RegularExpressionByteMatchOptions { StartByteOffset = byteStart, RequireMatchAtStart = atStart };
		foreach ( var mode in byteExpected is null ? new[] { TextDecodingMode.Bytes, TextDecodingMode.Utf8 } : new[] { TextDecodingMode.Utf8 } ) {
			var decoding = new RegularExpressionInputOptions { DecodingMode = mode };
			var owned = RegularExpressionPreparedByteInput.Prepare( bytes, decoding );
			foreach ( var result in new[] { expression.Match( bytes, decoding, byteOptions ), await expression.MatchAsync( bytes, decoding, byteOptions ), expression.Match( owned, byteOptions ), await expression.MatchAsync( owned, byteOptions ) } ) {
				AssertSpans( byteExpected ?? expected, ByteSpans( result ) );
				if ( result.Match is not { } match ) { continue; }
				Assert.Equal( bytes.AsMemory( match.ByteIndex, match.ByteLength ).ToArray(), match.Value.ToArray() );
				foreach ( var capture in match.Captures ) {
					if ( !capture.Success ) { Assert.Equal( -1, capture.ByteIndex ); Assert.Equal( 0, capture.ByteLength ); Assert.True( capture.Value.IsEmpty ); continue; }
					Assert.InRange( capture.ByteIndex, match.ByteIndex, match.ByteIndex + match.ByteLength );
					Assert.InRange( capture.ByteLength, 0, match.ByteIndex + match.ByteLength - capture.ByteIndex );
					Assert.Equal( bytes.AsMemory( capture.ByteIndex, capture.ByteLength ).ToArray(), capture.Value.ToArray() );
				}
			}
		}
	}
}
