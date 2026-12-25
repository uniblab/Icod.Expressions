using System.Text;
using System.Text.Json.Nodes;
using Icod.CommandFramework.RegularExpressions;
using Icod.Expressions.Conformance;
using Icod.Expressions.Bre;
using Icod.Expressions.Ere;
using Icod.Expressions.Posix;
using Xunit;
using static Icod.Expressions.Tests.Conformance.PosixMatchAssertions;

namespace Icod.Expressions.Tests.Conformance;

public sealed class PosixBracketTests {
	private static readonly IReadOnlyList<PosixBracketCase> Corpus = PosixBracketCorpus.Read(
		typeof( PosixBracketTests ).Assembly.GetManifestResourceStream( "PosixBracketCorpus.jsonl" )
			?? throw new InvalidDataException( "Missing bracket corpus." )
	);

	public static IEnumerable<object[]> CaseIds() => Corpus.Select( item => new object[] { item.Id } );

	[Theory]
	[MemberData( nameof( CaseIds ) )]
	public async Task StrictProvidersMatchClassifiedBracketAndQuotingCases( string id ) {
		var item = Assert.Single( Corpus, candidate => candidate.Id == id );
		var result = await Provider( item.Dialect == "ERE" ).CompileAsync( item.Pattern,
			new() { IgnoreCase = item.IgnoreCase, NewLineSensitive = item.NewLineSensitive } );
		await AssertOutcome( result, item.Input, item.Posix, item.Diagnostic, item.PatternIndex );
	}

