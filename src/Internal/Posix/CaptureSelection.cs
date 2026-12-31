using Icod.Expressions.Internal.Matching;

namespace Icod.Expressions.Internal.Posix;

// Parse ranks are internal and are created only for the POSIX providers.
internal sealed class CaptureTrace(
	int id, int start, int end, CaptureChildren children, bool minimal, int minimalOperators
) {
	internal CaptureTrace? Previous => Children.Prefix;
	internal int Depth { get; } = ( children.Prefix?.Depth ?? 0 ) + 1;
	internal int Id { get; } = id;
	internal int Start { get; } = start;
	internal int Length { get; } = end - start;
	internal CaptureChildren Children { get; } = children;
	internal bool Minimal { get; } = minimal;
	// Count syntax nodes once at compile time, independent of runtime participation.
	internal int MinimalOperators { get; } = minimalOperators;
	internal bool HasMinimalChildren => MinimalOperators > ( Minimal ? 1 : 0 );
}

// A view keeps the existing trace segment alive without copying each repetition prefix.
internal readonly struct CaptureChildren {
	private readonly CaptureTrace? end;
	internal CaptureTrace? Prefix { get; }
	private readonly int[]? alternatives;
	internal int Count { get; }

	internal CaptureChildren( CaptureTrace? end, CaptureTrace? start, int[]? alternatives ) {
		this.end = end;
		Prefix = start;
		this.alternatives = alternatives;
		var count = ( end?.Depth ?? 0 ) - ( start?.Depth ?? 0 );
		if ( count < 0 || ( alternatives is not null && count != 1 ) ) {
			throw new InvalidOperationException( "POSIX parse trace lost its parent." );
		}
		Count = alternatives?.Length ?? count;
	}

	internal ReverseEnumerator Reverse() => new( end, Prefix, alternatives );

	internal struct ReverseEnumerator {
		private readonly CaptureTrace? start;
		private readonly CaptureTrace? selected;
		private readonly int[]? alternatives;
		private CaptureTrace? next;
		private int index;
		internal CaptureTrace? Current { get; private set; }
		internal ReverseEnumerator( CaptureTrace? end, CaptureTrace? start, int[]? alternatives ) {
			this.start = start;
			this.alternatives = alternatives;
			selected = end;
			next = end;
			index = ( alternatives?.Length ?? 0 ) - 1;
		}
		internal bool MoveNext() {
			if ( alternatives is not null ) {
				if ( index < 0 ) { return false; }
				Current = selected!.Id == alternatives[index--] ? selected : null;
				return true;
			}
			if ( ReferenceEquals( next, start ) ) { return false; }
			if ( next is null ) { throw new InvalidOperationException( "POSIX parse trace lost its parent." ); }
			Current = next;
			next = next.Previous;
			return true;
		}
	}
}

internal static class CaptureSelection {
	internal static RegexNode Decorate( RegexNode expression, CancellationToken cancellationToken ) {
		var nextId = 0;
		var decorated = Build( expression, ref nextId, cancellationToken );
		return decorated.MinimalOperators != 0 || decorated.LastCapture > 0 ? decorated : expression;
	}

	internal static RegexMatchState? Select( IEnumerable<RegexMatchState> candidates, RegexMatchContext context ) {
		RegexMatchState? best = null;
		var order = new CaptureOrder( context.CancellationToken );
		SingleShortest? single = null;
		List<ShortestCandidate>? shortest = null;
		SortedSet<(int Id, int Occurrence)>? keys = null;
		Stack<CaptureTrace>? pending = null;
		List<CaptureTrace>? occurrences = null;
		foreach ( var candidate in candidates ) {
			context.CancellationToken.ThrowIfCancellationRequested();
			if ( candidate.PosixTrace is not { MinimalOperators: > 0 } root ) {
				if ( order.Prefer( candidate, best ) ) { best = candidate; }
				continue;
			}
			pending ??= [];
			occurrences ??= [];
			ReadMinimalOccurrences( root, context, pending, occurrences );
			if ( root.MinimalOperators == 1 ) {
				single ??= new( context.CancellationToken );
				single.Add( candidate, occurrences, ref order );
			} else {
				// With several operators a path may omit an earlier key and
				// rejoin at a later one. Keep the general qualification passes.
				shortest ??= [];
				keys ??= [];
				var indexed = new ShortestCandidate( candidate, occurrences, context.CancellationToken );
				foreach ( var key in indexed.Occurrences.Keys ) { keys.Add( key ); }
				shortest.Add( indexed );
			}
		}
		if ( single is not null ) { return single.Finish( context, ref order ); }
		if ( shortest is null || keys is null ) { return best; }
		// Eliminate longer uses of each shortest repetition before comparing whole spans.
		// An alternative that does not use that repetition remains eligible. A streaming
		// pairwise comparison would let an absent branch hide an earlier shorter use.
		foreach ( var key in keys ) {
			CaptureTrace? minimum = null;
			foreach ( var candidate in shortest ) {
				context.RegisterState();
				if ( candidate.Rejected || !candidate.Occurrences.TryGetValue( key, out var value ) ) { continue; }
				if ( minimum is null || value.Start < minimum.Start ||
					( value.Start == minimum.Start && value.Length < minimum.Length ) ) { minimum = value; }
			}
			if ( minimum is null ) { continue; }
			foreach ( var candidate in shortest ) {
				context.RegisterState();
				if ( candidate.Occurrences.TryGetValue( key, out var value ) &&
					( value.Start != minimum.Start || value.Length != minimum.Length ) ) { candidate.Rejected = true; }
			}
		}
		foreach ( var candidate in shortest ) {
			context.CancellationToken.ThrowIfCancellationRequested();
			if ( !candidate.Rejected && order.Prefer( candidate.State, best ) ) { best = candidate.State; }
		}
		return best;
	}

