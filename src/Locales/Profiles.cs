using Icod.Expressions.Internal.Locales;

namespace Icod.Expressions.Locales;

/// <summary>Provides a finite catalog of immutable profiles. Lookups never consult host locale names or current culture.</summary>
public static class Profiles {
	/// <summary>Gets invariant ASCII C, qualified for strict and GNU matching.</summary>
	public static Profile C { get; } = new( "C", DataKind.Ascii, "c-v1", Capabilities.StrictPosixMatching | Capabilities.GnuMatching );
	/// <summary>Gets pinned C.UTF-8 with distinct strict POSIX and GNU matching policies.</summary>
	public static Profile CUtf8 { get; } = new( "C.UTF-8", DataKind.International, "c-utf8-v2", Capabilities.StrictPosixMatching | Capabilities.GnuMatching );
	/// <summary>Gets pinned en_US.UTF-8 for strict and GNU matching.</summary>
	public static Profile EnUsUtf8 { get; } = Language( "en_US.UTF-8", DataKind.International );
	/// <summary>Gets pinned tr_TR.UTF-8 for strict and GNU matching, with separate dotted and dotless I families.</summary>
	public static Profile TrTrUtf8 { get; } = Language( "tr_TR.UTF-8", DataKind.Turkish );
	/// <summary>Gets pinned de_DE.UTF-8 for strict and GNU matching.</summary>
	public static Profile DeDeUtf8 { get; } = Language( "de_DE.UTF-8", DataKind.International );
	/// <summary>Gets pinned cs_CZ.UTF-8 for strict and GNU matching, including Czech ch collating elements.</summary>
	public static Profile CsCzUtf8 { get; } = Language( "cs_CZ.UTF-8", DataKind.International );
	/// <summary>Gets one current profile per canonical name. Earlier versions can be resolved by exact ID.</summary>
	public static IReadOnlyList<Profile> All { get; } = Array.AsReadOnly( new[] { C, CUtf8, EnUsUtf8, TrTrUtf8, DeDeUtf8, CsCzUtf8 } );

	private static Profile Language( string name, DataKind kind ) =>
		new( name, kind, "posix-gnu-v1", Capabilities.StrictPosixMatching | Capabilities.GnuMatching );

	// Earlier IDs retain their original capabilities even when name lookup moves forward.
	private static readonly Profile[] Previous = [
		new( CUtf8.Name, DataKind.International, "c-utf8-v1", Capabilities.StrictPosixMatching ),
		new( EnUsUtf8.Name, DataKind.International, "scalar-v1", Capabilities.None ),
		new( TrTrUtf8.Name, DataKind.Turkish, "scalar-v1", Capabilities.None ),
		new( DeDeUtf8.Name, DataKind.International, "scalar-v1", Capabilities.None ),
		new( CsCzUtf8.Name, DataKind.International, "scalar-v1", Capabilities.None )
	];

	/// <summary>Looks up the current profile by an exact, case-sensitive name.</summary>
	/// <param name="name">A canonical name or the alias <c>POSIX</c> for C or <c>C.utf8</c> for C.UTF-8.</param>
	/// <returns>The current profile. Use <see cref="GetById"/> to select a saved version.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="name"/> is null.</exception>
	/// <exception cref="ArgumentException">The catalog does not recognize the spelling.</exception>
	public static Profile Get( string name ) {
		ArgumentNullException.ThrowIfNull( name );
		if ( name == "POSIX" ) { return C; }
		if ( name == "C.utf8" ) { return CUtf8; }
		foreach ( var profile in All ) {
			if ( String.Equals( profile.Name, name, StringComparison.Ordinal ) ) { return profile; }
		}
		throw new ArgumentException( "Unknown locale name or unsupported codeset/modifier.", nameof( name ) );
	}
	/// <summary>Looks up a specific version of a locale profile.</summary>
	/// <param name="id">The complete, case-sensitive <see cref="Profile.Id"/> saved with a pattern.</param>
	/// <returns>The requested profile, including its original <see cref="Profile.Capabilities"/>.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="id"/> is null.</exception>
	/// <exception cref="ArgumentException">The catalog does not recognize this name and version.</exception>
	public static Profile GetById( string id ) {
		ArgumentNullException.ThrowIfNull( id );
		foreach ( var profile in All ) {
			if ( String.Equals( profile.Id, id, StringComparison.Ordinal ) ) { return profile; }
		}
		foreach ( var profile in Previous ) {
			if ( String.Equals( profile.Id, id, StringComparison.Ordinal ) ) { return profile; }
		}
		throw new ArgumentException( "Unknown locale profile identity or version.", nameof( id ) );
	}
}
