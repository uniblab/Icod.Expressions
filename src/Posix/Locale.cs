namespace Icod.Expressions.Posix;

/// <summary>Selects a fixed character and collation policy when compiling a strict BRE or ERE.</summary>
public enum Locale {
	/// <summary>Invariant C with ASCII classes and case mappings. This is the default.</summary>
	C = 0,

	/// <summary>C.UTF-8 with glibc 2.41 character data, single-scalar case closure and code-point order.</summary>
	CUtf8 = 1
}
