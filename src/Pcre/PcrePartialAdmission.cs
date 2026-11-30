namespace Icod.Expressions.Pcre;

internal sealed record PcrePartialPlan( bool Nullable );

// Admission follows the whole owned tree, independent of lowering or search study.
internal static class PcrePartialAdmission {
	internal static PcrePartialPlan? Analyze( PcreByteAlternatives root, CancellationToken cancellationToken ) {
		var plans = new Dictionary<PcreByteAlternatives, PcrePartialPlan>( ReferenceEqualityComparer.Instance );
		var pending = new Stack<(PcreByteAlternatives Body, bool Complete)>(); pending.Push( (root, false) );
		while ( pending.TryPop( out var item ) ) {
			cancellationToken.ThrowIfCancellationRequested();
			if ( plans.ContainsKey( item.Body ) ) { continue; }
			if ( !item.Complete ) {
				pending.Push( (item.Body, true) );
				foreach ( var branch in item.Body.Branches ) {
					foreach ( var node in branch ) {
						cancellationToken.ThrowIfCancellationRequested();
						switch ( node ) {
							case PcreByteLiteral: break;
							case PcreByteGroup group: pending.Push( (group.Body, false) ); break;
							case PcreByteNoncapturingGroup group: pending.Push( (group.Body, false) ); break;
							default: return null;
						}
					}
				}
				continue;
			}
			var nullable = false;
			foreach ( var branch in item.Body.Branches ) {
				var branchNullable = true;
				foreach ( var node in branch ) {
					cancellationToken.ThrowIfCancellationRequested();
					if ( node is PcreByteLiteral ) { branchNullable = false; break; }
					var child = node is PcreByteGroup group ? group.Body : ((PcreByteNoncapturingGroup)node).Body;
					if ( !plans[child].Nullable ) { branchNullable = false; break; }
				}
				nullable |= branchNullable;
			}
			plans.Add( item.Body, new( nullable ) );
		}
		return plans[root];
	}
}
