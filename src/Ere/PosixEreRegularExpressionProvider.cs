using Icod.CommandFramework.RegularExpressions;
using Icod.Expressions.Posix;

namespace Icod.Expressions.Ere;

/// <summary>Retains the original POSIX ERE entry point. New code can use <see cref="Provider"/>.</summary>
public sealed class PosixEreRegularExpressionProvider : IPosixRegularExpressionProvider {
	/// <summary>Gets the stateless ERE provider.</summary>
	public static PosixEreRegularExpressionProvider Default { get; } = new();

	/// <summary>Compiles a strict POSIX extended regular expression.</summary>
	/// <param name="pattern">The pattern text.</param>
	/// <param name="options">Locale, matching flags and work limits. The default locale is C.</param>
	/// <param name="cancellationToken">A token that can cancel compilation.</param>
	/// <returns>A reusable expression on success or a diagnostic for an invalid pattern.</returns>
	/// <exception cref="OperationCanceledException">Cancellation was requested.</exception>
	public RegularExpressionCompileResult Compile(
		string pattern, PosixRegularExpressionOptions? options = null, CancellationToken cancellationToken = default
	) => Provider.Default.Compile( pattern, options, cancellationToken );

	/// <summary>Compiles a strict POSIX extended regular expression without offloading work to the thread pool.</summary>
	/// <param name="pattern">The pattern text.</param>
	/// <param name="options">Locale, matching flags and work limits. The default locale is C.</param>
	/// <param name="cancellationToken">A token that can cancel compilation.</param>
	/// <returns>A reusable expression on success or a diagnostic for an invalid pattern.</returns>
	/// <exception cref="OperationCanceledException">Cancellation was requested.</exception>
	public ValueTask<RegularExpressionCompileResult> CompileAsync(
		string pattern, PosixRegularExpressionOptions? options = null, CancellationToken cancellationToken = default
	) => Provider.Default.CompileAsync( pattern, options, cancellationToken );
}
