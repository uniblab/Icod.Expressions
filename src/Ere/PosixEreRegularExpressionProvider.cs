using Icod.CommandFramework.RegularExpressions;
using Icod.Expressions.Posix;

namespace Icod.Expressions.Ere;

/// <summary>Compiles the POSIX ERE grammar with context-independent anchors and C-locale classification.</summary>
public sealed class PosixEreRegularExpressionProvider : IPosixRegularExpressionProvider {
	/// <summary>Gets the stateless C-locale ERE provider.</summary>
	public static PosixEreRegularExpressionProvider Default { get; } = new();

	/// <inheritdoc/>
	public RegularExpressionCompileResult Compile(
		string pattern, PosixRegularExpressionOptions? options = null, CancellationToken cancellationToken = default
	) => PosixRegularExpressionCompiler.Compile( pattern, options, true, cancellationToken );

	/// <inheritdoc/>
	public ValueTask<RegularExpressionCompileResult> CompileAsync(
		string pattern, PosixRegularExpressionOptions? options = null, CancellationToken cancellationToken = default
	) => ValueTask.FromResult( Compile( pattern, options, cancellationToken ) );
}
