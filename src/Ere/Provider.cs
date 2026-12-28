using Icod.CommandFramework.RegularExpressions;
using Icod.Expressions.Internal.Posix;
using Icod.Expressions.Posix;

namespace Icod.Expressions.Ere;

/// <summary>Compiles the POSIX ERE grammar with context-independent anchors and C-locale classification.</summary>
public sealed class Provider : IPosixRegularExpressionProvider {
	/// <summary>Gets the stateless C-locale ERE provider.</summary>
	public static Provider Default { get; } = new();

	/// <inheritdoc/>
	public RegularExpressionCompileResult Compile(
		string pattern, PosixRegularExpressionOptions? options = null, CancellationToken cancellationToken = default
	) => Compiler.Compile( pattern, options, extended: true, cancellationToken );

	/// <inheritdoc/>
	public ValueTask<RegularExpressionCompileResult> CompileAsync(
		string pattern, PosixRegularExpressionOptions? options = null, CancellationToken cancellationToken = default
	) => ValueTask.FromResult( Compile( pattern, options, cancellationToken ) );
}
