using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Icod.CommandFramework.RegularExpressions;
using Icod.Expressions.Gnu;
using Icod.Expressions.Locales;
using Icod.Expressions.Posix;
using Xunit;

namespace Icod.Expressions.Tests.Locales;

public sealed class LocaleProfileTests {
	public static IEnumerable<object[]> AllProfiles() => Profiles.All.Select( profile => new object[] { profile.Name } );
	public static IEnumerable<object[]> DataOnlyProfiles() => LocaleCollationTests.Languages();

	[Fact]
	public void ProvenanceManifestBindsEveryPublishedIdentityAndAlias() {
		using var stream = typeof( LocaleProfileTests ).Assembly.GetManifestResourceStream( "LocaleCharacterData.json" )!;
		using var manifest = JsonDocument.Parse( stream );
		var entries = manifest.RootElement.GetProperty( "entries" ).EnumerateArray().ToArray();
		Assert.Equal( Profiles.All.Count, entries.Length );
		var previous = manifest.RootElement.GetProperty( "previousEntries" ).EnumerateArray().ToArray();
		Assert.Equal( 5, previous.Length );
		var ids = new HashSet<string>( StringComparer.Ordinal );
		foreach ( var entry in entries.Concat( previous ) ) {
			var p = Profiles.GetById( entry.GetProperty( "id" ).GetString()! );
			Assert.True( ids.Add( p.Id ) );
			Assert.Equal( p.Name, entry.GetProperty( "name" ).GetString() );
			Assert.Equal( entries.Contains( entry ), ReferenceEquals( p, Profiles.Get( p.Name ) ) );
			Assert.Equal( p.Id, entry.GetProperty( "id" ).GetString() );
			Assert.Equal( p.DataRevision, entry.GetProperty( "dataRevision" ).GetString() );
			Assert.Equal( p.PolicyRevision, entry.GetProperty( "policyRevision" ).GetString() );
			Assert.Equal( (int)p.Capabilities, entry.GetProperty( "capabilities" ).GetInt32() );
			Assert.Equal( p.UnicodeVersion, entry.GetProperty( "unicodeVersion" ).GetString() );
			Assert.Equal( p.CharacterDataSha256, entry.GetProperty( "rawSha256" ).GetString() );
			Assert.Equal( p.CaseClosureSha256, entry.GetProperty( "caseClosureSha256" ).GetString() );
			foreach ( var alias in entry.GetProperty( "aliases" ).EnumerateArray() ) {
				Assert.Same( Profiles.Get( p.Name ), Profiles.Get( alias.GetString()! ) );
			}
		}
	}

	[Theory]
	[MemberData( nameof( AllProfiles ) )]
	public void CatalogIdentitiesAndCapabilitiesAreFixed( string name ) {
		var profile = Profiles.Get( name );
		Assert.Same( profile, Profiles.GetById( profile.Id ) );
		Assert.Equal( String.Concat( profile.Name, "@", profile.Version ), profile.Id );
		Assert.Equal( "74f59e9271cbb4071671e5a474e7d4f1622b186f", profile.SourceRevision );
		Assert.Equal( name == "C" ? null : "16.0.0", profile.UnicodeVersion );
		Assert.True( (profile.Capabilities & Capabilities.CharacterClasses) != 0 );
		Assert.True( (profile.Capabilities & Capabilities.SimpleCaseMappings) != 0 );
		Assert.True( (profile.Capabilities & Capabilities.CaseClosure) != 0 );
		Assert.True( (profile.Capabilities & Capabilities.StrictPosixMatching) != 0 );
		Assert.True( (profile.Capabilities & Capabilities.GnuMatching) != 0 );
		Assert.Equal( name == "C" ? 12 : 14, profile.CharacterClassNames.Count );
		Assert.Equal( 64, profile.CharacterDataSha256.Length );
		Assert.Equal( 64, profile.CaseClosureSha256.Length );
	}

	[Fact]
	public void CatalogAndClassListsCannotBeMutated() {
		var catalog = Assert.IsAssignableFrom<IList<Profile>>( Profiles.All );
		Assert.Throws<NotSupportedException>( () => catalog[0] = Profiles.TrTrUtf8 );
		Assert.Throws<NotSupportedException>( () => catalog.Add( Profiles.C ) );
		foreach ( var profile in Profiles.All ) {
			var classes = Assert.IsAssignableFrom<IList<string>>( profile.CharacterClassNames );
			Assert.Throws<NotSupportedException>( () => classes[0] = "replaced" );
			Assert.True( profile.IsSupportedClass( "alnum" ) );
		}
		Assert.Same( Profiles.C, Profiles.Get( "POSIX" ) );
		Assert.Same( Profiles.CUtf8, Profiles.Get( "C.utf8" ) );
	}

