using System.Globalization;
using System.Numerics;
using System.Text;

namespace Icod.Expressions.Pcre;

internal enum PcreByteOpcode {
	Literal,
	Any,
	ScalarClass,
	ScalarSet,
	ScalarExpression,
	Class,
	Backreference,
	CaptureTest,
	RecursionTest,
	Call,
	Return,
	WordBoundary,
	AssertLiteral,
	Reverse,
	ReverseRange,
	ReverseEnd,
	AssertionEnter,
	AssertionExit,
	Start,
	SearchStart,
	End,
	StartLine,
	EndLine,
	EndBeforeFinalLf,
	CaptureStart,
	CaptureEnd,
	Split,
	Jump,
	Mark,
	Progress,
	AtomicEnter,
	AtomicExit,
	Accept,
	Fail,
	Grapheme,
	ScriptRunCheck,
	EarlyAccept,
	Prune,
	Skip,
	SkipNamed,
	Commit,
	Then,
	ThenMark,
	PathMark,
	PruneRepeatStart,
	PruneRepeatEnd
}

internal sealed record PcreByteInstruction(
	PcreByteOpcode Opcode, int First = 0, int Second = 0, PcreByteSet Set = default,
	ReadOnlyMemory<byte> Bytes = default, ReadOnlyMemory<PcreByteScalarRange> Ranges = default,
	ReadOnlyMemory<PcreByteScalarPredicate> Predicates = default, UnicodeCategory? Category = null,
	bool Caseless = false, bool CaselessRestricted = false, ReadOnlyMemory<int> CaptureNumbers = default,
	bool SkipCrLfAfterRepeat = false, int PropertyValue = 0, ReadOnlyMemory<PcreScalarSetTerm> Terms = default
) {
	internal bool CommitOptional { get; init; }
	internal bool SuppressEmptyPartial { get; init; }
	internal bool SuppressCrPartial { get; init; }
	internal bool SuppressUnsetPartial { get; init; }
	internal int PartialCrRepeatExit { get; init; } = -1;
}

internal readonly record struct PcreBytePrefixLiteral( int ByteOffset, int Value, bool Caseless, bool CaselessRestricted );

internal sealed record PcreByteProgram(
	PcreByteInstruction[] Instructions, int MarkCount, bool HasCaselessComparisons, bool Utf8, bool MatchInvalidUtf,
	ReadOnlyMemory<byte> RequiredLiteralSuffix, PcreByteNewline Newline, bool ExplicitNewline,
	bool CanMatchEmptyAtAnyOffset, bool ByteCrLfPrefix, bool UtfCrLfStartClass, bool NotEmpty, bool NotEmptyAtStart,
	bool LineStartSearch, bool Ucp, PcreBytePrefixLiteral? ByteCrLfPrefixLiteral
) {
	internal bool LiteralPartial { get; init; }
	internal bool RegexPartial { get; init; }
	internal PcrePartialPlan? PartialPlan { get; init; }
	internal PcreByteProgram? PartialProgram { get; init; }
	internal bool HasNonAtomicAccept { get; init; }
	internal bool NoJit { get; init; }
	internal bool Anchored { get; init; }
	internal bool DotStarAnchored { get; init; }
	internal bool LeadingStartAnchor { get; init; }
	internal bool EndAnchored { get; init; }
	internal bool FirstLine { get; init; }
	internal bool NoStartOptimize { get; init; }
	internal bool UtfXdigitFragmentBarrier { get; init; }
	internal bool FirstLineSkipBypassesWindow { get; init; }
	internal int ScalarExpressionStackDepth { get; init; }
	internal bool TurkishCasing { get; init; }
	internal PcreByteSet? CommitStartBytes { get; init; }
	internal int PathMarkSlot { get; init; } = -1;
	internal bool TrackPathMarks { get; init; }
	internal bool HasSurrogateLiterals { get; init; }
	internal bool AnyCrLfNewline => Newline == PcreByteNewline.AnyCrLf;
	internal byte NewlineCharacter => Newline.Character();
}

/// <summary>Compiles the supported AST into ordered bytecode with explicit backtrack edges.</summary>
internal sealed class PcreByteProgramCompiler {
	private const int MaximumInstructions = 4096;
	private const int MaximumMarks = 256;
	private const int MaximumStartClassVisits = 1000;
	private const int MaximumBytePrefixLength = 12;
	private readonly List<PcreByteInstruction> instructions = new();
	// Compilation continuations live on the heap; AST depth must not consume
	// platform-dependent native stack space. This is not VM backtracking state.
	private readonly Stack<Action> compileWork = new();
	private readonly CancellationToken cancellationToken;
	private bool hasCaselessComparisons;
	private bool hasSurrogateLiterals;
	private readonly bool utf8;
	private readonly bool ucp;
	private readonly bool turkishCasing;
	private readonly bool noAutoPossess;
	private readonly bool noStartOptimize;
	private readonly bool noDotStarAnchor;
	private readonly bool partialExecution;
	private readonly bool matchInvalidUtf;
	private readonly PcreByteNewline newline;
	private readonly bool bsrAnyCrLf;
	private readonly bool notEmpty;
	private readonly bool notEmptyAtStart;
	private int markCount;
	private int countedOffset = -1;
	private int lastCountedOffset = -1;
	private int compileVisits;
	private int scalarExpressionStackDepth;
	private PcreByteScalarSet? utfCrLfLeadingRepeatSet;
	private PcreByteNode? utfCrLfLeadingStarAtom;
	private bool skipUtfCrLfLeadingStar;
	private bool skipUtfCrLfLeadingRepeat;
	private bool utfCrLfJoinedNullablePrefix;
	private readonly List<(int Instruction, int Number)> calls = new();
	private readonly List<int> openCaptures = new();
	private List<int>? assertionAccepts;
	private int assertionCaptureStart;
	private bool hasEarlyAccept;
	private bool hasCommit;
	private int pathMarkSlot = -1;
	private readonly bool hasThen;
	private readonly bool hasNamedSkip;
	private ThenTarget? thenTarget;
	private readonly record struct ThenTarget( int Mark, bool HasNext );
	private PcreByteRepeat? pruneLiteralCacheRepeat;
	private PcreByteRepeat? terminalOptionalLiteral;

	internal PcreByteProgramCompiler( CancellationToken cancellationToken, bool utf8, bool matchInvalidUtf,
		PcreByteNewline newline, bool bsrAnyCrLf, bool notEmpty, bool notEmptyAtStart, bool ucp, bool hasThen = false, bool hasNamedSkip = false,
		bool turkishCasing = false, bool noAutoPossess = false, bool noStartOptimize = false, bool noDotStarAnchor = false,
		bool partialExecution = false ) {
		this.cancellationToken = cancellationToken;
		this.utf8 = utf8;
		this.ucp = ucp;
		this.turkishCasing = turkishCasing;
		this.noAutoPossess = noAutoPossess;
		this.noStartOptimize = noStartOptimize;
		this.noDotStarAnchor = noDotStarAnchor;
		this.partialExecution = partialExecution;
		this.hasThen = hasThen;
		this.hasNamedSkip = hasNamedSkip;
		this.matchInvalidUtf = matchInvalidUtf;
		this.newline = newline;
		this.bsrAnyCrLf = bsrAnyCrLf;
		this.notEmpty = notEmpty;
		this.notEmptyAtStart = notEmptyAtStart;
	}

	internal PcreByteProgram Compile( PcreByteAlternatives root, IReadOnlyDictionary<int, PcreByteGroup> targets ) {
		// Native auto_possessify commits greedy literal queries at OP_END.
		// Keep the proof at one direct root tail without any called copy.
		// Record eligibility even when only a later match call rejects empty results.
		if ( !noAutoPossess && targets.Count == 0 && root.Branches.Count == 1 ) {
			var branch = root.Branches[0];
			if ( branch.Count > 0 && branch[^1] is PcreByteRepeat {
				Minimum: 0, Maximum: 1, Greedy: true, Child: PcreByteLiteral
			} optional ) { terminalOptionalLiteral = optional; }
		}
		(utfCrLfLeadingStarAtom, skipUtfCrLfLeadingStar) = utf8 && !noStartOptimize ? FindUtfCrLfRootStarAtom( root ) : default;
		(utfCrLfLeadingRepeatSet, skipUtfCrLfLeadingRepeat) = utf8 && !noStartOptimize ? FindUtfCrLfLeadingRepeat( root ) : default;
		utfCrLfJoinedNullablePrefix = false;
		if ( utf8 && !noStartOptimize && utfCrLfLeadingRepeatSet is null ) {
			utfCrLfLeadingRepeatSet = FindUtfCrLfJoinedRepeat( root );
			skipUtfCrLfLeadingRepeat = false;
			utfCrLfJoinedNullablePrefix = utfCrLfLeadingRepeatSet is not null;
		}
		// Preserve a proven first-star owner before plain classes as well as PLUS.
		var utfCrLfStartClass = utf8 && !noStartOptimize && HasUtfCrLfStartClass( root );
		if ( utfCrLfLeadingRepeatSet is null && !utfCrLfStartClass ) {
			utfCrLfLeadingStarAtom = null;
			skipUtfCrLfLeadingStar = false;
		}
		pruneLiteralCacheRepeat = noStartOptimize ? null : PcrePruneLiteralScan.Find( root, cancellationToken )?.Repeat;
		CompileAlternatives( root );
		while ( compileWork.TryPop( out var next ) ) {
			cancellationToken.ThrowIfCancellationRequested();
			next();
		}
		Emit( PcreByteOpcode.Accept );
		var entries = new Dictionary<int, int>();
		foreach ( var target in targets ) {
			entries.Add( target.Key, instructions.Count );
			// A subroutine calls the body, bypassing its root capture and exterior repeat.
			thenTarget = null; // A callee cannot target the caller's lexical alternation.
			CompileAlternatives( target.Value.Body );
			while ( compileWork.TryPop( out var next ) ) {
				cancellationToken.ThrowIfCancellationRequested();
				next();
			}
			Emit( PcreByteOpcode.Return );
		}
		var acceptedLabelRollbacks = new Dictionary<int, bool>();
		foreach ( var call in calls ) {
			Patch( call.Instruction, entries[call.Number], call.Number );
			if ( pathMarkSlot < 0 ) { continue; }
			if ( !acceptedLabelRollbacks.TryGetValue( call.Number, out var restoresLabel ) ) {
				restoresLabel = HasLexicalControl( targets[call.Number].Body, localQuitOnly: true );
				acceptedLabelRollbacks.Add( call.Number, restoresLabel );
			}
			// Native accepted-call failure restores the entry label only when
			// this callee's own bytecode contains a local-quit control verb.
			if ( restoresLabel ) { instructions[call.Instruction] = instructions[call.Instruction] with { PropertyValue = 1 }; }
		}
		var bytePrefix = utf8 || noStartOptimize ? default : FindByteCrLfPrefix( root );
		// A first-byte cut may trigger on a malformed lead: admit a zero-width
		// synthetic candidate, while the fragment still forbids consumption.
		var commitBytes = hasCommit && !noStartOptimize ? FindCommitStartBytes( root ) : null;
		ValidateSurrogateLiteralProgram();
		// A disabled anchor still permits a zero-width COMMIT at the requested
		// byte before UTF consumption. Retain only its bounded entry proof.
		var dotStarEntry = targets.Count == 0 && ( !noDotStarAnchor || hasCommit ) && HasLeadingDotStarAnchor( root );
		return new( instructions.ToArray(), markCount, hasCaselessComparisons, utf8, matchInvalidUtf,
			noStartOptimize ? default : FindRequiredLiteralSuffix( root ), newline, HasExplicitNewline( root ),
			hasEarlyAccept || commitBytes.HasValue || hasCommit && ( noStartOptimize || noDotStarAnchor && dotStarEntry ) || CanMatchEmptyAtAnyOffset( root ),
			bytePrefix.Unconditional, utfCrLfStartClass, notEmpty, notEmptyAtStart,
			matchInvalidUtf && !noStartOptimize && newline == PcreByteNewline.Any && HasLineStartSearch( root ), ucp, bytePrefix.Literal ) {
			NoStartOptimize = noStartOptimize,
			UtfXdigitFragmentBarrier = utf8 && matchInvalidUtf && !noStartOptimize && !turkishCasing
				&& !hasSurrogateLiterals && targets.Count == 0 && HasUtfXdigitFragmentBarrier( root ),
			DotStarAnchored = !noDotStarAnchor && dotStarEntry,
			LeadingStartAnchor = HasLeadingStartAnchor() || hasNamedSkip && PcreSourceStartAnchor.HasAlternativeStartAnchor( root, cancellationToken ),
			ScalarExpressionStackDepth = scalarExpressionStackDepth, CommitStartBytes = commitBytes, TurkishCasing = turkishCasing,
			FirstLineSkipBypassesWindow = instructions.Any( item => item.Opcode is PcreByteOpcode.Skip or PcreByteOpcode.SkipNamed )
				&& ( noStartOptimize || HasUnfilteredFirstLineSkipEntry( root ) ),
			PathMarkSlot = pathMarkSlot, TrackPathMarks = hasNamedSkip, HasSurrogateLiterals = hasSurrogateLiterals
		};
	}

	private bool HasLeadingStartAnchor() {
		foreach ( var instruction in instructions ) {
			cancellationToken.ThrowIfCancellationRequested();
			// Only numbered group entries qualify; group zero resets match start.
			if ( instruction.Opcode == PcreByteOpcode.CaptureStart && instruction.First > 0 ) { continue; }
			return instruction.Opcode is PcreByteOpcode.Start or PcreByteOpcode.SearchStart;
		}
		return false;
	}


	private bool HasUtfXdigitFragmentBarrier( PcreByteAlternatives root ) {
		if ( root.Branches.Count != 1 || root.Branches[0].Count < 2 ) { return false; }
		var branch = root.Branches[0];
		var leading = branch[0];
		if ( leading is PcreByteAtomic { Child: PcreByteRepeat } atomic ) { leading = atomic.Child; }
		if ( leading is not PcreByteRepeat { Minimum: 0 or 1, Maximum: int.MaxValue,
			Child: PcreByteScalarSet { Source: PcreByteScalarSetSource.Class, Negated: false } set } repeat ) { return false; }
		// Greedy native character-position search needs the direct literal.
		// Lazy entry may cross one MARK and one capturing literal group.
		var continuation = branch[1];
		if ( !repeat.Greedy && continuation is PcreBytePathMark && branch.Count > 2 ) { continuation = branch[2]; }
		if ( !repeat.Greedy && continuation is PcreByteGroup capture
			&& capture.Body.Branches.Count == 1 && capture.Body.Branches[0].Count > 0 ) {
			continuation = capture.Body.Branches[0][0];
		}
		if ( continuation is not PcreByteLiteral { Value: >= 0 and <= 127 } literal
			|| repeat.Greedy && literal.Caseless && ( literal.Value is 'K' or 'k' or 'S' or 's' ) ) { return false; }
		if ( set.Predicates.Length > MaximumInstructions
			|| set.Ranges.Length > MaximumInstructions - set.Predicates.Length ) { return false; }
		var valid = true;
		var positive = false;
		var negative = false;
		foreach ( var predicate in set.Predicates.Span ) {
			cancellationToken.ThrowIfCancellationRequested();
			var exact = predicate is { Kind: PcreByteScalarClassKind.UnicodeHexDigit, Category: null, PropertyValue: 0 };
			valid &= exact;
			positive |= exact && !predicate.Negated;
			negative |= exact && predicate.Negated;
		}
		foreach ( var range in set.Ranges.Span ) {
			cancellationToken.ThrowIfCancellationRequested();
			valid &= range.Start >= 0 && range.Start <= range.End && range.End <= 127;
		}
		if ( !valid || !positive || !negative ) { return false; }
		var pending = new Stack<PcreByteNode>();
		var visits = 0;
		if ( !AddBody( root ) ) { return false; }
		while ( pending.TryPop( out var node ) ) {
			cancellationToken.ThrowIfCancellationRequested();
			if ( ++visits > MaximumInstructions ) { return false; }
			switch ( node ) {
				case PcreByteLiteral { Value: >= 0xD800 and <= 0xDFFF }: return false;
				case PcreByteLiteral:
				case PcreBytePathMark: break;
				case PcreByteScalarSet candidate when ReferenceEquals( candidate, set ): break;
				case PcreByteGroup group:
					if ( !AddBody( group.Body ) ) { return false; }
					break;
				case PcreByteNoncapturingGroup group:
					if ( !AddBody( group.Body ) ) { return false; }
					break;
				case PcreByteAtomic { Child: PcreByteRepeat child }: pending.Push( child ); break;
				case PcreByteRepeat child: pending.Push( child.Child ); break;
				default: return false;
			}
		}
		return true;

		bool AddBody( PcreByteAlternatives body ) {
			cancellationToken.ThrowIfCancellationRequested();
			if ( ++visits > MaximumInstructions || body.Branches.Count == 0
				|| body.Branches.Count > MaximumInstructions - visits - pending.Count ) { return false; }
			foreach ( var path in body.Branches ) {
				cancellationToken.ThrowIfCancellationRequested();
				if ( ++visits > MaximumInstructions || path.Count > MaximumInstructions - visits - pending.Count ) { return false; }
				foreach ( var child in path ) {
					cancellationToken.ThrowIfCancellationRequested();
					pending.Push( child );
				}
			}
			return true;
		}
	}

	private bool HasLeadingDotStarAnchor( PcreByteAlternatives root ) => HasLeadingDotStarAnchor( root, utf8, cancellationToken );

