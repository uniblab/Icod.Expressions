using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using Icod.CommandFramework.RegularExpressions;
using Icod.CommandFramework.Text;
using Icod.Expressions.Bre;
using Icod.Expressions.Conformance;
using Icod.Expressions.Ere;
using Icod.Expressions.Posix;
using Xunit;
using static Icod.Expressions.Tests.Conformance.PosixMatchAssertions;

namespace Icod.Expressions.Tests.Conformance;

public sealed partial class PosixCaseFoldingTests {
	private static readonly IReadOnlyList<PosixCaseFoldingCase> Corpus = PosixCaseFoldingCorpus.Read( OpenCorpus() );
	public static IEnumerable<object[]> CaseIds() => Corpus.Select( item => new object[] { item.Id } );

	[Theory]
	[MemberData( nameof( CaseIds ) )]
	public async Task StrictCaseFoldingMatchesStandardCases( string id ) {
		var item = Assert.Single( Corpus, row => row.Id == id );
		var compiled = Provider( item.Dialect == "ERE" ).Compile( item.Pattern,
			new() { IgnoreCase = item.IgnoreCase, NewLineSensitive = item.NewLineSensitive } );
		Assert.True( compiled.IsSuccess, compiled.Diagnostic?.Message );
		await AssertAscii( compiled.Expression!, item.Input, item.Posix, item.NotBeginningOfLine, item.NotEndOfLine );
	}

