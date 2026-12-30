using System.Text;
using Icod.CommandFramework.RegularExpressions;
using Icod.CommandFramework.Text;
using Icod.Expressions.Conformance;
using Icod.Expressions.Gnu;
using Icod.Expressions.Gnu.Conformance;
using Icod.Expressions.Internal.Matching;
using Icod.Expressions.Internal.Text;
using Icod.Expressions.Locales;
using Icod.Expressions.Tests.Conformance;
using Xunit;
using static Icod.Expressions.Tests.Conformance.PosixMatchAssertions;
using static Icod.Expressions.Tests.Locales.GnuLocaleCorpus;

namespace Icod.Expressions.Tests.Locales;

public sealed class GnuLocaleExecutionTests {
	private sealed record Probe( string Id, bool Fold, string Pattern, string Input ) {
		internal byte[] Bytes { get; } = Utf8.GetBytes( Input );
		internal int[] Units { get; } = Input.EnumerateRunes().Select( rune => rune.Value ).ToArray();
		internal int[] Starts { get; } = Boundaries( Input.EnumerateRunes().Select( rune => rune.Utf8SequenceLength ) );
		internal GnuLocaleLinePattern? Line { get; } = GnuLocaleLinePattern.For( Pattern );
	}

	private static readonly Dictionary<string, Probe> Cases = Rows( "GnuExecutionCases.tsv" )
		.Select( row => new Probe( row[0], row[1] == "1", Decode( row[2] ), Decode( row[3] ) ) ).ToDictionary( item => item.Id );
	private static readonly Dictionary<(string Id, string Syntax, string Language, int Flags), Native[]> Matrix = ReadMatrix();

	public static IEnumerable<object[]> Compositions() =>
		from syntax in Syntaxes from language in Utf8Locales select new object[] { syntax, language };

	private static string Decode( string value ) => value == "<empty>" ? "" : value
		.Replace( "<LF>", "\n" ).Replace( "<CR>", "\r" ).Replace( "<NUL>", "\0" ).Replace( "<TAB>", "\t" );

	private static int[] Boundaries( IEnumerable<int> widths ) {
		var offsets = new List<int> { 0 };
		foreach ( var width in widths ) { offsets.Add( offsets[^1] + width ); }
		return offsets.ToArray();
	}

	// Each digit after the period names one flag combination. Each column
	// alternates forward and exact requests at successive scalar boundaries.
	private static Dictionary<(string, string, string, int), Native[]> ReadMatrix() {
		var matrix = new Dictionary<(string, string, string, int), Native[]>();
		foreach ( var ((key, syntax, language), row) in ReadResults( "GnuExecutionResults.tsv", "GnuCUtf8Execution.tsv" ) ) {
			var parts = key.Split( '.' );
			var id = parts[0];
			if ( parts.Length != 2 || parts[1].Length == 0 ) { throw new InvalidDataException( key ); }
			var columns = new[] { row.Glibc, row.GlibcNoSub, row.Included, row.IncludedNoSub }.Select( s => s.Split( '|' ) ).ToArray();
			var size = Cases[id].Starts.Length * 2;
			if ( columns.Any( column => column.Length != size ) ) { throw new InvalidDataException( key ); }
			var results = Enumerable.Range( 0, size ).Select( i =>
				new Native( columns[0][i], columns[1][i], columns[2][i], columns[3][i] ) ).ToArray();
			foreach ( var flag in parts[1] ) {
				if ( flag is < '0' or > '7' ) { throw new InvalidDataException( key ); }
				matrix.Add( (id, syntax, language, flag - '0'), results );
			}
		}
		return matrix;
	}

	// This comparison diagnoses native skips only. Managed line expectations
	// come from the independent literal model, including for exact searches.
	private static string FirstNativeExact( Native[] row, int request ) {
		for ( var i = request | 1; i < row.Length; i += 2 ) {
			if ( row[i].Glibc != "N" ) { return row[i].Glibc; }
		}
		return "N";
	}

