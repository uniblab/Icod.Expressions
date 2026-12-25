using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using Icod.CommandFramework.RegularExpressions;
using Icod.Expressions.Bre;
using Icod.Expressions.Conformance;
using Icod.Expressions.Ere;
using Icod.Expressions.Posix;
using Xunit;
using static Icod.Expressions.Tests.Conformance.PosixMatchAssertions;

namespace Icod.Expressions.Tests.Conformance;

public sealed class PosixGrammarTests {
	private static readonly IReadOnlyList<PosixGrammarCase> Corpus = PosixGrammarCorpus.Read( OpenCorpus() );

	public static IEnumerable<object[]> CaseIds() => Corpus.Select( item => new object[] { item.Id } );

	[Theory]
	[MemberData( nameof( CaseIds ) )]
	public async Task StrictProvidersMatchClassifiedGrammarCases( string id ) {
		var item = Assert.Single( Corpus, candidate => candidate.Id == id );
		var result = await Provider( item.Dialect == "ERE" ).CompileAsync( item.Pattern,
			new() { IgnoreCase = item.IgnoreCase, NewLineSensitive = item.NewLineSensitive } );
		await AssertOutcome( result, item.Input, item.Posix, item.Diagnostic, item.PatternIndex );
	}

	[Theory]
	[MemberData( nameof( CaseIds ) )]
	public async Task GnuProvidersKeepRecordedGrammarBehavior( string id ) {
		var item = Assert.Single( Corpus, candidate => candidate.Id == id );
		IRegularExpressionProvider provider = item.Dialect == "ERE"
			? new GnuExtendedRegularExpressionProvider( PosixCLocaleRegularExpressionCharacterClassProvider.Instance )
			: new GnuBasicRegularExpressionProvider( PosixCLocaleRegularExpressionCharacterClassProvider.Instance );
		var result = await provider.CompileAsync( item.Pattern,
			new() { IgnoreCase = item.IgnoreCase, NewLineSensitive = item.NewLineSensitive } );
		await AssertOutcome( result, item.Input, item.Gnu, item.GnuDiagnostic, item.GnuPatternIndex );
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public async Task FiniteIntervalsAgreeWithIndependentLengthEnumeration( bool extended ) {
		for ( var minimum = 0; minimum <= 3; minimum++ ) {
			for ( var maximum = minimum; maximum <= 4; maximum++ ) {
				var bounds = String.Concat( minimum.ToString( CultureInfo.InvariantCulture ), ",",
					maximum.ToString( CultureInfo.InvariantCulture ) );
				var interval = extended ? String.Concat( "{", bounds, "}" ) : String.Concat( @"\{", bounds, @"\}" );
				var expression = Provider( extended ).Compile( String.Concat( "^a", interval, "$" ) ).Expression!;
				for ( var length = 0; length <= 6; length++ ) {
					var input = new string( 'a', length );
					int[][] expected = length >= minimum && length <= maximum ? [[0, length]] : [];
					await AssertSurfaces( expression, input, expected );
				}
			}
		}
	}

	[Fact]
	public async Task BackreferencesAgreeWithIndependentDoubledStringEnumeration() {
		var expression = PosixBreRegularExpressionProvider.Default.Compile( @"^\(.*\)\1$" ).Expression!;
		for ( var length = 0; length <= 6; length++ ) {
			for ( var bits = 0; bits < 1 << length; bits++ ) {
				var input = new string( Enumerable.Range( 0, length ).Select( bit => ( bits & ( 1 << bit ) ) == 0 ? 'a' : 'b' ).ToArray() );
				var half = length / 2;
				var doubled = length % 2 == 0 && input.AsSpan( 0, half ).SequenceEqual( input.AsSpan( half ) );
				int[][] expected = doubled ? [[0, length], [0, half]] : [];
				await AssertSurfaces( expression, input, expected );
			}
		}
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public void DeclaredIntervalBoundaryIsAcceptedWithoutNativeExpansion( bool extended ) {
		foreach ( var bounds in new[] { "32767", "0,32767", "32767,", "0000000000000000000000000000000000032767" } ) {
			var interval = extended ? String.Concat( "{", bounds, "}" ) : String.Concat( @"\{", bounds, @"\}" );
			var result = Provider( extended ).Compile( String.Concat( "a", interval ) );
			Assert.True( result.IsSuccess, result.Diagnostic?.Message );
			Assert.NotNull( result.Expression );
		}
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public void GrammarDiagnosticsKeepOriginalUtf16Offsets( bool extended ) {
		var interval = Provider( extended ).Compile( extended ? "😀a{3,2}" : @"😀a\{3,2\}" );
		Assert.Equal( RegularExpressionDiagnosticCode.InvalidInterval, interval.Diagnostic!.Code );
		Assert.Equal( 3, interval.Diagnostic.PatternIndex );
		var reference = Provider( extended ).Compile( @"😀\1" );
		Assert.Equal( RegularExpressionDiagnosticCode.InvalidBackReference, reference.Diagnostic!.Code );
		Assert.Equal( 2, reference.Diagnostic.PatternIndex );
	}

	[Theory]
	[InlineData( "classification" )]
	[InlineData( "policy" )]
	[InlineData( "diagnostic" )]
	[InlineData( "patternIndex" )]
	[InlineData( "deviation" )]
	[InlineData( "nativeDeviation" )]
	[InlineData( "span" )]
	[InlineData( "sections" )]
	[InlineData( "unknown" )]
	[InlineData( "duplicate" )]
	[InlineData( "empty" )]
	[InlineData( "null" )]
	public void CorpusRejectsUnclassifiedOrMalformedEvidence( string mutation ) {
		using var source = OpenCorpus();
		using var reader = new StreamReader( source );
		var row = JsonNode.Parse( reader.ReadLine()! )!;
		switch ( mutation ) {
			case "classification": row["classification"] = "standard-invalid"; break;
			case "policy": row["policy"] = "reject-empty-expression"; break;
			case "diagnostic": row["diagnostic"] = "InvalidInterval"; break;
			case "patternIndex": row["patternIndex"] = 999; break;
			case "deviation": row["deviation"] = "reject-empty-expression"; break;
			case "nativeDeviation": row["nativeDeviation"] = "reject-empty-expression"; break;
			case "span": row["posix"] = JsonNode.Parse( "[[0,999]]" ); break;
			case "sections": row["sections"] = null; break;
			case "unknown": row["unclassified"] = true; break;
		}
		var text = row.ToJsonString();
		text = mutation switch {
			"duplicate" => String.Concat( text, "\n", text ),
			"empty" => String.Empty,
			"null" => "null",
			_ => text
		};
		using var mutated = new MemoryStream( Encoding.UTF8.GetBytes( text ) );
		Assert.Throws<InvalidDataException>( () => PosixGrammarCorpus.Read( mutated ) );
	}

	private static async Task AssertOutcome( RegularExpressionCompileResult result, string input,
		int[][]? spans, string? diagnostic, int? patternIndex ) {
		if ( spans is null ) {
			Assert.False( result.IsSuccess );
			Assert.Null( result.Expression );
			Assert.Equal( diagnostic, result.Diagnostic!.Code.ToString() );
			Assert.Equal( patternIndex, result.Diagnostic.PatternIndex );
			return;
		}
		Assert.True( result.IsSuccess, result.Diagnostic?.Message );
		await AssertSurfaces( result.Expression!, input, spans );
	}

	private static Stream OpenCorpus() => typeof( PosixGrammarTests ).Assembly.GetManifestResourceStream( "PosixGrammarCorpus.jsonl" )
		?? throw new InvalidDataException( "Missing grammar corpus." );

	private static IPosixRegularExpressionProvider Provider( bool extended ) => extended
		? PosixEreRegularExpressionProvider.Default : PosixBreRegularExpressionProvider.Default;
}
