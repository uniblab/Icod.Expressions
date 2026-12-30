using System.Globalization;
using System.Text;
using Icod.CommandFramework.RegularExpressions;
using Icod.CommandFramework.Text;
using Icod.Expressions.Conformance;
using Icod.Expressions.Gnu;
using Icod.Expressions.Gnu.Conformance;
using Icod.Expressions.Internal.Gnu;
using Icod.Expressions.Locales;
using Icod.Expressions.Tests.Conformance;
using Icod.Expressions.Tests.Gnu;
using Xunit;
using static Icod.Expressions.Tests.Conformance.PosixMatchAssertions;

namespace Icod.Expressions.Tests.Locales;

public sealed class GnuLocaleSelectionTests {
	private const string Rejected = "E:REG_ECOLLATE";
	private static readonly Encoding Utf8 = new UTF8Encoding( false, true );
	private static readonly string[] Syntaxes = GnuCanonicalProfileTests.ProfileNames().Select( row => (string)row[0] ).ToArray();
	private static readonly string[] Languages = ["en_US", "de_DE", "tr_TR", "cs_CZ"];
	private static readonly string[][] Cases = Rows( "GnuSelectionCases.tsv" ).ToArray();
	private static readonly string[][] Families = Rows( "GnuSelectionFamilies.tsv" ).ToArray();
	private static readonly Dictionary<(string Id, string Syntax, string Language), Native> Results = ReadResults();

	private sealed record Native( string Glibc, string GlibcNoSub, string Included, string IncludedNoSub );

	// Independent complete-span policy. Preserve the raw registers, including
	// reversed offsets, and never derive a managed span by clamping them.
	private static readonly Dictionary<string, (string Raw, int[][] Managed)> CompleteSpans = new() {
		["accent-nested"] = ("M:0,8;0,-1;0,-1", [[0, 8], [0, 4], [0, 4]]),
		["interval-enclosing"] = ("M:0,8;0,-1;0,-1", [[0, 8], [0, 8], [2, 6]]),
		["interval-enclosing-exact"] = ("M:4,12;4,3;4,3", [[4, 12], [4, 12], [6, 10]]),
		["interval-nested"] = ("M:0,8;0,-1;0,-1;0,-1", [[0, 8], [0, 8], [0, 8], [2, 6]]),
		["interval-outer-ref"] = ("M:0,16;0,-1;0,-1", [[0, 16], [0, 8], [2, 6]]),
		["mixed-width-enclosing"] = ("M:4,16;4,3;4,3", [[4, 16], [4, 16], [8, 14]]),
		["common-enclosing"] = ("M:0,12;0,-1;0,-1", [[0, 12], [0, 6], [0, 6]])
	};

	public static IEnumerable<object[]> Compositions() =>
		from syntax in Syntaxes from language in Languages select new object[] { syntax, language };

	private static IEnumerable<string[]> Rows( string name ) {
		using var stream = typeof( GnuLocaleSelectionTests ).Assembly.GetManifestResourceStream( name )!;
		using var reader = new StreamReader( stream, Utf8 );
		reader.ReadLine();
		while ( reader.ReadLine() is { } line ) { yield return line.Split( '\t' ); }
	}

	private static string[] Expand( string field, string[] names ) {
		if ( field == "*" ) { return names; }
		var except = field.StartsWith( '!' );
		var list = (except ? field[1..] : field).Split( ',' );
		if ( list.Except( names ).Any() ) { throw new InvalidDataException( field ); }
		return except ? names.Except( list ).ToArray() : list;
	}

	private static Dictionary<(string, string, string), Native> ReadResults() {
		var results = new Dictionary<(string, string, string), Native>();
		foreach ( var row in Rows( "GnuSelectionResults.tsv" ) ) {
			if ( row.Length != 7 ) { throw new InvalidDataException( row[0] ); }
			var native = new Native( row[3], row[4], row[5], row[6] );
			foreach ( var syntax in Expand( row[1], Syntaxes ) ) {
				foreach ( var language in Expand( row[2], Languages ) ) {
					results.Add( (row[0], syntax, language), native );
				}
			}
		}
		return results;
	}

