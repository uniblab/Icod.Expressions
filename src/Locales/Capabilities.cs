namespace Icod.Expressions.Locales;

/// <summary>Identifies the data and compilation surfaces available for a fixed locale profile.</summary>
[Flags]
public enum Capabilities {
	/// <summary>No qualified surface.</summary>
	None = 0,
	/// <summary>Exact scalar membership in the listed character classes.</summary>
	CharacterClasses = 1,
	/// <summary>Raw, directed, one-scalar upper and lower mappings.</summary>
	SimpleCaseMappings = 2,
	/// <summary>Symmetric transitive case families under the managed strict policy.</summary>
	CaseClosure = 4,
	/// <summary>Compilation through the strict BRE and ERE providers.</summary>
	StrictPosixMatching = 8,
	/// <summary>Compilation through the first-class GNU provider.</summary>
	GnuMatching = 16
}