	[Theory]
	[MemberData( nameof( CaseIds ) )]
	public async Task GnuProvidersKeepRecordedBracketBehavior( string id ) {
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
	public void IgnoreCasePreservesOriginalRangeMembers( bool extended ) {
		var provider = Provider( extended );
		foreach ( var pattern in new[] { "[A-z]", "[Z-a]", "[[.Z.]-[.a.]]" } ) {
			var compiled = provider.Compile( pattern, new() { IgnoreCase = true } );
			Assert.True( compiled.IsSuccess, compiled.Diagnostic?.Message );
			Assert.True( compiled.Expression!.Match( "_" ).IsMatch, pattern );
		}
	}

	[Fact]
	public void BreSupportsRequiredAndChosenLiteralEscapes() {
		foreach ( var pattern in new[] { @"\]", @"\+", @"\?", @"\|" } ) {
			var compiled = PosixBreRegularExpressionProvider.Default.Compile( pattern );
			Assert.True( compiled.IsSuccess, compiled.Diagnostic?.Message );
			Assert.Equal( pattern[1].ToString(), compiled.Expression!.Match( pattern[1].ToString() ).Match!.Value );
		}
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public void OriginalPositiveSetsAndTheirCaseCounterpartsRemainMatched( bool extended ) {
		foreach ( var pattern in new[] { "[A-z]", "[Z-a]", "[[.Z.]-[.a.]]", "[A-Z]", "[a-z]",
			"[[:alpha:]]", "[[:upper:]]", "[[:lower:]]" } ) {
			var original = Provider( extended ).Compile( pattern ).Expression!;
			var folded = Provider( extended ).Compile( pattern, new() { IgnoreCase = true } );
			Assert.True( folded.IsSuccess, folded.Diagnostic?.Message );
			var members = Enumerable.Range( 1, 127 ).Select( value => (char)value )
				.Where( value => original.Match( value.ToString() ).IsMatch ).ToHashSet();
			foreach ( var value in Enumerable.Range( 1, 127 ).Select( value => (char)value ) ) {
				var expected = members.Contains( value ) || members.Contains( Char.ToUpperInvariant( value ) ) ||
					members.Contains( Char.ToLowerInvariant( value ) );
				var text = value.ToString();
				Assert.Equal( expected, folded.Expression!.Match( text ).IsMatch );
				Assert.Equal( expected, folded.Expression.Match( RegularExpressionPreparedByteInput.Prepare(
					Encoding.ASCII.GetBytes( text ) ) ).IsMatch );
			}
		}
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public void OriginalDiagnosticPositionsRemainUtf16Offsets( bool extended ) {
		var provider = Provider( extended );
		var badClass = provider.Compile( "😀[[:missing:]]" );
		Assert.Equal( RegularExpressionDiagnosticCode.InvalidCharacterClass, badClass.Diagnostic!.Code );
		Assert.Equal( 3, badClass.Diagnostic.PatternIndex );
		var badRange = provider.Compile( "😀[a-Z]", new() { IgnoreCase = true } );
		Assert.Equal( RegularExpressionDiagnosticCode.InvalidRange, badRange.Diagnostic!.Code );
		Assert.Equal( 2, badRange.Diagnostic.PatternIndex );
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public async Task CaseClosedRangesPreserveSourceCoordinates( bool extended ) {
		var pattern = extended ? "😀([A-z])" : @"😀\([A-z]\)";
		var expression = Provider( extended ).Compile( pattern, new() { IgnoreCase = true } ).Expression!;
		const string input = "x😀_";
		var options = new RegularExpressionMatchOptions { StartIndex = 1, RequireMatchAtStart = true };
		int[][] textSpans = [[1, 4], [3, 4]];
		AssertSpans( textSpans, TextSpans( expression.Match( input, options ) ) );
		AssertSpans( textSpans, TextSpans( await expression.MatchAsync( input, options ) ) );
		var prepared = Assert.IsAssignableFrom<IPreparedCompiledRegularExpression>( expression );
		AssertSpans( textSpans, TextSpans( prepared.MatchPrepared( PreparedRegexInput.Prepare( input ), options ) ) );
		var bytes = Encoding.UTF8.GetBytes( input );
		var byteOptions = new RegularExpressionByteMatchOptions { StartByteOffset = 1, RequireMatchAtStart = true };
		int[][] byteSpans = [[1, 6], [5, 6]];
		AssertSpans( byteSpans, ByteSpans( expression.Match( bytes, matchOptions: byteOptions ) ) );
		AssertSpans( byteSpans, ByteSpans( await expression.MatchAsync( bytes, matchOptions: byteOptions ) ) );
		AssertSpans( byteSpans, ByteSpans( expression.Match( RegularExpressionPreparedByteInput.Prepare( bytes ), byteOptions ) ) );
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public async Task CaseClosedRangeMatchingHonorsWorkLimits( bool extended ) {
		var pattern = extended ? "[A-z]+" : @"[A-z]\{1,\}";
		var limited = Provider( extended ).Compile( pattern, new() { IgnoreCase = true, MaximumMatchStates = 2 } ).Expression!;
		Assert.Equal( RegularExpressionDiagnosticCode.MatchResourceLimitExceeded, limited.Match( "a_a" ).Diagnostic!.Code );
		Assert.Equal( RegularExpressionDiagnosticCode.MatchResourceLimitExceeded,
			( await limited.MatchAsync( RegularExpressionPreparedByteInput.Prepare( Encoding.ASCII.GetBytes( "a_a" ) ) ) ).Diagnostic!.Code );
		var enough = Provider( extended ).Compile( pattern, new() { IgnoreCase = true, MaximumMatchStates = 10_000 } ).Expression!;
		await AssertSurfaces( enough, "a_a", [[0, 3]] );
	}

	[Fact]
	public async Task CancelledMatchDoesNotChangePreparedInput() {
		var expression = PosixEreRegularExpressionProvider.Default.Compile( "[A-z]+", new() { IgnoreCase = true } ).Expression!;
		var input = RegularExpressionPreparedByteInput.Prepare( Encoding.ASCII.GetBytes( "_a_" ) );
		using var cancellation = new CancellationTokenSource();
		cancellation.Cancel();
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => {
			_ = await expression.MatchAsync( input, cancellationToken: cancellation.Token );
		} );
		AssertSpans( [[0, 3]], ByteSpans( await expression.MatchAsync( input ) ) );
	}

	[Fact]
	public async Task ConcurrentRangeMatchesUseIndependentStates() {
		var expression = PosixEreRegularExpressionProvider.Default.Compile( "[Z-a]+", new() { IgnoreCase = true } ).Expression!;
		var input = RegularExpressionPreparedByteInput.Prepare( Encoding.ASCII.GetBytes( "A_z" ) );
		await Task.WhenAll( Enumerable.Range( 0, 32 ).Select( _ => Task.Run( async () => {
			AssertSpans( [[0, 3]], ByteSpans( await expression.MatchAsync( input ) ) );
		} ) ) );
	}

	[Theory]
	[InlineData( "classification" )]
	[InlineData( "diagnostic" )]
	[InlineData( "deviation" )]
	[InlineData( "nativeDeviation" )]
	[InlineData( "posix" )]
	public void CorpusRejectsMalformedClassificationsAndOutcomes( string property ) {
		using var source = typeof( PosixBracketTests ).Assembly.GetManifestResourceStream( "PosixBracketCorpus.jsonl" )!;
		using var reader = new StreamReader( source );
		var row = JsonNode.Parse( reader.ReadLine()! )!;
		row[property] = property switch {
			"classification" => JsonValue.Create( "standard-invalid" ),
			"diagnostic" => JsonValue.Create( "InvalidRange" ),
			"deviation" or "nativeDeviation" => JsonValue.Create( "case-folded-ranges" ),
			_ => JsonNode.Parse( "[[0,999]]" )
		};
		using var mutated = new MemoryStream( Encoding.UTF8.GetBytes( row.ToJsonString() ) );
		Assert.Throws<InvalidDataException>( () => PosixBracketCorpus.Read( mutated ) );
	}

	[Theory]
	[InlineData( "unclosed", "undefined", "reject-malformed-bracket" )]
	[InlineData( "empty-list", "undefined", "reject-malformed-bracket" )]
	[InlineData( "empty-negation", "undefined", "reject-malformed-bracket" )]
	[InlineData( "unknown-class", "undefined", "reject-character-class" )]
	[InlineData( "empty-class", "undefined", "reject-character-class" )]
	[InlineData( "unclosed-class", "undefined", "reject-malformed-bracket" )]
	[InlineData( "unclosed-collating", "undefined", "reject-malformed-bracket" )]
	[InlineData( "unclosed-equivalence", "undefined", "reject-malformed-bracket" )]
	[InlineData( "multi-collating", "standard-invalid", null )]
	[InlineData( "reverse-range", "unspecified", "reject-empty-range" )]
	[InlineData( "folded-reverse-policy", "unspecified", "reject-empty-range" )]
	[InlineData( "equivalence-endpoint", "unspecified", "reject-equivalence-range-endpoint" )]
	[InlineData( "class-endpoint", "undefined", "reject-class-range-endpoint" )]
	public void CorpusRecordsCorrectedClassifications( string suffix, string classification, string? policy ) {
		foreach ( var dialect in new[] { "bre", "ere" } ) {
			var row = ReadFixture( String.Concat( dialect, "-", suffix ) );
			Assert.Equal( classification, row["classification"]!.GetValue<string>() );
			Assert.True( row.ContainsKey( "policy" ) );
			Assert.Equal( policy, row["policy"]?.GetValue<string>() );
		}
	}

	[Theory]
	[InlineData( "missing-policy" )]
	[InlineData( "null-policy" )]
	[InlineData( "unknown-policy" )]
	[InlineData( "wrong-policy" )]
	[InlineData( "policy-on-required" )]
	[InlineData( "policy-on-invalid" )]
	[InlineData( "invalid-with-matching-result" )]
	[InlineData( "required-with-error" )]
	[InlineData( "invalid-with-wrong-diagnostic" )]
	[InlineData( "invalid-with-wrong-section" )]
	[InlineData( "undefined-with-wrong-diagnostic" )]
	[InlineData( "unspecified-with-wrong-policy" )]
	[InlineData( "unspecified-with-wrong-section" )]
	[InlineData( "implementation-with-ere" )]
	[InlineData( "implementation-with-wrong-section" )]
	[InlineData( "null-sections" )]
	[InlineData( "unknown-section" )]
	[InlineData( "null-pattern" )]
	[InlineData( "null-input" )]
	[InlineData( "null-span" )]
	public void CorpusRejectsInvalidPolicyEvidence( string mutation ) {
		var id = mutation switch {
			"policy-on-required" or "required-with-error" or "null-span" => "bre-list",
			"policy-on-invalid" or "invalid-with-matching-result" or "invalid-with-wrong-diagnostic" or
				"invalid-with-wrong-section" => "bre-multi-collating",
			"unspecified-with-wrong-policy" or "unspecified-with-wrong-section" => "bre-reverse-range",
			"implementation-with-ere" or "implementation-with-wrong-section" => "bre-literal-plus-choice",
			_ => "bre-unclosed"
		};
		var row = ReadFixture( id );
		switch ( mutation ) {
			case "missing-policy": row.Remove( "policy" ); break;
			case "null-policy": row["policy"] = null; break;
			case "unknown-policy": row["policy"] = "accept-malformed-bracket"; break;
			case "wrong-policy": row["policy"] = "bre-literal-escape-choice"; break;
			case "policy-on-required":
			case "policy-on-invalid": row["policy"] = "reject-malformed-bracket"; break;
			case "invalid-with-matching-result": row["posix"] = JsonNode.Parse( "[]" ); break;
			case "required-with-error": row["posix"] = null; break;
			case "invalid-with-wrong-diagnostic": row["diagnostic"] = "UnterminatedBracketExpression"; break;
			case "invalid-with-wrong-section": row["sections"] = JsonNode.Parse( "[\"XBD9.3.5\"]" ); break;
			case "undefined-with-wrong-diagnostic": row["diagnostic"] = "InvalidRange"; break;
			case "unspecified-with-wrong-policy": row["policy"] = "reject-class-range-endpoint"; break;
			case "unspecified-with-wrong-section": row["sections"] = JsonNode.Parse( "[\"XBD9.1\",\"XBD9.3.5\"]" ); break;
			case "implementation-with-ere": row["dialect"] = "ERE"; break;
			case "implementation-with-wrong-section": row["sections"] = JsonNode.Parse( "[\"XBD9.3.5\"]" ); break;
			case "null-sections": row["sections"] = null; break;
			case "unknown-section": row["sections"] = JsonNode.Parse( "[\"XBD9.9\"]" ); break;
			case "null-pattern": row["pattern"] = null; break;
			case "null-input": row["input"] = null; break;
			case "null-span": row["posix"] = JsonNode.Parse( "[null]" ); break;
			default: throw new ArgumentOutOfRangeException( nameof( mutation ) );
		}
		using var source = new MemoryStream( Encoding.UTF8.GetBytes( row.ToJsonString() ) );
		Assert.Throws<InvalidDataException>( () => PosixBracketCorpus.Read( source ) );
	}

	[Theory]
	[InlineData( "null" )]
	[InlineData( "{" )]
	[InlineData( "{}" )]
	[InlineData( "[]" )]
	public void CorpusRejectsMalformedJson( string json ) {
		using var source = new MemoryStream( Encoding.UTF8.GetBytes( json ) );
		Assert.Throws<InvalidDataException>( () => PosixBracketCorpus.Read( source ) );
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public void CorpusRejectsEmptyOrDuplicateEvidence( bool duplicate ) {
		var row = ReadFixture( "bre-list" ).ToJsonString();
		var json = duplicate ? String.Concat( row, Environment.NewLine, row ) : String.Empty;
		using var source = new MemoryStream( Encoding.UTF8.GetBytes( json ) );
		Assert.Throws<InvalidDataException>( () => PosixBracketCorpus.Read( source ) );
	}

	private static JsonObject ReadFixture( string id ) {
		using var source = typeof( PosixBracketTests ).Assembly.GetManifestResourceStream( "PosixBracketCorpus.jsonl" )!;
		using var reader = new StreamReader( source );
		while ( reader.ReadLine() is { } line ) {
			var row = JsonNode.Parse( line )!.AsObject();
			if ( row["id"]!.GetValue<string>() == id ) { return row; }
		}
		throw new InvalidDataException( String.Concat( "Missing bracket fixture ", id ) );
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

	private static IPosixRegularExpressionProvider Provider( bool extended ) => extended
		? PosixEreRegularExpressionProvider.Default : PosixBreRegularExpressionProvider.Default;
}
