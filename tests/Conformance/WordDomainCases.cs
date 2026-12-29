using System.Text;

namespace Icod.Expressions.Conformance;

internal sealed record WordDomainCase( char Token, string Context ) {
	internal string Id => String.Concat( Context, "-", Token switch { '`' => "begin-input", '\'' => "end-input", '<' => "begin-word", '>' => "end-word", _ => Token.ToString() } );
	internal bool IsClass => Context is "class" or "quoted";
	internal int GroupOffset => Context.StartsWith( "after-", StringComparison.Ordinal ) || Context.StartsWith( "literal", StringComparison.Ordinal ) ? 1 : 0;
	internal string Group( CByteProfile profile, string body ) => profile.BareGroups ? $"({body})" : $@"\({body}\)";
	internal string Pattern( CByteProfile profile ) {
		var escape = String.Concat( "\\", Token );
		var dot = Group( profile, "." );
		var body = Context switch {
			"class" or "quoted" => Group( profile, escape ),
			"end" => dot + escape,
			"after-word" => "a" + escape + dot,
			"after-space" => " " + escape + dot,
			"before-word" => dot + escape + "a",
			"before-space" => dot + escape + " ",
			_ => escape + dot
		};
		return "^" + body + "$";
	}
	internal string Text( int scalar ) {
		var value = new Rune( scalar ).ToString();
		return Context switch {
			"after-word" => "a" + value, "after-space" => " " + value,
			"before-word" => value + "a", "before-space" => value + " ",
			"literal" => Token + value, "literal-case" => (char)( Token ^ 0x20 ) + value,
			_ => value
		};
	}
	internal byte[] Template => Encoding.Latin1.GetBytes( Text( 0 ) );
	internal byte[] Selectors => Template.Length == 1 ? [1] : GroupOffset == 0 ? [1, 0] : [0, 1];
	internal byte[] Input( byte value ) => Encoding.Latin1.GetBytes( Text( value ) );
	internal bool Matches( CByteProfile profile, int scalar, bool folded ) {
		var enabled = WordDomainCases.Enabled( profile );
		if ( IsClass ) {
			if ( !enabled || Context == "quoted" ) { return WordDomainCases.Literal( scalar, Token, folded ); }
			return Token switch { 'w' => WordDomainCases.Word( scalar ), 'W' => !WordDomainCases.Word( scalar ), 's' => WordDomainCases.Space( scalar ), 'S' => !WordDomainCases.Space( scalar ), _ => throw new InvalidOperationException() };
		}
		if ( !( profile.DotNull || scalar != 0 ) || !( profile.DotLf || scalar != 10 ) ) { return false; }
		if ( Context.StartsWith( "literal", StringComparison.Ordinal ) ) {
			return !enabled && WordDomainCases.Literal( Context == "literal-case" ? Token ^ 0x20 : Token, Token, folded );
		}
		if ( !enabled ) { return false; }
		var valueWord = WordDomainCases.Word( scalar );
		var previous = Context switch { "end" or "before-word" or "before-space" => valueWord, "after-word" => true, _ => false };
		var current = Context switch { "start" or "after-word" or "after-space" => valueWord, "before-word" => true, _ => false };
		return WordDomainCases.Assertion( Token, previous, current, Context == "start", Context == "end" );
	}
	internal int[][] Expected( CByteProfile profile, int scalar, bool folded, bool suppress, int width = 1, bool native = false ) {
		// Pinned regcomp leaves quoted lowercase bytes uncanonicalized while the
		// C-locale RE_ICASE input path uppercases them. Preserve that raw observation.
		if ( native && folded && Token is >= 'a' and <= 'z' && ( Context == "quoted" || !WordDomainCases.Enabled( profile ) ) ) { return []; }
		if ( !Matches( profile, scalar, folded ) ) { return []; }
		var length = Text( 0 ).Length - 1 + width;
		return suppress ? [[0, length]] : [[0, length], [GroupOffset, GroupOffset + width]];
	}
}

// ASCII predicates and context truth tables, independent of engine classifiers.
internal static class WordDomainCases {
	internal static readonly char[] Assertions = ['b', 'B', '<', '>', '`', '\''];
	internal static readonly char[] Escapes = ['w', 'W', 's', 'S', ..Assertions];
	internal static readonly int[] Scalars = [0, 10, 32, 49, 65, 66, 81, 95, 97, 98, 113, 115, 119, 233, 0x2003, 0x1f600, 0xf00ff];
	internal static readonly WordDomainCase[] All = [
		..new[] { 'w', 'W', 's', 'S' }.Select( token => new WordDomainCase( token, "class" ) ),
		..Assertions.SelectMany( token => new[] { "start", "end", "after-word", "after-space", "before-word", "before-space", "literal" }.Select( context => new WordDomainCase( token, context ) ) ),
		new( 'b', "literal-case" ), new( 'B', "literal-case" ),
		new( 'q', "quoted" ), new( 'Q', "quoted" )
	];
	internal static bool Enabled( CByteProfile profile ) => profile.Name is not ("Awk" or "PosixAwk");
	internal static bool Word( int value ) => value is >= 65 and <= 90 or >= 97 and <= 122 or >= 48 and <= 57 or 95;
	internal static bool Space( int value ) => value is 32 or >= 9 and <= 13;
	internal static bool Literal( int value, char token, bool folded ) => value == token || folded && value is >= 0 and < 128 && CByteDomainCases.Letter( (byte)value ) && ( value ^ 0x20 ) == token;
	internal static bool Assertion( char token, bool previous, bool current, bool begin, bool end ) => token switch {
		'b' => previous != current, 'B' => previous == current, '<' => !previous && current, '>' => previous && !current,
		'`' => begin, '\'' => end, _ => throw new ArgumentOutOfRangeException( nameof( token ) )
	};
}
