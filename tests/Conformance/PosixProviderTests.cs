using System.Text;
using Icod.CommandFramework.RegularExpressions;
using Icod.Expressions.Posix;
using Xunit;
using Bre = Icod.Expressions.Bre;
using Ere = Icod.Expressions.Ere;

namespace Icod.Expressions.Tests.Conformance;

public sealed class PosixProviderTests {
	[Theory]
	[InlineData( false, @"\(ab\)\1", "xabab", 1, "abab" )]
	[InlineData( false, @"a\{2,3\}", "zaaa", 1, "aaa" )]
	[InlineData( false, "a(b)|c", "xa(b)|c", 1, "a(b)|c" )]
	[InlineData( false, @"\(^a$\)", "a", 0, "a" )]
	[InlineData( false, "^*", "*abc", 0, "*" )]
	[InlineData( true, "(a|aa)b", "xaab", 1, "aab" )]
	[InlineData( true, "[[:digit:]]{2,3}", "x123", 1, "123" )]
	[InlineData( true, @"a\+b\?", "za+b?", 1, "a+b?" )]
	[InlineData( true, "(ab)+c", "ababc", 0, "ababc" )]
	[InlineData( true, "[a$^]+", "$^a", 0, "$^a" )]
	[InlineData( true, ")", ")", 0, ")" )]
	public async Task PortableGrammarMatches( bool extended, string pattern, string input, int index, string value ) {
		foreach ( var provider in new[] { Provider( extended ), CompatibilityProvider( extended ) } ) {
			AssertMatch( provider.Compile( pattern ) );
			AssertMatch( await provider.CompileAsync( pattern ) );
		}

		void AssertMatch( RegularExpressionCompileResult result ) {
			Assert.True( result.IsSuccess, result.Diagnostic?.Message );
			Assert.Equal( pattern, result.Expression!.Pattern );
			var match = result.Expression.Match( input );
			Assert.True( match.IsSuccess );
			Assert.True( match.IsMatch );
			Assert.Equal( index, match.Match!.Index );
			Assert.Equal( value, match.Match.Value );
		}
	}