	internal static bool HasLeadingDotStarAnchor( PcreByteAlternatives root, bool utf8,
		CancellationToken cancellationToken, bool word = false, bool lineStart = false ) {
		cancellationToken.ThrowIfCancellationRequested();
		var entries = new Stack<PcreByteAlternatives>();
		entries.Push( root );
		var entryVisits = 0;
		var remainingPredicateVisits = MaximumInstructions;
		var remainingRangeVisits = MaximumInstructions;
		var remainingRangeUnionVisits = MaximumInstructions;
		var remainingAsciiRangeVisits = MaximumInstructions;
		var remainingPosixAsciiVisits = MaximumInstructions;
		var remainingMixedAsciiVisits = MaximumInstructions;
		var remainingComplementVisits = MaximumInstructions;
		var remainingFiniteAsciiVisits = MaximumInstructions;
		var remainingExpressionVisits = MaximumInstructions * MaximumInstructions;
		uint enclosingCaptures = 0;
		var sawStar = false;
		while ( entries.TryPop( out var entry ) ) {
			cancellationToken.ThrowIfCancellationRequested();
			if ( entry.Branches.Count == 0 || entry.Branches.Count > MaximumInstructions - entryVisits - entries.Count ) { return false; }
			foreach ( var branch in entry.Branches ) {
				cancellationToken.ThrowIfCancellationRequested();
				entryVisits++;
				if ( branch.Count == 0 ) { return false; }
				var leading = branch[0];
				if ( word && leading is PcreByteRepeat { Minimum: > 0, Child: PcreByteGroup or PcreByteNoncapturingGroup } copies ) {
					leading = copies.Child;
				}
				if ( word && ( leading is PcreByteAnchor { IsStart: true } or PcreByteSearchStart
					|| lineStart && leading is PcreByteLineAnchor { IsStart: true } ) ) { continue; }
				if ( leading is PcreByteGroup capture ) {
					enclosingCaptures |= CaptureBit( capture.Number );
					if ( !AddEntry( capture.Body ) ) { return false; }
					continue;
				}
				if ( leading is PcreByteNoncapturingGroup group ) {
					if ( !AddEntry( group.Body ) ) { return false; }
					continue;
				}
				// A possessive atom is wrapped directly; an explicit atomic group
				// retains its group node and stays outside this proof.
				if ( leading is PcreByteAtomic atomic ) { leading = atomic.Child; }
				if ( leading is not PcreByteRepeat { Minimum: 0, Maximum: int.MaxValue } star ) { return false; }
				sawStar = true;
				if ( lineStart ) {
					if ( star.Child is not PcreByteAny { DotAll: false } ) { return false; }
					continue;
				}
				// Extend the Any/byte proof only for source-proven UTF forms;
				// semantic universality alone does not identify native ALLANY.
				if ( star.Child is not PcreByteAny { DotAll: true }
					&& !( !utf8 && star.Child is PcreByteClass { PrefixKind: PcreByteClassPrefix.Exact } bytes
						&& bytes.Set == PcreByteSet.AllBytes )
					&& !( word && !utf8 && IsRawWordAllAny( star.Child, ref remainingRangeUnionVisits, cancellationToken ) )
					&& !( word && star.Child is PcreByteScalarExpression expression
						&& PcreWordStartStudy.IsUniversalExpression( expression, utf8, ref remainingExpressionVisits, cancellationToken ) )
					&& !( ( utf8 || word ) && IsUtfAllAny( star.Child, ref remainingPredicateVisits, ref remainingRangeVisits,
						ref remainingRangeUnionVisits, ref remainingAsciiRangeVisits, ref remainingPosixAsciiVisits,
						ref remainingMixedAsciiVisits, ref remainingComplementVisits, ref remainingFiniteAsciiVisits,
						cancellationToken ) ) ) { return false; }
			}
		}
		if ( word && !sawStar ) { return false; }
		// Every leading path must pass the global native reference map, so
		// testing their enclosing-capture union is equivalent to each path.
		// Native anchoring is independent of start study. Its global PRUNE/SKIP
		// flag includes erased repeats and DEFINE bodies, so inspect retained AST.
		var pending = new Stack<PcreByteNode>();
		var visited = new HashSet<PcreByteNode>( ReferenceEqualityComparer.Instance );
		if ( !AddBody( root ) ) { return false; }
		while ( pending.TryPop( out var node ) ) {
			cancellationToken.ThrowIfCancellationRequested();
			if ( !visited.Add( node ) ) { continue; }
			switch ( node ) {
				case PcreBytePrune or PcreByteSkip or PcreByteNamedSkip or PcreByteSubroutineCall: return false;
				case PcreByteBackreference reference:
					if ( ( enclosingCaptures & CaptureBit( reference.Number ) ) != 0 ) { return false; }
					foreach ( var number in reference.DuplicateNumbers.Span ) {
						cancellationToken.ThrowIfCancellationRequested();
						if ( ( enclosingCaptures & CaptureBit( number ) ) != 0 ) { return false; }
					}
					break;
				case PcreByteGroup group: if ( !AddBody( group.Body ) ) { return false; } break;
				case PcreByteNoncapturingGroup group: if ( !AddBody( group.Body ) ) { return false; } break;
				case PcreByteLookahead assertion: if ( !AddBody( assertion.Body ) ) { return false; } break;
				case PcreByteLookbehind assertion: if ( !AddBody( assertion.Body ) ) { return false; } break;
				case PcreByteCaptureConditional conditional: if ( !AddBody( conditional.Body ) ) { return false; } break;
				case PcreByteRecursionConditional conditional: if ( !AddBody( conditional.Body ) ) { return false; } break;
				case PcreByteStaticConditional conditional: if ( !AddBody( conditional.Body ) ) { return false; } break;
				case PcreByteAssertionConditional conditional:
					if ( !AddBody( conditional.Body ) || !Push( conditional.Assertion ) ) { return false; }
					break;
				case PcreByteAtomic nested: if ( !Push( nested.Child ) ) { return false; } break;
				case PcreByteScriptRun run: if ( !Push( run.Child ) ) { return false; } break;
				case PcreByteRepeat repeat: if ( !Push( repeat.Child ) ) { return false; } break;
				case PcreByteLiteral or PcreByteAny or PcreByteNewlineSequence or PcreByteGrapheme
					or PcreByteFailure or PcreByteAccept or PcreByteCommit or PcreByteThen or PcreBytePathMark
					or PcreByteScalarClass or PcreByteScalarSet or PcreByteScalarExpression or PcreByteClass
					or PcreByteAnchor or PcreByteSearchStart or PcreByteMatchStartReset
					or PcreByteLineAnchor or PcreByteEndBeforeFinalLf or PcreByteWordBoundary or PcreByteLiteralAssertion:
					break;
				default: return false;
			}
		}
		return true;

		bool AddEntry( PcreByteAlternatives alternatives ) {
			if ( entryVisits + entries.Count >= MaximumInstructions ) { return false; }
			entries.Push( alternatives );
			return true;
		}

		// Native is_anchored/backref_map share bit0 for capture numbers32+.
		static uint CaptureBit( int number ) {
			if ( number >= 32 ) { return 1u; }
			return 1u << number;
		}

		bool Push( PcreByteNode node ) {
			if ( visited.Count + pending.Count >= MaximumInstructions ) { return false; }
			pending.Push( node );
			return true;
		}
		bool AddBody( PcreByteAlternatives alternatives ) {
			foreach ( var branch in alternatives.Branches ) {
				cancellationToken.ThrowIfCancellationRequested();
				// Proof exhaustion declines inference; it must not reject a pattern
				// whose erased syntax fits the existing bytecode/visit capacities.
				if ( branch.Count > MaximumInstructions - visited.Count - pending.Count ) { return false; }
				foreach ( var item in branch ) { pending.Push( item ); }
			}
			return true;
		}
	}

	private static bool IsRawWordAllAny( PcreByteNode node, ref int remainingVisits, CancellationToken cancellationToken ) {
		if ( node is not PcreByteScalarSet { Source: PcreByteScalarSetSource.Class, Negated: false } set
			|| set.Ranges.IsEmpty ) { return false; }
		var coveredEnd = -1;
		while ( set.Ranges.Length <= remainingVisits ) {
			var previousEnd = coveredEnd;
			foreach ( var range in set.Ranges.Span ) {
				cancellationToken.ThrowIfCancellationRequested();
				remainingVisits--;
				if ( range.Start <= coveredEnd + 1 ) { coveredEnd = Math.Max( coveredEnd, range.End ); }
			}
			if ( coveredEnd == 0xffff ) { return true; }
			if ( coveredEnd == previousEnd ) { return false; }
		}
		return false;
	}

	private static bool IsUtfAllAny( PcreByteNode node, ref int remainingPredicateVisits, ref int remainingRangeVisits,
		ref int remainingRangeUnionVisits, ref int remainingAsciiRangeVisits, ref int remainingPosixAsciiVisits,
		ref int remainingMixedAsciiVisits, ref int remainingComplementVisits, ref int remainingFiniteAsciiVisits,
		CancellationToken cancellationToken ) {
		if ( IsUtfAllAny( node, ref remainingPredicateVisits, ref remainingRangeVisits,
			ref remainingRangeUnionVisits, ref remainingAsciiRangeVisits, ref remainingPosixAsciiVisits,
			ref remainingMixedAsciiVisits, ref remainingComplementVisits, cancellationToken ) ) { return true; }
		return node is PcreByteScalarSet { Source: PcreByteScalarSetSource.Class, Negated: false, Caseless: false } set
			&& HasUtfFiniteAsciiCoverage( set, ref remainingFiniteAsciiVisits, cancellationToken );
	}

	private static bool IsUtfAllAny( PcreByteNode node, ref int remainingPredicateVisits, ref int remainingRangeVisits,
		ref int remainingRangeUnionVisits, ref int remainingAsciiRangeVisits, ref int remainingPosixAsciiVisits,
		ref int remainingMixedAsciiVisits, ref int remainingComplementVisits, CancellationToken cancellationToken ) {
		if ( IsUtfAllAny( node, ref remainingPredicateVisits, ref remainingRangeVisits,
			ref remainingRangeUnionVisits, ref remainingAsciiRangeVisits, ref remainingPosixAsciiVisits,
			ref remainingMixedAsciiVisits, cancellationToken ) ) { return true; }
		return node is PcreByteScalarSet { Source: PcreByteScalarSetSource.Class, Negated: false } set
			&& HasUtfBuiltInComplement( set, ref remainingComplementVisits, cancellationToken );
	}

	private static bool IsUtfAllAny( PcreByteNode node, ref int remainingPredicateVisits, ref int remainingRangeVisits,
		ref int remainingRangeUnionVisits, ref int remainingAsciiRangeVisits, ref int remainingPosixAsciiVisits,
		ref int remainingMixedAsciiVisits, CancellationToken cancellationToken ) {
		if ( IsUtfAllAny( node, ref remainingPredicateVisits, ref remainingRangeVisits,
			ref remainingRangeUnionVisits, ref remainingAsciiRangeVisits, ref remainingPosixAsciiVisits,
			cancellationToken ) ) { return true; }
		return node is PcreByteScalarSet { Source: PcreByteScalarSetSource.Class, Negated: false } set
			&& HasUtfMixedAsciiPair( set, ref remainingMixedAsciiVisits, cancellationToken );
	}

	private static bool IsUtfAllAny( PcreByteNode node, ref int remainingPredicateVisits, ref int remainingRangeVisits,
		ref int remainingRangeUnionVisits, ref int remainingAsciiRangeVisits, ref int remainingPosixAsciiVisits,
		CancellationToken cancellationToken ) {
		// Preserve every established proof and its charges before POSIX ASCII.
		if ( IsUtfAllAny( node, ref remainingPredicateVisits, ref remainingRangeVisits,
			ref remainingRangeUnionVisits, ref remainingAsciiRangeVisits, cancellationToken ) ) { return true; }
		return node is PcreByteScalarSet { Source: PcreByteScalarSetSource.Class, Negated: false } set
			&& HasUtfPosixAsciiUnion( set, ref remainingPosixAsciiVisits, cancellationToken );
	}

	private static bool IsUtfAllAny( PcreByteNode node, ref int remainingPredicateVisits, ref int remainingRangeVisits,
		ref int remainingRangeUnionVisits, ref int remainingAsciiRangeVisits, CancellationToken cancellationToken ) {
		// Native positive PT_ANY atoms lower to ALLANY.
		if ( node is PcreByteScalarClass { Kind: PcreByteScalarClassKind.AnyScalar,
			Negated: false, Category: null, PropertyValue: 0 } ) { return true; }
		if ( node is not PcreByteScalarSet { Source: PcreByteScalarSetSource.Class } set ) { return false; }
		// Native fills the byte bitmap and higher characters for this exact range;
		// other union predicates cannot remove any members from it.
		if ( !set.Negated && set.Ranges.Length == 1
			&& set.Ranges.Span[0] is { Start: 0, End: 0x10FFFF } ) { return true; }
		// Precheck and scan the complete list, even after finding a full range.
		// A declined range proof still permits the established predicate proof.
		if ( !set.Negated && set.Ranges.Length > 1 && set.Ranges.Length <= remainingRangeVisits ) {
			var hasFullRange = false;
			foreach ( var range in set.Ranges.Span ) {
				cancellationToken.ThrowIfCancellationRequested();
				remainingRangeVisits--;
				hasFullRange |= range is { Start: 0, End: 0x10FFFF };
			}
			if ( hasFullRange ) { return true; }
		}
		// Preserve the predicate scan and its charges even when coverage succeeds.
		var hasFullRangeUnion = !set.Negated && set.Ranges.Length > 1
			&& HasUtfFullRangeUnion( set.Ranges, ref remainingRangeUnionVisits, cancellationToken );
		var hasAsciiRangeUnion = !hasFullRangeUnion && !set.Negated
			&& HasUtfAsciiRangeUnion( set, ref remainingAsciiRangeVisits, cancellationToken );
		if ( set.Negated && !set.Ranges.IsEmpty ) { return false; }
		if ( !set.Ranges.IsEmpty || set.Predicates.Length > 2 ) {
			// Share bounded compile work across leading paths. Positive Any
			// dominates a union; a negative outer class needs only negative Any.
			if ( set.Predicates.Length > remainingPredicateVisits ) { return hasFullRangeUnion || hasAsciiRangeUnion; }
			var hasPositive = false;
			foreach ( var predicate in set.Predicates.Span ) {
				cancellationToken.ThrowIfCancellationRequested();
				remainingPredicateVisits--;
				if ( predicate is not { Kind: PcreByteScalarClassKind.AnyScalar, Category: null, PropertyValue: 0 } ) {
					if ( set.Negated ) { return false; }
					continue;
				}
				hasPositive |= !predicate.Negated;
			}
			if ( set.Negated ) { return !hasPositive; }
			return hasPositive || hasFullRangeUnion || hasAsciiRangeUnion;
		}
		// Native ASCII specials/POSIX and horizontal/vertical list complements
		// lower to ALLANY; Unicode property pairs can retain XCLASS provenance.
		if ( set.Predicates.Length == 1 ) {
			// Equal outer/predicate Any negation flags leave the universal set.
			var predicate = set.Predicates.Span[0];
			return predicate is { Kind: PcreByteScalarClassKind.AnyScalar, Category: null, PropertyValue: 0 }
				&& predicate.Negated == set.Negated;
		}
		if ( set.Predicates.Length != 2 ) { return false; }
		var first = set.Predicates.Span[0];
		var second = set.Predicates.Span[1];
		if ( !set.Negated && ( first is { Kind: PcreByteScalarClassKind.AnyScalar, Negated: false, Category: null, PropertyValue: 0 }
			|| second is { Kind: PcreByteScalarClassKind.AnyScalar, Negated: false, Category: null, PropertyValue: 0 } ) ) { return true; }
		if ( first is { Kind: PcreByteScalarClassKind.AnyScalar, Category: null, PropertyValue: 0 }
			&& second is { Kind: PcreByteScalarClassKind.AnyScalar, Category: null, PropertyValue: 0 } ) {
			if ( set.Negated ) { return first.Negated && second.Negated; }
			return !first.Negated || !second.Negated;
		}
		if ( set.Negated || first.Negated == second.Negated || first.Category is not null || second.Category is not null
			|| first.PropertyValue != 0 || second.PropertyValue != 0 ) { return false; }
		var positive = first;
		var negative = second;
		if ( first.Negated ) { positive = second; negative = first; }
		// Unicode decimal digits also fill the ASCII holes left by a negated
		// ASCII digit shorthand/POSIX class; only the negative side must be ASCII.
		return negative.Kind is ( PcreByteScalarClassKind.AsciiDigit or PcreByteScalarClassKind.AsciiWord or PcreByteScalarClassKind.AsciiSpace
			or PcreByteScalarClassKind.HorizontalSpace or PcreByteScalarClassKind.VerticalSpace )
			&& ( positive.Kind == negative.Kind || negative.Kind == PcreByteScalarClassKind.AsciiDigit
				&& positive.Kind == PcreByteScalarClassKind.DecimalDigit );
	}

	private static bool HasUtfFullRangeUnion( ReadOnlyMemory<PcreByteScalarRange> ranges,
		ref int remainingVisits, CancellationToken cancellationToken ) {
		if ( ranges.IsEmpty ) { return false; }
		var coveredEnd = -1;
		while ( ranges.Length <= remainingVisits ) {
			var previousEnd = coveredEnd;
			var hasFullMember = false;
			foreach ( var range in ranges.Span ) {
				cancellationToken.ThrowIfCancellationRequested();
				remainingVisits--;
				hasFullMember |= range is { Start: 0, End: 0x10FFFF };
				if ( range.Start <= coveredEnd + 1 ) { coveredEnd = Math.Max( coveredEnd, range.End ); }
			}
			// Explicit full-range members retain the existing proof's budget.
			if ( hasFullMember ) { return false; }
			if ( coveredEnd == 0x10FFFF ) { return true; }
			if ( coveredEnd == previousEnd ) { return false; }
		}
		return false;
	}

	private static bool HasUtfAsciiRangeUnion( PcreByteScalarSet set,
		ref int remainingVisits, CancellationToken cancellationToken ) {
		if ( set.Ranges.IsEmpty || set.Predicates.IsEmpty
			|| set.Predicates.Length > remainingVisits
			|| set.Ranges.Length > remainingVisits - set.Predicates.Length ) { return false; }
		if ( !PcreUnicodeProperties.TryGetBinary( "ASCII", out var asciiProperty ) ) { return false; }
		var hasAscii = false;
		foreach ( var predicate in set.Predicates.Span ) {
			cancellationToken.ThrowIfCancellationRequested();
			remainingVisits--;
			hasAscii |= predicate is { Kind: PcreByteScalarClassKind.BinaryProperty,
				Negated: false, Category: null } && predicate.PropertyValue == asciiProperty;
		}
		if ( !hasAscii ) { return false; }
		var coveredEnd = 127;
		while ( set.Ranges.Length <= remainingVisits ) {
			var previousEnd = coveredEnd;
			var hasLowRange = false;
			foreach ( var range in set.Ranges.Span ) {
				cancellationToken.ThrowIfCancellationRequested();
				remainingVisits--;
				hasLowRange |= range.Start < 128;
				if ( range.Start <= coveredEnd + 1 ) { coveredEnd = Math.Max( coveredEnd, range.End ); }
			}
			// Low ranges retain the established literal-union proof's budget.
			if ( hasLowRange ) { return false; }
			if ( coveredEnd == 0x10FFFF ) { return true; }
			if ( coveredEnd == previousEnd ) { return false; }
		}
		return false;
	}

	private static bool HasUtfPosixAsciiUnion( PcreByteScalarSet set,
		ref int remainingVisits, CancellationToken cancellationToken ) {
		if ( set.Predicates.IsEmpty || set.Predicates.Length > remainingVisits
			|| set.Ranges.Length > remainingVisits - set.Predicates.Length ) { return false; }
		var hasPositive = false;
		var hasNegative = false;
		foreach ( var predicate in set.Predicates.Span ) {
			cancellationToken.ThrowIfCancellationRequested();
			remainingVisits--;
			if ( predicate is not { Kind: PcreByteScalarClassKind.Ascii, Category: null, PropertyValue: 0 } ) { continue; }
			hasPositive |= !predicate.Negated;
			hasNegative |= predicate.Negated;
		}
		if ( !hasPositive && !hasNegative ) { return false; }
		if ( set.Ranges.IsEmpty ) { return hasPositive && hasNegative; }
		var coveredEnd = hasPositive ? 127 : -1;
		var requiredEnd = hasNegative ? 127 : 0x10FFFF;
		while ( set.Ranges.Length <= remainingVisits ) {
			var previousEnd = coveredEnd;
			var hasOutsideRange = false;
			foreach ( var range in set.Ranges.Span ) {
				cancellationToken.ThrowIfCancellationRequested();
				remainingVisits--;
				hasOutsideRange |= hasPositive ? range.Start < 128 : range.End > 127;
				if ( range.Start <= coveredEnd + 1 ) { coveredEnd = Math.Max( coveredEnd, range.End ); }
			}
			// A complement pair is universal independently of its literal ranges.
			if ( hasPositive && hasNegative ) { return true; }
			// One-sided ranges retain their established source-domain budgets.
			if ( hasOutsideRange ) { return false; }
			if ( coveredEnd == requiredEnd ) { return true; }
			if ( coveredEnd == previousEnd ) { return false; }
		}
		return false;
	}

