namespace Icod.Expressions.Pcre;

internal sealed record PcrePartialPlan( bool Nullable, bool HasRepetition = false, bool HasDotAll = false, bool HasBoundedDotAll = false, bool HasExpression = false ) {
	internal IReadOnlySet<PcreByteNode>? AllAnyAtoms { get; init; }
}

// Admission follows the whole owned tree, independent of lowering or search study.
internal static class PcrePartialAdmission {
	internal static bool IsAtom( PcreByteNode node ) => node is PcreByteLiteral or PcreByteAny
		or PcreByteClass or PcreByteScalarClass or PcreByteScalarSet or PcreByteScalarExpression
		or PcreByteNewlineSequence or PcreByteGrapheme;

	internal static PcreByteNode Unwrap( PcreByteNode node ) {
		while ( node is PcreByteAtomic or PcreByteRepeat ) {
			node = node is PcreByteAtomic atomic ? atomic.Child : ( (PcreByteRepeat)node ).Child;
		}
		return node;
	}

	internal static bool IsAllAnyAtom( PcreByteNode node, bool utf, bool word = false, CancellationToken cancellationToken = default ) {
		if ( node is PcreByteAny { DotAll: true } or PcreByteScalarClass { Kind: PcreByteScalarClassKind.AnyScalar, Negated: false } ) { return true; }
		if ( node is PcreByteClass bytes ) { return bytes.Set == PcreByteSet.AllBytes && bytes.PrefixKind is PcreByteClassPrefix.Exact or PcreByteClassPrefix.AnyProperty; }
		if ( node is not PcreByteScalarSet set ) { return false; }
		if ( set.Negated ) { return set.Ranges.IsEmpty && set.Predicates.IsEmpty; }
		var maximum = utf ? 0x10FFFF : word ? 0xFFFF : 255;
		foreach ( var range in set.Ranges.Span ) { cancellationToken.ThrowIfCancellationRequested(); if ( range.Start == 0 && range.End >= maximum ) { return true; } }
		var seen = new HashSet<PcreByteScalarPredicate>();
		foreach ( var predicate in set.Predicates.Span ) {
			cancellationToken.ThrowIfCancellationRequested();
			if ( predicate is { Kind: PcreByteScalarClassKind.AnyScalar, Negated: false } ) { return true; }
			// Unicode property pairs retain native XCLASS partial checks under UCP.
			if ( predicate.Kind is not (PcreByteScalarClassKind.AsciiSpace or PcreByteScalarClassKind.AsciiDigit or PcreByteScalarClassKind.AsciiWord) ) { continue; }
			if ( seen.Contains( predicate with { Negated = !predicate.Negated } ) ) { return true; }
			seen.Add( predicate );
		}
		return false;
	}

	internal static PcrePartialPlan? Analyze( PcreByteAlternatives root, CancellationToken cancellationToken, bool utf = false, bool word = false ) {
		var allAnyAtoms = new HashSet<PcreByteNode>( ReferenceEqualityComparer.Instance );
		var plans = new Dictionary<PcreByteAlternatives, PcrePartialPlan>( ReferenceEqualityComparer.Instance );
		var pending = new Stack<(PcreByteAlternatives Body, bool Complete)>(); pending.Push( (root, false) );
		while ( pending.TryPop( out var item ) ) {
			cancellationToken.ThrowIfCancellationRequested();
			if ( plans.ContainsKey( item.Body ) ) { continue; }
			if ( !item.Complete ) {
				pending.Push( (item.Body, true) );
				foreach ( var branch in item.Body.Branches ) {
					foreach ( var source in branch ) {
						cancellationToken.ThrowIfCancellationRequested();
						var node = Unwrap( source );
						if ( IsAtom( node ) ) {
							if ( IsAllAnyAtom( node, utf, word, cancellationToken ) ) { allAnyAtoms.Add( node ); }
							continue;
						}
						switch ( node ) {
							case PcreByteGroup group: pending.Push( (group.Body, false) ); break;
							case PcreByteNoncapturingGroup group: pending.Push( (group.Body, false) ); break;
							default: return null;
						}
					}
				}
				continue;
			}
			var nullable = false; var hasRepetition = false; var hasDotAll = false; var hasBoundedDotAll = false; var hasExpression = false;
			foreach ( var branch in item.Body.Branches ) {
				var branchNullable = true;
				foreach ( var source in branch ) {
					cancellationToken.ThrowIfCancellationRequested();
					var node = Unwrap( source );
					PcrePartialPlan? child = node switch {
						PcreByteGroup group => plans[group.Body], PcreByteNoncapturingGroup group => plans[group.Body], _ => null
					};
					var nodeNullable = child?.Nullable == true;
					var expression = node is PcreByteScalarExpression || child?.HasExpression == true;
					var wrappers = new Stack<PcreByteNode>();
					for ( var wrapper = source; wrapper is PcreByteAtomic or PcreByteRepeat; ) {
						cancellationToken.ThrowIfCancellationRequested(); wrappers.Push( wrapper );
						wrapper = wrapper is PcreByteAtomic atomic ? atomic.Child : ( (PcreByteRepeat)wrapper ).Child;
					}
					var dotAll = allAnyAtoms.Contains( node ) || child?.HasDotAll == true;
					while ( wrappers.TryPop( out var wrapper ) ) {
						if ( wrapper is not PcreByteRepeat repeat ) { continue; }
						if ( expression ) { return null; }
						nodeNullable |= repeat.Minimum == 0;
						hasRepetition = true;
						hasBoundedDotAll |= dotAll && repeat is { Greedy: true }
							&& repeat.Minimum < repeat.Maximum && repeat.Maximum < Int32.MaxValue;
					}
					branchNullable &= nodeNullable;
					hasExpression |= expression;
					hasRepetition |= child?.HasRepetition == true;
					hasDotAll |= dotAll;
					hasBoundedDotAll |= child?.HasBoundedDotAll == true;
				}
				nullable |= branchNullable;
			}
			plans.Add( item.Body, new( nullable, hasRepetition, hasDotAll, hasBoundedDotAll, hasExpression ) );
		}
		return plans[root] with { AllAnyAtoms = allAnyAtoms };
	}
}
