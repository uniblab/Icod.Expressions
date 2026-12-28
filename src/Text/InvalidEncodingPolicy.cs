namespace Icod.CommandFramework.Text;

/// <summary>Specifies how the matcher handles malformed UTF-8.</summary>
public enum InvalidEncodingPolicy {
	/// <summary>Preserves each invalid byte as an opaque unit, distinct from every valid Unicode scalar.</summary>
	PreserveBytes,
	/// <summary>Returns U+FFFD for each invalid source byte while retaining the original source bytes.</summary>
	Replace,
	/// <summary>Throws <see cref="System.Text.DecoderFallbackException"/> at the first invalid source byte.</summary>
	Throw
}