	private static string Whole( string result ) => result.Split( ';' )[0];

	private sealed record NativeSkip( int Count, string First, string Forward = "N" );

	private static readonly Dictionary<string, NativeSkip> TurkishSkips = new() {
		["line-turkish"] = new( 104, "M:2,3;2,3", "M:4,6;4,6" ),
		["line-reference"] = new( 36, "M:10,12;10,11" ),
		["leftmost-minimal"] = new( 52, "M:1,2" ),
		["leftmost-minimal-group"] = new( 52, "M:1,2;1,2" ),
		["leftmost-reverse"] = new( 52, "M:1,2" ),
		["leftmost-prefix"] = new( 52, "M:1,2" ),
		["leftmost-astral"] = new( 104, "M:5,6;5,6", "M:7,9;7,9" ),
		["leftmost-reference"] = new( 44, "M:1,3;1,2" ),
		["leftmost-disabled"] = new( 8, "M:1,3;1,2" ),
		["leftmost-adjacent"] = new( 104, "M:2,3" )
	};

	[Fact]
	public void NativeInventorySeparatesSearchAndSuppressionDifferences() {
		Assert.Equal( 72, Cases.Count );
		Assert.Equal( 21, Cases.Values.Count( item => item.Line is not null ) );
		Assert.Equal( 107, Cases.Values.Where( item => item.Line is not null ).Sum( item => item.Starts.Length ) );
		Assert.Equal( 457, Cases.Values.Sum( item => item.Starts.Length ) );
		Assert.Equal( 72 * 13 * 5 * 8, Matrix.Count );
		var searches = 0;
		var matches = 0;
		var rejected = 0;
		var additionalRejections = 0;
		var misses = 0;
		var later = 0;
		var skipped = TurkishSkips.Keys.ToDictionary( id => id, _ => 0 );
		var suppressionChanges = 0;
		var quoted = 0;
		foreach ( var ((id, syntax, language, flags), row) in Matrix ) {
			var item = Cases[id];
			for ( var i = 0; i < row.Length; i++ ) {
				searches++;
				var result = row[i];
				var first = (i & 1) == 0 ? FirstNativeExact( row, i ) : result.Glibc;
				if ( item.Line is { } line ) {
					var expected = line.Expected( item.Units, item.Starts, item.Fold, language, syntax, flags, i / 2, (i & 1) != 0 );
					AssertSpans( expected, Parse( first ) );
				}
				if ( IsRejected( id, language ) ) {
					Assert.Equal( Rejected, result.Glibc );
					rejected++;
				} else if ( result.Glibc != "N" ) {
					Assert.StartsWith( "M:", result.Glibc );
					matches++;
				}
				var suppressed = Whole( result.Glibc );
				if ( first != result.Glibc ) {
					Assert.Equal( "tr_TR", language );
					Assert.True( (flags & 4) != 0 );
					Assert.NotNull( item.Line );
					Assert.True( item.Fold );
					var skip = TurkishSkips[id];
					Assert.Equal( skip.First, first );
					Assert.Equal( skip.Forward, result.Glibc );
					Assert.True( item.Starts[i / 2] < Parse( first )[0][0] );
					skipped[id]++;
					if ( skip.Forward != "N" ) {
						suppressed = Whole( first );
						suppressionChanges++;
					}
				}
				Assert.Equal( suppressed, result.GlibcNoSub );
				if ( IsFoldedLiteral( id, syntax ) ) {
					Assert.Equal( "N", result.Glibc );
					if ( LiteralStart( item, i ) >= 0 ) { quoted++; }
				}
				if ( result.Included == result.Glibc ) {
					Assert.Equal( result.GlibcNoSub, result.IncludedNoSub );
				} else if ( result.Included == Rejected ) {
					Assert.True( id is "line-common" or "common-boundary" or "line-czech" or "czech-boundary" );
					Assert.Equal( Rejected, result.IncludedNoSub );
					additionalRejections++;
				} else {
					Assert.Equal( "line-inverse", id );
					Assert.StartsWith( "M:", result.Glibc );
					Assert.Equal( Whole( result.Included ), result.IncludedNoSub );
					if ( result.Included == "N" ) { misses++; }
					else {
						Assert.Equal( "M:7,9;7,9", result.Included );
						later++;
					}
				}
			}
		}
		Assert.Equal( 475_280, searches );
		Assert.Equal( 171_310, matches );
		Assert.Equal( 16_640, rejected );
		Assert.Equal( 16_640, additionalRejections );
		Assert.Equal( 650, misses );
		Assert.Equal( 416, later );
		foreach ( var (id, skip) in TurkishSkips ) { Assert.Equal( skip.Count, skipped[id] ); }
		Assert.Equal( 608, skipped.Values.Sum() );
		Assert.Equal( 208, suppressionChanges );
		Assert.Equal( 1_680, quoted );
	}

