using System.Buffers;
using System.Text;
using Icod.CommandFramework.RegularExpressions;
using Icod.Expressions.Internal.Parsing;
using Icod.Expressions.Internal.Text;

namespace Icod.Expressions.Internal.Matching;

/// <summary>A mandatory leading literal run, shared by ordinary and prepared searches.</summary>
internal sealed class LiteralPrefix(
	Rune[] values, bool complete, bool ignoreCase, IRegularExpressionCharacterClassProvider classes
) {
	internal int Length => values.Length;
	internal bool IsComplete { get; } = complete;

	internal static LiteralPrefix? Create(
		string pattern, int captureCount, RegularExpressionOptions options, IRegularExpressionCharacterClassProvider classes
	) {
		// Bounded searches charge every attempted start. LF alternatives can bypass the first branch.
		if ( options.MaximumMatchStates != int.MaxValue || ( options.NewlineIsAlternation && pattern.Contains( '\n' ) ) ) {
			return null;
		}

		if ( captureCount == 0 && TryGetPlainLiteral( pattern ) is { Length: > 0 } literal ) {
			return new( literal, true, options.IgnoreCase, classes );
		}
		var required = RequiredLiteralPrefixAnalyzer.Analyze( pattern );
		return required.Length == 0
			? null
			: new( required, false, options.IgnoreCase, classes )
		;
	}

	internal int Find( DecodedInput input, int firstStart, bool requireMatchAtStart, CancellationToken cancellationToken ) {
		var lastStart = input.Length - values.Length;
		if ( requireMatchAtStart ) {
			lastStart = Math.Min( firstStart, lastStart );
		}
		// A first-unit mismatch needs no inner loop. Both checks must reject
		// preserved bytes before asking the provider to compare scalars.
		var first = values[0];
		var rest = values.AsSpan( 1 );
		for ( var start = firstStart; start <= lastStart; start++ ) {
			cancellationToken.ThrowIfCancellationRequested();
			if ( !MatchesUnit( input, start, first, classes, ignoreCase ) ) { continue; }
			if ( MatchesAt( input, start + 1, rest, classes, ignoreCase, cancellationToken ) ) {
				return start;
			}
		}
		return -1;
	}

	internal static bool MatchesAt(
		DecodedInput input, int start, ReadOnlySpan<Rune> values, IRegularExpressionCharacterClassProvider classes,
		bool ignoreCase, CancellationToken cancellationToken
	) {
		for ( var offset = 0; offset < values.Length; offset++ ) {
			cancellationToken.ThrowIfCancellationRequested();
			if ( !MatchesUnit( input, start + offset, values[offset], classes, ignoreCase ) ) {
				return false;
			}
		}
		return true;
	}

	private static bool MatchesUnit( DecodedInput input, int position, Rune expected,
		IRegularExpressionCharacterClassProvider classes, bool ignoreCase ) =>
		!input.IsOpaque( position ) && classes.AreCharactersEqual( expected, input[position], ignoreCase );

	private static Rune[] TryGetPlainLiteral( string pattern ) {
		var values = new List<Rune>( pattern.Length );
		var index = 0;
		while ( index < pattern.Length ) {
			var status = Rune.DecodeFromUtf16( pattern.AsSpan( index ), out var value, out var consumed );
			if ( status != OperationStatus.Done || value.Value is '\\' or '.' or '[' or ']' or '*' or '^' or '$'
				or '(' or ')' or '{' or '}' or '?' or '+' or '|' ) {
				return [];
			}
			values.Add( value );
			index += consumed;
		}
		return [ .. values ];
	}
}
