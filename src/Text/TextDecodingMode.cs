namespace Icod.CommandFramework.Text;

/// <summary>Specifies how the matcher interprets source bytes.</summary>
public enum TextDecodingMode {
	/// <summary>Treats each byte as an independent value from U+0000 through U+00FF.</summary>
	Bytes,
	/// <summary>Decodes well-formed UTF-8 into Unicode scalars while applying an explicit invalid-input policy.</summary>
	Utf8
}
