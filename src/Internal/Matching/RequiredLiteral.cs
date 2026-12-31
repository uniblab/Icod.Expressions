using System.Text;
using Icod.CommandFramework.RegularExpressions;
using Icod.Expressions.Internal.Text;

namespace Icod.Expressions.Internal.Matching;

/// <summary>Necessary conditions for a match, derived before POSIX capture decoration.</summary>
internal readonly record struct SearchConstraints(
	RegexAssertionKind? Start, RegexAssertionKind? End, Rune[]? Suffix, bool SuffixIsWhole, RequiredLiteral? Literal,
	BracketRegexNode? LeadingBracket
) {
	internal static SearchConstraints Create( RegexNode expression, RegularExpressionOptions options,
		IRegularExpressionCharacterClassProvider classes, CancellationToken token ) {
		// Finite budgets charge attempted starts. Custom providers need not support
		// speculative comparisons during compilation or search.
		if ( options.MaximumMatchStates != int.MaxValue ||
			classes is not (PosixCLocaleRegularExpressionCharacterClassProvider or UnicodeRegularExpressionCharacterClassProvider
				or Posix.CUtf8CharacterClasses or Locales.Collation.LanguageCharacterClasses or Gnu.Utf8CharacterClasses) ) {
			return default;
		}

		// Only mandatory groups and sequences expose their outer edges. In
		// particular, an anchor in one alternative cannot constrain a sibling.
		var first = Edge( expression, 0, token );
		var start = first switch {
			AssertionRegexNode { Kind: RegexAssertionKind.BeginInput } anchor => anchor,
			AssertionRegexNode { Kind: RegexAssertionKind.BeginLine } anchor when !options.NewLineSensitive => anchor,
			_ => null
		};
		var end = Edge( expression, ^1, token ) switch {
			AssertionRegexNode { Kind: RegexAssertionKind.EndInput } anchor => anchor,
			AssertionRegexNode { Kind: RegexAssertionKind.EndLine } anchor when !options.NewLineSensitive => anchor,
			_ => null
		};
		var pastPrefix = false;
		List<Rune>? run = null;
		List<Rune>? longest = null;
		Visit( expression );
		// A fixed suffix needs one comparison, never a failure table. Keep a
		// different required run so a suffix hit cannot hide its absence.
		if ( end is not null && !pastPrefix ) {
			// This includes a bare end assertion, whose only match has width zero.
			return new( start?.Kind, end.Kind, run?.ToArray() ?? [], true, null, null );
		}
		var suffix = end is null ? null : run;
		var literal = longest is null || longest == suffix
			? null
			: new RequiredLiteral( longest.ToArray(), classes, options.IgnoreCase, token )
		;
		// The first iteration must consume the bracket at the candidate start.
		// Stop at optional bodies, alternatives and variable-width locale nodes.
		while ( first is RepeatRegexNode { Minimum: > 0 } repeat ) {
			first = Edge( repeat.Expression, 0, token );
		}
		return new( start?.Kind, end?.Kind, suffix?.ToArray(), false, literal, first as BracketRegexNode );

		void Visit( RegexNode node ) {
			token.ThrowIfCancellationRequested();
			// The first attempt already checks the leading literals at offset
			// zero after a mandatory start. Keep a final run adjacent to its end.
			if ( node == start || node == end ) { return; }
			switch ( node ) {
				case SequenceRegexNode sequence:
					foreach ( var child in sequence.Nodes ) { Visit( child ); }
					return;
				case GroupRegexNode group:
					Visit( group.Expression );
					return;
				case LiteralRegexNode literal:
					if ( pastPrefix || end is not null ) {
						(run ??= []).Add( literal.Value );
						if ( pastPrefix && ( longest is null || run.Count > longest.Count ) ) { longest = run; }
					}
					return;
			}

			pastPrefix = true;
			run = null;
			if ( node is RepeatRegexNode { Minimum: > 0 } repeat ) {
				// At least one iteration is required, but neither boundary can
				// join the body to an adjacent run across arbitrary iterations.
				var body = repeat.Expression;
				while ( body is RepeatRegexNode { Minimum: > 0 } nested ) {
					token.ThrowIfCancellationRequested();
					body = nested.Expression;
				}
				Visit( body );
				run = null;
			}
		}
	}

	private static RegexNode Edge( RegexNode node, Index index, CancellationToken token ) {
		while ( true ) {
			token.ThrowIfCancellationRequested();
			switch ( node ) {
				case SequenceRegexNode { Nodes.Count: > 0 } sequence:
					node = sequence.Nodes[index];
					break;
				case GroupRegexNode group:
					node = group.Expression;
					break;
				default:
					return node;
			}
		}
	}
}

/// <summary>A non-prefix literal run that every successful match must consume.</summary>
internal sealed class RequiredLiteral {
	private readonly Rune[] values;
	private readonly int[] fallback;
	private readonly IRegularExpressionCharacterClassProvider classes;
	private readonly bool ignoreCase;

	internal RequiredLiteral( Rune[] values, IRegularExpressionCharacterClassProvider classes, bool ignoreCase, CancellationToken token ) {
		this.values = values;
		this.classes = classes;
		this.ignoreCase = ignoreCase;
		// Knuth-Morris-Pratt failure links use the same scalar equality as the matcher.
		fallback = new int[values.Length];
		for ( var i = 1; i < values.Length; i++ ) {
			token.ThrowIfCancellationRequested();
			fallback[i] = Advance( fallback[i - 1], values[i], token );
		}
	}

	internal bool IsPresent( DecodedInput input, int start, CancellationToken token ) {
		if ( input.Length - start < values.Length ) { return false; }
		var matched = 0;
		for ( var i = start; i < input.Length; i++ ) {
			token.ThrowIfCancellationRequested();
			matched = input.IsOpaque( i ) ? 0 : Advance( matched, input[i], token );
			if ( matched == values.Length ) { return true; }
		}
		return false;
	}

	private int Advance( int matched, Rune value, CancellationToken token ) {
		while ( !classes.AreCharactersEqual( values[matched], value, ignoreCase ) ) {
			if ( matched == 0 ) { return 0; }
			token.ThrowIfCancellationRequested();
			matched = fallback[matched - 1];
		}
		return matched + 1;
	}
}
