namespace Icod.Expressions.Posix;

/// <summary>Controls compilation and matching for the strict POSIX providers.</summary>
public sealed record PosixRegularExpressionOptions {
	/// <summary>Gets the locale used for classes, case and collation. Defaults to C. Byte decoding is selected separately.</summary>
	public Locale Locale { get; init; } = Locale.C;

	/// <summary>Gets an explicit immutable profile. When non-null, it overrides the validated Locale enum fallback. Data-only profiles cannot compile patterns.</summary>
	public Locales.Profile? LocaleProfile { get; init; }

	/// <summary>Gets whether comparisons ignore case under the selected locale.</summary>
	public bool IgnoreCase { get; init; }

	/// <summary>Gets whether LF supplies additional line boundaries and is excluded by dot and negated lists.</summary>
	public bool NewLineSensitive { get; init; }

	/// <summary>Gets whether numbered captures are omitted from results. Whole-match data, compiled capture counts and internal capture state remain available.</summary>
	public bool SuppressCaptures { get; init; }

	/// <summary>Gets whether ERE repetitions default to shortest matching and a question-mark modifier selects longest matching. Ignored for BRE.</summary>
	public bool Minimal { get; init; }

	/// <summary>Gets the maximum permitted syntax nesting depth.</summary>
	public int MaximumNestingDepth { get; init; } = 256;

	/// <summary>Gets the per-search matching-state and history-work limit. Limits below <see cref="Int32.MaxValue"/> charge every attempted starting position.</summary>
	public int MaximumMatchStates { get; init; } = int.MaxValue;
}
