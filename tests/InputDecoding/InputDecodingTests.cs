using System.Text;
using Icod.CommandFramework.RegularExpressions;
using Icod.CommandFramework.Text;
using Icod.Expressions.Bre;
using Icod.Expressions.Ere;
using Icod.Expressions.Gnu;
using Icod.Expressions.Posix;
using Xunit;
using static Icod.Expressions.Tests.Conformance.PosixMatchAssertions;

namespace Icod.Expressions.Tests.InputDecoding;

public sealed class InputDecodingTests {
	public static IEnumerable<object[]> Profiles() => new[] {
		"BRE", "ERE", "GNU Basic", "GNU Extended", "GNU Emacs"
	}.Select( profile => new object[] { profile } );

	public static IEnumerable<object[]> AllocationCases() {
		foreach ( var profile in Profiles() ) {
			foreach ( var captured in new[] { false, true } ) {
				foreach ( var kind in new[] { "string", "bytes", "utf8" } ) {
					yield return [profile[0], captured, kind];
				}
			}
		}
	}

	[Theory]
	[MemberData( nameof( AllocationCases ) )]
	public void PrefixRetryAllocationsGrowWithInputLength( string profile, bool captured, string kind ) {
		var pattern = captured ? CapturePattern( profile, "b" ) : "a[bc]";
		var expression = Compile( profile, pattern );
		long Measure( int length ) {
			var input = new string( 'a', length );
			var bytes = Encoding.ASCII.GetBytes( input );
			var options = new RegularExpressionInputOptions {
				DecodingMode = kind == "bytes" ? TextDecodingMode.Bytes : TextDecodingMode.Utf8
			};
			bool Search() {
				if ( kind == "string" ) {
					var result = expression.Match( input );
					if ( !result.IsSuccess ) { throw new InvalidOperationException( result.Diagnostic?.Message ); }
					return result.IsMatch;
				}
				var byteResult = expression.Match( bytes, options );
				if ( !byteResult.IsSuccess ) { throw new InvalidOperationException( byteResult.Diagnostic?.Message ); }
				return byteResult.IsMatch;
			}
			Assert.False( Search() );
			Assert.False( Search() );
			var minimum = Int64.MaxValue;
			for ( var repeat = 0; repeat < 3; repeat++ ) {
				var before = GC.GetAllocatedBytesForCurrentThread();
				var matched = Search();
				var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
				Assert.False( matched );
				minimum = Math.Min( minimum, allocated );
			}
			return minimum;
		}
		var small = Measure( 512 );
		var large = Measure( 1_024 );
		Assert.True( large <= small * 2.75 + 131_072,
			$"Doubling the input allocated {large} bytes after {small} bytes for {profile}, {pattern}, {kind}." );
	}

	[Theory]
	[MemberData( nameof( Profiles ) )]
	public async Task RetriesPreserveEarliestLongestCapturesAndCoordinates( string profile ) {
		var expression = Compile( profile, CapturePattern( profile, "b[b]*" ), ignoreCase: true );
		const string input = "😀aAaAabbbabb";
		var textOptions = new RegularExpressionMatchOptions { StartIndex = 2 };
		await AssertTextSurfaces( expression, input, textOptions, [[6, 10], [7, 10]] );
		var match = expression.Match( input, textOptions ).Match!;
		Assert.Equal( "abbb", match.Value );
		Assert.Equal( "bbb", Assert.Single( match.Captures ).Value );
		Assert.False( expression.Match( input, textOptions with { RequireMatchAtStart = true } ).IsMatch );
		Assert.Equal( "abbb", expression.Match( input,
			textOptions with { StartIndex = 6, RequireMatchAtStart = true } ).Match!.Value );
		foreach ( var mode in new[] { TextDecodingMode.Bytes, TextDecodingMode.Utf8 } ) {
			var options = new RegularExpressionInputOptions { DecodingMode = mode };
			var bytes = Encoding.UTF8.GetBytes( input );
			var byteOptions = new RegularExpressionByteMatchOptions { StartByteOffset = 4 };
			await AssertByteSurfaces( expression, bytes, options, byteOptions, [[8, 12], [9, 12]] );
			Assert.False( expression.Match( bytes, options, byteOptions with { RequireMatchAtStart = true } ).IsMatch );
			Assert.Equal( 8, expression.Match( bytes, options,
				byteOptions with { StartByteOffset = 8, RequireMatchAtStart = true } ).Match!.ByteIndex );
		}
	}

