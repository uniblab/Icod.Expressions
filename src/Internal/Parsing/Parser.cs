using System.Buffers;
using System.Globalization;
using System.Text;
using Icod.CommandFramework.RegularExpressions;
using Icod.Expressions.Internal.Locales.Collation;
using Icod.Expressions.Internal.Matching;
using Gnu = Icod.Expressions.Internal.Gnu;
using Strict = Icod.Expressions.Internal.Posix;

namespace Icod.Expressions.Internal.Parsing;

/// <summary>
/// Parses strict POSIX and GNU dialects into the same executable nodes.
/// </summary>
internal sealed class Parser {
	/// <summary>Gets the greatest interval bound accepted by the supported grammars.</summary>
	internal const int MaximumInterval = 32_767;

	private readonly string pattern;
	private readonly RegularExpressionOptions options;
	private readonly IRegularExpressionCharacterClassProvider characterClassProvider;
	private readonly CancellationToken cancellationToken;
	private readonly bool strictPosix;
	private readonly bool minimalRepetitions;
	private readonly CollationData? collation;
	private readonly Gnu.LanguageCharacterClasses? gnuLanguage;
	// Only \1 through \9 are numeric references. Bit n marks a visible, closed group n.
	private int closedCaptureMask;
	private RepeatRegexNode?[]? duplicatedGnuGroups;
	private List<(RepeatRegexNode Repeat, int Mask)>? gnuIntervals;
	private int referencedGroups;
	private int index;
	private int ordinaryIntervalOpenerIndex = -1;
	private int captureCount;
	private bool hasMinimalRepetitions;
	private RegularExpressionDiagnostic? diagnostic;

	/// <summary>
	/// Initializes a new instance of the Parser class.
	/// </summary>
	internal Parser(
		string pattern,
		RegularExpressionOptions options,
		IRegularExpressionCharacterClassProvider characterClassProvider,
		CancellationToken cancellationToken,
		bool strictPosix = false,
		bool minimalRepetitions = false
	) {
		this.pattern = pattern;
		this.options = options;
		this.characterClassProvider = characterClassProvider;
		this.cancellationToken = cancellationToken;
		this.strictPosix = strictPosix;
		this.minimalRepetitions = strictPosix && options.Syntax == GnuRegularExpressionSyntax.Extended && minimalRepetitions;
		// A single provider owns both character policy and collation. Custom
		// scalar providers and the original C policies have no sequence table.
		gnuLanguage = characterClassProvider as Gnu.LanguageCharacterClasses;
		collation = characterClassProvider switch {
			LanguageCharacterClasses language when strictPosix => language.Data,
			Gnu.LanguageCharacterClasses language when !strictPosix => language.Data,
			Gnu.CUtf8CharacterClasses when !strictPosix => null,
			LanguageCharacterClasses or Gnu.Utf8CharacterClasses =>
				throw new NotSupportedException( "The selected locale policy does not match the grammar." ),
			_ => null
		};
	}

	/// <summary>
	/// Performs the parse operation.
	/// </summary>
	internal ParseResult Parse() {
		cancellationToken.ThrowIfCancellationRequested();
		if ( strictPosix ) {
			for ( var position = 0; position < pattern.Length; ) {
				cancellationToken.ThrowIfCancellationRequested();
				if ( Rune.DecodeFromUtf16( pattern.AsSpan( position ), out var scalar, out var consumed ) != OperationStatus.Done || scalar.Value == 0 ) {
					return new( null, 0, new( RegularExpressionDiagnosticCode.UnsupportedSyntax, "POSIX patterns must contain valid UTF-16 without NUL.", position ) );
				}
				position += consumed;
			}
		}
		var expression = ParseAlternation( false, 0 );
		// A reported register can differ from the structural span consumed by
		// a later reference. Leave referenced groups to the reference resolver.
		if ( gnuIntervals is not null ) {
			foreach ( var (repeat, mask) in gnuIntervals ) {
				cancellationToken.ThrowIfCancellationRequested();
				if ( ( mask & referencedGroups ) == 0 ) { repeat.OrderGnuCaptures(); }
			}
		}
		if ( diagnostic is null && pattern.Length != index ) {
			if ( IsClosingSubexpressionOperator( index ) ) {
				Fail(
					RegularExpressionDiagnosticCode.UnmatchedClosingSubexpression,
					"unmatched closing subexpression operator",
					index
				);
			}
		}
		return new(
			diagnostic is null ? expression : null,
			captureCount,
			diagnostic,
			hasMinimalRepetitions
		);
	}

	private RegexNode ParseAlternation( bool insideSubexpression, int nestingDepth ) {
		var alternatives = new List<RegexNode>();
		var inheritedCaptures = closedCaptureMask;
		var completedBranches = 0;
		while ( true ) {
			var sequence = ParseSequence( insideSubexpression, nestingDepth );
			if ( strictPosix && sequence is EmptyRegexNode && diagnostic is null &&
				( !insideSubexpression || IsClosingSubexpressionOperator( index ) || IsAlternationOperator( index ) ) ) {
				Fail( RegularExpressionDiagnosticCode.UnsupportedSyntax, "empty expressions and alternatives are not supported by the strict grammar", index );
			}
			alternatives.Add( sequence );
			if ( diagnostic is not null || !IsAlternationOperator( index ) ) {
				break;
			}
			// Each sibling inherits the same references. Group numbering continues across branches.
			completedBranches |= closedCaptureMask;
			closedCaptureMask = inheritedCaptures;
			index += pattern[ index ] == '\n' ? 1 : AlternationOperatorLength;
			cancellationToken.ThrowIfCancellationRequested();
		}
		closedCaptureMask |= completedBranches;
		return 1 == alternatives.Count
			? alternatives[ 0 ]
			: new AlternationRegexNode( alternatives );
	}

