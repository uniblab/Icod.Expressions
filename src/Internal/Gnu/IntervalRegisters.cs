using Icod.Expressions.Internal.Matching;

namespace Icod.Expressions.Internal.Gnu;

/// <summary>Registers reported at an empty cycle and the capture spans still available to later references.</summary>
internal sealed class IntervalRegisters( RegexCaptureSpan?[] reported, RegexCaptureSpan[]?[] references ) {
	internal RegexCaptureSpan?[] Reported { get; } = reported;
	private readonly RegexCaptureSpan[]?[] references = references;

	internal RegexCaptureSpan[]? GetReferences( int group ) => references[group - 1];

	internal static IntervalRegisters WithReportedCaptures( RegexMatchState result, RegexMatchState report ) =>
		new( report.ReportedCaptures, result.IntervalRegisters?.references ?? new RegexCaptureSpan[]?[Math.Min( 9, result.Captures.Length )] );

	internal static IntervalRegisters AtCycle( RegexMatchState state, int[] groups, RegexCaptureSpan[] spans ) {
		var previous = state.IntervalRegisters;
		var references = previous is null
			? new RegexCaptureSpan[]?[Math.Min( 9, state.Captures.Length )]
			: (RegexCaptureSpan[]?[])previous.references.Clone();
		foreach ( var group in groups ) {
			if ( group <= references.Length ) { references[group - 1] = spans; }
		}
		return new( previous?.Reported ?? state.Captures, references );
	}

	internal IntervalRegisters CloseGroup( int group, RegexCaptureSpan span, bool enclosing ) {
		var next = references;
		if ( group <= references.Length && references[group - 1] is not null ) {
			next = (RegexCaptureSpan[]?[])references.Clone();
			next[group - 1] = null;
		}
		if ( !enclosing ) { return next == references ? this : new( Reported, next ); }
		// Groups already open at the interval cycle close with complete source spans.
		// Raw Gnulib registers can have incomplete or reversed bounds here. They are
		// not valid managed captures. Later groups retain their reported participation.
		// See GNU-CAPTURE-RESULTS.md and GnuCompleteSpanCases for the separate contracts.
		var reported = (RegexCaptureSpan?[])Reported.Clone();
		reported[group - 1] = span;
		return new( reported, next );
	}
}
