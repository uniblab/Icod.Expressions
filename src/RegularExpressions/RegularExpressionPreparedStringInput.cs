using Icod.Expressions.Internal.Text;

namespace Icod.CommandFramework.RegularExpressions;

/// <summary>Represents a string decoded once for repeated regular-expression searches.</summary>
/// <remarks>
/// The prepared input retains the immutable source string and its decoded units.
/// It can be shared by concurrent searches and by expressions with different grammars or locales.
/// Search positions, match lengths and capture offsets remain in UTF-16 code units.
/// </remarks>
public sealed class RegularExpressionPreparedStringInput {
	private RegularExpressionPreparedStringInput( PreparedInput prepared ) {
		Prepared = prepared;
	}

	/// <summary>Gets the length of the original string in UTF-16 code units.</summary>
	public int Length => Source.Length;

	/// <summary>Decodes a string and records the original UTF-16 boundaries for later searches.</summary>
	/// <param name="source">The string to retain and search.</param>
	/// <param name="cancellationToken">A token that can cancel decoding.</param>
	/// <returns>An immutable prepared input with no search position or match state.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="source"/> is null.</exception>
	/// <exception cref="OperationCanceledException">Cancellation was requested.</exception>
	public static RegularExpressionPreparedStringInput Prepare(
		string source,
		CancellationToken cancellationToken = default
	) => new( PreparedInput.Prepare( source, cancellationToken ) );

	internal PreparedInput Prepared { get; }
	internal string Source => Prepared.Decoded.TextSource!;
}