	private static bool IsRejected( string id, string language ) =>
		(language != "cs_CZ" && (id is "line-czech" or "czech-boundary")) ||
		(language == "C" && (id is "line-common" or "common-boundary"));

	private static bool IsFoldedLiteral( string id, string syntax ) =>
		(syntax is "Awk" or "PosixAwk") && (id is "word-fold" or "boundary-fold");

	// The two disabled lowercase escapes match either case of the final
	// letter pair under managed folding. Both native builds miss them.
	private static int LiteralStart( Probe item, int request ) {
		var start = item.Starts[request / 2];
		var suffix = item.Bytes.AsSpan( start );
		var delta = item.Id == "word-fold" ? suffix.IndexOfAny( (byte)'w', (byte)'W' ) : suffix.IndexOfAny( (byte)'b', (byte)'B' );
		return delta < 0 || (delta > 0 && (request & 1) != 0) ? -1 : start + delta;
	}

	private static int[][] Expected( Probe item, string syntax, string language, int flags, int request, Native result ) {
		if ( item.Line is { } line ) {
			return line.Expected( item.Units, item.Starts, item.Fold, language, syntax, flags, request / 2, (request & 1) != 0 );
		}
		if ( IsFoldedLiteral( item.Id, syntax ) ) {
			var offset = LiteralStart( item, request );
			if ( offset < 0 ) { return []; }
			return [[offset, offset + 1], [offset, offset + 1]];
		}
		return Parse( result.Glibc );
	}

	[Theory]
	[MemberData( nameof( Compositions ) )]
	public async Task ExecutionFlagsKeepFullSubjectContextAndSourceSpans( string syntax, string language ) {
		var profile = Profiles.Get( language + ".UTF-8" );
		var preset = GnuProfileCaptureCases.Profile( syntax );
		foreach ( var item in Cases.Values ) {
			var input = RegularExpressionPreparedByteInput.Prepare( item.Bytes );
			var text = PreparedInput.Prepare( item.Input );
			int TextIndex( int offset ) => offset < 0 ? -1 : Utf8.GetCharCount( item.Bytes.AsSpan( 0, offset ) );
			foreach ( var newline in new[] { false, true } ) {
				var options = preset with { IgnoreCase = item.Fold, NewlineAnchors = newline };
				var rejected = IsRejected( item.Id, language );
				var ordinary = Compile( item.Pattern, profile, options, rejected );
				var suppressed = Compile( item.Pattern, profile, options with { SuppressCaptures = true }, rejected );
				if ( ordinary is null || suppressed is null ) { continue; }
				for ( var flags = 0; flags < 4; flags++ ) {
					var combination = flags + (newline ? 4 : 0);
					var row = Matrix[(item.Id, syntax, language, combination)];
					for ( var request = 0; request < row.Length; request++ ) {
						var start = item.Starts[request / 2];
						var exact = (request & 1) != 0;
						var search = new RegularExpressionByteMatchOptions {
							StartByteOffset = start, RequireMatchAtStart = exact,
							NotBeginningOfLine = (flags & 1) != 0, NotEndOfLine = (flags & 2) != 0
						};
						var textSearch = new RegularExpressionMatchOptions {
							StartIndex = TextIndex( start ), RequireMatchAtStart = exact,
							NotBeginningOfLine = search.NotBeginningOfLine, NotEndOfLine = search.NotEndOfLine
						};
						var bytes = Expected( item, syntax, language, combination, request, row[request] );
						var chars = bytes.Select( pair => pair.Select( TextIndex ).ToArray() ).ToArray();
						Check( bytes, ByteSpans( ordinary.Match( item.Bytes, matchOptions: search ) ) );
						Check( chars, TextSpans( ((IPreparedCompiledRegularExpression)ordinary).MatchPrepared( text, textSearch ) ) );
						Check( bytes.Length == 0 ? [] : [bytes[0]], ByteSpans( await suppressed.MatchAsync( input, search ) ) );
						Check( chars.Length == 0 ? [] : [chars[0]], TextSpans( await suppressed.MatchAsync( item.Input, textSearch ) ) );

						void Check( int[][] expected, int[][] actual ) =>
							CheckSpans( item.Id, expected, actual, start, exact, newline, flags );
					}
				}
			}
		}
	}