	[Theory]
	[MemberData( nameof( Profiles ) )]
	public async Task BoundaryFlagsSurviveEveryRetry( string profile ) {
		const string input = "aaab\nab";
		foreach ( var newline in new[] { false, true } ) {
			var expression = Compile( profile, String.Concat( CapturePattern( profile, "b" ), "$" ), newLineSensitive: newline );
			for ( var mask = 0; mask < 4; mask++ ) {
				var options = new RegularExpressionMatchOptions {
					NotBeginningOfLine = ( mask & 1 ) != 0, NotEndOfLine = ( mask & 2 ) != 0
				};
				int[][] expected = newline ? [[2, 4], [3, 4]] : options.NotEndOfLine ? [] : [[5, 7], [6, 7]];
				await AssertTextSurfaces( expression, input, options, expected );
				await AssertByteSurfaces( expression, Encoding.ASCII.GetBytes( input ), new(), new() {
					NotBeginningOfLine = options.NotBeginningOfLine, NotEndOfLine = options.NotEndOfLine
				}, expected );
			}
		}
	}

	[Theory]
	[MemberData( nameof( Profiles ) )]
	public async Task MalformedBytePoliciesKeepSourceValuesAndFailureOrder( string profile ) {
		var expression = Compile( profile, CapturePattern( profile, "é" ) );
		byte[] bytes = [0xff, ..Encoding.UTF8.GetBytes( "aaaéb" )];
		foreach ( var policy in new[] { InvalidEncodingPolicy.PreserveBytes, InvalidEncodingPolicy.Replace } ) {
			var options = new RegularExpressionInputOptions { InvalidEncodingPolicy = policy };
			await AssertByteSurfaces( expression, bytes, options, new(), [[3, 6], [4, 6]] );
			Assert.Equal( Encoding.UTF8.GetBytes( "aé" ), expression.Match( bytes, options ).Match!.Value.ToArray() );
		}
		var throwing = new RegularExpressionInputOptions { InvalidEncodingPolicy = InvalidEncodingPolicy.Throw };
		Assert.Throws<DecoderFallbackException>( () => expression.Match( bytes, throwing,
			new() { StartByteOffset = -1 } ) );

		// The slice starts with a complete match. Its final byte must still be validated.
		byte[] source = [0x80, (byte)'a', 0xc3, 0xa9, 0xff, 0xfe];
		await AssertInvalidByte( source.AsMemory( 1, 4 ), 3, 0xff );
		await AssertInvalidByte( bytes, 0, 0xff );
		// The continuation byte beyond this slice cannot complete the truncated scalar.
		await AssertInvalidByte( source.AsMemory( 1, 2 ), 1, 0xc3 );
		byte[] badContinuation = [0xf0, 0x9f, 0x98, 0x80, 0xe2, 0x82, (byte)'x', 0xff];
		await AssertInvalidByte( badContinuation, 4, 0xe2 );

		async Task AssertInvalidByte( ReadOnlyMemory<byte> input, int offset, byte invalidByte ) {
			void Check( DecoderFallbackException error ) {
				Assert.Equal( offset, error.Index );
				Assert.Equal( new byte[] { invalidByte }, error.BytesUnknown );
				Assert.Equal( FormattableString.Invariant( $"Invalid UTF-8 input at byte offset {offset}." ), error.Message );
			}

			Check( Assert.Throws<DecoderFallbackException>( () => expression.Match( input, throwing ) ) );
			Check( await Assert.ThrowsAsync<DecoderFallbackException>( async () => {
				_ = await expression.MatchAsync( input, throwing );
			} ) );
			Check( Assert.Throws<DecoderFallbackException>( () => RegularExpressionPreparedByteInput.Prepare( input, throwing ) ) );
		}
	}

