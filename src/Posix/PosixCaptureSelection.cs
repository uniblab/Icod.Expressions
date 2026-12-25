namespace Icod.CommandFramework.RegularExpressions;

// Parse ranks are internal and are created only for the POSIX providers.
internal sealed class PosixCaptureTrace( PosixCaptureTrace? previous, PosixCaptureValue value ) {
	internal PosixCaptureTrace? Previous { get; } = previous;
	internal PosixCaptureValue Value { get; } = value;
}

internal sealed class PosixCaptureValue( int id, int start, int end, PosixCaptureValue?[] children ) {
	internal int Id { get; } = id;
	internal int Start { get; } = start;
	internal int Length { get; } = end - start;
	internal PosixCaptureValue?[] Children { get; } = children;
}

internal static class PosixCaptureSelection {
	internal static RegexNode Decorate( RegexNode expression, CancellationToken cancellationToken ) {
		var nextId = 0;
		return Build( expression, ref nextId, cancellationToken );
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
			for ( var index = Math.Max( left.Children.Length, right.Children.Length ) - 1; index >= 0; index-- ) {
				pending.Push( ( index < left.Children.Length ? left.Children[index] : null,
					index < right.Children.Length ? right.Children[index] : null ) );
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
				node = new RepeatRegexNode( children[0], repetition.Minimum, repetition.Maximum );
				break;
			default:
				node = source;
				break;
		}
		var lastCapture = Math.Max( capture, children.Count == 0 ? 0 : children.Max( child => child.LastCapture ) );
		return new PosixCaptureNode( node, id, capture, lastCapture,
			source is AlternationRegexNode ? children.Select( child => child.Id ).ToArray() : null );
	}

	private sealed class PosixCaptureNode(
		RegexNode inner, int id, int capture, int lastCapture, int[]? alternatives
	) : RegexNode {
		internal int Id => id;
		internal int LastCapture => lastCapture;

		internal override IEnumerable<RegexMatchState> Match( RegexMatchContext context, RegexMatchState state ) {
			context.RegisterState();
			var prefix = state.PosixTrace;
			var start = state.Position;
			// A child capture must belong to the final match of its containing group.
			if ( capture > 0 ) { state = state.ClearCaptures( capture - 1, lastCapture - capture + 1 ); }
			foreach ( var result in inner.Match( context, state ) ) {
				context.RegisterState();
				var children = new List<PosixCaptureValue>();
				for ( var trace = result.PosixTrace; !ReferenceEquals( trace, prefix ); trace = trace.Previous ) {
					context.CancellationToken.ThrowIfCancellationRequested();
					if ( trace is null ) { throw new InvalidOperationException( "POSIX parse trace lost its parent." ); }
					children.Add( trace.Value );
				}
				children.Reverse();
				PosixCaptureValue?[] values = alternatives is null ? children.ToArray()
					: alternatives.Select( branch => children.SingleOrDefault( value => value.Id == branch ) ).ToArray();
				var value = new PosixCaptureValue( id, start, result.Position, values );
				yield return result.WithPosixTrace( new PosixCaptureTrace( prefix, value ) );
			}
		}
	}
}