	// Parentheses, braces and bars in the corpus denote operators. Under
	// limited profiles the corresponding literal controls are intentional.
	private static string Spell( string pattern, GnuRegexOptions options ) {
		if ( !options.BareGroupParentheses ) { pattern = pattern.Replace( "(", @"\(" ).Replace( ")", @"\)" ); }
		if ( options.RecognizeIntervals && !options.BareIntervalBraces ) { pattern = pattern.Replace( "{", @"\{" ).Replace( "}", @"\}" ); }
		return options.BareAlternationBar ? pattern : pattern.Replace( "|", @"\|" );
	}

	private static ICompiledRegularExpression? Compile( string pattern, Profile profile, GnuRegexOptions options, bool rejected ) {
		var result = Compiler.CompileLanguageForQualification( Spell( pattern, options ), profile, options );
		if ( rejected ) {
			Assert.Equal( RegularExpressionDiagnosticCode.UnsupportedCollatingElement, result.Diagnostic!.Code );
			return null;
		}
		Assert.True( result.IsSuccess, $"{pattern} failed with {result.Diagnostic}." );
		return result.Expression!;
	}

	private static int[][] Parse( string result ) {
		if ( result == "N" ) { return []; }
		Assert.StartsWith( "M:", result );
		return result[2..].Split( ';' ).Select( span => span.Split( ',' )
			.Select( value => int.Parse( value, CultureInfo.InvariantCulture ) ).ToArray() ).ToArray();
	}

	private static IEnumerable<string> Subjects( string[] family ) {
		for ( var length = 0; length <= 4; length++ ) {
			for ( var bits = 0; bits < 1 << length; bits++ ) {
				yield return String.Concat( Enumerable.Range( 0, length ).Select( bit => family[2 + ((bits >> bit) & 1)] ) );
			}
		}
	}

	[Theory]
	[MemberData( nameof( Compositions ) )]
	public async Task DirectedRegistersPreserveSourceValuesAndSuppression( string syntax, string language ) {
		var profile = Profiles.Get( language + ".UTF-8" );
		var preset = GnuProfileCaptureCases.Profile( syntax );
		foreach ( var row in Cases ) {
			var native = Results[(row[0], syntax, language)];
			var input = row[3];
			var bytes = Utf8.GetBytes( input );
			int TextIndex( int offset ) => offset < 0 ? -1 : Utf8.GetCharCount( bytes.AsSpan( 0, offset ) );
			var first = int.Parse( row[4], CultureInfo.InvariantCulture );
			var options = preset with { IgnoreCase = row[1] == "1" };
			foreach ( var suppress in new[] { false, true } ) {
				var compiled = Compile( row[2], profile, options with { SuppressCaptures = suppress }, native.Glibc == Rejected );
				if ( compiled is null ) { continue; }
				int[][] expected;
				if ( !preset.DisableBackReferences && CompleteSpans.TryGetValue( row[0], out var complete ) ) {
					Assert.Equal( complete.Raw, native.Glibc );
					expected = complete.Managed;
				} else {
					expected = Parse( native.Glibc );
				}
				// Managed suppression removes only public registers. RE_NO_SUB
				// has a separate observation and can even change match existence.
				if ( suppress && expected.Length > 1 ) { expected = [expected[0]]; }
				var text = expected.Select( span => span.Select( TextIndex ).ToArray() ).ToArray();
				await CompleteSpanCaptureTests.AssertResults( compiled, input, text, TextIndex( first ), first, row[5] == "1", expected );
			}
		}
	}

	// Each compressed row represents a forward search from zero. The native
	// collector verified this translation for every original subject and start.
	private static int[][] Translate( int[][] spans, int offset, bool exact ) {
		if ( spans.Length == 0 || (exact && spans[0][0] != 0) ) { return []; }
		if ( offset == 0 ) { return spans; }
		return spans.Select( span => span[0] < 0 ? span : new[] { span[0] + offset, span[1] + offset } ).ToArray();
	}

