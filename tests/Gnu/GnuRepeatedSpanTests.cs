using Icod.CommandFramework.RegularExpressions;
using Icod.Expressions.Gnu;
using Icod.Expressions.Gnu.Conformance;
using Icod.Expressions.Tests.Conformance;
using Xunit;
using static Icod.Expressions.Tests.Conformance.PosixMatchAssertions;

namespace Icod.Expressions.Tests.Gnu;

public sealed class GnuRepeatedSpanTests {
	public static IEnumerable<object[]> Profiles() => GnuProfileCaptureCases.ReferenceProfiles.Select( name => new object[] { name } );

	[Theory]
	[MemberData( nameof( Profiles ) )]
	public async Task RepeatedReferencesPreserveSpansAcrossInputSurfaces( string name ) {
		var profile = GnuProfileCaptureCases.Profile( name );
		foreach ( var (pattern, input, expected) in GnuProfileCaptureCases.RepeatedSpans( profile ) ) {
			foreach ( var suppress in new[] { false, true } ) {
				var compiled = await GnuRegularExpressionProvider.Default.CompileAsync( pattern, profile with { SuppressCaptures = suppress } );
				Assert.True( compiled.IsSuccess, compiled.Diagnostic?.Message );
				await CompleteSpanCaptureTests.AssertResults( compiled.Expression!, input, suppress ? expected.Take( 1 ).ToArray() : expected, 0, 0, false );
			}
		}
	}

	[Fact]
	public async Task RepeatedReferencePreservesOriginalOffsetsAfterFolding() {
		var profile = GnuRegexProfiles.PosixExtended with { IgnoreCase = true };
		var compiled = GnuRegularExpressionProvider.Default.Compile( @"(😀a)+\1", profile );
		Assert.True( compiled.IsSuccess, compiled.Diagnostic?.Message );
		await CompleteSpanCaptureTests.AssertResults( compiled.Expression!, "é😀A😀a", [[1, 7], [1, 4]], 1, 2, true, [[2, 12], [2, 7]] );
	}

	[Fact]
	public async Task RepeatedReferenceChecksStateBudgetAndCancellation() {
		const string pattern = @"(a?){2,}b\1";
		var profile = GnuRegexProfiles.PosixExtended with { MaximumMatchStates = 1 };
		var expression = GnuRegularExpressionProvider.Default.Compile( pattern, profile ).Expression!;
		var result = expression.Match( "aaab" );
		Assert.False( result.IsSuccess );
		Assert.Equal( RegularExpressionDiagnosticCode.MatchResourceLimitExceeded, result.Diagnostic!.Code );
		using var cancelled = new CancellationTokenSource();
		cancelled.Cancel();
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => await expression.MatchAsync( "aaab", cancellationToken: cancelled.Token ) );
	}

	[Theory]
	[InlineData( @"(a?){2}\1", "baaa", -1, 0 )]
	[InlineData( @"(a?){2}\1", "baaa", 1, 3, 1 )]
	[InlineData( @"(a?){2}\1b", "baaab", -1, 0 )]
	[InlineData( @"(a?){2}\1b", "zaaab", 1, 4 )]
	[InlineData( @"(a?){2,}b\1", "aaab", 0, 4 )]
	[InlineData( @"(a*b?){2,}b\1", "bbab", 0, 4 )]
	[InlineData( @"(a+)+\1", "aaa", 0, 2 )]
	[InlineData( @"^(a+)+\1$", "aaa", -1, 0 )]
	[InlineData( @"((a|aa)){1,2}\2", "aaa", 0, 2 )]
	[InlineData( @"(a|aa){2,3}b\1", "aaabaa", 0, 5 )]
	[InlineData( @"(a*)*\1", "a", 0, 1 )]
	[InlineData( @"(a?)*b\1", "ab", 0, 2 )]
	[InlineData( @"((a*)b)?\2", "ab", -1, 0 )]
	[InlineData( @"((a*)b)?\2", "ab", 1, 1, 1 )]
	[InlineData( @"((a?)(b?))+\2", "ba", 0, 2 )]
	[InlineData( @"((a?)(b?)){2,3}\2", "", -1, 0 )]
	[InlineData( @"(a?){0,2}b\1", "baaba", 1, 4 )]
	[InlineData( @"(a*){1,3}\1", "aaaa", 0, 4 )]
	[InlineData( @"(a|aa){2,4}\1", "aaaaaa", 0, 6 )]
	[InlineData( @"(a(b)?){0,2}\2", "abb", -1, 0 )]
	[InlineData( @"(a(b)?){0,2}\2", "abab", 0, 4 )]
	[InlineData( @"(a(b)?){1,3}\2", "aabb", 1, 3 )]
	[InlineData( @"(a(b)?){2,4}\2", "abab", 0, 4 )]
	[InlineData( @"((a)?b){2,4}\2", "abba", 0, 4 )]
	[InlineData( @"((a?)(b?)){0,3}\2", "b", -1, 0 )]
	[InlineData( @"((a?)(b?)){0,3}\2", "bb", 0, 2 )]
	[InlineData( @"((a?)(a?)){2,3}\2", "aa", 0, 2 )]
	public async Task RepeatedGroupsSelectTheNativeWholeSpan( string pattern, string input, int index, int length, int start = 0 ) {
		var expression = GnuRegularExpressionProvider.Default.Compile( pattern, GnuRegexProfiles.PosixExtended ).Expression!;
		var result = expression.Match( input, new() { StartIndex = start } );
		Assert.True( result.IsSuccess, result.Diagnostic?.Message );
		Assert.Equal( index, result.Match?.Index ?? -1 );
		Assert.Equal( length, result.Match?.Length ?? 0 );

		var hidden = GnuRegexProfiles.PosixExtended with { SuppressCaptures = true };
		await AssertSurfaces( GnuRegularExpressionProvider.Default.Compile( pattern, hidden ).Expression!,
			input, index < 0 ? [] : [[index, index + length]], start );
	}
}
