using Icod.CommandFramework.RegularExpressions;

namespace Icod.Expressions.Posix;

/// <summary>Compiles a separately selected POSIX grammar with an explicit locale option and C as the default.</summary>
public interface IPosixRegularExpressionProvider {
	/// <summary>Compiles a pattern with POSIX-specific options and controlled diagnostics.</summary>
	RegularExpressionCompileResult Compile(
		string pattern, PosixRegularExpressionOptions? options = null, CancellationToken cancellationToken = default
	);

	/// <summary>Compiles without offloading CPU work to the thread pool.</summary>
	ValueTask<RegularExpressionCompileResult> CompileAsync(
		string pattern, PosixRegularExpressionOptions? options = null, CancellationToken cancellationToken = default
	);
}
