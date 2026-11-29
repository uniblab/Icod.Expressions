namespace Icod.Expressions.Pcre;

internal readonly record struct PcreWordPrefix( int Width, ReadOnlyMemory<PcreByteLiteral> Literals, bool RequiresComparison );

// Bounded source proofs for native width-16 candidate search.
internal static class PcreWordStartStudy {
	private const int MaximumVisits = 1000;

	internal static bool HasUnfilteredFirstLineSkipEntry( PcreByteAlternatives root, bool utf, CancellationToken cancellationToken ) {
		// Forward SKIP enters native continue_match directly. Only a later
		// first-unit/prefix filter can enforce FIRSTLINE there. Prove a bounded
		// unfiltered root path; do not generalize the wider issue102 study.
		var visits = 0;
		foreach ( var branch in root.Branches ) {
			cancellationToken.ThrowIfCancellationRequested();
			if ( IsUnfiltered( branch ) ) { return true; }
		}
		return false;

		bool IsUnfiltered( IReadOnlyList<PcreByteNode> branch ) {
			var pending = new Stack<(PcreByteNode Node, int Depth)>();
			if ( !AddNodes( branch, 0 ) ) { return false; }
			while ( pending.TryPop( out var item ) ) {
				cancellationToken.ThrowIfCancellationRequested();
				if ( ++visits > MaximumVisits ) { return false; }
				switch ( item.Node ) {
					case PcreByteGroup group:
						if ( group.Body.Branches.Count != 1 || !AddNodes( group.Body.Branches[0], item.Depth + 1 ) ) { return false; }
						break;
					case PcreByteNoncapturingGroup group:
						if ( group.Body.Branches.Count != 1 || !AddNodes( group.Body.Branches[0], item.Depth + 1 ) ) { return false; }
						break;
					case PcreByteAtomic atomic: pending.Push( (atomic.Child, item.Depth) ); break;
					case PcreByteStaticConditional conditional:
						var selected = conditional.Value ? 0 : 1;
						if ( selected < conditional.Body.Branches.Count && !AddNodes( conditional.Body.Branches[selected], item.Depth + 1 ) ) { return false; }
						break;
					case PcreByteMatchStartReset or PcreByteAnchor or PcreByteSearchStart
						or PcreByteEndBeforeFinalLf or PcreByteWordBoundary or PcreByteLookbehind:
						break;
					case PcreByteLiteralAssertion assertion when !assertion.IsPositive || assertion.IsBehind || assertion.Bytes.IsEmpty:
						break;
					case PcreByteLookahead { IsPositive: false }: break;
					case PcreByteAssertionConditional:
						return true; // Native JIT prefix filtering stops at an assertion condition.
					case PcreByteRepeat { Maximum: 0 }: break;
					case PcreByteRepeat { Minimum: 0, Child: PcreByteLiteral }: break;
					case PcreBytePathMark or PcreByteBackreference or PcreByteSubroutineCall or PcreByteAccept:
						return true; // Native study/prefix scanning stops before any character.
					case PcreByteAny when utf:
						return true; // Native UTF prefix study stops at variable-width dot.
					case PcreByteAny or PcreByteGrapheme:
						return pending.Count == 0;
					case PcreByteClass characterClass:
						// Builtin byte types have native start bitmaps, unlike NOT,
						// terminal property/ALLANY atoms with the same prefix shape.
						return pending.Count == 0 && characterClass.PrefixAny
							&& characterClass.Set != PcreByteSet.Word && characterClass.Set != PcreByteSet.Word.Complement()
							&& characterClass.Set != PcreByteSet.Digit && characterClass.Set != PcreByteSet.Digit.Complement()
							&& characterClass.Set != PcreByteSet.WhiteSpace && characterClass.Set != PcreByteSet.WhiteSpace.Complement();
					case PcreByteScalarClass { Kind: PcreByteScalarClassKind.Letter }:
						return pending.Count == 0;
					case PcreByteScalarSet set when pending.Count == 0:
						if ( set.Negated && set.Source == PcreByteScalarSetSource.Literal ) { return true; }
						foreach ( var predicate in set.Predicates.Span ) {
							cancellationToken.ThrowIfCancellationRequested();
							if ( ++visits > MaximumVisits ) { return false; }
							if ( predicate.Kind == PcreByteScalarClassKind.Letter ) { return true; }
						}
						if ( !set.Negated && set.Predicates.Length == 2 ) {
							var first = set.Predicates.Span[0];
							var second = set.Predicates.Span[1];
							return first.Kind == second.Kind && first.Category == second.Category
								&& first.PropertyValue == second.PropertyValue && first.Negated != second.Negated;
						}
						return false;
					default: return false;
				}
			}
			return true; // A complete nullable path cannot supply a first-unit filter.

			bool AddNodes( IReadOnlyList<PcreByteNode> nodes, int depth ) {
				cancellationToken.ThrowIfCancellationRequested();
				if ( depth > 4 || nodes.Count > MaximumVisits - visits - pending.Count ) { return false; }
				for ( var index = nodes.Count - 1; index >= 0; index-- ) { pending.Push( (nodes[index], depth) ); }
				return true;
			}
		}
	}

