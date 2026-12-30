using System.Text;
using Icod.CommandFramework.RegularExpressions;
using Icod.CommandFramework.Text;
using Icod.Expressions.Internal.Locales.Collation;
using Icod.Expressions.Internal.Matching;
using Icod.Expressions.Internal.Posix;
using Icod.Expressions.Internal.Text;
using Icod.Expressions.Locales;
using Icod.Expressions.Posix;
using Xunit;

namespace Icod.Expressions.Tests.Locales;

public sealed class LocaleMatchingTests {
	public static IEnumerable<object[]> Grammars() => LocaleCollationTests.Grammars();

	private static ICompiledRegularExpression Compile( string pattern, Profile? profile = null, bool extended = true,
		bool fold = false, bool newline = false, bool minimal = false, int limit = int.MaxValue, bool suppress = false ) {
		var result = Compiler.CompileLanguageForQualification( pattern, new() {
			LocaleProfile = profile ?? Profiles.CsCzUtf8, IgnoreCase = fold, NewLineSensitive = newline,
			Minimal = minimal, MaximumMatchStates = limit, SuppressCaptures = suppress
		}, extended );
		Assert.True( result.IsSuccess, result.Diagnostic?.Message );
		return result.Expression!;
	}

	private static RegularExpressionMatch Match( ICompiledRegularExpression expression, string subject ) {
		var result = expression.Match( subject );
		Assert.True( result.IsSuccess, result.Diagnostic?.Message );
		return Assert.IsType<RegularExpressionMatch>( result.Match );
	}

	private static void NoMatch( ICompiledRegularExpression expression, string subject ) {
		var result = expression.Match( subject );
		Assert.True( result.IsSuccess, result.Diagnostic?.Message );
		Assert.Null( result.Match );
	}

