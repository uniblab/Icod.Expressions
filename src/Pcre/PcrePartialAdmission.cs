namespace Icod.Expressions.Pcre;

internal sealed record PcrePartialPlan( bool Nullable, bool HasRepetition = false, bool HasDotAll = false, bool HasBoundedDotAll = false, bool HasExpression = false ) {
	internal IReadOnlySet<PcreByteNode>? AllAnyAtoms { get; init; }
	internal bool HasLeftContext { get; init; }
	internal bool HasStartAssertion { get; init; }
	internal bool HasEndAssertion { get; init; }
	internal bool HasEndTail { get; init; }
	internal bool CanConsumeInput { get; init; }
	internal bool HasAssertions { get; init; }
	internal bool HasReferencesOrCalls { get; init; }
	internal bool HasConditions { get; init; }
	internal bool HasCutsOrMarks { get; init; }
	internal bool HasTerminalOrScript { get; init; }
	internal int MaximumLookbehind { get; init; }
	internal bool AllowsEmptyFrontier => Nullable || HasLeftContext;
}

// Admission follows the whole owned tree, independent of lowering or search study.
internal static class PcrePartialAdmission {
	internal static bool IsAtom( PcreByteNode node ) => node is PcreByteLiteral or PcreByteAny
		or PcreByteClass or PcreByteScalarClass or PcreByteScalarSet or PcreByteScalarExpression
		or PcreByteNewlineSequence or PcreByteGrapheme;

	internal static bool IsZeroWidth( PcreByteNode node ) => node is PcreByteAnchor or PcreByteLineAnchor
		or PcreByteEndBeforeFinalLf or PcreByteSearchStart or PcreByteMatchStartReset or PcreByteWordBoundary or PcreByteAccept or PcreByteFailure || IsCutOrMark( node );

	private static bool IsCutOrMark( PcreByteNode node ) => node is PcreBytePrune or PcreByteCommit or PcreByteThen
		or PcreByteSkip or PcreByteNamedSkip or PcreBytePathMark;

	internal static PcreByteNode Unwrap( PcreByteNode node ) {
		while ( node is PcreByteAtomic or PcreByteRepeat or PcreByteScriptRun ) {
			node = Child( node );
		}
		return node;
	}

