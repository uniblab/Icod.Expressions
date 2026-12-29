using Icod.Expressions.Gnu;

namespace Icod.Expressions.Conformance;

internal sealed record CByteProfile( string Name, bool BareGroups, bool DotNull, bool DotLf, bool References, bool Intervals );

internal sealed record CByteCase( string Id, string Atom, int Kind = 0 ) {
	internal byte[] Template => Kind switch { 0 => [0], 3 => [0, 49], 4 => [0, 0, 0], _ => [0, 0] };
	internal byte[] Selectors => Kind switch { 0 => [1], 2 => [1, 2], 3 => [1, 0], 4 => [1, 1, 1], _ => [1, 1] };
	internal byte[] Input( byte value ) => Template.Zip( Selectors, ( literal, selector ) => selector switch { 1 => value, 2 => (byte)( value ^ 0x20 ), _ => literal } ).ToArray();
	internal string Pattern( CByteProfile profile ) {
		var group = profile.BareGroups ? $"({Atom})" : $@"\({Atom}\)";
		var interval = Kind == 4 ? profile.BareGroups ? "{2}" : @"\{2\}" : "";
		return "^" + group + interval + ( Kind == 0 ? "" : @"\1" ) + "$";
	}
	internal int[][] Expected( CByteProfile profile, byte value, bool ignoreCase, bool suppress ) {
		var matches = Kind == 0 ? CByteDomainCases.AtomMatches( Id, value, ignoreCase, profile )
			: CByteDomainCases.DotMatches( profile, value ) && ( profile.References
				? CByteDomainCases.Equal( value, Input( value )[^1], ignoreCase ) : Input( value )[^1] == 49 );
		if ( !matches ) { return []; }
		var length = Template.Length;
		return suppress ? [[0, length]] : [[0, length], Kind == 4 ? [1, 2] : [0, 1]];
	}
}

// Independent byte sets and a reviewed profile inventory. Expectations do not
// call the engine's character provider or derive spans from native output.
internal static class CByteDomainCases {
	internal static readonly CByteProfile[] Profiles = [
		new( "Emacs", false, true, false, true, true ),
		new( "Awk", true, false, true, false, false ),
		new( "GnuAwk", true, true, true, true, true ),
		new( "PosixAwk", true, false, true, true, true ),
		new( "Grep", false, true, true, true, true ),
		new( "Egrep", true, true, true, true, true ),
		new( "PosixEgrep", true, true, true, true, true ),
		new( "Ed", false, false, true, true, true ),
		new( "Sed", false, false, true, true, true ),
		new( "PosixBasic", false, false, true, true, true ),
		new( "PosixMinimalBasic", false, false, true, true, true ),
		new( "PosixExtended", true, false, true, true, true ),
		new( "PosixMinimalExtended", true, false, true, false, true )
	];
	internal static readonly string[] Classes = ["alnum", "alpha", "blank", "cntrl", "digit", "graph", "lower", "print", "punct", "space", "upper", "xdigit"];
	internal static IEnumerable<CByteCase> Cases( CByteProfile profile ) {
		yield return new( "dot", "." );
		foreach ( var name in Classes ) {
			yield return new( name, $"[[:{name}:]]" );
			yield return new( "not-" + name, $"[^[:{name}:]]" );
		}
		yield return new( "az", "[A-Z]" );
		yield return new( "not-az", "[^A-Z]" );
		yield return new( "high", "[\u0080-\u00ff]" );
		yield return new( "not-high", "[^\u0080-\u00ff]" );
		yield return new( "reference-same", ".", 1 );
		yield return new( "reference-shifted", ".", 2 );
		yield return new( "reference-digit", ".", 3 );
		if ( profile.References && profile.Intervals ) { yield return new( "interval-reference", ".", 4 ); }
	}
	internal static GnuRegexOptions Options( string name ) => (GnuRegexOptions)typeof(GnuRegexProfiles).GetProperty( name )!.GetValue( null )!;
	internal static bool DotMatches( CByteProfile profile, byte value ) => ( profile.DotNull || value != 0 ) && ( profile.DotLf || value != 10 );
	internal static bool Letter( byte value ) => value is >= 65 and <= 90 or >= 97 and <= 122;
	internal static bool Equal( byte left, byte right, bool folded ) => left == right || folded && Letter( left ) && ( left ^ 0x20 ) == right;
	internal static bool AtomMatches( string id, byte value, bool folded, CByteProfile profile ) {
		if ( id == "dot" ) { return DotMatches( profile, value ); }
		var inverse = id.StartsWith( "not-", StringComparison.Ordinal );
		var name = inverse ? id[4..] : id;
		var member = Member( name, value ) || folded && Letter( value ) && Member( name, (byte)( value ^ 0x20 ) );
		return inverse ? !member : member;
	}
	private static bool Member( string name, byte value ) => name switch {
		"alnum" => Letter( value ) || value is >= 48 and <= 57,
		"alpha" => Letter( value ), "blank" => value is 9 or 32,
		"cntrl" => value < 32 || value == 127, "digit" => value is >= 48 and <= 57,
		"graph" => value is >= 33 and <= 126, "lower" => value is >= 97 and <= 122,
		"print" => value is >= 32 and <= 126,
		"punct" => value is >= 33 and <= 126 && !Letter( value ) && value is not (>= 48 and <= 57),
		"space" => value is 32 or >= 9 and <= 13, "upper" or "az" => value is >= 65 and <= 90,
		"xdigit" => value is >= 48 and <= 57 or >= 65 and <= 70 or >= 97 and <= 102,
		"high" => value >= 128,
		_ => throw new ArgumentOutOfRangeException( nameof( name ) )
	};
}
