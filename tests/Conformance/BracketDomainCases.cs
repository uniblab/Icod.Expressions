using System.Text;
using Icod.CommandFramework.RegularExpressions;

namespace Icod.Expressions.Conformance;

internal sealed record BracketDomainSet( int[] Literals, (int Start, int End)[] Ranges, bool Tail = false );

internal sealed record BracketDomainCase( string Name, string Content, bool Negated ) {
	internal string Id => ( Negated ? "not-" : "" ) + Name;
	internal string Pattern( bool bareGroups, string prefix = "", string suffix = "" ) => "^" + prefix + ( bareGroups ? "(" : @"\(" ) + "[" + ( Negated ? "^" : "" ) + Content + "]" + ( bareGroups ? ")" : @"\)" ) + suffix + "$";
	internal BracketDomainSet Set( bool quoted ) => Name switch {
		"closer" => new( [93], [] ), "hyphen" => new( [45], [] ), "opener" => new( [91], [] ), "caret" => new( [97, 94], [] ),
		"backslash" or "quote-backslash" => new( [92], [] ),
		"quote-closer" => quoted ? new( [93], [] ) : new( [92], [], true ),
		"quote-opener" => new( quoted ? [91] : [92, 91], [] ),
		"quote-caret" => new( quoted ? [94] : [92, 94], [] ),
		"quote-hyphen" => new( quoted ? [45] : [92, 45], [] ),
		"quote-letter" => new( quoted ? [97] : [92, 97], [] ),
		"quote-n" => new( quoted ? [110] : [92, 110], [] ),
		"quote-w" => new( quoted ? [119] : [92, 119], [] ),
		"quote-digit" => new( quoted ? [49] : [92, 49], [] ),
		"quote-lf" => new( quoted ? [10] : [92, 10], [] ),
		"nested-class" => quoted ? new( [91, 58, 100, 105, 103, 116], [], true ) : new( [92], [(48, 57)] ),
		"nested-symbol" => quoted ? new( [91, 46, 97], [], true ) : new( [92, 97], [] ),
		"nested-equivalence" => quoted ? new( [91, 61, 97], [], true ) : new( [92, 97], [] ),
		"quote-middle-hyphen" => quoted ? new( [97, 45, 99], [] ) : new( [97], [(92, 99)] ),
		"quote-range-start" => new( quoted ? [] : [92], [(97, 99)] ),
		"quote-range-end" => quoted ? new( [], [(97, 99)] ) : new( [99], [(97, 92)] ),
		"mixed-range" => new( [], [(65, 122)] ), "crossed-range" => new( [], [(90, 97)] ), "reverse-range" => new( [], [(97, 90)] ),
		"high-middle" => new( [], [(90, 128)] ), "high-boundary" => new( [], [(127, 129)] ), "high-final" => new( [], [(253, 255)] ), "high-full" => new( [], [(128, 255)] ),
		"literal-high" => new( [128, 255], [] ), "lf" => new( [10], [] ), "mixed-lf" => new( [97, 10], [] ),
		_ => throw new ArgumentOutOfRangeException( nameof( Name ) )
	};
	internal RegularExpressionDiagnosticCode? Error( bool quoted, bool folded, bool strict, bool emptyRanges = false ) {
		if ( quoted && Name == "backslash" ) { return RegularExpressionDiagnosticCode.UnterminatedBracketExpression; }
		foreach ( var range in Set( quoted ).Ranges ) {
			var start = !strict && folded ? BracketDomainCases.Upper( range.Start ) : range.Start;
			var end = !strict && folded ? BracketDomainCases.Upper( range.End ) : range.End;
			if ( start > end && !emptyRanges ) { return RegularExpressionDiagnosticCode.InvalidRange; }
		}
		return null;
	}
	internal byte[] Template( bool quoted ) => Set( quoted ).Tail ? [0, 93] : [0];
	internal byte[] Selectors( bool quoted ) => Set( quoted ).Tail ? [1, 0] : [1];
	internal byte[] Input( byte value, bool quoted ) => Set( quoted ).Tail ? [value, 93] : [value];
	internal string Text( int scalar, bool quoted ) => new Rune( scalar ).ToString() + ( Set( quoted ).Tail ? "]" : "" );
	internal int[][] Expected( int scalar, bool quoted, bool folded, bool suppress, bool strict = false, bool utf8Locale = false, bool newline = false, int width = 1, int prefix = 0, int suffix = 0 ) {
		var set = Set( quoted );
		bool Contains( int value ) => set.Literals.Contains( value ) || set.Ranges.Any( range => range.Start <= value && value <= range.End );
		var member = strict ? BracketDomainCases.Counterparts( scalar, folded, utf8Locale ).Any( Contains )
			: set.Literals.Any( value => ( folded ? BracketDomainCases.Upper( value ) : value ) == ( folded ? BracketDomainCases.Upper( scalar ) : scalar ) ) || set.Ranges.Any( range => ( folded ? BracketDomainCases.Upper( range.Start ) : range.Start ) <= ( folded ? BracketDomainCases.Upper( scalar ) : scalar ) && ( folded ? BracketDomainCases.Upper( scalar ) : scalar ) <= ( folded ? BracketDomainCases.Upper( range.End ) : range.End ) );
		if ( Negated == member || Negated && newline && scalar == 10 ) { return []; }
		var length = width + ( set.Tail ? 1 : 0 );
		return suppress ? [[0, prefix + length + suffix]] : [[0, prefix + length + suffix], [prefix, prefix + length]];
	}
}

