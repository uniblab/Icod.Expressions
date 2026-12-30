using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using Icod.CommandFramework.RegularExpressions;
using Icod.CommandFramework.Text;
using Icod.Expressions.Conformance;
using Icod.Expressions.Gnu.Conformance;
using Icod.Expressions.Internal.Posix;
using Icod.Expressions.Locales;
using Xunit;
using static Icod.Expressions.Tests.Conformance.PosixMatchAssertions;

namespace Icod.Expressions.Tests.Locales;

public sealed class LocaleInputTests {
	private static readonly RegularExpressionInputOptions Preserve = new();
	private static readonly RegularExpressionInputOptions Replace = new() { InvalidEncodingPolicy = InvalidEncodingPolicy.Replace };
	private static readonly RegularExpressionInputOptions Throw = new() { InvalidEncodingPolicy = InvalidEncodingPolicy.Throw };
	private static readonly RegularExpressionInputOptions Raw = Throw with { DecodingMode = TextDecodingMode.Bytes };
	private static readonly string[] Syntaxes = ["BRE", "ERE", .. GnuLocaleCorpus.Syntaxes];

	public static IEnumerable<object[]> Compositions() =>
		from syntax in Syntaxes from language in GnuLocaleCorpus.Languages select new object[] { syntax, language };

	public static IEnumerable<object[]> NumericEscapes() => Compositions().Where( row => (string)row[0] != "ERE" );

	public static IEnumerable<object[]> GnuCompositions() => Compositions().Where( row => (string)row[0] is not ("BRE" or "ERE") );

	private sealed class Dialect( string syntax, string language ) {
		internal Profile Profile { get; } = Profiles.Get( language + ".UTF-8" );

		internal ICompiledRegularExpression Compile( string pattern, bool fold = false, bool suppress = false, int limit = int.MaxValue ) {
			if ( syntax is not ("BRE" or "ERE") ) {
				return GnuLocaleCorpus.Compile( pattern, Profile, GnuProfileCaptureCases.Profile( syntax ) with {
					IgnoreCase = fold, SuppressCaptures = suppress, MaximumMatchStates = limit
				}, false )!;
			}
			if ( syntax == "BRE" ) { pattern = pattern.Replace( "(", @"\(" ).Replace( ")", @"\)" ); }
			var result = Compiler.CompileLanguageForQualification( pattern, new() {
				LocaleProfile = Profile, IgnoreCase = fold, SuppressCaptures = suppress, MaximumMatchStates = limit
			}, syntax == "ERE" );
			Assert.True( result.IsSuccess, result.Diagnostic?.Message );
			return result.Expression!;
		}
	}

	// A null expectation denotes an invalid start. An empty span list is a successful search with no match.
	private static async Task CheckBytes( ICompiledRegularExpression expression, byte[] input, RegularExpressionInputOptions options,
		int[][]? expected, int start = 0, bool exact = false ) {
		var search = new RegularExpressionByteMatchOptions { StartByteOffset = start, RequireMatchAtStart = exact };
		var prepared = RegularExpressionPreparedByteInput.Prepare( input, options );
		Check( expression.Match( input, options, search ) );
		Check( await expression.MatchAsync( input, options, search ) );
		Check( expression.Match( prepared, search ) );
		Check( await expression.MatchAsync( prepared, search ) );

		void Check( RegularExpressionByteMatchResult result ) {
			if ( expected is null ) {
				Assert.False( result.IsSuccess );
				Assert.Null( result.Match );
				Assert.Equal( RegularExpressionDiagnosticCode.InvalidStartByteOffset, result.Diagnostic?.Code );
				return;
			}
			var actual = ByteSpans( result );
			if ( !PosixAnchorCorpus.SameSpans( expected, actual ) ) {
				Assert.Fail( $"{Convert.ToHexString( input )} at byte {start}, exact={exact}, {options}. Expected {JsonSerializer.Serialize( expected )}, got {JsonSerializer.Serialize( actual )}." );
			}
			if ( result.Match is not { } match ) { return; }
			Assert.True( input.AsSpan( match.ByteIndex, match.ByteLength ).SequenceEqual( match.Value.Span ) );
			foreach ( var capture in match.Captures ) {
				Assert.True( input.AsSpan( capture.ByteIndex, capture.ByteLength ).SequenceEqual( capture.Value.Span ) );
			}
		}
	}