	[Theory]
	[MemberData( nameof( Compositions ) )]
	public async Task LeftmostFoldedLinesPreserveOriginalValuesAcrossInputSurfaces( string syntax, string language ) {
		var profile = Profiles.Get( language + ".UTF-8" );
		var preset = GnuProfileCaptureCases.Profile( syntax );
		var turkish = language == "tr_TR";
		var literalDigit = syntax is "Awk" or "PosixMinimalExtended";
		foreach ( var separator in new[] { '\n', '\0' } ) {
			foreach ( var suppress in new[] { false, true } ) {
				var options = preset with {
					IgnoreCase = true, NewlineAnchors = true, LineSeparator = new Rune( separator ),
					SuppressCaptures = suppress, MaximumMatchStates = 10_000
				};
				// The smallest skip needs no group. Include raw byte mode for
				// this ASCII subject, with an exact miss and an exact hit.
				var bare = Compile( "^i$", profile, options, false )!;
				var single = $"{separator}i{separator}";
				await CompleteSpanCaptureTests.AssertResults( bare, single, [[1, 2]], 0, 0, false );
				await CompleteSpanCaptureTests.AssertResults( bare, single, [], 0, 0, true );
				await CompleteSpanCaptureTests.AssertResults( bare, single, [[1, 2]], 1, 1, true );

				int[][] Spans( int start, int length, int capture ) => suppress
					? [[start, start + length]] : [[start, start + length], [start, start + capture]];

				var group = Compile( "^(i)$", profile, options, false )!;
				var lines = "😀\ni\nİ\nı".Replace( '\n', separator );
				await CompleteSpanCaptureTests.AssertResults( group, lines, Spans( 3, 1, 1 ), 0, 0, false, Spans( 5, 1, 1 ) );
				await CompleteSpanCaptureTests.AssertResults( group, lines, Spans( turkish ? 5 : 7, 1, 1 ), 4, 6, false,
					Spans( turkish ? 7 : 10, 2, 2 ) );

				// The first eligible pair is iİ, iI or i1. Group 1 always
				// captures the single original i when registers are requested.
				var pair = Compile( @"^(i)\1$", profile, options, false )!;
				var pairs = "😀\niİ\niI\ni1".Replace( '\n', separator );
				var textStart = literalDigit ? 9 : turkish ? 3 : 6;
				var byteStart = literalDigit ? 12 : turkish ? 5 : 9;
				await CompleteSpanCaptureTests.AssertResults( pair, pairs, Spans( textStart, 2, 1 ), 2, 4, false,
					Spans( byteStart, turkish && !literalDigit ? 3 : 2, 1 ) );
			}
		}
	}