	private static GnuRegexOptions SeparatorOptions( Rune separator ) => GnuRegexProfiles.PosixExtended with {
		LineSeparator = separator, NewlineAnchors = true, DotMatchesNewline = false, NegatedBracketExcludesNewline = true
	};

	[Theory]
	[InlineData( "." )]
	[InlineData( "[^a]" )]
	public async Task PreservedBytesRemainMatchableWhenTheirMarkerEqualsTheSeparator( string pattern ) {
		var preserve = new RegularExpressionInputOptions { InvalidEncodingPolicy = InvalidEncodingPolicy.PreserveBytes };
		for ( var value = 0x80; value <= 0xff; value++ ) {
			var separator = new Rune( 0xf0000 + value );
			var expression = GnuRegularExpressionProvider.Default.Compile( pattern, SeparatorOptions( separator ) ).Expression!;
			await AssertByteSurfaces( expression, [(byte)value], preserve, new(), [[0, 1]] );
			await AssertByteSurfaces( expression, Encoding.UTF8.GetBytes( separator.ToString() ), preserve, new(), [] );
		}
	}

	[Theory]
	[InlineData( "^b", 5 )]
	[InlineData( "a$", 0 )]
	public async Task OnlyTheEncodedSeparatorCreatesInternalLineBoundaries( string pattern, int start ) {
		var flags = new RegularExpressionByteMatchOptions { NotBeginningOfLine = true, NotEndOfLine = true };
		for ( var value = 0x80; value <= 0xff; value++ ) {
			var separator = new Rune( 0xf0000 + value );
			var expression = GnuRegularExpressionProvider.Default.Compile( pattern, SeparatorOptions( separator ) ).Expression!;
			await AssertByteSurfaces( expression, [(byte)'a', (byte)value, (byte)'b'], new(), flags, [] );
			byte[] encoded = [(byte)'a', ..Encoding.UTF8.GetBytes( separator.ToString() ), (byte)'b'];
			await AssertByteSurfaces( expression, encoded, new(), flags, [[start, start + 1]] );
		}
	}

	[Theory]
	[InlineData( "GNU Basic" )]
	[InlineData( "GNU Extended" )]
	[InlineData( "GNU Emacs" )]
	public async Task InheritedLineSensitivityDistinguishesBytesFromScalars( string profile ) {
		IRegularExpressionProvider provider = profile switch {
			"GNU Basic" => GnuBasicRegularExpressionProvider.Default,
			"GNU Extended" => GnuExtendedRegularExpressionProvider.Default,
			"GNU Emacs" => GnuEmacsRegularExpressionProvider.Default,
			_ => throw new ArgumentOutOfRangeException( nameof( profile ) )
		};
		var options = new RegularExpressionOptions { LineSeparator = new Rune( 0xf00ff ), NewLineSensitive = true };
		byte[] mixed = [(byte)'a', 0xff, (byte)'b', (byte)'a', .."\U000F00FF"u8, (byte)'b'];
		foreach ( var pattern in new[] { "a.b", "a[^x]b" } ) {
			await AssertByteSurfaces( provider.Compile( pattern, options ).Expression!, mixed, new(), new(), [[0, 3]] );
		}
		await AssertByteSurfaces( provider.Compile( "a$", options ).Expression!, mixed, new(), new(), [[3, 4]] );
		await AssertByteSurfaces( provider.Compile( "^b", options ).Expression!, mixed, new(), new(), [[8, 9]] );
	}

	[Fact]
	public async Task CapturesKeepOriginalBytesBesideAnIdenticalSeparatorScalar() {
		var options = SeparatorOptions( new Rune( 0xf00ff ) ) with { MaximumMatchStates = 128 };
		var provider = GnuRegularExpressionProvider.Default;
		var expression = provider.Compile( "a(.)$", options ).Expression!;
		byte[] input = [(byte)'x', (byte)'a', 0xff, .."\U000F00FF"u8];
		await AssertByteSurfaces( expression, input, new(), new() { StartByteOffset = 1 }, [[1, 3], [2, 3]] );
		Assert.Equal( new byte[] { 0xff }, Assert.Single( expression.Match( input ).Match!.Captures ).Value.ToArray() );
		var literal = provider.Compile( options.LineSeparator.ToString(), options ).Expression!;
		await AssertByteSurfaces( literal, input, new(), new(), [[3, 7]] );
		await AssertTextSurfaces( expression, "xa\U000F00FF", new(), [] );
	}

