using System.Buffers;
using System.Text;
using Icod.CommandFramework.RegularExpressions;
using Icod.Expressions.Internal.Locales.Collation;
using Icod.Expressions.Internal.Matching;
using Icod.Expressions.Internal.Parsing;
using Icod.Expressions.Posix;

namespace Icod.Expressions.Internal.Posix;

internal static class Compiler {
	internal static RegularExpressionCompileResult Compile(
		string pattern, PosixRegularExpressionOptions? options, bool extended, CancellationToken cancellationToken
	) => CompileCore( pattern, options, extended, cancellationToken, false );

	// Internal end-to-end qualification only; the public capability gates remain unchanged.
	internal static RegularExpressionCompileResult CompileLanguageForQualification(
		string pattern, PosixRegularExpressionOptions options, bool extended, CancellationToken cancellationToken = default
	) => CompileCore( pattern, options, extended, cancellationToken, true );

	private static RegularExpressionCompileResult CompileCore(
		string pattern, PosixRegularExpressionOptions? options, bool extended, CancellationToken cancellationToken, bool qualifyLanguage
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
		if ( qualifyLanguage ) {
			classes = new LanguageCharacterClasses( options.LocaleProfile ?? throw new ArgumentException( "A language profile is required.", nameof( options ) ) );
		} else if ( options.LocaleProfile is { } profile ) { classes = profile.StrictProvider(); }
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
		var parsed = new Parser( pattern, effective, classes, cancellationToken,
			strictPosix: true, minimalRepetitions: options.Minimal, collationProfile: qualifyLanguage ? options.LocaleProfile : null ).Parse();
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
