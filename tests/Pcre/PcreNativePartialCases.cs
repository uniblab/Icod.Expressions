using System.Globalization;
using System.Text;

namespace Icod.Expressions.Tests.Pcre;

internal sealed record PcreNativePartialCase( string Id, string Pattern, string Subject,
	uint Start8 = 0, uint Start16 = 0, int Defaults = 0, int Mask = 0, uint Flags = 0, uint Extras = 0,
	uint Limit = 1_000_000, uint Depth = 1024, uint Heap = 65536,
	string? Pattern8 = null, string? Pattern16 = null, string? Subject8 = null, string? Subject16 = null ) {
	internal string PatternHex( int profile ) => ( profile < 2 ? Pattern8 : Pattern16 ) ?? Hex( Pattern, profile );
	internal string SubjectHex( int profile ) => ( profile < 2 ? Subject8 : Subject16 ) ?? Hex( Subject, profile );
	internal uint Start( int profile ) => profile < 2 ? Start8 : Start16;
	internal static string Hex( string text, int profile ) => profile < 2 ? Convert.ToHexString( new UTF8Encoding( false, true ).GetBytes( text ) )
		: String.Concat( text.Select( unit => ( (int)unit ).ToString( "X4", CultureInfo.InvariantCulture ) ) );
}
internal sealed record PcreNativePartialQuery( PcreNativePartialCase Case, int Profile, uint Jit, int Partial, int Defaults, int Mask ) {
	internal string Key => String.Join( "|", Case.Id, Profile.ToString( CultureInfo.InvariantCulture ), Jit.ToString( CultureInfo.InvariantCulture ),
		Defaults.ToString( CultureInfo.InvariantCulture ), Mask.ToString( CultureInfo.InvariantCulture ), Partial.ToString( CultureInfo.InvariantCulture ) );
	internal string Input => String.Join( "|", Key, Empty( Case.PatternHex( Profile ) ), Empty( Case.SubjectHex( Profile ) ),
		Case.Start( Profile ).ToString( CultureInfo.InvariantCulture ), Case.Limit.ToString( CultureInfo.InvariantCulture ),
		Case.Depth.ToString( CultureInfo.InvariantCulture ), Case.Heap.ToString( CultureInfo.InvariantCulture ),
		Case.Flags.ToString( CultureInfo.InvariantCulture ), Case.Extras.ToString( CultureInfo.InvariantCulture ) );
	internal ushort[] Pattern => Units( Case.PatternHex( Profile ) );
	internal ushort[] Subject => Units( Case.SubjectHex( Profile ) );
	private static string Empty( string hex ) => hex.Length == 0 ? "-" : hex;
	private ushort[] Units( string hex ) {
		var digits = Profile < 2 ? 2 : 4;
		return Enumerable.Range( 0, hex.Length / digits ).Select( index => UInt16.Parse( hex.AsSpan( index * digits, digits ), NumberStyles.HexNumber, CultureInfo.InvariantCulture ) ).ToArray();
	}
}

