namespace Icod.Expressions.Pcre;

internal sealed partial class PcreCompiledBytePattern {
	internal PcreBytePartialMatchResult MatchPartial( ReadOnlyMemory<byte> input, PcrePartialMode mode,
		PcreMatchPolicy policy = default, int startOffset = 0, CancellationToken cancellationToken = default ) {
		cancellationToken.ThrowIfCancellationRequested();
		if ( mode is not (PcrePartialMode.Soft or PcrePartialMode.Hard) ) {
			return new( null, null, new( PcreByteDiagnosticCode.InvalidMatchOptions, 0, "unknown partial mode" ) );
		}
		if ( !program.LiteralPartial ) {
			return new( null, null, new( PcreByteDiagnosticCode.UnsupportedMatchMode, 0, "partial execution requires a supported literal compilation" ) );
		}
		if ( program.EndAnchored || policy.EndAnchored ) {
			return new( null, null, new( PcreByteDiagnosticCode.InvalidMatchOptions, 0, "partial matching cannot be end-anchored" ) );
		}
		var frontier = new PcreLiteralPartialState();
		var result = PcreByteMatcher.Match( program, groupCount, CaptureInfo, policy, input, startOffset, matchWorkLimit, workObserver, cancellationToken, frontier );
		return new( result.Match, frontier.Start < 0 ? null : new PcreByteCapture( frontier.Start, frontier.Length ), result.Diagnostic );
	}
}
internal sealed partial class PcreCompiledWordPattern {
	internal PcreWordPartialMatchResult MatchPartial( ReadOnlyMemory<char> subject, PcrePartialMode mode,
		PcreMatchPolicy policy = default, int startOffset = 0, CancellationToken cancellationToken = default ) {
		cancellationToken.ThrowIfCancellationRequested();
		if ( mode is not (PcrePartialMode.Soft or PcrePartialMode.Hard) ) { return new( null, null, new( PcreWordDiagnosticCode.InvalidMatchOptions, 0 ) ); }
		if ( !literalPartial ) { return new( null, null, new( PcreWordDiagnosticCode.UnsupportedMatchMode, 0 ) ); }
		if ( options.Policy.EndAnchored || policy.EndAnchored ) { return new( null, null, new( PcreWordDiagnosticCode.InvalidMatchOptions, 0 ) ); }
		var frontier = new PcreLiteralPartialState();
		var result = MatchCore( subject, policy, startOffset, cancellationToken, frontier );
		return new( result.Match, frontier.Start < 0 ? null : new PcreWordCapture( frontier.Start, frontier.Length ), result.Diagnostic );
	}
}
