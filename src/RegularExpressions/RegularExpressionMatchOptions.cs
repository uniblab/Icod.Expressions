namespace Icod.CommandFramework.RegularExpressions;

/// <summary>Controls one search of a compiled regular expression.</summary>
public sealed record RegularExpressionMatchOptions {
	/// <summary>Gets or initializes the zero-based UTF-16 index at which searching begins.</summary>
	public int StartIndex { get; init; }

	/// <summary>Gets or initializes whether matching is attempted only at <see cref="StartIndex"/>.</summary>
	public bool RequireMatchAtStart { get; init; }

	/// <summary>Gets or initializes whether the start of the subject is excluded as a line beginning for ^. Internal line boundaries remain eligible.</summary>
	public bool NotBeginningOfLine { get; init; }

	/// <summary>Gets or initializes whether the end of the subject is excluded as a line ending for $. Internal line boundaries remain eligible.</summary>
	public bool NotEndOfLine { get; init; }
}
