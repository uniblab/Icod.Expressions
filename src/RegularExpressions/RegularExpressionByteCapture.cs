namespace Icod.CommandFramework.RegularExpressions;

/// <summary>Represents one participating or nonparticipating byte-preserving subexpression.</summary>
/// <remarks>Engine-produced successful captures have complete source bounds and the exact captured source bytes.
/// A participating empty capture has zero length at its source position. A nonparticipating capture has byte index -1,
/// length zero and empty memory. GNU providers normalize enclosing captures to complete spans.</remarks>
/// <param name="Success">Whether the subexpression participated in the selected match.</param>
/// <param name="ByteIndex">The zero-based source-byte offset, or -1 when the subexpression did not participate.</param>
/// <param name="ByteLength">The source-byte capture length.</param>
/// <param name="Value">The exact captured source bytes, or an empty memory region when the subexpression did not participate.</param>
public sealed record RegularExpressionByteCapture(
	bool Success,
	int ByteIndex,
	int ByteLength,
	ReadOnlyMemory<byte> Value
);
