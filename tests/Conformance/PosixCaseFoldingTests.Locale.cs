using System.Globalization;
using System.Text;
using Icod.CommandFramework.RegularExpressions;
using Icod.CommandFramework.Text;
using Icod.Expressions.Posix;
using Xunit;

namespace Icod.Expressions.Tests.Conformance;

public sealed partial class PosixCaseFoldingTests {
	private static readonly string[] ClassNames = [
		"alnum", "alpha", "blank", "cntrl", "digit", "graph",
		"lower", "print", "punct", "space", "upper", "xdigit"
	];

	[Theory]
	[InlineData( false, false )]
	[InlineData( true, false )]
	[InlineData( false, true )]
	[InlineData( true, true )]
	public async Task RawHighBytesKeepOrdinalIdentity( bool extended, bool ignoreCase ) {
		var provider = Provider( extended );
		var options = new PosixRegularExpressionOptions { IgnoreCase = ignoreCase };
		var raw = new RegularExpressionInputOptions { DecodingMode = TextDecodingMode.Bytes };
		ICompiledRegularExpression Compile( string pattern ) {
			var result = provider.Compile( pattern, options );
			Assert.True( result.IsSuccess, result.Diagnostic?.Message );
			return result.Expression!;
		}
		var classes = ClassNames.Select( name => Compile( $"[[:{name}:]]" ) ).ToArray();
		var highRange = Compile( "[\u0080-\u00ff]" );
		var letters = Compile( "[A-Z]" );
		var reference = extended ? null : Compile( @"^\(.\)\1$" );
		for ( var value = 0x80; value <= 0xff; value++ ) {
			var unit = (byte)value;
			var other = (byte)( value ^ 0x20 );
			foreach ( var named in classes ) {
				await AssertBytes( named, [unit], [], raw, new() );
			}
			var literal = Compile( new Rune( value ).ToString() );
			var equivalent = Compile( $"[[={new Rune( value )}=]]" );
			foreach ( var exact in new[] { literal, equivalent } ) {
				await AssertBytes( exact, [unit], [[0, 1]], raw, new() );
				await AssertBytes( exact, [other], [], raw, new() );
			}
			await AssertBytes( highRange, [unit], [[0, 1]], raw, new() );
			await AssertBytes( letters, [unit], [], raw, new() );
			if ( reference is not null ) {
				await AssertBytes( reference, [unit, unit], [[0, 2], [0, 1]], raw, new() );
				await AssertBytes( reference, [unit, other], [], raw, new() );
			}
		}
	}

	[Theory]
	[InlineData( "A", "a", false, true )]
	[InlineData( "é", "é", true, true )]
	[InlineData( "é", "É", false, false )]
	[InlineData( "é", "e\u0301", false, false )]
	[InlineData( "ß", "ss", false, false )]
	[InlineData( "Σ", "σ", false, false )]
	[InlineData( "K", "K", false, false )]
	[InlineData( "s", "ſ", false, false )]
	[InlineData( "i", "İ", false, false )]
	[InlineData( "I", "ı", false, false )]
	[InlineData( "\U00010400", "\U00010428", false, false )]
	[InlineData( "[A-Z]", "K", false, false )]
	[InlineData( "[À-Ö]", "É", true, true )]
	[InlineData( "[À-Ö]", "é", false, false )]
	[InlineData( "[Z-É]", "z", true, true )]
	[InlineData( "[Z-É]", "a", true, true )]
	[InlineData( "[Z-É]", "A", false, true )]
	[InlineData( "[😀-🙏]", "\U0001F650", false, false )]
	[InlineData( "[😀-🙏]", "😃", true, true )]
	[InlineData( "[[=A=]]", "a", false, true )]
	[InlineData( "[[=é=]]", "é", true, true )]
	[InlineData( "[[=é=]]", "É", false, false )]
	[InlineData( "[[=é=]]", "e\u0301", false, false )]
	[InlineData( "[[.😀.]]", "😀", true, true )]
	[InlineData( "[[=😀=]]", "😀", true, true )]
	[InlineData( "[^[:alpha:]]", "é", true, true )]
	[InlineData( "[[:space:]]", "\u00a0", false, false )]
	[InlineData( "[[:digit:]]", "١", false, false )]
	public async Task ScalarMatchingExtendsOnlyAsciiCasePairs( string atom, string input, bool sensitive, bool folded ) {
		foreach ( var extended in new[] { false, true } ) {
			var pattern = extended ? $"^({atom})$" : $@"^\({atom}\)$";
			foreach ( var ignoreCase in new[] { false, true } ) {
				var result = await Provider( extended ).CompileAsync( pattern, new() { IgnoreCase = ignoreCase } );
				Assert.True( result.IsSuccess, result.Diagnostic?.Message );
				await CheckUnicodeMatch( result.Expression!, input, input, ignoreCase ? folded : sensitive );
			}
		}
	}

