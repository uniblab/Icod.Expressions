using Icod.CommandFramework.RegularExpressions;
using Icod.Expressions.Gnu;
using Icod.Expressions.Gnu.Conformance;
using Icod.Expressions.Tests.Conformance;
using Xunit;
using static Icod.Expressions.Tests.Conformance.PosixMatchAssertions;

namespace Icod.Expressions.Tests.Gnu;

public sealed class GnuProfileCaptureTests {
	public static IEnumerable<object[]> Cases() => GnuProfileCaptureCases.ReferenceProfiles.SelectMany( name => GnuProfileCaptureCases.All.Select( item => new object[] { name, item.Id } ) );
	public static IEnumerable<object[]> Alternatives() => GnuProfileCaptureCases.ReferenceProfiles.Where( name => !GnuProfileCaptureCases.Profile( name ).LimitedOperators ).SelectMany( name => GnuProfileCaptureCases.Alternatives.Select( item => new object[] { name, item.Id } ) );
	public static IEnumerable<object[]> LiteralIds() => GnuProfileCaptureCases.Literals.Select( item => new object[] { item.Id } );
	public static IEnumerable<object[]> ProfileNames() => GnuProfileCaptureCases.ReferenceProfiles.Select( name => new object[] { name } );

	[Fact]
	public void InventorySeparatesAllThirteenCanonicalProfiles() {
		var names = typeof(GnuRegexProfiles).GetProperties().Where( property => property.PropertyType == typeof(GnuRegexOptions) ).Select( property => property.Name ).Order().ToArray();
		Assert.Equal( names, GnuProfileCaptureCases.ReferenceProfiles.Concat( ["Awk", "PosixMinimalExtended"] ).Order().ToArray() );
		foreach ( var name in GnuProfileCaptureCases.ReferenceProfiles ) {
			var options = GnuProfileCaptureCases.Profile( name );
			Assert.True( options.RecognizeIntervals ); Assert.False( options.DisableBackReferences );
			Assert.Equal( options.BareGroupParentheses, options.BareIntervalBraces );
		}
		Assert.False( GnuRegexProfiles.Awk.RecognizeIntervals );
		Assert.True( GnuRegexProfiles.Awk.DisableBackReferences );
		Assert.True( GnuRegexProfiles.PosixMinimalExtended.RecognizeIntervals );
		Assert.True( GnuRegexProfiles.PosixMinimalExtended.DisableBackReferences );
		Assert.True( GnuRegexProfiles.PosixMinimalBasic.LimitedOperators );
	}

	[Theory]
	[MemberData( nameof( Cases ) )]
	public Task RepeatedCapturesUseTheManagedProfileContract( string name, string id ) =>
		AssertCase( name, Assert.Single( GnuProfileCaptureCases.All, item => item.Id == id ) );

	[Theory]
	[MemberData( nameof( Alternatives ) )]
	public Task AlternatingCapturesUseApplicableProfileSpellings( string name, string id ) =>
		AssertCase( name, Assert.Single( GnuProfileCaptureCases.Alternatives, item => item.Id == id ) );

	private static async Task AssertCase( string name, GnuProfileCaptureCase item ) {
		foreach ( var suppress in new[] { false, true } ) {
			var options = GnuProfileCaptureCases.Profile( name ) with { SuppressCaptures = suppress, IgnoreCase = item.IgnoreCase };
			var compiled = await GnuRegularExpressionProvider.Default.CompileAsync( item.Pattern( options ), options );
			Assert.True( compiled.IsSuccess, compiled.Diagnostic?.Message );
			await CompleteSpanCaptureTests.AssertResults( compiled.Expression!, item.Input, suppress ? item.Managed.Take( 1 ).ToArray() : item.Managed, item.Start, item.Start, item.AtStart );
		}
	}

	[Theory]
	[MemberData( nameof( LiteralIds ) )]
	public async Task DisabledSyntaxKeepsItsLiteralMeaning( string id ) {
		var item = Assert.Single( GnuProfileCaptureCases.Literals, item => item.Id == id );
		foreach ( var suppress in new[] { false, true } ) {
			var compiled = GnuRegularExpressionProvider.Default.Compile( item.Pattern, GnuProfileCaptureCases.Profile( item.Profile ) with { SuppressCaptures = suppress } );
			Assert.True( compiled.IsSuccess, compiled.Diagnostic?.Message );
			await CompleteSpanCaptureTests.AssertResults( compiled.Expression!, item.Input, suppress ? item.Expected.Take( 1 ).ToArray() : item.Expected, 0, 0, false );
		}
	}

	[Theory]
	[MemberData( nameof( ProfileNames ) )]
	public async Task NormalizedCapturesRetainUtf16AndUtf8SourceValues( string name ) {
		var options = GnuProfileCaptureCases.Profile( name );
		var pattern = options.BareGroupParentheses ? @"((😀*b*){2,}\2)$" : @"\(\(😀*b*\)\{2,\}\2\)$";
		var compiled = GnuRegularExpressionProvider.Default.Compile( pattern, options );
		Assert.True( compiled.IsSuccess, compiled.Diagnostic?.Message );
		await CompleteSpanCaptureTests.AssertResults( compiled.Expression!, "éb😀b😀", [[1, 7], [1, 7], [2, 5]], 1, 2, true, [[2, 12], [2, 12], [3, 8]] );
	}

	[Theory]
	[MemberData( nameof( ProfileNames ) )]
	public async Task ProfileRegistersRespectLimitsCancellationAndConcurrentReuse( string name ) {
		var options = GnuProfileCaptureCases.Profile( name );
		var pattern = GnuProfileCaptureCases.SearchPatterns( options ).First();
		var limited = GnuRegularExpressionProvider.Default.Compile( pattern, options with { MaximumMatchStates = 1 } ).Expression!;
		var failed = limited.Match( "baba" );
		Assert.False( failed.IsSuccess ); Assert.Equal( RegularExpressionDiagnosticCode.MatchResourceLimitExceeded, failed.Diagnostic!.Code );
		var expression = GnuRegularExpressionProvider.Default.Compile( pattern, options ).Expression!;
		using var cancelled = new CancellationTokenSource(); cancelled.Cancel();
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => await expression.MatchAsync( "baba", cancellationToken: cancelled.Token ) );
		await Task.WhenAll( Enumerable.Range( 0, 6 ).Select( index => Task.Run( async () => {
			var input = index % 2 == 0 ? "baba" : "c";
			AssertSpans( index % 2 == 0 ? [[0, 4], [1, 3]] : [], TextSpans( await expression.MatchAsync( input ) ) );
		} ) ) );
	}
}
