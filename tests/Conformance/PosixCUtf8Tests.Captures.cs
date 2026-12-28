using System.Text;
using Icod.CommandFramework.RegularExpressions;
using Icod.Expressions.Conformance;
using Xunit;
using static Icod.Expressions.Tests.Conformance.PosixMatchAssertions;

namespace Icod.Expressions.Tests.Conformance;

public sealed partial class PosixCUtf8Tests {
	private static readonly UTF8Encoding StrictUtf8 = new( false, true );

	public static IEnumerable<object[]> CaptureCases() =>
		PosixCUtf8CaptureCorpus.Cases.Select( item => new object[] { item.Id } );

	[Theory]
	[MemberData( nameof( CaptureCases ) )]
	public async Task NumberedCapturesKeepOriginalSpansAndValues( string id ) {
		var item = Assert.Single( PosixCUtf8CaptureCorpus.Cases, row => row.Id == id );
		Assert.Contains( item.Dialect, new[] { "BRE", "ERE" } );
		var provider = Provider( item.Dialect == "ERE" );
		var options = Utf8 with { IgnoreCase = item.IgnoreCase };
		var compiled = await provider.CompileAsync( item.Pattern, options );
		Assert.True( compiled.IsSuccess, compiled.Diagnostic?.Message );
		var expression = compiled.Expression!;
		var bytes = StrictUtf8.GetBytes( item.Input );
		var expected = item.ManagedBytes;
		PosixAnchorCorpus.ValidateSpans( expected, bytes.Length );
		PosixAnchorCorpus.ValidateSpans( item.GlibcBytes, bytes.Length );
		Assert.Equal( PosixAnchorCorpus.SameSpans( expected, item.GlibcBytes ), item.Difference == CaptureDifference.None );

		// A prefix ending inside a scalar throws, so an invalid fixture cannot become a UTF-16 offset.
		var textSpans = expected.Select( span => span[0] < 0 ? span : new[] {
			StrictUtf8.GetCharCount( bytes, 0, span[0] ), StrictUtf8.GetCharCount( bytes, 0, span[1] )
		} ).ToArray();
		AssertTextCaptures( item.Input, textSpans, expression.Match( item.Input ) );
		AssertTextCaptures( item.Input, textSpans, await expression.MatchAsync( item.Input ) );
		var prepared = Assert.IsAssignableFrom<IPreparedCompiledRegularExpression>( expression );
		AssertTextCaptures( item.Input, textSpans, prepared.MatchPrepared(
			PreparedRegexInput.Prepare( item.Input ), new RegularExpressionMatchOptions() ) );

		var owned = RegularExpressionPreparedByteInput.Prepare( bytes );
		AssertByteCaptures( bytes, expected, expression.Match( bytes ) );
		AssertByteCaptures( bytes, expected, await expression.MatchAsync( bytes ) );
		AssertByteCaptures( bytes, expected, expression.Match( owned ) );
		AssertByteCaptures( bytes, expected, await expression.MatchAsync( owned ) );

		// BRE backreferences still need their registers when the caller skips numbered results.
		var suppressed = provider.Compile( item.Pattern, options with { SuppressCaptures = true } ).Expression!;
		AssertTextCaptures( item.Input, textSpans.Take( 1 ).ToArray(), suppressed.Match( item.Input ) );
		AssertByteCaptures( bytes, expected.Take( 1 ).ToArray(), suppressed.Match( owned ) );
	}

	private static void AssertTextCaptures( string input, int[][] expected, RegularExpressionMatchResult result ) {
		AssertSpans( expected, TextSpans( result ) );
		if ( result.Match is not { } match ) { return; }
		Assert.Equal( input[expected[0][0]..expected[0][1]], match.Value );
		for ( var i = 0; i < match.Captures.Count; i++ ) {
			var span = expected[i + 1];
			var capture = match.Captures[i];
			if ( span[0] < 0 ) {
				Assert.False( capture.Success );
				Assert.Equal( -1, capture.Index );
				Assert.Equal( 0, capture.Length );
				Assert.Null( capture.Value );
			} else {
				Assert.Equal( input[span[0]..span[1]], capture.Value );
			}
		}
	}