	private static void ReadMinimalOccurrences( CaptureTrace root, RegexMatchContext context,
		Stack<CaptureTrace> pending, List<CaptureTrace> occurrences ) {
		occurrences.Clear();
		pending.Push( root );
		while ( pending.TryPop( out var value ) ) {
			context.RegisterState();
			if ( value.Minimal ) { occurrences.Add( value ); }
			if ( !value.HasMinimalChildren ) { continue; }
			var children = value.Children.Reverse();
			while ( children.MoveNext() ) {
				context.CancellationToken.ThrowIfCancellationRequested();
				if ( children.Current is { MinimalOperators: > 0 } child ) { pending.Push( child ); }
			}
		}
	}

	private sealed class ShortestCandidate {
		internal RegexMatchState State { get; }
		internal Dictionary<(int Id, int Occurrence), CaptureTrace> Occurrences { get; } = [];
		internal bool Rejected { get; set; }

		internal ShortestCandidate( RegexMatchState state, List<CaptureTrace> occurrences, CancellationToken token ) {
			State = state;
			var counts = new Dictionary<int, int>();
			foreach ( var value in occurrences ) {
				token.ThrowIfCancellationRequested();
				counts.TryGetValue( value.Id, out var count );
				Occurrences.Add( ( value.Id, count ), value );
				counts[value.Id] = count + 1;
			}
		}
	}

	// For one shortest operator the keys of every path are exactly 0..n-1.
	// A missing occurrence ends that path's constraints. Keep its best whole
	// match at that depth while longer paths compete on the next occurrence.
	private sealed class SingleShortest( CancellationToken token ) {
		private readonly List<(int Start, int Length, RegexMatchState? Best)> prefixes = [default];
		private int longest;
		private long candidates;

		internal void Add( RegexMatchState candidate, List<CaptureTrace> occurrences, ref CaptureOrder order ) {
			candidates++;
			longest = Math.Max( longest, occurrences.Count );
			for ( var i = 0; i < occurrences.Count; i++ ) {
				token.ThrowIfCancellationRequested();
				var value = occurrences[i];
				var depth = i + 1;
				if ( depth < prefixes.Count ) {
					var previous = prefixes[depth];
					if ( value.Start == previous.Start && value.Length == previous.Length ) { continue; }
					if ( value.Start > previous.Start ||
						( value.Start == previous.Start && value.Length > previous.Length ) ) { return; }
					// This occurrence improved. Discard only paths that used it.
					prefixes.RemoveRange( depth, prefixes.Count - depth );
				}
				prefixes.Add( ( value.Start, value.Length, null ) );
			}
			var slot = prefixes[occurrences.Count];
			if ( order.Prefer( candidate, slot.Best ) ) {
				prefixes[occurrences.Count] = ( slot.Start, slot.Length, candidate );
			}
		}

		internal RegexMatchState? Finish( RegexMatchContext context, ref CaptureOrder order ) {
			// Preserve the two original passes. Every observed key scanned all
			// candidates once. Only keys on the winning prefix had a minimum
			// and charged a second scan, including previously rejected paths.
			context.RegisterStates( candidates * ( longest + (long)prefixes.Count - 1 ) );
			RegexMatchState? best = null;
			foreach ( var slot in prefixes ) {
				context.CancellationToken.ThrowIfCancellationRequested();
				if ( slot.Best is { } state && order.Prefer( state, best ) ) { best = state; }
			}
			return best;
		}
	}

