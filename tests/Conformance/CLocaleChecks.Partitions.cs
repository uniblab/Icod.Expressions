using System.Text.Json;
using Icod.CommandFramework.RegularExpressions;

namespace Icod.Expressions.Conformance;

internal sealed partial class CLocaleChecks {
	private readonly record struct Term( string Atom, string Quantifier, int Minimum, int Maximum ) {
		internal string Group( bool extended ) {
			if ( extended ) {
				return String.Concat( "(", Atom, Quantifier, ")" );
			}
			var bounds = Quantifier.Replace( "{", @"\{" ).Replace( "}", @"\}" );
			return String.Concat( @"\(", Atom, bounds, @"\)" );
		}

		internal bool Fits( ReadOnlySpan<char> segment, bool fold, bool lines ) {
			if ( segment.Length < Minimum || segment.Length > Maximum ) {
				return false;
			}
			foreach ( var original in segment ) {
				var c = fold ? Char.ToLowerInvariant( original ) : original;
				var allowed = Atom switch {
					"a" => c == 'a',
					"b" => c == 'b',
					"." => !lines || c != '\n',
					"[ab]" => c is 'a' or 'b',
					"[^b]" => c != 'b' && ( !lines || c != '\n' ),
					"[[:alpha:]]" => Char.IsAsciiLetter( c ),
					_ => throw new InvalidOperationException( Atom )
				};
				if ( !allowed ) {
					return false;
				}
			}
			return true;
		}
	}

	private readonly record struct Partition( int Start, int Split, int End ) {
		internal bool AgreesWith( RegularExpressionMatch? match, string input ) =>
			match is { Captures.Count: 2 } && match.Index == Start && match.Length == End - Start
			&& match.Value == input[Start..End]
			&& match.Captures[0] == new RegularExpressionCapture( true, Start, Split - Start, input[Start..Split] )
			&& match.Captures[1] == new RegularExpressionCapture( true, Split, End - Split, input[Split..End] );
	}

	// XBD 9.1. With two adjacent greedy groups the earliest start wins,
	// then the longest whole match, then the longest first subexpression.
	private static Partition? Select( Term first, Term second, string input, bool anchors, bool fold, bool lines ) {
		for ( var start = 0; start <= input.Length; start++ ) {
			if ( anchors && start != 0 && !( lines && input[start - 1] == '\n' ) ) {
				continue;
			}
			for ( var end = input.Length; end >= start; end-- ) {
				if ( anchors && end != input.Length && !( lines && input[end] == '\n' ) ) {
					continue;
				}
				for ( var split = end; split >= start; split-- ) {
					if ( first.Fits( input.AsSpan( start, split - start ), fold, lines ) &&
						second.Fits( input.AsSpan( split, end - split ), fold, lines ) ) {
						return new( start, split, end );
					}
				}
			}
		}
		return null;
	}

	internal static int CheckPartitions( bool fold, bool lines, bool exhaustive ) {
		string[] atoms = ["a", ".", "[^b]"];
		string[] inputs = ["", "a", "b", "aa", "aB", "\n", "\na", "a\nB", "aa\nbb"];
		if ( exhaustive ) {
			atoms = [..atoms, "b", "[ab]", "[[:alpha:]]"];
			inputs = [..inputs, "ab", "ba", "bb", "aaa", "aab", "aba", "abb", "baa", "bab", "bba", "bbb",
				"A", "BA", "ABC", "1", "a1b", "a\n", "b\na"];
		}
		Term[] terms = atoms.SelectMany( atom => new Term[] {
			new( atom, "", 1, 1 ), new( atom, "*", 0, Int32.MaxValue ),
			new( atom, "{0,1}", 0, 1 ), new( atom, "{1,2}", 1, 2 )
		} ).ToArray();
		var bre = new CLocaleChecks( false, fold );
		var ere = new CLocaleChecks( true, fold );
		var pairs = 0;
		foreach ( var first in terms ) {
			foreach ( var second in terms ) {
				foreach ( var anchors in new[] { false, true } ) {
					string Pattern( bool extended ) => String.Concat( anchors ? "^" : "", first.Group( extended ),
						second.Group( extended ), anchors ? "$" : "" );
					var basicPattern = Pattern( false );
					var extendedPattern = Pattern( true );
					var basicExpression = bre.Compile( basicPattern, lines );
					var extendedExpression = ere.Compile( extendedPattern, lines );
					foreach ( var input in inputs ) {
						var expected = Select( first, second, input, anchors, fold, lines );
						Check( basicExpression.Match( input ), basicPattern, input, expected );
						Check( extendedExpression.Match( input ), extendedPattern, input, expected );
						pairs++;
					}
				}
			}
		}
		return pairs;

		void Check( RegularExpressionMatchResult result, string pattern, string input, Partition? expected ) {
			if ( !result.IsSuccess || !( expected?.AgreesWith( result.Match, input ) ?? !result.IsMatch ) ) {
				throw new InvalidOperationException(
					$"{pattern} on {JsonSerializer.Serialize( input )} with IgnoreCase={fold}, NewLineSensitive={lines} expected {expected?.ToString() ?? "no match"}, got {JsonSerializer.Serialize( result )}." );
			}
		}
	}
}
