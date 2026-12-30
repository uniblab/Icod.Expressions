using System.Text;
using Icod.CommandFramework.RegularExpressions;
using Icod.Expressions.Internal.Text;

namespace Icod.Expressions.Internal.Matching;

/// <summary>A non-prefix literal run that every successful match must consume.</summary>
internal sealed class RequiredLiteral {
	private readonly Rune[] values;
	private readonly int[] fallback;
	private readonly IRegularExpressionCharacterClassProvider classes;
	private readonly bool ignoreCase;

	private RequiredLiteral( Rune[] values, IRegularExpressionCharacterClassProvider classes, bool ignoreCase, CancellationToken token ) {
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

	internal static RequiredLiteral? Create( RegexNode expression, RegularExpressionOptions options,
		IRegularExpressionCharacterClassProvider classes, CancellationToken token ) {
		// Finite budgets charge attempted starts. Custom providers need not support
		// speculative comparisons between pattern scalars during compilation.
		if ( options.MaximumMatchStates != int.MaxValue ||
			classes is not (PosixCLocaleRegularExpressionCharacterClassProvider or UnicodeRegularExpressionCharacterClassProvider
				or Posix.CUtf8CharacterClasses or Locales.Collation.LanguageCharacterClasses or Gnu.Utf8CharacterClasses) ) {
			return null;
		}

		// Use the parsed tree before POSIX capture decoration. Only sequences and
		// mandatory groups preserve adjacency. Never take a literal from one alternative.
		var pastPrefix = false;
		List<Rune>? run = null;
		List<Rune>? longest = null;
		Visit( expression );
		return longest is null ? null : new( longest.ToArray(), classes, options.IgnoreCase, token );

		void Visit( RegexNode node ) {
			token.ThrowIfCancellationRequested();
			switch ( node ) {
				case SequenceRegexNode sequence:
					foreach ( var child in sequence.Nodes ) { Visit( child ); }
					return;
				case GroupRegexNode group:
					Visit( group.Expression );
					return;
				case LiteralRegexNode literal:
					if ( pastPrefix ) {
						(run ??= []).Add( literal.Value );
						if ( longest is null || run.Count > longest.Count ) { longest = run; }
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