	[Fact]
	public async Task RawAndReplacementUnitsCanStillBeSeparators() {
		var provider = GnuRegularExpressionProvider.Default;
		var raw = provider.Compile( "^b", SeparatorOptions( new Rune( 0xff ) ) ).Expression!;
		var replaced = provider.Compile( "^b", SeparatorOptions( Rune.ReplacementChar ) ).Expression!;
		byte[] bytes = [0xff, (byte)'b'];
		await AssertByteSurfaces( raw, bytes, new() { DecodingMode = TextDecodingMode.Bytes }, new(), [[1, 2]] );
		await AssertByteSurfaces( replaced, bytes, new() { InvalidEncodingPolicy = InvalidEncodingPolicy.Replace }, new(), [[1, 2]] );
		await AssertByteSurfaces( raw, bytes, new(), new(), [] );
		await AssertByteSurfaces( replaced, bytes, new(), new(), [] );
	}

	[Theory]
	[InlineData( "GNU Basic" )]
	[InlineData( "GNU Extended" )]
	[InlineData( "GNU Emacs" )]
	public void CancellationDuringRetriesDoesNotPersistBetweenCalls( string profile ) {
		foreach ( var kind in new[] { "string", "prepared string", "bytes", "utf8" } ) {
			using var cancellation = new CancellationTokenSource();
			var classes = new CancellingClasses( cancellation );
			var expression = Compile( profile, CapturePattern( profile, "b" ), classes: classes );
			var input = String.Concat( new string( 'a', 64 ), "b" );
			var bytes = Encoding.ASCII.GetBytes( input );
			var options = new RegularExpressionInputOptions {
				DecodingMode = kind == "bytes" ? TextDecodingMode.Bytes : TextDecodingMode.Utf8
			};
			classes.RemainingComparisons = 20;
			if ( kind == "string" ) {
				Assert.ThrowsAny<OperationCanceledException>( () => expression.Match( input, cancellationToken: cancellation.Token ) );
			} else if ( kind == "prepared string" ) {
				var prepared = RegularExpressionPreparedStringInput.Prepare( input );
				Assert.ThrowsAny<OperationCanceledException>( () => expression.Match( prepared, cancellationToken: cancellation.Token ) );
				Assert.Equal( 63, expression.Match( prepared ).Match!.Index );
			} else {
				Assert.ThrowsAny<OperationCanceledException>( () => expression.Match( bytes, options, cancellationToken: cancellation.Token ) );
			}
			classes.RemainingComparisons = Int32.MaxValue;
			Assert.Equal( 63, expression.Match( input ).Match!.Index );
			Assert.Equal( 63, expression.Match( bytes, options ).Match!.ByteIndex );
		}
	}

	[Theory]
	[MemberData( nameof( Profiles ) )]
	public async Task ConcurrentSearchesKeepIndependentDecodedSubjects( string profile ) {
		var expression = Compile( profile, CapturePattern( profile, "b" ) );
		await Task.WhenAll( Enumerable.Range( 1, 32 ).Select( length => Task.Run( async () => {
			var input = String.Concat( new string( 'a', length ), "b" );
			Assert.Equal( length - 1, ( await expression.MatchAsync( input ) ).Match!.Index );
			Assert.Equal( length - 1, ( await expression.MatchAsync( Encoding.ASCII.GetBytes( input ) ) ).Match!.ByteIndex );
		} ) ) );
	}

