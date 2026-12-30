using System.Text;
using Icod.CommandFramework.RegularExpressions;
using Icod.Expressions.Internal.Gnu;

namespace Icod.Expressions.Internal.Matching;

/// <summary>
/// Provides the regex node implementation.
/// </summary>
internal abstract class RegexNode {
	/// <summary>
	/// Performs the match operation.
	/// </summary>
	internal abstract IEnumerable<RegexMatchState> Match( RegexMatchContext context, RegexMatchState state );

	internal bool IsSingleSuccessorNonCapturing => this is EmptyRegexNode or LiteralRegexNode or DotRegexNode
		or AssertionRegexNode or CharacterClassRegexNode or BracketRegexNode;

	// A preserved byte can share its internal value with a genuine private-use separator.
	protected static bool IsLineSeparator( RegexMatchContext context, int position ) =>
		context.Input[ position ] == context.Options.LineSeparator && !context.Input.IsOpaque( position );
}

/// <summary>
/// Provides the empty regex node implementation.
/// </summary>
internal sealed class EmptyRegexNode : RegexNode {
	/// <summary>
	/// Performs the new operation.
	/// </summary>
	internal static EmptyRegexNode Instance { get; } = new();

	private EmptyRegexNode() {
	}

	/// <inheritdoc/>
	internal override IEnumerable<RegexMatchState> Match( RegexMatchContext context, RegexMatchState state ) {
		context.RegisterState();
		yield return state;
	}
}

/// <summary>
/// Provides the literal regex node implementation.
/// </summary>
/// <param name="value">The value value.</param>
internal sealed class LiteralRegexNode( Rune value ) : RegexNode {
	internal Rune Value => value;

	/// <inheritdoc/>
	internal override IEnumerable<RegexMatchState> Match( RegexMatchContext context, RegexMatchState state ) {
		context.CancellationToken.ThrowIfCancellationRequested();
		if (
			context.Input.Length > state.Position
			&& !context.Input.IsOpaque( state.Position )
			&& context.CharacterClassProvider.AreCharactersEqual(
				value,
				context.Input[ state.Position ],
				context.Options.IgnoreCase
			)
		) {
			context.RegisterState();
			yield return state.WithPosition( state.Position + 1 );
		}
	}
}

/// <summary>
/// Provides the dot regex node implementation.
/// </summary>
internal sealed class DotRegexNode : RegexNode {
	/// <inheritdoc/>
	internal override IEnumerable<RegexMatchState> Match( RegexMatchContext context, RegexMatchState state ) {
		context.CancellationToken.ThrowIfCancellationRequested();
		if ( context.Input.Length <= state.Position ) {
			yield break;
		}
		var value = context.Input[ state.Position ];
		var dotMatchesNewline = context.Options.DotMatchesNewline
			?? ( GnuRegularExpressionSyntax.Emacs != context.Options.Syntax && !context.Options.NewLineSensitive );
		if (
			(
				GnuRegularExpressionSyntax.Emacs != context.Options.Syntax
				&& !context.Options.DotMatchesNull
				&& 0 == value.Value
			)
			|| ( !dotMatchesNewline && IsLineSeparator( context, state.Position ) )
		) {
			yield break;
		}
		context.RegisterState();
		yield return state.WithPosition( state.Position + 1 );
	}
}

/// <summary>
/// Identifies the available regex assertion kind values.
/// </summary>
internal enum RegexAssertionKind {
	/// <summary>
	/// Specifies begin line.
	/// </summary>
	BeginLine,
	/// <summary>
	/// Specifies end line.
	/// </summary>
	EndLine,
	/// <summary>
	/// Specifies begin input.
	/// </summary>
	BeginInput,
	/// <summary>
	/// Specifies end input.
	/// </summary>
	EndInput,
	/// <summary>
	/// Specifies word boundary.
	/// </summary>
	WordBoundary,
	/// <summary>
	/// Specifies not word boundary.
	/// </summary>
	NotWordBoundary,
	/// <summary>
	/// Specifies begin word.
	/// </summary>
	BeginWord,
	/// <summary>
	/// Specifies end word.
	/// </summary>
	EndWord
}

