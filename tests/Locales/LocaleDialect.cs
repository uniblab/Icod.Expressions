using Icod.CommandFramework.RegularExpressions;
using Icod.Expressions.Gnu;
using Icod.Expressions.Gnu.Conformance;
using Icod.Expressions.Locales;
using Xunit;

namespace Icod.Expressions.Tests.Locales;

// The shared fixtures use parentheses for groups and backslash digits for numeric escapes.
internal sealed class LocaleDialect( string syntax, string language ) {
	internal static readonly string[] Syntaxes = ["BRE", "ERE", .. GnuLocaleCorpus.Syntaxes];
	internal static IEnumerable<object[]> Compositions() =>
		from name in Syntaxes from locale in GnuLocaleCorpus.Languages select new object[] { name, locale };
	internal static Posix.IPosixRegularExpressionProvider Strict( bool extended ) =>
		extended ? Ere.Provider.Default : Bre.Provider.Default;

	internal Profile Profile { get; } = Profiles.Get( language + ".UTF-8" );
	internal GnuRegexOptions? GnuOptions { get; } = syntax is "BRE" or "ERE" ? null : GnuProfileCaptureCases.Profile( syntax );

	internal RegularExpressionCompileResult TryCompile( string pattern, bool fold = false, bool suppress = false,
		int limit = int.MaxValue, int depth = 256, CancellationToken token = default ) {
		if ( GnuOptions is { } preset ) {
			var options = preset with {
				IgnoreCase = fold, SuppressCaptures = suppress, MaximumMatchStates = limit, MaximumNestingDepth = depth
			};
			return GnuRegularExpressionProvider.ForLocale( Profile ).Compile( GnuLocaleCorpus.Spell( pattern, options ), options, token );
		}
		if ( syntax == "BRE" ) { pattern = pattern.Replace( "(", @"\(" ).Replace( ")", @"\)" ); }
		return Strict( syntax == "ERE" ).Compile( pattern, new() {
			LocaleProfile = Profile, IgnoreCase = fold, SuppressCaptures = suppress, MaximumMatchStates = limit, MaximumNestingDepth = depth
		}, token );
	}

	internal ICompiledRegularExpression Compile( string pattern, bool fold = false, bool suppress = false, int limit = int.MaxValue ) {
		var result = TryCompile( pattern, fold, suppress, limit );
		Assert.True( result.IsSuccess, $"{pattern} failed with {result.Diagnostic}." );
		return result.Expression!;
	}
}
