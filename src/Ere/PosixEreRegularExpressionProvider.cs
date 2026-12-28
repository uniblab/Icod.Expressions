using Icod.CommandFramework.RegularExpressions;
using Icod.Expressions.Posix;

namespace Icod.Expressions.Ere;

/// <summary>Retains the original POSIX ERE entry point. New code can use <see cref="Provider"/>.</summary>
public sealed class PosixEreRegularExpressionProvider : IPosixRegularExpressionProvider {
	/// <summary>Gets the stateless C-locale ERE provider.</summary>
	public static PosixEreRegularExpressionProvider Default { get; } = new();

	/// <inheritdoc/>
	public RegularExpressionCompileResult Compile(
		string pattern, PosixRegularExpressionOptions? options = null, CancellationToken cancellationToken = default
	) => Provider.Default.Compile( pattern, options, cancellationToken );

	/// <inheritdoc/>
	public ValueTask<RegularExpressionCompileResult> CompileAsync(
		string pattern, PosixRegularExpressionOptions? options = null, CancellationToken cancellationToken = default
	) => Provider.Default.CompileAsync( pattern, options, cancellationToken );
}