/// <summary>
/// Provides the assertion regex node implementation.
/// </summary>
/// <param name="kind">The kind value.</param>
internal sealed class AssertionRegexNode( RegexAssertionKind kind ) : RegexNode {
	/// <inheritdoc/>
	internal override IEnumerable<RegexMatchState> Match( RegexMatchContext context, RegexMatchState state ) {
		context.CancellationToken.ThrowIfCancellationRequested();
		var previousIsWord = 0 < state.Position
			&& !context.Input.IsOpaque( state.Position - 1 )
			&& context.CharacterClassProvider.IsWordCharacter( context.Input[ state.Position - 1 ] );
		var currentIsWord = context.Input.Length > state.Position
			&& !context.Input.IsOpaque( state.Position )
			&& context.CharacterClassProvider.IsWordCharacter( context.Input[ state.Position ] );
		var matches = kind switch {
			RegexAssertionKind.BeginLine => ( 0 == state.Position && !context.NotBeginningOfLine )
				|| ( 0 < state.Position && context.Options.NewLineSensitive
				&& IsLineSeparator( context, state.Position - 1 ) ),
			RegexAssertionKind.EndLine => ( context.Input.Length == state.Position && !context.NotEndOfLine )
				|| ( context.Input.Length > state.Position && context.Options.NewLineSensitive
				&& IsLineSeparator( context, state.Position ) ),
			RegexAssertionKind.BeginInput => 0 == state.Position,
			RegexAssertionKind.EndInput => context.Input.Length == state.Position,
			RegexAssertionKind.WordBoundary => previousIsWord != currentIsWord,
			RegexAssertionKind.NotWordBoundary => previousIsWord == currentIsWord,
			RegexAssertionKind.BeginWord => !previousIsWord && currentIsWord,
			RegexAssertionKind.EndWord => previousIsWord && !currentIsWord,
			_ => false
		};
		if ( matches ) {
			context.RegisterState();
			yield return state;
		}
	}
}

/// <summary>
/// Provides the bracket expression term implementation.
/// </summary>
internal abstract class BracketExpressionTerm {
	/// <summary>
	/// Matches es.
	/// </summary>
	internal abstract bool Matches( RegexMatchContext context, Rune value );
}

/// <summary>
/// Provides the bracket literal term implementation.
/// </summary>
/// <param name="literal">The literal value.</param>
internal sealed class BracketLiteralTerm( Rune literal ) : BracketExpressionTerm {
	/// <summary>
	/// Gets the literal value.
	/// </summary>
	internal Rune Literal { get; } = literal;

	/// <inheritdoc/>
	internal override bool Matches( RegexMatchContext context, Rune value ) =>
		context.CharacterClassProvider.AreCharactersEqual( Literal, value, context.Options.IgnoreCase );
}

/// <summary>
/// Provides the bracket range term implementation.
/// </summary>
/// <param name="start">The start value.</param>
/// <param name="end">The end value.</param>
internal sealed class BracketRangeTerm( Rune start, Rune end ) : BracketExpressionTerm {
	/// <inheritdoc/>
	internal override bool Matches( RegexMatchContext context, Rune value ) =>
		0 >= context.CharacterClassProvider.Compare( start, value, context.Options.IgnoreCase )
		&& 0 <= context.CharacterClassProvider.Compare( end, value, context.Options.IgnoreCase );
}

/// <summary>
/// Provides the bracket character class term implementation.
/// </summary>
/// <param name="className">The class name value.</param>
internal sealed class BracketCharacterClassTerm( string className ) : BracketExpressionTerm {
	/// <inheritdoc/>
	internal override bool Matches( RegexMatchContext context, Rune value ) =>
		context.CharacterClassProvider.IsCharacterClass( value, className, context.Options.IgnoreCase );
}

/// <summary>
/// Provides the bracket equivalence term implementation.
/// </summary>
/// <param name="equivalent">The equivalent value.</param>
internal sealed class BracketEquivalenceTerm( Rune equivalent ) : BracketExpressionTerm {
	/// <inheritdoc/>
	internal override bool Matches( RegexMatchContext context, Rune value ) =>
		context.CharacterClassProvider.AreCollatingElementsEquivalent(
			equivalent,
			value,
			context.Options.IgnoreCase
		);
}

/// <summary>
/// Provides the bracket never term implementation.
/// </summary>
internal sealed class BracketNeverTerm : BracketExpressionTerm {
	/// <summary>
	/// Performs the new operation.
	/// </summary>
	internal static BracketNeverTerm Instance { get; } = new();

	private BracketNeverTerm() {
	}

	/// <inheritdoc/>
	internal override bool Matches( RegexMatchContext context, Rune value ) => false;
}

