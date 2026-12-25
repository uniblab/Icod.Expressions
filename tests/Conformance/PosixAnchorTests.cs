using System.Text;
using Icod.CommandFramework.RegularExpressions;
using Icod.CommandFramework.Text;
using Icod.Expressions.Conformance;
using Icod.Expressions.Bre;
using Icod.Expressions.Ere;
using Icod.Expressions.Posix;
using Xunit;

namespace Icod.Expressions.Tests.Conformance;

public sealed class PosixAnchorTests {
	private static readonly IReadOnlyList<PosixAnchorCase> Corpus = PosixAnchorCorpus.Read(
		typeof( PosixAnchorTests ).Assembly.GetManifestResourceStream( "PosixAnchorCorpus.jsonl" )
			?? throw new InvalidDataException( "Missing POSIX anchor corpus." )
	);

	public static IEnumerable<object[]> CaseIds() => Corpus.Select( item => new object[] { item.Id } );

	[Theory]
	[MemberData( nameof( CaseIds ) )]
	public async Task PosixProvidersMatchTheStandardsColumn( string id ) {
		var item = Assert.Single( Corpus, candidate => candidate.Id == id );
		IPosixRegularExpressionProvider provider = item.Dialect == "BRE"
			? PosixBreRegularExpressionProvider.Default : PosixEreRegularExpressionProvider.Default;
		var compiled = await provider.CompileAsync( item.Pattern, new() { NewLineSensitive = item.NewLineSensitive } );
		Assert.True( compiled.IsSuccess, compiled.Diagnostic?.Message );
		var expression = compiled.Expression!;
		Assert.True( PosixAnchorCorpus.SameSpans( item.Posix, TextSpans( expression.Match( item.Input ) ) ), item.Id );
		Assert.True( PosixAnchorCorpus.SameSpans( item.Posix, TextSpans( await expression.MatchAsync( item.Input ) ) ), item.Id );
		var prepared = Assert.IsAssignableFrom<IPreparedCompiledRegularExpression>( expression );
		Assert.True( PosixAnchorCorpus.SameSpans( item.Posix, TextSpans( prepared.MatchPrepared(
			PreparedRegexInput.Prepare( item.Input ), new RegularExpressionMatchOptions()
		) ) ), item.Id );
		var bytes = Encoding.ASCII.GetBytes( item.Input );
		foreach ( var mode in new[] { TextDecodingMode.Bytes, TextDecodingMode.Utf8 } ) {
			var options = new RegularExpressionInputOptions { DecodingMode = mode };
			Assert.True( PosixAnchorCorpus.SameSpans( item.Posix, ByteSpans( expression.Match( bytes, options ) ) ), item.Id );
			Assert.True( PosixAnchorCorpus.SameSpans( item.Posix, ByteSpans( await expression.MatchAsync( bytes, options ) ) ), item.Id );
			var owned = RegularExpressionPreparedByteInput.Prepare( bytes, options );
			Assert.True( PosixAnchorCorpus.SameSpans( item.Posix, ByteSpans( expression.Match( owned ) ) ), item.Id );
			Assert.True( PosixAnchorCorpus.SameSpans( item.Posix, ByteSpans( await expression.MatchAsync( owned ) ) ), item.Id );
		}
	}

	[Theory]
	[MemberData( nameof( CaseIds ) )]
	public void GnuBehaviorMatchesTheRecordedColumn( string id ) {
		var item = Assert.Single( Corpus, candidate => candidate.Id == id );
		IRegularExpressionProvider provider = item.Dialect == "BRE"
			? new GnuBasicRegularExpressionProvider( PosixCLocaleRegularExpressionCharacterClassProvider.Instance )
			: new GnuExtendedRegularExpressionProvider( PosixCLocaleRegularExpressionCharacterClassProvider.Instance );
		var compiled = provider.Compile( item.Pattern, new() { NewLineSensitive = item.NewLineSensitive } );
		Assert.True( compiled.IsSuccess, compiled.Diagnostic?.Message );
		var expression = compiled.Expression!;
		var text = expression.Match( item.Input );
		Assert.True( text.IsSuccess, text.Diagnostic?.Message );
		AssertSpans( item, TextSpans( text ) );
		var prepared = Assert.IsAssignableFrom<IPreparedCompiledRegularExpression>( expression );
		AssertSpans( item, TextSpans( prepared.MatchPrepared(
			PreparedRegexInput.Prepare( item.Input ), new RegularExpressionMatchOptions()
		) ) );
		var bytes = Encoding.ASCII.GetBytes( item.Input );
		foreach ( var mode in new[] { TextDecodingMode.Bytes, TextDecodingMode.Utf8 } ) {
			var options = new RegularExpressionInputOptions { DecodingMode = mode };
			AssertSpans( item, ByteSpans( expression.Match( bytes, options ) ) );
			AssertSpans( item, ByteSpans( expression.Match( RegularExpressionPreparedByteInput.Prepare( bytes, options ) ) ) );
		}
	}

	private static void AssertSpans( PosixAnchorCase item, int[][] observed ) {
		Assert.True( PosixAnchorCorpus.SameSpans( item.Gnu, observed ), $"GNU result changed for {item.Id}." );
		Assert.Equal( item.Deviation is null, PosixAnchorCorpus.SameSpans( item.Posix, observed ) );
	}

	private static int[][] TextSpans( RegularExpressionMatchResult result ) {
		Assert.True( result.IsSuccess, result.Diagnostic?.Message );
		return result.Match is not { } match ? [] : [
			[match.Index, match.Index + match.Length],
			..match.Captures.Select( c => c.Success ? new[] { c.Index, c.Index + c.Length } : [-1, -1] )
		];
	}

	private static int[][] ByteSpans( RegularExpressionByteMatchResult result ) {
		Assert.True( result.IsSuccess, result.Diagnostic?.Message );
		return result.Match is not { } match ? [] : [
			[match.ByteIndex, match.ByteIndex + match.ByteLength],
			..match.Captures.Select( c => c.Success ? new[] { c.ByteIndex, c.ByteIndex + c.ByteLength } : [-1, -1] )
		];
	}
}
