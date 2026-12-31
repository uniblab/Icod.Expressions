using Icod.Expressions.Internal.Matching;

namespace Icod.CommandFramework.RegularExpressions;

/// <summary>Provides searches of an immutable prepared string.</summary>
/// <remarks>
/// Built-in expressions reuse the decoded input. Other implementations receive the
/// original string, search options and cancellation token through their string overloads.
/// </remarks>
public static class CompiledRegularExpressionPreparedStringInputExtensions {
	/// <summary>Searches a prepared string using the compiled expression's selection rules.</summary>
	/// <param name="expression">The compiled regular expression.</param>
	/// <param name="input">The prepared string.</param>
	/// <param name="options">Search position and boundary flags for this call.</param>
	/// <param name="cancellationToken">A token that can cancel this search.</param>
	/// <returns>The search result with positions in the original UTF-16 string.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="expression"/> or <paramref name="input"/> is null.</exception>
	/// <exception cref="OperationCanceledException">Cancellation was requested.</exception>
	public static RegularExpressionMatchResult Match(
		this ICompiledRegularExpression expression,
		RegularExpressionPreparedStringInput input,
		RegularExpressionMatchOptions? options = null,
		CancellationToken cancellationToken = default
	) {
		ArgumentNullException.ThrowIfNull( expression );
		ArgumentNullException.ThrowIfNull( input );
		return expression is IPreparedCompiledRegularExpression prepared
			? prepared.MatchPrepared( input.Prepared, options, cancellationToken )
			: expression.Match( input.Source, options, cancellationToken );
	}

	/// <summary>Searches a prepared string asynchronously. Built-in expressions complete inline.</summary>
	/// <param name="expression">The compiled regular expression.</param>
	/// <param name="input">The prepared string.</param>
	/// <param name="options">Search position and boundary flags for this call.</param>
	/// <param name="cancellationToken">A token that can cancel this search.</param>
	/// <returns>The search result with positions in the original UTF-16 string.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="expression"/> or <paramref name="input"/> is null.</exception>
	/// <exception cref="OperationCanceledException">Cancellation was requested.</exception>
	public static ValueTask<RegularExpressionMatchResult> MatchAsync(
		this ICompiledRegularExpression expression,
		RegularExpressionPreparedStringInput input,
		RegularExpressionMatchOptions? options = null,
		CancellationToken cancellationToken = default
	) {
		ArgumentNullException.ThrowIfNull( expression );
		ArgumentNullException.ThrowIfNull( input );
		return expression is IPreparedCompiledRegularExpression prepared
			? ValueTask.FromResult( prepared.MatchPrepared( input.Prepared, options, cancellationToken ) )
			: expression.MatchAsync( input.Source, options, cancellationToken );
	}
}