	private static PcreByteNode Child( PcreByteNode node ) => node switch {
		PcreByteAtomic atomic => atomic.Child, PcreByteRepeat repeat => repeat.Child, _ => ( (PcreByteScriptRun)node ).Child
	};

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
		var hasLeftContext = false;
		var hasStartAssertion = false;
		var hasReferencesOrCalls = false;
		var hasConditions = false;
		var hasCutsOrMarks = false;
		var hasTerminalOrScript = false; var hasAccept = false; var hasSelectedReturns = false;
		var maximumLookbehind = 0;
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
						for ( var wrapper = source; wrapper is PcreByteAtomic or PcreByteRepeat or PcreByteScriptRun; wrapper = Child( wrapper ) ) {
							cancellationToken.ThrowIfCancellationRequested(); hasTerminalOrScript |= wrapper is PcreByteScriptRun;
						}
						var node = Unwrap( source );
						if ( node is PcreByteAssertionConditional predicateConditional ) {
							hasConditions = true;
							pending.Push( (predicateConditional.Body, false) );
							// The predicate is an owned assertion, independent of its arms.
							// Visit it even when a static or enclosing arm is unreachable.
							node = predicateConditional.Assertion;
						}
						if ( node is PcreByteBackreference or PcreByteSubroutineCall ) {
							hasReferencesOrCalls = true; hasSelectedReturns |= node is PcreByteSubroutineCall call && !call.ReturnedCaptures.IsEmpty; continue;
						}
						if ( node is PcreByteAccept or PcreByteFailure ) { hasTerminalOrScript = true; hasAccept |= node is PcreByteAccept; continue; }
						if ( IsCutOrMark( node ) ) { hasCutsOrMarks = true; continue; }
						if ( node is PcreByteLiteralAssertion literalAssertion ) {
							if ( literalAssertion.IsBehind ) {
								var width = 0;
								for ( var offset = 0; offset < literalAssertion.Bytes.Length; width++ ) {
									cancellationToken.ThrowIfCancellationRequested();
									var size = 1;
									if ( utf ) { PcreUtf8.TryRead( literalAssertion.Bytes.Span, offset, out _, out size ); }
									offset += size;
								}
								maximumLookbehind = Math.Max( maximumLookbehind, width );
								hasLeftContext |= width > 0;
							}
							continue;
						}
						if ( IsZeroWidth( node ) ) {
							hasLeftContext |= node is PcreByteWordBoundary or PcreByteAnchor { IsStart: true, IsLineBoundary: false };
							hasStartAssertion |= node is PcreByteAnchor { IsStart: true } or PcreByteLineAnchor { IsStart: true } or PcreByteSearchStart;
							continue;
						}
						if ( IsAtom( node ) ) {
							if ( IsAllAnyAtom( node, utf, word, cancellationToken ) ) { allAnyAtoms.Add( node ); }
							continue;
						}
						switch ( node ) {
							case PcreByteGroup group: pending.Push( (group.Body, false) ); break;
							case PcreByteNoncapturingGroup group: pending.Push( (group.Body, false) ); break;
							case PcreByteStaticConditional { IsDefinition: true } definition:
								hasReferencesOrCalls = true; pending.Push( (definition.Body, false) ); break;
							case PcreByteStaticConditional conditional:
								hasConditions = true; pending.Push( (conditional.Body, false) ); break;
							case PcreByteCaptureConditional conditional:
								hasConditions = true; pending.Push( (conditional.Body, false) ); break;
							case PcreByteRecursionConditional conditional:
								hasConditions = true; pending.Push( (conditional.Body, false) ); break;
							case PcreByteLookahead assertion: pending.Push( (assertion.Body, false) ); break;
							case PcreByteLookbehind assertion:
								foreach ( var width in assertion.BranchLengths.Span ) { cancellationToken.ThrowIfCancellationRequested(); maximumLookbehind = Math.Max( maximumLookbehind, width ); hasLeftContext |= width > 0; }
								pending.Push( (assertion.Body, false) ); break;
							default: return null;
						}
					}
				}
				continue;
			}
			var nullable = false; var hasRepetition = false; var hasDotAll = false; var hasBoundedDotAll = false; var hasExpression = false;
			var hasEnd = false; var hasEndTail = false; var canConsume = false;
			var hasAssertions = false;
			foreach ( var branch in item.Body.Branches ) {
				var branchNullable = true; var terminalLength = false;
				var seenEnd = false;
				foreach ( var source in branch ) {
					cancellationToken.ThrowIfCancellationRequested();
					var node = Unwrap( source );
					PcrePartialPlan? child = node switch {
						PcreByteGroup group => plans[group.Body], PcreByteNoncapturingGroup group => plans[group.Body],
						PcreByteLookahead assertion => plans[assertion.Body], PcreByteLookbehind assertion => plans[assertion.Body],
						PcreByteStaticConditional conditional => plans[conditional.Body],
						PcreByteCaptureConditional conditional => plans[conditional.Body],
						PcreByteRecursionConditional conditional => plans[conditional.Body],
						PcreByteAssertionConditional conditional => plans[conditional.Body], _ => null
					};
					var predicate = node is PcreByteAssertionConditional assertionConditional ? assertionConditional.Assertion : null;
					var predicatePlan = predicate switch {
						PcreByteLookahead ahead => plans[ahead.Body], PcreByteLookbehind behind => plans[behind.Body], _ => null
					};
					var assertionNode = node is PcreByteLookahead or PcreByteLookbehind or PcreByteLiteralAssertion;
					var definitionNode = node is PcreByteStaticConditional { IsDefinition: true };
					hasAssertions |= assertionNode || predicate is not null || child?.HasAssertions == true;
					// A zero-length boundary path can require nonempty left/right
					// context. HasLeftContext separately permits its empty frontier.
					var nodeNullable = child?.Nullable == true || IsZeroWidth( node );
					// An omitted false arm is empty. Native keeps both arm lengths in
					// its minimum-length metadata, including constant VERSION tests.
					nodeNullable |= node switch {
						PcreByteStaticConditional conditional => conditional.Body.Branches.Count == 1,
						PcreByteCaptureConditional conditional => conditional.Body.Branches.Count == 1,
						PcreByteRecursionConditional conditional => conditional.Body.Branches.Count == 1,
						PcreByteAssertionConditional conditional => conditional.Body.Branches.Count == 1, _ => false
					};
					if ( assertionNode ) { nodeNullable = true; }
					// Native treats references and integer call edges as potentially empty,
					// independently of the target's known literal length. Do not expand
					// call edges: recursive definitions remain finite owned source trees.
					if ( definitionNode || node is PcreByteBackreference or PcreByteSubroutineCall ) { nodeNullable = true; }
					var nodeHasEnd = child?.HasEndAssertion == true || node is PcreByteAnchor { IsStart: false }
						or PcreByteLineAnchor { IsStart: false } or PcreByteEndBeforeFinalLf;
					var nodeCanConsume = !assertionNode && !definitionNode && ( child?.CanConsumeInput == true || IsAtom( node )
						|| node is PcreByteBackreference or PcreByteSubroutineCall );
					var nodeEndTail = child?.HasEndTail == true;
					var expression = node is PcreByteScalarExpression || child?.HasExpression == true || predicatePlan?.HasExpression == true;
					var wrappers = new Stack<PcreByteNode>();
					for ( var wrapper = source; wrapper is PcreByteAtomic or PcreByteRepeat or PcreByteScriptRun; ) {
						cancellationToken.ThrowIfCancellationRequested(); wrappers.Push( wrapper );
						wrapper = Child( wrapper );
					}
					var dotAll = allAnyAtoms.Contains( node ) || child?.HasDotAll == true || predicatePlan?.HasDotAll == true;
					while ( wrappers.TryPop( out var wrapper ) ) {
						if ( wrapper is not PcreByteRepeat repeat ) { continue; }
						if ( expression ) { return null; }
						if ( repeat.Maximum == 0 ) { nodeHasEnd = false; nodeCanConsume = false; nodeEndTail = false; }
						else if ( repeat.Maximum > 1 && nodeHasEnd && nodeCanConsume ) { nodeEndTail = true; }
						nodeNullable |= repeat.Minimum == 0;
						hasRepetition = true;
						hasBoundedDotAll |= dotAll && repeat is { Greedy: true }
							&& repeat.Minimum < repeat.Maximum && repeat.Maximum < Int32.MaxValue;
					}
					hasEndTail |= nodeEndTail || seenEnd && nodeCanConsume;
					seenEnd |= nodeHasEnd;
					hasEnd |= nodeHasEnd;
					canConsume |= nodeCanConsume;
					// Native minimum-length study stops at a direct ACCEPT. Nested
					// terminals and FAIL retain their enclosing suffix lengths.
					if ( !terminalLength ) { branchNullable &= nodeNullable; }
					terminalLength |= ReferenceEquals( source, node ) && node is PcreByteAccept;
					hasExpression |= expression;
					hasRepetition |= child?.HasRepetition == true || predicatePlan?.HasRepetition == true;
					hasDotAll |= dotAll;
					hasBoundedDotAll |= child?.HasBoundedDotAll == true || predicatePlan?.HasBoundedDotAll == true;
				}
				nullable |= branchNullable;
			}
			plans.Add( item.Body, new( nullable, hasRepetition, hasDotAll, hasBoundedDotAll, hasExpression ) {
				HasEndAssertion = hasEnd, HasEndTail = hasEndTail, CanConsumeInput = canConsume,
				HasAssertions = hasAssertions
			} );
		}
		// The interpreter can return native INTERNAL (-44) for ACCEPT with
		// selected-capture calls. Keep whole-source partial admission deferred.
		if ( hasAccept && hasSelectedReturns ) { return null; }
		return plans[root] with { AllAnyAtoms = allAnyAtoms, HasLeftContext = hasLeftContext, HasStartAssertion = hasStartAssertion,
			HasReferencesOrCalls = hasReferencesOrCalls, HasConditions = hasConditions, HasCutsOrMarks = hasCutsOrMarks, HasTerminalOrScript = hasTerminalOrScript,
			MaximumLookbehind = Math.Max( maximumLookbehind, hasLeftContext ? 1 : 0 ) };
	}
}
