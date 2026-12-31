using Icod.Expressions.Internal.Matching;

namespace Icod.Expressions.Internal.Gnu;

/// <summary>Resolves backreferences to copies of a group duplicated by a GNU interval.</summary>
internal sealed class IntervalCaptureCloses( int minimum, int? maximum, int referencedGroups, IntervalBackReference.Selection? variable ) {
	private readonly Dictionary<int, int> firstCloseAt = [];
	private readonly Dictionary<RegexMatchState, int> candidateCopies = new( RegexMatchStateComparer.Instance );
	private readonly List<RegexMatchState> candidates = [];

	private Dictionary<RegexMatchState, RegexMatchState>? emptyTails;
	internal void ObserveEmptyTail( RegexMatchState state, RegexMatchState previous, int count, RegexMatchContext context ) {
		if ( variable is null ) { return; }
		if ( maximum is int bound ) {
			if ( bound > minimum + 1 ) { Observe( state, count, context, null ); }
			return;
		}
		if ( variable.Tail is { } tail ) { tail.ObserveEmpty( state.Position ); }
		else if ( ( emptyTails ??= new( RegexMatchStateComparer.Instance ) ).TryAdd( state, previous ) ) { context.RegisterState(); }
	}

	internal void Observe( RegexMatchState state, int count, RegexMatchContext context, RegexMatchState? registers ) {
		if ( count == 0 || ( variable is not null && variable.Close( state ) is null ) ) { return; }
		// Each required copy has its own close node. An unbounded tail reuses one node.
		var copy = maximum.HasValue ? count : Math.Min( count, minimum + 1 );
		var position = variable?.Close( state ) ?? state.Position;
		var first = variable?.FirstClose( position, copy ) ?? copy;
		if ( !firstCloseAt.TryGetValue( position, out var previousClose ) || first < previousClose ) {
			firstCloseAt[ position ] = first;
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
				variable.Registers?.ObserveExit( state.Position, state.Position, true );
				yield return state;
			}
		}
		foreach ( var state in candidates ) {
			context.CancellationToken.ThrowIfCancellationRequested();
			var first = firstCloseAt[ variable?.Close( state ) ?? state.Position ];
			if ( variable is null ) {
				yield return candidateCopies[ state ] == first ? state : state.WithoutReferences( referencedGroups );
				continue;
			}
			var candidate = state;
			// A bounded interval nests its optional copies. Only the last required
			// or outermost optional close can lead straight to the reference.
			// An omitted inner group can still carry a previous register through.
			var retained = variable.Retained( state ) && ( first <= minimum || candidateCopies[ state ] == maximum );
			var canExit = first == minimum || ( first > minimum && ( maximum is null || first == maximum ) );
			if ( !retained && !canExit ) {
				// Gnulib includes the successor of an empty reference in its initial DFA
				// state. This path can settle the search start without supplying registers.
				if ( !context.TryInitialIntervalReference( state.Position ) ) { continue; }
				candidate = state.WithoutReferences( referencedGroups | variable.ReferenceMask );
			} else if ( !retained && !variable.CanReference( state, first ) ) {
				continue;
			}
			foreach ( var result in variable.Continuation.Match( context, candidate ) ) {
				variable.Registers?.ObserveExit( state.Position, result.Position, false );
				yield return result;
			}
		}
		if ( variable is not null && emptyTails is not null ) {
			foreach ( var (state, previous) in emptyTails ) {
				context.CancellationToken.ThrowIfCancellationRequested();
				if ( firstCloseAt.TryGetValue( state.Position, out var first ) && first <= minimum ) { continue; }
				foreach ( var result in variable.Continuation.Match( context, state ) ) {
					variable.Registers?.ObserveExit( state.Position, result.Position, true );
					yield return result.WithIntervalRegisters( IntervalRegisters.WithReportedCaptures( result, previous ) );
				}
			}
		}
	}
}