	[Theory]
	[MemberData( nameof( Compositions ) )]
	public void EveryBoundaryReplaysOrdinaryAndSuppressedSearches( string syntax, string language ) {
		var profile = Profiles.Get( language + ".UTF-8" );
		var preset = GnuProfileCaptureCases.Profile( syntax );
		foreach ( var family in Families ) {
			var prefix = family[0] + ".";
			var expected = Subjects( family ).ToDictionary( s => s, s => Results[(prefix + s, syntax, language)].Glibc );
			var rejected = expected[""] == Rejected;
			var ordinary = Compile( family[1], profile, preset, rejected );
			var suppressed = Compile( family[1], profile, preset with { SuppressCaptures = true, MaximumMatchStates = 500_000 }, rejected );
			if ( rejected ) {
				Assert.All( expected.Values, value => Assert.Equal( Rejected, value ) );
				continue;
			}
			var spans = expected.ToDictionary( pair => pair.Key, pair => Parse( pair.Value ) );
			foreach ( var subject in expected.Keys ) {
				var bytes = Utf8.GetBytes( subject );
				var prepared = RegularExpressionPreparedByteInput.Prepare( bytes );
				foreach ( var start in Enumerable.Range( 0, subject.Length + 1 ) ) {
					var offset = Utf8.GetByteCount( subject.AsSpan( 0, start ) );
					foreach ( var exact in new[] { false, true } ) {
						var search = new RegularExpressionByteMatchOptions { StartByteOffset = offset, RequireMatchAtStart = exact };
						var target = Translate( spans[subject[start..]], offset, exact );
						Check( target, ordinary!.Match( bytes, matchOptions: search ) );
						Check( target.Length == 0 ? [] : [target[0]], suppressed!.Match( prepared, search ) );

						void Check( int[][] wanted, RegularExpressionByteMatchResult actual ) {
							var observed = ByteSpans( actual );
							if ( !PosixAnchorCorpus.SameSpans( wanted, observed ) ) {
								Assert.Fail( $"{family[0]} on '{subject}' at byte {offset}, exact={exact}. Expected {System.Text.Json.JsonSerializer.Serialize( wanted )}, got {System.Text.Json.JsonSerializer.Serialize( observed )}." );
							}
						}
					}
				}
			}
		}
	}

	[Fact]
	public void NativeInventoryAccountsForEveryObservationAndPolicyDifference() {
		Assert.Equal( 100, Cases.Length );
		Assert.Equal( 19, Families.Length );
		Assert.Equal( 13, Syntaxes.Length );
		Assert.Equal( (100 + 19 * 31) * 13 * 4, Results.Count );
		var totals = new Dictionary<(string Id, bool Exact), int>();
		foreach ( var row in Cases ) { totals.Add( (row[0], false), 1 ); }
		foreach ( var family in Families ) {
			Assert.Single( family[2] );
			Assert.Single( family[3] );
			Assert.NotEqual( family[2], family[3] );
			foreach ( var subject in Subjects( family ) ) {
				for ( var start = 0; start <= subject.Length; start++ ) {
					foreach ( var exact in new[] { false, true } ) {
						var key = (family[0] + "." + subject[start..], exact);
						totals[key] = totals.GetValueOrDefault( key ) + 1;
					}
				}
			}
		}
		var searches = 0;
		var normalized = 0;
		var suppressedDifferences = 0;
		var unsupported = 0;
		var includedMisses = 0;
		foreach ( var ((id, exact), count) in totals ) {
			foreach ( var syntax in Syntaxes ) {
				foreach ( var language in Languages ) {
					var native = Results[(id, syntax, language)];
					searches += count;
					string Result( string value ) => exact && value.StartsWith( "M:", StringComparison.Ordinal )
						&& !value.StartsWith( "M:0,", StringComparison.Ordinal ) ? "N" : value;
					var glibc = Result( native.Glibc );
					var noSub = Result( native.GlibcNoSub );
					var included = Result( native.Included );
					if ( CompleteSpans.ContainsKey( id ) && glibc != "N" ) { normalized += count; }
					if ( noSub != glibc.Split( ';' )[0] ) {
						Assert.Equal( "N", glibc );
						Assert.StartsWith( "M:", noSub );
						suppressedDifferences += count;
					}
					if ( glibc == included ) {
						Assert.Equal( noSub, Result( native.IncludedNoSub ) );
					} else if ( included == Rejected ) {
						Assert.Equal( Rejected, native.IncludedNoSub );
						unsupported += count;
					} else {
						Assert.Contains( id, new[] { "czech-negated", "accent-fold", "accent-identity", "accent-range", "accent-repeat" } );
						Assert.StartsWith( "M:", glibc );
						Assert.Equal( "N", included );
						Assert.Equal( "N", native.IncludedNoSub );
						includedMisses += count;
					}
				}
			}
		}
		Assert.Equal( 260_104, searches );
		Assert.Equal( 308, normalized );
		Assert.Equal( 34_144, suppressedDifferences );
		Assert.Equal( 112_944, unsupported );
		Assert.Equal( 189, includedMisses );
	}

