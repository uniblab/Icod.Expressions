using System.Reflection;
using System.Text;
using System.Text.Json.Nodes;
using Icod.CommandFramework.RegularExpressions;
using Icod.Expressions.Gnu;
using Icod.Expressions.Gnu.Conformance;
using Xunit;
using static Icod.Expressions.Tests.Conformance.PosixMatchAssertions;

namespace Icod.Expressions.Tests.Gnu;

public sealed class GnuCanonicalProfileTests {
	private static readonly GnuProfileManifest Manifest = GnuCanonicalProfileManifest.Read( Open( "GnuCanonicalProfiles.json" ) );
	private static readonly IReadOnlyList<GnuCanonicalProfileCase> Corpus = GnuCanonicalProfileCorpus.Read( Open( "GnuCanonicalProfileCases.jsonl" ) );
	public static IEnumerable<object[]> ProfileNames() => Manifest.Profiles.Select( item => new object[] { item.Name } );
	public static IEnumerable<object[]> CaseIds() => Corpus.Select( item => new object[] { item.Id } );

	[Fact]
	public async Task AwkUsesItsExactGroupAndReferencePolicies() {
		await AssertSurfaces( Compile( @"(a)\1", GnuRegexProfiles.Awk ), "a1", [[0, 2], [0, 1]] );
	}

	[Fact]
	public async Task GrepUsesPatternLfAlternation() {
		await AssertSurfaces( Compile( "a\nb", GnuRegexProfiles.Grep ), "b", [[0, 1]] );
	}

	[Fact]
	public async Task PosixExtendedUsesIndependentAnchors() {
		await AssertSurfaces( Compile( "a$^b", GnuRegexProfiles.PosixExtended ), "a$^b", [] );
	}

	[Fact]
	public async Task EmacsIncludesNulAndExcludesLfFromDot() {
		await AssertSurfaces( Compile( ".", GnuRegexProfiles.Emacs ), "\0", [[0, 1]] );
		await AssertSurfaces( Compile( ".", GnuRegexProfiles.Emacs ), "\n", [] );
	}

	[Theory]
	[MemberData( nameof( ProfileNames ) )]
	public void CanonicalOptionsMatchEveryPinnedBit( string name ) {
		var item = Assert.Single( Manifest.Profiles, p => p.Name == name );
		Assert.Equal( item.NumericMask, ReadMask( Profile( name ) ) );
		Assert.False( Profile( name ).NewlineAnchors ); Assert.Equal( new Rune( '\n' ), Profile( name ).LineSeparator );
		Assert.Equal( 256, Profile( name ).MaximumNestingDepth ); Assert.Equal( int.MaxValue, Profile( name ).MaximumMatchStates );
	}

	[Theory]
	[MemberData( nameof( CaseIds ) )]
	public async Task NamedProfilesMatchTheNativeCorpus( string id ) {
		var item = Assert.Single( Corpus, row => row.Id == id );
		var options = Profile( item.Profile ) with { NewlineAnchors = item.NewlineAnchors, IgnoreCase = item.IgnoreCase, SuppressCaptures = item.SuppressCaptures };
		var compiled = await GnuRegularExpressionProvider.Default.CompileAsync( item.Pattern, options );
		if ( item.Expected is null ) {
			Assert.False( compiled.IsSuccess ); Assert.Null( compiled.Expression );
			Assert.Equal( item.Diagnostic, compiled.Diagnostic!.Code.ToString() ); Assert.Equal( item.PatternIndex, compiled.Diagnostic.PatternIndex );
			return;
		}
		Assert.True( compiled.IsSuccess, compiled.Diagnostic?.Message ); Assert.Equal( item.Pattern, compiled.Expression!.Pattern );
		Assert.Equal( item.CaptureCount, compiled.Expression.CaptureCount ); await AssertSurfaces( compiled.Expression, item.Input, item.Expected );
	}

	public static IEnumerable<object[]> RepeatedCaptureIds() =>
		GnuRepeatedCaptureCases.All.Select( item => new object[] { item.Id } );

	public static IEnumerable<object[]> IntervalSearchIds() =>
		GnuRepeatedCaptureCases.Searches.Select( item => new object[] { item.Id } );

	public static IEnumerable<object[]> ComposedIntervalIds() =>
		GnuRepeatedCaptureCases.Composed.Select( item => new object[] { item.Id } );

	[Theory]
	[MemberData( nameof( IntervalSearchIds ) )]
	public Task UnanchoredIntervalSearchMatchesGnulib( string id ) =>
		AssertIntervalCase( Assert.Single( GnuRepeatedCaptureCases.Searches, candidate => candidate.Id == id ) );

	[Theory]
	[MemberData( nameof( ComposedIntervalIds ) )]
	public Task ComposedIntervalCapturesMatchGnulib( string id ) =>
		AssertIntervalCase( Assert.Single( GnuRepeatedCaptureCases.Composed, candidate => candidate.Id == id ) );

	private static async Task AssertIntervalCase( GnuRepeatedCaptureCase item ) {
		var options = Profile( item.Profile ) with { IgnoreCase = item.IgnoreCase };
		await AssertSurfaces( Compile( item.Pattern, options ), item.Input, item.Expected, item.Start, item.AtStart );
		await AssertSurfaces( Compile( item.Pattern, options with { SuppressCaptures = true } ), item.Input, item.Whole, item.Start, item.AtStart );
	}

	[Fact]
	public async Task ComposedIntervalCapturesRetainSourceValues() {
		var expression = Compile( @"\(😀\?\)\{2,\}\1\(x\)\1" );
		foreach ( var input in new[] { "é😀😀😀x", "é😀😀😀x😀" } ) {
			var textStart = new RegularExpressionMatchOptions { StartIndex = 1, RequireMatchAtStart = true };
			var preparedText = PreparedRegexInput.Prepare( input );
			foreach ( var result in new[] { await expression.MatchAsync( input, textStart ), Prepared( expression ).MatchPrepared( preparedText, textStart ) } ) {
				AssertSpans( [[1, input.Length], [5, 7], [-1, -1]], TextSpans( result ) );
				Assert.Equal( "😀", result.Match!.Captures[0].Value );
			}
			var bytes = Encoding.UTF8.GetBytes( input );
			var decoding = new RegularExpressionInputOptions { DecodingMode = Icod.CommandFramework.Text.TextDecodingMode.Utf8 };
			var byteStart = new RegularExpressionByteMatchOptions { StartByteOffset = 2, RequireMatchAtStart = true };
			var preparedBytes = RegularExpressionPreparedByteInput.Prepare( bytes, decoding );
			foreach ( var result in new[] { expression.Match( bytes, decoding, byteStart ), await expression.MatchAsync( preparedBytes, byteStart ) } ) {
				AssertSpans( [[2, bytes.Length], [10, 14], [-1, -1]], ByteSpans( result ) );
				Assert.Equal( "😀"u8.ToArray(), result.Match!.Captures[0].Value.ToArray() );
			}
		}
	}

