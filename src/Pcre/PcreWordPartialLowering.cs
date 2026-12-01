namespace Icod.Expressions.Pcre;

internal sealed record PcreWordPartialProgram( PcreByteNode[][] Branches, IReadOnlyDictionary<int, PcreByteNode[]> CallTargets );

// Keep original repeat boundaries for EOF attempts in the same word executor.
// Complete-mode admission/expansion has already succeeded and stays unchanged.
internal static class PcreWordPartialLowering {
	internal static PcreWordPartialProgram Compile( PcreByteAlternatives root,
		IReadOnlyDictionary<PcreByteAlternatives, PcreWordGroup> complete, CancellationToken cancellationToken,
		IReadOnlyDictionary<int, PcreByteGroup> callTargets, bool hasThen ) {
		var groups = new Dictionary<PcreByteAlternatives, PcreWordGroup>( ReferenceEqualityComparer.Instance );
		var behindBodies = new Dictionary<PcreByteAlternatives, PcreByteLookbehind>( ReferenceEqualityComparer.Instance );
		var pending = new Stack<(PcreByteAlternatives Body, bool Complete)>(); pending.Push( (root, false) );
		while ( pending.TryPop( out var item ) ) {
			cancellationToken.ThrowIfCancellationRequested();
			if ( groups.ContainsKey( item.Body ) ) { continue; }
			if ( !item.Complete ) {
				pending.Push( (item.Body, true) );
				foreach ( var branch in item.Body.Branches ) {
					foreach ( var source in branch ) {
						cancellationToken.ThrowIfCancellationRequested();
						var node = PcrePartialAdmission.Unwrap( source );
						if ( ConditionalBody( node ) is { } body ) { pending.Push( (body, false) ); }
						if ( node is PcreByteAssertionConditional predicate ) { node = predicate.Assertion; }
						if ( node is PcreByteGroup group ) { pending.Push( (group.Body, false) ); }
						else if ( node is PcreByteNoncapturingGroup noncapturing ) { pending.Push( (noncapturing.Body, false) ); }
						else if ( node is PcreByteStaticConditional { IsDefinition: true } definition ) { pending.Push( (definition.Body, false) ); }
						else if ( node is PcreByteLookahead ahead ) { pending.Push( (ahead.Body, false) ); }
						else if ( node is PcreByteLookbehind behind ) { behindBodies[behind.Body] = behind; pending.Push( (behind.Body, false) ); }
					}
				}
				continue;
			}
			var branches = new PcreByteNode[item.Body.Branches.Count][];
			for ( var branch = 0; branch < branches.Length; branch++ ) {
				var source = item.Body.Branches[branch]; var nodes = new PcreByteNode[source.Count];
				for ( var index = 0; index < nodes.Length; index++ ) {
					cancellationToken.ThrowIfCancellationRequested();
					var node = PcrePartialAdmission.Unwrap( source[index] );
					var group = node switch {
						PcreByteGroup capture => groups[capture.Body] with { CaptureNumber = capture.Number },
						PcreByteNoncapturingGroup noncapturing => groups[noncapturing.Body], _ => null
					};
					node = group ?? ( node switch {
						PcreByteLookahead ahead => new PcreWordAssertion( groups[ahead.Body], ahead.IsPositive, NonAtomic: ahead.NonAtomic ),
						PcreByteLookbehind behind => new PcreWordAssertion( groups[behind.Body], behind.IsPositive, true, behind.NonAtomic, behind.Minimum >= 0 ),
						PcreByteStaticConditional { IsDefinition: true } definition => new PcreWordGroupRepeat( groups[definition.Body], 0, 0, true, false ),
						_ when ConditionalBody( node ) is { } body => BuildConditional( node, groups[body], groups ),
						PcreByteAccept accept => new PcreWordAccept( CutMark( accept.WordName ) ),
						PcreByteFailure failure => new PcreWordFailure( CutMark( failure.WordName ) ),
						PcreBytePrune prune => new PcreWordCut( PcreWordCutKind.Prune, CutMark( prune.WordName ) ),
						PcreByteCommit commit => new PcreWordCut( PcreWordCutKind.Commit, CutMark( commit.WordName ) ),
						PcreByteThen then => new PcreWordCut( PcreWordCutKind.Then, CutMark( then.WordName ) ),
						PcreByteSkip => new PcreWordCut( PcreWordCutKind.Skip ),
						PcreByteNamedSkip skip => new PcreWordCut( PcreWordCutKind.Skip, SkipName: VisibleMark( skip.WordName! ) ),
						PcreBytePathMark mark => new PcreWordPathMark( VisibleMark( mark.WordName! ) ),
						_ => node
					} );
					var wrappers = new Stack<PcreByteNode>();
					for ( var wrapper = source[index]; wrapper is PcreByteAtomic or PcreByteRepeat or PcreByteScriptRun; ) {
						cancellationToken.ThrowIfCancellationRequested(); wrappers.Push( wrapper );
						wrapper = wrapper switch { PcreByteAtomic atomic => atomic.Child, PcreByteRepeat repeat => repeat.Child, _ => ( (PcreByteScriptRun)wrapper ).Child };
					}
					while ( wrappers.TryPop( out var wrapper ) ) {
						if ( wrapper is PcreByteAtomic ) { node = new PcreWordAtomic( AsGroup( node ) ); }
						else if ( wrapper is PcreByteScriptRun ) {
							node = node is PcreWordAtomic atomic ? new PcreWordScriptRun( atomic.Group, true ) : new PcreWordScriptRun( AsGroup( node ), false );
						}
						else {
							var count = (PcreByteRepeat)wrapper;
							if ( count.Minimum == 0 && node is PcreByteBackreference reference ) { node = reference with { SuppressUnsetPartial = true }; }
							var checkProgress = node switch {
								PcreWordAssertion => false, PcreByteBackreference => count.Offset < 0 && count.Minimum == 1,
								PcreByteSubroutineCall => count.Minimum == 1, _ => true
							};
							node = PcrePartialAdmission.IsAtom( node ) ? count with { Child = node }
								: new PcreWordGroupRepeat( AsGroup( node ), count.Minimum, count.Maximum, count.Greedy, checkProgress );
						}
					}
					nodes[index] = node;
				}
				branches[branch] = behindBodies.TryGetValue( item.Body, out var behindBody )
					? [new PcreWordReverse( behindBody.BranchLengths.Span[branch], behindBody.Minimum < 0 ? behindBody.BranchLengths.Span[branch] : behindBody.Minimum ), .. nodes] : nodes;
			}
			bool[]? checkEnds = null;
			if ( behindBodies.TryGetValue( item.Body, out var owner ) && owner.Minimum >= 0 ) {
				checkEnds = new bool[branches.Length];
				for ( var branch = 0; branch < branches.Length; branch++ ) { cancellationToken.ThrowIfCancellationRequested(); checkEnds[branch] = owner.BranchLengths.Span[branch] > owner.Minimum; }
			}
			groups.Add( item.Body, complete[item.Body] with { Alternatives = branches,
				SourceBranchStarts = Enumerable.Range( 0, branches.Length + 1 ).ToArray(), CheckAssertionEnds = checkEnds } );
		}
		var targets = new Dictionary<int, PcreByteNode[]>();
		foreach ( var (number, target) in callTargets ) {
			cancellationToken.ThrowIfCancellationRequested();
			// Calls enter the source body without closing its enclosing capture.
			// Integer edges preserve recursion without expanding the source graph.
			targets.Add( number, [groups[target.Body]] );
		}
		// THEN must retain the root's source alternative owner, just as complete
		// execution does. Nested bodies already retain their own boundaries.
		return new( hasThen ? [[groups[root]]] : groups[root].Alternatives, targets );
	}
	// These wrappers introduce no new source paths or admission capacity. The
	// complete compiler has already charged and checked all expansion metadata.
	private static PcreWordGroup AsGroup( PcreByteNode node ) => node as PcreWordGroup ?? new( [[node]], 1, 1, 0 );

