using Icod.CommandFramework.RegularExpressions;

namespace Icod.Expressions.Gnu;

/// <summary>Compiles independently configured GNU regular expressions with leftmost-longest matching and source-preserving results.</summary>
public interface IGnuRegularExpressionProvider {
	/// <summary>Compiles a GNU pattern. Null options select the pinned PosixBasic configuration.</summary>
	/// <param name="pattern">The original pattern.</param>
	/// <param name="options">Independent GNU language and execution policies.</param>
	/// <param name="cancellationToken">Cancels compilation.</param>
	/// <returns>A compiled expression or controlled diagnostic.</returns>
	RegularExpressionCompileResult Compile( string pattern, GnuRegexOptions? options = null, CancellationToken cancellationToken = default );

	/// <summary>Compiles with the same semantics without offloading work to a thread pool.</summary>
	/// <param name="pattern">The original pattern.</param>
	/// <param name="options">Independent GNU language and execution policies.</param>
	/// <param name="cancellationToken">Cancels compilation.</param>
	/// <returns>A compiled expression or controlled diagnostic.</returns>
	ValueTask<RegularExpressionCompileResult> CompileAsync( string pattern, GnuRegexOptions? options = null, CancellationToken cancellationToken = default );
}