	private struct CaptureOrder( CancellationToken cancellationToken ) {
		private Stack<(CaptureTrace? Left, CaptureTrace? Right)>? pending;

		internal bool Prefer( RegexMatchState candidate, RegexMatchState? best ) {
			if ( best is null || candidate.Position > best.Position ) { return true; }
			if ( candidate.Position < best.Position || candidate.PosixTrace is null || best.PosixTrace is null ) { return false; }
			// Compare parse trees, including noncapturing components and earlier iterations.
			// Ranking only the reported final captures would misorder a*(a*) and (a|aa)*.
			pending ??= [];
			pending.Clear();
			pending.Push( ( candidate.PosixTrace, best.PosixTrace ) );
			while ( pending.TryPop( out var pair ) ) {
				cancellationToken.ThrowIfCancellationRequested();
				var left = pair.Left;
				var right = pair.Right;
				if ( ReferenceEquals( left, right ) ) { continue; }
				if ( left is null ) { return false; }
				if ( right is null ) { return true; }
				if ( left.Length != right.Length ) { return left.Length > right.Length; }
				if ( left.Start != right.Start ) { return left.Start < right.Start; }
				var leftChildren = left.Children.Reverse();
				var rightChildren = right.Children.Reverse();
				for ( var index = Math.Max( left.Children.Count, right.Children.Count ) - 1; index >= 0; index-- ) {
					cancellationToken.ThrowIfCancellationRequested();
					CaptureTrace? leftChild = null;
					CaptureTrace? rightChild = null;
					if ( index < left.Children.Count && leftChildren.MoveNext() ) { leftChild = leftChildren.Current; }
					if ( index < right.Children.Count && rightChildren.MoveNext() ) { rightChild = rightChildren.Current; }
					pending.Push( ( leftChild, rightChild ) );
				}
			}
			return false;
		}
	}

	private static CaptureNode Build( RegexNode source, ref int nextId, CancellationToken cancellationToken ) {
		cancellationToken.ThrowIfCancellationRequested();
		var id = nextId++;
		var children = new List<CaptureNode>();
		RegexNode node;
		var capture = source is GroupRegexNode group ? group.CaptureNumber : 0;
		switch ( source ) {
			case SequenceRegexNode sequence:
				foreach ( var child in sequence.Nodes ) { children.Add( Build( child, ref nextId, cancellationToken ) ); }
				node = new SequenceRegexNode( children );
				break;
			case AlternationRegexNode alternative:
				foreach ( var child in alternative.Alternatives ) { children.Add( Build( child, ref nextId, cancellationToken ) ); }
				node = new AlternationRegexNode( children );
				break;
			case GroupRegexNode captured:
				children.Add( Build( captured.Expression, ref nextId, cancellationToken ) );
				node = new GroupRegexNode( captured.CaptureNumber, children[0] );
				break;
			case RepeatRegexNode repetition:
				children.Add( Build( repetition.Expression, ref nextId, cancellationToken ) );
				node = new RepeatRegexNode( children[0], repetition.Minimum, repetition.Maximum, repetition.Minimal );
				break;
			default:
				node = source;
				break;
		}
		var lastCapture = Math.Max( capture, children.Count == 0 ? 0 : children.Max( child => child.LastCapture ) );
		var minimal = source is RepeatRegexNode { Minimal: true };
		var minimalOperators = ( minimal ? 1 : 0 ) + children.Sum( child => child.MinimalOperators );
		return new CaptureNode( node, id, capture, lastCapture, minimal, minimalOperators,
			source is AlternationRegexNode ? children.Select( child => child.Id ).ToArray() : null );
	}

	private sealed class CaptureNode(
		RegexNode inner, int id, int capture, int lastCapture, bool minimal, int minimalOperators, int[]? alternatives
	) : RegexNode {
		internal override bool AppendsTrace => true;
		internal int Id => id;
		internal int LastCapture => lastCapture;
		internal int MinimalOperators => minimalOperators;

		internal override IEnumerable<RegexMatchState> Match( RegexMatchContext context, RegexMatchState state ) {
			context.RegisterState();
			var prefix = state.PosixTrace;
			var start = state.Position;
			// A child capture must belong to the final match of its containing group.
			if ( capture > 0 ) { state = state.ClearCaptures( capture - 1, lastCapture - capture + 1 ); }
			foreach ( var result in inner.Match( context, state ) ) {
				context.RegisterState();
				var children = new CaptureChildren( result.PosixTrace, prefix, alternatives );
				yield return result.WithPosixTrace( new CaptureTrace( id, start, result.Position, children, minimal, minimalOperators ) );
			}
		}
	}
}
