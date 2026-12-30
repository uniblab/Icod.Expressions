namespace Icod.Expressions.Tests.Locales;

// A finite set of literal shapes for the leftmost-search comparisons.
// The model scans original scalar positions. It has no dependency on the
// engine's classifier, parser, search optimizations or native observations.
internal sealed record GnuLocaleLinePattern( int Literal, bool Begin = true, bool End = true, bool Group = false, bool Digit = false ) {
	internal static GnuLocaleLinePattern? For( string pattern ) => pattern switch {
		"^i$" => new( 'i' ),
		"^İ$" => new( 'İ' ),
		"^I$" => new( 'I' ),
		"^ı$" => new( 'ı' ),
		"^(i)$" => new( 'i', Group: true ),
		"^(ı)$" => new( 'ı', Group: true ),
		@"^(i)\1$" => new( 'i', Group: true, Digit: true ),
		"^i" => new( 'i', End: false ),
		"i$" => new( 'i', Begin: false ),
		"i" => new( 'i', Begin: false, End: false ),
		_ => null
	};

	private static int Upper( int value, bool turkish ) => value switch {
		'i' => turkish ? 'İ' : 'I',
		'ı' => 'I',
		_ => value
	};

	internal int[][] Expected( int[] units, int[] offsets, bool fold, string language, string syntax,
		int flags, int start, bool exact ) {
		var turkish = language == "tr_TR";
		var newline = (flags & 4) != 0;
		var literalDigit = syntax is "Awk" or "PosixMinimalExtended";
		bool Equal( int a, int b ) => a == b || (fold && Upper( a, turkish ) == Upper( b, turkish ));

		for ( var position = start; position < units.Length; position++ ) {
			if ( exact && position != start ) { break; }
			if ( Begin && !(position == 0 ? (flags & 1) == 0 : newline && units[position - 1] == '\n') ) { continue; }
			if ( !Equal( Literal, units[position] ) ) { continue; }
			var end = position + 1;
			if ( Digit ) {
				if ( end == units.Length || !(literalDigit ? units[end] == '1' : Equal( units[position], units[end] )) ) { continue; }
				end++;
			}
			if ( End && !(end == units.Length ? (flags & 2) == 0 : newline && units[end] == '\n') ) { continue; }
			int[] whole = [offsets[position], offsets[end]];
			return Group ? [whole, [offsets[position], offsets[position + 1]]] : [whole];
		}
		return [];
	}
}