	private RegexNode ParseSequence( bool insideSubexpression, int nestingDepth ) {
		var nodes = new List<RegexNode>();
		var atBranchStart = true;
		var afterIgnoredRepetition = false;
		while (
			diagnostic is null
			&& pattern.Length > index
			&& !IsAlternationOperator( index )
			&& !( insideSubexpression && !afterIgnoredRepetition && IsClosingSubexpressionOperator( index ) )
		) {
			cancellationToken.ThrowIfCancellationRequested();
			ParsedAtom atom;
			if ( HasRepetitionContextOverrides && index != ordinaryIntervalOpenerIndex && IsRepetitionOperator( index ) ) {
				if ( RejectLeadingOperators || IsIntervalOperator( index ) && RejectInvalidDuplicate ) {
					Fail( RegularExpressionDiagnosticCode.InvalidRepetitionOperator, "repetition operator has no preceding expression", index );
					break;
				}
				if ( ContextIndependentOperators ) {
					SkipLeadingRepetitionOperator();
					atBranchStart = false;
					afterIgnoredRepetition = true;
					continue;
				}
				atom = new( new LiteralRegexNode( ReadLeadingRepetitionLiteral() ), true );
			} else if ( '^' == pattern[ index ] && ( atBranchStart || ContextIndependentAnchors ) ) {
				index++;
				atom = new( new AssertionRegexNode( RegexAssertionKind.BeginLine ), false );
			} else if ( '$' == pattern[ index ] && ( ContextIndependentAnchors || IsEndAnchor( insideSubexpression ) ) ) {
				index++;
				atom = new( new AssertionRegexNode( RegexAssertionKind.EndLine ), false );
			} else {
				atom = ParseAtom( nestingDepth );
			}
			if ( diagnostic is null ) {
				var node = ParseRepetition( atom );
				if ( !strictPosix && node is BackReferenceRegexNode reference ) {
					node = Gnu.IntervalBackReference.Bind( nodes, reference );
				}
				nodes.Add( node );
			}
			atBranchStart = false;
			afterIgnoredRepetition = false;
		}
		if ( !insideSubexpression && duplicatedGnuGroups is not null ) {
			var last = nodes.FindLastIndex( node => !node.IsSingleSuccessorNonCapturing && node is not BackReferenceRegexNode &&
				node is not RepeatRegexNode { Expression.IsSingleSuccessorNonCapturing: true } &&
				node is not GroupRegexNode { Expression.IsSingleSuccessorNonCapturing: true } );
			if ( last >= 0 && nodes[last] is Gnu.IntervalBackReference terminal ) {
				var suffix = nodes.GetRange( last + 1, nodes.Count - last - 1 );
				if ( suffix.All( node => node.IsSingleSuccessorNonCapturing ) ) {
					terminal.UseBranchEnd();
				} else if ( terminal.UseBranchSuffix( suffix ) ) {
					// A variable suffix can admit several reference starts for one
					// branch end. Resolve its captures with those starts together.
					nodes.RemoveRange( last + 1, suffix.Count );
				}
			}
		}
		return nodes.Count switch {
			0 => EmptyRegexNode.Instance,
			1 => nodes[ 0 ],
			_ => new SequenceRegexNode( nodes )
		};
	}