internal static class PcreNativePartialCases {
	internal static IReadOnlyList<PcreNativePartialCase> All { get; } = new PcreNativePartialCase[] {
		new( "literal-short", "abc", "ab" ), new( "literal-full", "abc", "abc" ), new( "literal-miss", "abc", "ax" ),
		new( "literal-empty", "a", "" ), new( "empty-source", "", "" ),
		new( "soft-alternative", "abc|a", "ab" ), new( "complete-first", "a|abc", "ab" ),
		new( "later-complete", "abc|b", "ab" ), new( "earliest-partial", @"123\w+X|dogY", "abc123dog" ),
		new( "greedy", "ab+", "ab" ), new( "lazy", "ab+?", "ab" ), new( "optional", "ab?", "a" ),
		new( "possessive", "ab++", "ab" ), new( "atomic", "(?>ab+)c", "ab" ),
		new( "empty-greedy", "a*", "" ), new( "empty-lazy", "a*?", "" ), new( "empty-alternative", "|a", "" ),
		new( "anchor-dollar", "a$", "a" ), new( "anchor-z", @"a\z", "a" ), new( "anchor-Z", @"a\Z", "a" ),
		new( "boundary", @"a\b", "a" ), new( "nonboundary", @"a\B", "a" ),
		new( "captures-partial", "(?<x>a)(b)?c", "ab" ), new( "captures-full", "(?<x>a)(b)?c", "ac" ),
		new( "backreference", @"(?<x>ab)\k<x>", "aba" ), new( "lookahead", "a(?=bc)", "ab" ),
		new( "lookbehind", "(?<=abc)de", "xabcd" ), new( "empty-behind", "(?<!a)b", "" ),
		new( "call", "(?(DEFINE)(?<x>abc))(?&x)", "ab" ),
		new( "condition", "(a)?(?(1)bc|de)", "ab" ),
		new( "reset-partial", @"abc\K123", "xabc12" ), new( "reset-full", @"abc\K123", "xabc123" ),
		new( "assertion-reset", @"(?=a\K)", "a", Extras: 0x40 ),
		new( "binary-mark", "(*MARK:a\0b)ab", "a" ),
		new( "mark-partial", "(*MARK:P)(a)b", "a" ), new( "mark-full", "(*MARK:M)(a)b", "ab" ),
		new( "mark-fail", "(*NO_START_OPT)(*MARK:N)abc", "ax" ),
		new( "mark-soft-path", "(*MARK:P)abc|(*MARK:M)a", "ab" ),
		new( "unicode-mark", "(*MARK:é😀)ab", "a" ),
		new( "commit", "a(*COMMIT)bc|a", "ab" ), new( "prune", "a(*PRUNE)bc|a", "ab" ),
		new( "skip", "a(*MARK:S)(*SKIP:S)bc|b", "ab" ), new( "then", "a(*THEN)bc|a", "ab" ),
		new( "accept", "a(*ACCEPT)bc", "a" ),
		new( "newline", @"(*CRLF)\RZ", "\r" ), new( "grapheme", @"(\X)", "a" ),
		new( "start-later", "abc", "xab", Start8: 1, Start16: 1 ),
		new( "start-end", "abc", "xab", Start8: 3, Start16: 3 ),
		new( "start-outside", "abc", "xab", Start8: 4, Start16: 4 ),
		new( "start-split", "ab", "😀a", Start8: 1, Start16: 1 ),
		new( "supplementary", "😀X", "z😀", Start8: 1, Start16: 1 ),
		new( "literal-mode", "a+b", "za+", Flags: 0x02000000 ),
		new( "literal-utf", "KΣX", "Kς", Flags: 0x02000008 ),
		new( "literal-restricted", "KΣX", "Kς", Flags: 0x02000008, Extras: 0x80 ),
		new( "literal-firstline", "abc", "\nab", Flags: 0x02000100 ),
		new( "literal-firstline-offset", "abc", "\nab", Start8: 1, Start16: 1, Flags: 0x02000100 ),
		new( "literal-noopt", "a+b", "za+", Flags: 0x02010000 ),
		new( "literal-source-text", "(*UTF)X", "(*UTF)", Flags: 0x02000000 ),
		new( "literal-reset-text", @"a\Kb", @"a\K", Flags: 0x02000000 ),
		new( "literal-conflict", "a", "a", Flags: 0x02020000 ),
		new( "malformed-source", "a(", "a" ),
		new( "invalid-pattern", "", "a", Pattern8: "FF", Pattern16: "D800" ),
		new( "invalid-subject", "a", "", Subject8: "FF", Subject16: "D800" ),
		new( "truncated-subject", ".", "", Subject8: "F09F98", Subject16: "D83D" ),
		new( "bad-continuation", ".", "", Subject8: "C361", Subject16: "D8000061" ),
		new( "low-surrogate", ".", "", Subject8: "80", Subject16: "DC00" ),
		new( "match-limit", "(*NO_START_OPT)(*NO_AUTO_POSSESS)(a+)+b", "aaaaax", Limit: 1 ),
		new( "depth-limit", "(*NO_START_OPT)(a)(b)c", "ab", Depth: 1 ),
		new( "heap-limit", "(*NO_START_OPT)(?<x>a(?&x)?b)", new string( 'a', 64 ), Heap: 1 ),
		new( "nojit-source", "(*NO_JIT)abc|a", "ab" ),
		new( "no-start-source", "(*NO_START_OPT)abc|a", "ab" ),
		new( "policy", "a*", "a" )
	};
	internal static IEnumerable<PcreNativePartialQuery> Queries() {
		foreach ( var item in All ) {
			foreach ( var profile in Enumerable.Range( 0, 4 ) ) {
				foreach ( var jit in new uint[] { 0, 1, 7 } ) {
					foreach ( var partial in Enumerable.Range( 0, 4 ) ) { yield return new( item, profile, jit, partial, item.Defaults, item.Mask ); }
				}
			}
		}
		var policy = All.Single( item => item.Id == "policy" );
		foreach ( var profile in Enumerable.Range( 0, 4 ) ) {
			foreach ( var jit in new uint[] { 0, 7 } ) {
				foreach ( var defaults in new[] { 0, 1, 2, 4, 8, 16, 32, 63 } ) {
					foreach ( var mask in Enumerable.Range( 0, 64 ) ) {
						foreach ( var partial in Enumerable.Range( 0, 4 ) ) {
							if ( defaults == 0 && mask == 0 ) { continue; }
							yield return new( policy, profile, jit, partial, defaults, mask );
						}
					}
				}
			}
		}
	}
}