	[Theory]
	[InlineData( @"\(a*😀*\)\{2,\}\1a*\1$", "é😀a😀a😀a😀a" )]
	[InlineData( @"\(a*😀*\)\{2,\}\1😀*", "é😀a😀a😀a😀a" )]
	[InlineData( @"\(a*😀*\)\{2,\}\1", "é😀a😀a😀a😀a" )]
	[InlineData( @"\(a*😀*\)\{2,\}\1\1$", "é😀a😀a😀a😀" )]
	public async Task RetriedIntervalCaptureUsesOriginalSourceOffsets( string pattern, string input ) {
		var expression = Compile( pattern );
		var textStart = new RegularExpressionMatchOptions { StartIndex = 1, RequireMatchAtStart = true };
		var prepared = PreparedRegexInput.Prepare( input );
		foreach ( var match in new[] { await expression.MatchAsync( input, textStart ), Prepared( expression ).MatchPrepared( prepared, textStart ) } ) {
			AssertSpans( [[1, input.Length], [6, 9]], TextSpans( match ) );
			Assert.Equal( "a😀", match.Match!.Captures[0].Value );
		}
		var bytes = Encoding.UTF8.GetBytes( input );
		var decoding = new RegularExpressionInputOptions { DecodingMode = Icod.CommandFramework.Text.TextDecodingMode.Utf8 };
		var byteStart = new RegularExpressionByteMatchOptions { StartByteOffset = 2, RequireMatchAtStart = true };
		var preparedBytes = RegularExpressionPreparedByteInput.Prepare( bytes, decoding );
		foreach ( var match in new[] { expression.Match( bytes, decoding, byteStart ), await expression.MatchAsync( preparedBytes, byteStart ) } ) {
			AssertSpans( [[2, bytes.Length], [11, 16]], ByteSpans( match ) );
			Assert.Equal( "a😀"u8.ToArray(), match.Match!.Captures[0].Value.ToArray() );
		}
	}

	[Fact]
	public async Task ConsumingIntervalRegistersUseOriginalSourceCoordinates() {
		const string input = "éb😀😀😀😀😀";
		var expression = Compile( @"\(😀*b*\)\{2,\}\1😀*\1$" );
		var textStart = new RegularExpressionMatchOptions { StartIndex = 1, RequireMatchAtStart = true };
		var prepared = PreparedRegexInput.Prepare( input );
		foreach ( var match in new[] { await expression.MatchAsync( input, textStart ), Prepared( expression ).MatchPrepared( prepared, textStart ) } ) {
			AssertSpans( [[1, 12], [4, 6]], TextSpans( match ) );
			Assert.Equal( "😀", match.Match!.Captures[0].Value );
		}
		var bytes = Encoding.UTF8.GetBytes( input );
		var decoding = new RegularExpressionInputOptions { DecodingMode = Icod.CommandFramework.Text.TextDecodingMode.Utf8 };
		var byteStart = new RegularExpressionByteMatchOptions { StartByteOffset = 2, RequireMatchAtStart = true };
		var preparedBytes = RegularExpressionPreparedByteInput.Prepare( bytes, decoding );
		foreach ( var match in new[] { expression.Match( bytes, decoding, byteStart ), await expression.MatchAsync( preparedBytes, byteStart ) } ) {
			AssertSpans( [[2, 23], [7, 11]], ByteSpans( match ) );
			Assert.Equal( "😀"u8.ToArray(), match.Match!.Captures[0].Value.ToArray() );
		}
	}

	[Theory]
	[InlineData( @"\(a*\|😀*\)\{2,\}\1\1", "é😀aaaa", 6, 1, 9, 2, "" )]
	[InlineData( @"\(😀*\|b*\)\{2,\}\1", "é😀bb", 5, 3, 8, 6, "😀" )]
	public async Task AlternatingIntervalRegistersUseOriginalSourceCoordinates( string pattern, string input, int textEnd, int textCaptureEnd, int byteEnd, int byteCaptureEnd, string value ) {
		var expression = Compile( pattern );
		var textStart = new RegularExpressionMatchOptions { StartIndex = 1, RequireMatchAtStart = true };
		var prepared = PreparedRegexInput.Prepare( input );
		foreach ( var match in new[] { await expression.MatchAsync( input, textStart ), Prepared( expression ).MatchPrepared( prepared, textStart ) } ) {
			AssertSpans( [[1, textEnd], [1, textCaptureEnd]], TextSpans( match ) );
			Assert.Equal( value, match.Match!.Captures[0].Value );
		}
		var bytes = Encoding.UTF8.GetBytes( input );
		var decoding = new RegularExpressionInputOptions { DecodingMode = Icod.CommandFramework.Text.TextDecodingMode.Utf8 };
		var byteStart = new RegularExpressionByteMatchOptions { StartByteOffset = 2, RequireMatchAtStart = true };
		var preparedBytes = RegularExpressionPreparedByteInput.Prepare( bytes, decoding );
		foreach ( var match in new[] { expression.Match( bytes, decoding, byteStart ), await expression.MatchAsync( preparedBytes, byteStart ) } ) {
			AssertSpans( [[2, byteEnd], [2, byteCaptureEnd]], ByteSpans( match ) );
			Assert.Equal( Encoding.UTF8.GetBytes( value ), match.Match!.Captures[0].Value.ToArray() );
		}
	}