	private static bool HasUtfMixedAsciiPair( PcreByteScalarSet set,
		ref int remainingVisits, CancellationToken cancellationToken ) {
		if ( set.Predicates.IsEmpty || set.Predicates.Length > remainingVisits ) { return false; }
		if ( !PcreUnicodeProperties.TryGetBinary( "ASCII", out var asciiProperty ) ) { return false; }
		var hasBinaryAscii = false;
		var hasNegativeAscii = false;
		foreach ( var predicate in set.Predicates.Span ) {
			cancellationToken.ThrowIfCancellationRequested();
			remainingVisits--;
			hasBinaryAscii |= predicate is { Kind: PcreByteScalarClassKind.BinaryProperty,
				Negated: false, Category: null } && predicate.PropertyValue == asciiProperty;
			hasNegativeAscii |= predicate is { Kind: PcreByteScalarClassKind.Ascii,
				Negated: true, Category: null, PropertyValue: 0 };
		}
		// The mixed pair is universal independently of every literal range.
		return hasBinaryAscii && hasNegativeAscii;
	}

	private static bool HasUtfBuiltInComplement( PcreByteScalarSet set,
		ref int remainingVisits, CancellationToken cancellationToken ) {
		if ( set.Predicates.IsEmpty || set.Predicates.Length > remainingVisits ) { return false; }
		var positive = 0u;
		var negative = 0u;
		foreach ( var predicate in set.Predicates.Span ) {
			cancellationToken.ThrowIfCancellationRequested();
			remainingVisits--;
			if ( predicate.Category is not null || predicate.PropertyValue != 0 ) { continue; }
			// These exact native bitmap/list identities lower complementary
			// pairs to ALLANY. Unicode property equality alone is insufficient.
			var mask = predicate.Kind switch {
				PcreByteScalarClassKind.AsciiAlnum => 1u,
				PcreByteScalarClassKind.AsciiAlpha => 1u << 1,
				PcreByteScalarClassKind.AsciiBlank => 1u << 2,
				PcreByteScalarClassKind.AsciiControl => 1u << 3,
				PcreByteScalarClassKind.AsciiDigit => 1u << 4,
				PcreByteScalarClassKind.AsciiGraph => 1u << 5,
				PcreByteScalarClassKind.AsciiLower => 1u << 6,
				PcreByteScalarClassKind.AsciiPrintable => 1u << 7,
				PcreByteScalarClassKind.AsciiPunctuation => 1u << 8,
				PcreByteScalarClassKind.AsciiSpace => 1u << 9,
				PcreByteScalarClassKind.AsciiUpper => 1u << 10,
				PcreByteScalarClassKind.AsciiWord => 1u << 11,
				PcreByteScalarClassKind.AsciiHexDigit => 1u << 12,
				PcreByteScalarClassKind.HorizontalSpace => 1u << 13,
				PcreByteScalarClassKind.VerticalSpace => 1u << 14,
				PcreByteScalarClassKind.UnicodeBlank => 1u << 15,
				_ => 0u
			};
			if ( predicate.Negated ) { negative |= mask; }
			else { positive |= mask; }
		}
		// Complete the scan even after a pair; later paths share this budget.
		return ( positive & negative ) != 0;
	}

	private static bool HasUtfFiniteAsciiCoverage( PcreByteScalarSet set,
		ref int remainingVisits, CancellationToken cancellationToken ) {
		if ( set.Predicates.IsEmpty || set.Predicates.Length > remainingVisits
			|| set.Ranges.Length > remainingVisits - set.Predicates.Length ) { return false; }
		var coverage = default( PcreByteSet );
		var positive = 0u;
		var negative = 0u;
		var hasNegative = false;
		var known = true;
		foreach ( var predicate in set.Predicates.Span ) {
			cancellationToken.ThrowIfCancellationRequested();
			remainingVisits--;
			var ( bitmap, mask ) = predicate.Kind switch {
				PcreByteScalarClassKind.AsciiAlnum => ( PcreByteSet.Alnum, 1u ),
				PcreByteScalarClassKind.AsciiAlpha => ( PcreByteSet.Alpha, 1u << 1 ),
				PcreByteScalarClassKind.AsciiBlank => ( PcreByteSet.Blank, 1u << 2 ),
				PcreByteScalarClassKind.AsciiControl => ( PcreByteSet.Control, 1u << 3 ),
				PcreByteScalarClassKind.AsciiDigit => ( PcreByteSet.Digit, 1u << 4 ),
				PcreByteScalarClassKind.AsciiGraph => ( PcreByteSet.Graph, 1u << 5 ),
				PcreByteScalarClassKind.AsciiLower => ( PcreByteSet.Lower, 1u << 6 ),
				PcreByteScalarClassKind.AsciiPrintable => ( PcreByteSet.Printable, 1u << 7 ),
				PcreByteScalarClassKind.AsciiPunctuation => ( PcreByteSet.Punctuation, 1u << 8 ),
				PcreByteScalarClassKind.AsciiSpace => ( PcreByteSet.WhiteSpace, 1u << 9 ),
				PcreByteScalarClassKind.AsciiUpper => ( PcreByteSet.Upper, 1u << 10 ),
				PcreByteScalarClassKind.AsciiWord => ( PcreByteSet.Word, 1u << 11 ),
				PcreByteScalarClassKind.AsciiHexDigit => ( PcreByteSet.HexDigit, 1u << 12 ),
				PcreByteScalarClassKind.Ascii => ( PcreByteSet.Ascii, 1u << 13 ),
				_ => ( default( PcreByteSet ), 0u )
			};
			known &= mask != 0 && predicate.Category is null && predicate.PropertyValue == 0
				&& !( predicate.Negated && predicate.Kind == PcreByteScalarClassKind.Ascii );
			if ( predicate.Negated ) {
				negative |= mask;
				hasNegative |= mask != 0 && predicate.Kind != PcreByteScalarClassKind.Ascii;
				bitmap = bitmap.Complement();
			}
			else { positive |= mask; }
			coverage = coverage.Union( bitmap );
		}
		foreach ( var range in set.Ranges.Span ) {
			cancellationToken.ThrowIfCancellationRequested();
			remainingVisits--;
			if ( range.Start < 0 || range.End > 127 || range.Start > range.End ) { known = false; continue; }
			var lowEnd = Math.Min( range.End, 63 );
			var highStart = Math.Max( range.Start, 64 ) - 64;
			var highEnd = range.End - 64;
			var low = range.Start <= lowEnd ? BitsThrough( lowEnd ) & ~BitsThrough( range.Start - 1 ) : 0UL;
			var high = highStart <= highEnd ? BitsThrough( highEnd ) & ~BitsThrough( highStart - 1 ) : 0UL;
			coverage = coverage.Union( new( low, high, 0, 0 ) );
		}
		// Finish both lists even after full coverage. Existing pairs and negative
		// Ascii retain their earlier proof budgets, including after exhaustion.
		return known && hasNegative && ( positive & negative ) == 0 && coverage == PcreByteSet.AllBytes;

		static ulong BitsThrough( int bit ) {
			if ( bit < 0 ) { return 0; }
			if ( bit >= 63 ) { return ulong.MaxValue; }
			return ( 1UL << ( bit + 1 ) ) - 1;
		}
	}

	private void ValidateSurrogateLiteralProgram() {
		if ( !matchInvalidUtf || !hasSurrogateLiterals ) { return; }
		foreach ( var instruction in instructions ) {
			cancellationToken.ThrowIfCancellationRequested();
			if ( instruction.Opcode is PcreByteOpcode.WordBoundary or PcreByteOpcode.Backreference or PcreByteOpcode.ScriptRunCheck ) {
				throw new PcreByteParseException( new( PcreByteDiagnosticCode.UnsupportedSyntax, 0,
					"tolerant surrogate literals cannot yet combine with word boundaries, backreferences or script runs" ) );
			}
		}
	}

	private bool HasLineStartSearch( PcreByteAlternatives root ) {
		// Exclude character/first-code-unit search, then follow native is_startline:
		// the first significant node in every branch must itself require ^.
		foreach ( var instruction in instructions ) {
			cancellationToken.ThrowIfCancellationRequested();
			if ( instruction.Opcode is not ( PcreByteOpcode.CaptureStart or PcreByteOpcode.CaptureEnd
				or PcreByteOpcode.StartLine or PcreByteOpcode.EndLine or PcreByteOpcode.EndBeforeFinalLf or PcreByteOpcode.End
				or PcreByteOpcode.Split or PcreByteOpcode.Jump or PcreByteOpcode.AtomicEnter or PcreByteOpcode.AtomicExit
				or PcreByteOpcode.Accept ) ) {
				if ( !HasBackreferenceStartBarrier() && !HasLinearPathMarkStartBarrier() ) { return false; }
				break;
			}
		}
		var pending = new Stack<PcreByteNode>();
		if ( !AddBranches( root ) ) { return false; }
		while ( pending.TryPop( out var node ) ) {
			cancellationToken.ThrowIfCancellationRequested();
			switch ( node ) {
				case PcreByteLineAnchor { IsStart: true }: break;
				case PcreByteGroup group:
					if ( !AddBranches( group.Body ) ) { return false; }
					break;
				case PcreByteNoncapturingGroup group:
					if ( !AddBranches( group.Body ) ) { return false; }
					break;
				case PcreByteAtomic atomic: pending.Push( atomic.Child ); break;
				default: return false;
			}
		}
		return true;

		bool AddBranches( PcreByteAlternatives body ) {
			if ( body.Branches.Count == 0 ) { return false; }
			foreach ( var branch in body.Branches ) {
				cancellationToken.ThrowIfCancellationRequested();
				if ( branch.Count == 0 ) { return false; }
				pending.Push( branch[0] );
			}
			return true;
		}
	}

	private bool HasLinearPathMarkStartBarrier() {
		if ( instructions.Count > MaximumStartClassVisits ) { return false; }
		var consumed = false;
		var hasLeadingMark = false;
		foreach ( var instruction in instructions ) {
			cancellationToken.ThrowIfCancellationRequested();
			switch ( instruction.Opcode ) {
				case PcreByteOpcode.Literal:
				case PcreByteOpcode.ScalarSet: consumed = true; break;
				case PcreByteOpcode.PathMark:
					// Native prefix scanning stops at MARK before collecting a character.
					if ( !consumed ) { hasLeadingMark = true; }
					break;
				case PcreByteOpcode.CaptureStart:
				case PcreByteOpcode.CaptureEnd:
				case PcreByteOpcode.StartLine:
				case PcreByteOpcode.EndLine:
				case PcreByteOpcode.EndBeforeFinalLf:
				case PcreByteOpcode.End:
				case PcreByteOpcode.AtomicEnter:
				case PcreByteOpcode.AtomicExit:
				case PcreByteOpcode.Accept: break;
				default: return false;
			}
		}
		return hasLeadingMark;
	}

	private bool HasBackreferenceStartBarrier() {
		if ( instructions.Count > MaximumStartClassVisits ) { return false; }
		var hasReference = false;
		foreach ( var instruction in instructions ) {
			cancellationToken.ThrowIfCancellationRequested();
			if ( instruction.Opcode == PcreByteOpcode.Backreference ) {
				hasReference = true;
			} else if ( instruction.Opcode is not ( PcreByteOpcode.Literal or PcreByteOpcode.Any
				or PcreByteOpcode.Class or PcreByteOpcode.ScalarClass or PcreByteOpcode.ScalarSet or PcreByteOpcode.ScalarExpression
				or PcreByteOpcode.CaptureStart or PcreByteOpcode.CaptureEnd or PcreByteOpcode.Start or PcreByteOpcode.SearchStart
				or PcreByteOpcode.StartLine or PcreByteOpcode.EndLine or PcreByteOpcode.EndBeforeFinalLf or PcreByteOpcode.End
				or PcreByteOpcode.Split or PcreByteOpcode.Jump or PcreByteOpcode.Mark or PcreByteOpcode.Progress
				or PcreByteOpcode.AtomicEnter or PcreByteOpcode.AtomicExit or PcreByteOpcode.Accept ) ) { return false; }
		}
		if ( !hasReference ) { return false; }
		// An opaque reference before consumption blocks native first-character
		// inference even when the whole body is nonnullable. An empty accepting
		// path also blocks it. Keep mandatory consumption and the root-anchor proof.
		var visited = new bool[instructions.Count];
		var pending = new Stack<int>();
		pending.Push( 0 );
		var visits = 0;
		while ( pending.TryPop( out var pc ) ) {
			cancellationToken.ThrowIfCancellationRequested();
			if ( (uint)pc >= (uint)instructions.Count ) { return false; }
			if ( visited[pc] ) { continue; }
			if ( ++visits > MaximumStartClassVisits ) { return false; }
			visited[pc] = true;
			var instruction = instructions[pc];
			switch ( instruction.Opcode ) {
				case PcreByteOpcode.Backreference:
				case PcreByteOpcode.Accept: return true;
				case PcreByteOpcode.Literal:
				case PcreByteOpcode.Any:
				case PcreByteOpcode.Class:
				case PcreByteOpcode.ScalarClass:
				case PcreByteOpcode.ScalarSet:
				case PcreByteOpcode.ScalarExpression: break;
				case PcreByteOpcode.Split:
					pending.Push( instruction.First );
					pending.Push( instruction.Second );
					break;
				case PcreByteOpcode.Jump: pending.Push( instruction.First ); break;
				case PcreByteOpcode.Progress: pending.Push( instruction.Second ); break;
				default: pending.Push( pc + 1 ); break;
			}
		}
		return HasWideClassBackreferencePrefix();
	}

	private bool HasWideClassBackreferencePrefix() {
		// A single ASCII class with more than two possible characters cannot
		// supply JIT's first-character pair. A following reference stops its
		// prefix scan, so STARTLINE still wins over the first-character bitmap.
		// Keep this proof linear: another consuming atom can supply a later pair.
		if ( turkishCasing ) { return false; }
		var hasClass = false;
		foreach ( var instruction in instructions ) {
			cancellationToken.ThrowIfCancellationRequested();
			switch ( instruction.Opcode ) {
				case PcreByteOpcode.Backreference: return hasClass;
				case PcreByteOpcode.ScalarSet when !hasClass && instruction.Second == 0 && instruction.Predicates.IsEmpty:
					var set = default( PcreByteSet );
					foreach ( var range in instruction.Ranges.Span ) {
						cancellationToken.ThrowIfCancellationRequested();
						if ( range.Start < 0 || range.End > 127 ) { return false; }
						set = set.Union( PcreByteSet.Range( (byte)range.Start, (byte)range.End ) );
					}
					if ( instruction.Caseless ) { set = set.AsciiCaseClosure(); }
					if ( BitOperations.PopCount( set.A ) + BitOperations.PopCount( set.B ) <= 2 ) { return false; }
					hasClass = true;
					break;
				case PcreByteOpcode.CaptureStart:
				case PcreByteOpcode.CaptureEnd:
				case PcreByteOpcode.Start:
				case PcreByteOpcode.SearchStart:
				case PcreByteOpcode.StartLine:
				case PcreByteOpcode.EndLine:
				case PcreByteOpcode.EndBeforeFinalLf:
				case PcreByteOpcode.End:
				case PcreByteOpcode.AtomicEnter:
				case PcreByteOpcode.AtomicExit: break;
				default: return false;
			}
		}
		return false;
	}

	private (PcreByteNode? Atom, bool Skip) FindUtfCrLfRootStarAtom( PcreByteAlternatives root ) {
		if ( root.Branches.Count != 1 || root.Branches[0].Count == 0 ) { return default; }
		var visits = 1;
		var branch = root.Branches[0];
		var index = 0;
		var groupDepth = 0;
		var skip = true;
		HashSet<int>? captures = null;
		while ( index < branch.Count ) {
			cancellationToken.ThrowIfCancellationRequested();
			var node = branch[index++];
			// Native bitmap and early-fail study both ignore word boundaries.
			if ( node is PcreByteWordBoundary ) {
				if ( ++visits > MaximumStartClassVisits ) { return default; }
				continue;
			}
			var cost = 2;
			if ( node is PcreByteAtomic atomic ) {
				// Bitmap study crosses explicit atomic groups, but early-fail
				// descent does not. Possessive repeats keep their iterator rules.
				if ( atomic.Child is PcreByteNoncapturingGroup ) {
					if ( ++visits > MaximumStartClassVisits ) { return default; }
					skip = false;
				} else if ( atomic.Child is not PcreByteRepeat ) { return default; }
				if ( atomic.Child is PcreByteRepeat { Child: PcreByteGroup or PcreByteNoncapturingGroup
					or PcreByteAtomic { Child: PcreByteNoncapturingGroup } } ) { skip = false; }
				node = atomic.Child;
				cost++;
			}
			if ( IsUtfCrLfErasedRepeat( node ) ) {
				if ( visits > MaximumStartClassVisits - cost ) { return default; }
				visits += cost;
				continue;
			}
			// Native copies required groups with ordinary KET before optional/loop bodies.
			if ( node is PcreByteRepeat { Minimum: >= 1, Maximum: > 0 } required
				&& ( required.Maximum != int.MaxValue || required.Minimum >= 2 ) ) {
				if ( required.Child is not ( PcreByteGroup or PcreByteNoncapturingGroup
					or PcreByteAtomic { Child: PcreByteNoncapturingGroup } )
					|| visits > MaximumStartClassVisits - cost ) { return default; }
				visits += cost;
				node = required.Child;
				if ( node is PcreByteAtomic { Child: PcreByteNoncapturingGroup group } ) {
					if ( ++visits > MaximumStartClassVisits ) { return default; }
					skip = false;
					node = group;
				}
			}
			var body = node switch {
				PcreByteGroup group => group.Body,
				PcreByteNoncapturingGroup group => group.Body,
				_ => null
			};
			if ( body is not null ) {
				if ( visits >= MaximumStartClassVisits || body.Branches.Count != 1
					|| body.Branches[0].Count == 0 ) { return default; }
				if ( node is PcreByteGroup capture ) { (captures ??= new()).Add( capture.Number ); }
				visits++;
				groupDepth++;
				branch = body.Branches[0];
				index = 0;
				continue;
			}
			// Bitmap study reaches deeper groups than iterator recovery. Only
			// ancestors of this star count; its following capture is independent.
			if ( node is not PcreByteRepeat { Minimum: 0, Maximum: int.MaxValue } repeat ) { return default; }
			skip &= groupDepth <= 4;
			if ( captures is not null ) {
				// Only references/tests on this ancestor chain prevent its native
				// early-fail descent. A later capture does not own this star's cache.
				var classification = ClassifyUtfCaptureRepeat( root, captures );
				if ( !classification.Eligible ) { return default; }
				skip &= classification.Skip;
			}
			// A group loop is not a scalar early-fail cache owner.
			if ( repeat.Child is PcreByteGroup or PcreByteNoncapturingGroup
				or PcreByteAtomic { Child: PcreByteNoncapturingGroup } ) { skip = false; }
			return (repeat.Child, skip);
		}
		return default;
	}