	private ParsedAtom ParseAtom( int nestingDepth ) {
		var sourceIndex = index;
		if ( index == ordinaryIntervalOpenerIndex ) {
			ordinaryIntervalOpenerIndex = -1;
			index += IntervalOperatorLength;
			return new( new LiteralRegexNode( new Rune( '{' ) ), true );
		}
		if ( IsOpeningSubexpressionOperator( index ) ) {
			return ParseSubexpression( nestingDepth, sourceIndex );
		}
		if ( IsClosingSubexpressionOperator( index ) ) {
			if ( !UnmatchedRightParenIsLiteral ) {
				Fail(
					RegularExpressionDiagnosticCode.UnmatchedClosingSubexpression,
					"unmatched closing subexpression operator",
					sourceIndex
				);
				return new( EmptyRegexNode.Instance, false );
			}
			index += SubexpressionOperatorLength;
			return new( new LiteralRegexNode( new Rune( ')' ) ), true );
		}
		var current = pattern[ index ];
		if ( IsLeadingRepetitionOperator( index ) ) {
			if ( !options.AllowInvalidRepetitionOperators ) {
				Fail(
					RegularExpressionDiagnosticCode.InvalidRepetitionOperator,
					"repetition operator has no preceding expression",
					sourceIndex
				);
				return new( EmptyRegexNode.Instance, false );
			}
			if ( GnuRegularExpressionSyntax.Extended == options.Syntax ) {
				SkipLeadingRepetitionOperator();
				return new( EmptyRegexNode.Instance, false );
			}
			var literal = ReadLeadingRepetitionLiteral();
			return new( new LiteralRegexNode( literal ), true );
		}
		if ( '.' == current ) {
			index++;
			return new( new DotRegexNode(), true );
		}
		if ( '[' == current ) {
			return new( ParseBracketExpression(), true );
		}
		if ( '\\' != current ) {
			var value = ReadPatternRune();
			return new( new LiteralRegexNode( value ), true );
		}
		if ( pattern.Length == index + 1 ) {
			Fail(
				RegularExpressionDiagnosticCode.TrailingEscape,
				"trailing backslash",
				index
			);
			return new( EmptyRegexNode.Instance, false );
		}
		var escaped = pattern[ index + 1 ];
		if ( strictPosix && !IsPosixEscape( escaped ) ) {
			var code = escaped is >= '1' and <= '9'
				? RegularExpressionDiagnosticCode.InvalidBackReference : RegularExpressionDiagnosticCode.UnsupportedSyntax;
			Fail( code, "escape is not supported by the strict POSIX grammar", sourceIndex );
			return new( EmptyRegexNode.Instance, false );
		}
		if ( !strictPosix && options.DisableGnuOperators &&
			( escaped is 'w' or 'W' or 's' or 'S' or '<' or '>' or 'b' or 'B' or '`' or '\'' ) ) {
			index += 2;
			return new( new LiteralRegexNode( new Rune( escaped ) ), true );
		}
		switch ( escaped ) {
			case '(':
			case ')':
			case '|':
			case '+':
			case '?':
			case '{':
			case '}':
				if ( GnuRegularExpressionSyntax.Extended == options.Syntax ) {
					index += 2;
					return new( new LiteralRegexNode( new Rune( escaped ) ), true );
				}
				if ( '{' == escaped && !BareIntervalBraces && ( strictPosix || options.RecognizeIntervals ) && !options.AllowInvalidRepetitionOperators ) {
					Fail(
						RegularExpressionDiagnosticCode.InvalidRepetitionOperator,
						"interval operator has no preceding expression",
						sourceIndex
					);
					return new( EmptyRegexNode.Instance, false );
				}
				index += 2;
				return new( new LiteralRegexNode( new Rune( escaped ) ), true );
			case 'w':
				index += 2;
				return new( new CharacterClassRegexNode( "word", false ), true );
			case 'W':
				index += 2;
				if ( gnuLanguage is not null ) {
					return new( new Gnu.LanguageBracket( [new BracketCharacterClassTerm( "alnum" ),
						new BracketLiteralTerm( new Rune( '_' ) )], true, shorthand: true ), true );
				}
				return new( new CharacterClassRegexNode( "word", true ), true );
			case 's':
				index += 2;
				return new( new CharacterClassRegexNode( "space", false ), true );
			case 'S':
				index += 2;
				if ( gnuLanguage is not null ) {
					return new( new Gnu.LanguageBracket( [new BracketCharacterClassTerm( "space" )], true, shorthand: true ), true );
				}
				return new( new CharacterClassRegexNode( "space", true ), true );
			case '<':
				index += 2;
				return new( new AssertionRegexNode( RegexAssertionKind.BeginWord ), false );
			case '>':
				index += 2;
				return new( new AssertionRegexNode( RegexAssertionKind.EndWord ), false );
			case 'b':
				index += 2;
				return new( new AssertionRegexNode( RegexAssertionKind.WordBoundary ), false );
			case 'B':
				index += 2;
				return new( new AssertionRegexNode( RegexAssertionKind.NotWordBoundary ), false );
			case '`':
				index += 2;
				return new( new AssertionRegexNode( RegexAssertionKind.BeginInput ), false );
			case '\'':
				index += 2;
				return new( new AssertionRegexNode( RegexAssertionKind.EndInput ), false );
			default:
				if ( ( escaped is >= '1' and <= '9' ) && ( strictPosix || !options.DisableBackReferences ) ) {
					index += 2;
					var referencedCapture = escaped - '0';
					if ( 0 == ( closedCaptureMask & ( 1 << referencedCapture ) ) ) {
						Fail(
							RegularExpressionDiagnosticCode.InvalidBackReference,
							string.Concat( "invalid back-reference \\", escaped ),
							sourceIndex
						);
					}
					duplicatedGnuGroups?[ referencedCapture ]?.TrackGnuBackReference( referencedCapture );
					referencedGroups |= 1 << referencedCapture;
					return new( new BackReferenceRegexNode( referencedCapture ), true );
				}
				index++;
				var literal = ReadPatternRune();
				return new( new LiteralRegexNode( literal ), true );
		}

	}