	private static void CheckSpans( string id, int[][] expected, int[][] actual, int start, bool exact, bool newline, int flags ) {
		if ( !PosixAnchorCorpus.SameSpans( expected, actual ) ) {
			Assert.Fail( $"{id} at byte {start}, exact={exact}, newline={newline}, flags={flags}. Expected {System.Text.Json.JsonSerializer.Serialize( expected )}, got {System.Text.Json.JsonSerializer.Serialize( actual )}." );
		}
	}

	private static readonly int[] Separators = [0, 0x2028, 0x1f600, 0xe9];

	[Theory]
	[MemberData( nameof( Compositions ) )]
	public void CustomLineAnchorsFollowTheIndependentScalarModel( string syntax, string language ) {
		var profile = Profiles.Get( language + ".UTF-8" );
		var preset = GnuProfileCaptureCases.Profile( syntax );
		var policy = Assert.Single( CByteDomainCases.Profiles, item => item.Name == syntax );
		foreach ( var separator in Separators ) {
			// Include a real LF, NUL, adjacent separators and uppercase É.
			// Folded equality with é does not create a new line boundary.
			int[] units = [separator, separator, 'a', separator, 0, separator, 10, separator, 'É', separator, 0x10428];
			var runes = units.Select( value => new Rune( value ) ).ToArray();
			var input = String.Concat( runes.Select( rune => rune.ToString() ) );
			var offsets = Boundaries( runes.Select( rune => rune.Utf8SequenceLength ) );
			var prepared = RegularExpressionPreparedByteInput.Prepare( Utf8.GetBytes( input ) );
			foreach ( var newline in new[] { false, true } ) {
				var options = preset with { LineSeparator = new Rune( separator ), NewlineAnchors = newline, IgnoreCase = true };
				foreach ( var item in AnchorSearchCases.All ) {
					if ( item.Id is not ("begin-empty" or "end-empty" or "empty-line" or "line-dot" or "line-negated") ) { continue; }
					var expression = Compile( item.Pattern( true ), profile, options, false )!;
					for ( var flags = 0; flags < 4; flags++ ) {
						for ( var start = 0; start < offsets.Length; start++ ) {
							foreach ( var exact in new[] { false, true } ) {
								var expected = item.Expected( units, start, exact, flags, newline, true, false,
									policy.DotNull, policy.DotLf, separator: separator );
								var actual = expression.Match( prepared, new RegularExpressionByteMatchOptions {
									StartByteOffset = offsets[start], RequireMatchAtStart = exact,
									NotBeginningOfLine = (flags & 1) != 0, NotEndOfLine = (flags & 2) != 0
								} );
								CheckSpans( item.Id, AnchorSearchCases.Project( expected, offsets ), ByteSpans( actual ),
									offsets[start], exact, newline, flags );
							}
						}
					}
				}
			}
		}
	}