	[Theory]
	[MemberData( nameof( CaseIds ) )]
	public async Task GnuCaseFoldingKeepsRecordedBehavior( string id ) {
		var item = Assert.Single( Corpus, row => row.Id == id );
		IRegularExpressionProvider provider = item.Dialect == "ERE"
			? new GnuExtendedRegularExpressionProvider( PosixCLocaleRegularExpressionCharacterClassProvider.Instance )
			: new GnuBasicRegularExpressionProvider( PosixCLocaleRegularExpressionCharacterClassProvider.Instance );
		var compiled = provider.Compile( item.Pattern, new() { IgnoreCase = item.IgnoreCase, NewLineSensitive = item.NewLineSensitive } );
		Assert.True( compiled.IsSuccess, compiled.Diagnostic?.Message );
		await AssertAscii( compiled.Expression!, item.Input, item.Gnu, item.NotBeginningOfLine, item.NotEndOfLine );
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public void BreBackreferencesAgreeWithIndependentCasePairs( bool ignoreCase ) {
		var expression = Provider( false ).Compile( @"^\([abAB]*\)\1$", new() { IgnoreCase = ignoreCase } ).Expression!;
		foreach ( var input in Subjects( 6 ) ) {
			var half = input.Length / 2;
			var matches = input.Length % 2 == 0 && input[..half].Equals( input[half..],
				ignoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal );
			int[][] expected = matches ? [[0, input.Length], [0, half]] : [];
			CheckText( expression.Match( input ), input, expected );
			CheckText( Prepared( expression ).MatchPrepared( PreparedRegexInput.Prepare( input ), new RegularExpressionMatchOptions() ), input, expected );
		}
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public void CaseClosureRespectsPatternAlphabet( bool extended ) {
		var pattern = extended ? "^([ab]*)$" : @"^\([ab]*\)$";
		foreach ( var ignoreCase in new[] { false, true } ) {
			var expression = Provider( extended ).Compile( pattern, new() { IgnoreCase = ignoreCase } ).Expression!;
			foreach ( var input in Subjects( 5 ) ) {
				var matches = ignoreCase || input.All( c => c is 'a' or 'b' );
				CheckText( expression.Match( input ), input, matches ? [[0, input.Length], [0, input.Length]] : [] );
			}
		}
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public async Task CaseFoldingPreservesSourceCoordinates( bool extended ) {
		const string input = "z😀aA";
		var expression = Provider( extended ).Compile( extended ? "😀(a)a" : @"😀\(a\)\1", new() { IgnoreCase = true } ).Expression!;
		int[][] text = [[1, 5], [3, 4]];
		CheckText( expression.Match( input ), input, text );
		CheckText( await expression.MatchAsync( input ), input, text );
		CheckText( Prepared( expression ).MatchPrepared( PreparedRegexInput.Prepare( input ), new RegularExpressionMatchOptions() ), input, text );
		await AssertBytes( expression, Encoding.UTF8.GetBytes( input ), [[1, 7], [5, 6]], new() { DecodingMode = TextDecodingMode.Utf8 }, new() );
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public async Task StrictCaseFoldingIgnoresCurrentCulture( bool extended ) {
		var previous = CultureInfo.CurrentCulture;
		try {
			CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo( "tr-TR" );
			var expression = Provider( extended ).Compile( "^[iI]*$", new() { IgnoreCase = true } ).Expression!;
			await AssertAscii( expression, "iIIi", [[0, 4]] );
			// Managed Unicode inputs retain the fixed ASCII policy of these providers.
			foreach ( var input in new[] { "İ", "ı" } ) { CheckText( expression.Match( input ), input, [] ); }
		} finally { CultureInfo.CurrentCulture = previous; }
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public async Task ConcurrentSearchesKeepIndependentCaseOptions( bool extended ) {
		var sensitive = Provider( extended ).Compile( "ab" ).Expression!;
		var insensitive = Provider( extended ).Compile( "ab", new() { IgnoreCase = true } ).Expression!;
		var input = RegularExpressionPreparedByteInput.Prepare( "ABab"u8.ToArray() );
		await Task.WhenAll( Enumerable.Range( 0, 32 ).Select( number => Task.Run( async () => {
			var ignoreCase = number % 2 == 0;
			var result = await ( ignoreCase ? insensitive : sensitive ).MatchAsync( input );
			CheckBytes( result, "ABab"u8.ToArray(), ignoreCase ? [[0, 2]] : [[2, 4]] );
		} ) ) );
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public async Task CaseFoldingHonorsCancellationAndLimits( bool extended ) {
		var limited = Provider( extended ).Compile( "a*b", new() { IgnoreCase = true, MaximumMatchStates = 1 } ).Expression!;
		Assert.Equal( RegularExpressionDiagnosticCode.MatchResourceLimitExceeded, limited.Match( "AAAb" ).Diagnostic!.Code );
		var prepared = RegularExpressionPreparedByteInput.Prepare( "AAAb"u8.ToArray() );
		Assert.Equal( RegularExpressionDiagnosticCode.MatchResourceLimitExceeded, limited.Match( prepared ).Diagnostic!.Code );
		var expression = Provider( extended ).Compile( "a*b", new() { IgnoreCase = true, MaximumMatchStates = 1000 } ).Expression!;
		using var cancellation = new CancellationTokenSource();
		cancellation.Cancel();
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => { _ = await expression.MatchAsync( "AAAb", cancellationToken: cancellation.Token ); } );
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => { _ = await expression.MatchAsync( prepared, cancellationToken: cancellation.Token ); } );
		await AssertAscii( expression, "AAAb", [[0, 4]] );
		CheckBytes( await expression.MatchAsync( prepared ), "AAAb"u8.ToArray(), [[0, 4]] );
	}

	[Theory]
	[InlineData( "classification" )]
	[InlineData( "sections" )]
	[InlineData( "locale" )]
	[InlineData( "encoding" )]
	[InlineData( "non-ascii" )]
	[InlineData( "nul" )]
	[InlineData( "null-span" )]
	[InlineData( "null-outcome" )]
	[InlineData( "span" )]
	[InlineData( "flag-type" )]
	[InlineData( "missing-flag" )]
	[InlineData( "unknown" )]
	[InlineData( "malformed" )]
	[InlineData( "null" )]
	[InlineData( "empty" )]
	[InlineData( "duplicate" )]
	[InlineData( "incomplete" )]
	[InlineData( "pair-case" )]
	[InlineData( "pair-pattern" )]
	[InlineData( "pair-input" )]
	[InlineData( "pair-flags" )]
	[InlineData( "unclassified" )]
	[InlineData( "spurious-deviation" )]
	[InlineData( "wrong-empty-reference" )]
	public void CorpusRejectsMalformedEvidence( string mutation ) {
		using var source = OpenCorpus();
		using var reader = new StreamReader( source );
		var row = JsonNode.Parse( reader.ReadLine()! )!;
		var partner = JsonNode.Parse( reader.ReadLine()! )!;
		switch ( mutation ) {
			case "classification": row["classification"] = "unspecified"; break;
			case "sections": row["sections"] = null; break;
			case "locale": row["locale"] = "en_US.UTF-8"; break;
			case "encoding": row["encoding"] = "UTF-8"; break;
			case "non-ascii": row["pattern"] = "é"; break;
			case "nul": row["input"] = "\0"; break;
			case "null-span": row["posix"] = JsonNode.Parse( "[null]" ); break;
			case "null-outcome": row["gnu"] = null; break;
			case "span": row["glibc"] = JsonNode.Parse( "[[0,99]]" ); break;
			case "flag-type": row["ignoreCase"] = "false"; break;
			case "missing-flag": row.AsObject().Remove( "ignoreCase" ); break;
			case "unknown": row["unexpected"] = true; break;
			case "pair-case": partner["ignoreCase"] = false; break;
			case "pair-pattern": partner["pattern"] = "other"; break;
			case "pair-input": partner["input"] = "other input"; break;
			case "pair-flags": partner["notEndOfLine"] = true; break;
			case "unclassified": row["gnu"] = JsonNode.Parse( "[[0,1]]" ); break;
			case "spurious-deviation": row["deviation"] = "repeated-capture-scope"; break;
			case "wrong-empty-reference": partner["gnu"] = JsonNode.Parse( "[]" ); partner["deviation"] = "empty-repeated-backreference"; break;
		}
		var first = row.ToJsonString();
		var text = mutation switch {
			"duplicate" => String.Concat( first, "\n", first ),
			"incomplete" => first,
			"empty" => String.Empty,
			"null" => "null",
			"malformed" => "{",
			_ => String.Concat( first, "\n", partner.ToJsonString() )
		};
		using var mutated = new MemoryStream( Encoding.UTF8.GetBytes( text ) );
		Assert.Throws<InvalidDataException>( () => PosixCaseFoldingCorpus.Read( mutated ) );
	}

	private static async Task AssertAscii( ICompiledRegularExpression expression, string input, int[][] expected,
		bool notBeginningOfLine = false, bool notEndOfLine = false ) {
		var options = new RegularExpressionMatchOptions { NotBeginningOfLine = notBeginningOfLine, NotEndOfLine = notEndOfLine };
		CheckText( expression.Match( input, options ), input, expected );
		CheckText( await expression.MatchAsync( input, options ), input, expected );
		CheckText( Prepared( expression ).MatchPrepared( PreparedRegexInput.Prepare( input ), options ), input, expected );
		foreach ( var mode in new[] { TextDecodingMode.Bytes, TextDecodingMode.Utf8 } ) {
			await AssertBytes( expression, Encoding.ASCII.GetBytes( input ), expected, new() { DecodingMode = mode },
				new() { NotBeginningOfLine = notBeginningOfLine, NotEndOfLine = notEndOfLine } );
		}
	}

	private static async Task AssertBytes( ICompiledRegularExpression expression, byte[] input, int[][] expected,
		RegularExpressionInputOptions inputOptions, RegularExpressionByteMatchOptions options ) {
		CheckBytes( expression.Match( input, inputOptions, options ), input, expected );
		CheckBytes( await expression.MatchAsync( input, inputOptions, options ), input, expected );
		var prepared = RegularExpressionPreparedByteInput.Prepare( input, inputOptions );
		CheckBytes( expression.Match( prepared, options ), input, expected );
		CheckBytes( await expression.MatchAsync( prepared, options ), input, expected );
	}

	private static void CheckText( RegularExpressionMatchResult result, string input, int[][] expected ) {
		AssertSpans( expected, TextSpans( result ) );
		if ( result.Match is not { } match ) { return; }
		Assert.Equal( input[expected[0][0]..expected[0][1]], match.Value );
		for ( var index = 0; index < match.Captures.Count; index++ ) {
			var span = expected[index + 1];
			Assert.Equal( span[0] < 0 ? null : input[span[0]..span[1]], match.Captures[index].Value );
		}
	}

	private static void CheckBytes( RegularExpressionByteMatchResult result, byte[] input, int[][] expected ) {
		AssertSpans( expected, ByteSpans( result ) );
		if ( result.Match is not { } match ) { return; }
		Assert.Equal( input[expected[0][0]..expected[0][1]], match.Value.ToArray() );
		for ( var index = 0; index < match.Captures.Count; index++ ) {
			var span = expected[index + 1];
			Assert.Equal( span[0] < 0 ? [] : input[span[0]..span[1]], match.Captures[index].Value.ToArray() );
		}
	}

	private static IEnumerable<string> Subjects( int maximumLength ) {
		for ( var length = 0; length <= maximumLength; length++ ) {
			for ( var bits = 0; bits < 1 << ( length * 2 ); bits++ ) {
				var chars = new char[length];
				for ( var index = 0; index < length; index++ ) { chars[index] = "aAbB"[( bits >> ( 2 * index ) ) & 3]; }
				yield return new string( chars );
			}
		}
	}

	private static Stream OpenCorpus() => typeof( PosixCaseFoldingTests ).Assembly.GetManifestResourceStream( "PosixCaseFoldingCorpus.jsonl" )
		?? throw new InvalidDataException( "Missing case-folding corpus." );
	private static IPreparedCompiledRegularExpression Prepared( ICompiledRegularExpression expression ) =>
		Assert.IsAssignableFrom<IPreparedCompiledRegularExpression>( expression );
	private static IPosixRegularExpressionProvider Provider( bool extended ) => extended
		? PosixEreRegularExpressionProvider.Default : PosixBreRegularExpressionProvider.Default;
}