	private RegexNode ParseRepetition( ParsedAtom atom ) {
		if ( diagnostic is not null || pattern.Length <= index || !atom.IsRepeatable ) {
			return atom.Node;
		}
		var node = atom.Node;
		var hasRepetition = false;
		var repetitionDepth = 0;
		while ( diagnostic is null && pattern.Length > index ) {
			int minimum;
			int? maximum;
			var repetitionIndex = index;
			if ( '*' == pattern[ index ] ) {
				if ( hasRepetition && ( InvalidDuplicateOverride ?? !options.AllowInvalidRepetitionOperators ) ) {
					Fail(
						RegularExpressionDiagnosticCode.InvalidRepetitionOperator,
						"invalid adjacent repetition operator",
						index
					);
					break;
				}
				minimum = 0;
				maximum = null;
				index++;
			} else if ( IsPlusOrQuestionOperator( index, '+' ) ) {
				if (
					hasRepetition
					&& !InvalidDuplicateOverride.HasValue
					&& GnuRegularExpressionSyntax.Extended == options.Syntax
					&& !options.AllowInvalidRepetitionOperators
				) {
					Fail(
						RegularExpressionDiagnosticCode.InvalidRepetitionOperator,
						"invalid adjacent repetition operator",
						index
					);
					break;
				}
				minimum = 1;
				maximum = null;
				index += RepetitionOperatorLength;
			} else if ( IsPlusOrQuestionOperator( index, '?' ) ) {
				if (
					hasRepetition
					&& !InvalidDuplicateOverride.HasValue
					&& GnuRegularExpressionSyntax.Extended == options.Syntax
					&& !options.AllowInvalidRepetitionOperators
				) {
					Fail(
						RegularExpressionDiagnosticCode.InvalidRepetitionOperator,
						"invalid adjacent repetition operator",
						index
					);
					break;
				}
				minimum = 0;
				maximum = 1;
				index += RepetitionOperatorLength;
			} else if ( IsIntervalOperator( index ) ) {
				var explicitPolicy = !strictPosix && options.InvalidIntervalIsOrdinary.HasValue;
				if ( hasRepetition && ( InvalidDuplicateOverride == true || !InvalidDuplicateOverride.HasValue
					&& !options.AllowInvalidRepetitionOperators && ( !explicitPolicy || GnuRegularExpressionSyntax.Basic == options.Syntax ) ) ) {
					Fail(
						RegularExpressionDiagnosticCode.InvalidRepetitionOperator,
						"invalid adjacent interval operator",
						index
					);
					break;
				}
				if ( !( explicitPolicy
					? TryParseExplicitInterval( out minimum, out maximum )
					: TryParseInterval( out minimum, out maximum ) ) ) {
					break;
				}
				if ( explicitPolicy && hasRepetition && !InvalidDuplicateOverride.HasValue && !options.AllowInvalidRepetitionOperators ) {
					Fail( RegularExpressionDiagnosticCode.InvalidRepetitionOperator, "invalid adjacent interval operator", repetitionIndex );
					break;
				}
			} else {
				break;
			}
			if ( options.MaximumNestingDepth <= repetitionDepth ) {
				Fail(
					RegularExpressionDiagnosticCode.NestingDepthExceeded,
					string.Concat(
						"repetition nesting exceeds the configured limit of ",
						options.MaximumNestingDepth.ToString( CultureInfo.InvariantCulture )
					),
					repetitionIndex
				);
				break;
			}
			var minimal = minimalRepetitions;
			if ( strictPosix && options.Syntax == GnuRegularExpressionSyntax.Extended && index < pattern.Length && pattern[index] == '?' ) {
				minimal = !minimal;
				index++;
			}
			var repeat = new RepeatRegexNode( node, minimum, maximum, minimal );
			if ( !strictPosix && node is GroupRegexNode capture && maximum != minimum &&
				( minimum >= 2 || maximum > minimum + 1 ) ) {
				// Include nested groups. Only the first nine have reference bits.
				var mask = ( 1 << Math.Min( 10, captureCount + 1 ) ) - ( 1 << Math.Min( 10, capture.CaptureNumber ) );
				( gnuIntervals ??= [] ).Add( (repeat, mask) );
			}
			if ( !strictPosix && !options.DisableBackReferences && minimum >= 2 ) {
				// Directly nested groups share their opening and closing positions.
				for ( var group = node as GroupRegexNode; group is not null && group.CaptureNumber <= 9; group = group.Expression as GroupRegexNode ) {
					( duplicatedGnuGroups ??= new RepeatRegexNode?[ 10 ] )[ group.CaptureNumber ] = repeat;
				}
			}
			node = repeat;
			hasMinimalRepetitions |= minimal;
			hasRepetition = true;
			repetitionDepth++;
		}
		return node;
	}

	private bool TryParseExplicitInterval( out int minimum, out int? maximum ) {
		var sourceIndex = index;
		var cursor = index + IntervalOperatorLength;
		minimum = 0;
		maximum = null;
		var lower = ReadExplicitIntervalNumber( ref cursor, out var closing );
		if ( lower == -2 ) { return HandleMalformedInterval( sourceIndex ); }
		if ( lower == -1 && closing ) {
			Fail( RegularExpressionDiagnosticCode.InvalidInterval, "invalid interval expression", sourceIndex );
			return false;
		}
		minimum = lower == -1 ? 0 : lower;
		if ( closing ) { maximum = minimum; }
		else {
			cursor += pattern[cursor] == '\\' ? 2 : 1;
			var upper = ReadExplicitIntervalNumber( ref cursor, out closing );
			if ( upper == -2 ) { return HandleMalformedInterval( sourceIndex ); }
			if ( !closing ) {
				Fail( RegularExpressionDiagnosticCode.InvalidInterval, "invalid interval expression", sourceIndex );
				return false;
			}
			maximum = upper == -1 ? null : upper;
		}
		if ( minimum > MaximumInterval || maximum is int bound && ( bound > MaximumInterval || minimum > bound ) ) {
			Fail( RegularExpressionDiagnosticCode.InvalidInterval, "invalid interval bounds", sourceIndex );
			return false;
		}
		index = cursor + IntervalOperatorLength;
		return true;
	}

	private int ReadExplicitIntervalNumber( ref int cursor, out bool closing ) {
		var number = -1;
		while ( cursor < pattern.Length ) {
			cancellationToken.ThrowIfCancellationRequested();
			if ( IsClosingIntervalOperator( cursor ) ) { closing = true; return number; }
			var value = pattern[cursor];
			var length = 1;
			var backReference = false;
			if ( value == '\\' && cursor + 1 < pattern.Length ) {
				value = pattern[cursor + 1];
				length = 2;
				backReference = value is >= '1' and <= '9' && !options.DisableBackReferences;
			}
			if ( value == ',' ) { closing = false; return number; }
			cursor += length;
			if ( number == -2 || backReference || !Char.IsAsciiDigit( value ) ) { number = -2; }
			else { number = number == -1 ? value - '0' : Math.Min( MaximumInterval + 1, number * 10 + value - '0' ); }
		}
		closing = false;
		return -2;
	}

	private bool HandleMalformedInterval( int sourceIndex ) {
		if ( options.InvalidIntervalIsOrdinary == true ) { ordinaryIntervalOpenerIndex = sourceIndex; }
		else { Fail( RegularExpressionDiagnosticCode.InvalidInterval, "invalid interval expression", sourceIndex ); }
		return false;
	}