// Explicit bracket contents and their sets. Profile quoting and folded-range
// rules are reviewed separately; no engine parser or classifier supplies them.
internal static class BracketDomainCases {
	private static readonly (string Name, string Content)[] Definitions = [
		("closer", "]"), ("hyphen", "-"), ("opener", "["), ("caret", "a^"), ("backslash", @"\"),
		("quote-closer", @"\]"), ("quote-opener", @"\["), ("quote-caret", @"\^"), ("quote-hyphen", @"\-"),
		("quote-letter", @"\a"), ("quote-n", @"\n"), ("quote-w", @"\w"), ("quote-digit", @"\1"), ("quote-backslash", @"\\"), ("quote-lf", "\\\n"),
		("nested-class", @"\[:digit:]"), ("nested-symbol", @"\[.a.]"), ("nested-equivalence", @"\[=a=]"),
		("quote-middle-hyphen", @"a\-c"), ("quote-range-start", @"\a-c"), ("quote-range-end", @"a-\c"),
		("mixed-range", "A-z"), ("crossed-range", "Z-a"), ("reverse-range", "a-Z"),
		("high-middle", "Z-\u0080"), ("high-boundary", "\u007f-\u0081"), ("high-final", "\u00fd-\u00ff"), ("high-full", "\u0080-\u00ff"), ("literal-high", "\u0080\u00ff"), ("lf", "\n"), ("mixed-lf", "a\n")
	];
	internal static readonly BracketDomainCase[] All = Definitions.SelectMany( item => new[] { false, true }.Select( negated => new BracketDomainCase( item.Name, item.Content, negated ) ) ).ToArray();
	internal static readonly int[] Scalars = [0, 9, 10, 32, 36, 45, 46, 48, 49, 57, 58, 61, 65, 67, 73, 75, 78, 83, 90, 91, 92, 93, 94, 95, 96, 97, 99, 100, 103, 105, 107, 110, 115, 116, 119, 122, 127, 128, 129, 233, 201, 253, 221, 254, 222, 255, 0x178, 0x130, 0x131, 0x17f, 0x212a, 0xb5, 0x39c, 0x3bc, 0xdf, 0x1e9e, 0x1f600, 0xf00ff];
	internal static bool Quoted( string name ) => name is "Awk" or "GnuAwk" or "PosixAwk";
	internal static int Upper( int value ) => value is >= 97 and <= 122 ? value - 32 : value;
	internal static int[] Counterparts( int value, bool folded, bool utf8 ) {
		if ( !folded ) { return [value]; }
		if ( utf8 ) {
			if ( value is 73 or 105 or 0x130 or 0x131 ) { return [73, 105, 0x130, 0x131]; }
			if ( value is 75 or 107 or 0x212a ) { return [75, 107, 0x212a]; }
			if ( value is 83 or 115 or 0x17f ) { return [83, 115, 0x17f]; }
			if ( value is 255 or 0x178 ) { return [255, 0x178]; }
			if ( value is 0xb5 or 0x39c or 0x3bc ) { return [0xb5, 0x39c, 0x3bc]; }
			if ( value is 0xdf or 0x1e9e ) { return [0xdf, 0x1e9e]; }
			if ( value is >= 0xc0 and <= 0xd6 or >= 0xd8 and <= 0xde ) { return [value, value + 32]; }
			if ( value is >= 0xe0 and <= 0xf6 or >= 0xf8 and <= 0xfe ) { return [value, value - 32]; }
		}
		return value is >= 65 and <= 90 or >= 97 and <= 122 ? [value, value ^ 32] : [value];
	}
}
