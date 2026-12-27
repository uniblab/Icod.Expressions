using Icod.CommandFramework.RegularExpressions;
using Icod.Expressions.Posix;

namespace Icod.Expressions.Bre;

/// <summary>Retains the original POSIX BRE entry point. New code can use <see cref="Provider"/>.</summary>
public sealed class PosixBreRegularExpressionProvider : IPosixRegularExpressionProvider {
	/// <summary>Gets the stateless C-locale BRE provider.</summary>
	public static PosixBreRegularExpressionProvider Default { get; } = new();

	/// <inheritdoc/>
	public RegularExpressionCompileResult Compile(
		string pattern, PosixRegularExpressionOptions? options = null, CancellationToken cancellationToken = default
	) => Provider.Default.Compile( pattern, options, cancellationToken );

	/// <inheritdoc/>
	public ValueTask<RegularExpressionCompileResult> CompileAsync(
		string pattern, PosixRegularExpressionOptions? options = null, CancellationToken cancellationToken = default
	) => Provider.Default.CompileAsync( pattern, options, cancellationToken );
}