	private bool TryParseInterval( out int minimum, out int? maximum ) {
		var sourceIndex = index;
		index += IntervalOperatorLength;
		minimum = 0;
		maximum = null;
		var minimumStart = index;
		while ( pattern.Length > index && char.IsAsciiDigit( pattern[ index ] ) ) {
			index++;
		}
		var hasMinimum = minimumStart != index;
		if ( strictPosix && !hasMinimum ) {
			Fail( RegularExpressionDiagnosticCode.InvalidInterval, "a strict interval requires a lower bound", sourceIndex );
			return false;
		}
		if ( hasMinimum && !TryParseIntervalBound(
			pattern.AsSpan( minimumStart, index - minimumStart ),
			out minimum
		) ) {
			Fail( RegularExpressionDiagnosticCode.InvalidInterval, "invalid interval expression", sourceIndex );
			return false;
		}
		if ( pattern.Length > index && ',' == pattern[ index ] ) {
			index++;
			var maximumStart = index;
			while ( pattern.Length > index && char.IsAsciiDigit( pattern[ index ] ) ) {
				index++;
			}
			if ( maximumStart != index ) {
				if ( !TryParseIntervalBound(
					pattern.AsSpan( maximumStart, index - maximumStart ),
					out var parsedMaximum
				) ) {
					Fail( RegularExpressionDiagnosticCode.InvalidInterval, "invalid interval expression", sourceIndex );
					return false;
				}
				maximum = parsedMaximum;
			}
		} else if ( hasMinimum ) {
			maximum = minimum;
		} else {
			Fail( RegularExpressionDiagnosticCode.InvalidInterval, "invalid interval expression", sourceIndex );
			return false;
		}
		if ( !IsClosingIntervalOperator( index ) ) {
			Fail( RegularExpressionDiagnosticCode.InvalidInterval, "unterminated interval expression", sourceIndex );
			return false;
		}
		index += IntervalOperatorLength;
		if (
			MaximumInterval < minimum
			|| ( maximum is int maximumValue
				&& ( MaximumInterval < maximumValue || minimum > maximumValue ) )
		) {
			Fail(
				RegularExpressionDiagnosticCode.InvalidInterval,
				string.Concat( "interval bounds must be between 0 and ", MaximumInterval ),
				sourceIndex
			);
			return false;
		}
		return true;
	}

	private RegexNode ParseBracketExpression() {
		var sourceIndex = index;
		index++;
		var isNegated = pattern.Length > index && '^' == pattern[ index ];
		if ( isNegated ) {
			index++;
		}
		var terms = new List<BracketExpressionTerm>();
		var first = true;
		while ( pattern.Length > index ) {
			cancellationToken.ThrowIfCancellationRequested();
			if ( ']' == pattern[ index ] && !first ) {
				index++;
				if ( gnuLanguage is not null ) { return new Gnu.LanguageBracket( terms, isNegated ); }
				return collation is null ? new BracketRegexNode( terms, isNegated ) : new LocaleBracketNode( terms, isNegated );
			}
			if (
				!first
				&& '-' == pattern[ index ]
				&& pattern.Length > index + 1
				&& ']' != pattern[ index + 1 ]
			) {
				Fail(
					RegularExpressionDiagnosticCode.InvalidRange,
					"hyphen is not a valid bracket-range endpoint",
					index
				);
				return EmptyRegexNode.Instance;
			}
			var elementIndex = index;
			var element = ParseBracketElement();
			if ( diagnostic is null ) {
				if (
					element.HasEndpoint
					&& pattern.Length > index + 1
					&& '-' == pattern[ index ]
					&& ']' != pattern[ index + 1 ]
				) {
					index++;
					var endIndex = index;
					var endElement = ParseBracketElement();
					if ( !endElement.HasEndpoint ) {
						Fail(
							RegularExpressionDiagnosticCode.InvalidRange,
							"a bracket range endpoint must be one collating element",
							collation is null ? index : endIndex
						);
					} else if ( gnuLanguage is not null ) {
						var start = GnuEndpointOrder( element );
						var end = GnuEndpointOrder( endElement );
						if ( start is null || end is null ) {
							Fail( RegularExpressionDiagnosticCode.UnsupportedCollatingElement, "range endpoint has no declared collation position", start is null ? elementIndex : endIndex );
						} else if ( start > end && !options.AllowEmptyRanges ) {
							Fail( RegularExpressionDiagnosticCode.InvalidRange, "bracket range has reverse collation order", sourceIndex );
						} else {
							terms.Add( new Gnu.RangeTerm( start.Value, end.Value ) );
						}
					} else if ( collation is not null ) {
						var start = ResolveEndpoint( element );
						var end = ResolveEndpoint( endElement );
						if ( start is null || end is null ) {
							Fail( RegularExpressionDiagnosticCode.InvalidRange, "range endpoint has no declared collation position", start is null ? elementIndex : endIndex );
						} else if ( start.Order > end.Order ) {
							Fail( RegularExpressionDiagnosticCode.InvalidRange, "bracket range has reverse collation order", sourceIndex );
						} else {
							terms.Add( new LocaleRangeTerm( start, end ) );
						}
					} else if ( characterClassProvider is Gnu.CUtf8CharacterClasses utf8 &&
						(!utf8.HasByteOrder( element.RangeEndpoint!.Value, options.IgnoreCase ) ||
						 !utf8.HasByteOrder( endElement.RangeEndpoint!.Value, options.IgnoreCase )) ) {
						Fail( RegularExpressionDiagnosticCode.UnsupportedCollatingElement,
							"range endpoint has no single-byte C.UTF-8 collation position",
							utf8.HasByteOrder( element.RangeEndpoint.Value, options.IgnoreCase ) ? endIndex : elementIndex );
					} else if ( 0 < characterClassProvider.Compare(
							element.RangeEndpoint!.Value,
							endElement.RangeEndpoint!.Value,
						!strictPosix && options.IgnoreCase
					) ) {
						if ( options.AllowEmptyRanges ) {
							terms.Add( BracketNeverTerm.Instance );
						} else {
							Fail(
								RegularExpressionDiagnosticCode.InvalidRange,
								"bracket range has reverse collation order",
								sourceIndex
							);
						}
					} else {
						terms.Add( strictPosix
							? new Strict.BracketRangeTerm( element.RangeEndpoint!.Value, endElement.RangeEndpoint!.Value )
							: new BracketRangeTerm( element.RangeEndpoint!.Value, endElement.RangeEndpoint!.Value ) );
					}
				} else {
					terms.Add( element.Term );
				}
			}
			first = false;
			if ( diagnostic is not null ) {
				return EmptyRegexNode.Instance;
			}
		}
		Fail(
			RegularExpressionDiagnosticCode.UnterminatedBracketExpression,
			"unterminated bracket expression",
			sourceIndex
		);
		return EmptyRegexNode.Instance;
	}

