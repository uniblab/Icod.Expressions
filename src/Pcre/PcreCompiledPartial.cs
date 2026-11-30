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
		if ( !program.LiteralPartial && program.FirstLine && !program.NoStartOptimize && !program.NoJit && !program.Anchored && !policy.Anchored ) {
			return new( null, null, new( PcreByteDiagnosticCode.UnsupportedMatchMode, 0, "regex partial FirstLine requires NoStartOptimize, NO_JIT or anchoring" ) );
		}
		if ( !program.Utf8 && program.PartialPlan?.HasBoundedDotAll == true && !program.NoJit && !policy.Anchored ) {
			return new( null, null, new( PcreByteDiagnosticCode.UnsupportedMatchMode, 0, "raw bounded DotAll partial matching requires NO_JIT or call-time anchoring" ) );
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
		if ( !literalPartial && options.FirstLine && !options.NoStartOptimize && !noJit && !options.Policy.Anchored && !policy.Anchored ) { return new( null, null, new( PcreWordDiagnosticCode.UnsupportedMatchMode, 0 ) ); }
		if ( !options.Utf16 && partialPlan?.HasBoundedDotAll == true && !noJit && !policy.Anchored ) { return new( null, null, new( PcreWordDiagnosticCode.UnsupportedMatchMode, 0 ) ); }
		var frontier = new PcrePartialState( mode, literalPartial );
		var result = MatchCore( subject, policy, startOffset, cancellationToken, frontier );
		return new( result.Match, result.Match is not null || result.Diagnostic is not null || frontier.Start < 0 ? null : new PcreWordCapture( frontier.Start, frontier.Length ), result.Diagnostic );
	}
}