	private static string VisibleMark( string name ) {
		var nul = name.IndexOf( '\0' );
		return nul < 0 ? name : name[..nul];
	}
	private static string? CutMark( string? name ) => name is { Length: > 0 } ? VisibleMark( name ) : null;

	private static PcreByteAlternatives? ConditionalBody( PcreByteNode node ) => node switch {
		PcreByteCaptureConditional conditional => conditional.Body, PcreByteRecursionConditional conditional => conditional.Body,
		PcreByteStaticConditional conditional => conditional.Body, PcreByteAssertionConditional conditional => conditional.Body, _ => null
	};

	private static PcreWordConditional BuildConditional( PcreByteNode node, PcreWordGroup body,
		IReadOnlyDictionary<PcreByteAlternatives, PcreWordGroup> groups ) {
		// Partial lowering retains one alternative per source arm. A failed arm
		// returns to its enclosing continuation; it cannot select the other arm.
		var whenTrue = body.Alternatives[0];
		var whenFalse = body.Alternatives.Length > 1 ? body.Alternatives[1] : [];
		if ( node is PcreByteCaptureConditional capture ) { return new( body, whenTrue, whenFalse, PcreWordConditionKind.Capture, capture.CaptureNumbers ); }
		if ( node is PcreByteRecursionConditional recursion ) { return new( body, whenTrue, whenFalse, PcreWordConditionKind.Recursion, recursion.GroupNumbers ); }
		if ( node is PcreByteStaticConditional constant ) { return new( body, whenTrue, whenFalse, PcreWordConditionKind.Constant, Value: constant.Value ); }
		var assertion = ( (PcreByteAssertionConditional)node ).Assertion switch {
			PcreByteLookahead ahead => new PcreWordAssertion( groups[ahead.Body], ahead.IsPositive, NonAtomic: ahead.NonAtomic ),
			PcreByteLookbehind behind => new PcreWordAssertion( groups[behind.Body], behind.IsPositive, true, behind.NonAtomic, behind.Minimum >= 0 ),
			_ => throw new InvalidOperationException( "Expected a word condition assertion." )
		};
		// Complete admission has already checked these same source facts.
		var metadata = body with {
			PathCount = body.PathCount * assertion.Group.PathCount,
			ExpandedNodes = body.ExpandedNodes + assertion.Group.ExpandedNodes + 2,
			UnboundedRepeats = body.UnboundedRepeats + assertion.Group.UnboundedRepeats
		};
		return new( metadata, whenTrue, whenFalse, PcreWordConditionKind.Assertion, Assertion: assertion );
	}
}