	internal static bool HasLeadingLineAnchor( PcreByteAlternatives root, IEnumerable<PcreByteAlternatives> bodies,
		CancellationToken cancellationToken ) {
		// Only mandatory leading caret paths establish this bounded start-line
		// proof. Consuming prefixes, calls and optional groups do not qualify.
		var known = new Dictionary<PcreByteAlternatives, bool>( ReferenceEqualityComparer.Instance );
		var visits = 0;
		foreach ( var body in bodies ) {
			var anchored = body.Branches.Count > 0;
			foreach ( var branch in body.Branches ) {
				cancellationToken.ThrowIfCancellationRequested();
				if ( ++visits > MaximumVisits ) { return false; }
				var index = 0;
				while ( index < branch.Count && branch[index] is PcreBytePathMark ) {
					cancellationToken.ThrowIfCancellationRequested();
					if ( ++visits > MaximumVisits ) { return false; }
					index++;
				}
				var first = index == branch.Count ? null : branch[index];
				if ( first is PcreByteRepeat { Minimum: > 0 } repeat ) { first = repeat.Child; }
				var nested = first switch {
					PcreByteGroup group => group.Body,
					PcreByteNoncapturingGroup group => group.Body,
					PcreByteAtomic { Child: PcreByteNoncapturingGroup group } => group.Body,
					_ => null
				};
				anchored &= first is PcreByteLineAnchor { IsStart: true } or PcreByteAnchor { IsStart: true, IsLineBoundary: true }
					|| nested is not null && known.TryGetValue( nested, out var value ) && value;
			}
			known.Add( body, anchored );
		}
		return known.TryGetValue( root, out var result ) && result;
	}