	private static bool IsUtfCrLfErasedRepeat( PcreByteNode node ) => node is PcreByteRepeat {
		Maximum: 0, Child: PcreByteBackreference or PcreByteLiteral or PcreByteAny
			or PcreByteScalarClass or PcreByteScalarSet or PcreByteScalarExpression or PcreByteNewlineSequence or PcreByteGrapheme
	};

	private static bool IsUtfCrLfRetainedZeroRepeat( PcreByteNode node ) => node is PcreByteRepeat {
		Maximum: 0, Child: PcreByteGroup or PcreByteNoncapturingGroup
			or PcreByteLookahead or PcreByteLookbehind or PcreByteLiteralAssertion
			or PcreByteCaptureConditional
			or PcreByteAtomic { Child: PcreByteNoncapturingGroup }
	};

	private static bool IsUtfCrLfSkippedAssertion( PcreByteNode node ) => node is
		PcreByteLiteralAssertion { IsPositive: false } or PcreByteLiteralAssertion { IsBehind: true }
		or PcreByteLookahead { IsPositive: false } or PcreByteLookbehind;

	private (PcreByteScalarSet? Set, bool Skip) FindUtfCrLfLeadingRepeat( PcreByteAlternatives root ) {
		// Native bitmap study recognizes deeper leading groups than type_skip,
		// which follows only four optimized groups to PLUS. Keep recognition
		// separate from iterator acceleration so deeper repeats retain LF entry.
		// Explicit atomic groups wrap a noncapturing group; a possessive quantifier
		// wraps the repeat itself. ASCII and wide classes share this recovery.
		if ( root.Branches.Count != 1 || root.Branches[0].Count == 0 ) { return default; }
		var visits = 1;
		var leading = FindUtfCrLfLeadingNode( root.Branches[0], ref visits );
		var node = leading.Node;
		var skip = !leading.BlocksSkip;
		var groupDepth = 0;
		HashSet<int>? captures = null;
		while ( true ) {
			cancellationToken.ThrowIfCancellationRequested();
			var body = node switch {
				PcreByteGroup group => group.Body,
				PcreByteNoncapturingGroup group => group.Body,
				// Atomic groups retain mandatory-set bitmap study even without
				// a first star, but cannot assign recovery to the following PLUS.
				PcreByteAtomic { Child: PcreByteNoncapturingGroup group } => group.Body,
				_ => null
			};
			if ( body is null ) { break; }
			if ( ++visits > MaximumStartClassVisits || body.Branches.Count != 1
				|| body.Branches[0].Count == 0 ) { return default; }
			if ( node is PcreByteGroup capture ) { (captures ??= new()).Add( capture.Number ); }
			skip &= node is not PcreByteAtomic;
			groupDepth++;
			leading = FindUtfCrLfLeadingNode( body.Branches[0], ref visits );
			skip &= !leading.BlocksSkip;
			node = leading.Node;
		}
		var set = FindUtfCrLfMandatoryRepeatSet( node );
		if ( set is null ) { return default; }
		skip &= groupDepth <= 4;
		if ( captures is not null ) {
			var classification = ClassifyUtfCaptureRepeat( root, captures );
			if ( !classification.Eligible ) { return default; }
			skip &= classification.Skip;
		}
		return (set, skip);
	}

	private PcreByteScalarSet? FindUtfCrLfMandatoryRepeatSet( PcreByteNode? node ) {
		if ( node is PcreByteAtomic atomic ) { node = atomic.Child; }
		if ( node is not PcreByteRepeat { Minimum: 1, Maximum: int.MaxValue,
			Child: PcreByteScalarSet { Negated: false } set } || !set.Predicates.IsEmpty ) { return null; }
		var lf = false;
		foreach ( var range in set.Ranges.Span ) {
			cancellationToken.ThrowIfCancellationRequested();
			if ( range.Start < 0 || range.End > 0x10FFFF || range.Start > range.End
				|| range.Start <= '\r' && range.End >= '\r' ) { return null; }
			lf |= range.Start <= '\n' && range.End >= '\n';
		}
		return lf ? set : null;
	}

	private PcreByteScalarSet? FindUtfCrLfJoinedRepeat( PcreByteAlternatives root ) {
		if ( root.Branches.Count != 1 || root.Branches[0].Count == 0 ) { return null; }
		// Compile-time branch continuations only; no VM frames or subject spans.
		var continuations = new Stack<(IReadOnlyList<PcreByteNode> Branch, int Index,
			PcreByteAlternatives Body, int NextBranch, int RepeatCopies, int RepeatStartVisits)>();
		var captures = new HashSet<int>();
		var branch = root.Branches[0];
		var index = 0;
		var visits = 1;
		var blocksSkip = false;
		var joined = false;
		var pendingAlternatives = 0;
		var pendingRepeats = 0;
		while ( true ) {
			cancellationToken.ThrowIfCancellationRequested();
			var leading = FindUtfCrLfLeadingNode( branch, ref visits, index, blocksSkip );
			blocksSkip = leading.BlocksSkip;
			if ( leading.Nullable ) {
				if ( !continuations.TryPop( out var next ) ) { return null; }
				if ( next.NextBranch < next.Body.Branches.Count ) {
					if ( ++visits > MaximumStartClassVisits ) { return null; }
					continuations.Push( (next.Branch, next.Index, next.Body, next.NextBranch + 1,
						next.RepeatCopies, next.RepeatStartVisits) );
					branch = next.Body.Branches[next.NextBranch];
					index = 0;
					continue;
				}
				if ( next.RepeatCopies > 0 ) {
					var copies = next.RepeatCopies - 1;
					var perCopy = visits - next.RepeatStartVisits;
					// Include the group visit even for an empty body; never multiply unchecked.
					if ( copies > 0 ) {
						if ( perCopy > ( MaximumStartClassVisits - visits ) / copies ) { return null; }
						visits += perCopy * copies;
					}
					pendingRepeats--;
				}
				if ( next.Body.Branches.Count > 1 ) { pendingAlternatives--; }
				(branch, index) = (next.Branch, next.Index);
				// The returned group is retained even when its body is empty or erased.
				blocksSkip = true;
				joined = true;
				continue;
			}
			var node = leading.Node;
			if ( node is null ) { return null; }
			var candidate = node;
			var repeatCopies = 0;
			var repeatMinimum = 0;
			var repeatCost = 0;
			var repeatBlocksSkip = false;
			if ( candidate is PcreByteAtomic { Child: PcreByteRepeat } modifier ) {
				candidate = modifier.Child;
				repeatCost = 1;
				repeatBlocksSkip = true;
			}
			if ( candidate is PcreByteRepeat { Minimum: >= 0, Maximum: > 0 } repeat ) {
				candidate = repeat.Child;
				repeatCopies = repeat.Maximum;
				repeatMinimum = repeat.Minimum;
				repeatCost++;
				repeatBlocksSkip |= repeat.Minimum == 0;
			}
			var body = candidate switch {
				PcreByteGroup group => group.Body,
				PcreByteNoncapturingGroup group => group.Body,
				PcreByteAtomic { Child: PcreByteNoncapturingGroup group } => group.Body,
				_ => null
			};
			if ( body is not null ) {
				if ( repeatCopies == int.MaxValue ) {
					// Required copies plus one loop body; guard before adding.
					if ( repeatMinimum >= MaximumStartClassVisits ) { return null; }
					repeatCopies = repeatMinimum + 1;
					repeatBlocksSkip |= repeatMinimum <= 1;
				}
				var cost = 1 + repeatCost;
				if ( visits > MaximumStartClassVisits - cost || body.Branches.Count == 0 ) { return null; }
				visits += cost;
				if ( candidate is PcreByteGroup capture ) { captures.Add( capture.Number ); }
				if ( repeatCopies > 0 ) {
					pendingRepeats++;
					blocksSkip |= repeatBlocksSkip;
				}
				// Atomic groups stop native early-fail descent into their bodies.
				blocksSkip |= candidate is PcreByteAtomic;
				if ( body.Branches.Count > 1 ) {
					pendingAlternatives++;
					// Native alternative groups start early-fail study with a retained count.
					blocksSkip = true;
				}
				continuations.Push( (branch, leading.NextIndex, body, 1,
					repeatCopies, repeatCopies > 0 ? visits - 1 : 0) );
				branch = body.Branches[0];
				index = 0;
				continue;
			}
			var set = FindUtfCrLfMandatoryRepeatSet( node );
			// A nested return must not bypass unchecked alternatives or repeat bodies.
			if ( !joined || pendingAlternatives != 0 || pendingRepeats != 0 || set is null
				|| !ClassifyUtfCaptureRepeat( root, captures ).Eligible ) { return null; }
			// Returned groups block later PLUS recovery, with or without a first-star owner.
			return set;
		}
	}

	private (PcreByteNode? Node, bool BlocksSkip, int NextIndex, bool Nullable) FindUtfCrLfLeadingNode(
		IReadOnlyList<PcreByteNode> branch, ref int visits, int startIndex = 0, bool blocksSkip = false,
		bool allowUnboundedOptionalRepeats = true ) {
		// Bitmap study crosses skipped assertions, retained zero brackets and optional
		// atoms, but their opcodes prevent repeat skipping. Primitive/reference0 vanishes.
		for ( var index = startIndex; index < branch.Count; index++ ) {
			cancellationToken.ThrowIfCancellationRequested();
			var node = branch[index];
			var candidate = node;
			var wrapper = 0;
			if ( candidate is PcreByteAtomic atomic ) { candidate = atomic.Child; wrapper = 1; }
			var (cost, retained) = candidate switch {
				// Boundaries assert at runtime but do not raise native early-fail count.
				PcreByteWordBoundary => (1, false),
				// Bitmap study skips these bodies, but early-fail descent stops here.
				PcreByteNode assertion when IsUtfCrLfSkippedAssertion( assertion ) => (2, true),
				// Optional assertion copies can expose their bodies to native study.
				// Exact copies stay skipped; bound the count before multiplication.
				PcreByteRepeat { Maximum: > 0 } repeat when repeat.Minimum == repeat.Maximum
					&& repeat.Maximum <= ( MaximumStartClassVisits - 1 ) / 2
					&& IsUtfCrLfSkippedAssertion( repeat.Child ) => (repeat.Maximum * 2 + 1, true),
				PcreByteRepeat { Maximum: > 0 } repeat
					when repeat.Minimum != repeat.Maximum && repeat.Maximum <= ( MaximumStartClassVisits - 1 ) / 2
						&& HasUtfCrLfOptionalAssertionBitmap( repeat.Child, ref visits ) => (repeat.Maximum * 2 + 1, true),
				// A retained optional group studies its mandatory inner head, rather
				// than the optional-atom opcode used for a direct literal/type query.
				PcreByteRepeat { Minimum: 0, Maximum: > 0 } repeat
					when repeat.Maximum <= ( MaximumStartClassVisits - 1 ) / 2
						&& HasUtfCrLfOptionalGroupBitmap( repeat.Child, ref visits ) => (repeat.Maximum * 2 + 1, true),
				PcreByteRepeat omitted when IsUtfCrLfErasedRepeat( omitted ) => (2, false),
				// Queries raise early-fail count to three. A root star owns type_skip;
				// both prevent the following PLUS from receiving its own skip marker.
				PcreByteRepeat { Minimum: 0, Maximum: > 0, Child: PcreByteLiteral literal } repeat
					when CanCrossUtfCrLfOptionalRepeat( repeat, blocksSkip, allowUnboundedOptionalRepeats )
						&& HasUtfCrLfLiteralBitmap( literal.Value, literal.Caseless, literal.CaselessRestricted ) => (2, true),
				PcreByteRepeat { Minimum: 0, Maximum: > 0, Child: PcreByteScalarSet set } repeat
					when CanCrossUtfCrLfOptionalRepeat( repeat, blocksSkip, allowUnboundedOptionalRepeats )
						&& IsUtfCrLfOptionalSet( set, ref visits ) => (2, true),
				// These type operands have bitmap study and exclude CR.
				// Parsed kinds already distinguish UCP properties and ASCII restrictions.
				PcreByteRepeat { Minimum: 0, Maximum: > 0, Child: PcreByteScalarClass characterClass } repeat
					when CanCrossUtfCrLfOptionalRepeat( repeat, blocksSkip, allowUnboundedOptionalRepeats )
						&& HasUtfCrLfTypeBitmap( characterClass ) => (2, true),
				PcreByteRepeat repeat when IsUtfCrLfRetainedZeroRepeat( repeat )
					=> (repeat.Child is PcreByteAtomic ? 3 : 2, true),
				_ => (0, false)
			};
			if ( cost == 0 ) { return (node, blocksSkip, index + 1, false); }
			cost += wrapper;
			if ( visits > MaximumStartClassVisits - cost ) { return default; }
			visits += cost;
			blocksSkip |= retained;
		}
		return (null, blocksSkip, branch.Count, true);
	}

	private bool CanCrossUtfCrLfOptionalRepeat( PcreByteRepeat repeat, bool blocksSkip, bool allowUnboundedOptionalRepeats ) =>
		repeat.Maximum != int.MaxValue || allowUnboundedOptionalRepeats
			&& ( blocksSkip || ReferenceEquals( repeat.Child, utfCrLfLeadingStarAtom ) );

	private bool IsUtfCrLfOptionalSet( PcreByteScalarSet set, ref int visits ) {
		if ( !HasUtfCrLfClassBitmap( set, ref visits ) ) { return false; }
		// Optional singleton folded literals can use TYPEQUERY/PT_CLIST, whose
		// study differs from the mandatory PROP/PT_CLIST inside an assertion.
		return !set.Caseless || set.Source == PcreByteScalarSetSource.Class || set.Ranges.Length != 1
			|| set.Source == PcreByteScalarSetSource.Literal
				&& HasUtfCrLfLiteralBitmap( set.SourceLiteral, set.Caseless, set.CaselessRestricted )
			|| set.Ranges.Span[0].Start != set.Ranges.Span[0].End;
	}

	private bool HasUtfCrLfClassBitmap( PcreByteScalarSet set, ref int visits ) {
		if ( set.Negated || !set.Predicates.IsEmpty || set.Ranges.IsEmpty ) { return false; }
		foreach ( var range in set.Ranges.Span ) {
			cancellationToken.ThrowIfCancellationRequested();
			if ( ++visits > MaximumStartClassVisits || range.Start < 0 || range.End > 0x10FFFF
				|| range.Start > range.End || range.Start <= '\r' && range.End >= '\r' ) { return false; }
		}
		return true;
	}

	private static bool HasUtfCrLfTypeBitmap( PcreByteScalarClass node ) => node is {
		Kind: PcreByteScalarClassKind.AsciiDigit or PcreByteScalarClassKind.AsciiWord
			or PcreByteScalarClassKind.HorizontalSpace, Negated: false
	} or { Kind: PcreByteScalarClassKind.AsciiSpace, Negated: true };

	private static bool HasUtfCrLfMandatoryLiteralBitmap( int scalar ) => Rune.IsValid( scalar ) && scalar != '\r';

	private static bool HasUtfCrLfMandatoryLiteralRepeatBitmap( PcreByteNode node ) {
		if ( node is PcreByteAtomic { Child: PcreByteRepeat possessive } ) { node = possessive; }
		return node is PcreByteRepeat { Minimum: > 0, Maximum: > 0, Child: PcreByteLiteral literal }
			&& HasUtfCrLfMandatoryLiteralBitmap( literal.Value );
	}

	private bool HasUtfCrLfMandatoryClassRepeatBitmap( PcreByteNode node, ref int visits ) {
		if ( node is PcreByteAtomic { Child: PcreByteRepeat possessive } ) { node = possessive; }
		return node is PcreByteRepeat { Minimum: > 0, Maximum: > 0, Child: PcreByteScalarSet set }
			&& HasUtfCrLfClassBitmap( set, ref visits );
	}

	private static bool HasUtfCrLfMandatoryTypeRepeatBitmap( PcreByteNode node ) {
		if ( node is PcreByteAtomic { Child: PcreByteRepeat possessive } ) { node = possessive; }
		return node is PcreByteRepeat { Minimum: > 0, Maximum: > 0, Child: PcreByteScalarClass characterClass }
			&& HasUtfCrLfTypeBitmap( characterClass );
	}

	private static PcreByteNode? FindUtfCrLfMandatoryGroupRepeat( PcreByteNode node ) {
		if ( node is PcreByteAtomic { Child: PcreByteRepeat possessive } ) { node = possessive; }
		return node is PcreByteRepeat { Minimum: > 0, Maximum: > 0,
			Child: PcreByteGroup or PcreByteNoncapturingGroup
				or PcreByteAtomic { Child: PcreByteNoncapturingGroup } } repeat
			? repeat.Child
			: null;
	}

	private bool HasUtfCrLfMandatoryGroupRepeatBitmap( PcreByteNode node, ref int visits ) {
		var group = FindUtfCrLfMandatoryGroupRepeat( node );
		return group is not null && ++visits <= MaximumStartClassVisits
			&& HasUtfCrLfDirectGroupBitmap( group, ref visits );
	}

	private static bool TryGetUtfCrLfLiteralAssertionFirstScalar( PcreByteNode node, out int scalar,
		bool allowCaseless = false ) {
		scalar = 0;
		return node is PcreByteLiteralAssertion assertion && ( allowCaseless || !assertion.Caseless )
			&& PcreUtf8.TryRead( assertion.Bytes.Span, 0, out scalar, out _ );
	}

	private static bool HasUtfCrLfLeadingLiteralBehindBitmap( PcreByteLiteralAssertion behind ) {
		var bytes = behind.Bytes.Span;
		if ( bytes.IsEmpty ) { return false; }
		var offset = 0;
		for ( var count = 0; count < 8 && offset < bytes.Length; count++ ) {
			// CR behind a candidate LF can succeed inside CRLF; the specialized skip cannot discard that LF.
			if ( !PcreUtf8.TryRead( bytes, offset, out var scalar, out var width )
				|| !HasUtfCrLfMandatoryLiteralBitmap( scalar ) ) { return false; }
			offset += width;
		}
		return offset == bytes.Length;
	}

	private static bool HasUtfCrLfLeadingNegativeLiteralBitmap( PcreByteLiteralAssertion negative ) {
		var bytes = negative.Bytes.Span;
		if ( bytes.IsEmpty ) { return false; }
		var offset = 0;
		for ( var count = 0; count < 8 && offset < bytes.Length; count++ ) {
			if ( !PcreUtf8.TryRead( bytes, offset, out var scalar, out var width )
				|| !HasUtfCrLfMandatoryLiteralBitmap( scalar ) || scalar == '\n' ) { return false; }
			offset += width;
		}
		return offset == bytes.Length;
	}

	private bool HasUtfCrLfPositiveClassAssertionBitmap( PcreByteNode node, ref int prefixCost, int opcodeCost ) {
		var body = node switch {
			PcreByteLookahead { IsPositive: true } ahead => ahead.Body,
			PcreByteLookbehind { IsPositive: true } behind => behind.Body,
			_ => null
		};
		if ( body is null || body.Branches.Count != 1 || body.Branches[0].Count != 1 ) { return false; }
		var head = body.Branches[0][0];
		if ( head is not ( PcreByteScalarSet or PcreByteScalarClass ) ) { return false; }
		var headVisits = 0;
		if ( !HasUtfCrLfMandatoryBitmapHead( head, ref headVisits )
			|| prefixCost > MaximumStartClassVisits - opcodeCost - 2 - headVisits ) { return false; }
		// Charge the general assertion's body and branch, plus an uncharged middle opcode.
		prefixCost += opcodeCost + 2 + headVisits;
		return true;
	}

