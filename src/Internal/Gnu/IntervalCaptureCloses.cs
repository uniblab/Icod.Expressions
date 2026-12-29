using Icod.Expressions.Internal.Matching;

namespace Icod.Expressions.Internal.Gnu;

/// <summary>Resolves backreferences to copies of a group duplicated by a GNU interval.</summary>
internal sealed class IntervalCaptureCloses( int minimum, int? maximum, int referencedGroups, IntervalBackReference.Selection? variable ) {
	private readonly Dictionary<int, int> firstCloseAt = [];
	private readonly Dictionary<RegexMatchState, int> candidateCopies = new( RegexMatchStateComparer.Instance );
	private readonly List<RegexMatchState> candidates = [];

	internal void ObserveEmptyTail( int position ) => variable?.Tail?.ObserveEmpty( position );

	internal void Observe( RegexMatchState state, int count, RegexMatchContext context, RegexMatchState? registers ) {
		if ( count == 0 ) { return; }
		// Each required copy has its own close node. An unbounded tail reuses one node.
		var copy = maximum.HasValue ? count : Math.Min( count, minimum + 1 );
		var first = variable?.FirstClose( state.Position, copy ) ?? copy;
		if ( !firstCloseAt.TryGetValue( state.Position, out var previousClose ) || first < previousClose ) {
			firstCloseAt[ state.Position ] = first;
		}
		if ( count < minimum ) { return; }
		variable?.Observe( state, copy, count == minimum, registers );
		if ( candidateCopies.TryGetValue( state, out var previous ) ) {
			if ( copy < previous ) { candidateCopies[ state ] = copy; }
			return;
		}
		context.RegisterState();
		candidates.Add( state );
		candidateCopies.Add( state, copy );
	}

	internal IEnumerable<RegexMatchState> Results( RegexMatchContext context ) {
		if ( variable?.Tail is { } tail ) {
			foreach ( var state in tail.Resolve( context, firstCloseAt, minimum + 1 ) ) {
				yield return state;
			}
		}
		foreach ( var state in candidates ) {
			context.CancellationToken.ThrowIfCancellationRequested();
			var first = firstCloseAt[ state.Position ];
			if ( variable is null ) {
				yield return candidateCopies[ state ] == first ? state : state.WithoutReferences( referencedGroups );
				continue;
			}
			var candidate = state;
			if ( first < minimum ) {
				// Gnulib includes the successor of an empty reference in its initial DFA
				// state. This path can settle the search start without supplying registers.
				if ( !context.TryInitialIntervalReference( state.Position ) ) { continue; }
				candidate = state.WithoutReferences( referencedGroups );
			} else if ( !variable.CanReference( state, first ) ) {
				continue;
			}
			foreach ( var result in variable.Reference.Match( context, candidate ) ) {
				yield return result;
			}
		}
	}
}
