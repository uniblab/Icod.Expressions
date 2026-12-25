namespace Icod.CommandFramework.RegularExpressions;

// Parse ranks are internal and are created only for the POSIX providers.
internal sealed class PosixCaptureTrace( PosixCaptureTrace? previous, PosixCaptureValue value ) {
	internal PosixCaptureTrace? Previous { get; } = previous;
	internal PosixCaptureValue Value { get; } = value;
	internal int Depth { get; } = ( previous?.Depth ?? 0 ) + 1;
}

// A view keeps the existing trace segment alive without copying each repetition prefix.
internal readonly struct PosixCaptureChildren {
	private readonly PosixCaptureTrace? end;
	private readonly PosixCaptureTrace? start;
	private readonly int[]? alternatives;
	internal int Count { get; }

	internal PosixCaptureChildren( PosixCaptureTrace? end, PosixCaptureTrace? start, int[]? alternatives ) {
		this.end = end;
		this.start = start;
		this.alternatives = alternatives;
		var count = ( end?.Depth ?? 0 ) - ( start?.Depth ?? 0 );
		if ( count < 0 || ( alternatives is not null && count != 1 ) ) {
			throw new InvalidOperationException( "POSIX parse trace lost its parent." );
		}
		Count = alternatives?.Length ?? count;
	}

	internal ReverseEnumerator Reverse() => new( end, start, alternatives );

	internal struct ReverseEnumerator {
		private readonly PosixCaptureTrace? start;
		private readonly PosixCaptureValue? selected;
		private readonly int[]? alternatives;
		private PosixCaptureTrace? next;
		private int index;
		internal PosixCaptureValue? Current { get; private set; }
		internal ReverseEnumerator( PosixCaptureTrace? end, PosixCaptureTrace? start, int[]? alternatives ) {
			this.start = start;
			this.alternatives = alternatives;
			selected = end?.Value;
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
			Current = next.Value;
			next = next.Previous;
			return true;
		}
	}
}

internal sealed class PosixCaptureValue(
	int id, int start, int end, PosixCaptureChildren children, bool minimal, bool hasMinimal, bool hasMinimalChildren
) {
	internal int Id { get; } = id;
	internal int Start { get; } = start;
	internal int Length { get; } = end - start;
	internal PosixCaptureChildren Children { get; } = children;
	internal bool Minimal { get; } = minimal;
	internal bool HasMinimal { get; } = hasMinimal;
	internal bool HasMinimalChildren { get; } = hasMinimalChildren;
}

internal static class PosixCaptureSelection {
	internal static RegexNode Decorate( RegexNode expression, CancellationToken cancellationToken ) {
		var nextId = 0;
		var decorated = Build( expression, ref nextId, cancellationToken );
		return decorated.HasMinimal || decorated.LastCapture > 0 ? decorated : expression;
	}

	internal static RegexMatchState? Select( IEnumerable<RegexMatchState> candidates, RegexMatchContext context ) {
		RegexMatchState? best = null;
		List<ShortestCandidate>? shortest = null;
		var keys = new SortedSet<(int Id, int Occurrence)>();
		foreach ( var candidate in candidates ) {
			context.CancellationToken.ThrowIfCancellationRequested();
			if ( candidate.PosixTrace?.Value.HasMinimal == true ) {
				shortest ??= [];
				var occurrences = ReadMinimalOccurrences( candidate.PosixTrace.Value, context );
				foreach ( var key in occurrences.Keys ) { keys.Add( key ); }
				shortest.Add( new( candidate, occurrences ) );
			} else if ( Prefer( candidate, best, context.CancellationToken ) ) {
				best = candidate;
			}
		}
		if ( shortest is null ) { return best; }
		// Eliminate longer uses of each shortest repetition before comparing whole spans.
		// An alternative that does not use that repetition remains eligible. A streaming
		// pairwise comparison would let an absent branch hide an earlier shorter use.
		foreach ( var key in keys ) {
			PosixCaptureValue? minimum = null;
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
			if ( !candidate.Rejected && Prefer( candidate.State, best, context.CancellationToken ) ) { best = candidate.State; }
		}
		return best;
	}