	internal static PcreByteRepeat? FindLazyLiteralRetry( PcreByteAlternatives root, CancellationToken cancellationToken ) {
		// Native JIT detect_early_fail caches the initial endpoint of a leading
		// MINPLUS iterator. Bumpalong resumes one character beyond that endpoint,
		// even when PRUNE or an end-anchored ACCEPT abandons the lazy choices.
		// Qualify only these two linear shapes; groups retain their normal capture
		// boundaries, and calls, assertions, atomic/repeated groups and alternatives
		// do not participate in this proof.
		var nodes = new List<PcreByteNode>( 3 );
		var pending = new Stack<(PcreByteNode Node, int Depth)>();
		if ( root.Branches.Count != 1 ) { return null; }
		for ( var index = root.Branches[0].Count - 1; index >= 0; index-- ) { pending.Push( (root.Branches[0][index], 0) ); }
		while ( pending.TryPop( out var item ) ) {
			cancellationToken.ThrowIfCancellationRequested();
			var body = item.Node switch {
				PcreByteGroup group => group.Body,
				PcreByteNoncapturingGroup group => group.Body,
				_ => null
			};
			if ( body is not null ) {
				if ( item.Depth >= 4 || body.Branches.Count != 1 ) { return null; }
				for ( var index = body.Branches[0].Count - 1; index >= 0; index-- ) { pending.Push( (body.Branches[0][index], item.Depth + 1) ); }
			} else {
				if ( nodes.Count == 3 ) { return null; }
				nodes.Add( item.Node );
			}
		}
		if ( nodes.Count != 3 || nodes[0] is not PcreByteRepeat {
			Minimum: 1, Maximum: int.MaxValue, Greedy: false, Offset: -1,
			Child: PcreByteLiteral { Caseless: false } literal
		} repeat ) { return null; }
		return nodes[1] is PcreBytePrune && nodes[2] is PcreByteLiteral { Caseless: false } tail && tail.Value == literal.Value
			|| nodes[1] is PcreByteRepeat { Minimum: 0, Maximum: 1, Child: PcreByteLiteral { Caseless: false } optional }
				&& optional.Value == literal.Value && nodes[2] is PcreByteAccept ? repeat : null;
	}

	private readonly record struct First( bool Known, bool Empty, bool Cr, bool Lf );

	internal static bool IsUniversalExpression( PcreByteScalarExpression expression, bool utf, ref int remainingVisits,
		CancellationToken cancellationToken ) {
		// Constant range/Any algebra has a finite partition. Other properties
		// retain native XCLASS provenance and need separate qualification.
		var maximum = utf ? 0x10ffff : 0xffff;
		var boundaries = new SortedSet<int> { 0 };
		var terms = expression.Terms.Span;
		if ( terms.Length == 3 && terms[0].Operand is { } left && terms[1].Operand is { } right
			&& terms[2].Operation is PcreScalarSetOperation.Or or PcreScalarSetOperation.Xor
			&& left.Predicates.IsEmpty && right.Predicates.IsEmpty && left.Negated != right.Negated
			&& left.Caseless == right.Caseless && left.CaselessRestricted == right.CaselessRestricted
			&& left.Ranges.Span.SequenceEqual( right.Ranges.Span ) ) { return true; }
		foreach ( var term in expression.Terms.Span ) {
			cancellationToken.ThrowIfCancellationRequested();
			if ( remainingVisits-- <= 0 ) { return false; }
			if ( term.Operand is not { } operand ) { continue; }
			if ( operand.Caseless ) { return false; }
			foreach ( var predicate in operand.Predicates.Span ) {
				cancellationToken.ThrowIfCancellationRequested();
				if ( remainingVisits-- <= 0 || predicate.Category is not null || predicate.PropertyValue != 0 ) { return false; }
				if ( predicate.Kind == PcreByteScalarClassKind.AnyScalar ) { continue; }
				if ( predicate.Kind is not ( PcreByteScalarClassKind.AsciiDigit or PcreByteScalarClassKind.AsciiWord or PcreByteScalarClassKind.AsciiSpace
					or PcreByteScalarClassKind.Ascii or PcreByteScalarClassKind.AsciiAlnum or PcreByteScalarClassKind.AsciiAlpha
					or PcreByteScalarClassKind.AsciiBlank or PcreByteScalarClassKind.AsciiControl or PcreByteScalarClassKind.AsciiGraph
					or PcreByteScalarClassKind.AsciiLower or PcreByteScalarClassKind.AsciiPrintable or PcreByteScalarClassKind.AsciiPunctuation
					or PcreByteScalarClassKind.AsciiUpper or PcreByteScalarClassKind.AsciiHexDigit ) ) { return false; }
				for ( var value = 0; value <= 128; value++ ) { boundaries.Add( value ); }
			}
			foreach ( var range in operand.Ranges.Span ) {
				cancellationToken.ThrowIfCancellationRequested();
				if ( remainingVisits-- <= 0 ) { return false; }
				if ( range.Start <= maximum ) { boundaries.Add( range.Start ); }
				if ( range.End < maximum ) { boundaries.Add( range.End + 1 ); }
			}
		}
		var stack = new bool[expression.StackDepth];
		var work = 0;
		foreach ( var value in boundaries ) {
			var matched = PcreScalarClassExpression.Evaluate( expression.Terms, value, stack, false, false,
				ref work, remainingVisits, null, cancellationToken );
			if ( matched != 1 ) { remainingVisits -= work; return false; }
		}
		remainingVisits -= work;
		return true;
	}