	[Theory]
	[MemberData( nameof( Grammars ) )]
	public void EveryDeclaredSequenceMatchesSymbolEquivalenceAndEqualRange( string name, bool extended ) {
		var profile = Profiles.Get( name );
		using var stream = typeof( LocaleMatchingTests ).Assembly.GetManifestResourceStream( "LocaleElementInventory.tsv" )!;
		using var reader = new StreamReader( stream, Encoding.UTF8 );
		reader.ReadLine();
		var count = 0;
		while ( reader.ReadLine() is { } line ) {
			var fields = line.Split( '\t' );
			if ( fields[0].EndsWith( "cs_CZ", StringComparison.Ordinal ) && profile != Profiles.CsCzUtf8 ) { continue; }
			var sequence = Encoding.UTF8.GetString( Convert.FromHexString( fields[3] ) );
			var folded = String.Concat( sequence.EnumerateRunes().Select( r => profile.ToLower( r ).ToString() ) );
			var upper = String.Concat( sequence.EnumerateRunes().Select( r => profile.ToUpper( r ).ToString() ) );
			var symbol = "[." + sequence + ".]";
			foreach ( var pattern in new[] { "^[" + symbol + "]$", "^[[=" + sequence + "=]]$", "^[" + symbol + "-" + symbol + "]$" } ) {
				Assert.Equal( sequence, Match( Compile( pattern, profile, extended ), sequence ).Value );
				var insensitive = Compile( pattern, profile, extended, fold: true );
				Assert.Equal( folded, Match( insensitive, folded ).Value );
				Assert.Equal( upper, Match( insensitive, upper ).Value );
			}
			count++;
		}
		Assert.Equal( profile == Profiles.CsCzUtf8 ? 872 : 868, count );
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public void AllWidthsSurviveWithoutDuplicateSuccessors( bool extended ) {
		var classes = new LanguageCharacterClasses( Profiles.CsCzUtf8 );
		var options = new RegularExpressionOptions { Syntax = extended ? GnuRegularExpressionSyntax.Extended : GnuRegularExpressionSyntax.Basic };
		var parser = new Icod.Expressions.Internal.Parsing.Parser( "[c[.ch.]c[.ch.]]", options, classes, default, strictPosix: true, collationProfile: Profiles.CsCzUtf8 );
		var node = Assert.IsType<LocaleBracketNode>( parser.Parse().Expression );
		var context = new RegexMatchContext( DecodedInput.Decode( "ch", default ), options, classes, false, false, default );
		Assert.Equal( new[] { 1, 2 }, node.Match( context, new RegexMatchState( 0, 0 ) ).Select( state => state.Position ).ToArray() );
		Assert.Equal( "ch", Match( Compile( "[c[.ch.]]", extended: extended ), "ch" ).Value );
		Assert.Equal( "ch", Match( Compile( "^[c[.ch.]]h$", extended: extended ), "ch" ).Value );
		Assert.Equal( "ch", Match( Compile( "^[c[.ch.]]$", extended: extended ), "ch" ).Value );
		var interval = extended ? "^[[.ch.]]{2}$" : @"^[[.ch.]]\{2\}$";
		Assert.Equal( "chch", Match( Compile( interval, extended: extended ), "chch" ).Value );
		NoMatch( Compile( interval, extended: extended ), "ch" );
		NoMatch( Compile( "^[.ch.]$", extended: extended ), "ch" );
		NoMatch( Compile( "^[ch]$", extended: extended ), "ch" );
		NoMatch( Compile( "^[[:alpha:]]$", extended: extended ), "ch" );
		NoMatch( Compile( "^.$", extended: extended ), "ch" );
	}

	[Theory]
	[MemberData( nameof( Grammars ) )]
	public void ScalarRangeAndEquivalenceUseDifferentMembership( string name, bool extended ) {
		var profile = Profiles.Get( name );
		Assert.Equal( "é", Match( Compile( "^[d-f]$", profile, extended ), "é" ).Value );
		Assert.Equal( "é", Match( Compile( "^[[=e=]]$", profile, extended ), "é" ).Value );
		Assert.Equal( "E", Match( Compile( "^[[=e=]]$", profile, extended ), "E" ).Value );
		NoMatch( Compile( "^e$", profile, extended ), "é" );
		NoMatch( Compile( "^[[.e.]]$", profile, extended ), "é" );
		NoMatch( Compile( "^[[=s=]]$", profile, extended ), "ß" );
		NoMatch( Compile( "^[[=e=]]$", profile, extended ), "\U0010ffff" );
		Assert.Equal( "\U0010ffff", Match( Compile( "^[\U0010ffff]$", profile, extended ), "\U0010ffff" ).Value );
		Assert.Equal( "\U0010ffff", Match( Compile( "^[^d-f]$", profile, extended ), "\U0010ffff" ).Value );
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public void CzechRangeAndNegationPreserveSequencePolicy( bool extended ) {
		Assert.Equal( "ch", Match( Compile( "^[[.ch.]-h]$", extended: extended ), "ch" ).Value );
		NoMatch( Compile( "^[[.ch.]-[.ch.]]$", extended: extended ), "CH" );
		Assert.Equal( "CH", Match( Compile( "^[[.ch.]-[.ch.]]$", extended: extended, fold: true ), "CH" ).Value );
		Assert.Equal( "CH", Match( Compile( "^[[.ch.]]$", extended: extended, fold: true ), "CH" ).Value );
		Assert.Equal( "CH", Match( Compile( "^[[=ch=]]$", extended: extended, fold: true ), "CH" ).Value );
		Assert.Equal( "c", Match( Compile( "[^[.ch.]]", extended: extended ), "ch" ).Value );
		Assert.Equal( "ch", Match( Compile( "^[^[.ch.]]h$", extended: extended ), "ch" ).Value );
		NoMatch( Compile( "^[^[.ch.]]$", extended: extended ), "ch" );
		NoMatch( Compile( "^[^c[.ch.]]h$", extended: extended ), "ch" );
		NoMatch( Compile( "^[^[.ch.]]$", extended: extended, newline: true ), "\n" );
		Assert.Equal( "\n", Match( Compile( "^[^[.ch.]]$", extended: extended ), "\n" ).Value );
	}

	[Theory]
	[InlineData( "en_US.UTF-8", true )]
	[InlineData( "de_DE.UTF-8", true )]
	[InlineData( "cs_CZ.UTF-8", true )]
	[InlineData( "tr_TR.UTF-8", false )]
	public void FoldedLiteralsPrefixesClassesAndRangesUseSelectedProfile( string name, bool dotted ) {
		var profile = Profiles.Get( name );
		foreach ( var pattern in new[] { "^I$", "^[[.I.]]$", "^[[.I.]-[.I.]]$", "I[[:alpha:]]" } ) {
			var suffix = pattern.EndsWith( "]]", StringComparison.Ordinal ) ? "x" : "";
			var expression = Compile( pattern, profile, fold: true );
			Assert.Equal( dotted, expression.Match( "i" + suffix ).IsMatch );
			Assert.True( expression.Match( "ı" + suffix ).IsMatch );
		}
		Assert.Equal( dotted, Compile( "I", profile, fold: true ).Match( "i" ).IsMatch );
		Assert.Equal( "ıx", Match( Compile( "I[[:alpha:]]", profile, fold: true ), "!ıx" ).Value );
		Assert.Equal( "ı", Match( Compile( "^[[:upper:]]$", profile, fold: true ), "ı" ).Value );
	}

	[Fact]
	public void CapturesAndShortestRepetitionCompareCompleteSpans() {
		var greedy = Compile( "([ch[.ch.]])([ch[.ch.]])" );
		var match = Match( greedy, "chch" );
		Assert.Equal( "chch", match.Value );
		Assert.Equal( "ch", match.Captures[0].Value );
		Assert.Equal( "ch", match.Captures[1].Value );
		var repeated = Match( Compile( "^([ch[.ch.]])+$" ), "chch" );
		Assert.Equal( "ch", repeated.Captures[0].Value );
		Assert.Equal( 2, repeated.Captures[0].Index );
		Assert.Equal( "chch", Match( Compile( "([c[.ch.]]+)" ), "chch" ).Value );
		var shortest = Match( Compile( "([c[.ch.]]+)", minimal: true ), "chch" );
		Assert.Equal( "c", shortest.Value );
		Assert.Equal( "c", shortest.Captures[0].Value );
		Assert.Equal( "ch", Match( Compile( "([c[.ch.]]+)h$" ), "ch" ).Value );
	}

	[Fact]
	public void BreBackreferencesCompareCapturedScalarsNotPrimaryWeights() {
		var capture = Compile( @"^\([c[.ch.]]\)\1$", extended: false );
		Assert.Equal( "ch", Match( capture, "chch" ).Captures[0].Value );
		NoMatch( capture, "chc" );
		NoMatch( capture, "chCH" );
		var folded = Compile( @"^\([c[.ch.]]\)\1$", extended: false, fold: true );
		Assert.Equal( "ch", Match( folded, "chCH" ).Captures[0].Value );
		var primary = Compile( @"^\([[=e=]]\)\1$", extended: false );
		NoMatch( primary, "eé" );
		Assert.Equal( "é", Match( primary, "éé" ).Captures[0].Value );
		var suppressed = Compile( @"^\([c[.ch.]]\)\1$", extended: false, suppress: true );
		Assert.Empty( Match( suppressed, "chch" ).Captures );
	}

	[Fact]
	public async Task PreparedAndOrdinaryCoordinatesRetainOriginalSources() {
		const string sequence = "L\u00b7";
		const string subject = "😀" + sequence + "!";
		var expression = Compile( "([[." + sequence + ".]])", Profiles.EnUsUtf8 );
		var result = await expression.MatchAsync( subject );
		Assert.Equal( 2, result.Match!.Index );
		Assert.Equal( 2, result.Match.Length );
		Assert.Equal( sequence, result.Match.Captures[0].Value );
		var textPrepared = ((IPreparedCompiledRegularExpression)expression).MatchPrepared( PreparedInput.Prepare( subject ), new RegularExpressionMatchOptions { StartIndex = 2, RequireMatchAtStart = true } );
		Assert.Equal( result.Match.Value, textPrepared.Match!.Value );
		var bytes = Encoding.UTF8.GetBytes( subject );
		var prepared = RegularExpressionPreparedByteInput.Prepare( bytes );
		var ordinary = expression.Match( bytes );
		var reused = await expression.MatchAsync( prepared );
		Assert.Equal( 4, ordinary.Match!.ByteIndex );
		Assert.Equal( 3, ordinary.Match.ByteLength );
		Assert.Equal( sequence, Encoding.UTF8.GetString( ordinary.Match.Captures[0].Value.Span ) );
		Assert.Equal( ordinary.Match.ByteIndex, reused.Match!.ByteIndex );
		Assert.Equal( ordinary.Match.Value.ToArray(), reused.Match.Value.ToArray() );
		Assert.Equal( ordinary.Match.Captures[0].ByteLength, reused.Match.Captures[0].ByteLength );
		var exact = expression.Match( prepared, new() { StartByteOffset = 4, RequireMatchAtStart = true } );
		Assert.Equal( ordinary.Match.Value.ToArray(), exact.Match!.Value.ToArray() );
		Assert.True( Compile( "h" ).Match( "ch", new() { StartIndex = 1, RequireMatchAtStart = true } ).IsMatch );
		Assert.Equal( "ıch", Match( Compile( "I[[.ch.]]", fold: true ), "!ıch" ).Value );
		Assert.False( expression.Match( subject, new() { StartIndex = 3, RequireMatchAtStart = true } ).IsMatch );
		Assert.Equal( RegularExpressionDiagnosticCode.InvalidStartIndex, expression.Match( subject, new() { StartIndex = 1 } ).Diagnostic!.Code );
		Assert.Equal( RegularExpressionDiagnosticCode.InvalidStartByteOffset, expression.Match( bytes, matchOptions: new() { StartByteOffset = 5 + 1 } ).Diagnostic!.Code );
	}

	[Fact]
	public void RawBytesAndOpaqueUnitsNeverBecomeSyntheticElements() {
		var expression = Compile( "^[[.L·.]]$", Profiles.EnUsUtf8 );
		byte[] raw = [(byte)'L', 0xb7];
		Assert.False( expression.Match( raw ).IsMatch );
		Assert.True( expression.Match( raw, new() { DecodingMode = TextDecodingMode.Bytes } ).IsMatch );
		Assert.True( expression.Match( "L·"u8.ToArray() ).IsMatch );
		Assert.False( expression.Match( new byte[] { (byte)'L', 0xff, 0xc2, 0xb7 } ).IsMatch );
		var inverse = Compile( "^[^[.L·.]]$", Profiles.EnUsUtf8 );
		Assert.Equal( 1, inverse.Match( new byte[] { 0xff } ).Match!.ByteLength );
	}

	[Fact]
	public void ThreeScalarElementsRetainAlternativeWidthsAndSourceLength() {
		const string sequence = "\u0cc6\u0cc2\u0cd5";
		var expression = Compile( "^[[." + sequence + ".]]$", Profiles.EnUsUtf8 );
		Assert.Equal( 3, Match( expression, sequence ).Length );
		Assert.Equal( 9, expression.Match( Encoding.UTF8.GetBytes( sequence ) ).Match!.ByteLength );
		NoMatch( expression, sequence[..2] );
		var ambiguous = Compile( "^[" + sequence[0] + "[." + sequence + ".]]" + sequence[1..] + "$", Profiles.EnUsUtf8 );
		Assert.Equal( sequence, Match( ambiguous, sequence ).Value );
		// The pinned inventory also contains the two-scalar prefix.
		var list = "[" + sequence[0] + "[." + sequence[..2] + ".][." + sequence + ".]]";
		var classes = new LanguageCharacterClasses( Profiles.EnUsUtf8 );
		var options = new RegularExpressionOptions();
		var parsed = new Icod.Expressions.Internal.Parsing.Parser( list, options, classes, default, strictPosix: true, collationProfile: Profiles.EnUsUtf8 ).Parse();
		var node = Assert.IsType<LocaleBracketNode>( parsed.Expression );
		var context = new RegexMatchContext( DecodedInput.Decode( sequence, default ), options, classes, false, false, default );
		Assert.Equal( new[] { 1, 2, 3 }, node.Match( context, new RegexMatchState( 0, 0 ) ).Select( state => state.Position ).ToArray() );
		Assert.Equal( sequence, Match( Compile( "^" + list + sequence[2..] + "$", Profiles.EnUsUtf8 ), sequence ).Value );
	}

	[Fact]
	public void ResourceLimitChargesFailedCandidateTraversalAndCancellation() {
		var bounded = Compile( "^[[=ch=]]$", fold: true, limit: 4 );
		Assert.Equal( RegularExpressionDiagnosticCode.MatchResourceLimitExceeded, bounded.Match( "zz" ).Diagnostic!.Code );
		var search = Compile( "[[.ch.]]", limit: 8 );
		Assert.Equal( RegularExpressionDiagnosticCode.MatchResourceLimitExceeded, search.Match( new string( 'z', 100 ) ).Diagnostic!.Code );
		var adequate = Compile( "^[[.ch.]]$", limit: 100 );
		Assert.Equal( "ch", Match( adequate, "ch" ).Value );
		using var cancellation = new CancellationTokenSource();
		cancellation.Cancel();
		Assert.Throws<OperationCanceledException>( () => adequate.Match( "ch", cancellationToken: cancellation.Token ) );
		Assert.Throws<OperationCanceledException>( () => Compiler.CompileLanguageForQualification( "[[.ch.]]", new() { LocaleProfile = Profiles.CsCzUtf8 }, true, cancellation.Token ) );
	}
}
