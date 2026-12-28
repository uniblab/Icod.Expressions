using System.Security.Cryptography;
using System.Text;
using Icod.Expressions.Internal.Posix;
using Xunit;

namespace Icod.Expressions.Tests.Conformance;

public sealed partial class PosixCUtf8Tests {
	[Fact]
	public void EveryScalarMatchesThePinnedUncompressedLocale() {
		// tools/PosixConformance/c-utf8-data.c --reference writes the independent
		// wctype mask and connected-component minimum before run compression.
		const string expected = "8765A91FC2FBECFF85D40BF0C1AC6F82047C0C3EF40CFAE2740D07BF7F402F13";
		string[] names = [
			"alnum", "alpha", "blank", "cntrl", "digit", "graph", "lower", "print",
			"punct", "space", "upper", "xdigit", "combining", "combining_level3"
		];
		var provider = CUtf8CharacterClasses.Instance;
		var bytes = new byte[5 * 1_112_064];
		var index = 0;
		for ( var scalar = 0; scalar <= 0x10ffff; scalar++ ) {
			if ( !Rune.TryCreate( scalar, out var rune ) ) { continue; }
			var mask = 0;
			for ( var bit = 0; bit < names.Length; bit++ ) {
				if ( provider.IsCharacterClass( rune, names[bit], false ) ) {
					mask |= 1 << bit;
				}
			}
			var key = CUtf8CharacterClasses.CaseKey( scalar );
			bytes[index++] = (byte)mask;
			bytes[index++] = (byte)( mask >> 8 );
			bytes[index++] = (byte)key;
			bytes[index++] = (byte)( key >> 8 );
			bytes[index++] = (byte)( key >> 16 );
		}
		Assert.Equal( bytes.Length, index );
		Assert.Equal( expected, Convert.ToHexString( SHA256.HashData( bytes ) ) );
	}

	[Fact]
	public void CaseFamiliesAreClosedAndBounded() {
		Assert.Equal( CUtf8Data.Starts.Length, CUtf8Data.ClassMasks.Length );
		Assert.Equal( CUtf8Data.Starts.Length, CUtf8Data.CaseDeltas.Length );
		Assert.Equal( 0, CUtf8Data.Starts[0] );
		for ( var i = 1; i < CUtf8Data.Starts.Length; i++ ) {
			Assert.True( CUtf8Data.Starts[i - 1] < CUtf8Data.Starts[i] );
		}
		var sizes = new int[5];
		for ( var scalar = 0; scalar <= 0x10ffff; scalar++ ) {
			if ( !Rune.IsValid( scalar ) ) { continue; }
			var current = scalar;
			var minimum = scalar;
			var count = 0;
			do {
				current = CUtf8CharacterClasses.NextCase( current );
				if ( !Rune.IsValid( current ) || ++count > 4 ) {
					Assert.Fail( $"Invalid case family at U+{scalar:X4}." );
				}
				minimum = Math.Min( current, minimum );
			} while ( current != scalar );
			if ( minimum != scalar ) {
				Assert.Equal( minimum, CUtf8CharacterClasses.CaseKey( scalar ) );
			} else {
				sizes[count]++;
			}
		}
		Assert.Equal( new[] { 0, 1_109_130, 1_423, 24, 4 }, sizes );
	}
}
