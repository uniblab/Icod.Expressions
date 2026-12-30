using System.Globalization;
using System.Text;
using Icod.CommandFramework.RegularExpressions;
using Icod.CommandFramework.Text;
using Icod.Expressions.Gnu;
using Icod.Expressions.Internal.Gnu;
using Icod.Expressions.Internal.Locales.Collation;
using Icod.Expressions.Internal.Matching;
using Icod.Expressions.Internal.Text;
using Icod.Expressions.Locales;
using Icod.Expressions.Tests.Gnu;
using Xunit;
using static Icod.Expressions.Tests.Conformance.PosixMatchAssertions;

namespace Icod.Expressions.Tests.Locales;

public sealed class GnuLocaleBracketTests {
	private static readonly string[] Languages = ["en_US.UTF-8", "de_DE.UTF-8", "tr_TR.UTF-8", "cs_CZ.UTF-8"];
	private static readonly string[] Syntaxes = GnuCanonicalProfileTests.ProfileNames().Select( row => (string)row[0] ).ToArray();
	private static readonly Dictionary<string, string[]> Cases = Rows( "GnuLocaleCases.tsv" ).ToDictionary( row => row[0] );
	private static readonly string[][] Results = Rows( "GnuLocaleResults.tsv" ).ToArray();

	public static IEnumerable<object[]> Compositions() =>
		from syntax in Syntaxes from language in Languages select new object[] { syntax, language };

	public static IEnumerable<object[]> Locales() => Languages.Select( name => new object[] { name } );

	private static IEnumerable<string[]> Rows( string name ) {
		using var stream = typeof( GnuLocaleBracketTests ).Assembly.GetManifestResourceStream( name )!;
		using var reader = new StreamReader( stream, Encoding.UTF8 );
		reader.ReadLine();
		while ( reader.ReadLine() is { } line ) { yield return line.Split( '\t' ); }
	}

	private static string[] Expand( string names ) => names == "*" ? Syntaxes : names.Split( ',' );

	private static string Decode( string field ) => field.StartsWith( "hex:", StringComparison.Ordinal )
		? Encoding.UTF8.GetString( Convert.FromHexString( field[4..] ) ) : field;

	private static ICompiledRegularExpression Compile( string pattern, Profile? profile = null, GnuRegexOptions? options = null ) {
		var result = GnuRegularExpressionProvider.ForLocale( profile ?? Profiles.CsCzUtf8 ).Compile( pattern, options );
		Assert.True( result.IsSuccess, result.Diagnostic?.Message );
		return result.Expression!;
	}

	[Fact]
	public void BothNativeColumnsCoverEveryCaseExactlyOnce() {
		Assert.Equal( 13, Syntaxes.Length );
		Assert.Equal( 136, Cases.Count );
		var seen = new HashSet<(string, string)>();
		var differences = 0;
		foreach ( var row in Results ) {
			Assert.Equal( 10, row.Length );
			Assert.Contains( row[0], Cases.Keys );
			foreach ( var syntax in Expand( row[1] ) ) {
				Assert.Contains( syntax, Syntaxes );
				Assert.True( seen.Add( (row[0], syntax) ) );
				for ( var i = 0; i < Languages.Length; i++ ) {
					var libc = row[2 + i];
					var included = row[6 + i];
					Assert.True( included == "N" || included.StartsWith( "M:", StringComparison.Ordinal )
						|| included.StartsWith( "E:REG_", StringComparison.Ordinal ) );
					if ( libc != included ) { differences++; }
				}
			}
		}
		Assert.Equal( Cases.Count * Syntaxes.Length, seen.Count );
		Assert.Equal( 2276, differences );
		var equivalence = Assert.Single( Results, row => row[0] == "equivalence-ch" );
		Assert.Equal( "M:0,2", equivalence[5] );
		Assert.Equal( "E:REG_ECOLLATE", equivalence[9] );
	}

	[Theory]
	[MemberData( nameof( Compositions ) )]
	public async Task CanonicalSyntaxReplaysGlibcDiagnosticsAndSourceSpans( string syntax, string name ) {
		var profile = Profiles.Get( name );
		var column = 2 + Array.IndexOf( Languages, name );
		await Replay( syntax, profile, column, Cases, Results );
	}