	[Theory]
	[MemberData( nameof( Compositions ) )]
	public async Task EveryLoneHighByteKeepsItsIdentityAndSliceRelativeDiagnostic( string syntax, string language ) {
		var dialect = new Dialect( syntax, language );
		var earlier = dialect.Compile( "é" );
		var inverse = dialect.Compile( "([^\ufffd])" );
		var replacement = dialect.Compile( "(\ufffd)" );
		var printable = dialect.Compile( "([[:print:]])" );
		for ( var value = 0x80; value <= 0xff; value++ ) {
			byte[] unit = [(byte)value];
			await CheckBytes( inverse, unit, Preserve, [[0, 1], [0, 1]] );
			await CheckBytes( printable, unit, Preserve, [] );
			await CheckBytes( replacement, unit, Preserve, [] );
			await CheckBytes( replacement, unit, Replace, [[0, 1], [0, 1]] );
			await CheckBytes( inverse, unit, Replace, [] );

			// Neither the invalid byte before the slice nor potential continuations after it count.
			byte[] source = [0xff, 0xc3, 0xa9, (byte)value, 0x80, 0x80, 0x80];
			var slice = source.AsMemory( 1, 3 );
			var sync = Assert.Throws<DecoderFallbackException>( () => earlier.Match( slice, Throw ) );
			var asyncError = await Assert.ThrowsAsync<DecoderFallbackException>( async () => {
				_ = await earlier.MatchAsync( slice, Throw, new() { StartByteOffset = -1 } );
			} );
			var prepare = Assert.Throws<DecoderFallbackException>( () => RegularExpressionPreparedByteInput.Prepare( slice, Throw ) );
			source[3] = 0;
			foreach ( var error in new[] { sync, asyncError, prepare } ) {
				Assert.Equal( 2, error.Index );
				Assert.Equal( unit, error.BytesUnknown );
				Assert.Equal( "Invalid UTF-8 input at byte offset 2.", error.Message );
			}
		}
	}

	[Theory]
	[MemberData( nameof( Compositions ) )]
	public async Task BrokenSequencesConsumeOneByteAndResumeAtTheNextValidScalar( string syntax, string language ) {
		var dialect = new Dialect( syntax, language );
		var dot = dialect.Compile( "(.)" );
		var replacement = dialect.Compile( "(\ufffd)" );
		// Stray continuation, overlong forms, surrogate, above U+10FFFF, illegal leads,
		// interrupted lead and a truncated four-byte sequence at the end of the subject.
		byte[] bad = [0x80, 0xc0, 0xaf, 0xc1, 0xbf, 0xe0, 0x80, 0xaf, 0xed, 0xa0, 0x80,
			0xf0, 0x80, 0x80, 0xaf, 0xf4, 0x90, 0x80, 0x80, 0xf5, 0x80, 0x80, 0x80, 0xff, 0xe2, 0x82];
		byte[] input = [.."😀é"u8, ..bad, .."é\ufffd\U000f00ff"u8, 0xf0, 0x9f, 0x98];
		var resumed = 6 + bad.Length;
		var real = resumed + 2;
		var tail = real + 7;
		var error = Assert.Throws<DecoderFallbackException>( () => dot.Match( input, Throw, new() { StartByteOffset = real } ) );
		Assert.Equal( 6, error.Index );
		Assert.Equal( new byte[] { 0x80 }, error.BytesUnknown );
		// Hand-specified widths. Never use the decoder under test to infer a valid boundary.
		var widths = new Dictionary<int, int> { [0] = 4, [4] = 2, [resumed] = 2, [real] = 3, [real + 3] = 4, [input.Length] = 0 };
		int[] replacements = [..Enumerable.Range( 6, bad.Length ), real, tail, tail + 1, tail + 2];
		foreach ( var offset in replacements ) { widths.TryAdd( offset, 1 ); }
		for ( var start = -1; start <= input.Length + 1; start++ ) {
			foreach ( var exact in new[] { false, true } ) {
				foreach ( var options in new[] { Preserve, Replace, Raw } ) {
					var valid = options == Raw ? start >= 0 && start <= input.Length : widths.ContainsKey( start );
					int[][]? Expected( int hit ) {
						if ( !valid ) { return null; }
						if ( hit < 0 || hit == input.Length ) { return []; }
						var end = hit + (options == Raw ? 1 : widths[hit]);
						return [[hit, end], [hit, end]];
					}
					int[] hits = options == Raw ? [] : options == Preserve ? [real] : replacements;
					var next = hits.FirstOrDefault( i => exact ? i == start : i >= start, -1 );
					await CheckBytes( dot, input, options, Expected( start ), start, exact );
					await CheckBytes( replacement, input, options, Expected( next ), start, exact );
				}
			}
		}
	}