	private bool HasUtfCrLfNegativeClassAssertionBitmap( PcreByteNode node, ref int prefixCost, int opcodeCost ) {
		var body = node switch {
			PcreByteLookahead { IsPositive: false } ahead => ahead.Body,
			PcreByteLookbehind { IsPositive: false } behind => behind.Body,
			_ => null
		};
		if ( body is null || body.Branches.Count != 1 || body.Branches[0].Count != 1 ) { return false; }
		var head = body.Branches[0][0];
		if ( head is not ( PcreByteScalarSet or PcreByteScalarClass ) ) { return false; }
		var headVisits = 0;
		if ( head is PcreByteScalarSet set ) {
			if ( set.Ranges.IsEmpty && set.Predicates.IsEmpty ) { return false; }
			foreach ( var range in set.Ranges.Span ) {
				cancellationToken.ThrowIfCancellationRequested();
				if ( ++headVisits > MaximumStartClassVisits || range.Start < 0 || range.End > 0x10FFFF
					|| range.Start > range.End ) { return false; }
			}
			foreach ( var predicate in set.Predicates.Span ) {
				cancellationToken.ThrowIfCancellationRequested();
				if ( ++headVisits > MaximumStartClassVisits ) { return false; }
			}
		}
		if ( prefixCost > MaximumStartClassVisits - opcodeCost - 2 - headVisits ) { return false; }
		// Native study skips negative assertion bodies independently of scalar
		// membership. The repeated group's mandatory head is checked separately.
		prefixCost += opcodeCost + 2 + headVisits;
		return true;
	}

	private bool HasUtfCrLfNegativeAssertionBitmap( PcreByteNode node, ref int prefixCost, int opcodeCost ) {
		// Preserve the established single-class path and its exact charges.
		if ( HasUtfCrLfNegativeClassAssertionBitmap( node, ref prefixCost, opcodeCost ) ) { return true; }
		var body = node switch {
			PcreByteLookahead { IsPositive: false, NonAtomic: false } ahead => ahead.Body,
			PcreByteLookbehind { IsPositive: false, NonAtomic: false } behind => behind.Body,
			_ => null
		};
		if ( body is null ) { return false; }
		var bodyVisits = 0;
		var pending = new Stack<(PcreByteNode? Node, PcreByteAlternatives? Body)>();
		pending.Push( (null, body) );
		while ( pending.TryPop( out var entry ) ) {
			cancellationToken.ThrowIfCancellationRequested();
			if ( ++bodyVisits > MaximumStartClassVisits ) { return false; }
			if ( entry.Body is { } alternatives ) {
				if ( alternatives.Branches.Count == 0
					|| alternatives.Branches.Count > MaximumStartClassVisits - bodyVisits - pending.Count ) { return false; }
				foreach ( var branch in alternatives.Branches ) {
					cancellationToken.ThrowIfCancellationRequested();
					if ( ++bodyVisits > MaximumStartClassVisits
						|| branch.Count > MaximumStartClassVisits - bodyVisits - pending.Count ) { return false; }
					foreach ( var child in branch ) {
						cancellationToken.ThrowIfCancellationRequested();
						pending.Push( (child, null) );
					}
				}
				continue;
			}
			var childBody = entry.Node switch {
				PcreByteGroup group => group.Body,
				PcreByteNoncapturingGroup group => group.Body,
				PcreByteLookahead { NonAtomic: false } ahead => ahead.Body,
				PcreByteLookbehind { NonAtomic: false } behind => behind.Body,
				_ => null
			};
			if ( childBody is not null ) {
				pending.Push( (null, childBody) );
			} else {
				switch ( entry.Node ) {
					case PcreByteLiteral literal:
						if ( !Rune.IsValid( literal.Value ) ) { return false; }
						break;
					case PcreByteScalarClass or PcreByteAny or PcreByteWordBoundary: break;
					case PcreByteScalarSet set:
						if ( set.Ranges.IsEmpty && set.Predicates.IsEmpty ) { return false; }
						foreach ( var range in set.Ranges.Span ) {
							cancellationToken.ThrowIfCancellationRequested();
							if ( ++bodyVisits > MaximumStartClassVisits || range.Start < 0 || range.End > 0x10FFFF
								|| range.Start > range.End ) { return false; }
						}
						foreach ( var predicate in set.Predicates.Span ) {
							cancellationToken.ThrowIfCancellationRequested();
							if ( ++bodyVisits > MaximumStartClassVisits ) { return false; }
						}
						break;
					case PcreByteLiteralAssertion literal:
						for ( var offset = 0; offset < literal.Bytes.Length; ) {
							cancellationToken.ThrowIfCancellationRequested();
							if ( ++bodyVisits > MaximumStartClassVisits
								|| !PcreUtf8.TryRead( literal.Bytes.Span, offset, out _, out var width ) ) { return false; }
							offset += width;
						}
						break;
					case PcreByteAtomic atomic: pending.Push( (atomic.Child, null) ); break;
					case PcreByteRepeat repeat: pending.Push( (repeat.Child, null) ); break;
					default: return false;
				}
			}
			if ( pending.Count > MaximumStartClassVisits - bodyVisits ) { return false; }
		}
		// Native skips this body. No inner mandatory head is required, but all
		// structural validation must succeed before committing speculative costs.
		if ( prefixCost > MaximumStartClassVisits - opcodeCost - bodyVisits ) { return false; }
		prefixCost += opcodeCost + bodyVisits;
		return true;
	}

	private bool HasUtfCrLfLeadingAssertionZeroGroupRepeatBitmap( IReadOnlyList<PcreByteNode> branch, ref int visits ) {
		// This nullable repeat cannot establish a mandatory consuming head.
		// Require a bounded leading assertion and a CR-excluding repeated-group head.
		if ( branch.Count < 2 ) { return false; }
		// The outer assertion and the repeat each charge one visit.
		// Charge each zero-width node before probing the repeated group head.
		var prefixCost = 2;
		if ( branch[0] is PcreByteLiteralAssertion { IsPositive: true, IsBehind: false } ahead ) {
			if ( !TryGetUtfCrLfLiteralAssertionFirstScalar( ahead, out var aheadScalar, allowCaseless: true )
				|| !HasUtfCrLfMandatoryLiteralBitmap( aheadScalar ) ) { return false; }
		} else if ( branch[0] is PcreByteLiteralAssertion { IsPositive: true, IsBehind: true } behind ) {
			if ( !HasUtfCrLfLeadingLiteralBehindBitmap( behind ) ) { return false; }
		} else if ( branch[0] is PcreByteLiteralAssertion { IsPositive: false } negative ) {
			// A bounded newline-free negative assertion can fall through the optional group at LF.
			if ( !HasUtfCrLfLeadingNegativeLiteralBitmap( negative ) ) { return false; }
		} else if ( !HasUtfCrLfPositiveClassAssertionBitmap( branch[0], ref prefixCost, 0 )
			&& !HasUtfCrLfNegativeAssertionBitmap( branch[0], ref prefixCost, 0 ) ) { return false; }
		var allowCaselessMiddle = branch[0].Caseless && branch[0] is
			( PcreByteLiteralAssertion or PcreByteLookahead or PcreByteLookbehind );
		for ( var index = 1; index < branch.Count - 1; index++ ) {
			cancellationToken.ThrowIfCancellationRequested();
			if ( branch[index] is PcreByteLookahead or PcreByteLookbehind ) {
				if ( !HasUtfCrLfPositiveClassAssertionBitmap( branch[index], ref prefixCost, 2 )
					&& !HasUtfCrLfNegativeAssertionBitmap( branch[index], ref prefixCost, 2 ) ) { return false; }
				continue;
			}
			var cost = branch[index] switch {
				PcreByteWordBoundary => 1,
				PcreByteLiteralAssertion assertion when TryGetUtfCrLfLiteralAssertionFirstScalar( assertion, out _,
					allowCaselessMiddle ) => 2,
				_ => 0
			};
			if ( cost == 0 || prefixCost > MaximumStartClassVisits - cost ) { return false; }
			prefixCost += cost;
		}
		var repeatNode = branch[branch.Count - 1];
		if ( repeatNode is PcreByteAtomic { Child: PcreByteRepeat possessive } ) { repeatNode = possessive; }
		if ( repeatNode is not PcreByteRepeat { Minimum: 0, Maximum: > 0,
			Child: PcreByteGroup or PcreByteNoncapturingGroup
				or PcreByteAtomic { Child: PcreByteNoncapturingGroup } } repeat
			|| visits > MaximumStartClassVisits - prefixCost ) { return false; }
		var probeVisits = visits + prefixCost;
		if ( !HasUtfCrLfDirectGroupBitmap( repeat.Child, ref probeVisits ) ) { return false; }
		visits = probeVisits;
		return true;
	}

	private bool HasUtfCrLfMandatoryBitmapHead( PcreByteNode node, ref int visits ) => node switch {
		PcreByteLiteral literal => HasUtfCrLfMandatoryLiteralBitmap( literal.Value ),
		PcreByteScalarClass characterClass => HasUtfCrLfTypeBitmap( characterClass ),
		PcreByteScalarSet set => HasUtfCrLfClassBitmap( set, ref visits ),
		_ => false
	};

	private bool HasUtfCrLfOptionalGroupBitmap( PcreByteNode node, ref int visits ) {
		var body = node switch {
			PcreByteGroup capture => capture.Body,
			PcreByteNoncapturingGroup group => group.Body,
			PcreByteAtomic { Child: PcreByteNoncapturingGroup group } => group.Body,
			_ => null
		};
		if ( body is null ) { return false; }
		// Preserve the established noncapturing single-leaf path and charges.
		if ( node is PcreByteNoncapturingGroup && body.Branches.Count == 1 && body.Branches[0].Count == 1 ) {
			var head = body.Branches[0][0];
			if ( head is PcreByteLiteral or PcreByteScalarClass or PcreByteScalarSet ) {
				cancellationToken.ThrowIfCancellationRequested();
				if ( visits > MaximumStartClassVisits - 2 ) { return false; }
				visits += 2;
				return HasUtfCrLfMandatoryBitmapHead( head, ref visits );
			}
		}
		// A failed bounded attempt must not spend the budget of the existing
		// nullable continuation fallback. Only a successful proof is retained.
		var bodyVisits = visits;
		if ( node is PcreByteAtomic ) {
			if ( bodyVisits >= MaximumStartClassVisits ) { return false; }
			bodyVisits++;
		}
		if ( !HasUtfCrLfMandatoryBodyBitmap( body, ref bodyVisits ) ) { return false; }
		visits = bodyVisits;
		return true;
	}

	private bool HasUtfCrLfOptionalAssertionBitmap( PcreByteNode node, ref int visits ) {
		cancellationToken.ThrowIfCancellationRequested();
		if ( node is PcreByteLiteralAssertion { IsPositive: false, IsBehind: false } literal ) {
			return ++visits <= MaximumStartClassVisits
				&& PcreUtf8.TryRead( literal.Bytes.Span, 0, out var scalar, out _ )
				&& HasUtfCrLfMandatoryLiteralBitmap( scalar );
		}
		if ( node is not PcreByteLookahead { IsPositive: false } assertion ) { return false; }
		return HasUtfCrLfMandatoryBodyBitmap( assertion.Body, ref visits );
	}

	private bool HasUtfCrLfDirectGroupBitmap( PcreByteNode node, ref int visits ) {
		// Bound group depth by charged visits instead of recursive call depth.
		var pending = new Stack<PcreByteNode>();
		pending.Push( node );
		while ( pending.TryPop( out var groupNode ) ) {
			cancellationToken.ThrowIfCancellationRequested();
			var body = groupNode switch {
				PcreByteGroup group => group.Body,
				PcreByteNoncapturingGroup group => group.Body,
				PcreByteAtomic { Child: PcreByteNoncapturingGroup group } => group.Body,
				_ => null
			};
			if ( body is null || ++visits > MaximumStartClassVisits || body.Branches.Count == 0 ) { return false; }
			foreach ( var branch in body.Branches ) {
				cancellationToken.ThrowIfCancellationRequested();
				if ( ++visits > MaximumStartClassVisits || branch.Count == 0 ) { return false; }
				var index = 0;
				while ( index < branch.Count ) {
					cancellationToken.ThrowIfCancellationRequested();
					var cost = branch[index] switch {
						PcreByteWordBoundary => 1,
						PcreByteLookahead or PcreByteLookbehind or PcreByteLiteralAssertion => 2,
						_ => 0
					};
					if ( cost == 0 ) { break; }
					if ( visits > MaximumStartClassVisits - cost ) { return false; }
					visits += cost;
					index++;
				}
				if ( index == branch.Count ) { return false; }
				var head = branch[index];
				if ( head is PcreByteLiteral or PcreByteScalarClass or PcreByteScalarSet ) {
					if ( !HasUtfCrLfMandatoryBitmapHead( head, ref visits ) ) { return false; }
				} else if ( head is PcreByteRepeat or PcreByteAtomic { Child: PcreByteRepeat } ) {
					if ( !HasUtfCrLfMandatoryLiteralRepeatBitmap( head )
						&& !HasUtfCrLfMandatoryClassRepeatBitmap( head, ref visits )
						&& !HasUtfCrLfMandatoryTypeRepeatBitmap( head ) ) {
						var repeatedGroup = FindUtfCrLfMandatoryGroupRepeat( head );
						if ( repeatedGroup is null || ++visits > MaximumStartClassVisits ) { return false; }
						pending.Push( repeatedGroup );
					}
				} else if ( head is PcreByteGroup or PcreByteNoncapturingGroup
					or PcreByteAtomic { Child: PcreByteNoncapturingGroup } ) {
					pending.Push( head );
				} else { return false; }
			}
		}
		return true;
	}

	private bool HasUtfCrLfMandatoryBodyBitmap( PcreByteAlternatives body, ref int visits ) {
		// BRAZERO can enter a bracket body. Require a mandatory bitmap head
		// in every branch, without inferring a nullable group continuation.
		var pending = new Stack<(PcreByteNode? Node, PcreByteAlternatives? Body)>();
		pending.Push( (null, body) );
		while ( pending.TryPop( out var entry ) ) {
			cancellationToken.ThrowIfCancellationRequested();
			if ( ++visits > MaximumStartClassVisits ) { return false; }
			if ( entry.Body is { } alternatives ) {
				if ( alternatives.Branches.Count == 0 ) { return false; }
				foreach ( var branch in alternatives.Branches ) {
					cancellationToken.ThrowIfCancellationRequested();
					if ( ++visits > MaximumStartClassVisits || branch.Count == 0 ) { return false; }
				if ( HasUtfCrLfLeadingAssertionZeroGroupRepeatBitmap( branch, ref visits ) ) { continue; }
					// Native looks past assertions and boundaries before deciding
					// whether a positive ahead can yield to a mandatory character.
					// The first direct head must be a proven CR-excluding literal,
					// its mandatory single-character repeat, a proven range class
					// or its mandatory repeat, or a supported type/repeat.
					var hasDirectMandatoryContinuation = false;
					foreach ( var candidate in branch ) {
						cancellationToken.ThrowIfCancellationRequested();
						if ( candidate is PcreByteLiteral literal ) {
							hasDirectMandatoryContinuation = HasUtfCrLfMandatoryLiteralBitmap( literal.Value );
							break;
						}
						if ( candidate is PcreByteScalarClass characterClass ) {
							hasDirectMandatoryContinuation = HasUtfCrLfTypeBitmap( characterClass );
							break;
						}
						if ( candidate is PcreByteScalarSet set ) {
							// The mandatory leaf charges the range visits. A speculative
							// continuation check must not consume the proof budget twice.
							var probeVisits = visits;
							hasDirectMandatoryContinuation = HasUtfCrLfClassBitmap( set, ref probeVisits );
							break;
						}
						if ( candidate is PcreByteRepeat or PcreByteAtomic { Child: PcreByteRepeat } ) {
							var probeVisits = visits;
							hasDirectMandatoryContinuation = HasUtfCrLfMandatoryLiteralRepeatBitmap( candidate )
								|| HasUtfCrLfMandatoryClassRepeatBitmap( candidate, ref probeVisits )
								|| HasUtfCrLfMandatoryTypeRepeatBitmap( candidate )
								|| HasUtfCrLfMandatoryGroupRepeatBitmap( candidate, ref probeVisits );
							break;
						}
						if ( candidate is PcreByteGroup or PcreByteNoncapturingGroup
							or PcreByteAtomic { Child: PcreByteNoncapturingGroup } ) {
							var probeVisits = visits;
							hasDirectMandatoryContinuation = HasUtfCrLfDirectGroupBitmap( candidate, ref probeVisits );
							break;
						}
						if ( candidate is PcreByteWordBoundary || IsUtfCrLfSkippedAssertion( candidate )
							|| candidate is PcreByteLookahead { IsPositive: true }
								or PcreByteLiteralAssertion { IsPositive: true, IsBehind: false } ) { continue; }
						break;
					}
					// Native bitmap study ignores these unquantified opcodes. A
					// remaining mandatory head is still required in every branch.
					var index = 0;
					while ( index < branch.Count ) {
						cancellationToken.ThrowIfCancellationRequested();
						var cost = branch[index] switch {
							PcreByteWordBoundary => 1,
							PcreByteNode assertion when IsUtfCrLfSkippedAssertion( assertion ) => 2,
							// Intermediate assertions/boundaries do not obscure a direct
							// mandatory head; the outer loop charges each visited node.
							PcreByteNode ahead when ( ahead is PcreByteLookahead { IsPositive: true }
								or PcreByteLiteralAssertion { IsPositive: true, IsBehind: false } )
								&& hasDirectMandatoryContinuation => 2,
							_ => 0
						};
						if ( cost == 0 ) { break; }
						if ( visits > MaximumStartClassVisits - cost ) { return false; }
						visits += cost;
						index++;
					}
					if ( index == branch.Count ) { return false; }
					pending.Push( (branch[index], null) );
				}
				continue;
			}
			switch ( entry.Node ) {
				case PcreByteGroup group: pending.Push( (null, group.Body) ); break;
				case PcreByteNoncapturingGroup group: pending.Push( (null, group.Body) ); break;
				case PcreByteAtomic atomic: pending.Push( (atomic.Child, null) ); break;
				case PcreByteRepeat repeat when HasUtfCrLfMandatoryLiteralRepeatBitmap( repeat ): break;
				case PcreByteRepeat repeat when HasUtfCrLfMandatoryClassRepeatBitmap( repeat, ref visits ): break;
				case PcreByteRepeat repeat when HasUtfCrLfMandatoryTypeRepeatBitmap( repeat ): break;
				case PcreByteRepeat repeat when HasUtfCrLfMandatoryGroupRepeatBitmap( repeat, ref visits ): break;
				case PcreByteLiteral or PcreByteScalarClass or PcreByteScalarSet:
					if ( !HasUtfCrLfMandatoryBitmapHead( entry.Node, ref visits ) ) { return false; }
					break;
				default: return false;
			}
		}
		return true;
	}