/// <summary>
/// Provides the character class regex node implementation.
/// </summary>
/// <param name="className">The class name value.</param>
/// <param name="isNegated">The is negated value.</param>
internal sealed class CharacterClassRegexNode(
	string className,
	bool isNegated
) : RegexNode {
	/// <inheritdoc/>
	internal override IEnumerable<RegexMatchState> Match( RegexMatchContext context, RegexMatchState state ) {
		context.CancellationToken.ThrowIfCancellationRequested();
		if ( context.Input.Length <= state.Position ) {
			yield break;
		}
		var value = context.Input[ state.Position ];
		var matches = !context.Input.IsOpaque( state.Position )
			&& ( "word" == className
				? context.CharacterClassProvider.IsWordCharacter( value )
				: context.CharacterClassProvider.IsCharacterClass(
					value,
					className,
					context.Options.IgnoreCase
				) );
		if ( isNegated ) {
			matches = !matches;
		}
		if ( matches ) {
			context.RegisterState();
			yield return state.WithPosition( state.Position + 1 );
		}
	}
}

/// <summary>
/// Provides the bracket regex node implementation.
/// </summary>
/// <param name="terms">The terms value.</param>
/// <param name="isNegated">The is negated value.</param>
internal sealed class BracketRegexNode(
	IReadOnlyList<BracketExpressionTerm> terms,
	bool isNegated
) : RegexNode {
	/// <inheritdoc/>
	internal override IEnumerable<RegexMatchState> Match( RegexMatchContext context, RegexMatchState state ) {
		context.CancellationToken.ThrowIfCancellationRequested();
		if ( context.Input.Length <= state.Position ) {
			yield break;
		}
		var value = context.Input[ state.Position ];
		var any = false;
		if ( !context.Input.IsOpaque( state.Position ) ) {
			foreach ( var term in terms ) {
				context.CancellationToken.ThrowIfCancellationRequested();
				if ( term.Matches( context, value ) ) {
					any = true;
					break;
				}
			}
		}
		var matches = isNegated ? !any : any;
		if ( isNegated
			&& ( context.Options.NegatedBracketExcludesNewline ?? context.Options.NewLineSensitive )
			&& IsLineSeparator( context, state.Position ) ) {
			matches = false;
		}
		if ( matches ) {
			context.RegisterState();
			yield return state.WithPosition( state.Position + 1 );
		}
	}
}

/// <summary>
/// Provides the sequence regex node implementation.
/// </summary>
internal sealed class SequenceRegexNode : RegexNode {
	internal IReadOnlyList<RegexNode> Nodes => nodes;
	private readonly bool isSingleSuccessorNonCapturing;
	private readonly IReadOnlyList<RegexNode> nodes;

	/// <summary>
	/// Initializes a new instance of the SequenceRegexNode class.
	/// </summary>
	internal SequenceRegexNode( IReadOnlyList<RegexNode> nodes ) {
		ArgumentNullException.ThrowIfNull( nodes );
		this.nodes = nodes;
		this.isSingleSuccessorNonCapturing = nodes.All( node => node.IsSingleSuccessorNonCapturing );
	}

	/// <inheritdoc/>
	internal override IEnumerable<RegexMatchState> Match( RegexMatchContext context, RegexMatchState state ) {
		if (
			this.isSingleSuccessorNonCapturing
			&& int.MaxValue == context.Options.MaximumMatchStates
		) {
			return MatchDeterministic( context, state );
		}
		return MatchGeneral( context, state );
	}

	private IEnumerable<RegexMatchState> MatchDeterministic(
		RegexMatchContext context,
		RegexMatchState state
	) {
		var current = state;
		foreach ( var node in nodes ) {
			context.CancellationToken.ThrowIfCancellationRequested();
			using var matches = node.Match( context, current ).GetEnumerator();
			if ( !matches.MoveNext() ) {
				yield break;
			}
			current = matches.Current;
			if ( matches.MoveNext() ) {
				throw new InvalidOperationException(
					"A deterministic regular-expression node produced multiple successor states."
				);
			}
		}
		context.RegisterState();
		yield return current;
	}

	private IEnumerable<RegexMatchState> MatchGeneral(
		RegexMatchContext context,
		RegexMatchState state
	) {
		var current = new List<RegexMatchState> { state };
		foreach ( var node in nodes ) {
			context.CancellationToken.ThrowIfCancellationRequested();
			var next = new List<RegexMatchState>();
			var seen = new HashSet<RegexMatchState>( RegexMatchStateComparer.Instance );
			if ( current.Count > 1 && node is IntervalBackReference interval ) {
				AddResults( interval.Match( context, current ) );
			} else {
				foreach ( var candidate in current ) { AddResults( node.Match( context, candidate ) ); }
			}
			void AddResults( IEnumerable<RegexMatchState> results ) {
				foreach ( var result in results ) {
					if ( seen.Add( result ) ) {
						next.Add( result );
					}
				}
			}
			current = next;
			if ( 0 == current.Count ) {
				yield break;
			}
		}
		foreach ( var result in current ) {
			context.RegisterState();
			yield return result;
		}
	}

}