	internal static async Task Replay( string syntax, Profile profile, int column, Dictionary<string, string[]> cases, string[][] results ) {
		var preset = Assert.IsType<GnuRegexOptions>( typeof( GnuRegexProfiles ).GetProperty( syntax )!.GetValue( null ) );
		var count = 0;
		foreach ( var row in results ) {
			if ( !Expand( row[1] ).Contains( syntax ) ) { continue; }
			count++;
			var item = cases[row[0]];
			var options = preset with { IgnoreCase = item[1] == "1", MaximumMatchStates = 10000 };
			var pattern = Decode( item[2] );
			if ( !options.BareGroupParentheses ) { pattern = pattern.Replace( "(", @"\(" ).Replace( ")", @"\)" ); }
			var subject = Decode( item[3] );
			var expected = row[column];
			var compiled = GnuRegularExpressionProvider.ForLocale( profile ).Compile( pattern, options );
			if ( expected.StartsWith( "E:", StringComparison.Ordinal ) ) {
				var code = expected switch {
					"E:REG_ECOLLATE" => RegularExpressionDiagnosticCode.UnsupportedCollatingElement,
					"E:REG_ECTYPE" => RegularExpressionDiagnosticCode.InvalidCharacterClass,
					"E:REG_ERANGE" => RegularExpressionDiagnosticCode.InvalidRange,
					"E:REG_EBRACK" => RegularExpressionDiagnosticCode.UnterminatedBracketExpression,
					_ => throw new InvalidDataException( expected )
				};
				Assert.True( compiled.Diagnostic?.Code == code, $"{row[0]} expected {code}, got {compiled.Diagnostic}." );
				continue;
			}
			Assert.True( compiled.IsSuccess, $"{row[0]} failed with {compiled.Diagnostic}." );
			var expression = compiled.Expression!;
			var bytes = Encoding.UTF8.GetBytes( subject );
			var spans = ParseSpans( expected );
			int ToTextIndex( int offset ) => offset < 0 ? -1 : Encoding.UTF8.GetCharCount( bytes.AsSpan( 0, offset ) );
			var text = spans.Select( span => span.Select( ToTextIndex ).ToArray() ).ToArray();
			var ordinary = expression.Match( bytes );
			Assert.True( ordinary.IsMatch == (spans.Length != 0), $"{row[0]} expected {expected}." );
			AssertSpans( spans, ByteSpans( ordinary ) );
			AssertSpans( spans, ByteSpans( await expression.MatchAsync( RegularExpressionPreparedByteInput.Prepare( bytes ) ) ) );
			AssertSpans( text, TextSpans( await expression.MatchAsync( subject ) ) );
			var prepared = (IPreparedCompiledRegularExpression)expression;
			AssertSpans( text, TextSpans( prepared.MatchPrepared( PreparedInput.Prepare( subject ), new RegularExpressionMatchOptions() ) ) );
			if ( spans.Length > 1 ) {
				var suppressed = Compile( pattern, profile, options with { SuppressCaptures = true } );
				AssertSpans( [spans[0]], ByteSpans( suppressed.Match( bytes ) ) );
				AssertSpans( [text[0]], TextSpans( suppressed.Match( subject ) ) );
			}
		}
		Assert.Equal( cases.Count, count );
	}

	private static int[][] ParseSpans( string result ) {
		if ( result == "N" ) { return []; }
		Assert.StartsWith( "M:", result );
		return result[2..].Split( ';' ).Select( span => span.Split( ',' )
			.Select( offset => int.Parse( offset, CultureInfo.InvariantCulture ) ).ToArray() ).ToArray();
	}

	[Theory]
	[MemberData( nameof( Locales ) )]
	public void EveryDeclaredSequenceReplaysThreeNativeForms( string name ) {
		var profile = Profiles.Get( name );
		var count = 0;
		foreach ( var row in Rows( "LocaleElementInventory.tsv" ) ) {
			if ( row[0].EndsWith( "cs_CZ", StringComparison.Ordinal ) && profile != Profiles.CsCzUtf8 ) { continue; }
			var bytes = Convert.FromHexString( row[3] );
			var sequence = Encoding.UTF8.GetString( bytes );
			var symbol = "[." + sequence + ".]";
			foreach ( var term in new[] { symbol, "[=" + sequence + "=]", symbol + "-" + symbol } ) {
				var expression = Compile( "^[" + term + "]$", profile );
				AssertSpans( [[0, bytes.Length]], ByteSpans( expression.Match( bytes ) ) );
				AssertSpans( [[0, sequence.Length]], TextSpans( expression.Match( sequence ) ) );
			}
			count++;
		}
		Assert.Equal( profile == Profiles.CsCzUtf8 ? 872 : 868, count );
	}

