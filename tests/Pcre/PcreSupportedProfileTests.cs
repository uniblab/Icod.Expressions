using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Icod.Expressions.Pcre;
using PCRE;
using Xunit;

namespace Icod.Expressions.Tests.Pcre;

public sealed class PcreSupportedProfileTests {
	private static readonly JsonElement Freeze = Load();

	[Fact]
	public void CompleteMatchFreezeNamesItsReferenceAndInternalDeliveryScope() {
		Assert.Equal( 1, Freeze.GetProperty( "schema" ).GetInt32() );
		Assert.Equal( "complete-single-match-v1", Freeze.GetProperty( "profile" ).GetString() );
		Assert.Equal( "ae0afd52692015dacfe810a5b02183c31ef91580", Freeze.GetProperty( "reviewBase" ).GetString() );
		var reference = Freeze.GetProperty( "reference" );
		Assert.Equal( "PCRE.NET", reference.GetProperty( "package" ).GetString() );
		Assert.Equal( "1.6.0", reference.GetProperty( "packageVersion" ).GetString() );
		Assert.Equal( "PCRE2", reference.GetProperty( "engine" ).GetString() );
		Assert.Equal( "10.48", reference.GetProperty( "engineVersion" ).GetString() );
		Assert.Equal( "17.0.0", reference.GetProperty( "unicodeVersion" ).GetString() );
		Assert.False( Freeze.GetProperty( "publicPcre" ).GetBoolean() );
		Assert.Equal( new[] { "complete-single-match" }, Freeze.GetProperty( "operations" ).EnumerateArray().Select( value => value.GetString() ) );
	}

	[Fact]
	public void SourceDecisionsCannotChangeWithoutReviewingTheFreeze() {
		var rows = PcreFourModeAdmissionCases.All;
		var catalog = Freeze.GetProperty( "sourceCatalog" );
		Assert.Equal( catalog.GetProperty( "rows" ).GetInt32(), rows.Count );
		Assert.Equal( catalog.GetProperty( "sha256" ).GetString(), Hash( rows.Select( row => String.Join( "|",
			row.Id, row.Family, Hex( row.Pattern ), Hex( row.Subject ), row.Expected, row.NativeModes,
			row.Ucp ? "1" : "0", row.Alt ? "1" : "0", row.AllowReset ? "1" : "0" ) ) ) );
	}

	[Fact]
	public void CallerBindingsAndOwningEvidenceCannotChangeWithoutReviewingTheFreeze() {
		var rows = PcreFourModeOptionCases.All;
		var catalog = Freeze.GetProperty( "callerCatalog" );
		Assert.Equal( catalog.GetProperty( "rows" ).GetInt32(), rows.Count );
		Assert.Equal( catalog.GetProperty( "sha256" ).GetString(), Hash( rows.Select( row =>
			String.Join( "|", row.ByteMember, row.WordMember, row.Evidence, row.Note ) ) ) );
	}

	[Theory]
	[InlineData( 0, "raw8", "byte", false )]
	[InlineData( 1, "utf8", "byte", true )]
	[InlineData( 2, "raw16", "utf16-unit", false )]
	[InlineData( 3, "utf16", "utf16-unit", true )]
	public void EachProfileRetainsItsOriginalUnitsAndExplicitAdmissionDecisions( int mode, string id, string unit, bool utf ) {
		var profiles = Freeze.GetProperty( "profiles" ).EnumerateArray().ToArray(); Assert.Equal( 4, profiles.Length );
		var profile = profiles[mode];
		Assert.Equal( mode, profile.GetProperty( "mode" ).GetInt32() );
		Assert.Equal( id, profile.GetProperty( "id" ).GetString() );
		Assert.Equal( unit, profile.GetProperty( "unit" ).GetString() );
		Assert.Equal( utf, profile.GetProperty( "strictUtf" ).GetBoolean() );
		var rows = PcreFourModeAdmissionCases.All;
		Assert.Equal( profile.GetProperty( "supported" ).GetInt32(), rows.Count( row => row.Expected.Split( ' ' )[mode] == "S" ) );
		Assert.Equal( profile.GetProperty( "deferred" ).GetInt32(), rows.Count( row => row.Expected.Split( ' ' )[mode] != "S" && row.NativeModes[mode] == 'Y' ) );
		Assert.Equal( profile.GetProperty( "rejected" ).GetInt32(), rows.Count( row => row.NativeModes[mode] == 'N' ) );
	}