	[Theory]
	[MemberData( nameof( Compositions ) )]
	public void CustomSeparatorsKeepWordContextDotBracketsAndPatternLfIndependent( string syntax, string language ) {
		var profile = Profiles.Get( language + ".UTF-8" );
		var preset = GnuProfileCaptureCases.Profile( syntax );
		var enabled = syntax is not ("Awk" or "PosixAwk");
		foreach ( var scalar in Separators ) {
			var separator = new Rune( scalar );
			var options = preset with {
				LineSeparator = separator, NewlineAnchors = true, IgnoreCase = true,
				DotMatchesNull = true, DotMatchesNewline = false, NegatedBracketExcludesNewline = true
			};
			var word = scalar == 'é';
			var space = scalar == 0x2028;
			var subject = String.Concat( "β", separator.ToString(), "𐐨" );
			var after = 1 + separator.Utf16SequenceLength;
			foreach ( var token in WordDomainCases.Assertions ) {
				var expression = Compile( $@"(\{token})", profile, options, false )!;
				Check( expression, 1, 1, enabled && WordDomainCases.Assertion( token, true, word, false, false ) );
				Check( expression, after, after, enabled && WordDomainCases.Assertion( token, word, true, false, false ) );
			}
			foreach ( var (pattern, matches) in new[] {
				(@"(\w)", enabled && word), (@"(\W)", enabled && !word), (@"(\s)", enabled && space), (@"(\S)", enabled && !space),
				("(.)", false), ("([^x])", false), ("([" + separator.ToString() + "])", true)
			} ) {
				Check( Compile( pattern, profile, options, false )!, 1, after, matches );
			}
			Check( Compile( "(^)", profile, options, false )!, after, after, true );
			Check( Compile( "($)", profile, options, false )!, 1, 1, true );
			foreach ( var pattern in new[] { "(.)", "([^x])" } ) {
				var expression = Compile( pattern, profile, options, false )!;
				AssertSpans( [[0, 1], [0, 1]], TextSpans( expression.Match( "\n" ) ) );
				AssertSpans( [[0, 1], [0, 1]], TextSpans( expression.Match( "É" ) ) );
			}
			var lf = Compile( "(β\n𐐨)", profile, options, false )!;
			var alternation = syntax is "Grep" or "Egrep" or "PosixEgrep";
			Check( lf, 0, 1, alternation );
			var width = alternation ? 1 : 4;
			AssertSpans( [[0, width], [0, width]], TextSpans( lf.Match( "β\n𐐨" ) ) );

			void Check( ICompiledRegularExpression expression, int start, int end, bool matches ) {
				var result = expression.Match( subject, new RegularExpressionMatchOptions {
					StartIndex = start, RequireMatchAtStart = true, NotBeginningOfLine = true, NotEndOfLine = true
				} );
				AssertSpans( matches ? [[start, end], [start, end]] : [], TextSpans( result ) );
			}
		}
	}

	[Theory]
	[InlineData( "en_US" )]
	[InlineData( "de_DE" )]
	[InlineData( "C" )]
	[InlineData( "tr_TR" )]
	[InlineData( "cs_CZ" )]
	public void OpaqueInputCannotSupplyASeparatorOrWordCharacter( string language ) {
		var profile = Profiles.Get( language + ".UTF-8" );
		byte[] malformed = [0x61, 0xff, 0x62];
		byte[] real = [0x61, 0xf3, 0xb0, 0x83, 0xbf, 0x62];
		Check( malformed, new(), 0xf00ff, false, false );
		Check( real, new(), 0xf00ff, true, false );
		Check( malformed, new() { InvalidEncodingPolicy = InvalidEncodingPolicy.Replace }, 0xfffd, true, false );
		Check( malformed, new() { DecodingMode = TextDecodingMode.Bytes }, 0xff, true, true );

		void Check( byte[] bytes, RegularExpressionInputOptions decoding, int separator, bool line, bool word ) {
			var prepared = RegularExpressionPreparedByteInput.Prepare( bytes, decoding );
			var options = GnuRegexProfiles.PosixExtended with {
				NewlineAnchors = true, LineSeparator = new Rune( separator ), DotMatchesNewline = false, NegatedBracketExcludesNewline = true
			};
			var end = bytes.Length - 1;
			foreach ( var (pattern, expected) in new (string, int[][])[] {
				("a$", line ? [[0, 1]] : []), ("^b", line ? [[end, end + 1]] : []),
				(@"a\b", word ? [] : [[0, 1]]), (@"(\w)", word ? [[1, end], [1, end]] : []),
				("(.)", line ? [] : [[1, end], [1, end]]), ("([^x])", line ? [] : [[1, end], [1, end]])
			} ) {
				var expression = Compile( pattern, profile, options, false )!;
				var search = pattern[0] == '(' ? new RegularExpressionByteMatchOptions { StartByteOffset = 1, RequireMatchAtStart = true } : new();
				AssertSpans( expected, ByteSpans( expression.Match( prepared, search ) ) );
				AssertSpans( expected, ByteSpans( expression.Match( bytes, decoding, search ) ) );
			}
		}
	}
}