	[Theory]
	[MemberData( nameof( Compositions ) )]
	public async Task OpaqueBytesStayOutsideCaseFamiliesAndCollatingElements( string syntax, string language ) {
		var dialect = new Dialect( syntax, language );
		byte[] collision = [0xff, .."\U000f00ff"u8];
		byte[] interrupted = [.."iL"u8, 0xb7, .."·IL·iL·"u8];
		foreach ( var fold in new[] { false, true } ) {
			var start = fold && language != "tr_TR" ? 5 : 9;
			foreach ( var limit in new[] { int.MaxValue, 10000 } ) {
				var literal = dialect.Compile( "\U000f00ff", fold, limit: limit );
				await CheckBytes( literal, collision, Preserve, [[1, 5]] );
				var sequence = dialect.Compile( "i([[.L·.]])", fold, limit: limit );
				await CheckBytes( sequence, interrupted, Preserve, [[start, start + 4], [start + 1, start + 4]] );
				await CheckBytes( sequence, interrupted, Replace, [[start, start + 4], [start + 1, start + 4]] );
				await CheckBytes( sequence, interrupted, Raw, [[0, 3], [1, 3]] );
			}
			await CheckBytes( dialect.Compile( "([\U000f00ff])", fold ), collision, Preserve, [[1, 5], [1, 5]] );
			var alpha = dialect.Compile( "([[:alpha:]])", fold );
			await CheckBytes( alpha, [0xff], Preserve, [] );
			await CheckBytes( alpha, [0xff], Raw, [[0, 1], [0, 1]] );
			var accent = dialect.Compile( "(À)", fold );
			await CheckBytes( accent, [0xe0], Preserve, [] );
			await CheckBytes( accent, [0xe0], Raw, fold ? [[0, 1], [0, 1]] : [] );
		}
		// A lone E9 is a letter only in raw mode. The following C3 A9 is a valid UTF-8 é.
		byte[] accents = [0xe9, 0xc3, 0xa9];
		foreach ( var pattern in new[] { "([[=e=]])", "([a-z])" } ) {
			var expression = dialect.Compile( pattern );
			await CheckBytes( expression, accents, Raw, [[0, 1], [0, 1]] );
			await CheckBytes( expression, accents, Preserve, [[1, 3], [1, 3]] );
			await CheckBytes( expression, accents, Replace, [[1, 3], [1, 3]] );
		}
		const string two = "\u0cc6\u0cc2";
		const string three = two + "\u0cd5";
		byte[] broken = [..Encoding.UTF8.GetBytes( two ), 0xff, ..Encoding.UTF8.GetBytes( "\u0cd5" + three )];
		foreach ( var options in new[] { Preserve, Replace } ) {
			await CheckBytes( dialect.Compile( $"([[.{two}.]])(.)" ), broken, options, [[0, 7], [0, 6], [6, 7]] );
			await CheckBytes( dialect.Compile( $"([[.{three}.]])" ), broken, options, [[10, 19], [10, 19]] );
		}
	}