	[Theory]
	[MemberData( nameof( Locales ) )]
	public void NamedAsciiEndpointsUseThePinnedSingleByteTable( string name ) {
		var profile = Profiles.Get( name );
		var data = CollationData.ForProfile( profile );
		var expected = Convert.FromHexString( Assert.Single( Rows( "GnuLocaleAscii.tsv" ), row => row[0] == name )[1] );
		Assert.Equal( 128, expected.Length );
		for ( var i = 0; i < expected.Length; i++ ) {
			Assert.Equal( expected[i], data.SingleByteOrder( new Rune( i ) ) );
		}
		Assert.False( Compile( "^[[.a.]-[.z.]]$", profile ).Match( "a" ).IsMatch );
		Assert.True( Compile( "^[a-z]$", profile ).Match( "a" ).IsMatch );
	}

	[Theory]
	[InlineData( "^[^c]$", "ch", false, true )]
	[InlineData( "^[[:alpha:][.ch.]]$", "ch", true, false )]
	[InlineData( "^[[.ೊ.]]ೕ$", "ೋ", true, false )]
	// Both managed policies accept this equivalence. The native BRE and GNU APIs disagree.
	[InlineData( "^[[=ch=]]$", "CH", true, true )]
	public void StrictAndGnuSelectionRemainIndependent( string pattern, string subject, bool strict, bool gnu ) {
		var posix = Ere.Provider.Default.Compile( pattern, new() { LocaleProfile = Profiles.CsCzUtf8 } );
		Assert.Equal( strict, posix.Expression!.Match( subject ).IsMatch );
		Assert.Equal( gnu, Compile( pattern ).Match( subject ).IsMatch );
	}

	[Theory]
	[InlineData( "😀[[.é.]]", RegularExpressionDiagnosticCode.UnsupportedCollatingElement, 3 )]
	[InlineData( "😀[z-a]", RegularExpressionDiagnosticCode.InvalidRange, 2 )]
	[InlineData( "😀[🫠-🫠]", RegularExpressionDiagnosticCode.UnsupportedCollatingElement, 3 )]
	[InlineData( "😀[[:combining:]]", RegularExpressionDiagnosticCode.InvalidCharacterClass, 3 )]
	[InlineData( "😀[[.éééééééééééééééé.]]", RegularExpressionDiagnosticCode.UnterminatedBracketExpression, 3 )]
	[InlineData( "😀[[.éééééééééééééééx.]]", RegularExpressionDiagnosticCode.UnsupportedCollatingElement, 3 )]
	public void DiagnosticsKeepUtf16OffsetsAndNativeNameByteLimits( string pattern, RegularExpressionDiagnosticCode code, int index ) {
		var result = GnuRegularExpressionProvider.ForLocale( Profiles.EnUsUtf8 ).Compile( pattern, GnuRegexProfiles.PosixBasic );
		Assert.Equal( code, result.Diagnostic!.Code );
		Assert.Equal( index, result.Diagnostic.PatternIndex );
	}

	[Fact]
	public void EachDistinctBranchProducesAtMostOneSuccessor() {
		var profile = Profiles.CsCzUtf8;
		var classes = new Internal.Gnu.LanguageCharacterClasses( profile );
		var options = GnuRegexProfiles.PosixBasic.ToCompilationOptions();
		int[] Positions( string pattern ) {
			var parser = new Internal.Parsing.Parser( pattern, options, classes, default );
			var node = Assert.IsType<LanguageBracket>( parser.Parse().Expression );
			var context = new RegexMatchContext( DecodedInput.Decode( "ch", default ), options, classes, false, false, default );
			return node.Match( context, new RegexMatchState( 0, 0 ) ).Select( state => state.Position ).ToArray();
		}
		Assert.Equal( new[] { 1, 2 }, Positions( "[c[.ch.]c[.ch.]]" ) );
		Assert.Equal( new[] { 1 }, Positions( "[c[.ch.][:alpha:]]" ) );
		Assert.Equal( new[] { 2 }, Positions( "[^c]" ) );
		Assert.Equal( new[] { 1 }, Positions( "[^[.ch.]]" ) );
		Assert.Empty( Positions( "[^c[.ch.]]" ) );
	}

