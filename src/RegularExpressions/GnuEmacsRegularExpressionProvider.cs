using Icod.Expressions.Internal.Gnu;

namespace Icod.CommandFramework.RegularExpressions;

/// <summary>Compiles GNU Emacs regular expressions with the shared fully managed leftmost-longest engine.</summary>
public sealed class GnuEmacsRegularExpressionProvider : IRegularExpressionProvider {
	private readonly IRegularExpressionCharacterClassProvider characterClassProvider;

	/// <summary>Initializes a provider using current-culture Unicode classification and collation.</summary>
	public GnuEmacsRegularExpressionProvider() : this( UnicodeRegularExpressionCharacterClassProvider.CurrentCulture ) {
	}

	/// <summary>Initializes a provider with an injectable character classification and collation policy.</summary>
	/// <param name="characterClassProvider">The character provider.</param>
	public GnuEmacsRegularExpressionProvider(
		IRegularExpressionCharacterClassProvider characterClassProvider
	) {
		ArgumentNullException.ThrowIfNull( characterClassProvider );
		this.characterClassProvider = characterClassProvider;
	}

	/// <summary>Gets a provider backed by the culture current when the property is read.</summary>
	public static GnuEmacsRegularExpressionProvider Default => new();

	/// <summary>Compiles a GNU Emacs regular expression.</summary>
	/// <param name="pattern">The pattern text.</param>
	/// <param name="options">Matching flags and limits. This provider selects Emacs syntax.</param>
	/// <param name="cancellationToken">A token that can cancel compilation.</param>
	/// <returns>A reusable expression on success or a diagnostic for an invalid pattern.</returns>
	/// <exception cref="OperationCanceledException">Cancellation was requested.</exception>
	public RegularExpressionCompileResult Compile(
		string pattern,
		RegularExpressionOptions? options = null,
		CancellationToken cancellationToken = default
	) {
		ArgumentNullException.ThrowIfNull( pattern );
		cancellationToken.ThrowIfCancellationRequested();
		var effective = ( options ?? new RegularExpressionOptions() ) with {
			Syntax = GnuRegularExpressionSyntax.Emacs,
			AllowEmptyRanges = true,
			AllowInvalidRepetitionOperators = true
		};
		return Compiler.Compile( pattern, effective, characterClassProvider, cancellationToken );
	}

	/// <summary>Compiles a GNU Emacs regular expression without offloading work to the thread pool.</summary>
	/// <param name="pattern">The pattern text.</param>
	/// <param name="options">Matching flags and limits. This provider selects Emacs syntax.</param>
	/// <param name="cancellationToken">A token that can cancel compilation.</param>
	/// <returns>A reusable expression on success or a diagnostic for an invalid pattern.</returns>
	/// <exception cref="OperationCanceledException">Cancellation was requested.</exception>
	public ValueTask<RegularExpressionCompileResult> CompileAsync(
		string pattern,
		RegularExpressionOptions? options = null,
		CancellationToken cancellationToken = default
	) => ValueTask.FromResult( this.Compile( pattern, options, cancellationToken ) );
}