	internal static bool HasLfStartClass( PcreByteAlternatives root, IEnumerable<PcreByteAlternatives> bodies,
		CancellationToken cancellationToken ) {
		var known = new Dictionary<PcreByteAlternatives, First>( ReferenceEqualityComparer.Instance );
		var visits = 0;
		foreach ( var body in bodies ) {
			var complete = new First( true, false, false, false );
			foreach ( var branch in body.Branches ) {
				var first = new First( true, true, false, false );
				foreach ( var node in branch ) {
					cancellationToken.ThrowIfCancellationRequested();
					if ( ++visits > MaximumVisits ) { return false; }
					var next = FirstNode( node );
					first = new( first.Known && next.Known, next.Empty, first.Cr || next.Cr, first.Lf || next.Lf );
					if ( !first.Empty ) { break; }
				}
				complete = new( complete.Known && first.Known, complete.Empty || first.Empty,
					complete.Cr || first.Cr, complete.Lf || first.Lf );
			}
			known.Add( body, complete );
		}
		var result = known[root];
		return result.Known && !result.Empty && !result.Cr && result.Lf;

		First FirstNode( PcreByteNode node ) {
			var optional = false;
			while ( node is PcreByteAtomic or PcreByteRepeat or PcreByteScriptRun ) {
				cancellationToken.ThrowIfCancellationRequested();
				if ( ++visits > MaximumVisits ) { return default; }
				if ( node is PcreByteRepeat repeat ) {
					if ( repeat.Maximum == 0 ) { return new( true, true, false, false ); }
					optional |= repeat.Minimum == 0;
					node = repeat.Child;
				} else { node = node is PcreByteAtomic atomic ? atomic.Child : ( (PcreByteScriptRun)node ).Child; }
			}
			var first = node switch {
				PcreByteLiteral value => new First( true, false, value.Value == '\r', value.Value == '\n' ),
				PcreByteGroup group => known[group.Body],
				PcreByteNoncapturingGroup group => known[group.Body],
				PcreByteScalarSet { Negated: false, Predicates.IsEmpty: true } set => FirstSet( set ),
				PcreByteScalarExpression expression => FirstExpression( expression ),
				_ => default
			};
			return first with { Empty = first.Empty || optional };
		}

		First FirstExpression( PcreByteScalarExpression expression ) {
			var stack = new bool[expression.StackDepth];
			// CR/LF have no case partners. Do not assume raw operands have the
			// sorted range closure used by Unicode caseless evaluation.
			var cr = PcreScalarClassExpression.Evaluate( expression.Terms, '\r', stack, false, false,
				ref visits, MaximumVisits, null, cancellationToken );
			var lf = PcreScalarClassExpression.Evaluate( expression.Terms, '\n', stack, false, false,
				ref visits, MaximumVisits, null, cancellationToken );
			return cr < 0 || lf < 0 ? default : new( true, false, cr > 0, lf > 0 );
		}

		First FirstSet( PcreByteScalarSet set ) {
			var cr = false;
			var lf = false;
			foreach ( var range in set.Ranges.Span ) {
				cancellationToken.ThrowIfCancellationRequested();
				if ( ++visits > MaximumVisits ) { return default; }
				cr |= range.Start <= '\r' && range.End >= '\r';
				lf |= range.Start <= '\n' && range.End >= '\n';
			}
			return new( true, false, cr, lf );
		}
	}

