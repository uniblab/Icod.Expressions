namespace Icod.Expressions.Pcre;

/// <summary>Compiles implemented byte-mode syntax without a runtime regex fallback.</summary>
internal static class PcreByteCompiler {
	public static PcreByteCompileResult Compile(
		ReadOnlyMemory<byte> pattern,
		PcreByteOptions? options = null,
		CancellationToken cancellationToken = default
	) {
		cancellationToken.ThrowIfCancellationRequested();
		options ??= new PcreByteOptions();
		if ( options.MatchWorkLimit <= 0 ) {
			return new( null, new(
				PcreByteDiagnosticCode.InvalidWorkLimit,
				0,
				"match work limit must be positive"
			) );
		}
		if ( options.Literal && options.HasLiteralOptionConflict ) {
			return new( null, new( PcreByteDiagnosticCode.InvalidSyntax, 0,
				"literal compilation cannot combine with the selected regex options" ) );
		}
		if ( options.MaxPatternLength is uint maximum && (uint)pattern.Length > maximum ) {
			return new( null, new( PcreByteDiagnosticCode.PatternLengthLimitExceeded, 0,
				"pattern byte length exceeds the caller limit" ) );
		}
		var source = pattern.ToArray();
		var settings = PcreByteStartSettings.Parse( source, options, cancellationToken );
		if ( settings.Utf8 && options.NeverUtf ) {
			return new( null, new( PcreByteDiagnosticCode.InvalidSyntax, settings.BodyOffset,
				"UTF mode is disabled by the caller" ) );
		}
		if ( settings.Utf8 ) {
			for ( var offset = 0; offset < source.Length; ) {
				cancellationToken.ThrowIfCancellationRequested();
				if ( !PcreUtf8.TryRead( source, offset, out _, out var width ) ) {
					return new( null, new( PcreByteDiagnosticCode.InvalidUtf8Pattern, offset,
						"pattern contains invalid UTF-8" ) );
				}
				offset += width;
			}
		}

		if ( settings.Ucp && options.NeverUcp ) {
			return new( null, new( PcreByteDiagnosticCode.InvalidSyntax, settings.BodyOffset,
				"UCP mode is disabled by the caller" ) );
		}

		if ( settings.TurkishCasing && ( !settings.Utf8 || settings.CaselessRestricted ) ) {
			return new( null, new( PcreByteDiagnosticCode.InvalidSyntax, settings.BodyOffset,
				"Turkish casing requires UTF and cannot combine with global caseless restriction" ) );
		}

		var parser = new PcreByteParser( source, options, settings, cancellationToken );
		try {
			var root = parser.Parse();
			var partialPlan = PcrePartialAdmission.Analyze( root, cancellationToken, settings.Utf8 );
			PcreByteProgram CompileProgram( bool partialExecution ) => new PcreByteProgramCompiler(
				cancellationToken, settings.Utf8, options.MatchInvalidUtf, settings.Newline,
				settings.BsrAnyCrLf, settings.NotEmpty, settings.NotEmptyAtStart, settings.Ucp, parser.HasThen, parser.HasNamedSkip,
				settings.TurkishCasing, noAutoPossess: settings.NoAutoPossess, noStartOptimize: settings.NoStartOptimize,
				noDotStarAnchor: settings.NoDotStarAnchor, partialExecution: partialExecution
			).Compile( root, parser.SubroutineTargets ) with {
				Anchored = options.Anchored, EndAnchored = options.EndAnchored, FirstLine = options.FirstLine,
				HasNonAtomicAccept = parser.HasNonAtomicAccept, NoJit = settings.NoJit,
				LiteralPartial = options.Literal && !options.MatchWord && !options.MatchLine && !options.MatchInvalidUtf && !settings.TurkishCasing,
				RegexPartial = !options.Literal && !options.MatchWord && !options.MatchLine && !options.MatchInvalidUtf
					&& !options.AllowSurrogateEscapes && !settings.TurkishCasing && partialPlan is not null, PartialPlan = partialPlan
			};
			var program = CompileProgram( false );
			if ( partialPlan is { } plan && ( plan.HasAssertions || plan.HasReferencesOrCalls || plan.HasConditions || plan.HasCutsOrMarks || plan.HasTerminalOrScript ) && settings.NoStartOptimize ) {
				try { program = program with { PartialProgram = CompileProgram( true ) }; }
				catch ( PcreByteParseException error ) when ( error.Diagnostic.Code == PcreByteDiagnosticCode.PatternRepeatLimitExceeded ) {
					// Expanded assertion EOF attempts retain the existing bytecode cap.
					// Complete-mode compilation and its fast literal form stay available.
					program = program with { RegexPartial = false, PartialPlan = null };
				}
			}
			return new(
				new PcreCompiledBytePattern( program, parser.GroupCount, options.MatchWorkLimit, options.WorkObserver, parser.CreateCaptureInfo() ),
				null
			);
		} catch ( PcreByteParseException error ) {
			return new( null, error.Diagnostic );
		}
	}
}