	[Theory]
	[InlineData( "a", "A", false, true )]
	[InlineData( "éA", "éa", false, true )]
	[InlineData( "é", "É", false, false )]
	[InlineData( "é", "e\u0301", false, false )]
	[InlineData( "e\u0301", "e\u0301", true, true )]
	[InlineData( "😀", "😀", true, true )]
	[InlineData( "😀", "😃", false, false )]
	[InlineData( "\U00010400", "\U00010428", false, false )]
	public async Task BreReferencesRetainExactNonAsciiScalars( string first, string second, bool sensitive, bool folded ) {
		foreach ( var ignoreCase in new[] { false, true } ) {
			var result = Provider( false ).Compile( @"^\(.*\)\1$", new() { IgnoreCase = ignoreCase } );
			Assert.True( result.IsSuccess, result.Diagnostic?.Message );
			await CheckUnicodeMatch( result.Expression!, String.Concat( first, second ), first, ignoreCase ? folded : sensitive );
		}
	}

	private static async Task CheckUnicodeMatch( ICompiledRegularExpression expression, string input, string capture, bool matches ) {
		int[][] text = matches ? [[0, input.Length], [0, capture.Length]] : [];
		CheckText( expression.Match( input ), input, text );
		CheckText( await expression.MatchAsync( input ), input, text );
		CheckText( Prepared( expression ).MatchPrepared( PreparedRegexInput.Prepare( input ), new RegularExpressionMatchOptions() ), input, text );
		var bytes = Encoding.UTF8.GetBytes( input );
		int[][] spans = matches ? [[0, bytes.Length], [0, Encoding.UTF8.GetByteCount( capture )]] : [];
		await AssertBytes( expression, bytes, spans, new() { DecodingMode = TextDecodingMode.Utf8 }, new() );
	}

	[Theory]
	[InlineData( "en-US" )]
	[InlineData( "tr-TR" )]
	[InlineData( "de-DE" )]
	public async Task CurrentCultureDoesNotExpandNamedClasses( string culture ) {
		var previous = CultureInfo.CurrentCulture;
		try {
			CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo( culture );
			foreach ( var extended in new[] { false, true } ) {
				foreach ( var name in ClassNames ) {
					var expression = Provider( extended ).Compile( $"[[:{name}:]]", new() { IgnoreCase = true } ).Expression!;
					await CheckUnicodeMatch( expression, "éİßΣ١　😀", String.Empty, false );
				}
			}
		} finally {
			CultureInfo.CurrentCulture = previous;
		}
	}

	[Theory]
	[InlineData( "[[.ch.]]" )]
	[InlineData( "[[=ch=]]" )]
	[InlineData( "[[.e\u0301.]]" )]
	[InlineData( "[[=😀😀=]]" )]
	public async Task MultiScalarCollationReportsTheInnerOpener( string bracket ) {
		foreach ( var extended in new[] { false, true } ) {
			var provider = Provider( extended );
			var pattern = String.Concat( "x😀", bracket );
			foreach ( var result in new[] { provider.Compile( pattern ), await provider.CompileAsync( pattern ) } ) {
				Assert.False( result.IsSuccess );
				Assert.Null( result.Expression );
				Assert.Equal( RegularExpressionDiagnosticCode.UnsupportedCollatingElement, result.Diagnostic!.Code );
				Assert.Equal( 4, result.Diagnostic.PatternIndex );
			}
		}
	}
}