	private CollatingElement? ResolveEndpoint( ParsedBracketElement element ) =>
		element.NamedEndpoint ?? (element.RangeEndpoint is Rune scalar ? collation!.Find( scalar ) : null);

	private int? GnuEndpointOrder( ParsedBracketElement element ) {
		if ( element.NamedEndpoint is { } named && named.Scalars.Length == 1 ) {
			return collation!.SingleByteOrder( named.Scalars[0] );
		}
		return ResolveEndpoint( element )?.Order;
	}

	private ParsedBracketElement BracketLiteral( Rune value ) {
		var literal = gnuLanguage?.Project( value, options.IgnoreCase ) ?? value;
		return new( new BracketLiteralTerm( literal ), literal );
	}

	private ParsedBracketElement ParseBracketElement() {
		var sourceIndex = index;
		if ( !strictPosix && options.BackslashEscapeInBrackets && pattern[ index ] == '\\' && index + 1 < pattern.Length ) {
			index++;
			return BracketLiteral( ReadPatternRune() );
		}
		if (
			pattern.Length > index + 1
			&& '[' == pattern[ index ]
			&& pattern[ index + 1 ] is ':' or '.' or '='
			&& ( pattern[ index + 1 ] != ':' || strictPosix || options.RecognizeCharacterClasses )
		) {
			var delimiter = pattern[ index + 1 ];
			var contentStart = index + 2;
			var closing = string.Concat( delimiter, "]" );
			var contentEnd = pattern.IndexOf( closing, contentStart, StringComparison.Ordinal );
			if ( contentEnd < 0 || (characterClassProvider is Gnu.Utf8CharacterClasses classes &&
				classes.NameTooLong( pattern.AsSpan( contentStart, contentEnd - contentStart ), delimiter != ':' && options.IgnoreCase )) ) {
				Fail(
					RegularExpressionDiagnosticCode.UnterminatedBracketExpression,
					"unterminated bracket-expression construct",
					sourceIndex
				);
				return new( new BracketLiteralTerm( Rune.ReplacementChar ), null );
			}
			index = contentEnd + 2;
			if ( collation is not null && delimiter != ':' ) {
				cancellationToken.ThrowIfCancellationRequested();
				CollatingElement? named = null;
				if ( contentEnd - contentStart <= 6 ) {
					var spelling = pattern[contentStart..contentEnd];
					named = gnuLanguage is null ? collation.Find( spelling ) : gnuLanguage.Resolve( spelling, delimiter == '.', options.IgnoreCase );
				}
				if ( named is null ) {
					Fail( RegularExpressionDiagnosticCode.UnsupportedCollatingElement, "unknown collating element in the selected locale", sourceIndex );
					return new( BracketNeverTerm.Instance, null );
				}
				if ( gnuLanguage is null ) {
					return new( new LocaleElementTerm( named, delimiter == '=' ), null, delimiter == '.' ? named : null );
				}
				if ( delimiter == '=' ) { return new( new Gnu.EquivalenceTerm( named.Weight ), null ); }
				BracketExpressionTerm symbol = named.Scalars.Length == 1
					? new BracketLiteralTerm( named.Scalars[0] )
					: new Gnu.SymbolTerm( named.Order );
				return new( symbol, null, named );
			}
			var content = pattern[ contentStart..contentEnd ];
			if ( ':' == delimiter ) {
				var className = content;
				if ( !characterClassProvider.IsSupportedClass( className ) ) {
					Fail(
						RegularExpressionDiagnosticCode.InvalidCharacterClass,
						string.Concat( "invalid character class '", content, "'" ),
						sourceIndex
					);
				}
				return new( new BracketCharacterClassTerm( className ), null );
			}
			if ( !TryReadSingleRune( content, out var value ) ) {
				Fail(
					RegularExpressionDiagnosticCode.UnsupportedCollatingElement,
					"multi-scalar collating elements are not supported by the configured provider",
					sourceIndex
				);
				return new( new BracketLiteralTerm( Rune.ReplacementChar ), null );
			}
			if ( characterClassProvider is Gnu.CUtf8CharacterClasses utf8 &&
				(value.Value == 0 || !utf8.HasByteOrder( value, options.IgnoreCase )) ) {
				Fail( RegularExpressionDiagnosticCode.UnsupportedCollatingElement, "unknown collating element in C.UTF-8", sourceIndex );
				return new( BracketNeverTerm.Instance, null );
			}
			return '=' == delimiter
				? new( new BracketEquivalenceTerm( value ), null )
				: new( new BracketLiteralTerm( value ), value );
		}
		Rune literal;
		if ( GnuRegularExpressionSyntax.Emacs == this.options.Syntax && '\\' == pattern[ index ] ) {
			literal = new Rune( '\\' );
			index++;
		} else {
			literal = ReadPatternRune();
		}
		return BracketLiteral( literal );
	}