	[Theory]
	[InlineData( "" )]
	[InlineData( "en-US" )]
	[InlineData( "en_US" )]
	[InlineData( "en_US.utf8" )]
	[InlineData( "EN_US.UTF-8" )]
	[InlineData( "en_US.ISO-8859-1" )]
	[InlineData( "en_US.UTF-8@euro" )]
	[InlineData( "tr-TR" )]
	[InlineData( " C" )]
	[InlineData( "C.UTF8" )]
	public void UnknownNamesAndCodesetsNeverFallBack( string name ) => Assert.Throws<ArgumentException>( () => Profiles.Get( name ) );

	[Fact]
	public void NullNamesAndUnknownVersionsFailExplicitly() {
		Assert.Throws<ArgumentNullException>( () => Profiles.Get( null! ) );
		Assert.Throws<ArgumentNullException>( () => Profiles.GetById( null! ) );
		Assert.Throws<ArgumentException>( () => Profiles.GetById( "tr_TR.UTF-8@unknown" ) );
		Assert.Throws<ArgumentNullException>( () => Profiles.C.IsSupportedClass( null! ) );
		Assert.Throws<ArgumentNullException>( () => Profiles.C.IsCharacterClass( new Rune( 'a' ), null! ) );
	}

	[Theory]
	[MemberData( nameof( AllProfiles ) )]
	public void ClassesAndDirectedMappingsHaveIndependentExamples( string name ) {
		var p = Profiles.Get( name );
		var ascii = name == "C";
		Assert.True( p.IsCharacterClass( new Rune( 'a' ), "alpha" ) );
		Assert.True( p.IsCharacterClass( new Rune( 0 ), "cntrl" ) );
		Assert.True( p.IsCharacterClass( new Rune( '\t' ), "blank" ) );
		Assert.True( p.IsCharacterClass( new Rune( 'F' ), "xdigit" ) );
		Assert.False( p.IsCharacterClass( new Rune( 'g' ), "xdigit" ) );
		Assert.False( p.IsCharacterClass( new Rune( 'a' ), "ALPHA" ) );
		Assert.False( p.IsCharacterClass( new Rune( 'a' ), "missing" ) );
		Assert.Equal( !ascii, p.IsCharacterClass( new Rune( 'é' ), "alpha" ) );
		Assert.Equal( !ascii, p.IsCharacterClass( new Rune( 0x1c89 ), "upper" ) );
		Assert.Equal( !ascii, p.IsCharacterClass( new Rune( 0x2003 ), "space" ) );
		Assert.False( p.IsCharacterClass( new Rune( 0x00a0 ), "space" ) );
		Assert.False( p.IsCharacterClass( new Rune( 0x0663 ), "digit" ) );
		Assert.Equal( !ascii, p.IsCharacterClass( new Rune( 0x0663 ), "alpha" ) );
		Assert.Equal( !ascii, p.IsCharacterClass( new Rune( 0x0301 ), "combining" ) );
		Assert.False( p.IsCharacterClass( new Rune( '中' ), "upper", true ) );
		Assert.Equal( new Rune( name == "tr_TR.UTF-8" ? 0x130 : 'I' ), p.ToUpper( new Rune( 'i' ) ) );
		Assert.Equal( new Rune( name == "tr_TR.UTF-8" ? 0x131 : 'i' ), p.ToLower( new Rune( 'I' ) ) );
		Assert.Equal( new Rune( 0xdf ), p.ToUpper( new Rune( 0xdf ) ) );
		Assert.Equal( new Rune( ascii ? 0x1e9e : 0xdf ), p.ToLower( new Rune( 0x1e9e ) ) );
		Assert.Equal( !ascii, p.AreCaseEquivalent( new Rune( 0xdf ), new Rune( 0x1e9e ) ) );
		Assert.Equal( !ascii, p.AreCaseEquivalent( new Rune( 'k' ), new Rune( 0x212a ) ) );
		Assert.True( p.IsCharacterClass( new Rune( 'a' ), "upper", true ) );
	}

