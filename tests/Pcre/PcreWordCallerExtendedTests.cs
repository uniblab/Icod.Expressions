using System.Globalization;
using System.Text;
using Icod.Expressions.PackageSmoke;
using Icod.Expressions.Pcre;
using Xunit;

namespace Icod.Expressions.Tests.Pcre;

public sealed class PcreWordCallerExtendedTests {
	[Theory]
	[InlineData( "(?<x>a) # comment\n b", "ab", 1 )]
	[InlineData( "(?<x>[ a \t])", " a", 2 )]
	[InlineData( "(?<x> a #c\n b )", "ab", 3 )]
	[InlineData( "(?-x: a )", " a ", 3 )]
	public void CallerLexicalDefaultsAgreeWithNative( string source, string subject, int flags ) =>
		CompareNative( source, subject, Options( flags ) );

	[Theory]
	[InlineData( 1 )]
	[InlineData( 2 )]
	[InlineData( 3 )]
	public void LiteralEntryRejectsNativeLexicalFlags( int flags ) {
		foreach ( var utf in new[] { false, true } ) {
			var options = Options( flags ) with { Utf16 = utf };
			var native = PcreNative16Oracle.ExecuteLiteral( Words( "a" ), [], utf, 0, extended: options.Extended, extendedMore: options.ExtendedMore );
			Assert.Equal( "E", native.Kind ); Assert.Equal( 192, native.ErrorCode ); Assert.Equal( 0u, native.ErrorOffset );
			Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidSyntax, 0 ),
				PcreWordLiteralCompiler.CompileLiteral( "a".AsMemory(), options ).Diagnostic );
		}
	}

	public static IEnumerable<object[]> WhiteSpaceCases() {
		foreach ( var utf in new[] { false, true } ) {
			var units = new[] { "\t", "\n", "\v", "\f", "\r", " ", "\u0085", "\u200e", "\u200f", "\u2028", "\u2029", "\0", "\u00a0", "\u1680", "\u2000", "\u3000", "😀" };
			if ( !utf ) { units = [.. units, "\ud800", "\udfff"]; }
			foreach ( var unit in units ) {
				foreach ( var ucp in new[] { false, true } ) {
					foreach ( var flags in Enumerable.Range( 0, 4 ) ) { yield return new object[] { Hex( unit ), utf, ucp, flags }; }
				}
			}
		}
	}

	[Theory]
	[MemberData( nameof( WhiteSpaceCases ) )]
	public void PatternWhiteSpaceUsesOriginalWordScalars( string unitHex, bool utf, bool ucp, int flags ) {
		var unit = String.Concat( Enumerable.Range( 0, unitHex.Length / 4 ).Select( offset =>
			(char)UInt16.Parse( unitHex.AsSpan( offset * 4, 4 ), NumberStyles.HexNumber, CultureInfo.InvariantCulture ) ) );
		CompareNative( String.Concat( "(?<x>a)", unit, "(?<y>b)" ), String.Concat( "ab|a", unit, "b" ), Options( flags ) with { Utf16 = utf, Ucp = ucp } );
	}

	public static IEnumerable<object[]> CommentCases() {
		foreach ( var newline in new[] { "(*LF)", "(*CR)", "(*NUL)", "(*CRLF)", "(*ANYCRLF)", "(*ANY)" } ) {
			foreach ( var terminator in new[] { "\n", "\r", "\r\n", "\0", "\u0085", "\u2028", "\u2029", "\v", "\f", "😀", "x" } ) {
				foreach ( var utf in new[] { false, true } ) {
					foreach ( var flags in Enumerable.Range( 0, 4 ) ) {
						yield return new object[] { String.Concat( newline, "(?<x>a)# c", terminator, "(?<y>b)" ), String.Concat( "ab|a# c", terminator, "b" ), utf, flags };
					}
				}
			}
		}
	}

	[Theory]
	[MemberData( nameof( CommentCases ) )]
	public void CommentTerminatorsFollowTheSelectedNewlineConvention( string source, string subject, bool utf, int flags ) =>
		CompareNative( source, subject, Options( flags ) with { Utf16 = utf } );

	public static IEnumerable<object[]> FlowCases() {
		var bodies = new (string Source, string Subject)[] {
			("(?<x> a b )", "ab"), ("(?<x> [ a \t] + )", " a"),
			("(?x:(?<x> a b ))", "ab"), ("(?xx:(?<x>[ a \t]+))", " a"),
			("(?-x:(?<x> a b ))", " a b "), ("(?x:(?<x>[ a \t]+))", " a"),
			("(?xx:(?-x:(?<x>[ a \t]+)))", " a"), ("(?^)(?<x> a b )", " a b "),
			("(?x)(?<x>a) #c\n (?<y>b)", "ab"), ("(?-x)(?<x> a b )", " a b "), ("(?xx)(?<x>[ a \t]+)", " a"),
			(@"\Q a # b \E(?<x>c)", " a # b c"), (@"(?<x>[ \Q # \E ])", " # "), (@"(?<x>a\ \#\tb)", "a #\tb"),
			("(?<x>a {1, 2})", "aaa a"), ("(?<x> [ a - z ] + )", " b "),
			(@"(?<x>(?[[ a - z ] - [ a e i o u ]]))", " ab"), (@"(?<x>(?[[ \p{L} ] | [ \p{Emoji} ]]))", "😀a"),
			("(?= (?<x>a+) ) (?<y>a+)", "aaa"), ("(?<= (?<x>a) ) (?<y>b+)", "abbb"),
			(@"(?<x>a) \k<x>", "aa"), ("(?(DEFINE)(?<x> a + )) (?&x)", "aaa"),
			("(?<x>a+) (*PRUNE) a", "aaa"), ("(?<x>a+) (*ACCEPT:N)", "aaa"),
			("(?U)(?<x>a+) (*PRUNE) a", "aaa"), ("(?U)(?<x>a+) a? (*ACCEPT:N)", "aaa"),
			("(*UTF16)(?<x> . + )", "😀a"), (@"(*NO_AUTO_POSSESS)(?=(?<x> . \K)) . ?", "😀")
		};
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var flags in Enumerable.Range( 0, 4 ) ) {
				foreach ( var prefix in new[] { "", "(*NO_JIT)", "(*NO_START_OPT)", "(*NO_DOTSTAR_ANCHOR)" } ) {
					foreach ( var body in bodies ) { yield return new object[] { String.Concat( prefix, body.Source ), body.Subject, utf, flags,
						utf || body.Source.Contains( "(*UTF16)", StringComparison.Ordinal ), prefix == "(*NO_JIT)" }; }
				}
			}
		}
	}

	[Theory]
	[MemberData( nameof( FlowCases ) )]
	public void LexicalDefaultsPreserveNativeScopesAndCaptureTransactions( string source, string subject, bool utf, int flags, bool strict, bool noJit ) =>
		CompareNative( source, subject, Options( flags ) with { Utf16 = utf, AllowLookaroundBackslashK = true }, strict, noJit );

	public static IEnumerable<object[]> ClassAlgebraCases() {
		foreach ( var source in new[] { "(?<x>[ a ])", "(?<x>[ [ a ] || [ b ] ])", "(?-x:(?<x>[ a ]))", "(?xx:(?<x>[ [a-z] -- [aeiou] ]))" } ) {
			foreach ( var utf in new[] { false, true } ) {
				foreach ( var flags in Enumerable.Range( 0, 4 ) ) {
					foreach ( var prefix in new[] { "", "(*NO_JIT)" } ) { yield return new object[] { String.Concat( prefix, source ), utf, flags, prefix.Length > 0 }; }
				}
			}
		}
	}

	[Theory]
	[MemberData( nameof( ClassAlgebraCases ) )]
	public void ExtendedClassOptInRetainsIndependentLexicalRules( string source, bool utf, int flags, bool noJit ) =>
		CompareNative( source, " ab", Options( flags ) with { Utf16 = utf, AltExtendedClass = true }, noJit: noJit );

	public static IEnumerable<object[]> CombinedCases() {
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var flags in Enumerable.Range( 0, 64 ) ) {
				foreach ( var noJit in new[] { false, true } ) { yield return new object[] { utf, flags, noJit }; }
			}
		}
	}

	[Theory]
	[MemberData( nameof( CombinedCases ) )]
	public void AllSixCallerFlagsComposeWithoutChangingTheirRoles( bool utf, int flags, bool noJit ) =>
		CompareNative( String.Concat( noJit ? "(*NO_JIT)" : "", "(?<x> ^ [ a \t] $ ) | ( . + ? )" ), " \na\n😀", Options( flags ) with {
			Utf16 = utf, DotAll = ( flags & 4 ) != 0, Multiline = ( flags & 8 ) != 0, NoAutoCapture = ( flags & 16 ) != 0, Ungreedy = ( flags & 32 ) != 0
		}, noJit: noJit );

	[Fact]
	public void NativeBatchesReceiveDirectFlagsAndRetainExistingProtocols() {
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var flags in Enumerable.Range( 0, 4 ) ) {
				foreach ( var allEarlier in new[] { false, true } ) {
					foreach ( var algebra in new[] { false, true } ) {
						foreach ( var defaults in new[] { 0, 1, 2, 63 } ) {
							const string source = "((?<x>[ a \t]+))"; const string subject = " a\n";
							var options = Options( flags );
							var batch = PcreNative16Oracle.ExecuteSequenceStartPolicies( Words( source ), Words( subject ), utf, defaults,
								dotAll: allEarlier, multiline: allEarlier, noAutoCapture: allEarlier, ungreedy: allEarlier,
								extended: options.Extended, extendedMore: options.ExtendedMore, altExtendedClass: algebra );
							for ( var start = 0; start <= subject.Length; start++ ) {
								var existing = PcreNative16Oracle.ExecuteSequencePolicies( Words( source ), Words( subject ), utf, (uint)start, defaults,
									altExtendedClass: algebra, dotAll: allEarlier, multiline: allEarlier, noAutoCapture: allEarlier, ungreedy: allEarlier,
									extended: options.Extended, extendedMore: options.ExtendedMore );
								for ( var mask = 0; mask < 64; mask++ ) {
									var expected = existing[mask]; var actual = batch[start * 64 + mask];
									Assert.Equal( (expected.Kind, expected.ErrorCode, expected.ErrorOffset, expected.Captures, expected.Mark, expected.Names, expected.Options),
										(actual.Kind, actual.ErrorCode, actual.ErrorOffset, actual.Captures, actual.Mark, actual.Names, actual.Options) );
									Assert.Equal( options.Extended, ( actual.Options & 0x80 ) != 0 );
									Assert.Equal( options.ExtendedMore, ( actual.Options & 0x01000000 ) != 0 );
									Assert.Equal( algebra, ( actual.Options & 0x08000000 ) != 0 );
									foreach ( var bit in new[] { 0x20u, 0x400u, 0x2000u, 0x40000u } ) { Assert.Equal( allEarlier, ( actual.Options & bit ) != 0 ); }
								}
							}
						}
					}
				}
			}
		}
	}

	[Theory]
	[InlineData( 1 )]
	[InlineData( 2 )]
	[InlineData( 3 )]
	public void WholeSourceValidationPrecedesIgnoredLexicalText( int flags ) {
		var options = Options( flags ); const string header = "(*UTF16)(?<x>a)";
		foreach ( var suffix in new[] { "#\ud800", "# c\udfff\n(", "(?#\ud800)", "\\Q\udfff\\E", "[\ud800]", "(?:\ud800){0}", "(?(DEFINE)(?<y>\udfff))", "(*ACCEPT)\ud800" } ) {
			var source = String.Concat( header, suffix ); var offset = source.IndexOfAny( ['\ud800', '\udfff'] );
			var native = PcreNative16Oracle.ExecuteSequence( Words( source ), [], false, 0, extended: options.Extended, extendedMore: options.ExtendedMore );
			Assert.Equal( "E", native.Kind ); Assert.Equal( (uint)offset, native.ErrorOffset );
			Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidUtf16Pattern, offset ),
				PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), options ).Diagnostic );
		}
		var invalid = String.Concat( header, "#\ud800" ).AsMemory();
		Assert.Equal( PcreWordDiagnosticCode.InvalidWorkLimit, PcreWordSequenceCompiler.CompileSequence( invalid, options with { MatchWorkLimit = 0, MaxPatternLength = 0 } ).Diagnostic?.Code );
		Assert.Equal( PcreWordDiagnosticCode.PatternLengthLimitExceeded, PcreWordSequenceCompiler.CompileSequence( invalid, options with { MaxPatternLength = 0 } ).Diagnostic?.Code );
		using var cancellation = new CancellationTokenSource(); cancellation.Cancel();
		Assert.Throws<OperationCanceledException>( () => PcreWordSequenceCompiler.CompileSequence( invalid, options, cancellation.Token ) );
	}

	[Theory]
	[InlineData( 1 )]
	[InlineData( 2 )]
	[InlineData( 3 )]
	public void SyntaxDiagnosticsRetainOriginalCoordinatesAfterTrivia( int flags ) {
		const string source = "😀 # ignored\n [";
		var options = Options( flags ) with { Utf16 = true };
		var native = PcreNative16Oracle.ExecuteSequence( Words( source ), [], true, 0, extended: options.Extended, extendedMore: options.ExtendedMore );
		Assert.Equal( "E", native.Kind ); Assert.Equal( (uint)source.Length, native.ErrorOffset );
		Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidSyntax, source.IndexOf( '[', StringComparison.Ordinal ) ),
			PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), options ).Diagnostic );
	}

	[Fact]
	public void LiteralConflictsComposeAndKeepValidationPriority() {
		foreach ( var flags in new[] { 1, 2, 3 } ) {
			foreach ( var earlier in Enumerable.Range( 0, 16 ) ) {
				var options = Options( flags ) with { Utf16 = true, DotAll = ( earlier & 1 ) != 0, Multiline = ( earlier & 2 ) != 0,
					NoAutoCapture = ( earlier & 4 ) != 0, Ungreedy = ( earlier & 8 ) != 0 };
				var native = PcreNative16Oracle.ExecuteLiteral( [0xd800], [], true, 0, dotAll: options.DotAll, multiline: options.Multiline,
					noAutoCapture: options.NoAutoCapture, ungreedy: options.Ungreedy, extended: options.Extended, extendedMore: options.ExtendedMore );
				Assert.Equal( "E", native.Kind ); Assert.Equal( 192, native.ErrorCode ); Assert.Equal( 0u, native.ErrorOffset );
				Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidSyntax, 0 ),
					PcreWordLiteralCompiler.CompileLiteral( "\ud800".AsMemory(), options with { MaxPatternLength = 0 } ).Diagnostic );
				Assert.Equal( PcreWordDiagnosticCode.InvalidWorkLimit,
					PcreWordLiteralCompiler.CompileLiteral( "\ud800".AsMemory(), options with { MatchWorkLimit = 0 } ).Diagnostic?.Code );
				using var cancellation = new CancellationTokenSource(); cancellation.Cancel();
				Assert.Throws<OperationCanceledException>( () => PcreWordLiteralCompiler.CompileLiteral( "\ud800".AsMemory(), options, cancellation.Token ) );
			}
		}
		Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidSyntax, 0 ), PcreWordLiteralCompiler.CompileLiteral( "a".AsMemory(), new() { AltExtendedClass = true } ).Diagnostic );
	}

	[Theory]
	[InlineData( "(?<x> a # c\n b )", "ab", 1, true, false, false )]
	[InlineData( "(?<x>[ a \t]+)", " a", 2, false, false, false )]
	[InlineData( @" \Q a # b \E (?<x> c ) ", " a # b c", 3, true, false, false )]
	[InlineData( @"(*NO_AUTO_POSSESS) (?= (?<x> . \K )) . ? ", "😀", 3, true, true, false )]
	[InlineData( "(a+)(*PRUNE)(?<x>a) # c\n", "aaa", 1, false, false, true )]
	public void LexicalDefaultsHaveExactWorkCancellationAndInlineEquivalentTraces( string source, string subject, int flags, bool utf, bool notEmpty, bool ungreedy ) {
		var trace = new List<int>(); var options = Options( flags ) with { Utf16 = utf, Ungreedy = ungreedy, AllowLookaroundBackslashK = true,
			Policy = new() { NotEmpty = notEmpty, EndAnchored = ungreedy }, WorkObserver = trace.Add };
		var observed = Compile( source, options ).Match( subject.AsMemory() ); Assert.True( observed.IsSuccess ); Assert.Equal( Enumerable.Range( 1, trace.Count ), trace );
		var inlineTrace = new List<int>(); var prefix = flags == 1 ? "(?x)" : "(?xx)";
		const string directive = "(*NO_AUTO_POSSESS)";
		var inlineSource = source.StartsWith( directive, StringComparison.Ordinal ) ? source.Insert( directive.Length, prefix ) : String.Concat( prefix, source );
		var inline = Compile( inlineSource, options with { Extended = false, ExtendedMore = false, WorkObserver = inlineTrace.Add } ).Match( subject.AsMemory() );
		Assert.True( inline.IsSuccess ); Assert.Equal( Spans( observed.Match ), Spans( inline.Match ) ); Assert.Equal( trace, inlineTrace );
		foreach ( var observer in new Action<int>?[] { null, _ => { } } ) {
			var exact = Compile( source, options with { WorkObserver = observer, MatchWorkLimit = trace.Count } ).Match( subject.AsMemory() );
			Assert.True( exact.IsSuccess ); Assert.Equal( Spans( observed.Match ), Spans( exact.Match ) );
			Assert.Equal( PcreWordDiagnosticCode.MatchWorkLimitExceeded,
				Compile( source, options with { WorkObserver = observer, MatchWorkLimit = trace.Count - 1 } ).Match( subject.AsMemory() ).Diagnostic?.Code );
		}
		for ( var stop = 1; stop <= trace.Count; stop++ ) {
			using var cancellation = new CancellationTokenSource(); var cancelAt = stop;
			var compiled = Compile( source, options with { WorkObserver = step => { if ( step == cancelAt ) { cancellation.Cancel(); } } } );
			Assert.Throws<OperationCanceledException>( () => compiled.Match( subject.AsMemory(), cancellationToken: cancellation.Token ) );
			var reused = compiled.Match( subject.AsMemory() ); Assert.True( reused.IsSuccess ); Assert.Equal( Spans( observed.Match ), Spans( reused.Match ) );
		}
	}

	[Fact]
	public async Task EffectiveUtfAndLexicalDefaultsRetainOwnedNamedResults() {
		const string source = "(*UTF16)(*NO_AUTO_POSSESS)(*MARK:N) ( . + ? ) (?<x> . + ) #c\n";
		var buffer = String.Concat( "\ud800", source, "\udfff" ).ToCharArray();
		var options = new PcreWordOptions { Extended = true, ExtendedMore = true, NoAutoCapture = true, Ungreedy = true, DotAll = true, Multiline = true };
		var result = PcreWordSequenceCompiler.CompileSequence( buffer.AsMemory( 1, source.Length ), options ); Assert.True( result.IsSuccess ); Array.Fill( buffer, 'z' );
		var pattern = result.Pattern!; Assert.Equal( 1, pattern.CaptureInfo.CaptureCount );
		var subject = "\ud800😀ab\udfff".ToCharArray(); var saved = pattern.Match( subject.AsMemory( 1, 4 ) ).Match; Assert.NotNull( saved ); Array.Fill( subject, 'z' );
		var matches = await Task.WhenAll( Enumerable.Range( 0, 32 ).Select( n => Task.Run( () => pattern.Match( ( n % 2 == 0 ? "😀ab" : "a😀" ).AsMemory() ) ) ) );
		for ( var n = 0; n < matches.Length; n++ ) {
			Assert.True( matches[n].IsSuccess ); var match = matches[n].Match; Assert.NotNull( match );
			Assert.Equal( n % 2 == 0 ? new PcreWordCapture( 3, 1 ) : new PcreWordCapture( 1, 2 ), match.GetCapture( "x" ) ); Assert.Equal( "N", match.MarkName );
		}
		Assert.Equal( new PcreWordCapture( 3, 1 ), saved.GetCapture( "x" ) ); Assert.Equal( "N", saved.MarkName );
		Assert.Equal( new[] { "x" }, saved.CaptureInfo.Names ); Assert.False( options.Utf16 );
	}

	[Fact]
	public void LexicalCompilationStillReadsTheObservedSubjectView() {
		foreach ( var flags in new[] { 1, 2, 3 } ) {
			var subject = "_aX_".ToCharArray(); var pattern = Compile( " (?<x> a z ) #c\n", Options( flags ) with {
				WorkObserver = step => { if ( step == 1 ) { subject[2] = 'z'; } } } );
			var match = pattern.Match( subject.AsMemory( 1, 2 ) ).Match; Assert.NotNull( match ); Assert.Equal( new PcreWordCapture( 0, 2 ), match.GetCapture( "x" ) );
		}
	}

	[Theory]
	[InlineData( " ( . ) (?<x> . + ) ", "é😀a", false )]
	[InlineData( @"(*NO_AUTO_POSSESS) (?= (?<x> . \K )) . ? ", "😀", true )]
	public void LexicalDefaultsRetainIndependentWidthCoordinates( string source, string subject, bool notEmpty ) {
		var bytes = Encoding.UTF8.GetBytes( subject ); var policy = new PcreMatchPolicy { NotEmpty = notEmpty };
		var byteResult = PcreByteCompiler.Compile( Encoding.UTF8.GetBytes( source ), new() {
			Utf8 = true, Extended = true, ExtendedMore = true, NoAutoCapture = true, Ungreedy = true, AllowLookaroundBackslashK = true
		} ); Assert.True( byteResult.IsSuccess );
		var byteMatch = byteResult.Pattern!.Match( bytes, policy );
		var wordMatch = Compile( source, new() { Utf16 = true, Extended = true, ExtendedMore = true, NoAutoCapture = true, Ungreedy = true,
			AllowLookaroundBackslashK = true } ).Match( subject.AsMemory(), policy );
		Assert.True( byteMatch.IsSuccess ); Assert.True( wordMatch.IsSuccess ); Assert.NotNull( byteMatch.Match ); Assert.NotNull( wordMatch.Match );
		var spans = String.Join( ",", byteMatch.Match.Captures.Select( c => c is { } value ? FormattableString.Invariant( $"{value.ByteIndex}:{value.ByteLength}" ) : "-" ) );
		var coordinates = new PcreDualWidthCoordinates( bytes, subject ); Assert.Equal( coordinates.ByteCaptures( spans ), coordinates.WordCaptures( Spans( wordMatch.Match ) ) );
	}

	[Fact]
	public void LexicalDefaultsPreserveIndependentExecutionGatesAndSourceLimits() {
		foreach ( var source in new[] { @"(*UTF16)\C", "(*LIMIT_MATCH=1000000)a", "(*LIMIT_DEPTH=1000)a", "(*LIMIT_HEAP=1000)a",
			"(*TURKISH_CASING)a", "(*COMMIT:N)(?=a).", @"\A(?(DEFINE)(?<x>(a)(*ACCEPT:N)b))(?&x(2))\2" } ) {
			Assert.Equal( PcreWordDiagnosticCode.UnsupportedSyntax,
				PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), new() { Extended = true, ExtendedMore = true } ).Diagnostic?.Code );
		}
		Assert.Equal( PcreWordDiagnosticCode.UnsupportedSyntax, PcreWordSequenceCompiler.CompileSequence( ".*?(*ACCEPT) #c\n".AsMemory(),
			new() { Extended = true, Policy = new() { EndAnchored = true } } ).Diagnostic?.Code );
		var sourceText = String.Concat( "#", new string( 'a', 4095 ) );
		Assert.True( PcreWordSequenceCompiler.CompileSequence( sourceText.AsMemory(), new() { Extended = true } ).IsSuccess );
		Assert.Equal( PcreWordDiagnosticCode.PatternLengthLimitExceeded,
			PcreWordSequenceCompiler.CompileSequence( sourceText.AsMemory(), new() { ExtendedMore = true, MaxPatternLength = 4095 } ).Diagnostic?.Code );
		Assert.Equal( PcreWordDiagnosticCode.PatternLengthLimitExceeded,
			PcreWordSequenceCompiler.CompileSequence( String.Concat( sourceText, "a" ).AsMemory(), new() { Extended = true } ).Diagnostic?.Code );
	}

	[Fact]
	public void StrictSubjectWindowsAndStartsKeepTheirValidationPriority() {
		var pattern = Compile( " (?<x> . ) #c\n", new() { Utf16 = true, Extended = true, ExtendedMore = true } );
		Assert.Equal( "0:2,0:2", Spans( pattern.Match( "\ud800😀\udfff".AsMemory( 1, 2 ) ).Match ) );
		Assert.Equal( "1:1,1:1", Spans( pattern.Match( "\ud800a".AsMemory(), 1 ).Match ) );
		foreach ( var offset in new[] { -1, 1, 3 } ) { Assert.Equal( PcreWordDiagnosticCode.InvalidStartOffset, pattern.Match( "😀".AsMemory(), offset ).Diagnostic?.Code ); }
		Assert.Equal( PcreWordDiagnosticCode.InvalidUtf16Subject, pattern.Match( "a\udfff".AsMemory() ).Diagnostic?.Code );
		using var cancellation = new CancellationTokenSource(); cancellation.Cancel();
		Assert.Throws<OperationCanceledException>( () => pattern.Match( "😀".AsMemory(), -1, cancellationToken: cancellation.Token ) );
	}


	private static PcreWordOptions Options( int flags ) => new() { Extended = ( flags & 1 ) != 0, ExtendedMore = ( flags & 2 ) != 0 };
	private static PcreCompiledWordPattern Compile( string source, PcreWordOptions options ) {
		var result = PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), options );
		Assert.True( result.IsSuccess, String.Concat( source, ": ", result.Diagnostic ) ); return result.Pattern!;
	}

	private static void CompareNative( string source, string subject, PcreWordOptions options, bool? effectiveUtf = null, bool noJit = false ) {
		foreach ( var defaults in new[] { 0, 1, 2, 4, 8, 16, 32, 63 } ) {
			var pattern = Compile( source, options with { Policy = PcreMatchPolicyConsumer.Policy( defaults ) } );
			var native = PcreNative16Oracle.ExecuteSequenceStartPolicies( Words( source ), Words( subject ), options.Utf16, defaults, options.Ucp,
				options.AllowLookaroundBackslashK, options.DotAll, options.Multiline, options.NoAutoCapture, options.Ungreedy,
				options.Extended, options.ExtendedMore, options.AltExtendedClass );
			Assert.Equal( NativeNames( pattern.CaptureInfo ), native[0].Names );
			for ( var start = 0; start <= subject.Length; start++ ) {
				if ( ( effectiveUtf ?? options.Utf16 ) && start < subject.Length && Char.IsLowSurrogate( subject[start] ) ) { continue; }
				for ( var mask = 0; mask < 64; mask++ ) {
					var expected = native[start * 64 + mask];
					Assert.True( expected.Kind is "M" or "N", $"{source}: {expected}" );
					if ( noJit ) { Assert.Equal( (nuint)0, expected.JitSize ); }
					var actual = pattern.Match( subject.AsMemory(), PcreMatchPolicyConsumer.Policy( mask ), start );
					Assert.True( actual.IsSuccess, actual.Diagnostic?.ToString() );
					var mark = actual.Match is null ? "" : Hex( actual.Match.MarkName );
					Assert.True( expected.Captures == Spans( actual.Match ) && expected.Mark == mark && ( expected.Kind == "M" ) == ( actual.Match is not null ),
						$"{source}/{options} [{String.Join( " ", Words( subject ).Select( u => u.ToString( "X4", CultureInfo.InvariantCulture ) ) )}] {start}/{defaults}/{mask}: {expected.Kind} {expected.Captures}|{expected.Mark} vs {Spans( actual.Match )}|{mark}" );
					if ( actual.Match is { } match ) { Assert.Equal( pattern.CaptureInfo.CaptureCount + 1, match.Captures.Count ); Assert.Same( pattern.CaptureInfo, match.CaptureInfo ); }
				}
			}
		}
	}

	private static string NativeNames( PcreCaptureInfo info ) => String.Join( ";", info.Names.SelectMany( name =>
		info.GetLookupGroupNumbers( name ).Select( number => String.Concat( Hex( name ), "=", number.ToString( CultureInfo.InvariantCulture ) ) ) ) );
	private static string Hex( string value ) => String.Concat( value.Select( c => FormattableString.Invariant( $"{(int)c:X4}" ) ) );
	private static ushort[] Words( string source ) => source.Select( c => (ushort)c ).ToArray();
	private static string Spans( PcreWordMatch? match ) => match is null ? "" : String.Join( ",", match.Captures.Select( c => c is { } value
		? FormattableString.Invariant( $"{value.CodeUnitIndex}:{value.CodeUnitLength}" ) : "-" ) );
}