	private static bool TryParseIntervalBound( ReadOnlySpan<char> value, out int result ) {
		var firstSignificant = 0;
		while ( value.Length > firstSignificant && '0' == value[ firstSignificant ] ) {
			firstSignificant++;
		}
		if ( value.Length == firstSignificant ) {
			result = 0;
			return true;
		}
		var significant = value[ firstSignificant.. ];
		return int.TryParse(
			significant,
			NumberStyles.None,
			CultureInfo.InvariantCulture,
			out result
		);
	}

	private ParsedAtom ParseSubexpression( int nestingDepth, int sourceIndex ) {
		if ( options.MaximumNestingDepth <= nestingDepth ) {
			Fail(
				RegularExpressionDiagnosticCode.NestingDepthExceeded,
				string.Concat(
					"subexpression nesting exceeds the configured limit of ",
					options.MaximumNestingDepth.ToString( CultureInfo.InvariantCulture )
				),
				sourceIndex
			);
			return new( EmptyRegexNode.Instance, false );
		}
		index += SubexpressionOperatorLength;
		var captureNumber = ++captureCount;
		var expression = ParseAlternation( true, nestingDepth + 1 );
		if ( diagnostic is null ) {
			if ( !IsClosingSubexpressionOperator( index ) ) {
				Fail(
					RegularExpressionDiagnosticCode.UnterminatedSubexpression,
					"unterminated subexpression",
					sourceIndex
				);
			} else {
				index += SubexpressionOperatorLength;
				if ( captureNumber <= 9 ) {
					closedCaptureMask |= 1 << captureNumber;
				}
			}
		}
		return new( new GroupRegexNode( captureNumber, expression ), true );
	}

	private bool IsEndAnchor( bool insideSubexpression ) {
		var next = index + 1;
		return pattern.Length == next
			|| IsAlternationOperator( next )
			|| ( insideSubexpression && IsClosingSubexpressionOperator( next ) );
	}

	private int AlternationOperatorLength =>
		BareAlternationBar ? 1 : 2;

	private bool BareAlternationBar => strictPosix
		? GnuRegularExpressionSyntax.Extended == options.Syntax
		: options.BareAlternationBar ?? ( GnuRegularExpressionSyntax.Extended == options.Syntax );

	private int SubexpressionOperatorLength =>
		BareGroupParentheses ? 1 : 2;

	private bool BareGroupParentheses => strictPosix
		? GnuRegularExpressionSyntax.Extended == options.Syntax
		: options.BareGroupParentheses ?? ( GnuRegularExpressionSyntax.Extended == options.Syntax );

	private bool UnmatchedRightParenIsLiteral => strictPosix
		? GnuRegularExpressionSyntax.Extended == options.Syntax
		: options.UnmatchedRightParenIsLiteral ?? ( GnuRegularExpressionSyntax.Extended == options.Syntax );

	private int IntervalOperatorLength =>
		BareIntervalBraces ? 1 : 2;

	private bool BareIntervalBraces => strictPosix
		? GnuRegularExpressionSyntax.Extended == options.Syntax
		: options.BareIntervalBraces ?? ( GnuRegularExpressionSyntax.Extended == options.Syntax );

	private int RepetitionOperatorLength =>
		BackslashPlusQuestionMark ? 2 : 1;

	private bool BackslashPlusQuestionMark => !strictPosix
		&& ( options.BackslashPlusQuestionMark ?? ( GnuRegularExpressionSyntax.Basic == options.Syntax ) );

	private bool ContextIndependentAnchors => strictPosix
		? options.Syntax == GnuRegularExpressionSyntax.Extended
		: options.ContextIndependentAnchors;

	private bool HasRepetitionContextOverrides => !strictPosix &&
		( options.ContextIndependentOperators.HasValue || options.RejectLeadingOperators.HasValue || options.RejectInvalidDuplicate.HasValue );

	private bool ContextIndependentOperators => options.ContextIndependentOperators ?? ( options.Syntax == GnuRegularExpressionSyntax.Extended );

	private bool RejectLeadingOperators => options.RejectLeadingOperators
		?? ( options.Syntax == GnuRegularExpressionSyntax.Extended && !options.AllowInvalidRepetitionOperators );

	private bool RejectInvalidDuplicate => options.RejectInvalidDuplicate ?? !options.AllowInvalidRepetitionOperators;

	private bool? InvalidDuplicateOverride => strictPosix ? null : options.RejectInvalidDuplicate;

	private bool IsRepetitionOperator( int sourceIndex ) => pattern[sourceIndex] == '*'
		|| IsPlusOrQuestionOperator( sourceIndex, '+' ) || IsPlusOrQuestionOperator( sourceIndex, '?' ) || IsIntervalOperator( sourceIndex );

	private bool LimitedOperators => !strictPosix && options.LimitedOperators;