	[Fact]
	public async Task AlternatingIntervalRegistersRespectWorkLimitsAndReuse() {
		const string pattern = GnuRepeatedCaptureCases.AlternatingSearch + @"\1";
		var limited = Compile( pattern, GnuRegexProfiles.PosixBasic with { MaximumMatchStates = 512 } );
		Assert.Equal( RegularExpressionDiagnosticCode.MatchResourceLimitExceeded, limited.Match( "baaaa" ).Diagnostic!.Code );
		var expression = Compile( pattern, GnuRegexProfiles.PosixBasic with { MaximumMatchStates = 4096 } );
		using var cancelled = new CancellationTokenSource();
		cancelled.Cancel();
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => await expression.MatchAsync( "baaaa", cancellationToken: cancelled.Token ) );
		await Task.WhenAll( Enumerable.Range( 0, 12 ).Select( index => Task.Run( () => {
			var empty = index % 2 == 0;
			AssertSpans( empty ? [[0, 4], [0, 0]] : [[0, 3], [0, 1]], TextSpans( expression.Match( empty ? "baaaa" : "aba" ) ) );
		} ) ) );
	}

	[Fact]
	public async Task LaterGroupReferencesRetainStructuralUtf8Captures() {
		const string input = "é😀aaa😀😀";
		var expression = Compile( @"\(a*😀*\)\{2,\}\1\1\(😀\)\2$" );
		var textStart = new RegularExpressionMatchOptions { StartIndex = 1, RequireMatchAtStart = true };
		var prepared = PreparedRegexInput.Prepare( input );
		foreach ( var match in new[] { await expression.MatchAsync( input, textStart ), Prepared( expression ).MatchPrepared( prepared, textStart ) } ) {
			AssertSpans( [[1, 10], [3, 4], [-1, -1]], TextSpans( match ) );
			Assert.Equal( "a", match.Match!.Captures[0].Value );
			Assert.Null( match.Match.Captures[1].Value );
		}
		var bytes = Encoding.UTF8.GetBytes( input );
		var decoding = new RegularExpressionInputOptions { DecodingMode = Icod.CommandFramework.Text.TextDecodingMode.Utf8 };
		var byteStart = new RegularExpressionByteMatchOptions { StartByteOffset = 2, RequireMatchAtStart = true };
		var preparedBytes = RegularExpressionPreparedByteInput.Prepare( bytes, decoding );
		foreach ( var match in new[] { expression.Match( bytes, decoding, byteStart ), await expression.MatchAsync( preparedBytes, byteStart ) } ) {
			AssertSpans( [[2, 17], [6, 7], [-1, -1]], ByteSpans( match ) );
			Assert.Equal( "a"u8.ToArray(), match.Match!.Captures[0].Value.ToArray() );
			Assert.True( match.Match.Captures[1].Value.IsEmpty );
		}
	}

	[Fact]
	public async Task LaterGroupRegistersRespectWorkLimitsAndReuse() {
		const string pattern = GnuRepeatedCaptureCases.RunSearch + @"\1\(b\)\2$";
		var limited = Compile( pattern, GnuRegexProfiles.PosixBasic with { MaximumMatchStates = 1024 } );
		Assert.Equal( RegularExpressionDiagnosticCode.MatchResourceLimitExceeded, limited.Match( "baaabb" ).Diagnostic!.Code );
		var expression = Compile( pattern, GnuRegexProfiles.PosixBasic with { MaximumMatchStates = 8192 } );
		using var cancelled = new CancellationTokenSource();
		cancelled.Cancel();
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => await expression.MatchAsync( "baaabb", cancellationToken: cancelled.Token ) );
		await Task.WhenAll( Enumerable.Range( 0, 12 ).Select( index => Task.Run( () => {
			var later = index % 2 == 0;
			AssertSpans( later ? [[0, 9], [3, 5], [-1, -1]] : [[0, 6], [1, 2], [-1, -1]], TextSpans( expression.Match( later ? "babababbb" : "baaabb" ) ) );
		} ) ) );
	}

	[Theory]
	[InlineData( GnuRepeatedCaptureCases.RunSearch + @"a*\1$", "baaaaa", 2, 3 )]
	[InlineData( GnuRepeatedCaptureCases.RunSearch + @"a*\1$", "babababa", 3, 5 )]
	[InlineData( GnuRepeatedCaptureCases.RunSearch + "b*", "babababa", 3, 5 )]
	[InlineData( GnuRepeatedCaptureCases.RunSearch, "babababa", 3, 5 )]
	[InlineData( @"\(a*b*\)\{2,\}\1\1$", "bababab", 3, 5 )]
	public async Task RetriedIntervalRegistersRespectWorkLimitsAndConcurrentReuse( string pattern, string input, int captureStart, int captureEnd ) {
		var limited = Compile( pattern, GnuRegexProfiles.PosixBasic with { MaximumMatchStates = 1024 } );
		Assert.Equal( RegularExpressionDiagnosticCode.MatchResourceLimitExceeded, limited.Match( input ).Diagnostic!.Code );
		var expression = Compile( pattern, GnuRegexProfiles.PosixBasic with { MaximumMatchStates = 4096 } );
		using var cancelled = new CancellationTokenSource();
		cancelled.Cancel();
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => await expression.MatchAsync( input, cancellationToken: cancelled.Token ) );
		await Task.WhenAll( Enumerable.Range( 0, 12 ).Select( index => Task.Run( () => {
			var later = index % 2 == 0;
			AssertSpans( later ? [[0, input.Length], [captureStart, captureEnd]] : [[0, 6], [1, 3]], TextSpans( expression.Match( later ? input : "bababa" ) ) );
		} ) ) );
	}

	[Fact]
	public async Task ComposedIntervalWorkIsBoundedAndSearchLocal() {
		const string pattern = @"b*\(a\?\)\{2,\}\1x\1";
		var limited = Compile( pattern, GnuRegexProfiles.PosixBasic with { MaximumMatchStates = 8 } );
		Assert.Equal( RegularExpressionDiagnosticCode.MatchResourceLimitExceeded, limited.Match( "bbaaax" ).Diagnostic!.Code );
		var expression = Compile( pattern, GnuRegexProfiles.PosixBasic with { MaximumMatchStates = 4096 } );
		using var cancelled = new CancellationTokenSource();
		cancelled.Cancel();
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => await expression.MatchAsync( "bbaaax", cancellationToken: cancelled.Token ) );
		await Task.WhenAll( Enumerable.Range( 0, 12 ).Select( i => Task.Run( () => {
			var input = i % 2 == 0 ? "bbaaax" : "baaaxa";
			AssertSpans( i % 2 == 0 ? [[0, 6], [4, 5]] : [[0, 6], [3, 4]], TextSpans( expression.Match( input ) ) );
		} ) ) );
		await AssertSurfaces( Icod.Expressions.Bre.Provider.Default.Compile( @"^a*\(a\)\{2,\}\1$" ).Expression!, "aaaa", [[0, 4], [2, 3]] );
	}

	[Fact]
	public async Task UnanchoredIntervalSearchUsesOriginalSourceOffsets() {
		const string input = "é😀😀😀😀!";
		var expression = Compile( @"\(😀\?\)\{2,\}\1" );
		var preparedText = PreparedRegexInput.Prepare( input );
		var textStart = new RegularExpressionMatchOptions { StartIndex = 1 };
		AssertSpans( [], TextSpans( expression.Match( input ) ) );
		AssertSpans( [], TextSpans( Prepared( expression ).MatchPrepared( preparedText, new RegularExpressionMatchOptions() ) ) );
		foreach ( var result in new[] { await expression.MatchAsync( input, textStart ), Prepared( expression ).MatchPrepared( preparedText, textStart ) } ) {
			AssertSpans( [[1, 9], [7, 9]], TextSpans( result ) );
			Assert.Equal( "😀", result.Match!.Captures[0].Value );
		}
		Assert.Equal( RegularExpressionDiagnosticCode.InvalidStartIndex, expression.Match( input, new() { StartIndex = 2 } ).Diagnostic!.Code );

		var bytes = Encoding.UTF8.GetBytes( input );
		var decoding = new RegularExpressionInputOptions { DecodingMode = Icod.CommandFramework.Text.TextDecodingMode.Utf8 };
		var preparedBytes = RegularExpressionPreparedByteInput.Prepare( bytes, decoding );
		var byteStart = new RegularExpressionByteMatchOptions { StartByteOffset = 2 };
		AssertSpans( [], ByteSpans( expression.Match( bytes, decoding ) ) );
		AssertSpans( [], ByteSpans( expression.Match( preparedBytes ) ) );
		foreach ( var result in new[] { expression.Match( bytes, decoding, byteStart ), await expression.MatchAsync( preparedBytes, byteStart ) } ) {
			AssertSpans( [[2, 18], [14, 18]], ByteSpans( result ) );
			Assert.Equal( "😀"u8.ToArray(), result.Match!.Captures[0].Value.ToArray() );
		}
		Assert.Equal( RegularExpressionDiagnosticCode.InvalidStartByteOffset, expression.Match( preparedBytes, new() { StartByteOffset = 3 } ).Diagnostic!.Code );
	}

	[Fact]
	public async Task UnanchoredIntervalSearchChargesWorkAndIsolatesAttempts() {
		const string pattern = @"\(a\?\)\{2,\}\1";
		const string input = "zaaaa!";
		var exact = new RegularExpressionMatchOptions { RequireMatchAtStart = true };
		var limitedDuringSearch = false;
		var completed = false;
		for ( var budget = 1; budget <= 64; budget++ ) {
			var limited = Compile( pattern, GnuRegexProfiles.PosixBasic with { MaximumMatchStates = budget } );
			var atStart = limited.Match( input, exact );
			var search = limited.Match( input );
			if ( search.IsSuccess ) {
				AssertSpans( [], TextSpans( search ) );
				completed = true;
				break;
			}
			Assert.Equal( RegularExpressionDiagnosticCode.MatchResourceLimitExceeded, search.Diagnostic!.Code );
			limitedDuringSearch |= atStart.IsSuccess;
		}
		Assert.True( limitedDuringSearch );
		Assert.True( completed );

		var expression = GnuBasicRegularExpressionProvider.Default.Compile( pattern ).Expression!;
		using var cancelled = new CancellationTokenSource();
		cancelled.Cancel();
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => await expression.MatchAsync( input, cancellationToken: cancelled.Token ) );
		await Task.WhenAll( Enumerable.Range( 0, 12 ).Select( i => Task.Run( () => {
			var start = i % 2;
			AssertSpans( start == 0 ? [] : [[1, 5], [4, 5]], TextSpans( expression.Match( input, new() { StartIndex = start } ) ) );
		} ) ) );
	}

	[Theory]
	[MemberData( nameof( RepeatedCaptureIds ) )]
	public async Task BackreferencesToRepeatedCapturesMatchGnulib( string id ) {
		var item = Assert.Single( GnuRepeatedCaptureCases.All, candidate => candidate.Id == id );
		var options = Profile( item.Profile ) with { IgnoreCase = item.IgnoreCase };
		await AssertSurfaces( Compile( item.Pattern, options ), item.Input, item.Expected );
		await AssertSurfaces( Compile( item.Pattern, options with { SuppressCaptures = true } ), item.Input, item.Whole );
	}

	[Fact]
	public async Task RequiredEmptyCaptureRetainsStrictBreSelection() {
		const string pattern = @"\(a*\)\{2\}\1";
		await AssertSurfaces( Icod.Expressions.Bre.Provider.Default.Compile( pattern ).Expression!, "aaa", [[0, 3], [3, 3]] );
		await AssertSurfaces( GnuBasicRegularExpressionProvider.Default.Compile( pattern ).Expression!, "aaa", [] );
		const string variable = @"^\(a*b*\)\{2,\}\1$";
		await AssertSurfaces( Icod.Expressions.Bre.Provider.Default.Compile( variable ).Expression!, "baba", [] );
		await AssertSurfaces( GnuBasicRegularExpressionProvider.Default.Compile( variable ).Expression!, "baba", [[0, 4], [1, 3]] );
	}

	[Fact]
	public async Task VariableIntervalsReturnOriginalUtf8AndUtf16Spans() {
		const string input = "x😀😀😀!";
		var expression = Compile( @"^x\(😀\?\)\{2,\}\1!$" );
		var text = await expression.MatchAsync( input );
		AssertSpans( [[0, 8], [5, 7]], TextSpans( text ) );
		Assert.Equal( "😀", text.Match!.Captures[0].Value );
		var bytes = Encoding.UTF8.GetBytes( input );
		var decoding = new RegularExpressionInputOptions { DecodingMode = Icod.CommandFramework.Text.TextDecodingMode.Utf8 };
		var prepared = RegularExpressionPreparedByteInput.Prepare( bytes, decoding );
		foreach ( var result in new[] { expression.Match( bytes, decoding ), await expression.MatchAsync( prepared ) } ) {
			AssertSpans( [[0, 14], [9, 13]], ByteSpans( result ) );
			Assert.Equal( "😀"u8.ToArray(), result.Match!.Captures[0].Value.ToArray() );
		}
	}

	[Fact]
	public async Task VariableIntervalSearchesKeepIndependentWorkAndRegisters() {
		const string pattern = @"^\(a*b*\)\{2,\}\1$";
		var profile = GnuRegexProfiles.PosixBasic;
		var limited = Compile( pattern, profile with { MaximumMatchStates = 8 } );
		Assert.Equal( RegularExpressionDiagnosticCode.MatchResourceLimitExceeded, limited.Match( "baba" ).Diagnostic!.Code );
		var expression = Compile( pattern, profile with { MaximumMatchStates = 4096, IgnoreCase = true } );
		using var cancelled = new CancellationTokenSource();
		cancelled.Cancel();
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => await expression.MatchAsync( "baba", cancellationToken: cancelled.Token ) );
		await Task.WhenAll( Enumerable.Range( 0, 12 ).Select( i => Task.Run( () => {
			var input = i % 2 == 0 ? "bABa" : "aaa";
			var result = expression.Match( input );
			AssertSpans( i % 2 == 0 ? [[0, 4], [1, 3]] : [], TextSpans( result ) );
			if ( result.Match is { } match ) { Assert.Equal( "AB", match.Captures[0].Value ); }
		} ) ) );
	}

	[Fact]
	public async Task RepeatedCaptureClosesUseDecodedPositions() {
		const string input = "ééé";
		var bytes = Encoding.UTF8.GetBytes( input );
		var decoding = new RegularExpressionInputOptions { DecodingMode = Icod.CommandFramework.Text.TextDecodingMode.Utf8 };
		var prepared = RegularExpressionPreparedByteInput.Prepare( bytes, decoding );
		var distinct = Compile( @"^\(é\?\)\{2\}\1$" );
		AssertSpans( [[0, 3], [1, 2]], TextSpans( distinct.Match( input ) ) );
		AssertSpans( [[0, 6], [2, 4]], ByteSpans( distinct.Match( bytes, decoding ) ) );
		AssertSpans( [[0, 6], [2, 4]], ByteSpans( await distinct.MatchAsync( prepared ) ) );
		var shared = Compile( @"\(é*\)\{2\}\1" );
		AssertSpans( [], TextSpans( shared.Match( input ) ) );
		AssertSpans( [], ByteSpans( shared.Match( prepared ) ) );
	}

	[Fact]
	public async Task RepeatedCaptureSearchHonorsBudgetsAndDisabledReferences() {
		const string pattern = @"\(a*\)\{2\}\1";
		var basic = GnuRegexProfiles.PosixBasic;
		var limited = Compile( pattern, basic with { MaximumMatchStates = 1 } );
		Assert.Equal( RegularExpressionDiagnosticCode.MatchResourceLimitExceeded, limited.Match( "aaa" ).Diagnostic!.Code );
		var expression = Compile( @"^\(a\?\)\{2\}\1$" );
		using var cancelled = new CancellationTokenSource();
		cancelled.Cancel();
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => await expression.MatchAsync( "aaa", cancellationToken: cancelled.Token ) );
		await AssertSurfaces( expression, "aaa", [[0, 3], [1, 2]] );
		await AssertSurfaces( expression, "aa", [] );
		await AssertSurfaces( expression, "aaa", [[0, 3], [1, 2]] );
		await AssertSurfaces( Compile( pattern, basic with { DisableBackReferences = true } ), "aaa1", [[0, 4], [3, 3]] );
	}

	[Fact]
	public void PublicInventoryAndDefaultsMatchThePinnedManifest() {
		Assert.Equal( GnuCanonicalProfileManifest.Revision, GnuRegexProfiles.GnulibRevision );
		var names = typeof(GnuRegexProfiles).GetProperties( BindingFlags.Public | BindingFlags.Static ).Select( p => p.Name ).OrderBy( n => n, StringComparer.Ordinal );
		Assert.Equal( Manifest.Profiles.Select( p => p.Name ).OrderBy( n => n, StringComparer.Ordinal ), names );
		Assert.Equal( GnuRegexProfiles.PosixBasic, new GnuRegexOptions() );
		Assert.Equal( 23, BitMappings.Length );
		Assert.Equal( BitMappings.Select( m => m.Property ).OrderBy( n => n, StringComparer.Ordinal ),
			typeof(GnuRegexOptions).GetProperties().Where( p => p.PropertyType == typeof(bool) && p.Name != nameof(GnuRegexOptions.NewlineAnchors) ).Select( p => p.Name ).OrderBy( n => n, StringComparer.Ordinal ) );
		Assert.All( Corpus.GroupBy( item => item.Profile ), group => Assert.Equal( 54, group.Count() ) );
	}

	[Theory]
	[InlineData( "Ed", "PosixBasic" )]
	[InlineData( "Sed", "PosixBasic" )]
	[InlineData( "PosixEgrep", "Egrep" )]
	public void AliasesShareImmutableCanonicalValues( string alias, string target ) {
		Assert.Same( Profile( target ), Profile( alias ) );
		var original = Profile( alias ); var changed = original with { IgnoreCase = true, NewlineAnchors = true, MaximumMatchStates = 8 };
		Assert.NotEqual( original, changed ); Assert.False( Profile( alias ).IgnoreCase ); Assert.False( Profile( target ).NewlineAnchors );
		Assert.Equal( int.MaxValue, Profile( alias ).MaximumMatchStates );
	}

	[Fact]
	public async Task DefaultInterfaceAndLegacyProvidersKeepDistinctContracts() {
		IGnuRegularExpressionProvider provider = GnuRegularExpressionProvider.Default;
		await AssertSurfaces( provider.Compile( @"a\+" ).Expression!, "aaa", [[0, 3]] );
		await AssertSurfaces( ( await provider.CompileAsync( @"a\+" ) ).Expression!, "aaa", [[0, 3]] );
		await AssertSurfaces( Icod.Expressions.Bre.PosixBreRegularExpressionProvider.Default.Compile( @"a\+" ).Expression!, "a+", [[0, 2]] );
		Assert.Equal( RegularExpressionDiagnosticCode.InvalidBackReference,
			Icod.Expressions.Ere.PosixEreRegularExpressionProvider.Default.Compile( @"(a)\1" ).Diagnostic!.Code );
		await AssertSurfaces( Compile( @"(a)\1", GnuRegexProfiles.PosixExtended ), "aa", [[0, 2], [0, 1]] );
		await AssertSurfaces( GnuExtendedRegularExpressionProvider.Default.Compile( "a^b" ).Expression!, "a^b", [[0, 3]] );
		await AssertSurfaces( Compile( "a^b", GnuRegexProfiles.PosixExtended ), "a^b", [] );
		Assert.Null( RegularExpressionOptions.GnuEmacsCompatibility.DotMatchesNewline );
	}

	[Theory]
	[MemberData( nameof( ProfileNames ) )]
	public async Task CallerOverridesStayIndependentOfProfileDefaults( string name ) {
		var original = Profile( name );
		await AssertSurfaces( Compile( ".", original with { DotMatchesNull = true } ), "\0", [[0, 1]] );
		await AssertSurfaces( Compile( ".", original with { DotMatchesNull = false } ), "\0", [] );
		await AssertSurfaces( Compile( ".", original with { DotMatchesNewline = true } ), "\n", [[0, 1]] );
		await AssertSurfaces( Compile( ".", original with { DotMatchesNewline = false } ), "\n", [] );
		await AssertSurfaces( Compile( "[^a]", original with { NegatedBracketExcludesNewline = true } ), "\n", [] );
		await AssertSurfaces( Compile( "[^a]", original with { NegatedBracketExcludesNewline = false } ), "\n", [[0, 1]] );
		await AssertSurfaces( Compile( "[[:digit:]]", original with { RecognizeCharacterClasses = false } ), ":]", [[0, 2]] );
		Assert.Equal( Assert.Single( Manifest.Profiles, item => item.Name == name ).NumericMask, ReadMask( original ) );
	}

	[Theory]
	[MemberData( nameof( ProfileNames ) )]
	public void ReferencesAgreeWithIndependentBinaryEnumeration( string name ) {
		var spec = Assert.Single( Manifest.Profiles, item => item.Name == name );
		var bare = ( spec.NumericMask & GnuCanonicalProfileManifest.Bits["RE_NO_BK_PARENS"] ) != 0;
		var noReferences = ( spec.NumericMask & GnuCanonicalProfileManifest.Bits["RE_NO_BK_REFS"] ) != 0;
		var expression = Compile( String.Concat( Group( bare, "a*" ), @"\1" ), Profile( name ) );
		for ( var length = 0; length <= 6; length++ ) {
			for ( var bits = 0; bits < 1 << length; bits++ ) {
				var input = new string( Enumerable.Range( 0, length ).Select( i => ( bits & ( 1 << i ) ) == 0 ? 'a' : '1' ).ToArray() );
				for ( var start = 0; start <= input.Length; start++ ) {
					int[][] expected;
					if ( noReferences ) {
						var digit = input.IndexOf( '1', start );
						expected = digit < 0 ? [] : [[start, digit + 1], [start, digit]];
					} else {
						var count = 0; while ( start + count < input.Length && input[start + count] == 'a' ) { count++; }
						var half = count / 2; expected = [[start, start + 2 * half], [start, start + half]];
					}
					AssertSpans( expected, TextSpans( expression.Match( input, new() { StartIndex = start } ) ) );
				}
			}
		}
	}

	[Theory]
	[MemberData( nameof( ProfileNames ) )]
	public void ComposedAlternativesAgreeWithIndependentSearch( string name ) {
		var spec = Assert.Single( Manifest.Profiles, item => item.Name == name );
		var bare = ( spec.NumericMask & GnuCanonicalProfileManifest.Bits["RE_NO_BK_VBAR"] ) != 0;
		var expression = Compile( String.Concat( "ab", bare ? "|" : @"\|", "a" ), Profile( name ) with { LimitedOperators = false } );
		for ( var length = 0; length <= 6; length++ ) {
			for ( var bits = 0; bits < 1 << length; bits++ ) {
				var input = new string( Enumerable.Range( 0, length ).Select( i => ( bits & ( 1 << i ) ) == 0 ? 'a' : 'b' ).ToArray() );
				var prepared = PreparedRegexInput.Prepare( input );
				for ( var start = 0; start <= input.Length; start++ ) {
					foreach ( var atStart in new[] { false, true } ) {
						var found = input.IndexOf( 'a', start );
						int[][] expected = found < 0 || atStart && found != start ? [] : [[found, found + ( found + 1 < input.Length && input[found + 1] == 'b' ? 2 : 1 )]];
						var options = new RegularExpressionMatchOptions { StartIndex = start, RequireMatchAtStart = atStart };
						AssertSpans( expected, TextSpans( expression.Match( input, options ) ) );
						AssertSpans( expected, TextSpans( Prepared( expression ).MatchPrepared( prepared, options ) ) );
					}
				}
			}
		}
	}

	[Theory]
	[MemberData( nameof( ProfileNames ) )]
	public async Task SourceValuesAndOffsetsRemainAuthoritative( string name ) {
		var original = Profile( name );
		var bare = original.BareGroupParentheses;
		var input = original.DisableBackReferences ? "xzz😀a1" : "xzz😀aa";
		var expression = Compile( String.Concat( "zz😀", Group( bare, "a" ), @"\1" ), original );
		foreach ( var result in new[] { expression.Match( input ), await expression.MatchAsync( input ), Prepared( expression ).MatchPrepared( PreparedRegexInput.Prepare( input ), new RegularExpressionMatchOptions() ) } ) {
			AssertSpans( [[1, 7], [5, 6]], TextSpans( result ) ); Assert.Equal( input[1..], result.Match!.Value ); Assert.Equal( "a", result.Match.Captures[0].Value );
		}
		var bytes = Encoding.UTF8.GetBytes( input ); var decoding = new RegularExpressionInputOptions { DecodingMode = Icod.CommandFramework.Text.TextDecodingMode.Utf8 };
		var prepared = RegularExpressionPreparedByteInput.Prepare( bytes, decoding );
		foreach ( var result in new[] { expression.Match( bytes, decoding ), await expression.MatchAsync( bytes, decoding ), expression.Match( prepared ), await expression.MatchAsync( prepared ) } ) {
			AssertSpans( [[1, 9], [7, 8]], ByteSpans( result ) ); Assert.Equal( bytes[1..], result.Match!.Value.ToArray() ); Assert.Equal( "a"u8.ToArray(), result.Match.Captures[0].Value.ToArray() );
		}
		Assert.Equal( RegularExpressionDiagnosticCode.InvalidStartByteOffset,
			expression.Match( bytes, decoding, new() { StartByteOffset = 4 } ).Diagnostic!.Code );
	}

	[Theory]
	[MemberData( nameof( ProfileNames ) )]
	public void FiniteBudgetsMatchTheExistingGnuWorkContract( string name ) {
		var profile = Profile( name ); var pattern = String.Concat( "zz", Group( profile.BareGroupParentheses, "a" ), @"\1" );
		var input = profile.DisableBackReferences ? "xxzza1" : "xxzzaa";
		var failures = 0; var successes = 0;
		for ( var budget = 1; budget <= 64; budget++ ) {
			var options = profile with { MaximumMatchStates = budget };
			var existing = new GnuBasicRegularExpressionProvider( PosixCLocaleRegularExpressionCharacterClassProvider.Instance ).Compile( pattern,
				new() { BareGroupParentheses = profile.BareGroupParentheses, DisableBackReferences = profile.DisableBackReferences, MaximumMatchStates = budget } ).Expression!;
			var expression = Compile( pattern, options ); var before = existing.Match( input ); var after = expression.Match( input );
			var prepared = Prepared( expression ).MatchPrepared( PreparedRegexInput.Prepare( input ), new RegularExpressionMatchOptions() );
			Assert.Equal( before.IsSuccess, after.IsSuccess ); Assert.Equal( before.Diagnostic, after.Diagnostic );
			Assert.Equal( after.IsSuccess, prepared.IsSuccess ); Assert.Equal( after.Diagnostic, prepared.Diagnostic );
			if ( before.IsSuccess ) { successes++; AssertSpans( TextSpans( before ), TextSpans( after ) ); AssertSpans( TextSpans( after ), TextSpans( prepared ) ); }
			else { failures++; Assert.Equal( RegularExpressionDiagnosticCode.MatchResourceLimitExceeded, after.Diagnostic!.Code ); }
		}
		Assert.True( failures > 0 ); Assert.True( successes > 0 );
	}

	[Theory]
	[MemberData( nameof( ProfileNames ) )]
	public async Task ManagedSeparatorsAndInvalidEncodingPoliciesRemainExplicit( string name ) {
		var options = Profile( name ) with { LineSeparator = new Rune( '\0' ), NewlineAnchors = true, DotMatchesNull = true, DotMatchesNewline = false, NegatedBracketExcludesNewline = true };
		await AssertSurfaces( Compile( "^a$", options ), "x\0a\0y", [[2, 3]] );
		await AssertSurfaces( Compile( ".", options ), "\0", [] );
		await AssertSurfaces( Compile( ".", options with { DotMatchesNewline = true } ), "\0", [[0, 1]] );
		await AssertSurfaces( Compile( "[^a]", options ), "\0", [] );
		await AssertSurfaces( Compile( "[^a]", options with { NegatedBracketExcludesNewline = false } ), "\0", [[0, 1]] );
		var expression = Compile( "a", Profile( name ) ); var bytes = new byte[] { 0xff, 0x61 };
		foreach ( var policy in new[] { Icod.CommandFramework.Text.InvalidEncodingPolicy.PreserveBytes, Icod.CommandFramework.Text.InvalidEncodingPolicy.Replace } ) {
			var decoding = new RegularExpressionInputOptions { DecodingMode = Icod.CommandFramework.Text.TextDecodingMode.Utf8, InvalidEncodingPolicy = policy };
			AssertSpans( [[1, 2]], ByteSpans( expression.Match( bytes, decoding ) ) );
			AssertSpans( [[1, 2]], ByteSpans( expression.Match( RegularExpressionPreparedByteInput.Prepare( bytes, decoding ) ) ) );
		}
		var throwing = new RegularExpressionInputOptions { InvalidEncodingPolicy = Icod.CommandFramework.Text.InvalidEncodingPolicy.Throw };
		var error = Assert.Throws<DecoderFallbackException>( () => expression.Match( bytes, throwing ) );
		Assert.Equal( 0, error.Index );
		Assert.Equal( new byte[] { 0xff }, error.BytesUnknown );
	}

	[Theory]
	[MemberData( nameof( ProfileNames ) )]
	public async Task DiagnosticsCancellationAndNestingStayControlled( string name ) {
		var options = Profile( name );
		var invalid = GnuRegularExpressionProvider.Default.Compile( "😀[", options );
		Assert.Equal( RegularExpressionDiagnosticCode.UnterminatedBracketExpression, invalid.Diagnostic!.Code ); Assert.Equal( 2, invalid.Diagnostic.PatternIndex );
		var nested = GnuRegularExpressionProvider.Default.Compile( Group( options.BareGroupParentheses, Group( options.BareGroupParentheses, "a" ) ), options with { MaximumNestingDepth = 1 } );
		Assert.Equal( RegularExpressionDiagnosticCode.NestingDepthExceeded, nested.Diagnostic!.Code );
		Assert.Equal( options.BareGroupParentheses ? 1 : 2, nested.Diagnostic.PatternIndex );
		Assert.Throws<ArgumentOutOfRangeException>( () => GnuRegularExpressionProvider.Default.Compile( "a", options with { MaximumMatchStates = 0 } ) );
		Assert.Throws<ArgumentOutOfRangeException>( () => GnuRegularExpressionProvider.Default.Compile( "a", options with { MaximumNestingDepth = 0 } ) );
		using var cancelled = new CancellationTokenSource(); cancelled.Cancel();
		Assert.Throws<OperationCanceledException>( () => GnuRegularExpressionProvider.Default.Compile( "a", options, cancelled.Token ) );
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => await GnuRegularExpressionProvider.Default.CompileAsync( "a", options, cancelled.Token ) );
		var expression = Compile( "a", options );
		Assert.Throws<OperationCanceledException>( () => expression.Match( "a", cancellationToken: cancelled.Token ) );
		Assert.Throws<OperationCanceledException>( () => expression.Match( RegularExpressionPreparedByteInput.Prepare( "a"u8.ToArray() ), cancellationToken: cancelled.Token ) );
		await AssertSurfaces( expression, "a", [[0, 1]] );
	}

	[Theory]
	[MemberData( nameof( ProfileNames ) )]
	public async Task ConcurrentProfileCopiesKeepIndependentResults( string name ) {
		var original = Profile( name ); var pattern = String.Concat( Group( original.BareGroupParentheses, "a" ), "b" );
		await Task.WhenAll( Enumerable.Range( 0, 24 ).Select( async i => {
			var options = original with { IgnoreCase = i % 2 == 0, SuppressCaptures = i % 3 == 0 };
			var compiled = await GnuRegularExpressionProvider.Default.CompileAsync( pattern, options ); Assert.True( compiled.IsSuccess );
			await AssertSurfaces( compiled.Expression!, "Ab", options.IgnoreCase ? options.SuppressCaptures ? [[0, 2]] : [[0, 2], [0, 1]] : [] );
		} ) );
		Assert.False( original.IgnoreCase ); Assert.False( original.SuppressCaptures );
	}

	[Fact]
	public async Task DefaultCLocaleIsStableAndOtherCharacterPoliciesAreInjected() {
		var original = System.Globalization.CultureInfo.CurrentCulture;
		try {
			System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.GetCultureInfo( "tr-TR" );
			foreach ( var name in Manifest.Profiles.Select( item => item.Name ) ) {
				await AssertSurfaces( Compile( "I", Profile( name ) with { IgnoreCase = true } ), "i", [[0, 1]] );
			}
			await AssertSurfaces( Compile( "[[:alpha:]]" ), "é", [] );
			var unicode = new GnuRegularExpressionProvider( UnicodeRegularExpressionCharacterClassProvider.InvariantCulture ).Compile( "[[:alpha:]]" ).Expression!;
			AssertSpans( [[0, 1]], TextSpans( unicode.Match( "é" ) ) );
		} finally { System.Globalization.CultureInfo.CurrentCulture = original; }
		Assert.Throws<ArgumentNullException>( () => new GnuRegularExpressionProvider( null! ) );
		Assert.Throws<ArgumentNullException>( () => GnuRegularExpressionProvider.Default.Compile( null! ) );
	}

	[Fact]
	public void LengthBasedNativeEvidenceAllowsAsciiNul() {
		var row = FirstCase(); row["pattern"] = "\0"; row["input"] = "\0"; row["expected"] = JsonNode.Parse( "[[0,1]]" );
		using var source = new MemoryStream( Encoding.UTF8.GetBytes( row.ToJsonString() ) );
		Assert.Equal( "\0", Assert.Single( GnuCanonicalProfileCorpus.Read( source ) ).Pattern );
	}

	[Theory]
	[InlineData( "revision" )]
	[InlineData( "path" )]
	[InlineData( "count" )]
	[InlineData( "duplicate-name" )]
	[InlineData( "name" )]
	[InlineData( "macro" )]
	[InlineData( "mask" )]
	[InlineData( "mask-mismatch" )]
	[InlineData( "bit" )]
	[InlineData( "duplicate-bit" )]
	[InlineData( "alias" )]
	[InlineData( "alias-mask" )]
	[InlineData( "missing-alias" )]
	[InlineData( "null-entry" )]
	[InlineData( "null-bits" )]
	[InlineData( "null-name" )]
	[InlineData( "null-profiles" )]
	[InlineData( "unknown" )]
	[InlineData( "null" )]
	[InlineData( "empty" )]
	public void ManifestRejectsChangedOrMalformedEvidence( string mutation ) {
		using var source = Open( "GnuCanonicalProfiles.json" ); var json = JsonNode.Parse( source )!; var row = json["profiles"]![0]!;
		switch ( mutation ) {
			case "revision": json["sourceRevision"] = "main"; break;
			case "path": json["sourcePath"] = "lib/regcomp.c"; break;
			case "count": json["profiles"]!.AsArray().RemoveAt( 0 ); break;
			case "duplicate-name": json["profiles"]![1] = row.DeepClone(); break;
			case "name": row["name"] = "Unknown"; break;
			case "macro": row["macro"] = "RE_SYNTAX_AWK"; break;
			case "mask": row["mask"] = "invalid"; break;
			case "mask-mismatch": row["mask"] = "0"; break;
			case "bit": row["bits"]![0] = "RE_NO_POSIX_BACKTRACKING"; break;
			case "duplicate-bit": row["bits"]!.AsArray().Add( row["bits"]![0]!.DeepClone() ); break;
			case "alias": row["aliasOf"] = "PosixBasic"; break;
			case "alias-mask": var alias = json["profiles"]!.AsArray().Single( p => p!["name"]!.GetValue<string>() == "Ed" )!; alias["bits"] = row["bits"]!.DeepClone(); alias["mask"] = row["mask"]!.DeepClone(); break;
			case "missing-alias": row.AsObject().Remove( "aliasOf" ); break;
			case "null-entry": json["profiles"]![0] = null; break;
			case "null-bits": row["bits"] = null; break;
			case "null-name": row["name"] = null; break;
			case "null-profiles": json["profiles"] = null; break;
			case "unknown": json["unclassified"] = true; break;
		}
		var text = mutation == "empty" ? "" : mutation == "null" ? "null" : json.ToJsonString();
		using var changed = new MemoryStream( Encoding.UTF8.GetBytes( text ) ); Assert.Throws<InvalidDataException>( () => GnuCanonicalProfileManifest.Read( changed ) );
	}

	[Theory]
	[InlineData( "id" )]
	[InlineData( "duplicate" )]
	[InlineData( "profile" )]
	[InlineData( "missing-profile" )]
	[InlineData( "classification" )]
	[InlineData( "locale" )]
	[InlineData( "encoding" )]
	[InlineData( "non-ascii" )]
	[InlineData( "null-pattern" )]
	[InlineData( "negative-count" )]
	[InlineData( "shape" )]
	[InlineData( "null-span" )]
	[InlineData( "span" )]
	[InlineData( "diagnostic" )]
	[InlineData( "unclassified-error" )]
	[InlineData( "unknown-error" )]
	[InlineData( "position" )]
	[InlineData( "missing-option" )]
	[InlineData( "bad-option" )]
	[InlineData( "unknown" )]
	[InlineData( "empty" )]
	[InlineData( "null" )]
	public void CorpusRejectsUnclassifiedOrMalformedEvidence( string mutation ) {
		var row = FirstCase();
		switch ( mutation ) {
			case "id": row["id"] = ""; break;
			case "profile": row["profile"] = "Unknown"; break;
			case "missing-profile": row.AsObject().Remove( "profile" ); break;
			case "classification": row["classification"] = "standard-required"; break;
			case "locale": row["locale"] = "en_US.UTF-8"; break;
			case "encoding": row["encoding"] = "UTF-8"; break;
			case "non-ascii": row["pattern"] = "é"; break;
			case "null-pattern": row["pattern"] = null; break;
			case "negative-count": row["captureCount"] = -1; break;
			case "shape": row["captureCount"] = 1; break;
			case "null-span": row["expected"]![0] = null; break;
			case "span": row["expected"] = JsonNode.Parse( "[[0,999]]" ); break;
			case "diagnostic": row["diagnostic"] = "InvalidInterval"; break;
			case "unclassified-error": row["expected"] = null; break;
			case "unknown-error": row["expected"] = null; row["diagnostic"] = "Unknown"; row["patternIndex"] = 0; break;
			case "position": row["expected"] = null; row["diagnostic"] = "InvalidInterval"; row["patternIndex"] = 999; break;
			case "missing-option": row.AsObject().Remove( "newlineAnchors" ); break;
			case "bad-option": row["ignoreCase"] = 1; break;
			case "unknown": row["unclassified"] = true; break;
		}
		var text = mutation == "empty" ? "" : mutation == "null" ? "null" : row.ToJsonString();
		if ( mutation == "duplicate" ) { text = String.Concat( text, "\n", text ); }
		using var changed = new MemoryStream( Encoding.UTF8.GetBytes( text ) ); Assert.Throws<InvalidDataException>( () => GnuCanonicalProfileCorpus.Read( changed ) );
	}

	private static JsonNode FirstCase() {
		using var source = Open( "GnuCanonicalProfileCases.jsonl" ); using var reader = new StreamReader( source ); return JsonNode.Parse( reader.ReadLine()! )!;
	}
	private static string Group( bool bare, string body ) => bare ? String.Concat( "(", body, ")" ) : String.Concat( @"\(", body, @"\)" );
	private static IPreparedCompiledRegularExpression Prepared( ICompiledRegularExpression expression ) => Assert.IsAssignableFrom<IPreparedCompiledRegularExpression>( expression );

	private static readonly (string Property, string Bit, bool Invert)[] BitMappings = [
		(nameof(GnuRegexOptions.BackslashEscapeInBrackets), "RE_BACKSLASH_ESCAPE_IN_LISTS", false),
		(nameof(GnuRegexOptions.BackslashPlusQuestionMark), "RE_BK_PLUS_QM", false),
		(nameof(GnuRegexOptions.RecognizeCharacterClasses), "RE_CHAR_CLASSES", false),
		(nameof(GnuRegexOptions.ContextIndependentAnchors), "RE_CONTEXT_INDEP_ANCHORS", false),
		(nameof(GnuRegexOptions.ContextIndependentOperators), "RE_CONTEXT_INDEP_OPS", false),
		(nameof(GnuRegexOptions.RejectLeadingOperators), "RE_CONTEXT_INVALID_OPS", false),
		(nameof(GnuRegexOptions.DotMatchesNewline), "RE_DOT_NEWLINE", false),
		(nameof(GnuRegexOptions.DotMatchesNull), "RE_DOT_NOT_NULL", true),
		(nameof(GnuRegexOptions.NegatedBracketExcludesNewline), "RE_HAT_LISTS_NOT_NEWLINE", false),
		(nameof(GnuRegexOptions.RecognizeIntervals), "RE_INTERVALS", false),
		(nameof(GnuRegexOptions.LimitedOperators), "RE_LIMITED_OPS", false),
		(nameof(GnuRegexOptions.NewlineIsAlternation), "RE_NEWLINE_ALT", false),
		(nameof(GnuRegexOptions.BareIntervalBraces), "RE_NO_BK_BRACES", false),
		(nameof(GnuRegexOptions.BareGroupParentheses), "RE_NO_BK_PARENS", false),
		(nameof(GnuRegexOptions.DisableBackReferences), "RE_NO_BK_REFS", false),
		(nameof(GnuRegexOptions.BareAlternationBar), "RE_NO_BK_VBAR", false),
		(nameof(GnuRegexOptions.AllowEmptyRanges), "RE_NO_EMPTY_RANGES", true),
		(nameof(GnuRegexOptions.UnmatchedRightParenIsLiteral), "RE_UNMATCHED_RIGHT_PAREN_ORD", false),
		(nameof(GnuRegexOptions.DisableGnuOperators), "RE_NO_GNU_OPS", false),
		(nameof(GnuRegexOptions.InvalidIntervalIsOrdinary), "RE_INVALID_INTERVAL_ORD", false),
		(nameof(GnuRegexOptions.IgnoreCase), "RE_ICASE", false),
		(nameof(GnuRegexOptions.RejectInvalidDuplicate), "RE_CONTEXT_INVALID_DUP", false),
		(nameof(GnuRegexOptions.SuppressCaptures), "RE_NO_SUB", false)
	];
	private static ulong ReadMask( GnuRegexOptions options ) {
		ulong result = 0;
		foreach ( var (property, bit, invert) in BitMappings ) {
			var value = (bool)typeof(GnuRegexOptions).GetProperty( property )!.GetValue( options )!;
			if ( value != invert ) { result |= GnuCanonicalProfileManifest.Bits[bit]; }
		}
		return result;
	}
	private static GnuRegexOptions Profile( string name ) => Assert.IsType<GnuRegexOptions>( typeof(GnuRegexProfiles).GetProperty( name )!.GetValue( null ) );
	private static ICompiledRegularExpression Compile( string pattern, GnuRegexOptions? options = null ) {
		var result = GnuRegularExpressionProvider.Default.Compile( pattern, options ); Assert.True( result.IsSuccess, result.Diagnostic?.Message ); return result.Expression!;
	}
	private static Stream Open( string name ) => typeof(GnuCanonicalProfileTests).Assembly.GetManifestResourceStream( name ) ?? throw new InvalidDataException( name );
}
