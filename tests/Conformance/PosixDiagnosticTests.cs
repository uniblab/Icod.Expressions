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

public sealed class PosixDiagnosticTests {
	private static readonly IReadOnlyList<PosixDiagnosticCase> Corpus = PosixDiagnosticCorpus.Read( OpenCorpus() );

	public static IEnumerable<object[]> CaseIds() => Corpus.Select( item => new object[] { item.Id } );

	[Theory]
	[MemberData( nameof( CaseIds ) )]
	public async Task StrictProvidersMatchClassifiedDiagnosticCases( string id ) {
		var item = Assert.Single( Corpus, candidate => candidate.Id == id );
		var provider = Provider( item.Dialect == "ERE" );
		await AssertOutcome( provider.Compile( item.Pattern ), item.Input, item.Posix, item.Diagnostic, item.PatternIndex );
		await AssertOutcome( await provider.CompileAsync( item.Pattern ), item.Input, item.Posix, item.Diagnostic, item.PatternIndex );
	}

	[Theory]
	[MemberData( nameof( CaseIds ) )]
	public async Task GnuProvidersKeepRecordedDiagnosticBehavior( string id ) {
		var item = Assert.Single( Corpus, candidate => candidate.Id == id );
		IRegularExpressionProvider provider = item.Dialect == "ERE"
			? new GnuExtendedRegularExpressionProvider( PosixCLocaleRegularExpressionCharacterClassProvider.Instance )
			: new GnuBasicRegularExpressionProvider( PosixCLocaleRegularExpressionCharacterClassProvider.Instance );
		await AssertOutcome( provider.Compile( item.Pattern ), item.Input, item.Gnu, item.GnuDiagnostic, item.GnuPatternIndex );
		await AssertOutcome( await provider.CompileAsync( item.Pattern ), item.Input, item.Gnu, item.GnuDiagnostic, item.GnuPatternIndex );
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public async Task CompileFlagsPreserveControlledFailures( bool extended ) {
		var provider = Provider( extended );
		foreach ( var item in Corpus.Where( item => item.Posix is null && ( item.Dialect == "ERE" ) == extended ) ) {
			for ( var flags = 0; flags < 16; flags++ ) {
				var options = Flags( flags );
				await AssertOutcome( provider.Compile( item.Pattern, options ), item.Input, null, item.Diagnostic, item.PatternIndex );
				await AssertOutcome( await provider.CompileAsync( item.Pattern, options ), item.Input, null, item.Diagnostic, item.PatternIndex );
			}
		}
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public async Task DiagnosticOffsetsUseOriginalUtf16Coordinates( bool extended ) {
		var suffixes = new (string Pattern, string Code, int Index)[] {
			("[[:nosuch:]]", "InvalidCharacterClass", 1),
			("[[:alpha]", "UnterminatedBracketExpression", 1),
			(extended ? "a{3,2}" : @"a\{3,2\}", "InvalidInterval", 1),
			(@"\1", "InvalidBackReference", 0),
			("a\\", "TrailingEscape", 1)
		};
		foreach ( var prefix in new[] { String.Empty, "é", "😀", "a😀é" } ) {
			foreach ( var item in suffixes ) {
				var pattern = String.Concat( prefix, item.Pattern );
				var expected = prefix.Length + item.Index;
				await AssertOutcome( Provider( extended ).Compile( pattern ), String.Empty, null, item.Code, expected );
				await AssertOutcome( await Provider( extended ).CompileAsync( pattern ), String.Empty, null, item.Code, expected );
			}
		}
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public async Task SourceValidationPrecedesGrammarDiagnosis( bool extended ) {
		foreach ( var invalid in new[] { "\0", "\ud800", "\udc00", "\ud800x", "x\udc00", "\ud800\ud800" } ) {
			foreach ( var prefix in new[] { "😀", "[😀" } ) {
				var index = prefix.Length + ( invalid[0] == 'x' ? 1 : 0 );
				var pattern = String.Concat( prefix, invalid, "[" );
				await AssertOutcome( Provider( extended ).Compile( pattern ), String.Empty, null, "UnsupportedSyntax", index );
				await AssertOutcome( await Provider( extended ).CompileAsync( pattern ), String.Empty, null, "UnsupportedSyntax", index );
			}
		}
	}

	[Theory]
	[InlineData( false, @"\(a[", "UnterminatedBracketExpression", 3 )]
	[InlineData( true, "(a[", "UnterminatedBracketExpression", 2 )]
	[InlineData( false, "\\(a\\", "TrailingEscape", 3 )]
	[InlineData( true, "(a\\", "TrailingEscape", 2 )]
	[InlineData( false, @"\(a\{3,2\}", "InvalidInterval", 3 )]
	[InlineData( true, "(a{3,2}", "InvalidInterval", 2 )]
	[InlineData( false, @"\(a\1\)", "InvalidBackReference", 3 )]
	[InlineData( true, @"(a\1)", "InvalidBackReference", 2 )]
	[InlineData( false, "[[:nosuch:]", "InvalidCharacterClass", 1 )]
	[InlineData( true, "[[:nosuch:]", "InvalidCharacterClass", 1 )]
	[InlineData( false, @"a\)[", "UnmatchedClosingSubexpression", 1 )]
	[InlineData( true, "a|[", "UnterminatedBracketExpression", 2 )]
	public async Task MultipleErrorsKeepDocumentedManagedPrecedence( bool extended, string pattern, string code, int index ) {
		await AssertOutcome( Provider( extended ).Compile( pattern ), String.Empty, null, code, index );
		await AssertOutcome( await Provider( extended ).CompileAsync( pattern ), String.Empty, null, code, index );
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public async Task FirstMalformedConstructWinsAcrossOrderedPairsAndFlags( bool extended ) {
		var provider = Provider( extended );
		var errors = new (string Pattern, string Code, int Index)[] {
			("[[:nosuch:]]", "InvalidCharacterClass", 1),
			("[[.ch.]]", "UnsupportedCollatingElement", 1),
			("[z-a]", "InvalidRange", 0),
			(@"\9", "InvalidBackReference", 0),
			(extended ? "a{3,2}" : @"a\{3,2\}", "InvalidInterval", 1),
			("ab**", "InvalidRepetitionOperator", 3),
			(@"\q", "UnsupportedSyntax", 0)
		};
		foreach ( var first in errors ) {
			foreach ( var second in errors ) {
				if ( first == second ) { continue; }
				foreach ( var prefix in new[] { String.Empty, "é😀", extended ? "😀(" : @"😀\(" } ) {
					var pattern = String.Concat( prefix, first.Pattern, second.Pattern );
					var index = prefix.Length + first.Index;
					for ( var flags = 0; flags < 16; flags++ ) {
						var options = Flags( flags );
						await AssertOutcome( provider.Compile( pattern, options ), String.Empty, null, first.Code, index );
						await AssertOutcome( await provider.CompileAsync( pattern, options ), String.Empty, null, first.Code, index );
					}
				}
			}
		}
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public async Task SourceAndDepthErrorsPrecedeNestedRangeDiagnostics( bool extended ) {
		var provider = Provider( extended );
		var opener = extended ? "(" : @"\(";
		var prefix = String.Concat( "😀", opener, opener );
		foreach ( var (endpoint, code) in new[] {
			("[:bad:]", "InvalidCharacterClass"),
			("[.ch.]", "UnsupportedCollatingElement"),
			("[=ch=]", "UnsupportedCollatingElement"),
			("[:bad", "UnterminatedBracketExpression")
		} ) {
			var pattern = String.Concat( prefix, "[a-", endpoint );
			var limit = new PosixRegularExpressionOptions { MaximumNestingDepth = 1 };
			await Check( pattern, new(), code, prefix.Length + 3 );
			await Check( pattern, limit, "NestingDepthExceeded", 2 + opener.Length );
			await Check( String.Concat( pattern, "\0\ud800" ), limit, "UnsupportedSyntax", pattern.Length );
			await Check( String.Concat( pattern, "\udc00\0" ), limit, "UnsupportedSyntax", pattern.Length );
		}

		async Task Check( string pattern, PosixRegularExpressionOptions options, string code, int index ) {
			await AssertOutcome( provider.Compile( pattern, options ), String.Empty, null, code, index );
			await AssertOutcome( await provider.CompileAsync( pattern, options ), String.Empty, null, code, index );
		}
	}

	private static PosixRegularExpressionOptions Flags( int flags ) => new() {
		IgnoreCase = ( flags & 1 ) != 0, NewLineSensitive = ( flags & 2 ) != 0,
		SuppressCaptures = ( flags & 4 ) != 0, Minimal = ( flags & 8 ) != 0
	};

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public async Task CancellationAndFailedCompilesLeaveProvidersReusable( bool extended ) {
		var provider = Provider( extended );
		using var canceled = new CancellationTokenSource();
		canceled.Cancel();
		foreach ( var item in Corpus.Where( item => ( item.Dialect == "ERE" ) == extended ) ) {
			Assert.Throws<OperationCanceledException>( () => provider.Compile( item.Pattern, cancellationToken: canceled.Token ) );
			await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => await provider.CompileAsync( item.Pattern, cancellationToken: canceled.Token ) );
		}
		var results = await Task.WhenAll( Enumerable.Range( 0, 8 ).Select( async _ => {
			var failure = await provider.CompileAsync( "[[:bad:]]" );
			var success = await provider.CompileAsync( "[[:digit:]]" );
			Assert.Equal( RegularExpressionDiagnosticCode.InvalidCharacterClass, failure.Diagnostic!.Code );
			await AssertSurfaces( success.Expression!, "a5", [[1, 2]] );
			return success.IsSuccess;
		} ) );
		Assert.All( results, value => Assert.True( value ) );
	}

	[Fact]
	public void CoverageInventoryKeepsRequiredErrorsSeparate() {
		Assert.Equal( 189, Corpus.Count );
		Assert.Equal( 18, Corpus.Count( item => item.Classification == "standard-invalid" ) );
		Assert.Equal( 123, Corpus.Count( item => item.Classification == "undefined" ) );
		Assert.Equal( 10, Corpus.Count( item => item.Classification == "unspecified" ) );
		Assert.Equal( 6, Corpus.Count( item => item.Classification == "managed-policy" ) );
		Assert.Equal( 32, Corpus.Count( item => item.Classification == "standard-required" ) );
		Assert.All( Corpus.Where( item => item.Classification == "standard-invalid" ), item => {
			Assert.Null( item.Posix );
			Assert.Null( item.Glibc );
			Assert.Null( item.Policy );
		} );
		Assert.Contains( Corpus, item => item.Posix is null && item.Glibc is { Length: 0 } );
		Assert.Contains( Corpus, item => item.Posix is null && item.Glibc is { Length: > 0 } );
	}

	[Theory]
	[InlineData( "id" )]
	[InlineData( "duplicate" )]
	[InlineData( "empty" )]
	[InlineData( "null" )]
	[InlineData( "unknown" )]
	[InlineData( "missing-field" )]
	[InlineData( "family" )]
	[InlineData( "classification" )]
	[InlineData( "promote-class" )]
	[InlineData( "promote-bracket" )]
	[InlineData( "promote-range" )]
	[InlineData( "promote-bound" )]
	[InlineData( "policy" )]
	[InlineData( "required-policy" )]
	[InlineData( "sections-null" )]
	[InlineData( "sections-empty" )]
	[InlineData( "sections-wrong" )]
	[InlineData( "sections-extra" )]
	[InlineData( "dialect" )]
	[InlineData( "ere-required-reference" )]
	[InlineData( "locale" )]
	[InlineData( "encoding" )]
	[InlineData( "pattern-null" )]
	[InlineData( "input-null" )]
	[InlineData( "non-ascii" )]
	[InlineData( "nul" )]
	[InlineData( "diagnostic" )]
	[InlineData( "diagnostic-null" )]
	[InlineData( "index-negative" )]
	[InlineData( "index-overflow" )]
	[InlineData( "gnu-index-null" )]
	[InlineData( "gnu-success-error" )]
	[InlineData( "gnu-difference-missing" )]
	[InlineData( "gnu-difference-spurious" )]
	[InlineData( "native-code" )]
	[InlineData( "native-code-missing" )]
	[InlineData( "native-success-error" )]
	[InlineData( "native-difference-missing" )]
	[InlineData( "native-difference-spurious" )]
	[InlineData( "required-native-success" )]
	[InlineData( "control-null" )]
	[InlineData( "span-null" )]
	[InlineData( "span-overflow" )]
	[InlineData( "span-reversed" )]
	public void CorpusRejectsUnclassifiedOrMalformedEvidence( string mutation ) {
		var id = mutation switch {
			"dialect" => "bre-close-bare",
			"promote-class" => "bre-class-unknown",
			"promote-range" => "bre-range-reverse",
			"promote-bound" => "bre-bound-32768",
			"required-policy" or "ere-required-reference" or "required-native-success" => "bre-missing-reference-1",
			"gnu-difference-missing" or "native-difference-missing" => "bre-escape-word",
			"native-success-error" or "control-null" or "span-null" or "span-overflow" or "span-reversed" => "bre-control-class",
			_ => "bre-bracket-open"
		};
		var item = Assert.Single( Corpus, item => item.Id == id );
		var row = JsonNode.Parse( System.Text.Json.JsonSerializer.Serialize( item,
			new System.Text.Json.JsonSerializerOptions { PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase } ) )!;
		switch ( mutation ) {
			case "id": row["id"] = " "; break;
			case "unknown": row["unclassified"] = true; break;
			case "missing-field": row.AsObject().Remove( "glibcDiagnostic" ); break;
			case "family": row["family"] = "unknown"; break;
			case "classification": row["classification"] = "gnu-defined"; break;
			case "promote-class": case "promote-bracket": case "promote-range": case "promote-bound":
				row["classification"] = "standard-invalid"; row["policy"] = null; break;
			case "policy": row["policy"] = null; break;
			case "required-policy": row["policy"] = "reject-backreference"; break;
			case "sections-null": row["sections"] = null; break;
			case "sections-empty": row["sections"] = new JsonArray(); break;
			case "sections-wrong": row["sections"] = new JsonArray( "XBD9.3.6" ); break;
			case "sections-extra": row["sections"]!.AsArray().Add( "XBD9.3.5" ); break;
			case "dialect": row["dialect"] = "ERE"; row["sections"] = new JsonArray( "XBD9.1", "XBD9.5.3" ); break;
			case "ere-required-reference": row["dialect"] = "ERE"; break;
			case "locale": row["locale"] = "en_US.UTF-8"; break;
			case "encoding": row["encoding"] = "UTF-8"; break;
			case "pattern-null": row["pattern"] = null; break;
			case "input-null": row["input"] = null; break;
			case "non-ascii": row["input"] = "é"; break;
			case "nul": row["pattern"] = "\0"; break;
			case "diagnostic": row["diagnostic"] = "UnknownError"; break;
			case "diagnostic-null": row["diagnostic"] = null; break;
			case "index-negative": row["patternIndex"] = -1; break;
			case "index-overflow": row["patternIndex"] = 999; break;
			case "gnu-index-null": row["gnuPatternIndex"] = null; break;
			case "gnu-success-error": row["gnu"] = new JsonArray(); break;
			case "gnu-difference-missing": row["deviation"] = null; break;
			case "gnu-difference-spurious": row["deviation"] = item.Policy; break;
			case "native-code": row["glibcDiagnostic"] = "REG_UNKNOWN"; break;
			case "native-code-missing": row["glibcDiagnostic"] = null; break;
			case "native-success-error": row["glibcDiagnostic"] = "REG_ECTYPE"; break;
			case "native-difference-missing": row["nativeDeviation"] = null; break;
			case "native-difference-spurious": row["nativeDeviation"] = item.Policy; break;
			case "required-native-success": row["glibc"] = new JsonArray(); row["glibcDiagnostic"] = null; break;
			case "control-null": row["posix"] = null; break;
			case "span-null": row["posix"] = new JsonArray( (JsonNode?)null ); break;
			case "span-overflow": row["posix"] = JsonNode.Parse( "[[0,999]]" ); break;
			case "span-reversed": row["posix"] = JsonNode.Parse( "[[1,0]]" ); break;
		}
		var text = row.ToJsonString();
		text = mutation switch {
			"duplicate" => String.Concat( text, "\n", text ),
			"empty" => String.Empty,
			"null" => "null",
			_ => text
		};
		using var source = new MemoryStream( Encoding.UTF8.GetBytes( text ) );
		Assert.Throws<InvalidDataException>( () => PosixDiagnosticCorpus.Read( source ) );
	}

	private static async Task AssertOutcome( RegularExpressionCompileResult result, string input,
		int[][]? spans, string? diagnostic, int? index ) {
		if ( spans is null ) {
			Assert.False( result.IsSuccess );
			Assert.Null( result.Expression );
			Assert.NotNull( result.Diagnostic );
			Assert.Equal( diagnostic, result.Diagnostic.Code.ToString() );
			Assert.Equal( index, result.Diagnostic.PatternIndex );
			Assert.False( String.IsNullOrWhiteSpace( result.Diagnostic.Message ) );
			return;
		}
		Assert.True( result.IsSuccess, result.Diagnostic?.Message );
		Assert.Null( result.Diagnostic );
		await AssertSurfaces( result.Expression!, input, spans );
	}

	private static Stream OpenCorpus() => typeof( PosixDiagnosticTests ).Assembly.GetManifestResourceStream( "PosixDiagnosticCorpus.jsonl" )
		?? throw new InvalidDataException( "Missing diagnostic corpus." );

	private static IPosixRegularExpressionProvider Provider( bool extended ) => extended
		? PosixEreRegularExpressionProvider.Default : PosixBreRegularExpressionProvider.Default;
}
