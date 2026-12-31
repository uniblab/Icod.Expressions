using Icod.Expressions.Internal.Matching;

namespace Icod.Expressions.Internal.Gnu;

/// <summary>Resolves GNU repeated groups and references to their captures.</summary>
internal sealed class IntervalBackReference( RepeatRegexNode interval, BackReferenceRegexNode reference, IntervalTail? tail, BackReferenceRegexNode? following ) : RegexNode {
	private bool replayRegisters = following is not null;
	private RegexNode? branchSuffix;

	private RegexNode Continuation { get; init; } = reference;
	private RegexNode? SkippedPrefix { get; init; }
	private int OptionalParent { get; init; }
	private IntervalTail? RegisterProgram { get; init; }

	// Bind while the parser still owns the sequence. The reference may follow
	// deterministic atoms, but no alternative or intervening capture can be moved.
	internal static RegexNode Bind( List<RegexNode> nodes, BackReferenceRegexNode reference ) {
		var index = nodes.Count - 1;
		if ( index >= 0 && nodes[index] is IntervalBackReference previous && previous.WithFollowing( reference ) is { } combined ) {
			nodes.RemoveAt( index );
			return combined;
		}
		while ( index >= 0 && nodes[index].IsSingleSuccessorNonCapturing ) { index--; }
		if ( index < 0 || nodes[index] is not RepeatRegexNode { Expression: GroupRegexNode group } repeat ||
			repeat.Maximum == 0 || reference.CaptureNumber < group.CaptureNumber ) {
			return reference;
		}
		var count = nodes.Count - index - 1;
		var target = reference.CaptureNumber;
		var outer = group;
		while ( group.CaptureNumber != target && group.Expression is GroupRegexNode child ) { group = child; }
		IntervalTail? tail = null;
		RegexNode? prefix = null;
		var parent = 0;
		if ( group.CaptureNumber == target ) {
			// Fixed copies already track unavailable registers. A nonnullable
			// star has just one close node and no empty tail to resolve.
			if ( repeat.Minimum == repeat.Maximum || repeat.Maximum == 1 ) { return reference; }
			if ( repeat.Minimum == 0 && repeat.Maximum is null && !IntervalTail.MayBeEmpty( group.Expression ) ) { return reference; }
			if ( repeat.Minimum >= 2 && repeat.Maximum is null && count == 0 ) { tail = IntervalTail.Create( outer ); }
		} else if ( group.Expression is RepeatRegexNode { Minimum: 0, Maximum: null, Expression: GroupRegexNode inner } &&
			inner.CaptureNumber == target && ( repeat.Maximum > 1 || ( repeat.Minimum > 0 && repeat.Maximum is null ) ) ) {
			// The referenced inner iteration must be reachable from the final
			// copy of the outer group. Keep other paths for later references.
			repeat.PreferGnuIteration( target );
			return reference;
		} else if ( group.Expression is SequenceRegexNode sequence ) {
			var nodesInGroup = sequence.Nodes;
			var nested = nodesInGroup.OfType<GroupRegexNode>().FirstOrDefault( node => node.CaptureNumber == target );
			if ( nested is not null ) {
				// A skipped outer group can expose an initial empty reference
				// even if the rest of its body would consume input.
				if ( repeat.Minimum == 0 && count == 0 ) {
					var path = new SequenceRegexNode( [..nodesInGroup.TakeWhile( node => node != nested ), nested] );
					if ( IntervalTail.MayBeEmpty( path ) ) { prefix = path; }
				}
			} else if ( repeat.Maximum > repeat.Minimum + 1 && nodesInGroup.Any( node =>
				node is RepeatRegexNode { Minimum: 0, Maximum: 1, Expression: GroupRegexNode optional } && optional.CaptureNumber == target ) ) {
				parent = group.CaptureNumber;
			} else {
				return reference;
			}
		} else {
			return reference;
		}
		var bounded = group.CaptureNumber != target && repeat.Minimum >= 2 && repeat.Maximum == repeat.Minimum + 1;
		var pair = new IntervalBackReference( repeat, reference, tail, null ) {
			RegisterProgram = bounded || ( repeat.Maximum is null && tail?.Independent != true )
				? IntervalTail.CreateRegisterProgram( outer, bounded )
				: null,
			OptionalParent = parent,
			Continuation = count == 0 ? reference : new SequenceRegexNode( [..nodes.GetRange( index + 1, count ), reference] ),
			SkippedPrefix = prefix
		};
		nodes.RemoveRange( index, count + 1 );
		return pair;
	}

	private IntervalBackReference? WithFollowing( BackReferenceRegexNode next ) =>
		following is null && tail?.CanReplayWith( next.CaptureNumber ) == true ? new( interval, reference, tail, next ) : null;