	internal static PcreWordPrefix? FindFixedPrefix( PcreByteAlternatives root, bool utf, CancellationToken cancellationToken ) {
		var pending = new Stack<PcreByteNode>();
		var visits = 0;
		var width = 0;
		PcreByteLiteral? literal = null;
		var restricted = false;
		if ( !AddBody( root ) ) { return null; }
		while ( pending.TryPop( out var node ) ) {
			cancellationToken.ThrowIfCancellationRequested();
			if ( ++visits > MaximumVisits ) { return null; }
			switch ( node ) {
				case PcreByteGroup group when width > 0 && literal is null && group.Body.Branches.Count > 1 && pending.Count == 0:
					return FinishAlternatives( group.Body );
				case PcreByteGroup group:
					if ( !AddBody( group.Body ) ) { return null; }
					break;
				case PcreByteNoncapturingGroup group when width > 0 && literal is null && group.Body.Branches.Count > 1 && pending.Count == 0:
					return FinishAlternatives( group.Body );
				case PcreByteNoncapturingGroup group:
					if ( !AddBody( group.Body ) ) { return null; }
					break;
				case PcreByteAtomic atomic: pending.Push( atomic.Child ); break;
				case PcreByteRepeat { Minimum: > 0 } repeat when repeat.Minimum == repeat.Maximum && repeat.Minimum < 12:
					for ( var copy = 0; copy < repeat.Minimum; copy++ ) { pending.Push( repeat.Child ); }
					break;
				case PcreByteLiteral value when width > 0 && literal is null: literal = value; break;
				case PcreByteAny any when !utf && literal is null: width++; restricted |= !any.DotAll; break;
				case PcreByteScalarClass { Kind: PcreByteScalarClassKind.AsciiSpace, Negated: false } when literal is null:
					width++; restricted = true; break;
				case PcreByteScalarClass { Kind: PcreByteScalarClassKind.UnicodeSpace, Negated: false } when !utf && literal is null:
					width++; restricted = true; break;
				case PcreByteScalarSet { Negated: false, Ranges.IsEmpty: true, Predicates.Length: 1 } set
					when literal is null && set.Predicates.Span[0] is { Negated: false } predicate
						&& ( predicate.Kind == PcreByteScalarClassKind.AsciiSpace
							|| !utf && predicate.Kind == PcreByteScalarClassKind.UnicodeSpace ):
					width++; restricted = true;
					break;
				case PcreByteScalarSet { Negated: true, Ranges.Length: 1, Predicates.IsEmpty: true, SourceLiteral: >= 0 } when !utf && literal is null:
					width++; restricted = true;
					break;
				default: return null;
			}
			if ( width >= 12 || pending.Count > MaximumVisits - visits ) { return null; }
		}
		return literal is null ? null : new( width, new[] { literal }, restricted && width > 1 );

		PcreWordPrefix? FinishAlternatives( PcreByteAlternatives body ) {
			var literals = new List<PcreByteLiteral>();
			foreach ( var branch in body.Branches ) {
				cancellationToken.ThrowIfCancellationRequested();
				if ( ++visits > MaximumVisits || branch.Count != 1 || branch[0] is not PcreByteLiteral { Caseless: false } value ) { return null; }
				literals.Add( value );
			}
			return new( width, literals.ToArray(), restricted && width > 1 );
		}

		bool AddBody( PcreByteAlternatives body ) {
			if ( body.Branches.Count != 1 || body.Branches[0].Count > MaximumVisits - pending.Count - visits ) { return false; }
			var branch = body.Branches[0];
			for ( var index = branch.Count - 1; index >= 0; index-- ) { pending.Push( branch[index] ); }
			return true;
		}
	}
}