	[Fact]
	public void RawAndOpaqueBackreferencesKeepAuthoritativeBytes() {
		var profile = Profiles.EnUsUtf8;
		var options = GnuRegexProfiles.PosixExtended;
		var element = Compile( @"^([[.L·.]])\1$", profile, options, false )!;
		byte[] raw = [0x4c, 0xb7, 0x4c, 0xb7];
		AssertSpans( [], ByteSpans( element.Match( raw ) ) );
		AssertSpans( [[0, 4], [0, 2]], ByteSpans( element.Match( raw, new() { DecodingMode = TextDecodingMode.Bytes } ) ) );
		var inverse = Compile( @"^([^x])\1$", profile, options, false )!;
		AssertSpans( [[0, 2], [0, 1]], ByteSpans( inverse.Match( new byte[] { 0xff, 0xff } ) ) );
		byte[] mixed = [0xff, 0xfe];
		AssertSpans( [], ByteSpans( inverse.Match( mixed ) ) );
		var replaced = inverse.Match( mixed, new() { InvalidEncodingPolicy = InvalidEncodingPolicy.Replace } );
		AssertSpans( [[0, 2], [0, 1]], ByteSpans( replaced ) );
		Assert.Equal( new byte[] { 0xff }, replaced.Match!.Captures[0].Value.ToArray() );
		Assert.Throws<DecoderFallbackException>( () => inverse.Match( mixed, new() { InvalidEncodingPolicy = InvalidEncodingPolicy.Throw } ) );
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public async Task FailedAndCancelledSearchesLeaveNoPartialRegisters( bool suppress ) {
		const string pattern = @"^(([L·[.L·.]])*)\1$";
		var input = RegularExpressionPreparedByteInput.Prepare( "L·L·"u8.ToArray() );
		var options = GnuRegexProfiles.PosixBasic with { SuppressCaptures = suppress, MaximumMatchStates = 12 };
		var bounded = Compile( pattern, Profiles.DeDeUtf8, options, false )!;
		var failed = bounded.Match( input );
		Assert.Equal( RegularExpressionDiagnosticCode.MatchResourceLimitExceeded, failed.Diagnostic!.Code );
		Assert.Null( failed.Match );
		var adequate = Compile( pattern, Profiles.DeDeUtf8, options with { MaximumMatchStates = 10_000 }, false )!;
		using var source = new CancellationTokenSource();
		source.Cancel();
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => await adequate.MatchAsync( input, cancellationToken: source.Token ) );
		AssertSpans( suppress ? [[0, 6]] : [[0, 6], [0, 3], [1, 3]], ByteSpans( await adequate.MatchAsync( input ) ) );
	}

	[Fact]
	public async Task ConcurrentFoldedReferencesKeepProfileAndSourceCoordinates() {
		var input = RegularExpressionPreparedByteInput.Prepare( "😀iİ"u8.ToArray() );
		var search = new RegularExpressionByteMatchOptions { StartByteOffset = 4, RequireMatchAtStart = true };
		var options = GnuRegexProfiles.PosixExtended with { IgnoreCase = true };
		var expressions = Languages.Select( name => Compile( @"(i)\1", Profiles.Get( name + ".UTF-8" ), options, false )! ).ToArray();
		await Task.WhenAll( Enumerable.Range( 0, 64 ).Select( index => Task.Run( () => {
			var i = index % expressions.Length;
			var result = expressions[i].Match( input, search );
			AssertSpans( Languages[i] == "tr_TR" ? [[4, 7], [4, 5]] : [], ByteSpans( result ) );
		} ) ) );
	}
}
