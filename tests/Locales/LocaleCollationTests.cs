using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Icod.CommandFramework.RegularExpressions;
using Icod.Expressions.Internal.Locales.Collation;
using Icod.Expressions.Internal.Matching;
using Icod.Expressions.Internal.Parsing;
using Icod.Expressions.Locales;
using Xunit;

namespace Icod.Expressions.Tests.Locales;

public sealed class LocaleCollationTests {
	public static IEnumerable<object[]> Languages() => new[] { "en_US.UTF-8", "de_DE.UTF-8", "tr_TR.UTF-8", "cs_CZ.UTF-8" }.Select( name => new object[] { name } );
	public static IEnumerable<object[]> Grammars() => Languages().SelectMany( row => new[] { false, true }.Select( extended => new object[] { row[0], extended } ) );

	private static ParseResult Parse( Profile profile, string pattern, bool extended = true, bool ignoreCase = false, CancellationToken cancellationToken = default ) =>
		new Parser( pattern, new RegularExpressionOptions { Syntax = extended ? GnuRegularExpressionSyntax.Extended : GnuRegularExpressionSyntax.Basic, IgnoreCase = ignoreCase },
			PosixCLocaleRegularExpressionCharacterClassProvider.Instance, cancellationToken, strictPosix: true, collationProfile: profile ).Parse();

	private static LocaleBracketNode Bracket( Profile profile, string pattern, bool extended = true, bool ignoreCase = false ) {
		var parsed = Parse( profile, pattern, extended, ignoreCase );
		Assert.Null( parsed.Diagnostic );
		return Assert.IsType<LocaleBracketNode>( parsed.Expression );
	}

	[Fact]
	public void PackagedDataBindsTheExistingProfileIdentities() {
		using var manifest = JsonDocument.Parse( typeof( LocaleCollationTests ).Assembly.GetManifestResourceStream( "LocaleCollationData.json" )! );
		var entries = manifest.RootElement.GetProperty( "entries" ).EnumerateArray().ToArray();
		Assert.Equal( 4, entries.Length );
		foreach ( var entry in entries ) {
			var profile = Profiles.Get( entry.GetProperty( "name" ).GetString()! );
			Assert.Equal( profile.Id, entry.GetProperty( "profileId" ).GetString() );
			using var resource = typeof( Profile ).Assembly.GetManifestResourceStream( "LocaleCollation." + entry.GetProperty( "artifact" ).GetString() )!;
			using var compressed = new MemoryStream();
			resource.CopyTo( compressed );
			Assert.Equal( entry.GetProperty( "compressedBytes" ).GetInt32(), compressed.Length );
			Assert.Equal( entry.GetProperty( "compressedSha256" ).GetString(), Convert.ToHexString( SHA256.HashData( compressed.ToArray() ) ).ToLowerInvariant() );
			compressed.Position = 0;
			using var decoder = new BrotliStream( compressed, CompressionMode.Decompress );
			using var raw = new MemoryStream();
			decoder.CopyTo( raw );
			Assert.Equal( entry.GetProperty( "rawBytes" ).GetInt32(), raw.Length );
			Assert.Equal( entry.GetProperty( "rawSha256" ).GetString(), Convert.ToHexString( SHA256.HashData( raw.ToArray() ) ).ToLowerInvariant() );
			var data = CollationData.ForProfile( profile );
			Assert.Equal( 50711, data.ScalarCount );
			Assert.Equal( profile == Profiles.CsCzUtf8 ? 872 : 868, data.SequenceCount );
			Assert.Equal( entry.GetProperty( "equivalenceCount" ).GetInt32(), data.Elements.Select( e => e.PrimaryClass ).Distinct().Count() );
			Assert.Equal( data.ScalarCount + data.SequenceCount, data.Elements.Select( e => e.Order ).Distinct().Count() );
			Assert.Equal( 3, data.Elements.Max( e => e.Scalars.Length ) );
			using var semantic = new MemoryStream();
			using ( var writer = new BinaryWriter( semantic, Encoding.UTF8, true ) ) {
				var ordered = data.Elements.Where( e => e.Scalars.Length == 1 ).OrderBy( e => e.Scalars[0].Value )
					.Concat( data.Elements.Where( e => e.Scalars.Length > 1 ).OrderBy( e => e.Name, StringComparer.Ordinal ) );
				foreach ( var element in ordered ) {
					writer.Write( element.Scalars.Length );
					foreach ( var scalar in element.Scalars ) { writer.Write( scalar.Value ); }
					writer.Write( element.Order );
					writer.Write( element.PrimaryClass );
					writer.Write( (int)element.Rule );
				}
			}
			Assert.Equal( entry.GetProperty( "semanticSha256" ).GetString(), Convert.ToHexString( SHA256.HashData( semantic.ToArray() ) ).ToLowerInvariant() );
		}
		Assert.Same( CollationData.ForProfile( Profiles.EnUsUtf8 ), CollationData.ForProfile( Profiles.DeDeUtf8 ) );
		Assert.NotSame( CollationData.ForProfile( Profiles.EnUsUtf8 ), CollationData.ForProfile( Profiles.TrTrUtf8 ) );
		Assert.Throws<NotSupportedException>( () => CollationData.ForProfile( Profiles.C ) );
		Assert.Throws<NotSupportedException>( () => CollationData.ForProfile( Profiles.CUtf8 ) );
	}

