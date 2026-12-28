using System.Buffers;
using System.Text;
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
		for ( var index = 0; index < pattern.Length; ) {
			cancellationToken.ThrowIfCancellationRequested();
			if ( Rune.DecodeFromUtf16( pattern.AsSpan( index ), out var scalar, out var consumed ) != OperationStatus.Done || scalar.Value == 0 ) {
				return RegularExpressionCompileResult.Failed( new(
					RegularExpressionDiagnosticCode.UnsupportedSyntax, "POSIX patterns must contain valid UTF-16 without NUL.", index
				) );
			}
			index += consumed;
		}
		var effective = new RegularExpressionOptions {
			Syntax = extended ? GnuRegularExpressionSyntax.Extended : GnuRegularExpressionSyntax.Basic,
			IgnoreCase = options.IgnoreCase, NewLineSensitive = options.NewLineSensitive,
			SuppressCaptures = options.SuppressCaptures,
			MaximumNestingDepth = options.MaximumNestingDepth, MaximumMatchStates = options.MaximumMatchStates
		};
		var classes = PosixCLocaleRegularExpressionCharacterClassProvider.Instance;
		var parsed = new Parser( pattern, effective, classes, cancellationToken,
			strictPosix: true, minimalRepetitions: options.Minimal ).Parse();
		if ( parsed.Expression is not { } expression ) { return RegularExpressionCompileResult.Failed( parsed.Diagnostic! ); }
		if ( parsed.CaptureCount > 0 || parsed.HasMinimalRepetitions ) {
			expression = CaptureSelection.Decorate( expression, cancellationToken );
		} else if ( effective.MaximumMatchStates < int.MaxValue ) {
			expression = new SearchStartNode( expression );
		}
		return RegularExpressionCompileResult.Succeeded( new CompiledExpression(
			pattern, expression, parsed.CaptureCount, effective, classes
		) );
	}
}
