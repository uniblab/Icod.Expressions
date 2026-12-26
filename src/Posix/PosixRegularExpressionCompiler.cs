using System.Buffers;
using System.Text;
using Icod.CommandFramework.RegularExpressions;

namespace Icod.Expressions.Posix;

internal static class PosixRegularExpressionCompiler {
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
		var parsed = new GnuBasicRegularExpressionParser( pattern, effective, classes, cancellationToken,
			strictPosix: true, minimalRepetitions: options.Minimal ).Parse();
		if ( parsed.Expression is not { } expression ) { return RegularExpressionCompileResult.Failed( parsed.Diagnostic! ); }
		if ( parsed.CaptureCount > 0 || parsed.HasMinimalRepetitions ) {
			expression = PosixCaptureSelection.Decorate( expression, cancellationToken );
		} else if ( effective.MaximumMatchStates < int.MaxValue ) {
			expression = new PosixSearchStartRegexNode( expression );
		}
		ICompiledRegularExpression compiled = new GnuBasicCompiledRegularExpression(
			pattern, expression, parsed.CaptureCount, effective, classes
		);
		compiled = LiteralPrefixCompiledRegularExpression.Create( compiled, pattern, effective, classes );
		compiled = new PreparedCompiledRegularExpression( compiled, pattern, expression, parsed.CaptureCount, effective, classes );
		return RegularExpressionCompileResult.Succeeded( compiled );
	}
}
