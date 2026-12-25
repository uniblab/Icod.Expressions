using Icod.CommandFramework.RegularExpressions;
using Icod.Expressions.Posix;

namespace Icod.Expressions.Bre;

/// <summary>Compiles the POSIX BRE grammar with C-locale classification and explicit managed limits.</summary>
public sealed class PosixBreRegularExpressionProvider : IPosixRegularExpressionProvider {
	/// <summary>Gets the stateless C-locale BRE provider.</summary>
	public static PosixBreRegularExpressionProvider Default { get; } = new();

	/// <inheritdoc/>
	public RegularExpressionCompileResult Compile(
		string pattern, PosixRegularExpressionOptions? options = null, CancellationToken cancellationToken = default
	) => PosixRegularExpressionCompiler.Compile( pattern, options, false, cancellationToken );

	/// <inheritdoc/>
	public ValueTask<RegularExpressionCompileResult> CompileAsync(
		string pattern, PosixRegularExpressionOptions? options = null, CancellationToken cancellationToken = default
	) => ValueTask.FromResult( Compile( pattern, options, cancellationToken ) );
}
