namespace Icod.Expressions.Pcre;

internal sealed partial class PcreCompiledBytePattern {
	internal PcreBytePartialMatchResult MatchPartial( ReadOnlyMemory<byte> input, PcrePartialMode mode,
		PcreMatchPolicy policy = default, int startOffset = 0, CancellationToken cancellationToken = default ) {
		cancellationToken.ThrowIfCancellationRequested();
		if ( mode is not (PcrePartialMode.Soft or PcrePartialMode.Hard) ) {
			return new( null, null, new( PcreByteDiagnosticCode.InvalidMatchOptions, 0, "unknown partial mode" ) );
		}
		if ( !program.LiteralPartial && !program.RegexPartial ) {
			return new( null, null, new( PcreByteDiagnosticCode.UnsupportedMatchMode, 0, "partial execution requires a supported literal or regex compilation" ) );
		}
		if ( program.EndAnchored || policy.EndAnchored ) {
			return new( null, null, new( PcreByteDiagnosticCode.InvalidMatchOptions, 0, "partial matching cannot be end-anchored" ) );
		}
		if ( program.PartialPlan?.HasTerminalOrScript == true && ( !program.NoStartOptimize || !program.NoJit && !policy.Anchored ) ) {
			return new( null, null, new( PcreByteDiagnosticCode.UnsupportedMatchMode, 0, "terminal/script partial matching requires NoStartOptimize and interpreter dispatch" ) );
		}
		if ( program.PartialPlan?.HasCutsOrMarks == true && ( !program.NoStartOptimize || !program.NoJit && !policy.Anchored ) ) {
			return new( null, null, new( PcreByteDiagnosticCode.UnsupportedMatchMode, 0, "cut/mark partial matching requires NoStartOptimize and interpreter dispatch" ) );
		}
		if ( program.PartialPlan?.HasConditions == true && ( !program.NoStartOptimize || !program.NoJit && !policy.Anchored ) ) {
			return new( null, null, new( PcreByteDiagnosticCode.UnsupportedMatchMode, 0, "conditional partial matching requires NoStartOptimize and interpreter dispatch" ) );
		}
		if ( program.PartialPlan?.HasReferencesOrCalls == true && ( !program.NoStartOptimize || !program.NoJit && !policy.Anchored ) ) {
			return new( null, null, new( PcreByteDiagnosticCode.UnsupportedMatchMode, 0, "reference/call partial matching requires NoStartOptimize and interpreter dispatch" ) );
		}
		if ( program.PartialPlan?.HasAssertions == true && ( !program.NoStartOptimize || !program.NoJit && !policy.Anchored ) ) {
			return new( null, null, new( PcreByteDiagnosticCode.UnsupportedMatchMode, 0, "assertion partial matching requires NoStartOptimize and interpreter dispatch" ) );
		}
		if ( !program.LiteralPartial && program.FirstLine && !program.NoStartOptimize && !program.NoJit && !program.Anchored && !policy.Anchored ) {
			return new( null, null, new( PcreByteDiagnosticCode.UnsupportedMatchMode, 0, "regex partial FirstLine requires NoStartOptimize, NO_JIT or anchoring" ) );
		}
		if ( !program.Utf8 && program.PartialPlan?.HasBoundedDotAll == true && !program.NoJit && !policy.Anchored ) {
			return new( null, null, new( PcreByteDiagnosticCode.UnsupportedMatchMode, 0, "raw bounded DotAll partial matching requires NO_JIT or call-time anchoring" ) );
		}
		if ( program.PartialPlan?.HasEndTail == true && ( !program.NoStartOptimize || !program.NoJit && !policy.Anchored ) ) {
			return new( null, null, new( PcreByteDiagnosticCode.UnsupportedMatchMode, 0, "consumption after an end assertion requires NoStartOptimize and interpreter dispatch for partial matching" ) );
		}
		if ( program.PartialPlan?.HasLeftContext == true && !program.NoStartOptimize
			&& ( policy.Anchored || program.NoJit && ( program.Anchored || program.PartialPlan.HasStartAssertion ) ) ) {
			return new( null, null, new( PcreByteDiagnosticCode.UnsupportedMatchMode, 0, "left-context partial matching with interpreter anchoring requires NoStartOptimize" ) );
		}
		var frontier = new PcrePartialState( mode, program.LiteralPartial );
		var result = PcreByteMatcher.Match( program, groupCount, CaptureInfo, policy, input, startOffset, matchWorkLimit, workObserver, cancellationToken, frontier );
		return new( result.Match, result.Match is not null || result.Diagnostic is not null || frontier.Start < 0 ? null : new PcreByteCapture( frontier.Start, frontier.Length ), result.Diagnostic );
	}
}
internal sealed partial class PcreCompiledWordPattern {
	internal PcreWordPartialMatchResult MatchPartial( ReadOnlyMemory<char> subject, PcrePartialMode mode,
		PcreMatchPolicy policy = default, int startOffset = 0, CancellationToken cancellationToken = default ) {
		cancellationToken.ThrowIfCancellationRequested();
		if ( mode is not (PcrePartialMode.Soft or PcrePartialMode.Hard) ) { return new( null, null, new( PcreWordDiagnosticCode.InvalidMatchOptions, 0 ) ); }
		if ( !literalPartial && partialPlan is null ) { return new( null, null, new( PcreWordDiagnosticCode.UnsupportedMatchMode, 0 ) ); }
		if ( options.Policy.EndAnchored || policy.EndAnchored ) { return new( null, null, new( PcreWordDiagnosticCode.InvalidMatchOptions, 0 ) ); }
		if ( partialPlan?.HasTerminalOrScript == true && ( !options.NoStartOptimize || !noJit && !policy.Anchored ) ) { return new( null, null, new( PcreWordDiagnosticCode.UnsupportedMatchMode, 0 ) ); }
		if ( partialPlan?.HasCutsOrMarks == true && ( !options.NoStartOptimize || !noJit && !policy.Anchored ) ) { return new( null, null, new( PcreWordDiagnosticCode.UnsupportedMatchMode, 0 ) ); }
		if ( partialPlan?.HasConditions == true && ( !options.NoStartOptimize || !noJit && !policy.Anchored ) ) { return new( null, null, new( PcreWordDiagnosticCode.UnsupportedMatchMode, 0 ) ); }
		if ( partialPlan?.HasReferencesOrCalls == true && ( !options.NoStartOptimize || !noJit && !policy.Anchored ) ) { return new( null, null, new( PcreWordDiagnosticCode.UnsupportedMatchMode, 0 ) ); }
		if ( partialPlan?.HasAssertions == true && ( !options.NoStartOptimize || !noJit && !policy.Anchored ) ) { return new( null, null, new( PcreWordDiagnosticCode.UnsupportedMatchMode, 0 ) ); }
		if ( !literalPartial && options.FirstLine && !options.NoStartOptimize && !noJit && !options.Policy.Anchored && !policy.Anchored ) { return new( null, null, new( PcreWordDiagnosticCode.UnsupportedMatchMode, 0 ) ); }
		if ( !options.Utf16 && partialPlan?.HasBoundedDotAll == true && !noJit && !policy.Anchored ) { return new( null, null, new( PcreWordDiagnosticCode.UnsupportedMatchMode, 0 ) ); }
		if ( partialPlan?.HasEndTail == true && ( !options.NoStartOptimize || !noJit && !policy.Anchored ) ) { return new( null, null, new( PcreWordDiagnosticCode.UnsupportedMatchMode, 0 ) ); }
		if ( partialPlan?.HasLeftContext == true && !options.NoStartOptimize
			&& ( policy.Anchored || noJit && ( options.Policy.Anchored || partialPlan.HasStartAssertion ) ) ) { return new( null, null, new( PcreWordDiagnosticCode.UnsupportedMatchMode, 0 ) ); }
		var frontier = new PcrePartialState( mode, literalPartial );
		var result = MatchCore( subject, policy, startOffset, cancellationToken, frontier );
		return new( result.Match, result.Match is not null || result.Diagnostic is not null || frontier.Start < 0 ? null : new PcreWordCapture( frontier.Start, frontier.Length ), result.Diagnostic );
	}
}
