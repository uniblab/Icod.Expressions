using Icod.CommandFramework.RegularExpressions;
using Icod.Expressions.Internal.Matching;
using Icod.Expressions.Internal.Parsing;
using Icod.Expressions.Posix;

namespace Icod.Expressions.Internal.Posix;

internal static class Compiler {
	internal static RegularExpressionCompileResult Compile(
		string pattern, PosixRegularExpressionOptions? options, bool extended, CancellationToken cancellationToken
	) {
		ArgumentNullException.ThrowIfNull( pattern );
		cancellationToken.ThrowIfCancellationRequested();
		options ??= new();
		ArgumentOutOfRangeException.ThrowIfNegativeOrZero( options.MaximumNestingDepth );
		ArgumentOutOfRangeException.ThrowIfNegativeOrZero( options.MaximumMatchStates );
		IRegularExpressionCharacterClassProvider classes = options.Locale switch {
			Locale.C => PosixCLocaleRegularExpressionCharacterClassProvider.Instance,
			Locale.CUtf8 => CUtf8CharacterClasses.Instance,
			_ => throw new ArgumentOutOfRangeException( nameof( options.Locale ) )
		};
		if ( options.LocaleProfile is { } profile ) { classes = profile.StrictProvider(); }
		var effective = new RegularExpressionOptions {
			Syntax = extended ? GnuRegularExpressionSyntax.Extended : GnuRegularExpressionSyntax.Basic,
			IgnoreCase = options.IgnoreCase, NewLineSensitive = options.NewLineSensitive,
			SuppressCaptures = options.SuppressCaptures,
			MaximumNestingDepth = options.MaximumNestingDepth, MaximumMatchStates = options.MaximumMatchStates
		};
		var parsed = new Parser( pattern, effective, classes, cancellationToken,
			strictPosix: true, minimalRepetitions: options.Minimal ).Parse();
		if ( parsed.Expression is not { } expression ) { return RegularExpressionCompileResult.Failed( parsed.Diagnostic! ); }
		var requiredLiteral = RequiredLiteral.Create( expression, effective, classes, cancellationToken );
		if ( parsed.CaptureCount > 0 || parsed.HasMinimalRepetitions ) {
			expression = CaptureSelection.Decorate( expression, cancellationToken );
		} else if ( effective.MaximumMatchStates < int.MaxValue ) {
			expression = new SearchStartNode( expression );
		}
		return RegularExpressionCompileResult.Succeeded( new CompiledExpression(
			pattern, expression, parsed.CaptureCount, effective, classes, requiredLiteral
		) );
	}
}