	internal void UseBranchEnd() => replayRegisters |= tail?.CanReplayWith( reference.CaptureNumber ) == true;

	internal bool UseBranchSuffix( IReadOnlyList<RegexNode> nodes ) {
		if ( tail?.CanReplayWith( reference.CaptureNumber ) != true ) { return false; }
		if ( following is not null && !nodes.Any( node => node is GroupRegexNode ) ) { return false; }
		var captures = new HashSet<int>();
		foreach ( var node in nodes ) {
			if ( node is GroupRegexNode capture ) { captures.Add( capture.CaptureNumber ); }
			if ( node is BackReferenceRegexNode next && !tail.CanReplayWith( next.CaptureNumber ) && !captures.Contains( next.CaptureNumber ) ) { return false; }
		}
		IReadOnlyList<RegexNode> continuation = following is null ? nodes : [following, ..nodes];
		branchSuffix = continuation.Count == 1 ? continuation[0] : new SequenceRegexNode( continuation );
		replayRegisters = true;
		return true;
	}

	internal override IEnumerable<RegexMatchState> Match( RegexMatchContext context, RegexMatchState state ) {
		return MatchFrom( context, state, new Selection( reference, tail, Continuation, OptionalParent ) );
	}

	private IEnumerable<RegexMatchState> MatchFrom( RegexMatchContext context, RegexMatchState state, Selection selection ) {
		if ( SkippedPrefix is not null && context.TryInitialIntervalReference( state.Position ) ) {
			if ( SkippedPrefix.Match( context, state ).Any( result => result.Position == state.Position ) ) { return [state]; }
		}
		if ( RegisterProgram is not null ) {
			selection.Registers = new( RegisterProgram, reference );
			if ( interval.Minimum == 0 ) { selection.Registers.ObserveEntry( state, null ); }
		}
		var first = interval.MatchInterval( context, state, selection );
		if ( selection.Registers is { } registers ) { return registers.ReportResults( context, first, Continuation ); }
		return replayRegisters ? selection.Tail!.SelectReferenceResults( context, first, branchSuffix ?? following ) : first;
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
					if ( result.Captures[reference.CaptureNumber - 1] is { } span ) { firstCloses.TryAdd( span.End, copy ); }
					if ( copy + 1 < lastDistinctCopy && visited.Add( result ) ) {
						context.RegisterState();
						next.Add( result );
					}
				}
			}
			frontier = next;
		}
		foreach ( var start in starts ) {
			foreach ( var result in MatchFrom( context, start, new Selection( reference, tail, Continuation, OptionalParent, firstCloses ) ) ) {
				yield return result;
			}
		}
	}

	internal sealed class Selection( BackReferenceRegexNode reference, IntervalTail? tail, RegexNode continuation, int optionalParent, Dictionary<int, int>? prefixCloses = null ) {
		private readonly HashSet<int> optionalCloses = [];
		private readonly Dictionary<RegexCaptureSpan, (int First, bool Optional)> copies = [];
		internal RegexNode Continuation => continuation;
		internal int ReferenceMask => 1 << reference.CaptureNumber;
		internal IntervalTail.Search? Tail { get; } = tail is null ? null : new( tail, reference );
		internal IntervalTail.Search? Registers { get; set; }
		internal int? Close( RegexMatchState state ) => state.Captures[reference.CaptureNumber - 1]?.End;
		internal bool Retained( RegexMatchState state ) => optionalParent != 0 && Close( state ) <= state.Captures[optionalParent - 1]?.Start;

		internal int FirstClose( int position, int copy ) =>
			prefixCloses is not null && prefixCloses.TryGetValue( position, out var first ) ? Math.Min( copy, first ) : copy;

		internal void Observe( RegexMatchState state, int copy, bool requiredExit, RegexMatchState? registers ) {
			var span = state.Captures[ reference.CaptureNumber - 1 ]!.Value;
			if ( !requiredExit ) { optionalCloses.Add( span.End ); }
			copies[ span ] = copies.TryGetValue( span, out var range )
				? (Math.Min( range.First, copy ), range.Optional || !requiredExit)
				: (copy, !requiredExit);
			if ( requiredExit ) {
				Tail?.ObserveEntry( state, registers );
				Registers?.ObserveEntry( state, registers );
			}
		}

		internal bool CanReference( RegexMatchState state, int first ) {
			// Forward discovery binds the first close at this offset. Backward
			// pruning of a consuming reference prefers an optional exit when
			// available. Both must be able to supply the same span.
			var span = state.Captures[ reference.CaptureNumber - 1 ]!.Value;
			var range = copies[ span ];
			return range.First == first && ( span.Start == span.End || range.Optional || !optionalCloses.Contains( span.End ) );
		}
	}
}