	[Theory]
	[InlineData( "I", "i", false )]
	[InlineData( "I", "ı", true )]
	[InlineData( "i", "İ", true )]
	[InlineData( "İ", "ı", false )]
	[InlineData( "ı", "i", false )]
	[InlineData( "İ", "I", false )]
	public void TurkishFamiliesRemainSeparateInBothDirections( string left, string right, bool expected ) {
		var a = Rune.GetRuneAt( left, 0 ); var b = Rune.GetRuneAt( right, 0 );
		Assert.Equal( expected, Profiles.TrTrUtf8.AreCaseEquivalent( a, b ) );
		Assert.Equal( expected, Profiles.TrTrUtf8.AreCaseEquivalent( b, a ) );
		Assert.True( Profiles.EnUsUtf8.AreCaseEquivalent( a, b ) );
	}

	[Theory]
	[InlineData( "C", "ef55dee5af75ec0cb803a2415efca287fc909f12ada31c0a7bb30bd78df7696f", "cbda1749b32eadcb1c0f420d6582070435d4b2e6428b479befa0c88b8fb935b1" )]
	[InlineData( "en_US.UTF-8", "ea31632fc725ecba3875cd403df44a614fbfa6c7e3c99764ec943ca1b2bf4df1", "8765a91fc2fbecff85d40bf0c1ac6f82047c0c3ef40cfae2740d07bf7f402f13" )]
	[InlineData( "tr_TR.UTF-8", "9450dca1b542fc63048b20012a9d074b2f729fe803b6e1721239d44f02c0ad08", "1be3aa658c8586b951366212f171012138d9e620a66689524135d0f0ebb5287c" )]
	public void EveryScalarAgreesWithIndependentNativeStreams( string name, string rawExpected, string closureExpected ) {
		// Constants come from the C oracle and #486 native inventory, not
		// the generated managed arrays or their generated manifest.
		var p = Profiles.Get( name );
		var raw = new byte[1112064 * 12]; var closure = new byte[1112064 * 5];
		var rawIndex = 0; var closureIndex = 0;
		for ( var value = 0; value <= 0x10ffff; value++ ) {
			if ( !Rune.TryCreate( value, out var rune ) ) { continue; }
			var data = p.Read( rune );
			BinaryPrimitives.WriteInt32LittleEndian( raw.AsSpan( rawIndex, 4 ), data.Mask );
			BinaryPrimitives.WriteInt32LittleEndian( raw.AsSpan( rawIndex + 4, 4 ), p.ToUpper( rune ).Value );
			BinaryPrimitives.WriteInt32LittleEndian( raw.AsSpan( rawIndex + 8, 4 ), p.ToLower( rune ).Value );
			rawIndex += 12;
			var key = p.CaseKey( value );
			closure[closureIndex++] = (byte)data.Mask; closure[closureIndex++] = (byte)(data.Mask >> 8);
			closure[closureIndex++] = (byte)key; closure[closureIndex++] = (byte)(key >> 8); closure[closureIndex++] = (byte)(key >> 16);
		}
		Assert.Equal( rawExpected, Convert.ToHexString( SHA256.HashData( raw ) ).ToLowerInvariant() );
		Assert.Equal( closureExpected, Convert.ToHexString( SHA256.HashData( closure ) ).ToLowerInvariant() );
		Assert.Equal( rawExpected, p.CharacterDataSha256 );
		Assert.Equal( closureExpected, p.CaseClosureSha256 );
		// Native-verified keys define the component. Check that bounded runtime
		// traversal visits every component member when folding named classes.
		var groups = new Dictionary<int, List<int>>();
		for ( var value = 0; value <= 0x10ffff; value++ ) {
			if ( !Rune.TryCreate( value, out var rune ) ) { continue; }
			var data = p.Read( rune );
			if ( data.Upper != value || data.Lower != value ) { groups.TryAdd( p.CaseKey( value ), [] ); }
		}
		for ( var value = 0; value <= 0x10ffff; value++ ) {
			if ( !Rune.TryCreate( value, out _ ) ) { continue; }
			if ( groups.TryGetValue( p.CaseKey( value ), out var members ) ) { members.Add( value ); }
		}
		foreach ( var members in groups.Values ) {
			Assert.InRange( members.Count, 2, 4 );
			var mask = members.Aggregate( 0, (bits, value) => bits | p.Read( new Rune( value ) ).Mask );
			foreach ( var value in members ) {
				for ( var bit = 0; bit < p.CharacterClassNames.Count; bit++ ) {
					Assert.Equal( (mask & (1 << bit)) != 0, p.IsCharacterClass( new Rune( value ), p.CharacterClassNames[bit], true ) );
				}
			}
		}
	}