	private static Dictionary<(int Id, int Occurrence), PosixCaptureValue> ReadMinimalOccurrences(
		PosixCaptureValue root, RegexMatchContext context
	) {
		var values = new Dictionary<(int Id, int Occurrence), PosixCaptureValue>();
		var counts = new Dictionary<int, int>();
		var pending = new Stack<PosixCaptureValue>();
		pending.Push( root );
		while ( pending.TryPop( out var value ) ) {
			context.RegisterState();
			if ( !value.HasMinimal ) { continue; }
			if ( value.Minimal ) {
				counts.TryGetValue( value.Id, out var count );
				values.Add( ( value.Id, count ), value );
				counts[value.Id] = count + 1;
			}
			if ( !value.HasMinimalChildren ) { continue; }
			var children = value.Children.Reverse();
			while ( children.MoveNext() ) {
				if ( children.Current is { HasMinimal: true } child ) { pending.Push( child ); }
			}
		}
		return values;
	}

	private sealed class ShortestCandidate(
		RegexMatchState state, Dictionary<(int Id, int Occurrence), PosixCaptureValue> occurrences
	) {
		internal RegexMatchState State { get; } = state;
		internal Dictionary<(int Id, int Occurrence), PosixCaptureValue> Occurrences { get; } = occurrences;
		internal bool Rejected { get; set; }
	}

	internal static bool Prefer( RegexMatchState candidate, RegexMatchState? best, CancellationToken cancellationToken ) {
		if ( best is null || candidate.Position > best.Position ) { return true; }
		if ( candidate.Position < best.Position || candidate.PosixTrace is null || best.PosixTrace is null ) { return false; }
		// Compare parse trees, including noncapturing components and earlier iterations.
		// Ranking only the reported final captures would misorder a*(a*) and (a|aa)*.
		var pending = new Stack<(PosixCaptureValue? Left, PosixCaptureValue? Right)>();
		pending.Push( ( candidate.PosixTrace.Value, best.PosixTrace.Value ) );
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
				PosixCaptureValue? leftChild = null;
				PosixCaptureValue? rightChild = null;
				if ( index < left.Children.Count && leftChildren.MoveNext() ) { leftChild = leftChildren.Current; }
				if ( index < right.Children.Count && rightChildren.MoveNext() ) { rightChild = rightChildren.Current; }
				pending.Push( ( leftChild, rightChild ) );
			}
		}
		return false;
	}

	private static PosixCaptureNode Build( RegexNode source, ref int nextId, CancellationToken cancellationToken ) {
		cancellationToken.ThrowIfCancellationRequested();
		var id = nextId++;
		var children = new List<PosixCaptureNode>();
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
		var hasMinimalChildren = children.Any( child => child.HasMinimal );
		var hasMinimal = minimal || hasMinimalChildren;
		return new PosixCaptureNode( node, id, capture, lastCapture, minimal, hasMinimal, hasMinimalChildren,
			source is AlternationRegexNode ? children.Select( child => child.Id ).ToArray() : null );
	}

	private sealed class PosixCaptureNode(
		RegexNode inner, int id, int capture, int lastCapture, bool minimal, bool hasMinimal, bool hasMinimalChildren, int[]? alternatives
	) : RegexNode {
		internal int Id => id;
		internal int LastCapture => lastCapture;
		internal bool HasMinimal => hasMinimal;

		internal override IEnumerable<RegexMatchState> Match( RegexMatchContext context, RegexMatchState state ) {
			context.RegisterState();
			var prefix = state.PosixTrace;
			var start = state.Position;
			// A child capture must belong to the final match of its containing group.
			if ( capture > 0 ) { state = state.ClearCaptures( capture - 1, lastCapture - capture + 1 ); }
			foreach ( var result in inner.Match( context, state ) ) {
				context.RegisterState();
				var children = new PosixCaptureChildren( result.PosixTrace, prefix, alternatives );
				var value = new PosixCaptureValue( id, start, result.Position, children, minimal, hasMinimal, hasMinimalChildren );
				yield return result.WithPosixTrace( new PosixCaptureTrace( prefix, value ) );
			}
		}
	}
}
