using System.Text;

namespace Icod.Expressions.Conformance;

internal sealed record AnchorSearchCase( string Id, bool Begin, bool End, string Atom ) {
	internal string Pattern( bool bareGroups ) {
		var body = ( Begin ? "^" : "" ) + Atom + ( End ? "$" : "" );
		return bareGroups ? $"({body})" : $@"\({body}\)";
	}
	internal int[][] Expected( int[] units, int start, bool exact, int flags, bool newline, bool folded, bool suppress,
		bool dotNull, bool dotSeparator, bool negatedSeparator = true, int separator = 10 ) {
		for ( var position = start; position <= units.Length; position++ ) {
			if ( exact && position != start ) { break; }
			if ( Begin && !( position == 0 && ( flags & 1 ) == 0 || newline && position > 0 && units[position - 1] == separator ) ) { continue; }
			var length = Atom.Length == 0 ? 0 : 1;
			if ( length != 0 ) {
				if ( position == units.Length ) { continue; }
				var value = units[position];
				var matches = Atom switch {
					"." => ( dotNull || value != 0 ) && ( dotSeparator || value != separator ),
					"a" => value == 97 || folded && value == 65,
					"[^a]" => value != 97 && !( folded && value == 65 ) && ( negatedSeparator || value != separator ),
					"[$^]" => value is 36 or 94,
					_ => throw new InvalidOperationException( $"Unknown anchor atom {Atom}." )
				};
				if ( !matches ) { continue; }
			}
			var end = position + length;
			if ( End && !( end == units.Length && ( flags & 2 ) == 0 || newline && end < units.Length && units[end] == separator ) ) { continue; }
			return suppress ? [[position, end]] : [[position, end], [position, end]];
		}
		return [];
	}
}

// Explicit single-atom languages and boundary predicates. The model does not
// invoke the parser, matcher, character classifier or native observations.
internal static class AnchorSearchCases {
	internal static readonly AnchorSearchCase[] All = [
		new( "begin-empty", true, false, "" ), new( "end-empty", false, true, "" ), new( "empty-line", true, true, "" ),
		new( "begin-dot", true, false, "." ), new( "end-dot", false, true, "." ), new( "line-dot", true, true, "." ),
		new( "begin-literal", true, false, "a" ), new( "end-literal", false, true, "a" ), new( "line-literal", true, true, "a" ),
		new( "begin-negated", true, false, "[^a]" ), new( "end-negated", false, true, "[^a]" ), new( "line-negated", true, true, "[^a]" ),
		new( "literal-anchors", false, false, "[$^]" )
	];
	internal static readonly byte[][] Subjects = new[] {
		"", "a", "A", "\n", "\n\n", "a\n", "a\nb", "\na\n", "\r\na\r\n", "x\na\nA\n", "a\0\nb", "\u00ff\na\n\u0080", "^$\n^$", "a\n\nb"
	}.Select( Encoding.Latin1.GetBytes ).ToArray();
	internal static int[][] Project( int[][] spans, int[] offsets ) => spans.Select( pair => new[] { offsets[pair[0]], offsets[pair[1]] } ).ToArray();
}
