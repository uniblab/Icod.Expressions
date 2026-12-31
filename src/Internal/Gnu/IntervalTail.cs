using Icod.Expressions.Internal.Matching;

namespace Icod.Expressions.Internal.Gnu;

/// <summary>Replays the registers for a structural empty backreference in an unbounded interval tail.</summary>
internal sealed partial class IntervalTail {
	private enum Operation { Atom, Choice, Open, Close, Reference, OpenInner, CloseInner }
	private sealed class Step( Operation operation, Step? next = null, Step? alternative = null, RegexNode? atom = null ) {
		internal readonly Operation Operation = operation;
		internal Step? Next = next;
		internal readonly Step? Alternative = alternative;
		internal readonly RegexNode? Atom = atom;
	}

	private readonly int[] groups;
	private readonly GroupRegexNode group;
	private readonly Step loop;
	private readonly Step exit = new( Operation.Reference );
	private bool nestedLoop;
	private bool hasAlternation;
	private bool registerIndependentAtoms = true;
	internal bool Independent => registerIndependentAtoms;
	private readonly bool reportOnly;
	// Only an inner loop can revisit an epsilon node while this group is open.
	internal bool CanReplayWith( int captureNumber ) => nestedLoop && registerIndependentAtoms && Array.IndexOf( groups, captureNumber ) >= 0;

	private IntervalTail( GroupRegexNode group, RegexNode body, int[] groups, bool reportOnly, bool bounded ) {
		this.reportOnly = reportOnly;
		this.group = group;
		this.groups = groups;
		loop = new( Operation.Choice, alternative: exit );
		loop.Next = new( Operation.Open, Build( body, new( Operation.Close, bounded ? exit : loop ) ) );
	}

	internal static IntervalTail? CreateRegisterProgram( GroupRegexNode group, bool bounded ) =>
		Create( group, true, bounded ) is { Independent: true } program ? program : null;

	internal static IntervalTail? Create( GroupRegexNode group, bool reportOnly = false, bool bounded = false ) {
		var aliases = new List<int>();
		RegexNode body = group;
		while ( body is GroupRegexNode capture ) {
			aliases.Add( capture.CaptureNumber );
			body = capture.Expression;
		}
		return MayBeEmpty( body ) ? new( group, body, aliases.ToArray(), reportOnly, bounded ) : null;
	}

	internal static bool MayBeEmpty( RegexNode node ) => node switch {
		RepeatRegexNode repeat => repeat.Minimum == 0 || MayBeEmpty( repeat.Expression ),
		SequenceRegexNode sequence => sequence.Nodes.All( MayBeEmpty ),
		AlternationRegexNode alternatives => alternatives.Alternatives.Any( MayBeEmpty ),
		GroupRegexNode group => MayBeEmpty( group.Expression ),
		LiteralRegexNode or DotRegexNode or BracketRegexNode or CharacterClassRegexNode => false,
		_ => true
	};

	// Only unbounded loops can revisit the same choice without consuming input.
	// Keep bounded intervals compact and delegate consuming operations to the normal matcher.
	private Step Build( RegexNode node, Step next ) {
		switch ( node ) {
			case GroupRegexNode inner when reportOnly:
				return new( Operation.OpenInner, Build( inner.Expression, new( Operation.CloseInner, next, atom: inner ) ), atom: inner );
			case SequenceRegexNode sequence:
				for ( var i = sequence.Nodes.Count - 1; i >= 0; i-- ) { next = Build( sequence.Nodes[i], next ); }
				return next;
			case AlternationRegexNode alternatives:
				hasAlternation = true;
				var branches = alternatives.Alternatives;
				var choice = Build( branches[^1], next );
				for ( var i = branches.Count - 2; i >= 0; i-- ) { choice = new( Operation.Choice, Build( branches[i], next ), choice ); }
				return choice;
			case RepeatRegexNode { Minimum: 0, Maximum: 1 } optional:
				return new( Operation.Choice, Build( optional.Expression, next ), next );
			case RepeatRegexNode { Maximum: null } repeat:
				nestedLoop = true;
				if ( repeat.Minimum > 0 ) { registerIndependentAtoms = false; }
				var loop = new Step( Operation.Choice, alternative: next );
				loop.Next = Build( repeat.Expression, loop );
				return repeat.Minimum == 0 ? loop : new( Operation.Atom, loop, atom: new RepeatRegexNode( repeat.Expression, repeat.Minimum, repeat.Minimum ) );
			default:
				registerIndependentAtoms &= node.IsSingleSuccessorNonCapturing;
				return new( Operation.Atom, next, atom: node );
		}
	}

