namespace Icod.Expressions.Pcre;

internal enum PcrePartialMode { Soft = 1, Hard = 2 }
internal enum PcrePartialMatchKind { NoMatch, Complete, Partial, Error }

internal sealed record PcreBytePartialMatchResult( PcreByteMatch? Match, PcreByteCapture? PartialRange, PcreByteDiagnostic? Diagnostic ) {
	public bool IsSuccess => Diagnostic is null;
	public PcrePartialMatchKind Kind => Diagnostic is not null ? PcrePartialMatchKind.Error : Match is not null
		? PcrePartialMatchKind.Complete : PartialRange is not null ? PcrePartialMatchKind.Partial : PcrePartialMatchKind.NoMatch;
}
internal sealed record PcreWordPartialMatchResult( PcreWordMatch? Match, PcreWordCapture? PartialRange, PcreWordDiagnostic? Diagnostic ) {
	public bool IsSuccess => Diagnostic is null;
	public PcrePartialMatchKind Kind => Diagnostic is not null ? PcrePartialMatchKind.Error : Match is not null
		? PcrePartialMatchKind.Complete : PartialRange is not null ? PcrePartialMatchKind.Partial : PcrePartialMatchKind.NoMatch;
}

// Call-local frontier only: no subject/span, captures or mutable pattern state is retained.
internal sealed class PcrePartialState( PcrePartialMode mode, bool fixedLiteral ) {
	internal int Start { get; private set; } = -1;
	internal int Length { get; private set; }
	internal bool Record( int start, int length ) {
		if ( Start < 0 ) { Start = start; Length = length; }
		// A fixed literal has no alternative with which to complete a soft prefix.
		return fixedLiteral || mode == PcrePartialMode.Hard;
	}
}