	private bool HasUtfCrLfLiteralBitmap( int scalar, bool caseless, bool restricted ) {
		if ( scalar < 0 || scalar > 0x10FFFF || scalar == '\r' ) { return false; }
		if ( !caseless ) { return true; }
		// Turkish I pairs are property casesets, not simple literal bitmaps.
		if ( turkishCasing && !restricted && scalar is 'I' or 'i' or 0x0130 or 0x0131 ) { return false; }
		// PCRE2 10.48 default UCD_CASESET opcode classification, not membership.
		// Restricted casing suppresses the two ASCII-crossing property casesets.
		if ( restricted && scalar is 0x004B or 0x006B or 0x212A or 0x0053 or 0x0073 or 0x017F ) { return true; }
		return scalar is not (
			0x0053 or 0x0073 or 0x017F
			or 0x01C4 or 0x01C5 or 0x01C6
			or 0x01C7 or 0x01C8 or 0x01C9
			or 0x01CA or 0x01CB or 0x01CC
			or 0x01F1 or 0x01F2 or 0x01F3
			or 0x0345 or 0x0399 or 0x03B9 or 0x1FBE
			or 0x00B5 or 0x039C or 0x03BC
			or 0x03A3 or 0x03C2 or 0x03C3
			or 0x0392 or 0x03B2 or 0x03D0
			or 0x0398 or 0x03B8 or 0x03D1 or 0x03F4
			or 0x03A6 or 0x03C6 or 0x03D5
			or 0x03A0 or 0x03C0 or 0x03D6
			or 0x039A or 0x03BA or 0x03F0
			or 0x03A1 or 0x03C1 or 0x03F1
			or 0x0395 or 0x03B5 or 0x03F5
			or 0x0412 or 0x0432 or 0x1C80
			or 0x0414 or 0x0434 or 0x1C81
			or 0x041E or 0x043E or 0x1C82
			or 0x0421 or 0x0441 or 0x1C83
			or 0x0422 or 0x0442 or 0x1C84 or 0x1C85
			or 0x042A or 0x044A or 0x1C86
			or 0x0462 or 0x0463 or 0x1C87
			or 0x1E60 or 0x1E61 or 0x1E9B
			or 0x03A9 or 0x03C9 or 0x2126
			or 0x004B or 0x006B or 0x212A
			or 0x00C5 or 0x00E5 or 0x212B
			or 0x1C88 or 0xA64A or 0xA64B );
	}

	private (bool Eligible, bool Skip) ClassifyUtfCaptureRepeat( PcreByteAlternatives root, IReadOnlySet<int> captures ) {
		// Native reference/test slots clear optimization only for those captures.
		// Keep their bitmap proof while disabling repeat skipping through a related
		// leading capture. Calls and unsupported pruning remain conservative.
		var pending = new Stack<PcreByteNode>();
		var visits = 0;
		var skip = true;
		if ( !AddBody( root ) ) { return default; }
		while ( pending.TryPop( out var node ) ) {
			cancellationToken.ThrowIfCancellationRequested();
			if ( ++visits > MaximumStartClassVisits ) { return default; }
			switch ( node ) {
				case PcreByteGroup group:
					if ( !AddBody( group.Body ) ) { return default; }
					break;
				case PcreByteNoncapturingGroup group:
					if ( !AddBody( group.Body ) ) { return default; }
					break;
				case PcreByteLookahead assertion:
					if ( !AddBody( assertion.Body ) ) { return default; }
					break;
				case PcreByteLookbehind assertion:
					if ( !AddBody( assertion.Body ) ) { return default; }
					break;
				case PcreByteBackreference reference:
					if ( captures.Contains( reference.Number ) ) { skip = false; }
					ObserveCaptures( reference.DuplicateNumbers );
					break;
				case PcreByteCaptureConditional conditional:
					ObserveCaptures( conditional.CaptureNumbers );
					if ( !AddBody( conditional.Body ) ) { return default; }
					break;
				case PcreByteAtomic atomic: pending.Push( atomic.Child ); break;
				// Native omits a direct zero-count reference, so it has no dependency
				// effect. Retained zero-count group bodies still use generic traversal.
				case PcreByteRepeat { Maximum: 0, Child: PcreByteBackreference }: break;
				case PcreByteRepeat repeat: pending.Push( repeat.Child ); break;
				case PcreByteLiteral or PcreByteAny or PcreByteNewlineSequence or PcreByteFailure
					or PcreByteScalarClass or PcreByteScalarSet or PcreByteClass or PcreByteAnchor
					or PcreByteSearchStart or PcreByteMatchStartReset or PcreByteLineAnchor
					or PcreByteEndBeforeFinalLf or PcreByteWordBoundary or PcreByteLiteralAssertion:
					break;
				default: return default;
			}
		}
		return (true, skip);

		void ObserveCaptures( ReadOnlyMemory<int> numbers ) {
			foreach ( var number in numbers.Span ) {
				cancellationToken.ThrowIfCancellationRequested();
				if ( captures.Contains( number ) ) { skip = false; }
			}
		}

		bool AddBody( PcreByteAlternatives body ) {
			foreach ( var branch in body.Branches ) {
				cancellationToken.ThrowIfCancellationRequested();
				if ( ++visits > MaximumStartClassVisits
					|| branch.Count > MaximumStartClassVisits - visits - pending.Count ) { return false; }
				foreach ( var node in branch ) {
					cancellationToken.ThrowIfCancellationRequested();
					pending.Push( node );
				}
			}
			return true;
		}
	}

	private bool HasUtfCrLfStartClass( PcreByteAlternatives root ) {
		if ( utfCrLfJoinedNullablePrefix && utfCrLfLeadingRepeatSet is not null ) {
			cancellationToken.ThrowIfCancellationRequested();
			// The complete fallback proof checked every nullable prefix and this set.
			return true;
		}
		// Native prefix/start-bitmap scanning rejects CR before VM entry when
		// every initial mandatory positive class excludes it. Wider UTF-8 leaders
		// do not change ASCII CR/LF membership. Keep this independent
		// of source newline metadata and avoid recursive compile-time traversal.
		var pending = new Stack<PcreByteNode>();
		var visits = 1; // Root; conservatively include every proof node below.
		var canStartAtLf = false;
		if ( !AddBranches( root ) ) { return false; }
		while ( pending.TryPop( out var node ) ) {
			cancellationToken.ThrowIfCancellationRequested();
			// Native start-bitmap analysis fails after 1,000 cumulative group
			// calls. Extra proof-node charges keep this bounded subset within it.
			if ( ++visits > MaximumStartClassVisits ) { return false; }
			switch ( node ) {
				case PcreByteGroup group:
					if ( !AddBranches( group.Body ) ) { return false; }
					break;
				case PcreByteNoncapturingGroup group:
					if ( !AddBranches( group.Body ) ) { return false; }
					break;
				case PcreByteAtomic atomic:
					pending.Push( atomic.Child );
					break;
				case PcreByteRepeat { Minimum: 1, Maximum: int.MaxValue, Child: PcreByteScalarSet repeatedSet }:
					if ( !ReferenceEquals( repeatedSet, utfCrLfLeadingRepeatSet ) ) {
						foreach ( var range in repeatedSet.Ranges.Span ) {
							cancellationToken.ThrowIfCancellationRequested();
							if ( range.End > 127 ) { return false; }
						}
					}
					pending.Push( repeatedSet );
					break;
				case PcreByteRepeat repeat when repeat.Minimum >= 1
					&& ( repeat.Minimum != repeat.Maximum || repeat.Minimum == 1 ):
					// Exact larger repeats can expose later native prefix tests.
					pending.Push( repeat.Child );
					break;
				case PcreByteScalarSet { Negated: false } set when set.Predicates.IsEmpty && !set.Ranges.IsEmpty:
					foreach ( var range in set.Ranges.Span ) {
						cancellationToken.ThrowIfCancellationRequested();
						if ( range.Start < 0 || range.End > 0x10FFFF
							|| range.Start <= '\r' && range.End >= '\r' ) { return false; }
						canStartAtLf |= range.Start <= '\n' && range.End >= '\n';
					}
					break;
				default: return false;
			}
		}
		// Do not spend additional VM work at LF if no initial class admits it.
		return canStartAtLf;

		bool AddBranches( PcreByteAlternatives alternatives ) {
			if ( alternatives.Branches.Count == 0 ) { return false; }
			foreach ( var branch in alternatives.Branches ) {
				cancellationToken.ThrowIfCancellationRequested();
				if ( branch.Count == 0 ) { return false; }
				// Finite optional atoms share the established bitmap/source guards.
				// Stars also require a selected PLUS or the existing first-star identity.
				var first = FindUtfCrLfLeadingNode( branch, ref visits,
					allowUnboundedOptionalRepeats: utfCrLfLeadingRepeatSet is not null
						|| utfCrLfLeadingStarAtom is not null ).Node;
				if ( first is null ) { return false; }
				pending.Push( first );
			}
			return true;
		}
	}

	private (bool Unconditional, PcreBytePrefixLiteral? Literal) FindByteCrLfPrefix( PcreByteAlternatives root ) {
		// Native byte prefix scanning passes through ordinary/atomic groups and
		// exact Any repeats, but only examines twelve positions. After unrestricted
		// positions a sole final literal explains every failed attempt. Longer
		// restrictive NOT/PROP/XCLASS/Any prefixes require that literal's actual
		// rejection at CR: a passing literal followed by VM failure must skip LF.
		var pending = new Stack<PcreByteNode>();
		var visits = 1;
		var prefixLength = 0;
		var restricted = false;
		var sparseBitmapPrefix = false;
		PcreByteLiteral? literal = null;
		if ( !AddSequence( root ) ) { return default; }
		while ( pending.TryPop( out var node ) ) {
			cancellationToken.ThrowIfCancellationRequested();
			if ( ++visits > MaximumStartClassVisits ) { return default; }
			switch ( node ) {
				case PcreByteGroup group:
					if ( !AddSequence( group.Body ) ) { return default; }
					break;
				case PcreByteNoncapturingGroup group:
					if ( !AddSequence( group.Body ) ) { return default; }
					break;
				case PcreByteAtomic atomic: pending.Push( atomic.Child ); break;
				case PcreByteAny any:
					if ( !AddWidth( 1, any.DotAll ) ) { return default; }
					break;
				case PcreByteClass { PrefixAny: true }:
					if ( !AddWidth( 1, false ) ) { return default; }
					break;
				case PcreByteRepeat { Child: PcreByteAny repeatedAny } repeat
					when repeat.Minimum > 0 && repeat.Minimum == repeat.Maximum:
					if ( !AddWidth( repeat.Minimum, repeatedAny.DotAll ) ) { return default; }
					break;
				case PcreByteRepeat { Child: PcreByteClass repeatedClass } repeat
					when repeat.Minimum > 0 && repeat.Minimum == repeat.Maximum
						&& ( repeatedClass.PrefixKind is PcreByteClassPrefix.Exact or PcreByteClassPrefix.AnyProperty
							|| repeat.Minimum > 1 && repeatedClass.PrefixKind == PcreByteClassPrefix.Bitmap
								&& ( IsBroadBitmap( repeatedClass.Set )
									|| prefixLength == 0 && repeatedClass.Set.Contains( (byte)'\r' )
										&& repeatedClass.Set.Contains( (byte)'\n' ) )
							|| repeat.Minimum == 1 && repeatedClass.PrefixAny ):
					// Native removes an XCLASS count1; larger exact XCLASS repeats
					// stop at CRRANGE, unlike NOT/type/ALLANY repeats.
					// Broad bitmap CRRANGE also continues; its count1/atoms do not.
					var sparseBitmap = repeatedClass.PrefixKind == PcreByteClassPrefix.Bitmap
						&& !IsBroadBitmap( repeatedClass.Set );
					if ( !AddWidth( repeat.Minimum, false ) ) { return default; }
					// Sparse selection is proven only for one complete repeated head.
					sparseBitmapPrefix |= sparseBitmap;
					break;
				case PcreByteRepeat repeat
					when repeat.Minimum > 0 && repeat.Minimum == repeat.Maximum
						&& repeat.Minimum < MaximumBytePrefixLength
						&& ( repeat.Child is PcreByteGroup or PcreByteNoncapturingGroup or PcreByteAtomic ):
					// Native copies fixed groups. Walk every copy; do not turn its
					// contained XCLASS into a directly repeated XCLASS+CRRANGE.
					if ( !AddCopies( repeat.Child, repeat.Minimum ) ) { return default; }
					break;
				case PcreByteLiteral value:
					if ( prefixLength == 0 || literal is not null ) { return default; }
					literal = value;
					break;
				default: return default;
			}
		}
		if ( literal is null ) { return default; }
		if ( restricted && prefixLength > 1 ) {
			return (false, new PcreBytePrefixLiteral( prefixLength, literal.Value, literal.Caseless, literal.CaselessRestricted ));
		}
		return (true, null);

		bool AddSequence( PcreByteAlternatives body ) {
			if ( body.Branches.Count != 1 || body.Branches[0].Count == 0 ) { return false; }
			var branch = body.Branches[0];
			if ( branch.Count > MaximumStartClassVisits - visits - pending.Count ) { return false; }
			for ( var index = branch.Count - 1; index >= 0; index-- ) { pending.Push( branch[index] ); }
			return true;
		}
		bool AddCopies( PcreByteNode node, int count ) {
			if ( count > MaximumStartClassVisits - visits - pending.Count ) { return false; }
			for ( var copy = 0; copy < count; copy++ ) { pending.Push( node ); }
			return true;
		}
		bool AddWidth( int width, bool unrestricted ) {
			if ( sparseBitmapPrefix || literal is not null || width >= MaximumBytePrefixLength - prefixLength ) { return false; }
			prefixLength += width;
			restricted |= !unrestricted;
			return true;
		}
		// Native treats effective byteFF membership as broad even for small sets.
		static bool IsBroadBitmap( PcreByteSet set ) =>
			set.Contains( (byte)'\r' ) && set.Contains( (byte)'\n' )
				&& ( set.Contains( 0xFF ) || BitOperations.PopCount( set.A ) + BitOperations.PopCount( set.B )
					+ BitOperations.PopCount( set.C ) + BitOperations.PopCount( set.D ) >= 6 );
	}

	private static bool CanMatchEmptyAtAnyOffset( PcreByteAlternatives alternatives ) {
		foreach ( var branch in alternatives.Branches ) {
			if ( CanMatchEmptyAtAnyOffset( branch ) ) { return true; }
		}
		return false;
	}

	private static bool CanMatchEmptyAtAnyOffset( IReadOnlyList<PcreByteNode> nodes ) {
		foreach ( var node in nodes ) {
			if ( !CanMatchEmptyAtAnyOffset( node ) ) { return false; }
		}
		return true;
	}

	private static bool CanMatchEmptyAtAnyOffset( PcreByteNode node ) => node switch {
		PcreByteSearchStart or PcreByteMatchStartReset or PcreBytePrune or PcreByteSkip or PcreByteNamedSkip or PcreByteCommit or PcreByteThen or PcreBytePathMark => true,
		// A participating capture may be empty. The VM still checks participation
		// and forbids nonempty consumption across the synthetic fragment boundary.
		PcreByteBackreference or PcreByteSubroutineCall => true,
		// A negative or empty literal assertion can accept without reading the
		// requested code unit, just like a nullable general assertion.
		PcreByteLiteralAssertion assertion => !assertion.IsPositive || assertion.Bytes.IsEmpty,
		PcreByteLookahead or PcreByteLookbehind => true,
		PcreByteGroup group => CanMatchEmptyAtAnyOffset( group.Body ),
		PcreByteNoncapturingGroup group => CanMatchEmptyAtAnyOffset( group.Body ),
		PcreByteCaptureConditional conditional => conditional.Body.Branches.Count == 1
			|| CanMatchEmptyAtAnyOffset( conditional.Body ),
		PcreByteRecursionConditional conditional => conditional.Body.Branches.Count == 1
			|| CanMatchEmptyAtAnyOffset( conditional.Body ),
		PcreByteAssertionConditional conditional => conditional.Body.Branches.Count == 1
			|| CanMatchEmptyAtAnyOffset( conditional.Body ),
		PcreByteStaticConditional conditional => !conditional.Value && conditional.Body.Branches.Count == 1
			|| CanMatchEmptyAtAnyOffset( conditional.Body.Branches[conditional.Value ? 0 : 1] ),
		PcreByteScriptRun run => CanMatchEmptyAtAnyOffset( run.Child ),
		PcreByteAtomic atomic => CanMatchEmptyAtAnyOffset( atomic.Child ),
		PcreByteRepeat repeat => repeat.Minimum == 0 || CanMatchEmptyAtAnyOffset( repeat.Child ),
		_ => false
	};

	internal static bool HasExplicitNewline( PcreByteAlternatives alternatives ) {
		foreach ( var branch in alternatives.Branches ) {
			foreach ( var node in branch ) {
				if ( HasExplicitNewline( node ) ) { return true; }
			}
		}
		return false;
	}

	private static bool HasExplicitNewline( PcreByteNode node ) => node switch {
		PcreByteLiteral literal => literal.Value is '\r' or '\n',
		PcreByteClass characterClass => characterClass.ExplicitNewline,
		PcreByteScalarSet scalarSet => scalarSet.ExplicitNewline,
		PcreByteScalarExpression expression => expression.ExplicitNewline,
		PcreByteLiteralAssertion assertion => assertion.Bytes.Span.IndexOf( (byte)'\r' ) >= 0
			|| assertion.Bytes.Span.IndexOf( (byte)'\n' ) >= 0,
		PcreByteLookahead assertion => HasExplicitNewline( assertion.Body ),
		PcreByteLookbehind assertion => HasExplicitNewline( assertion.Body ),
		PcreByteGroup group => HasExplicitNewline( group.Body ),
		PcreByteNoncapturingGroup group => HasExplicitNewline( group.Body ),
		PcreByteCaptureConditional conditional => HasExplicitNewline( conditional.Body ),
		PcreByteRecursionConditional conditional => HasExplicitNewline( conditional.Body ),
		PcreByteStaticConditional conditional => HasExplicitNewline( conditional.Body ),
		PcreByteAssertionConditional conditional => HasExplicitNewline( conditional.Assertion )
			|| HasExplicitNewline( conditional.Body ),
		PcreByteScriptRun run => HasExplicitNewline( run.Child ),
		PcreByteAtomic atomic => HasExplicitNewline( atomic.Child ),
		PcreByteRepeat repeat => HasExplicitNewline( repeat.Child ),
		_ => false
	};

	private ReadOnlyMemory<byte> FindRequiredLiteralSuffix( PcreByteAlternatives root ) {
		// A single scalar-class + followed only by literals must consume this suffix.
		// Restrict the shape so a bounded no-match shortcut can preserve VM limits.
		if ( !utf8 || hasCaselessComparisons || root.Branches.Count != 1 ) { return default; }
		var branch = root.Branches[0];
		if ( branch.Count is < 3 or > 9
			|| branch[0] is not PcreByteRepeat {
				Child: PcreByteScalarClass, Minimum: 1, Maximum: int.MaxValue, Greedy: true, Offset: -1
			} ) { return default; }
		var suffix = new byte[( branch.Count - 1 ) * 4];
		var length = 0;
		for ( var index = 1; index < branch.Count; index++ ) {
			if ( branch[index] is not PcreByteLiteral literal
				|| !Rune.TryCreate( literal.Value, out var scalar )
				|| !scalar.TryEncodeToUtf8( suffix.AsSpan( length ), out var width ) ) {
				return default;
			}
			length += width;
		}
		Array.Resize( ref suffix, length );
		return suffix;
	}

