using System.Text;

namespace Icod.Expressions.Conformance;

internal static class CollatingNameCases {
	internal static readonly int[] AsciiNames = Enumerable.Range( 1, 127 ).ToArray();
	internal static readonly int[] CompactNames = [1, 9, 10, 13, 32, 45, 46, 48, 57, 58, 61, 65, 90, 91, 92, 93, 94, 97, 122, 126, 127];
	internal static readonly int[] Scalars = [..BracketDomainCases.Scalars, 0xfffd];
	internal static string Term( int name, bool equivalence ) {
		var delimiter = equivalence ? "=" : ".";
		return String.Concat( "[", delimiter, new Rune( name ).ToString(), delimiter, "]" );
	}
	internal static string Body( int name, bool equivalence, bool negated ) => String.Concat( negated ? "[^" : "[", Term( name, equivalence ), "]" );
	internal static string Pattern( int name, bool equivalence, bool negated, bool bareGroups, string prefix = "", string suffix = "" ) =>
		Wrap( Body( name, equivalence, negated ), bareGroups, prefix, suffix );
	internal static string Wrap( string body, bool bareGroups, string prefix = "", string suffix = "" ) =>
		String.Concat( "^", prefix, bareGroups ? "(" : @"\(", body, bareGroups ? ")" : @"\)", suffix, "$" );
	internal static int[][] Expected( int name, int value, bool negated, bool folded, bool suppress, bool utf8 = false, bool newline = false, int width = 1, int prefix = 0, int suffix = 0 ) {
		var member = value >= 0 && BracketDomainCases.Counterparts( value, folded, utf8 ).Contains( name );
		if ( member == negated || negated && newline && value == 10 ) { return []; }
		return Spans( width, suppress, prefix, suffix );
	}
	internal static int[][] Spans( int width, bool suppress, int prefix = 0, int suffix = 0 ) => suppress
		? [[0, prefix + width + suffix]] : [[0, prefix + width + suffix], [prefix, prefix + width]];
}
