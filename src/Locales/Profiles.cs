using Icod.Expressions.Internal.Locales;

namespace Icod.Expressions.Locales;

/// <summary>Provides a finite catalog of immutable profiles. Lookups never consult host locale names or current culture.</summary>
public static class Profiles {
	/// <summary>Gets invariant ASCII C, qualified for strict and GNU matching.</summary>
	public static Profile C { get; } = new( "C", DataKind.Ascii, "c-v1", Capabilities.StrictPosixMatching | Capabilities.GnuMatching );
	/// <summary>Gets the existing managed C.UTF-8 policy, qualified for strict matching.</summary>
	public static Profile CUtf8 { get; } = new( "C.UTF-8", DataKind.International, "c-utf8-v1", Capabilities.StrictPosixMatching );
	/// <summary>Gets pinned en_US.UTF-8 character data; pattern compilation remains unavailable.</summary>
	public static Profile EnUsUtf8 { get; } = new( "en_US.UTF-8", DataKind.International, "scalar-v1", Capabilities.None );
	/// <summary>Gets pinned tr_TR.UTF-8 character data; pattern compilation remains unavailable.</summary>
	public static Profile TrTrUtf8 { get; } = new( "tr_TR.UTF-8", DataKind.Turkish, "scalar-v1", Capabilities.None );
	/// <summary>Gets pinned de_DE.UTF-8 character data; pattern compilation remains unavailable.</summary>
	public static Profile DeDeUtf8 { get; } = new( "de_DE.UTF-8", DataKind.International, "scalar-v1", Capabilities.None );
	/// <summary>Gets pinned cs_CZ.UTF-8 character data; pattern compilation remains unavailable.</summary>
	public static Profile CsCzUtf8 { get; } = new( "cs_CZ.UTF-8", DataKind.International, "scalar-v1", Capabilities.None );
	/// <summary>Gets the immutable catalog, including profiles whose current capabilities are data only.</summary>
	public static IReadOnlyList<Profile> All { get; } = Array.AsReadOnly( new[] { C, CUtf8, EnUsUtf8, TrTrUtf8, DeDeUtf8, CsCzUtf8 } );

	/// <summary>Resolves an exact canonical name. POSIX aliases C and C.utf8 aliases C.UTF-8. Other spellings are rejected.</summary>
	public static Profile Get( string name ) {
		ArgumentNullException.ThrowIfNull( name );
		if ( name == "POSIX" ) { return C; }
		if ( name == "C.utf8" ) { return CUtf8; }
		foreach ( var profile in All ) {
			if ( String.Equals( profile.Name, name, StringComparison.Ordinal ) ) { return profile; }
		}
		throw new ArgumentException( "Unknown locale name or unsupported codeset/modifier.", nameof( name ) );
	}
	/// <summary>Resolves an exact versioned identity. Unknown versions are rejected without fallback.</summary>
	public static Profile GetById( string id ) {
		ArgumentNullException.ThrowIfNull( id );
		foreach ( var profile in All ) {
			if ( String.Equals( profile.Id, id, StringComparison.Ordinal ) ) { return profile; }
		}
		throw new ArgumentException( "Unknown locale profile identity or version.", nameof( id ) );
	}
}