	[Theory]
	[MemberData( nameof( Profiles ) )]
	public async Task InvalidStartsAndMalformedUtf16KeepTheirDiagnostics( string profile ) {
		var expression = Compile( profile, CapturePattern( profile, "\ufffd" ) );
		const string input = "😀aaaa\ud800";
		await AssertTextSurfaces( expression, input, new(), [[5, 7], [6, 7]] );
		Assert.Equal( "\ud800", expression.Match( input ).Match!.Captures[0].Value );
		Assert.Equal( RegularExpressionDiagnosticCode.InvalidStartIndex,
			expression.Match( input, new() { StartIndex = 1 } ).Diagnostic!.Code );
		Assert.Equal( RegularExpressionDiagnosticCode.InvalidStartByteOffset,
			expression.Match( Encoding.UTF8.GetBytes( "😀aaa" ), matchOptions: new() { StartByteOffset = 1 } ).Diagnostic!.Code );
		using var cancellation = new CancellationTokenSource();
		cancellation.Cancel();
		Assert.ThrowsAny<OperationCanceledException>( () => expression.Match( input,
			new() { StartIndex = -1 }, cancellation.Token ) );
		Assert.ThrowsAny<OperationCanceledException>( () => expression.Match( new byte[] { 0xff },
			new() { InvalidEncodingPolicy = InvalidEncodingPolicy.Throw }, cancellationToken: cancellation.Token ) );
		Assert.Throws<ArgumentOutOfRangeException>( () => expression.Match( new byte[] { 0xff },
			new() { DecodingMode = (TextDecodingMode)999 }, cancellationToken: cancellation.Token ) );
		Assert.Throws<ArgumentOutOfRangeException>( () => expression.Match( new byte[] { 0xff },
			new() { InvalidEncodingPolicy = (InvalidEncodingPolicy)999 } ) );
	}

	[Theory]
	[MemberData( nameof( Profiles ) )]
	public async Task FiniteBudgetsKeepTheirSearchAccounting( string profile ) {
		const string input = "aaaaaaaaab";
		foreach ( var limit in new[] { 2, 10_000 } ) {
			var expression = Compile( profile, "a[bc]", maximumMatchStates: limit );
			var text = expression.Match( input );
			var bytes = expression.Match( RegularExpressionPreparedByteInput.Prepare( Encoding.ASCII.GetBytes( input ) ) );
			if ( limit == 2 ) {
				Assert.False( text.IsSuccess );
				Assert.Null( text.Match );
				Assert.Equal( RegularExpressionDiagnosticCode.MatchResourceLimitExceeded, text.Diagnostic!.Code );
				Assert.False( bytes.IsSuccess );
				Assert.Equal( text.Diagnostic.Code, bytes.Diagnostic!.Code );
			} else {
				await AssertTextSurfaces( expression, input, new(), [[8, 10]] );
				await AssertByteSurfaces( expression, Encoding.ASCII.GetBytes( input ), new(), new(), [[8, 10]] );
			}
		}
	}

	[Theory]
	[MemberData( nameof( Profiles ) )]
	public void OrdinaryByteMatchesKeepAuthoritativeSourceSlices( string profile ) {
		var expression = Compile( profile, CapturePattern( profile, "b" ) );
		foreach ( var mode in new[] { TextDecodingMode.Bytes, TextDecodingMode.Utf8 } ) {
			var source = Encoding.ASCII.GetBytes( "xxaaabyy" );
			var input = source.AsMemory( 2, 4 );
			var options = new RegularExpressionInputOptions { DecodingMode = mode };
			var prepared = RegularExpressionPreparedByteInput.Prepare( input, options );
			var ordinary = expression.Match( input, options ).Match!;
			var owned = expression.Match( prepared ).Match!;
			Assert.Equal( 2, ordinary.ByteIndex );
			Assert.Equal( 3, Assert.Single( ordinary.Captures ).ByteIndex );
			source[5] = (byte)'c';
			Assert.Equal( Encoding.ASCII.GetBytes( "ac" ), ordinary.Value.ToArray() );
			Assert.Equal( new byte[] { (byte)'c' }, ordinary.Captures[0].Value.ToArray() );
			Assert.Equal( Encoding.ASCII.GetBytes( "ab" ), owned.Value.ToArray() );
			Assert.Equal( Encoding.ASCII.GetBytes( "ab" ), expression.Match( prepared ).Match!.Value.ToArray() );
		}
	}

