using Icod.CommandFramework.RegularExpressions;
using Icod.Expressions.Gnu;
using Icod.Expressions.Internal.Matching;
using Icod.Expressions.Internal.Parsing;
using Icod.Expressions.Locales;

namespace Icod.Expressions.Internal.Gnu;

internal static class Compiler {
	internal static RegularExpressionCompileResult Compile(
		string pattern, RegularExpressionOptions options,
		IRegularExpressionCharacterClassProvider classes, CancellationToken cancellationToken
	) => CompileCore( pattern, options, classes, null, cancellationToken );

	internal static RegularExpressionCompileResult CompileLanguageForQualification(
		string pattern, Profile profile, GnuRegexOptions options, CancellationToken cancellationToken = default
	) {
		ArgumentNullException.ThrowIfNull( pattern );
		ArgumentNullException.ThrowIfNull( profile );
		ArgumentNullException.ThrowIfNull( options );
		cancellationToken.ThrowIfCancellationRequested();
		return CompileCore( pattern, options.ToCompilationOptions(), new LanguageCharacterClasses( profile ), profile, cancellationToken );
	}

	private static RegularExpressionCompileResult CompileCore(
		string pattern, RegularExpressionOptions options, IRegularExpressionCharacterClassProvider classes,
		Profile? profile, CancellationToken cancellationToken
	) {
		ArgumentOutOfRangeException.ThrowIfNegativeOrZero( options.MaximumNestingDepth );
		ArgumentOutOfRangeException.ThrowIfNegativeOrZero( options.MaximumMatchStates );
		var parsed = new Parser( pattern, options, classes, cancellationToken, collationProfile: profile ).Parse();
		if ( parsed.Expression is not { } expression ) {
			return RegularExpressionCompileResult.Failed( parsed.Diagnostic! );
		}
		return RegularExpressionCompileResult.Succeeded( new CompiledExpression(
			pattern, expression, parsed.CaptureCount, options, classes
		) );
	}
}