	private static void AssertByteCaptures( byte[] input, int[][] expected, RegularExpressionByteMatchResult result ) {
		AssertSpans( expected, ByteSpans( result ) );
		if ( result.Match is not { } match ) { return; }
		Assert.Equal( input[expected[0][0]..expected[0][1]], match.Value.ToArray() );
		for ( var i = 0; i < match.Captures.Count; i++ ) {
			var span = expected[i + 1];
			var capture = match.Captures[i];
			if ( span[0] < 0 ) {
				Assert.False( capture.Success );
				Assert.Equal( -1, capture.ByteIndex );
				Assert.Equal( 0, capture.ByteLength );
				Assert.True( capture.Value.IsEmpty );
			} else {
				Assert.Equal( input[span[0]..span[1]], capture.Value.ToArray() );
			}
		}
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public void BreBackreferencesCompareScalarsAndPreserveCapturedWidths( bool ignoreCase ) {
		var expression = Bre.Provider.Default.Compile( @"^\(.\)\1$", Utf8 with { IgnoreCase = ignoreCase } ).Expression!;
		// Independent examples of simple case families in this locale, including singletons.
		string[] families = ["kKK", "éÉ", "Σσς", "𐐀𐐨", "ßẞ", "😀", "!", "\u0301"];
		var samples = families.SelectMany( family => family.EnumerateRunes()
			.Select( scalar => (Scalar: scalar, Family: family) ) ).ToArray();
		foreach ( var capture in samples ) {
			foreach ( var reference in samples ) {
				var input = String.Concat( capture.Scalar.ToString(), reference.Scalar.ToString() );
				var bytes = StrictUtf8.GetBytes( input );
				var matches = capture.Scalar == reference.Scalar || ( ignoreCase && capture.Family == reference.Family );
				int[][] textSpans = matches ? [[0, input.Length], [0, capture.Scalar.Utf16SequenceLength]] : [];
				int[][] byteSpans = matches ? [[0, bytes.Length], [0, capture.Scalar.Utf8SequenceLength]] : [];
				AssertTextCaptures( input, textSpans, expression.Match( input ) );
				AssertByteCaptures( bytes, byteSpans, expression.Match( bytes ) );
				AssertByteCaptures( bytes, byteSpans, expression.Match( RegularExpressionPreparedByteInput.Prepare( bytes ) ) );
			}
		}
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public void ErePartitionsMixedWidthSubjectsByCharacter( bool minimal ) {
		var expression = Ere.Provider.Default.Compile( "^(.{1,2})(.{1,2})$", Utf8 with { Minimal = minimal } ).Expression!;
		string[] alphabet = ["a", "é", "界", "𐐨"];
		string[] subjects = [String.Empty];
		for ( var length = 1; length <= 4; length++ ) {
			subjects = subjects.SelectMany( prefix => alphabet.Select( unit => String.Concat( prefix, unit ) ) ).ToArray();
			if ( length < 2 ) { continue; }
			// Leave one or two characters for group two. Group one gets its longest or shortest eligible span.
			var firstLength = minimal ? Math.Max( 1, length - 2 ) : Math.Min( 2, length - 1 );
			foreach ( var subject in subjects ) {
				var textSplit = subject.EnumerateRunes().Take( firstLength ).Sum( rune => rune.Utf16SequenceLength );
				var byteSplit = StrictUtf8.GetByteCount( subject.AsSpan( 0, textSplit ) );
				var bytes = StrictUtf8.GetBytes( subject );
				int[][] textSpans = [[0, subject.Length], [0, textSplit], [textSplit, subject.Length]];
				int[][] byteSpans = [[0, bytes.Length], [0, byteSplit], [byteSplit, bytes.Length]];
				AssertTextCaptures( subject, textSpans, expression.Match( subject ) );
				AssertByteCaptures( bytes, byteSpans, expression.Match( bytes ) );
				AssertByteCaptures( bytes, byteSpans, expression.Match( RegularExpressionPreparedByteInput.Prepare( bytes ) ) );
			}
		}
	}
}