	[Theory]
	[MemberData( nameof( Grammars ) )]
	public void EveryDeclaredSequenceUsesItsNativeSpellingNotSourceIdentifier( string name, bool extended ) {
		var profile = Profiles.Get( name );
		var data = CollationData.ForProfile( profile );
		using var stream = typeof( LocaleCollationTests ).Assembly.GetManifestResourceStream( "LocaleElementInventory.tsv" )!;
		using var reader = new StreamReader( stream, Encoding.UTF8 );
		reader.ReadLine();
		var count = 0;
		while ( reader.ReadLine() is { } line ) {
			var fields = line.Split( '\t' );
			var czech = fields[0].EndsWith( "cs_CZ", StringComparison.Ordinal );
			var sequence = Encoding.UTF8.GetString( Convert.FromHexString( fields[3] ) );
			if ( czech && profile != Profiles.CsCzUtf8 ) {
				Assert.Null( data.Find( sequence ) );
				continue;
			}
			var term = Assert.IsType<LocaleElementTerm>( Assert.Single( Bracket( profile, "[[." + sequence + ".]]", extended ).Terms ) );
			Assert.Same( data.Find( sequence ), term.Element );
			Assert.False( term.IsEquivalence );
			Assert.Equal( fields[4], term.Element.Scalars.Length.ToString( System.Globalization.CultureInfo.InvariantCulture ) );
			Assert.Equal( sequence, term.Element.Name );
			var equivalence = Assert.IsType<LocaleElementTerm>( Assert.Single( Bracket( profile, "[[=" + sequence + "=]]", extended ).Terms ) );
			Assert.True( equivalence.IsEquivalence );
			Assert.Same( term.Element, equivalence.Element );
			Assert.Equal( RegularExpressionDiagnosticCode.UnsupportedCollatingElement, Parse( profile, "[[." + fields[2] + ".]]", extended ).Diagnostic!.Code );
			count++;
		}
		Assert.Equal( data.SequenceCount, count );
	}