	internal sealed partial class Search( IntervalTail program, BackReferenceRegexNode reference ) {
		private readonly HashSet<RegexMatchState> seenEntries = new( RegexMatchStateComparer.Instance );
		private readonly List<RegexMatchState> entries = [];
		private readonly HashSet<int> emptyEnds = [];
		private Dictionary<RegexMatchState, RegexMatchState>? entryRegisters;

		internal RegexMatchState? RequiredRegisters( RegexMatchState state, RegexMatchState? previous ) {
			if ( !program.hasAlternation ) { return null; }
			// Empty optional copies retain the last nonempty register image.
			return previous is not null && state.Position == previous.Position ? previous : state;
		}

		internal void ObserveEntry( RegexMatchState state, RegexMatchState? registers ) {
			if ( !seenEntries.Add( state ) ) { return; }
			entries.Add( state );
			if ( registers is not null ) {
				entryRegisters ??= new( RegexMatchStateComparer.Instance );
				entryRegisters.Add( state, registers );
			}
		}
		internal void ObserveEmpty( int end ) => emptyEnds.Add( end );

		internal IEnumerable<RegexMatchState> Resolve( RegexMatchContext context, Dictionary<int, int> firstCloseAt, int tailCopy ) {
			var terminals = new Dictionary<int, HashSet<RegexMatchState>>();
			foreach ( var end in emptyEnds ) {
				context.CancellationToken.ThrowIfCancellationRequested();
				if ( firstCloseAt[end] == tailCopy ) { terminals.Add( end, new( RegexMatchStateComparer.Instance ) ); }
			}
			if ( terminals.Count == 0 ) { yield break; }
			var predecessors = FindPredecessors( context, terminals );
			var reachable = new Dictionary<RegexMatchState, HashSet<int>>( RegexMatchStateComparer.Instance );
			foreach ( var (end, states) in terminals ) {
				var pending = new Stack<RegexMatchState>( states );
				while ( pending.TryPop( out var state ) ) {
					context.RegisterState();
					if ( !reachable.TryGetValue( state, out var ends ) ) { reachable.Add( state, ends = [] ); }
					if ( ends.Add( end ) && predecessors.TryGetValue( state, out var sources ) ) {
						foreach ( var source in sources ) {
							context.CancellationToken.ThrowIfCancellationRequested();
							pending.Push( source );
						}
					}
				}
			}
			foreach ( var result in Replay( context, reachable, terminals ) ) { yield return result; }
		}

		// The graph is only needed when the reusable tail supplies the first close.
		// Build it once per search and only up to the furthest such endpoint.
		private Dictionary<RegexMatchState, HashSet<RegexMatchState>> FindPredecessors(
			RegexMatchContext context, Dictionary<int, HashSet<RegexMatchState>> terminals
		) {
			var last = terminals.Keys.Max();
			var predecessors = new Dictionary<RegexMatchState, HashSet<RegexMatchState>>( RegexMatchStateComparer.Instance );
			var pending = new Queue<RegexMatchState>();
			foreach ( var entry in entries ) {
				context.CancellationToken.ThrowIfCancellationRequested();
				if ( entry.Position <= last ) { pending.Enqueue( entry ); }
			}
			var visited = new HashSet<RegexMatchState>( RegexMatchStateComparer.Instance );
			while ( pending.TryDequeue( out var state ) ) {
				context.RegisterState();
				if ( !visited.Add( state ) ) { continue; }
				foreach ( var next in program.group.Match( context, state ) ) {
					if ( next.Position == state.Position ) {
						if ( terminals.TryGetValue( state.Position, out var states ) ) { states.Add( state ); }
					} else if ( next.Position <= last ) {
						if ( !predecessors.TryGetValue( next, out var sources ) ) {
							predecessors.Add( next, sources = new( RegexMatchStateComparer.Instance ) );
							pending.Enqueue( next );
						}
						sources.Add( state );
					}
				}
			}
			return predecessors;
		}

		private sealed record Visit( Step Step, Visit? Previous ) {
			internal static bool Contains( Visit? visit, Step step ) {
				for ( ; visit is not null; visit = visit.Previous ) {
					if ( visit.Step == step ) { return true; }
				}
				return false;
			}
		}
		private readonly record struct Path( Step Step, RegexMatchState State, RegexMatchState? Open, Visit? Visited );

