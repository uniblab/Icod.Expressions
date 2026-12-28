using Icod.CommandFramework.RegularExpressions;
using Icod.Expressions.Internal.Text;

namespace Icod.Expressions.Internal.Matching;

/// <summary>
/// Searches an already decoded subject without preparing it again.
/// </summary>
internal interface IPreparedCompiledRegularExpression {
	/// <summary>
	/// Searches an already-prepared immutable string input.
	/// </summary>
	RegularExpressionMatchResult MatchPrepared(
		PreparedInput input,
		RegularExpressionMatchOptions? options = null,
		CancellationToken cancellationToken = default
	);

	/// <summary>
	/// Searches an already-prepared immutable authoritative-byte input.
	/// </summary>
	RegularExpressionByteMatchResult MatchPrepared(
		PreparedInput input,
		RegularExpressionByteMatchOptions? options = null,
		CancellationToken cancellationToken = default
	);
}