	private bool IsPosixEscape( char value ) => options.Syntax == GnuRegularExpressionSyntax.Basic
		? value is '.' or '[' or ']' or '*' or '^' or '$' or '\\' or '(' or ')' or '{' or '+' or '?' or '|' or >= '1' and <= '9'
		: value is '.' or '[' or ']' or '*' or '^' or '$' or '\\' or '(' or ')' or '{' or '}' or '+' or '?' or '|';

	private bool IsAlternationOperator( int sourceIndex ) =>
		( !strictPosix && options.NewlineIsAlternation && IsUnescapedOperator( sourceIndex, '\n' ) )
		|| ( !LimitedOperators && !( strictPosix && GnuRegularExpressionSyntax.Basic == options.Syntax )
			&& ( BareAlternationBar
			? IsUnescapedOperator( sourceIndex, '|' )
			: IsEscapedOperator( sourceIndex, '|' ) ) );

	private bool IsOpeningSubexpressionOperator( int sourceIndex ) =>
		BareGroupParentheses
			? IsUnescapedOperator( sourceIndex, '(' )
			: IsEscapedOperator( sourceIndex, '(' );

	private bool IsClosingSubexpressionOperator( int sourceIndex ) =>
		BareGroupParentheses
			? IsUnescapedOperator( sourceIndex, ')' )
			: IsEscapedOperator( sourceIndex, ')' );

	private bool IsPlusOrQuestionOperator( int sourceIndex, char value ) =>
		!LimitedOperators && !( strictPosix && GnuRegularExpressionSyntax.Basic == options.Syntax )
		&& ( BackslashPlusQuestionMark
			? IsEscapedOperator( sourceIndex, value )
			: IsUnescapedOperator( sourceIndex, value ) );

	private bool IsIntervalOperator( int sourceIndex ) {
		if ( !strictPosix && !options.RecognizeIntervals ) { return false; }
		if ( !( BareIntervalBraces ? IsUnescapedOperator( sourceIndex, '{' ) : IsEscapedOperator( sourceIndex, '{' ) ) ) {
			return false;
		}
		if ( strictPosix || options.InvalidIntervalIsOrdinary.HasValue || GnuRegularExpressionSyntax.Extended != options.Syntax ) { return true; }
		var contentStart = sourceIndex + IntervalOperatorLength;
		var close = pattern.IndexOf( BareIntervalBraces ? "}" : @"\}", contentStart, StringComparison.Ordinal );
		if ( 0 > close ) {
			return false;
		}
		for ( var candidateIndex = contentStart; close > candidateIndex; candidateIndex++ ) {
			if ( !char.IsAsciiDigit( pattern[ candidateIndex ] ) && ',' != pattern[ candidateIndex ] ) {
				return false;
			}
		}
		return true;
	}

	private bool IsClosingIntervalOperator( int sourceIndex ) =>
		BareIntervalBraces
			? IsUnescapedOperator( sourceIndex, '}' )
			: IsEscapedOperator( sourceIndex, '}' );

	private bool IsLeadingRepetitionOperator( int sourceIndex ) =>
		GnuRegularExpressionSyntax.Extended == options.Syntax
			? '*' == pattern[ sourceIndex ]
				|| IsPlusOrQuestionOperator( sourceIndex, '+' )
				|| IsPlusOrQuestionOperator( sourceIndex, '?' )
				|| IsIntervalOperator( sourceIndex )
			: IsIntervalOperator( sourceIndex );

	private void SkipLeadingRepetitionOperator() {
		if ( IsPlusOrQuestionOperator( index, '+' ) || IsPlusOrQuestionOperator( index, '?' ) ) {
			index += RepetitionOperatorLength;
			return;
		}
		index += IsIntervalOperator( index ) ? IntervalOperatorLength : 1;
	}

	private Rune ReadLeadingRepetitionLiteral() {
		if ( IsPlusOrQuestionOperator( index, '+' ) || IsPlusOrQuestionOperator( index, '?' ) ) {
			var value = new Rune( BackslashPlusQuestionMark
				? pattern[ index + 1 ]
				: pattern[ index ] );
			index += RepetitionOperatorLength;
			return value;
		}
		if ( IsIntervalOperator( index ) ) {
			var value = new Rune( '{' );
			index += IntervalOperatorLength;
			return value;
		}
		index++;
		return new Rune( '*' );
	}

	private bool IsUnescapedOperator( int sourceIndex, char value ) =>
		pattern.Length > sourceIndex && value == pattern[ sourceIndex ];

	private bool IsEscapedOperator( int sourceIndex, char value ) =>
		pattern.Length > sourceIndex + 1
		&& '\\' == pattern[ sourceIndex ]
		&& value == pattern[ sourceIndex + 1 ];


	private Rune ReadPatternRune() {
		var status = Rune.DecodeFromUtf16( pattern.AsSpan( index ), out var value, out var consumed );
		if ( OperationStatus.Done != status ) {
			value = Rune.ReplacementChar;
			consumed = 1;
		}
		index += consumed;
		return value;
	}

	private static bool TryReadSingleRune( string value, out Rune result ) {
		var status = Rune.DecodeFromUtf16( value.AsSpan(), out result, out var consumed );
		return OperationStatus.Done == status && value.Length == consumed;
	}

	private void Fail( RegularExpressionDiagnosticCode code, string message, int patternIndex ) {
		diagnostic ??= new( code, message, patternIndex );
	}

	private readonly record struct ParsedAtom( RegexNode Node, bool IsRepeatable );

	private readonly record struct ParsedBracketElement(
		BracketExpressionTerm Term,
		Rune? RangeEndpoint,
		CollatingElement? NamedEndpoint = null
	) {
		internal bool HasEndpoint => RangeEndpoint.HasValue || NamedEndpoint is not null;
	}
}