/// <summary>
/// Provides the alternation regex node implementation.
/// </summary>
internal sealed class AlternationRegexNode : RegexNode {
	internal IReadOnlyList<RegexNode> Alternatives => alternatives;
	private readonly IReadOnlyList<RegexNode> alternatives;

	/// <summary>
	/// Initializes a new instance of the AlternationRegexNode class.
	/// </summary>
	internal AlternationRegexNode( IReadOnlyList<RegexNode> alternatives ) {
		this.alternatives = alternatives;
	}

	/// <inheritdoc/>
	internal override IEnumerable<RegexMatchState> Match( RegexMatchContext context, RegexMatchState state ) {
		var results = new HashSet<RegexMatchState>( RegexMatchStateComparer.Instance );
		foreach ( var alternative in alternatives ) {
			context.CancellationToken.ThrowIfCancellationRequested();
			foreach ( var result in alternative.Match( context, state ) ) {
				if ( results.Add( result ) ) {
					yield return result;
				}
			}
		}
	}
}

/// <summary>
/// Provides the group regex node implementation.
/// </summary>
/// <param name="captureNumber">The capture number value.</param>
/// <param name="expression">The expression value.</param>
internal sealed class GroupRegexNode( int captureNumber, RegexNode expression ) : RegexNode {
	internal int CaptureNumber => captureNumber;
	internal RegexNode Expression => expression;
	/// <inheritdoc/>
	internal override IEnumerable<RegexMatchState> Match( RegexMatchContext context, RegexMatchState state ) {
		var start = state.Position;
		var results = new HashSet<RegexMatchState>( RegexMatchStateComparer.Instance );
		foreach ( var result in expression.Match( context, state ) ) {
			var captured = result.WithCapture( captureNumber, new RegexCaptureSpan( start, result.Position ), enclosing: state.IntervalRegisters is null );
			if ( results.Add( captured ) ) {
				context.RegisterState();
				yield return captured;
			}
		}
	}
}

/// <summary>
/// Provides the back reference regex node implementation.
/// </summary>
/// <param name="captureNumber">The capture number value.</param>
internal sealed class BackReferenceRegexNode( int captureNumber ) : RegexNode {
	internal int CaptureNumber => captureNumber;
	/// <inheritdoc/>
	internal override IEnumerable<RegexMatchState> Match( RegexMatchContext context, RegexMatchState state ) {
		context.CancellationToken.ThrowIfCancellationRequested();
		var capture = state.Captures[ captureNumber - 1 ];
		if ( capture is not RegexCaptureSpan captureSpan ) {
			yield break;
		}
		if ( ( state.UnavailableReferences & ( 1 << captureNumber ) ) != 0 && !context.CanCrossInitialReference( state.Position, captureSpan ) ) {
			yield break;
		}
		if ( state.IntervalRegisters?.GetReferences( captureNumber ) is { } spans ) {
			foreach ( var span in spans ) {
				context.CancellationToken.ThrowIfCancellationRequested();
				if ( MatchCapture( context, state, span ) is { } match ) { yield return match; }
			}
		} else if ( MatchCapture( context, state, captureSpan ) is { } match ) {
			yield return match;
		}
	}

	private static RegexMatchState? MatchCapture( RegexMatchContext context, RegexMatchState state, RegexCaptureSpan captureSpan ) {
		var length = captureSpan.End - captureSpan.Start;
		if ( length > context.Input.Length - state.Position ) {
			return null;
		}
		for ( var offset = 0; length > offset; offset++ ) {
			context.CancellationToken.ThrowIfCancellationRequested();
			var capturePosition = captureSpan.Start + offset;
			var inputPosition = state.Position + offset;
			var captureIsOpaque = context.Input.IsOpaque( capturePosition );
			var inputIsOpaque = context.Input.IsOpaque( inputPosition );
			if (
				captureIsOpaque != inputIsOpaque
				|| ( captureIsOpaque
					? context.Input[ capturePosition ].Value != context.Input[ inputPosition ].Value
					: !context.CharacterClassProvider.AreCharactersEqual(
						context.Input[ capturePosition ],
						context.Input[ inputPosition ],
						context.Options.IgnoreCase
					) )
			) {
				return null;
			}
		}
		context.RegisterState();
		return state.WithPosition( state.Position + length );
	}
}

