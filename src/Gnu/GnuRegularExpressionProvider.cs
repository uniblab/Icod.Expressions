using Icod.CommandFramework.RegularExpressions;

namespace Icod.Expressions.Gnu;

/// <summary>Compiles independent GNU configurations using the shared managed matcher. The default character provider is the invariant C locale.</summary>
public sealed class GnuRegularExpressionProvider : IGnuRegularExpressionProvider {
	private readonly GnuBasicRegularExpressionProvider compiler;

	/// <summary>Initializes a provider with invariant C-locale classification and collation.</summary>
	public GnuRegularExpressionProvider() : this( PosixCLocaleRegularExpressionCharacterClassProvider.Instance ) { }

	/// <summary>Initializes a provider with an explicit classification, comparison and collation policy.</summary>
	/// <param name="characterClassProvider">The explicit character policy. Use ForLocale for a qualified profile.</param>
	public GnuRegularExpressionProvider( IRegularExpressionCharacterClassProvider characterClassProvider ) {
		ArgumentNullException.ThrowIfNull( characterClassProvider );
		compiler = new( characterClassProvider );
	}

	/// <summary>Gets the stateless invariant C-locale provider.</summary>
	public static GnuRegularExpressionProvider Default { get; } = new();

	/// <summary>Creates a provider for an explicitly qualified locale profile. Data-only and strict-only profiles are rejected.</summary>
	public static GnuRegularExpressionProvider ForLocale( Locales.Profile profile ) {
		ArgumentNullException.ThrowIfNull( profile );
		return new( profile.GnuProvider() );
	}

	/// <inheritdoc/>
	public RegularExpressionCompileResult Compile( string pattern, GnuRegexOptions? options = null, CancellationToken cancellationToken = default )
		=> compiler.Compile( pattern, ( options ?? GnuRegexProfiles.PosixBasic ).ToCompilationOptions(), cancellationToken );

	/// <inheritdoc/>
	public ValueTask<RegularExpressionCompileResult> CompileAsync( string pattern, GnuRegexOptions? options = null, CancellationToken cancellationToken = default )
		=> ValueTask.FromResult( Compile( pattern, options, cancellationToken ) );
}