	public static IEnumerable<object[]> AsciiCases() {
		var rows = new (string Id, int AsciiByte, int ScalarBytes, bool Restricted)[] {
			("scope-a", 2, 2, true), ("scope-aD", 2, 2, true), ("scope-aS", 3, 3, true),
			("scope-aW", 2, 2, true), ("scope-aP", 2, 2, true), ("scope-aT", 3, 3, true),
			("ucp-word-control", 2, 2, false), ("ucp-digit-control", 2, 2, false),
			("ucp-space-control", 3, 3, false), ("ucp-alpha-control", 2, 2, false),
			("ucp-xdigit-control", 3, 3, false), ("ucp-reset-control", 2, 2, true)
		};
		foreach ( var row in rows ) {
			foreach ( var mode in Enumerable.Range( 0, 4 ) ) {
				var rawByteUnicode = mode == 0 && row.Id is "ucp-word-control" or "ucp-alpha-control";
				var rawByteAscii = mode == 0 && !rawByteUnicode;
				var start = row.Restricted || rawByteAscii ? mode < 2 ? row.AsciiByte : 1 : 0;
				var length = !row.Restricted && mode == 1 ? row.ScalarBytes : 1;
				yield return new object[] { row.Id, mode, FormattableString.Invariant( $"{start}:{length},{start}:{length}" ) };
			}
		}
	}

	[Theory]
	[MemberData( nameof( AsciiCases ) )]
	public void AsciiRepresentativesExerciseClassesAndTheirUcpControls( string id, int mode, string expected ) {
		var row = PcreFourModeAdmissionCases.All.Single( value => value.Id == id ); Assert.True( row.Ucp );
		var utf = ( mode & 1 ) != 0;
		if ( mode < 2 ) {
			var bytes = Encoding.UTF8.GetBytes( row.Subject );
			var native = new PcreRegex8Bit( Encoding.UTF8.GetBytes( row.Pattern ), utf ? Encoding.UTF8 : Encoding.Latin1,
				new PcreRegexSettings { Options = PcreOptions.Compiled | PcreOptions.Ucp | ( utf ? PcreOptions.Utf : PcreOptions.None ) } ).Match( bytes );
			Assert.True( native.Success );
			var nativeSpans = new List<string>();
			for ( var index = 0; index < native.Groups.Count; index++ ) { var group = native.Groups[index]; nativeSpans.Add( FormattableString.Invariant( $"{group.Index}:{group.EndIndex - group.Index}" ) ); }
			Assert.Equal( expected, String.Join( ",", nativeSpans ) );
			var compiled = PcreByteCompiler.Compile( Encoding.UTF8.GetBytes( row.Pattern ), new() { Utf8 = utf, Ucp = true } ); Assert.True( compiled.IsSuccess );
			var actual = compiled.Pattern!.Match( bytes ); Assert.True( actual.IsSuccess ); Assert.NotNull( actual.Match );
			Assert.Equal( expected, String.Join( ",", actual.Match.Captures.Select( capture => capture is { } value
				? FormattableString.Invariant( $"{value.ByteIndex}:{value.ByteLength}" ) : "-" ) ) );
		} else {
			var native = PcreNative16Oracle.ExecuteSequence( Words( row.Pattern ), Words( row.Subject ), utf, 0, ucp: true ); Assert.Equal( "M", native.Kind ); Assert.Equal( expected, native.Captures );
			var compiled = PcreWordSequenceCompiler.CompileSequence( row.Pattern.AsMemory(), new() { Utf16 = utf, Ucp = true } ); Assert.True( compiled.IsSuccess );
			var actual = compiled.Pattern!.Match( row.Subject.AsMemory() ); Assert.True( actual.IsSuccess ); Assert.NotNull( actual.Match );
			Assert.Equal( expected, String.Join( ",", actual.Match.Captures.Select( capture => capture is { } value
				? FormattableString.Invariant( $"{value.CodeUnitIndex}:{value.CodeUnitLength}" ) : "-" ) ) );
		}
	}

	private static JsonElement Load() {
		using var stream = typeof( PcreSupportedProfileTests ).Assembly.GetManifestResourceStream( "Icod.Expressions.Tests.Pcre.SupportedProfiles.json" )!;
		using var document = JsonDocument.Parse( stream ); return document.RootElement.Clone();
	}
	// v1 canonical rows: ordered fields separated by |, rows by LF, final LF; word text is four-hex-digit original units.
	private static string Hash( IEnumerable<string> rows ) => Convert.ToHexString( SHA256.HashData( Encoding.UTF8.GetBytes( String.Concat( String.Join( "\n", rows ), "\n" ) ) ) );
	private static string Hex( string text ) => String.Concat( text.Select( unit => ( (int)unit ).ToString( "X4", CultureInfo.InvariantCulture ) ) );
	private static ushort[] Words( string text ) => text.Select( unit => (ushort)unit ).ToArray();
}