	[Theory]
	[InlineData( false, false )]
	[InlineData( false, true )]
	[InlineData( true, false )]
	[InlineData( true, true )]
	public async Task ExplicitProfilesOverrideTheValidatedEnum( bool extended, bool unicode ) {
		IPosixRegularExpressionProvider provider = extended ? Ere.Provider.Default : Bre.Provider.Default;
		var options = new PosixRegularExpressionOptions {
			Locale = unicode ? Locale.C : Locale.CUtf8,
			LocaleProfile = unicode ? Profiles.CUtf8 : Profiles.C,
			IgnoreCase = true
		};
		var pattern = extended ? "^([[:alpha:]])[[:alpha:]]$" : @"^\([[:alpha:]]\)\1$";
		var expression = ( await provider.CompileAsync( pattern, options ) ).Expression!;
		var text = expression.Match( "éÉ" ).Match;
		var bytes = expression.Match( "éÉ"u8.ToArray() ).Match;
		Assert.Equal( unicode, text is not null );
		Assert.Equal( unicode, bytes is not null );
		if ( unicode ) {
			Assert.Equal( "é", text!.Captures[0].Value ); Assert.Equal( 1, text.Captures[0].Length );
			Assert.Equal( 2, bytes!.Captures[0].ByteLength ); Assert.Equal( 4, bytes.ByteLength );
			var owned = RegularExpressionPreparedByteInput.Prepare( "éÉ"u8.ToArray() );
			Assert.Equal( 4, (await expression.MatchAsync( owned )).Match!.ByteLength );
		}
		Assert.Throws<ArgumentOutOfRangeException>( () => provider.Compile( "a", options with { Locale = (Locale)42 } ) );
	}

	[Theory]
	[MemberData( nameof( DataOnlyProfiles ) )]
	public async Task DataOnlyProfilesNeverFallBackToScalarCollation( string name ) {
		var p = Profiles.GetById( String.Concat( name, "@", Profiles.Get( name ).DataRevision, "+scalar-v1" ) );
		var options = new PosixRegularExpressionOptions { LocaleProfile = p };
		IPosixRegularExpressionProvider[] providers = [Bre.Provider.Default, Ere.Provider.Default, Bre.PosixBreRegularExpressionProvider.Default, Ere.PosixEreRegularExpressionProvider.Default];
		foreach ( var provider in providers ) {
			Assert.Throws<NotSupportedException>( () => provider.Compile( "[a-z]", options ) );
			await Assert.ThrowsAsync<NotSupportedException>( async () => { await provider.CompileAsync( "a", options ); } );
			using var cancellation = new CancellationTokenSource(); cancellation.Cancel();
			Assert.Throws<OperationCanceledException>( () => provider.Compile( "a", options, cancellation.Token ) );
		}
		Assert.Throws<NotSupportedException>( () => GnuRegularExpressionProvider.ForLocale( p ) );
	}

	[Fact]
	public void GnuFactoryRetainsTheExistingCAndCustomProviderContracts() {
		Assert.NotNull( GnuRegularExpressionProvider.ForLocale( Profiles.C ).Compile( "[a-z]+", GnuRegexProfiles.PosixExtended ).Expression );
		Assert.NotNull( GnuRegularExpressionProvider.ForLocale( Profiles.CUtf8 ).Compile( "[[:alpha:]]" ).Expression );
		Assert.Throws<ArgumentNullException>( () => GnuRegularExpressionProvider.ForLocale( null! ) );
		Assert.Throws<ArgumentNullException>( () => new GnuRegularExpressionProvider( null! ) );
		Assert.NotNull( new GnuRegularExpressionProvider( UnicodeRegularExpressionCharacterClassProvider.InvariantCulture ).Compile( "a" ).Expression );
	}

	[Fact]
	public async Task ConcurrentQueriesIgnoreAmbientCulture() {
		await Task.WhenAll( Enumerable.Range( 0, 8 ).Select( index => Task.Run( () => {
			CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo( index % 2 == 0 ? "tr-TR" : "en-US" );
			for ( var iteration = 0; iteration < 500; iteration++ ) {
				Assert.Equal( new Rune( 'I' ), Profiles.EnUsUtf8.ToUpper( new Rune( 'i' ) ) );
				Assert.Equal( new Rune( 0x130 ), Profiles.TrTrUtf8.ToUpper( new Rune( 'i' ) ) );
				Assert.False( Profiles.TrTrUtf8.AreCaseEquivalent( new Rune( 'I' ), new Rune( 'i' ) ) );
				Assert.True( Profiles.CUtf8.AreCaseEquivalent( new Rune( 'I' ), new Rune( 'i' ) ) );
			}
		} ) ) );
	}
}
