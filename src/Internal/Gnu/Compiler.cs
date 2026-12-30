using Icod.CommandFramework.RegularExpressions;
using Icod.Expressions.Internal.Matching;
using Icod.Expressions.Internal.Parsing;

namespace Icod.Expressions.Internal.Gnu;

internal static class Compiler {
	internal static RegularExpressionCompileResult Compile(
		string pattern, RegularExpressionOptions options,
		IRegularExpressionCharacterClassProvider classes, CancellationToken cancellationToken
	) {
		ArgumentOutOfRangeException.ThrowIfNegativeOrZero( options.MaximumNestingDepth );
		ArgumentOutOfRangeException.ThrowIfNegativeOrZero( options.MaximumMatchStates );
		var parsed = new Parser( pattern, options, classes, cancellationToken ).Parse();
		if ( parsed.Expression is not { } expression ) {
			return RegularExpressionCompileResult.Failed( parsed.Diagnostic! );
		}
		var requiredLiteral = RequiredLiteral.Create( expression, options, classes, cancellationToken );
		return RegularExpressionCompileResult.Succeeded( new CompiledExpression(
			pattern, expression, parsed.CaptureCount, options, classes, requiredLiteral
		) );
	}
}