	private static async Task AssertTextSurfaces(
		ICompiledRegularExpression expression, string input, RegularExpressionMatchOptions options, int[][] expected
	) {
		AssertSpans( expected, TextSpans( expression.Match( input, options ) ) );
		AssertSpans( expected, TextSpans( await expression.MatchAsync( input, options ) ) );
		var prepared = RegularExpressionPreparedStringInput.Prepare( input );
		AssertSpans( expected, TextSpans( expression.Match( prepared, options ) ) );
		AssertSpans( expected, TextSpans( await expression.MatchAsync( prepared, options ) ) );
	}

	private static async Task AssertByteSurfaces(
		ICompiledRegularExpression expression, byte[] input, RegularExpressionInputOptions inputOptions,
		RegularExpressionByteMatchOptions options, int[][] expected
	) {
		AssertSpans( expected, ByteSpans( expression.Match( input, inputOptions, options ) ) );
		AssertSpans( expected, ByteSpans( await expression.MatchAsync( input, inputOptions, options ) ) );
		var prepared = RegularExpressionPreparedByteInput.Prepare( input, inputOptions );
		AssertSpans( expected, ByteSpans( expression.Match( prepared, options ) ) );
		AssertSpans( expected, ByteSpans( await expression.MatchAsync( prepared, options ) ) );
	}

	private sealed class CancellingClasses( CancellationTokenSource cancellation ) : IRegularExpressionCharacterClassProvider {
		private static readonly IRegularExpressionCharacterClassProvider Inner = PosixCLocaleRegularExpressionCharacterClassProvider.Instance;
		public int RemainingComparisons { get; set; } = Int32.MaxValue;
		public bool IsSupportedClass( string className ) => Inner.IsSupportedClass( className );
		public bool IsCharacterClass( Rune value, string className, bool ignoreCase ) => Inner.IsCharacterClass( value, className, ignoreCase );
		public bool IsWordCharacter( Rune value ) => Inner.IsWordCharacter( value );
		public int Compare( Rune left, Rune right, bool ignoreCase ) => Inner.Compare( left, right, ignoreCase );
		public bool AreCollatingElementsEquivalent( Rune left, Rune right, bool ignoreCase ) => Inner.AreCollatingElementsEquivalent( left, right, ignoreCase );
		public bool AreCharactersEqual( Rune left, Rune right, bool ignoreCase ) {
			if ( --RemainingComparisons == 0 ) { cancellation.Cancel(); }
			return Inner.AreCharactersEqual( left, right, ignoreCase );
		}
	}

	private static string CapturePattern( string profile, string body ) =>
		profile is "ERE" or "GNU Extended" ? String.Concat( "a(", body, ")" ) : String.Concat( @"a\(", body, @"\)" );

	private static ICompiledRegularExpression Compile(
		string profile, string pattern, bool ignoreCase = false, bool newLineSensitive = false,
		int maximumMatchStates = Int32.MaxValue, IRegularExpressionCharacterClassProvider? classes = null
	) {
		RegularExpressionCompileResult result;
		if ( profile is "BRE" or "ERE" ) {
			IPosixRegularExpressionProvider provider = profile == "BRE"
				? PosixBreRegularExpressionProvider.Default : PosixEreRegularExpressionProvider.Default;
			result = provider.Compile( pattern, new() {
				IgnoreCase = ignoreCase, NewLineSensitive = newLineSensitive, MaximumMatchStates = maximumMatchStates
			} );
		} else {
			classes ??= PosixCLocaleRegularExpressionCharacterClassProvider.Instance;
			IRegularExpressionProvider provider = profile switch {
				"GNU Basic" => new GnuBasicRegularExpressionProvider( classes ),
				"GNU Extended" => new GnuExtendedRegularExpressionProvider( classes ),
				"GNU Emacs" => new GnuEmacsRegularExpressionProvider( classes ),
				_ => throw new ArgumentOutOfRangeException( nameof( profile ) )
			};
			result = provider.Compile( pattern, new() {
				IgnoreCase = ignoreCase, NewLineSensitive = newLineSensitive, MaximumMatchStates = maximumMatchStates
			} );
		}
		Assert.True( result.IsSuccess, result.Diagnostic?.Message );
		return result.Expression!;
	}
}
