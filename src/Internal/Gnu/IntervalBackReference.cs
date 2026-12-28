using Icod.Expressions.Internal.Matching;

namespace Icod.Expressions.Internal.Gnu;

/// <summary>Resolves a GNU variable interval and the immediately following reference to its group.</summary>
internal sealed class IntervalBackReference( RepeatRegexNode interval, BackReferenceRegexNode reference ) : RegexNode {
	private readonly IntervalTail? tail = interval.Maximum is null ? IntervalTail.Create( (GroupRegexNode)interval.Expression ) : null;

	internal override IEnumerable<RegexMatchState> Match( RegexMatchContext context, RegexMatchState state ) {
		var selection = new Selection( reference, tail );
		var closes = new IntervalCaptureCloses( interval.Minimum, interval.Maximum, 0, selection );
		return interval.Traverse( context, state, closes );
	}

	internal sealed class Selection( BackReferenceRegexNode reference, IntervalTail? tail ) {
		private readonly Dictionary<int, int> lastCloseAt = [];
		private readonly Dictionary<RegexCaptureSpan, (int First, int Last)> copies = [];
		internal BackReferenceRegexNode Reference => reference;
		internal IntervalTail.Search? Tail { get; } = tail is null ? null : new( tail, reference );

		internal void Observe( RegexMatchState state, int copy, bool requiredExit ) {
			var span = state.Captures[ reference.CaptureNumber - 1 ]!.Value;
			if ( !lastCloseAt.TryGetValue( span.End, out var last ) || last < copy ) {
				lastCloseAt[ span.End ] = copy;
			}
			copies[ span ] = copies.TryGetValue( span, out var range )
				? (Math.Min( range.First, copy ), Math.Max( range.Last, copy ))
				: (copy, copy);
			if ( requiredExit ) { Tail?.ObserveEntry( state ); }
		}

		internal bool CanReference( RegexMatchState state, int first ) {
			// Forward discovery binds the first close at this offset. Backward pruning
			// retains the last exit close. Both copies must admit the same span.
			var span = state.Captures[ reference.CaptureNumber - 1 ]!.Value;
			var range = copies[ span ];
			return range.First == first && range.Last == lastCloseAt[ span.End ];
		}
	}
}