	[Theory]
	[MemberData( nameof( Languages ) )]
	public void PrimaryWeightsAreNotOrdinalOrderOrSimpleCase( string name ) {
		var data = CollationData.ForProfile( Profiles.Get( name ) );
		var e = data.Find( "e" )!;
		var accent = data.Find( "é" )!;
		Assert.Equal( e.PrimaryClass, accent.PrimaryClass );
		Assert.Equal( e.PrimaryClass, data.Find( "E" )!.PrimaryClass );
		Assert.NotEqual( e.Order, accent.Order );
		Assert.InRange( accent.Order, data.Find( "d" )!.Order, data.Find( "f" )!.Order );
		Assert.NotEqual( data.Find( "s" )!.PrimaryClass, data.Find( "ß" )!.PrimaryClass );
		Assert.Equal( data.Find( "ß" )!.PrimaryClass, data.Find( "ẞ" )!.PrimaryClass );
		Assert.Equal( name == "tr_TR.UTF-8", data.Find( "I" )!.PrimaryClass == data.Find( "ı" )!.PrimaryClass );
		Assert.Equal( name != "tr_TR.UTF-8", data.Find( "I" )!.PrimaryClass == data.Find( "i" )!.PrimaryClass );
		Assert.Null( data.Find( new Rune( 0x10ffff ) ) );
		Assert.Null( data.Find( "\ud800" ) );
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public void CzechRangesPreserveOriginalSequenceEndpoints( bool extended ) {
		var profile = Profiles.CsCzUtf8;
		var data = CollationData.ForProfile( profile );
		var equal = Assert.IsType<LocaleRangeTerm>( Assert.Single( Bracket( profile, "[[.ch.]-[.ch.]]", extended ).Terms ) );
		Assert.Same( equal.Start, equal.End );
		// The pinned *regex* order differs from general Czech string sorting:
		// the native ch-to-h range succeeds and the reverse fails.
		var mixed = Assert.IsType<LocaleRangeTerm>( Assert.Single( Bracket( profile, "[[.ch.]-h]", extended, true ).Terms ) );
		Assert.Same( data.Find( "ch" ), mixed.Start );
		Assert.Same( data.Find( "h" ), mixed.End );
		Assert.Equal( RegularExpressionDiagnosticCode.InvalidRange, Parse( profile, "[h-[.ch.]]", extended, true ).Diagnostic!.Code );
		Assert.Equal( RegularExpressionDiagnosticCode.InvalidRange, Parse( profile, "[z-a]", extended ).Diagnostic!.Code );
		var scalar = Assert.IsType<LocaleRangeTerm>( Assert.Single( Bracket( profile, "[d-f]", extended ).Terms ) );
		Assert.Same( data.Find( "d" ), scalar.Start );
		Assert.Same( data.Find( "f" ), scalar.End );
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public void OrdinaryListMembersRemainSeparateFromNamedTerms( bool extended ) {
		var node = Bracket( Profiles.CsCzUtf8, "[^ch[.ch.][=é=][:alpha:]]", extended );
		Assert.True( node.IsNegated );
		Assert.Equal( 5, node.Terms.Count );
		Assert.Equal( new Rune( 'c' ), Assert.IsType<BracketLiteralTerm>( node.Terms[0] ).Literal );
		Assert.Equal( new Rune( 'h' ), Assert.IsType<BracketLiteralTerm>( node.Terms[1] ).Literal );
		Assert.False( Assert.IsType<LocaleElementTerm>( node.Terms[2] ).IsEquivalence );
		Assert.True( Assert.IsType<LocaleElementTerm>( node.Terms[3] ).IsEquivalence );
		Assert.IsType<BracketCharacterClassTerm>( node.Terms[4] );
		Assert.Throws<NotSupportedException>( () => node.Match( null!, null! ) );
		Assert.False( node.IsSingleSuccessorNonCapturing );
	}

	[Theory]
	[InlineData( "[[.c-h.]]", RegularExpressionDiagnosticCode.UnsupportedCollatingElement, 1 )]
	[InlineData( "[[=unknown=]]", RegularExpressionDiagnosticCode.UnsupportedCollatingElement, 1 )]
	[InlineData( "[[..]]", RegularExpressionDiagnosticCode.UnsupportedCollatingElement, 1 )]
	[InlineData( "😀[[.unknown.]]", RegularExpressionDiagnosticCode.UnsupportedCollatingElement, 3 )]
	[InlineData( "😀[z-a]", RegularExpressionDiagnosticCode.InvalidRange, 2 )]
	[InlineData( "[a-[=e=]]", RegularExpressionDiagnosticCode.InvalidRange, 3 )]
	[InlineData( "[a-[:alpha:]]", RegularExpressionDiagnosticCode.InvalidRange, 3 )]
	[InlineData( "[[=e=]-z]", RegularExpressionDiagnosticCode.InvalidRange, 6 )]
	[InlineData( "[[.ch.", RegularExpressionDiagnosticCode.UnterminatedBracketExpression, 1 )]
	[InlineData( "[a-\U0010ffff]", RegularExpressionDiagnosticCode.InvalidRange, 3 )]
	[InlineData( "[\U0010ffff-z]", RegularExpressionDiagnosticCode.InvalidRange, 1 )]
	public void DiagnosticsUseOriginalUtf16Positions( string pattern, RegularExpressionDiagnosticCode code, int position ) {
		foreach ( var extended in new[] { false, true } ) {
			var parsed = Parse( Profiles.CsCzUtf8, pattern, extended );
			Assert.Null( parsed.Expression );
			Assert.Equal( code, parsed.Diagnostic!.Code );
			Assert.Equal( position, parsed.Diagnostic.PatternIndex );
		}
	}

	[Fact]
	public void MalformedPatternsAreRejectedBeforeLocaleParsing() {
		foreach ( var pattern in new[] { "😀" + '\0', "😀" + (char)0xd800 } ) {
			var parsed = Parse( Profiles.CsCzUtf8, pattern );
			Assert.Null( parsed.Expression );
			Assert.Equal( RegularExpressionDiagnosticCode.UnsupportedSyntax, parsed.Diagnostic!.Code );
			Assert.Equal( 2, parsed.Diagnostic.PatternIndex );
		}
	}

	[Fact]
	public void ParsingHonorsCancellationAndDoesNotEnablePublicMatching() {
		using var cancellation = new CancellationTokenSource();
		cancellation.Cancel();
		Assert.Throws<OperationCanceledException>( () => Parse( Profiles.CsCzUtf8, "[[.ch.]]", cancellationToken: cancellation.Token ) );
		Assert.Throws<NotSupportedException>( () => new Parser( "[[.ch.]]", new RegularExpressionOptions(), PosixCLocaleRegularExpressionCharacterClassProvider.Instance, default, collationProfile: Profiles.CsCzUtf8 ) );
		foreach ( var profile in new[] { Profiles.EnUsUtf8, Profiles.DeDeUtf8, Profiles.TrTrUtf8, Profiles.CsCzUtf8 } ) {
			var options = new Icod.Expressions.Posix.PosixRegularExpressionOptions { LocaleProfile = profile };
			Assert.Throws<NotSupportedException>( () => Bre.Provider.Default.Compile( "[[.ch.]]", options ) );
			Assert.Throws<NotSupportedException>( () => Ere.Provider.Default.Compile( "[[.ch.]]", options ) );
		}
	}
}