	[Theory]
	[MemberData( nameof( NumericEscapes ) )]
	public async Task NumericEscapesRespectDecodedEqualityAndOriginalCaptureWidths( string syntax, string language ) {
		var dialect = new Dialect( syntax, language );
		var reference = syntax is not ("Awk" or "PosixMinimalExtended");
		foreach ( var fold in new[] { false, true } ) {
			foreach ( var suppress in new[] { false, true } ) {
				var expression = dialect.Compile( @"^(.)\1$", fold, suppress );
				await Pair( [0xff, 0xff], Preserve, 1, reference );
				await Pair( [0xff, 0xfe], Preserve, 1, false );
				await Pair( [0xff, (byte)'1'], Preserve, 1, !reference );
				await Pair( [0xff, .."\U000f00ff"u8], Preserve, 1, false );
				await Pair( [.."\U000f00ff"u8, 0xff], Preserve, 4, false );
				await Pair( [0xff, .."\ufffd"u8], Preserve, 1, false );
				await Pair( [0xff, 0xfe], Replace, 1, reference );
				await Pair( [0xff, .."\ufffd"u8], Replace, 1, reference );
				await Pair( [.."\ufffd"u8, 0xff], Replace, 3, reference );
				await Pair( [0xc0, 0xe0], Preserve, 1, false );
				await Pair( [0xc0, 0xe0], Raw, 1, reference && fold );

				Task Pair( byte[] input, RegularExpressionInputOptions options, int width, bool match ) =>
					CheckBytes( expression, input, options, !match ? [] : suppress ? [[0, input.Length]] : [[0, input.Length], [0, width]] );
			}
		}
	}

	[Theory]
	[MemberData( nameof( Compositions ) )]
	public async Task PreparedMatchesOwnTheBytesWhileOrdinaryMatchesRetainSourceSlices( string syntax, string language ) {
		var expression = new Dialect( syntax, language ).Compile( "a(.)" );
		foreach ( var options in new[] { Preserve, Replace, Raw } ) {
			byte[] source = [0x80, (byte)'!', (byte)'a', 0xff, 0xfe];
			var input = source.AsMemory( 1, 3 );
			var prepared = RegularExpressionPreparedByteInput.Prepare( input, options );
			var original = expression.Match( input, options );
			var first = expression.Match( prepared );
			int[][] expected = [[1, 3], [2, 3]];
			AssertSpans( expected, ByteSpans( original ) );
			AssertSpans( expected, ByteSpans( first ) );
			source[3] = (byte)'b';
			Assert.Equal( "ab"u8.ToArray(), original.Match!.Value.ToArray() );
			Assert.Equal( "b"u8.ToArray(), original.Match.Captures[0].Value.ToArray() );
			CheckSnapshot( first.Match! );
			OverwriteIfAccessible( first.Match!.Value );
			OverwriteIfAccessible( first.Match.Captures[0].Value );
			var second = await expression.MatchAsync( prepared );
			AssertSpans( expected, ByteSpans( second ) );
			CheckSnapshot( second.Match! );
		}

		static void CheckSnapshot( RegularExpressionByteMatch match ) {
			Assert.Equal( new byte[] { (byte)'a', 0xff }, match.Value.ToArray() );
			Assert.Equal( new byte[] { 0xff }, match.Captures[0].Value.ToArray() );
		}

		static void OverwriteIfAccessible( ReadOnlyMemory<byte> value ) {
			if ( MemoryMarshal.TryGetArray( value, out var segment ) ) { segment.AsSpan().Clear(); }
		}
	}

