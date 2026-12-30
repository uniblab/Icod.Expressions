using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Icod.Expressions.Gnu;
using Icod.Expressions.Locales;
using Icod.Expressions.Posix;

namespace Icod.Expressions.PackageSmoke;

internal static class LocaleChecks {
	private const string SourceRevision = "74f59e9271cbb4071671e5a474e7d4f1622b186f";
	private const Capabilities Scalar = Capabilities.CharacterClasses | Capabilities.SimpleCaseMappings | Capabilities.CaseClosure;
	private sealed record Expected( Profile Profile, string Name, string Policy, Capabilities Capabilities,
		string? Alias = null, string? Artifact = null );

	// Keep expectations independent of both the package manifests and the flags on the loaded profiles.
	private static readonly Expected[] Catalog = [
		new( Profiles.C, "C", "c-v1", Scalar | Capabilities.StrictPosixMatching | Capabilities.GnuMatching, "POSIX" ),
		new( Profiles.CUtf8, "C.UTF-8", "c-utf8-v1", Scalar | Capabilities.StrictPosixMatching, "C.utf8" ),
		new( Profiles.EnUsUtf8, "en_US.UTF-8", "scalar-v1", Scalar, Artifact: "international.br" ),
		new( Profiles.DeDeUtf8, "de_DE.UTF-8", "scalar-v1", Scalar, Artifact: "international.br" ),
		new( Profiles.TrTrUtf8, "tr_TR.UTF-8", "scalar-v1", Scalar, Artifact: "turkish.br" ),
		new( Profiles.CsCzUtf8, "cs_CZ.UTF-8", "scalar-v1", Scalar, Artifact: "czech.br" )
	];

	internal static async Task VerifyAsync() {
		var directory = Path.Combine( AppContext.BaseDirectory, "locale-data" );
		using var inventory = File.OpenRead( Path.Combine( directory, "source-inventory.json" ) );
		var digest = Hash( inventory );
		inventory.Position = 0;
		var revision = JsonSerializer.Deserialize<JsonElement>( inventory ).GetProperty( "revision" ).GetString();
		Require( revision == SourceRevision, "Unexpected locale source revision." );
		Dictionary<string, JsonElement> ReadManifest( string file ) {
			var root = JsonSerializer.Deserialize<JsonElement>( File.ReadAllBytes( Path.Combine( directory, file ) ) );
			Require( root.GetProperty( "schemaVersion" ).GetInt32() == 1 &&
				root.GetProperty( "sourceRevision" ).GetString() == revision &&
				root.GetProperty( "sourceInventorySha256" ).GetString() == digest, $"Incorrect provenance in {file}." );
			return root.GetProperty( "entries" ).EnumerateArray().ToDictionary(
				row => row.GetProperty( "name" ).GetString()!, StringComparer.Ordinal );
		}

		var characters = ReadManifest( "character-data.json" );
		var collation = ReadManifest( "collation-data.json" );
		Require( Profiles.All.Count == Catalog.Length && characters.Count == Catalog.Length &&
			collation.Count == Catalog.Count( item => item.Artifact is not null ), "Unexpected locale catalog size." );
		var resources = typeof( Profile ).Assembly.GetManifestResourceNames()
			.Where( name => name.StartsWith( "LocaleCollation.", StringComparison.Ordinal ) ).ToHashSet( StringComparer.Ordinal );
		Require( resources.SetEquals( Catalog.Where( item => item.Artifact is not null )
			.Select( item => "LocaleCollation." + item.Artifact ) ), "Unexpected collation resources." );

		foreach ( var item in Catalog ) {
			VerifyProfile( item, characters[item.Name] );
			if ( item.Artifact is not null ) { VerifyCollation( item, collation[item.Name] ); }
			await VerifyStrictAsync( item, Bre.Provider.Default );
			await VerifyStrictAsync( item, Ere.Provider.Default );
			await VerifyStrictAsync( item, Bre.PosixBreRegularExpressionProvider.Default );
			await VerifyStrictAsync( item, Ere.PosixEreRegularExpressionProvider.Default );
			VerifyGnu( item );
		}
	}