	private int Emit( PcreByteOpcode opcode, int first = 0, int second = 0, PcreByteSet set = default,
		ReadOnlyMemory<byte> bytes = default, ReadOnlyMemory<PcreByteScalarRange> ranges = default,
		ReadOnlyMemory<PcreByteScalarPredicate> predicates = default, UnicodeCategory? category = null,
		bool caseless = false, bool caselessRestricted = false, ReadOnlyMemory<int> captureNumbers = default,
		bool skipCrLfAfterRepeat = false, int propertyValue = 0, ReadOnlyMemory<PcreScalarSetTerm> terms = default ) {
		cancellationToken.ThrowIfCancellationRequested();
		if ( instructions.Count >= MaximumInstructions ) { throw RepeatExpansionLimit(); }
		var index = instructions.Count;
		instructions.Add( new( opcode, first, second, set, bytes, ranges, predicates, category, caseless, caselessRestricted,
			captureNumbers, skipCrLfAfterRepeat, propertyValue, terms ) );
		hasCaselessComparisons |= caseless;
		hasSurrogateLiterals |= utf8 && opcode == PcreByteOpcode.Literal && first is >= 0xD800 and <= 0xDFFF;
		return index;
	}

	private void Patch( int index, int first, int second = 0 ) {
		cancellationToken.ThrowIfCancellationRequested();
		instructions[index] = instructions[index] with { First = first, Second = second };
	}

	private void CompileAlternatives( PcreByteAlternatives alternatives, ReadOnlyMemory<int> reverseLengths = default, int reverseMinimum = -1 ) {
		var endJumps = new List<int>();
		var thenMark = -1;
		if ( hasThen && alternatives.Branches.Count > 1 ) {
			thenMark = AllocateMark();
			var priorTarget = thenTarget;
			compileWork.Push( () => thenTarget = priorTarget );
		}
		compileWork.Push( () => CompileBranch( alternatives, 0, endJumps, reverseLengths, reverseMinimum, thenMark ) );
	}

	private void CompileBranch( PcreByteAlternatives alternatives, int index, List<int> endJumps,
		ReadOnlyMemory<int> reverseLengths, int reverseMinimum, int thenMark ) {
		// Only actual alternative branches own a target. Repeat Splits and
		// conditional yes/no sequences keep their exterior lexical owner.
		if ( thenMark >= 0 ) {
			thenTarget = new( thenMark, index + 1 < alternatives.Branches.Count );
			// Each source branch has its own entry label after ordinary retries.
			Emit( PcreByteOpcode.ThenMark, thenMark );
		}
		var split = index + 1 < alternatives.Branches.Count ? Emit( PcreByteOpcode.Split ) : -1;
		var first = instructions.Count;
		var ranged = !reverseLengths.IsEmpty && reverseMinimum >= 0 && reverseLengths.Span[index] > reverseMinimum;
		compileWork.Push( () => {
			if ( ranged ) { Emit( PcreByteOpcode.ReverseEnd ); }
			if ( split >= 0 ) {
				endJumps.Add( Emit( PcreByteOpcode.Jump ) );
				Patch( split, first, instructions.Count );
			}
			if ( index + 1 < alternatives.Branches.Count ) {
				CompileBranch( alternatives, index + 1, endJumps, reverseLengths, reverseMinimum, thenMark );
			} else {
				foreach ( var jump in endJumps ) { Patch( jump, instructions.Count ); }
			}
		} );
		// Split saves the original endpoint; each branch rewinds independently.
		if ( !reverseLengths.IsEmpty && reverseLengths.Span[index] > 0 ) {
			Emit( ranged ? PcreByteOpcode.ReverseRange : PcreByteOpcode.Reverse, reverseLengths.Span[index],
				ranged ? reverseMinimum : 0 );
		}
		CompileSequence( alternatives.Branches[index], 0 );
	}

	private void CompileSequence( IReadOnlyList<PcreByteNode> nodes, int index ) {
		if ( index >= nodes.Count ) { return; }
		compileWork.Push( () => CompileSequence( nodes, index + 1 ) );
		ScheduleNode( nodes[index] );
	}

	private void ScheduleNode( PcreByteNode node ) => compileWork.Push( () => CompileNode( node ) );

	private bool TakeUtfCrLfLeadingStarSkip( PcreByteNode node ) {
		if ( !skipUtfCrLfLeadingStar || !ReferenceEquals( node, utfCrLfLeadingStarAtom ) ) { return false; }
		// AST identity is shared by copied groups; only its first instruction owns recovery.
		skipUtfCrLfLeadingStar = false;
		return true;
	}

	private void CompileNode( PcreByteNode node ) {
		cancellationToken.ThrowIfCancellationRequested();
		if ( ++compileVisits > MaximumInstructions ) { throw RepeatExpansionLimit(); }
		switch ( node ) {
			case PcreBytePathMark mark:
				CompilePathMark( mark );
				break;
			case PcreByteThen then:
				CompileNamedCut( PcreByteOpcode.Then, then.Name, thenTarget?.Mark ?? -1, thenTarget?.HasNext == true ? 1 : 0 );
				break;
			case PcreByteCommit commit:
				CompileNamedCut( PcreByteOpcode.Commit, commit.Name );
				hasCommit = true;
				break;
			case PcreByteSkip:
				Emit( PcreByteOpcode.Skip );
				break;
			case PcreByteNamedSkip skip:
				Emit( PcreByteOpcode.SkipNamed, bytes: VisibleControlName( skip.Name ) );
				break;
			case PcreBytePrune prune:
				CompileNamedCut( PcreByteOpcode.Prune, prune.Name );
				break;
			case PcreByteAccept accept:
				// Native named immediate verbs expand to a real MARK. Keeping the
				// expansion here places it inside any direct ACCEPT quantifier.
				if ( !accept.Name.IsEmpty ) { CompilePathMark( new( accept.Name ) ); }
				CompileAccept();
				break;
			case PcreByteFailure failure:
				if ( !failure.Name.IsEmpty ) { CompilePathMark( new( failure.Name ) ); }
				Emit( PcreByteOpcode.Fail );
				break;
			case PcreByteLiteral literal:
				Emit( PcreByteOpcode.Literal, literal.Value, caseless: literal.Caseless, caselessRestricted: literal.CaselessRestricted,
					skipCrLfAfterRepeat: TakeUtfCrLfLeadingStarSkip( literal ) );
				break;
			case PcreByteAny any:
				Emit( PcreByteOpcode.Any, any.DotAll ? 1 : 0 );
				break;
			case PcreByteGrapheme:
				Emit( PcreByteOpcode.Grapheme );
				break;
			case PcreByteNewlineSequence:
				// Synthetic CR/LF literals must not mark the source pattern as
				// explicitly mentioning a newline for the candidate-search policy.
				ScheduleNode( LowerNewlineSequence() );
				break;
			case PcreByteScalarClass scalarClass:
				Emit( PcreByteOpcode.ScalarClass, (int)scalarClass.Kind, scalarClass.Negated ? 1 : 0,
					category: scalarClass.Category, caseless: scalarClass.Caseless, caselessRestricted: scalarClass.CaselessRestricted,
					skipCrLfAfterRepeat: TakeUtfCrLfLeadingStarSkip( scalarClass ), propertyValue: scalarClass.PropertyValue );
				break;
			case PcreByteScalarSet { Negated: false, Source: PcreByteScalarSetSource.Literal,
				SourceLiteral: >= 0xD800 and <= 0xDFFF } surrogateSet when utf8:
				Emit( PcreByteOpcode.Literal, surrogateSet.SourceLiteral, caseless: surrogateSet.Caseless,
					caselessRestricted: surrogateSet.CaselessRestricted,
					skipCrLfAfterRepeat: TakeUtfCrLfLeadingStarSkip( surrogateSet )
						|| skipUtfCrLfLeadingRepeat && ReferenceEquals( surrogateSet, utfCrLfLeadingRepeatSet ) );
				break;
			case PcreByteScalarSet scalarSet:
				Emit( PcreByteOpcode.ScalarSet, second: scalarSet.Negated ? 1 : 0,
					ranges: scalarSet.Ranges, predicates: scalarSet.Predicates, caseless: scalarSet.Caseless,
					caselessRestricted: scalarSet.CaselessRestricted,
					skipCrLfAfterRepeat: TakeUtfCrLfLeadingStarSkip( scalarSet )
						|| skipUtfCrLfLeadingRepeat && ReferenceEquals( scalarSet, utfCrLfLeadingRepeatSet ) );
				break;
			case PcreByteScalarExpression expression:
				if ( expression.Terms.Length > MaximumInstructions - compileVisits ) { throw PcreByteParser.ClassTermLimit( expression.OpeningOffset ); }
				compileVisits += expression.Terms.Length;
				if ( utf8 ) {
					scalarExpressionStackDepth = Math.Max( scalarExpressionStackDepth, expression.StackDepth );
					Emit( PcreByteOpcode.ScalarExpression, terms: expression.Terms, caseless: expression.Caseless );
				} else { Emit( PcreByteOpcode.Class, set: expression.ByteProjection, caseless: expression.Caseless ); }
				break;
			case PcreByteClass characterClass:
				Emit( PcreByteOpcode.Class, set: characterClass.Set, caseless: characterClass.Caseless, caselessRestricted: characterClass.CaselessRestricted );
				break;
			case PcreByteBackreference reference:
				var referenceInstruction = Emit( PcreByteOpcode.Backreference, reference.Number, reference.UnsetMatchesEmpty ? 1 : 0, caseless: reference.Caseless,
					caselessRestricted: reference.CaselessRestricted, captureNumbers: reference.DuplicateNumbers );
				instructions[referenceInstruction] = instructions[referenceInstruction] with { SuppressUnsetPartial = reference.SuppressUnsetPartial };
				break;
			case PcreByteSubroutineCall call:
				calls.Add( (Emit( PcreByteOpcode.Call, captureNumbers: call.ReturnedCaptures ), call.Number) );
				break;
			case PcreByteWordBoundary boundary:
				Emit( PcreByteOpcode.WordBoundary, boundary.IsBoundary ? 1 : 0,
					boundary.UnicodeWord ? 1 : 0 );
				break;
			case PcreByteLiteralAssertion assertion:
				if ( partialExecution ) {
					var nodes = new List<PcreByteNode>();
					for ( var offset = 0; offset < assertion.Bytes.Length; ) {
						cancellationToken.ThrowIfCancellationRequested();
						if ( nodes.Count == MaximumInstructions ) { throw RepeatExpansionLimit(); }
						var value = (int)assertion.Bytes.Span[offset]; var width = 1;
						if ( utf8 ) { PcreUtf8.TryRead( assertion.Bytes.Span, offset, out value, out width ); }
						nodes.Add( new PcreByteLiteral( value ) { Caseless = assertion.Caseless, CaselessRestricted = assertion.CaselessRestricted } );
						offset += width;
					}
					CompileAssertion( new( [nodes] ), assertion.IsPositive, assertion.IsBehind ? new[] { nodes.Count } : default );
					break;
				}
				Emit( PcreByteOpcode.AssertLiteral, assertion.IsPositive ? 1 : 0,
					assertion.IsBehind ? 1 : 0, bytes: assertion.Bytes, caseless: assertion.Caseless, caselessRestricted: assertion.CaselessRestricted );
				break;
			case PcreByteLookahead assertion:
				CompileAssertion( assertion.Body, assertion.IsPositive, nonAtomic: assertion.NonAtomic );
				break;
			case PcreByteLookbehind assertion:
				CompileAssertion( assertion.Body, assertion.IsPositive, assertion.BranchLengths, assertion.Minimum, assertion.NonAtomic );
				break;
			case PcreByteAnchor anchor:
				Emit( anchor.IsDisabled ? PcreByteOpcode.Fail
					: anchor.IsStart ? PcreByteOpcode.Start : PcreByteOpcode.End, anchor.IsLineBoundary ? 1 : 0 );
				break;
			case PcreByteSearchStart:
				Emit( PcreByteOpcode.SearchStart );
				break;
			case PcreByteMatchStartReset:
				Emit( PcreByteOpcode.CaptureStart, 0 );
				break;
			case PcreByteLineAnchor lineAnchor:
				Emit( lineAnchor.IsStart ? PcreByteOpcode.StartLine : PcreByteOpcode.EndLine,
					lineAnchor.IsStart && lineAnchor.AllowSubjectEnd ? 1 : 0,
					lineAnchor.SuppressSubjectBoundary ? 1 : 0 );
				break;
			case PcreByteEndBeforeFinalLf end:
				Emit( end.IsDisabled ? PcreByteOpcode.Fail : PcreByteOpcode.EndBeforeFinalLf,
					end.FragmentEnd ? 1 : 0, end.IsLineBoundary ? 1 : 0 );
				break;
			case PcreByteGroup group:
				Emit( PcreByteOpcode.CaptureStart, group.Number );
				openCaptures.Add( group.Number );
				compileWork.Push( () => {
					Emit( PcreByteOpcode.CaptureEnd, group.Number );
					openCaptures.RemoveAt( openCaptures.Count - 1 );
				} );
				CompileAlternatives( group.Body );
				break;
			case PcreByteNoncapturingGroup noncapturing:
				CompileAlternatives( noncapturing.Body );
				break;
			case PcreByteCaptureConditional conditional:
				CompileConditional( conditional.Body, PcreByteOpcode.CaptureTest, conditional.CaptureNumbers );
				break;
			case PcreByteRecursionConditional conditional:
				CompileConditional( conditional.Body, PcreByteOpcode.RecursionTest, conditional.GroupNumbers );
				break;
			case PcreByteAssertionConditional conditional:
				CompileAssertionConditional( conditional );
				break;
			case PcreByteStaticConditional conditional:
				CompileStaticConditional( conditional );
				break;
			case PcreByteScriptRun run:
				if ( markCount >= MaximumMarks ) {
					throw new PcreByteParseException( new( PcreByteDiagnosticCode.PatternRepeatLimitExceeded, run.OpeningOffset, "compiled script-run state limit exceeded" ) );
				}
				var runMark = AllocateMark();
				Emit( PcreByteOpcode.Mark, runMark );
				compileWork.Push( () => Emit( PcreByteOpcode.ScriptRunCheck, runMark ) );
				ScheduleNode( run.Child );
				break;
			case PcreByteAtomic atomic:
				Emit( PcreByteOpcode.AtomicEnter );
				compileWork.Push( () => Emit( PcreByteOpcode.AtomicExit ) );
				ScheduleNode( atomic.Child );
				break;
			case PcreByteRepeat repeat:
				if ( ReferenceEquals( repeat, pruneLiteralCacheRepeat ) ) {
					Emit( PcreByteOpcode.PruneRepeatStart );
					compileWork.Push( () => Emit( PcreByteOpcode.PruneRepeatEnd ) );
				}
				CompileRepeat( repeat );
				break;
			default:
				throw new InvalidOperationException( "Parser produced an unknown PCRE byte node." );
		}
	}

	private void CompilePathMark( PcreBytePathMark mark ) {
		if ( pathMarkSlot < 0 ) { pathMarkSlot = AllocateMark(); }
		// Native get_mark exposes a NUL-terminated view, even when the raw
		// name contains more bytes. Both slices retain the owned source snapshot.
		Emit( PcreByteOpcode.PathMark, pathMarkSlot, bytes: VisibleControlName( mark.Name ) );
	}

	private void CompileNamedCut( PcreByteOpcode opcode, ReadOnlyMemory<byte> name, int first = 0, int second = 0 ) {
		var labelSlot = 0;
		if ( !name.IsEmpty ) {
			if ( pathMarkSlot < 0 ) { pathMarkSlot = AllocateMark(); }
			labelSlot = pathMarkSlot + 1; // Zero means unnamed, including an empty colon argument.
		}
		// Labels belong to the cut itself, never to searchable MARK history.
		Emit( opcode, first, second, bytes: VisibleControlName( name ), propertyValue: labelSlot );
	}

	private static ReadOnlyMemory<byte> VisibleControlName( ReadOnlyMemory<byte> name ) {
		var terminator = name.Span.IndexOf( (byte)0 );
		return terminator >= 0 ? name.Slice( 0, terminator ) : name;
	}