	[Theory]
	[InlineData( false, @"\w", RegularExpressionDiagnosticCode.UnsupportedSyntax )]
	[InlineData( false, @"\b", RegularExpressionDiagnosticCode.UnsupportedSyntax )]
	[InlineData( false, @"\s", RegularExpressionDiagnosticCode.UnsupportedSyntax )]
	[InlineData( true, @"\w", RegularExpressionDiagnosticCode.UnsupportedSyntax )]
	[InlineData( true, @"\b", RegularExpressionDiagnosticCode.UnsupportedSyntax )]
	[InlineData( true, @"\s", RegularExpressionDiagnosticCode.UnsupportedSyntax )]
	[InlineData( true, @"\q", RegularExpressionDiagnosticCode.UnsupportedSyntax )]
	[InlineData( true, @"(a)\1", RegularExpressionDiagnosticCode.InvalidBackReference )]
	[InlineData( false, @"\1", RegularExpressionDiagnosticCode.InvalidBackReference )]
	[InlineData( false, @"\(a\)\2", RegularExpressionDiagnosticCode.InvalidBackReference )]
	[InlineData( false, @"a\{,2\}", RegularExpressionDiagnosticCode.InvalidInterval )]
	[InlineData( false, @"a\{,\}", RegularExpressionDiagnosticCode.InvalidInterval )]
	[InlineData( true, "a{,2}", RegularExpressionDiagnosticCode.InvalidInterval )]
	[InlineData( true, "a{word}", RegularExpressionDiagnosticCode.InvalidInterval )]
	[InlineData( true, "a{2", RegularExpressionDiagnosticCode.InvalidInterval )]
	[InlineData( true, "a{1,2,3}", RegularExpressionDiagnosticCode.InvalidInterval )]
	[InlineData( true, "{2}a", RegularExpressionDiagnosticCode.InvalidRepetitionOperator )]
	[InlineData( true, "*a", RegularExpressionDiagnosticCode.InvalidRepetitionOperator )]
	[InlineData( true, "a**", RegularExpressionDiagnosticCode.InvalidRepetitionOperator )]
	[InlineData( true, "(a|)", RegularExpressionDiagnosticCode.UnsupportedSyntax )]
	[InlineData( true, "|a", RegularExpressionDiagnosticCode.UnsupportedSyntax )]
	[InlineData( true, "a|", RegularExpressionDiagnosticCode.UnsupportedSyntax )]
	[InlineData( true, "()", RegularExpressionDiagnosticCode.UnsupportedSyntax )]
	[InlineData( true, "", RegularExpressionDiagnosticCode.UnsupportedSyntax )]
	[InlineData( false, "", RegularExpressionDiagnosticCode.UnsupportedSyntax )]
	[InlineData( false, @"\(a", RegularExpressionDiagnosticCode.UnterminatedSubexpression )]
	[InlineData( false, @"\)", RegularExpressionDiagnosticCode.UnmatchedClosingSubexpression )]
	[InlineData( true, "(", RegularExpressionDiagnosticCode.UnterminatedSubexpression )]
	[InlineData( true, "a{32768}", RegularExpressionDiagnosticCode.InvalidInterval )]
	[InlineData( false, "[[:missing:]]", RegularExpressionDiagnosticCode.InvalidCharacterClass )]
	[InlineData( true, "[z-a]", RegularExpressionDiagnosticCode.InvalidRange )]
	public void UnsupportedAndInvalidSyntaxHasDiagnostics( bool extended, string pattern, RegularExpressionDiagnosticCode code ) {
		var result = Provider( extended ).Compile( pattern );
		Assert.False( result.IsSuccess );
		Assert.Equal( code, result.Diagnostic!.Code );
		Assert.Equal( result.Diagnostic, CompatibilityProvider( extended ).Compile( pattern ).Diagnostic );
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public async Task OptionsAndOperationalControlsAreHonored( bool extended ) {
		var provider = Provider( extended );
		var pattern = extended ? "^[[:upper:]]+$" : @"^[[:upper:]]\{1,\}$";
		Assert.False( provider.Compile( pattern ).Expression!.Match( "aZ" ).IsMatch );
		var options = new PosixRegularExpressionOptions { IgnoreCase = true };
		Assert.True( provider.Compile( pattern, options ).Expression!.Match( "aZ" ).IsMatch );
		IPosixRegularExpressionProvider instance = extended ? new Ere.Provider() : new Bre.Provider();
		Assert.True( ( await instance.CompileAsync( pattern, options ) ).Expression!.Match( "aZ" ).IsMatch );
		Assert.True( ( await CompatibilityProvider( extended ).CompileAsync( pattern, options ) ).Expression!.Match( "aZ" ).IsMatch );
		Assert.Throws<ArgumentOutOfRangeException>( () => provider.Compile( "a", new() { MaximumMatchStates = 0 } ) );
		Assert.Throws<ArgumentOutOfRangeException>( () => provider.Compile( "a", new() { MaximumNestingDepth = 0 } ) );
		Assert.Throws<ArgumentNullException>( () => provider.Compile( null! ) );
		var nested = provider.Compile( extended ? "((a))" : @"\(\(a\)\)", new() { MaximumNestingDepth = 1 } );
		Assert.Equal( RegularExpressionDiagnosticCode.NestingDepthExceeded, nested.Diagnostic!.Code );
		var limited = provider.Compile( extended ? "(a|aa)*b" : @"\(a*\)*b", new() { MaximumMatchStates = 10 } );
		Assert.True( limited.IsSuccess );
		Assert.Equal( RegularExpressionDiagnosticCode.MatchResourceLimitExceeded,
			limited.Expression!.Match( "aaaaaaaaaaaaaaaa" ).Diagnostic!.Code );
		using var cancellation = new CancellationTokenSource();
		cancellation.Cancel();
		foreach ( var entry in new[] { provider, CompatibilityProvider( extended ) } ) {
			Assert.ThrowsAny<OperationCanceledException>( () => entry.Compile( "a", cancellationToken: cancellation.Token ) );
			await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => {
				_ = await entry.CompileAsync( "a", cancellationToken: cancellation.Token );
			} );
		}
		var expression = provider.Compile( "a" ).Expression!;
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => {
			_ = await expression.MatchAsync( "a", cancellationToken: cancellation.Token );
		} );
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public void DiagnosticsRetainOriginalUtf16Positions( bool extended ) {
		var result = Provider( extended ).Compile( "😀\\w" );
		Assert.Equal( RegularExpressionDiagnosticCode.UnsupportedSyntax, result.Diagnostic!.Code );
		Assert.Equal( 2, result.Diagnostic.PatternIndex );
		var invalid = Provider( extended ).Compile( "\ud800" );
		Assert.Equal( RegularExpressionDiagnosticCode.UnsupportedSyntax, invalid.Diagnostic!.Code );
		Assert.Equal( 0, invalid.Diagnostic.PatternIndex );
		var nul = Provider( extended ).Compile( "a\0" );
		Assert.Equal( RegularExpressionDiagnosticCode.UnsupportedSyntax, nul.Diagnostic!.Code );
		Assert.Equal( 1, nul.Diagnostic.PatternIndex );
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public void SearchStartDoesNotResetAnchors( bool extended ) {
		var expression = Provider( extended ).Compile( "^a" ).Expression!;
		Assert.False( expression.Match( "xa", new() { StartIndex = 1, RequireMatchAtStart = true } ).IsMatch );
		var lines = Provider( extended ).Compile( "^b$", new() { NewLineSensitive = true } ).Expression!;
		Assert.Equal( 3, lines.Match( "aa\nb", new() { StartIndex = 3 } ).Match!.Index );
		Assert.Equal( 3, lines.Match( RegularExpressionPreparedByteInput.Prepare( Encoding.ASCII.GetBytes( "aa\nb" ) ),
			new() { StartByteOffset = 3 } ).Match!.ByteIndex );
	}

	[Fact]
	public void ContextIndependentAnchorsRetainUnicodeCoordinates() {
		var expression = Ere.Provider.Default.Compile( "a$\n^b", new() { NewLineSensitive = true } ).Expression!;
		Assert.Equal( 2, expression.Match( "😀a\nb" ).Match!.Index );
		var bytes = Encoding.UTF8.GetBytes( "😀a\nb" );
		var match = expression.Match( RegularExpressionPreparedByteInput.Prepare( bytes ) );
		Assert.Equal( 4, match.Match!.ByteIndex );
		Assert.Equal( 3, match.Match.ByteLength );
	}

	private static IPosixRegularExpressionProvider Provider( bool extended ) => extended
		? Ere.Provider.Default
		: Bre.Provider.Default
	;

	private static IPosixRegularExpressionProvider CompatibilityProvider( bool extended ) => extended
		? Ere.PosixEreRegularExpressionProvider.Default
		: Bre.PosixBreRegularExpressionProvider.Default
	;
}