	[Theory]
	[MemberData( nameof( Compositions ) )]
	public async Task IsolatedSurrogatesMatchAsReplacementUnitsWithoutRewritingText( string syntax, string language ) {
		const string input = "😀\ud800é\udc00\0\ufffd\ud800";
		var dialect = new Dialect( syntax, language );
		var expression = dialect.Compile( "(\ufffd)" );
		var prepared = Assert.IsAssignableFrom<IPreparedCompiledRegularExpression>( expression );
		var subject = PreparedRegexInput.Prepare( input );
		int[] hits = [2, 4, 6, 7];
		for ( var start = -1; start <= input.Length + 1; start++ ) {
			foreach ( var exact in new[] { false, true } ) {
				var search = new RegularExpressionMatchOptions { StartIndex = start, RequireMatchAtStart = exact };
				var hit = hits.FirstOrDefault( i => exact ? i == start : i >= start, -1 );
				foreach ( var result in new[] { expression.Match( input, search ), await expression.MatchAsync( input, search ),
					prepared.MatchPrepared( subject, search ) } ) {
					if ( start < 0 || start == 1 || start > input.Length ) {
						Assert.False( result.IsSuccess );
						Assert.Null( result.Match );
						Assert.Equal( RegularExpressionDiagnosticCode.InvalidStartIndex, result.Diagnostic?.Code );
						continue;
					}
					AssertSpans( hit < 0 ? [] : [[hit, hit + 1], [hit, hit + 1]], TextSpans( result ) );
					if ( hit >= 0 ) {
						Assert.Equal( input.Substring( hit, 1 ), result.Match!.Value );
						Assert.Equal( result.Match.Value, result.Match.Captures[0].Value );
					}
				}
			}
		}
		foreach ( var unit in new[] { '\ud800', '\udc00', '\0' } ) {
			var pattern = "😀é" + unit;
			if ( syntax is "BRE" or "ERE" ) {
				var result = Compiler.CompileLanguageForQualification( pattern, new() { LocaleProfile = dialect.Profile }, syntax == "ERE" );
				Assert.False( result.IsSuccess );
				Assert.Equal( RegularExpressionDiagnosticCode.UnsupportedSyntax, result.Diagnostic?.Code );
				Assert.Equal( 3, result.Diagnostic!.PatternIndex );
			} else {
				var literal = dialect.Compile( pattern );
				AssertSpans( [[0, 4]], TextSpans( literal.Match( unit == '\0' ? "😀é\0" : "😀é\ufffd" ) ) );
			}
		}
	}

	[Theory]
	[MemberData( nameof( GnuCompositions ) )]
	public async Task GnuSeparatorsAndWordBoundariesUseTheOriginOfEachUnit( string syntax, string language ) {
		var profile = Profiles.Get( language + ".UTF-8" );
		var preset = GnuProfileCaptureCases.Profile( syntax );
		byte[] input = [(byte)'a', 0xff, (byte)'b'];
		foreach ( var (options, separator, boundary) in new[] {
			(Preserve, 0xf00ff, false), (Replace, 0xfffd, true), (Raw, 0xff, true)
		} ) {
			var policy = preset with {
				LineSeparator = new Rune( separator ), NewlineAnchors = true,
				DotMatchesNewline = false, NegatedBracketExcludesNewline = true
			};
			ICompiledRegularExpression Compile( string pattern ) => GnuLocaleCorpus.Compile( pattern, profile, policy, false )!;
			var real = Encoding.UTF8.GetBytes( $"a{policy.LineSeparator}b" );
			var before = Compile( "a$" );
			var after = Compile( "^b" );
			await CheckBytes( before, input, options, boundary ? [[0, 1]] : [] );
			await CheckBytes( after, input, options, boundary ? [[2, 3]] : [] );
			await CheckBytes( before, real, Preserve, [[0, 1]] );
			await CheckBytes( after, real, Preserve, [[real.Length - 1, real.Length]] );
			foreach ( var pattern in new[] { "a(.)b", "a([^x])b" } ) {
				var expression = Compile( pattern );
				await CheckBytes( expression, input, options, boundary ? [] : [[0, 3], [1, 2]] );
				await CheckBytes( expression, real, Preserve, [] );
			}
			var words = syntax is not ("Awk" or "PosixAwk");
			await CheckBytes( Compile( @"a\b(\W)\bb" ), input, options, words && options != Raw ? [[0, 3], [1, 2]] : [] );
			await CheckBytes( Compile( @"a\B(\w)\Bb" ), input, options, words && options == Raw ? [[0, 3], [1, 2]] : [] );
		}
	}
}
