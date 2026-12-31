using Icod.CommandFramework.RegularExpressions;

namespace Icod.Expressions.Posix;

/// <summary>Compiles a separately selected POSIX grammar with an explicit locale option and C as the default.</summary>
public interface IPosixRegularExpressionProvider {
	/// <summary>Compiles a pattern with POSIX-specific options and controlled diagnostics.</summary>
	/// <param name="pattern">The pattern in the provider's basic or extended grammar.</param>
	/// <param name="options">Locale, matching flags and work limits. The default locale is C.</param>
	/// <param name="cancellationToken">A token that can cancel compilation.</param>
	/// <returns>A reusable expression on success or a diagnostic for an invalid pattern.</returns>
	RegularExpressionCompileResult Compile(
		string pattern, PosixRegularExpressionOptions? options = null, CancellationToken cancellationToken = default
	);

	/// <summary>Compiles without offloading CPU work to the thread pool.</summary>
	/// <param name="pattern">The pattern in the provider's basic or extended grammar.</param>
	/// <param name="options">Locale, matching flags and work limits. The default locale is C.</param>
	/// <param name="cancellationToken">A token that can cancel compilation.</param>
	/// <returns>A reusable expression on success or a diagnostic for an invalid pattern.</returns>
	ValueTask<RegularExpressionCompileResult> CompileAsync(
		string pattern, PosixRegularExpressionOptions? options = null, CancellationToken cancellationToken = default
	);
}