		// Walk the viable endpoints together. A consuming reference can precede an
		// empty cycle in GNU path order, and its suffix can still force backtracking.
		private IEnumerable<RegexMatchState> Replay( RegexMatchContext context, Dictionary<RegexMatchState, HashSet<int>> reachable,
			Dictionary<int, HashSet<RegexMatchState>> terminals ) {
			var last = terminals.Keys.Max();
			var cycles = new HashSet<RegexMatchState>( RegexMatchStateComparer.Instance );
			var arrivals = new Dictionary<(Step, int), HashSet<RegexMatchState>>();
			var stack = new Stack<Path>();
			for ( var index = entries.Count - 1; index >= 0; index-- ) {
				context.CancellationToken.ThrowIfCancellationRequested();
				if ( reachable.ContainsKey( entries[index] ) ) { stack.Push( new( program.loop, entries[index], null, null ) ); }
			}
			while ( stack.TryPop( out var path ) ) {
				context.RegisterState();
				var (step, state, open, visited) = path;
				if ( visited is null ) {
					// Consuming input resets the epsilon history. An open group can
					// then close only as a nonempty span with this starting position.
					var key = (step, open?.Position ?? -1);
					if ( !arrivals.TryGetValue( key, out var states ) ) { arrivals.Add( key, states = new( RegexMatchStateComparer.Instance ) ); }
					if ( !states.Add( state ) ) { continue; }
				}
				UpdateGroup( step, ref state, ref open );
				// A revisited epsilon node finishes register reconstruction with closed
				// registers. With the group still open, try the next saved alternative.
				if ( Visit.Contains( visited, step ) ) {
					if ( open is null && reachable.TryGetValue( state, out var ends ) ) {
						foreach ( var result in FinishCycle( context, state, ends, terminals, cycles ) ) { yield return result; }
					}
					continue;
				}
				visited = new( step, visited );
				if ( step == program.loop && !reachable.ContainsKey( state ) ) { continue; }
				switch ( step.Operation ) {
					case Operation.Reference:
						foreach ( var result in reference.Match( context, state ) ) {
							if ( reachable.TryGetValue( state, out var ends ) && ends.Contains( result.Position ) ) { yield return result; }
						}
						break;
					case Operation.Atom:
						var matches = new List<Path>();
						foreach ( var result in step.Atom!.Match( context, state ) ) {
							if ( result.Position <= last ) {
								matches.Add( new( step.Next!, result, open, result.Position == state.Position ? visited : null ) );
							}
						}
						for ( var i = matches.Count - 1; i >= 0; i-- ) { stack.Push( matches[i] ); }
						break;
					default:
						if ( step.Alternative is not null ) { stack.Push( new( step.Alternative, state, open, visited ) ); }
						stack.Push( new( step.Next!, state, open, visited ) );
						break;
				}
			}
		}

		private void UpdateGroup( Step step, ref RegexMatchState state, ref RegexMatchState? open ) {
			if ( step.Operation is Operation.OpenInner or Operation.CloseInner ) {
				var capture = ( (GroupRegexNode)step.Atom! ).CaptureNumber;
				var start = step.Operation == Operation.OpenInner ? state.Position : state.Captures[capture - 1]?.Start ?? state.Position;
				state = state.WithCapture( capture, new( start, state.Position ) );
			} else if ( step.Operation == Operation.Open ) {
				open = state;
			} else if ( step.Operation == Operation.Close && open is not null ) {
				if ( state.Position == open.Position && open.Captures[program.groups[0] - 1] is not null ) {
					state = open;
				} else {
					var span = new RegexCaptureSpan( open.Position, state.Position );
					foreach ( var group in program.groups ) { state = state.WithCapture( group, span ); }
				}
				open = null;
			}
		}

		private IEnumerable<RegexMatchState> FinishCycle( RegexMatchContext context, RegexMatchState state, HashSet<int> ends,
			Dictionary<int, HashSet<RegexMatchState>> terminals, HashSet<RegexMatchState> cycles ) {
			foreach ( var end in ends ) {
				context.RegisterState();
				var next = state.WithPosition( end );
				// At a given exit the suffix sees the same structural spans for these
				// direct aliases. The first register path determines what is reported.
				if ( !cycles.Add( next.ClearCaptures( program.groups[0] - 1, program.groups.Length ) ) ) { continue; }
				var spans = new HashSet<RegexCaptureSpan> { new( end, end ) };
				foreach ( var exit in terminals[end] ) {
					context.RegisterState();
					spans.Add( exit.Captures[reference.CaptureNumber - 1]!.Value );
				}
				yield return next.WithIntervalRegisters( IntervalRegisters.AtCycle( state, program.groups, [..spans] ) );
			}
		}
	}
}
