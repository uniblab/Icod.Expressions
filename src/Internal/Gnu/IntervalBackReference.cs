using Icod.Expressions.Internal.Matching;

namespace Icod.Expressions.Internal.Gnu;

/// <summary>Resolves a GNU variable interval and the immediately following reference to its group.</summary>
internal sealed class IntervalBackReference( RepeatRegexNode interval, BackReferenceRegexNode reference ) : RegexNode {
	private readonly IntervalTail? tail = interval.Maximum is null ? IntervalTail.Create( (GroupRegexNode)interval.Expression ) : null;

	internal override IEnumerable<RegexMatchState> Match( RegexMatchContext context, RegexMatchState state ) {
		return interval.MatchInterval( context, state, new Selection( reference, tail ) );
	}

	internal IEnumerable<RegexMatchState> Match( RegexMatchContext context, IReadOnlyList<RegexMatchState> starts ) {
		// Forward discovery sees all prefix exits at once. The lowest numbered close
		// at each input position wins, even when a different prefix led to that copy.
		var firstCloses = new Dictionary<int, int>();
		var visited = new HashSet<RegexMatchState>( RegexMatchStateComparer.Instance );
		var frontier = starts;
		var lastDistinctCopy = interval.Maximum ?? interval.Minimum + 1;
		for ( var copy = 1; copy < lastDistinctCopy && frontier.Count != 0; copy++ ) {
			var next = new List<RegexMatchState>();
			foreach ( var state in frontier ) {
				context.CancellationToken.ThrowIfCancellationRequested();
				foreach ( var result in interval.Expression.Match( context, state ) ) {
					firstCloses.TryAdd( result.Position, copy );
					if ( copy + 1 < lastDistinctCopy && visited.Add( result ) ) {
						context.RegisterState();
						next.Add( result );
					}
				}
			}
			frontier = next;
		}
		foreach ( var start in starts ) {
			foreach ( var result in interval.MatchInterval( context, start, new Selection( reference, tail, firstCloses ) ) ) {
				yield return result;
			}
		}
	}

	internal sealed class Selection( BackReferenceRegexNode reference, IntervalTail? tail, Dictionary<int, int>? prefixCloses = null ) {
		private readonly Dictionary<int, int> lastCloseAt = [];
		private readonly Dictionary<RegexCaptureSpan, (int First, int Last)> copies = [];
		internal BackReferenceRegexNode Reference => reference;
		internal IntervalTail.Search? Tail { get; } = tail is null ? null : new( tail, reference );

		internal int FirstClose( int position, int copy ) =>
			prefixCloses is not null && prefixCloses.TryGetValue( position, out var first ) ? Math.Min( copy, first ) : copy;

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
