using System.Text;
using Icod.CommandFramework.RegularExpressions;
using Icod.CommandFramework.Text;
using Icod.Expressions.Gnu;
using Icod.Expressions.Gnu.Conformance;
using Icod.Expressions.Locales;
using Icod.Expressions.Posix;
using Xunit;
using static Icod.Expressions.Tests.Conformance.PosixMatchAssertions;

namespace Icod.Expressions.Tests.Locales;

public sealed class GnuCUtf8Tests {
	public static IEnumerable<object[]> Syntaxes() => GnuLocaleCorpus.Syntaxes.Select( syntax => new object[] { syntax } );

	[Theory]
	[MemberData( nameof( Syntaxes ) )]
	public async Task BracketsReplayBothNativeColumnsAndUseGlibcForRanges( string syntax ) {
		var cases = GnuLocaleCorpus.Rows( "GnuLocaleCases.tsv" ).Concat( GnuLocaleCorpus.Rows( "GnuCUtf8Cases.tsv" ) )
			.ToDictionary( row => row[0] );
		var rows = GnuLocaleCorpus.Rows( "GnuCUtf8Brackets.tsv" )
			.Where( row => row[1] == "*" || row[1].Split( ',' ).Contains( syntax ) ).ToArray();
		Assert.Equal( 208, cases.Count );
		Assert.Equal( cases.Keys.Order(), rows.Select( row => row[0] ).Order() );
		foreach ( var row in rows ) { Assert.Equal( 4, row.Length ); }
		var differences = rows.Where( row => row[2] != row[3] ).ToArray();
		Assert.Equal( 8, differences.Length );
		foreach ( var row in differences ) {
			Assert.StartsWith( "range-", row[0] );
			Assert.Equal( GnuLocaleCorpus.Rejected, row[2] );
		}
		await GnuLocaleBracketTests.Replay( syntax, Profiles.CUtf8, 2, cases, rows );
	}

	[Theory]
	[InlineData( "😀[é-z]", 3 )]
	[InlineData( "😀[d-é]", 5 )]
	[InlineData( "😀[[.é.]]", 3 )]
	[InlineData( "😀[[=é=]]", 3 )]
	[InlineData( "😀[[.ch.]]", 3 )]
	public void InvalidEndpointsAndNamesReportOriginalUtf16Offsets( string pattern, int offset ) {
		var error = GnuRegularExpressionProvider.ForLocale( Profiles.CUtf8 ).Compile( pattern ).Diagnostic!;
		Assert.Equal( RegularExpressionDiagnosticCode.UnsupportedCollatingElement, error.Code );
		Assert.Equal( offset, error.PatternIndex );
	}

	[Fact]
	public void CurrentAndEarlierIdsKeepTheirOwnMatchingCapabilities() {
		var current = Profiles.CUtf8;
		const string prefix = "C.UTF-8@glibc-2.41-74f59e9271cbb4071671e5a474e7d4f1622b186f+";
		Assert.Equal( prefix + "c-utf8-v2", current.Id );
		Assert.Same( current, Profiles.GetById( current.Id ) );
		Assert.Same( current, Profiles.Get( "C.utf8" ) );
		Assert.Same( current, Assert.Single( Profiles.All, p => p.Name == "C.UTF-8" ) );
		var previous = Profiles.GetById( prefix + "c-utf8-v1" );
		Assert.DoesNotContain( previous, Profiles.All );
		Assert.Equal( previous.Capabilities | Capabilities.GnuMatching, current.Capabilities );
		Assert.Equal( previous.CharacterDataSha256, current.CharacterDataSha256 );
		Assert.Equal( previous.CaseClosureSha256, current.CaseClosureSha256 );
		Assert.Throws<NotSupportedException>( () => GnuRegularExpressionProvider.ForLocale( previous ) );
		Assert.Throws<ArgumentException>( () => Profiles.GetById( prefix + "c-utf8-v3" ) );
		foreach ( var profile in new[] { current, previous } ) {
			var strict = new PosixRegularExpressionOptions { LocaleProfile = profile, IgnoreCase = true };
			Assert.True( Bre.Provider.Default.Compile( @"^\(k\)\1$", strict ).Expression!.Match( "kK" ).IsMatch );
			Assert.True( Ere.Provider.Default.Compile( "[[.é.]]", strict ).Expression!.Match( "é" ).IsMatch );
		}
		Assert.False( GnuRegularExpressionProvider.Default.Compile( "[[:alpha:]]" ).Expression!.Match( "é" ).IsMatch );
	}

	[Theory]
	[MemberData( nameof( Syntaxes ) )]
	public async Task FoldedLiteralsRetainOriginalWidthsAndRespectSearchControls( string syntax ) {
		var provider = GnuRegularExpressionProvider.ForLocale( Profiles.CUtf8 );
		var options = GnuProfileCaptureCases.Profile( syntax ) with { IgnoreCase = true };
		var pattern = GnuLocaleCorpus.Spell( "i(ſ)", options );
		var expression = (await provider.CompileAsync( pattern, options )).Expression!;
		const string subject = "i?😀ıS";
		var bytes = Encoding.UTF8.GetBytes( subject );
		var prepared = RegularExpressionPreparedByteInput.Prepare( bytes );
		AssertSpans( [[4, 6], [5, 6]], TextSpans( expression.Match( subject ) ) );
		AssertSpans( [[6, 9], [8, 9]], ByteSpans( await expression.MatchAsync( prepared ) ) );
		Assert.Equal( "ıS"u8.ToArray(), expression.Match( bytes ).Match!.Value.ToArray() );
		Assert.False( expression.Match( bytes, matchOptions: new() { RequireMatchAtStart = true } ).IsMatch );
		Assert.Equal( RegularExpressionDiagnosticCode.InvalidStartByteOffset, expression.Match( prepared, new RegularExpressionByteMatchOptions { StartByteOffset = 7 } ).Diagnostic?.Code );
		Assert.False( provider.Compile( "k", options ).Expression!.Match( "K" ).IsMatch );
		var bounded = provider.Compile( pattern, options with { MaximumMatchStates = 1 } ).Expression!;
		Assert.Equal( RegularExpressionDiagnosticCode.MatchResourceLimitExceeded, bounded.Match( prepared ).Diagnostic?.Code );
		using var source = new CancellationTokenSource();
		source.Cancel();
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => { await provider.CompileAsync( "[", options, source.Token ); } );
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => { await expression.MatchAsync( prepared, cancellationToken: source.Token ); } );
		Assert.Equal( "S", expression.Match( subject ).Match!.Captures[0].Value );
	}
}