/// <summary>
/// Provides the repeat regex node implementation.
/// </summary>
internal sealed class RepeatRegexNode : RegexNode {
	internal RegexNode Expression => expression;
	internal int Minimum => minimum;
	internal int? Maximum => maximum;
	internal bool Minimal { get; }
	private readonly RegexNode expression;
	private readonly int minimum;
	private readonly int? maximum;
	private int referencedGnuGroups;

	// The parser registers visible references before the compiled tree is published.
	internal void TrackGnuBackReference( int captureNumber ) => referencedGnuGroups |= 1 << captureNumber;
	internal bool HasVariableGnuReference( int captureNumber ) =>
		maximum != minimum && ( referencedGnuGroups & ( 1 << captureNumber ) ) != 0;

	/// <summary>
	/// Initializes a new instance of the RepeatRegexNode class.
	/// </summary>
	internal RepeatRegexNode( RegexNode expression, int minimum, int? maximum, bool minimal = false ) {
		this.expression = expression;
		this.minimum = minimum;
		this.maximum = maximum;
		Minimal = minimal;
	}

	/// <inheritdoc/>
	internal override IEnumerable<RegexMatchState> Match( RegexMatchContext context, RegexMatchState state ) =>
		MatchInterval( context, state, null );

	internal IEnumerable<RegexMatchState> MatchInterval( RegexMatchContext context, RegexMatchState state, IntervalBackReference.Selection? variable ) {
		var closes = referencedGnuGroups == 0 ? null : new IntervalCaptureCloses( minimum, maximum, referencedGnuGroups, variable );
		var yielded = closes is null ? new HashSet<RegexMatchState>( RegexMatchStateComparer.Instance ) : null;
		// Parse histories distinguish candidates but must not make empty cycles distinct.
		var pathStates = new HashSet<RegexMatchState>( RegexMatchStateComparer.CapturesOnly ) { state };
		var stack = new Stack<RepeatTraversalFrame>();
		stack.Push( new( state, 0, true ) );
		try {
			while ( 0 < stack.Count ) {
				context.CancellationToken.ThrowIfCancellationRequested();
				var frame = stack.Peek();
				if ( !frame.IsInitialized ) {
					frame.IsInitialized = true;
					if ( maximum is not int maximumValue || frame.Count < maximumValue ) {
						frame.Children = expression.Match( context, frame.State ).GetEnumerator();
					}
				}

				var descended = false;
				var children = frame.Children;
				if ( children is not null ) {
					while ( children.MoveNext() ) {
						context.CancellationToken.ThrowIfCancellationRequested();
						var child = children.Current;
						var childCount = frame.Count + 1;
						if (
							child.Position == frame.State.Position
							&& frame.Count >= minimum
							&& 0 != frame.Count
						) {
							closes?.ObserveEmptyTail( child.Position );
							continue;
						}
						var addedToPath = pathStates.Add( child );
						if ( !addedToPath && childCount > minimum ) {
							continue;
						}
						var registers = childCount <= minimum ? variable?.Tail?.RequiredRegisters( child, frame.Registers ) : null;
						stack.Push( new( child, childCount, addedToPath, registers ) );
						descended = true;
						break;
					}
				}
				if ( descended ) {
					continue;
				}

				frame.Children?.Dispose();
				stack.Pop();
				if ( frame.AddedToPath ) {
					pathStates.Remove( frame.State );
				}
				if ( closes is not null ) {
					closes.Observe( frame.State, frame.Count, context, frame.Registers );
				} else if ( frame.Count >= minimum && yielded!.Add( frame.State ) ) {
					context.RegisterState();
					yield return frame.State;
				}
			}
		} finally {
			while ( 0 < stack.Count ) {
				stack.Pop().Children?.Dispose();
			}
		}
		if ( closes is not null ) {
			foreach ( var result in closes.Results( context ) ) {
				yield return result;
			}
		}
	}

	private sealed class RepeatTraversalFrame(
		RegexMatchState state,
		int count,
		bool addedToPath,
		RegexMatchState? registers = null
	) {
		/// <summary>
		/// Gets the state value.
		/// </summary>
		internal RegexMatchState State { get; } = state;
		internal RegexMatchState? Registers { get; } = registers;

		/// <summary>
		/// Gets the count value.
		/// </summary>
		internal int Count { get; } = count;

		/// <summary>
		/// Gets the added to path value.
		/// </summary>
		internal bool AddedToPath { get; } = addedToPath;

		/// <summary>
		/// Gets or sets the is initialized value.
		/// </summary>
		internal bool IsInitialized { get; set; }

		/// <summary>
		/// Gets or sets the children value.
		/// </summary>
		internal IEnumerator<RegexMatchState>? Children { get; set; }
	}
}