	[Fact]
	public void StartBoundariesAndFoldedCapturesKeepOriginalBytes() {
		var expression = Compile( @"\(I[[.L·.]]\)", Profiles.TrTrUtf8, GnuRegexProfiles.PosixBasic with { IgnoreCase = true } );
		const string input = "😀iL·ıL·";
		var bytes = Encoding.UTF8.GetBytes( input );
		var prepared = RegularExpressionPreparedByteInput.Prepare( bytes );
		var text = expression.Match( input, new() { StartIndex = 2 } );
		AssertSpans( [[5, 8], [5, 8]], TextSpans( text ) );
		Assert.Equal( "ıL·", text.Match!.Captures[0].Value );
		var exact = expression.Match( prepared, new() { StartByteOffset = 8, RequireMatchAtStart = true } );
		AssertSpans( [[8, 13], [8, 13]], ByteSpans( exact ) );
		Assert.Equal( "ıL·"u8.ToArray(), exact.Match!.Captures[0].Value.ToArray() );
		Assert.False( expression.Match( prepared, new() { StartByteOffset = 4, RequireMatchAtStart = true } ).IsMatch );
		Assert.Equal( RegularExpressionDiagnosticCode.InvalidStartByteOffset, expression.Match( prepared, new() { StartByteOffset = 9 } ).Diagnostic!.Code );
		Assert.Equal( RegularExpressionDiagnosticCode.InvalidStartIndex, expression.Match( input, new() { StartIndex = 1 } ).Diagnostic!.Code );
	}

	[Fact]
	public void OpaqueUnitsStopLookaheadAndRawBytesKeepTheirOwnWidths() {
		var expression = Compile( "^[[.L·.]]$" );
		byte[] raw = [(byte)'L', 0xb7];
		Assert.False( expression.Match( raw ).IsMatch );
		AssertSpans( [[0, 2]], ByteSpans( expression.Match( raw, new() { DecodingMode = TextDecodingMode.Bytes } ) ) );
		AssertSpans( [[0, 3]], ByteSpans( expression.Match( "L·"u8.ToArray() ) ) );
		Assert.False( expression.Match( new byte[] { (byte)'L', 0xff, 0xc2, 0xb7 } ).IsMatch );
		byte[] invalid = [0xff];
		var inverse = Compile( "^[^�[.ch.]]$" );
		AssertSpans( [[0, 1]], ByteSpans( inverse.Match( invalid ) ) );
		Assert.False( inverse.Match( invalid, new() { InvalidEncodingPolicy = InvalidEncodingPolicy.Replace } ).IsMatch );
		Assert.Throws<DecoderFallbackException>( () => inverse.Match( invalid, new() { InvalidEncodingPolicy = InvalidEncodingPolicy.Throw } ) );
	}

	[Fact]
	public void CustomSeparatorExclusionAppliesOnlyToNegatedLists() {
		var options = GnuRegexProfiles.PosixBasic with { NegatedBracketExcludesNewline = true, LineSeparator = new Rune( '!' ) };
		var inverse = Compile( "^[^x]$", options: options );
		Assert.False( inverse.Match( "!" ).IsMatch );
		Assert.True( inverse.Match( "\n" ).IsMatch );
		Assert.True( Compile( @"^\W$", options: options ).Match( "!" ).IsMatch );
		Assert.True( Compile( @"^\S$", options: options ).Match( "!" ).IsMatch );
		Assert.True( Compile( "^[[.!.]]$", options: options ).Match( "!" ).IsMatch );
	}

	[Fact]
	public async Task FailedProbesUseTheBudgetAndCancellationLeavesPreparedInputReusable() {
		var prepared = RegularExpressionPreparedByteInput.Prepare( "ch"u8.ToArray() );
		var bounded = GnuRegexProfiles.PosixBasic with { MaximumMatchStates = 4 };
		foreach ( var pattern in new[] { "[[.ch.]]", "[[=e=]]", "[^cjklm]" } ) {
			var result = Compile( pattern, options: bounded ).Match( prepared );
			Assert.Equal( RegularExpressionDiagnosticCode.MatchResourceLimitExceeded, result.Diagnostic!.Code );
			Assert.Null( result.Match );
		}
		var expression = Compile( "[[.ch.]]", options: bounded with { MaximumMatchStates = 100 } );
		using var source = new CancellationTokenSource();
		source.Cancel();
		Assert.Throws<OperationCanceledException>( () =>
			GnuRegularExpressionProvider.ForLocale( Profiles.CsCzUtf8 ).Compile( "[[.ch.]]", bounded, source.Token ) );
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () =>
			await expression.MatchAsync( prepared, cancellationToken: source.Token ) );
		AssertSpans( [[0, 2]], ByteSpans( await expression.MatchAsync( prepared ) ) );
	}
}
