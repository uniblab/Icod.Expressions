namespace Icod.Expressions.Pcre;

// Keep original repeat boundaries for EOF attempts in the same word executor.
// Complete-mode admission/expansion has already succeeded and stays unchanged.
internal static class PcreWordPartialLowering {
	internal static PcreByteNode[][] Compile( PcreByteAlternatives root,
		IReadOnlyDictionary<PcreByteAlternatives, PcreWordGroup> complete, CancellationToken cancellationToken ) {
		var groups = new Dictionary<PcreByteAlternatives, PcreWordGroup>( ReferenceEqualityComparer.Instance );
		var pending = new Stack<(PcreByteAlternatives Body, bool Complete)>(); pending.Push( (root, false) );
		while ( pending.TryPop( out var item ) ) {
			cancellationToken.ThrowIfCancellationRequested();
			if ( groups.ContainsKey( item.Body ) ) { continue; }
			if ( !item.Complete ) {
				pending.Push( (item.Body, true) );
				foreach ( var branch in item.Body.Branches ) {
					foreach ( var source in branch ) {
						cancellationToken.ThrowIfCancellationRequested();
						var node = source is PcreByteRepeat repeat ? repeat.Child : source;
						if ( node is PcreByteGroup group ) { pending.Push( (group.Body, false) ); }
						else if ( node is PcreByteNoncapturingGroup noncapturing ) { pending.Push( (noncapturing.Body, false) ); }
					}
				}
				continue;
			}
			var branches = new PcreByteNode[item.Body.Branches.Count][];
			for ( var branch = 0; branch < branches.Length; branch++ ) {
				var source = item.Body.Branches[branch]; var nodes = new PcreByteNode[source.Count];
				for ( var index = 0; index < nodes.Length; index++ ) {
					cancellationToken.ThrowIfCancellationRequested();
					var node = source[index] is PcreByteRepeat repeat ? repeat.Child : source[index];
					var group = node switch {
						PcreByteGroup capture => groups[capture.Body] with { CaptureNumber = capture.Number },
						PcreByteNoncapturingGroup noncapturing => groups[noncapturing.Body], _ => null
					};
					nodes[index] = source[index] is PcreByteRepeat count
						? group is not null ? new PcreWordGroupRepeat( group, count.Minimum, count.Maximum, count.Greedy, true ) : count
						: group ?? node;
				}
				branches[branch] = nodes;
			}
			groups.Add( item.Body, complete[item.Body] with { Alternatives = branches } );
		}
		return groups[root].Alternatives;
	}
}
