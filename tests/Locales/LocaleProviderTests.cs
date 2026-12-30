using System.Text;
using Icod.CommandFramework.RegularExpressions;
using Icod.Expressions.Gnu;
using Icod.Expressions.Locales;
using Icod.Expressions.Posix;
using Xunit;
using static Icod.Expressions.Tests.Conformance.PosixMatchAssertions;

namespace Icod.Expressions.Tests.Locales;

public sealed class LocaleProviderTests {
	public static IEnumerable<object[]> Languages() => LocaleCollationTests.Languages();
	public static IEnumerable<object[]> Compositions() => LocaleDialect.Compositions();

	[Theory]
	[MemberData( nameof( Languages ) )]
	public void CurrentAndScalarOnlyIdsRemainDistinct( string name ) {
		var current = Profiles.Get( name );
		var prefix = String.Concat( name, "@glibc-2.41-74f59e9271cbb4071671e5a474e7d4f1622b186f+" );
		Assert.Equal( prefix + "posix-gnu-v1", current.Id );
		Assert.Same( current, Profiles.GetById( current.Id ) );
		var previous = Profiles.GetById( prefix + "scalar-v1" );
		Assert.Same( previous, Profiles.GetById( previous.Id ) );
		Assert.DoesNotContain( previous, Profiles.All );
		Assert.Same( current, Assert.Single( Profiles.All, item => item.Name == name ) );
		Assert.Equal( Capabilities.CharacterClasses | Capabilities.SimpleCaseMappings | Capabilities.CaseClosure, previous.Capabilities );
		Assert.Equal( previous.Capabilities | Capabilities.StrictPosixMatching | Capabilities.GnuMatching, current.Capabilities );
		Assert.Equal( previous.CharacterDataSha256, current.CharacterDataSha256 );
		Assert.Equal( previous.CaseClosureSha256, current.CaseClosureSha256 );
		Assert.Equal( previous.ToUpper( new Rune( 'i' ) ), current.ToUpper( new Rune( 'i' ) ) );
		Assert.Throws<ArgumentException>( () => Profiles.GetById( prefix + "posix-gnu-v2" ) );
		Assert.Throws<ArgumentException>( () => Profiles.GetById( "C@" + current.Version ) );
	}

	[Theory]
	[MemberData( nameof( Compositions ) )]
	public async Task PublicCompilersRetainLocalePolicyAndSourceCoordinates( string syntax, string language ) {
		var dialect = new LocaleDialect( syntax, language );
		var profile = Profiles.GetById( dialect.Profile.Id );
		var strict = dialect.GnuOptions is null;
		var gnu = strict ? null : GnuRegularExpressionProvider.ForLocale( profile );
		IPosixRegularExpressionProvider posix = syntax == "ERE" ? Ere.Provider.Default : Bre.Provider.Default;
		ValueTask<RegularExpressionCompileResult> Compile( string pattern, bool fold = false, CancellationToken token = default ) {
			if ( dialect.GnuOptions is { } preset ) {
				return gnu!.CompileAsync( GnuLocaleCorpus.Spell( pattern, preset ), preset with { IgnoreCase = fold }, token );
			}
			if ( syntax == "BRE" ) { pattern = pattern.Replace( "(", @"\(" ).Replace( ")", @"\)" ); }
			return posix.CompileAsync( pattern, new() { Locale = Locale.CUtf8, LocaleProfile = profile, IgnoreCase = fold }, token );
		}

		var element = (await Compile( "([[.L·.]])" )).Expression!;
		var text = element.Match( "😀L·!" );
		var bytes = await element.MatchAsync( RegularExpressionPreparedByteInput.Prepare( "😀L·!"u8.ToArray() ) );
		AssertSpans( [[2, 4], [2, 4]], TextSpans( text ) );
		AssertSpans( [[4, 7], [4, 7]], ByteSpans( bytes ) );
		Assert.Equal( "L·", text.Match!.Captures[0].Value );
		Assert.Equal( "L·"u8.ToArray(), bytes.Match!.Captures[0].Value.ToArray() );
		Assert.False( element.Match( "L" ).IsMatch );
		Assert.Equal( language != "tr_TR", (await Compile( "I", true )).Expression!.Match( "i" ).IsMatch );
		Assert.Equal( strict, (await Compile( "k", true )).Expression!.Match( "K" ).IsMatch );
		var czech = await Compile( "[[.ch.]]" );
		if ( language == "cs_CZ" ) {
			AssertSpans( [[0, 2]], TextSpans( czech.Expression!.Match( "ch" ) ) );
		} else {
			Assert.Equal( RegularExpressionDiagnosticCode.UnsupportedCollatingElement, czech.Diagnostic?.Code );
		}
		using var source = new CancellationTokenSource();
		source.Cancel();
		var error = await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => { await Compile( "[", token: source.Token ); } );
		Assert.Equal( source.Token, error.CancellationToken );
		Assert.True( element.Match( "L·" ).IsMatch );
	}
}
