using Icod.CommandFramework.RegularExpressions;
using Icod.Expressions.Internal.Posix;
using Icod.Expressions.Posix;

namespace Icod.Expressions.Ere;

/// <summary>Compiles the POSIX ERE grammar with context-independent anchors and selectable classification.</summary>
public sealed class Provider : IPosixRegularExpressionProvider {
	/// <summary>Gets the stateless ERE provider.</summary>
	public static Provider Default { get; } = new();

	/// <summary>Compiles a strict POSIX extended regular expression.</summary>
	/// <param name="pattern">The pattern text.</param>
	/// <param name="options">Locale, matching flags and work limits. The default locale is C.</param>
	/// <param name="cancellationToken">A token that can cancel compilation.</param>
	/// <returns>A reusable expression on success or a diagnostic for an invalid pattern.</returns>
	/// <exception cref="OperationCanceledException">Cancellation was requested.</exception>
	public RegularExpressionCompileResult Compile(
		string pattern, PosixRegularExpressionOptions? options = null, CancellationToken cancellationToken = default
	) => Compiler.Compile( pattern, options, extended: true, cancellationToken );

	/// <summary>Compiles a strict POSIX extended regular expression without offloading work to the thread pool.</summary>
	/// <param name="pattern">The pattern text.</param>
	/// <param name="options">Locale, matching flags and work limits. The default locale is C.</param>
	/// <param name="cancellationToken">A token that can cancel compilation.</param>
	/// <returns>A reusable expression on success or a diagnostic for an invalid pattern.</returns>
	/// <exception cref="OperationCanceledException">Cancellation was requested.</exception>
	public ValueTask<RegularExpressionCompileResult> CompileAsync(
		string pattern, PosixRegularExpressionOptions? options = null, CancellationToken cancellationToken = default
	) => ValueTask.FromResult( Compile( pattern, options, cancellationToken ) );
}