	private static void VerifyProfile( Expected item, JsonElement row ) {
		var profile = item.Profile;
		var aliases = row.GetProperty( "aliases" ).EnumerateArray().Select( alias => alias.GetString() );
		Require( profile.Name == item.Name && Profiles.All.Contains( profile ) &&
			ReferenceEquals( Profiles.Get( item.Name ), profile ) && ReferenceEquals( Profiles.GetById( profile.Id ), profile ) &&
			aliases.SequenceEqual( item.Alias is null ? [] : new[] { item.Alias } ) &&
			(item.Alias is null || ReferenceEquals( Profiles.Get( item.Alias ), profile )), $"Catalog mismatch for {item.Name}." );
		Require( profile.Capabilities == item.Capabilities && row.GetProperty( "capabilities" ).GetInt32() == (int)item.Capabilities,
			$"Unexpected capabilities for {item.Name}." );
		Require( profile.SourceRevision == SourceRevision && profile.PolicyRevision == item.Policy &&
			row.GetProperty( "policyRevision" ).GetString() == item.Policy && row.GetProperty( "id" ).GetString() == profile.Id &&
			row.GetProperty( "dataRevision" ).GetString() == profile.DataRevision &&
			row.GetProperty( "unicodeVersion" ).GetString() == profile.UnicodeVersion &&
			row.GetProperty( "rawSha256" ).GetString() == profile.CharacterDataSha256 &&
			row.GetProperty( "caseClosureSha256" ).GetString() == profile.CaseClosureSha256,
			$"Profile metadata mismatch for {item.Name}." );
		var turkish = item.Name == "tr_TR.UTF-8";
		Require( profile.ToUpper( new Rune( 'i' ) ).Value == (turkish ? 0x130 : 'I') &&
			profile.ToLower( new Rune( 'I' ) ).Value == (turkish ? 0x131 : 'i') &&
			profile.AreCaseEquivalent( new Rune( 'I' ), new Rune( 'i' ) ) == !turkish &&
			profile.IsCharacterClass( new Rune( 0x1c89 ), "upper" ) == (item.Name != "C"),
			$"Character data mismatch for {item.Name}." );
	}

	private static void VerifyCollation( Expected item, JsonElement row ) {
		Require( row.GetProperty( "profileId" ).GetString() == item.Profile.Id &&
			row.GetProperty( "artifact" ).GetString() == item.Artifact, $"Collation identity mismatch for {item.Name}." );
		using var resource = typeof( Profile ).Assembly.GetManifestResourceStream( "LocaleCollation." + item.Artifact )!;
		Require( resource.Length == row.GetProperty( "compressedBytes" ).GetInt32() &&
			Hash( resource ) == row.GetProperty( "compressedSha256" ).GetString(),
			$"Compressed collation mismatch for {item.Name}." );
		resource.Position = 0;
		using var decompressed = new BrotliStream( resource, CompressionMode.Decompress );
		using var raw = new MemoryStream();
		decompressed.CopyTo( raw );
		raw.Position = 0;
		Require( raw.Length == row.GetProperty( "rawBytes" ).GetInt32() &&
			Hash( raw ) == row.GetProperty( "rawSha256" ).GetString(), $"Collation data mismatch for {item.Name}." );
	}

	private static async Task VerifyStrictAsync( Expected item, IPosixRegularExpressionProvider provider ) {
		var options = new PosixRegularExpressionOptions {
			Locale = item.Name == "C.UTF-8" ? Locale.C : Locale.CUtf8, LocaleProfile = item.Profile
		};
		if ( (item.Capabilities & Capabilities.StrictPosixMatching) != 0 ) {
			const string pattern = "^[[:alpha:]]$";
			var text = provider.Compile( pattern, options ).Expression!;
			var bytes = (await provider.CompileAsync( pattern, options )).Expression!;
			var accented = text.Match( "é" );
			var encoded = bytes.Match( "é"u8.ToArray() );
			Require( text.Match( "A" ).IsMatch && accented.IsSuccess && accented.IsMatch == (item.Name == "C.UTF-8") &&
				bytes.Match( "A"u8.ToArray() ).Match?.ByteLength == 1 &&
				encoded.IsSuccess && encoded.Match?.ByteLength == (item.Name == "C.UTF-8" ? 2 : null),
				$"{provider.GetType()} did not honor {item.Name}." );
			return;
		}
		// Configuration must fail before parsing, even for a malformed pattern.
		foreach ( var pattern in new[] { "a", "[a-z]", "[[.ch.]]", "[" } ) {
			foreach ( var asynchronous in new[] { false, true } ) {
				try {
					if ( asynchronous ) { await provider.CompileAsync( pattern, options ); }
					else { provider.Compile( pattern, options ); }
				} catch ( NotSupportedException ) { continue; }
				throw new InvalidOperationException( $"{provider.GetType()} accepted {item.Name} for '{pattern}', async={asynchronous}." );
			}
		}
	}

	private static void VerifyGnu( Expected item ) {
		if ( (item.Capabilities & Capabilities.GnuMatching) == 0 ) {
			try { GnuRegularExpressionProvider.ForLocale( item.Profile ); }
			catch ( NotSupportedException ) { return; }
			throw new InvalidOperationException( $"GNU accepted {item.Name}." );
		}
		var options = GnuRegexProfiles.PosixExtended with { IgnoreCase = true };
		var expression = GnuRegularExpressionProvider.ForLocale( item.Profile ).Compile( @"^\q$", options ).Expression!;
		Require( expression.Match( "Q" ).IsMatch && !expression.Match( "!" ).IsMatch, $"GNU folding failed for {item.Name}." );
	}

	private static string Hash( Stream data ) => Convert.ToHexString( SHA256.HashData( data ) ).ToLowerInvariant();

	private static void Require( bool condition, string message ) {
		if ( !condition ) { throw new InvalidOperationException( message ); }
	}
}