	private bool HasUnfilteredFirstLineSkipEntry( PcreByteAlternatives root ) {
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
				if ( ++visits > MaximumStartClassVisits ) { return false; }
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
					case PcreByteRepeat { Maximum: 0 }: break;
					case PcreByteRepeat { Minimum: 0, Child: PcreByteLiteral }: break;
					case PcreBytePathMark or PcreByteBackreference or PcreByteSubroutineCall or PcreByteAccept:
						return true; // Native study/prefix scanning stops before any character.
					case PcreByteAny when utf8:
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
							if ( ++visits > MaximumStartClassVisits ) { return false; }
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
				if ( depth > 4 || nodes.Count > MaximumStartClassVisits - visits - pending.Count ) { return false; }
				for ( var index = nodes.Count - 1; index >= 0; index-- ) { pending.Push( (nodes[index], depth) ); }
				return true;
			}
		}
	}

	private PcreByteSet? FindCommitStartBytes( PcreByteAlternatives root ) {
		// Native may scan the first encoded code unit before entering COMMIT.
		// This proof deliberately stops before alternatives, classes and nullable
		// repeats. It neither searches a whole scalar nor generalizes issue102.
		var pending = new Stack<(PcreByteNode Node, int Depth)>();
		var visits = 0;
		var needsEntryFilter = false;
		if ( !AddSequence( root, 0 ) ) { return null; }
		Span<byte> encoded = stackalloc byte[4];
		while ( pending.TryPop( out var item ) ) {
			cancellationToken.ThrowIfCancellationRequested();
			if ( ++visits > MaximumStartClassVisits ) { return null; }
			switch ( item.Node ) {
				case PcreByteCommit: needsEntryFilter = true; break;
				case PcreByteMatchStartReset or PcreByteThen or PcreBytePathMark
					or PcreByteSkip or PcreByteNamedSkip or PcreBytePrune: break;
				case PcreByteGroup group:
					if ( !AddSequence( group.Body, item.Depth + 1 ) ) { return null; }
					break;
				case PcreByteNoncapturingGroup group:
					if ( !AddSequence( group.Body, item.Depth + 1 ) ) { return null; }
					break;
				case PcreByteAtomic atomic:
					pending.Push( (atomic.Child, item.Depth) ); break;
				case PcreByteRepeat { Minimum: > 0, Child: PcreByteLiteral literal }:
					pending.Push( (literal, item.Depth) ); break;
				case PcreByteLookahead { IsPositive: true, NonAtomic: false } assertion:
					if ( !AddSequence( assertion.Body, item.Depth + 1 ) ) { return null; }
					break;
				case PcreByteLookbehind { IsPositive: true, NonAtomic: false }:
					// Native first-unit study skips the assertion body. In a COMMIT
					// program it must not cut at candidates before the outer literal.
					needsEntryFilter = true; break;
				case PcreByteLiteralAssertion { IsPositive: true, IsBehind: false } assertion:
					if ( assertion.Bytes.IsEmpty ) { break; }
					return needsEntryFilter ? FirstBytes( assertion.Bytes.Span[0], assertion.Caseless, assertion.CaselessRestricted ) : null;
				case PcreByteLiteral literal:
					if ( !needsEntryFilter ) { return null; }
					var first = (byte)literal.Value;
					if ( utf8 ) { PcreUtf8.EncodeCodePoint( literal.Value, encoded ); first = encoded[0]; }
					return FirstBytes( first, literal.Caseless, literal.CaselessRestricted );
				default: return null;
			}
		}
		return null;

		bool AddSequence( PcreByteAlternatives body, int depth ) {
			cancellationToken.ThrowIfCancellationRequested();
			if ( depth > 4 || body.Branches.Count != 1
				|| body.Branches[0].Count > MaximumStartClassVisits - visits - pending.Count ) { return false; }
			var branch = body.Branches[0];
			for ( var index = branch.Count - 1; index >= 0; index-- ) {
				cancellationToken.ThrowIfCancellationRequested();
				pending.Push( (branch[index], depth) );
			}
			return true;
		}

		PcreByteSet? FirstBytes( byte first, bool caseless, bool restricted ) {
			cancellationToken.ThrowIfCancellationRequested();
			if ( caseless && ( utf8 || ucp ) ) {
				if ( turkishCasing && !restricted && first is (byte)'I' or (byte)'i' ) { return null; }
				// Native complex Unicode casesets do not produce this first-byte
				// optimization. Restrict proof to simple ASCII pairs (r excludes
				// the Kelvin sign and long-s crossings for K/S).
				if ( first >= 128 || !restricted && first is (byte)'K' or (byte)'k' or (byte)'S' or (byte)'s' ) { return null; }
			}
			var bytes = PcreByteSet.Singleton( first );
			return caseless ? bytes.AsciiCaseClosure() : bytes;
		}
	}

	private void CompileAccept() {
		var count = openCaptures.Count - assertionCaptureStart;
		// Synthetic closes have bounded compilation cost even though one opcode
		// carries their immutable operands. Callee JIT semantics skip the closes.
		if ( count > MaximumInstructions - compileVisits ) { throw RepeatExpansionLimit(); }
		compileVisits += count;
		var captures = new int[count];
		for ( var index = 0; index < count; index++ ) {
			cancellationToken.ThrowIfCancellationRequested();
			captures[index] = openCaptures[openCaptures.Count - index - 1];
		}
		var instruction = Emit( PcreByteOpcode.EarlyAccept, first: -1, captureNumbers: captures );
		assertionAccepts?.Add( instruction );
		hasEarlyAccept = true;
	}

	private void FinishAssertionAccepts( int exit, List<int>? priorAccepts, int priorCaptureStart ) {
		foreach ( var instruction in assertionAccepts! ) { Patch( instruction, exit ); }
		assertionAccepts = priorAccepts;
		assertionCaptureStart = priorCaptureStart;
	}

	private void CompileConditional( PcreByteAlternatives body, PcreByteOpcode opcode, ReadOnlyMemory<int> targets ) {
		// A condition chooses once. Only alternatives inside its selected body
		// may save paths; never offer the other conditional branch as a retry.
		var test = Emit( opcode, captureNumbers: targets );
		var yes = instructions.Count;
		compileWork.Push( () => {
			var endJump = Emit( PcreByteOpcode.Jump );
			var no = instructions.Count;
			compileWork.Push( () => {
				Patch( test, yes, no );
				Patch( endJump, instructions.Count );
			} );
			if ( body.Branches.Count > 1 ) { CompileSequence( body.Branches[1], 0 ); }
		} );
		CompileSequence( body.Branches[0], 0 );
	}

	private void CompileStaticConditional( PcreByteStaticConditional conditional ) {
		var choice = Emit( PcreByteOpcode.Jump );
		var yes = instructions.Count;
		compileWork.Push( () => {
			var endJump = Emit( PcreByteOpcode.Jump );
			var no = instructions.Count;
			compileWork.Push( () => {
				Patch( choice, conditional.Value ? yes : no );
				Patch( endJump, instructions.Count );
			} );
			if ( conditional.Body.Branches.Count > 1 ) { CompileSequence( conditional.Body.Branches[1], 0 ); }
		} );
		// Unreachable declarations still resolve and compile within shared budgets.
		CompileSequence( conditional.Body.Branches[0], 0 );
	}

	private void CompileAssertionConditional( PcreByteAssertionConditional conditional ) {
		var (body, positive, lengths, minimum) = conditional.Assertion switch {
			PcreByteLookahead assertion => (assertion.Body, assertion.IsPositive, ReadOnlyMemory<int>.Empty, -1),
			PcreByteLookbehind assertion => (assertion.Body, assertion.IsPositive, assertion.BranchLengths, assertion.Minimum),
			_ => throw new InvalidOperationException( "A condition requires a general atomic assertion." )
		};
		var flags = ( positive ? 1 : 0 ) | ( minimum >= 0 ? 2 : 0 ) | 8 | ( IsolatesPathMarkHistory( body ) ? 16 : 0 );
		var enter = Emit( PcreByteOpcode.AssertionEnter, second: flags );
		var priorAccepts = assertionAccepts;
		var priorCaptureStart = assertionCaptureStart;
		var priorThenTarget = thenTarget;
		thenTarget = null;
		assertionAccepts = new();
		assertionCaptureStart = openCaptures.Count;
		compileWork.Push( () => {
			var exit = Emit( PcreByteOpcode.AssertionExit, second: 8 );
			FinishAssertionAccepts( exit, priorAccepts, priorCaptureStart );
			thenTarget = priorThenTarget;
			var yes = instructions.Count;
			compileWork.Push( () => {
				var endJump = Emit( PcreByteOpcode.Jump );
				var no = instructions.Count;
				compileWork.Push( () => {
					// Body exhaustion restores the guard; body match commits either
					// polarity's captures. Neither outcome saves its sibling branch.
					Patch( enter, positive ? no : yes, flags );
					Patch( exit, positive ? yes : no, 8 );
					Patch( endJump, instructions.Count );
				} );
				if ( conditional.Body.Branches.Count > 1 ) { CompileSequence( conditional.Body.Branches[1], 0 ); }
			} );
			CompileSequence( conditional.Body.Branches[0], 0 );
		} );
		CompileAlternatives( body, lengths, minimum );
	}

	private PcreByteAtomic LowerNewlineSequence() {
		var branches = new List<IReadOnlyList<PcreByteNode>> {
			new PcreByteNode[] { new PcreByteLiteral( '\r' ), new PcreByteLiteral( '\n' ) }
		};
		if ( bsrAnyCrLf ) {
			branches.Add( new PcreByteNode[] { new PcreByteLiteral( '\r' ) } );
			branches.Add( new PcreByteNode[] { new PcreByteLiteral( '\n' ) } );
		} else {
			PcreByteNode single = utf8 ? new PcreByteScalarClass( PcreByteScalarClassKind.VerticalSpace, false )
				: new PcreByteClass( PcreByteSet.VerticalSpace );
			branches.Add( new[] { single } );
		}
		return new PcreByteAtomic( new PcreByteNoncapturingGroup( new PcreByteAlternatives( branches ) ) );
	}

	private void CompileAssertion( PcreByteAlternatives body, bool positive,
		ReadOnlyMemory<int> reverseLengths = default, int reverseMinimum = -1, bool nonAtomic = false ) {
		var flags = ( positive ? 1 : 0 ) | ( reverseMinimum >= 0 ? 2 : 0 ) | ( nonAtomic ? 4 : 0 )
			| ( !nonAtomic && IsolatesPathMarkHistory( body ) ? 16 : 0 );
		var enter = Emit( PcreByteOpcode.AssertionEnter, second: flags );
		var priorAccepts = assertionAccepts;
		var priorCaptureStart = assertionCaptureStart;
		var priorThenTarget = thenTarget;
		thenTarget = null;
		assertionAccepts = new();
		assertionCaptureStart = openCaptures.Count;
		compileWork.Push( () => {
			var exit = Emit( PcreByteOpcode.AssertionExit,
				second: ( nonAtomic ? 4 : 0 ) | ( nonAtomic && !reverseLengths.IsEmpty ? 32 : 0 ) );
			FinishAssertionAccepts( exit, priorAccepts, priorCaptureStart );
			thenTarget = priorThenTarget;
			Patch( enter, instructions.Count, flags );
		} );
		CompileAlternatives( body, reverseLengths, reverseMinimum );
	}

	private bool IsolatesPathMarkHistory( PcreByteAlternatives body ) =>
		hasNamedSkip && HasLexicalControl( body, localQuitOnly: false );

	private bool HasLexicalControl( PcreByteAlternatives body, bool localQuitOnly ) {
		// Native atomic assertions isolate lexical label writes/THEN;
		// accepted calls save their entry label for lexical local-quit verbs.
		// Include erased/DEFINE bodies and nested assertions, but not called bodies.
		var pending = new Stack<PcreByteNode>();
		var visited = new HashSet<PcreByteNode>( ReferenceEqualityComparer.Instance );
		AddBody( body );
		while ( pending.TryPop( out var node ) ) {
			cancellationToken.ThrowIfCancellationRequested();
			if ( !visited.Add( node ) ) { continue; }
			if ( visited.Count > MaximumInstructions ) { throw RepeatExpansionLimit(); }
			switch ( node ) {
				case PcreByteThen: return true;
				case PcreBytePathMark when !localQuitOnly: return true;
				case PcreBytePrune prune when localQuitOnly || !prune.Name.IsEmpty: return true;
				case PcreByteCommit commit when localQuitOnly || !commit.Name.IsEmpty: return true;
				case PcreByteSkip or PcreByteNamedSkip when localQuitOnly: return true;
				case PcreByteAccept accept when !localQuitOnly && !accept.Name.IsEmpty: return true;
				case PcreByteFailure failure when !localQuitOnly && !failure.Name.IsEmpty: return true;
				case PcreByteGroup group: AddBody( group.Body ); break;
				case PcreByteNoncapturingGroup group: AddBody( group.Body ); break;
				case PcreByteLookahead assertion: AddBody( assertion.Body ); break;
				case PcreByteLookbehind assertion: AddBody( assertion.Body ); break;
				case PcreByteCaptureConditional conditional: AddBody( conditional.Body ); break;
				case PcreByteRecursionConditional conditional: AddBody( conditional.Body ); break;
				case PcreByteStaticConditional conditional: AddBody( conditional.Body ); break;
				case PcreByteAssertionConditional conditional:
					AddBody( conditional.Body ); pending.Push( conditional.Assertion ); break;
				case PcreByteAtomic atomic: pending.Push( atomic.Child ); break;
				case PcreByteScriptRun run: pending.Push( run.Child ); break;
				case PcreByteRepeat repeat: pending.Push( repeat.Child ); break;
			}
		}
		return false;

		void AddBody( PcreByteAlternatives alternatives ) {
			foreach ( var branch in alternatives.Branches ) {
				cancellationToken.ThrowIfCancellationRequested();
				if ( branch.Count > MaximumInstructions - visited.Count - pending.Count ) { throw RepeatExpansionLimit(); }
				foreach ( var node in branch ) { pending.Push( node ); }
			}
		}
	}

	private void CompileRepeat( PcreByteRepeat repeat ) {
		if ( partialExecution && repeat is { Minimum: 0, Child: PcreByteBackreference reference } ) {
			// Native optional reference repeats skip an unset capture without an EOF check.
			repeat = repeat with { Child = reference with { SuppressUnsetPartial = true } };
		}
		if ( repeat.Offset >= 0 ) {
			var previousOffset = countedOffset;
			if ( countedOffset < 0 ) { countedOffset = repeat.Offset; }
			lastCountedOffset = countedOffset;
			compileWork.Push( () => countedOffset = previousOffset );
			if ( repeat.Child is PcreByteStaticConditional { Value: false, Body.Branches.Count: 1 } ) {
				CompileIgnoredStaticRepeat( repeat );
			} else if ( utf8 && repeat.Minimum == 0 && repeat.Maximum > 1
				&& repeat.Maximum <= ( MaximumStartClassVisits - 1 ) / 2 && repeat.Greedy
				&& repeat.Child is PcreByteLookahead { IsPositive: false, NonAtomic: false } ) {
				CompileGreedyNegativeOptions( repeat );
			} else { CompileCountedRepeat( repeat, 0 ); }
			return;
		}
		if ( repeat.Child is PcreByteStaticConditional { Value: false, Body.Branches.Count: 1 } ) {
			CompileIgnoredStaticRepeat( repeat );
			return;
		}
		if ( repeat.Maximum == 1 ) {
			var split = Emit( PcreByteOpcode.Split );
			var body = instructions.Count;
			compileWork.Push( () => {
				var end = instructions.Count;
				Patch( split, repeat.Greedy ? body : end, repeat.Greedy ? end : body );
				MarkOptionalNewlinePartial( repeat, body, end, end );
				if ( ReferenceEquals( repeat, terminalOptionalLiteral ) ) {
					instructions[body] = instructions[body] with { CommitOptional = true };
				}
			} );
			ScheduleNode( repeat.Child );
			return;
		}
		if ( repeat.Minimum == 1 ) {
			var initialMark = AllocateMark();
			Emit( PcreByteOpcode.Mark, initialMark );
			compileWork.Push( () => CompileUnboundedRepeat( repeat, Emit( PcreByteOpcode.Progress, initialMark ) ) );
			ScheduleNode( repeat.Child );
		} else {
			CompileUnboundedRepeat( repeat );
		}
	}

	private void CompileGreedyNegativeOptions( PcreByteRepeat repeat ) {
		// Negative guards restore all body state on either outcome. Every count
		// reaches the tail at the same position/state, so retain maximum or zero
		// as exits while still emitting/evaluating every original assertion copy.
		var split = Emit( PcreByteOpcode.Split );
		var body = instructions.Count;
		compileWork.Push( () => Patch( split, body, instructions.Count ) );
		CompileCountedRepeat( repeat with { Minimum = repeat.Maximum }, 0 );
	}

	private void CompileIgnoredStaticRepeat( PcreByteRepeat repeat ) {
		// Native ignores execution but still budgets its original repeat. Retain
		// the AST for width analysis and charge logical visits without expansion.
		var count = repeat.Maximum == int.MaxValue ? repeat.Minimum + 1 : repeat.Maximum;
		var charge = Math.Max( count - 1, 0 );
		if ( charge > MaximumInstructions - compileVisits ) { throw RepeatExpansionLimit(); }
		compileVisits += charge;
		ScheduleNode( repeat.Child );
	}

	private void CompileUnboundedRepeat( PcreByteRepeat repeat, int initialProgress = -1, int mark = -1 ) {
		var loop = Emit( PcreByteOpcode.Split );
		var bodyStart = instructions.Count;
		if ( mark < 0 ) { mark = AllocateMark(); }
		Emit( PcreByteOpcode.Mark, mark );
		compileWork.Push( () => {
			if ( repeat.Greedy && PcrePartialAdmission.IsAllAnyAtom( repeat.Child, utf8, cancellationToken: cancellationToken ) ) {
				instructions[bodyStart + 1] = instructions[bodyStart + 1] with { SuppressEmptyPartial = true };
			}
			var loopProgress = Emit( PcreByteOpcode.Progress, mark );
			Emit( PcreByteOpcode.Jump, loop );
			var endPosition = instructions.Count;
			MarkOptionalNewlinePartial( repeat, bodyStart + 1, loopProgress, endPosition );
			Patch( loopProgress, mark, endPosition );
			if ( initialProgress >= 0 ) { Patch( initialProgress, instructions[initialProgress].First, endPosition ); }
			Patch( loop,
				repeat.Greedy ? bodyStart : endPosition,
				repeat.Greedy ? endPosition : bodyStart
			);
		} );
		ScheduleNode( repeat.Child );
	}

	private void CompileCountedRepeat( PcreByteRepeat repeat, int index ) {
		if ( index < repeat.Minimum ) {
			if ( index == repeat.Minimum - 1 && repeat.Maximum == int.MaxValue
				&& ( repeat.Child is PcreByteGroup or PcreByteNoncapturingGroup
					or PcreByteCaptureConditional or PcreByteRecursionConditional or PcreByteStaticConditional or PcreByteAssertionConditional
					or PcreByteAtomic { Child: PcreByteNoncapturingGroup }
					|| repeat.Child is PcreByteSubroutineCall && repeat.Minimum == 1 ) ) {
				// Native puts the repeating ket on the final required group copy,
				// or around a call only when its minimum is one.
				// Stop there when it is empty, retaining earlier required copies.
				var initialMark = AllocateMark();
				Emit( PcreByteOpcode.Mark, initialMark );
				// The loop can reuse this journaled mark after the initial check.
				compileWork.Push( () => CompileUnboundedRepeat( repeat, Emit( PcreByteOpcode.Progress, initialMark ), initialMark ) );
				ScheduleNode( repeat.Child );
				return;
			}
			compileWork.Push( () => CompileCountedRepeat( repeat, index + 1 ) );
			ScheduleNode( repeat.Child );
			return;
		}
		if ( repeat.Maximum == repeat.Minimum ) { return; }
		if ( repeat.Maximum == int.MaxValue ) {
			CompileUnboundedRepeat( repeat );
			return;
		}
		var options = new List<(int Split, int Body)>();
		CompileCountedOptions( repeat, index, options );
	}

	private void CompileCountedOptions( PcreByteRepeat repeat, int index, List<(int Split, int Body)> options ) {
		if ( index < repeat.Maximum ) {
			var split = Emit( PcreByteOpcode.Split );
			var body = instructions.Count;
			compileWork.Push( () => {
				if ( ReferenceEquals( repeat, terminalOptionalLiteral ) ) {
					instructions[body] = instructions[body] with { CommitOptional = true };
				}
				options.Add( (split, body) );
				CompileCountedOptions( repeat, index + 1, options );
			} );
			ScheduleNode( repeat.Child );
			return;
		}
		var exit = instructions.Count;
		if ( options.Count > 0 ) { MarkOptionalNewlinePartial( repeat, options[0].Body, exit, exit ); }
		foreach ( var (split, body) in options ) {
			Patch( split, repeat.Greedy ? body : exit, repeat.Greedy ? exit : body );
		}
	}

	private void MarkOptionalNewlinePartial( PcreByteRepeat repeat, int start, int end, int exit ) {
		if ( !repeat.Greedy || repeat.Child is not PcreByteNewlineSequence ) { return; }
		// The pinned interpreter's optional greedy ANYNL iterator exits after
		// consuming a final CR. Required copies and lazy growth still check EOF.
		for ( var index = start; index < end; index++ ) {
			cancellationToken.ThrowIfCancellationRequested();
			if ( instructions[index] is { Opcode: PcreByteOpcode.Literal, First: '\n' } instruction ) {
				instructions[index] = instruction with { SuppressCrPartial = true };
			} else if ( instructions[index].Opcode == PcreByteOpcode.AtomicExit ) {
				instructions[index] = instructions[index] with { PartialCrRepeatExit = exit };
			}
		}
	}

	private int AllocateMark() {
		if ( markCount >= MaximumMarks ) { throw RepeatExpansionLimit(); }
		return markCount++;
	}

	private PcreByteParseException RepeatExpansionLimit() => new( new(
		PcreByteDiagnosticCode.PatternRepeatLimitExceeded,
		countedOffset >= 0 ? countedOffset : Math.Max( 0, lastCountedOffset ),
		"compiled repeat expansion limit exceeded"
	) );
}
