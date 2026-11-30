using System.Globalization;
using System.Text;
using Icod.Expressions.PackageSmoke;
using Icod.Expressions.Pcre;
using Xunit;

namespace Icod.Expressions.Tests.Pcre;

public sealed class PcreWordCallerAnchorOptionTests {
	[Theory]
	[InlineData( "$", "a\n", 1, false, 0 )]
	[InlineData( "^", "a\n", 2, true, 1 )]
	[InlineData( "^", "a\n", 3, true, 1 )]
	public void CallerAnchorDefaultsAgreeWithNative( string source, string subject, int flags, bool multiline, int start ) {
		var native = PcreNative16Oracle.ExecuteSequence( Words( source ), Words( subject ), false, (uint)start,
			multiline: multiline, dollarEndOnly: ( flags & 1 ) != 0, altCircumflex: ( flags & 2 ) != 0 );
		var pattern = Compile( source, Options( flags ) with { Multiline = multiline } );
		Assert.Equal( native.Captures, Spans( pattern.Match( subject.AsMemory(), start ).Match ) );
	}

	[Theory]
	[InlineData( 1 )]
	[InlineData( 2 )]
	[InlineData( 3 )]
	public void LiteralEntryRejectsNativeAnchorFlags( int flags ) {
		var native = PcreNative16Oracle.ExecuteLiteral( Words( "a" ), [], false, 0,
			dollarEndOnly: ( flags & 1 ) != 0, altCircumflex: ( flags & 2 ) != 0 );
		Assert.Equal( "E", native.Kind ); Assert.Equal( 192, native.ErrorCode ); Assert.Equal( 0u, native.ErrorOffset );
		Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidSyntax, 0 ),
			PcreWordLiteralCompiler.CompileLiteral( "a".AsMemory(), Options( flags ) ).Diagnostic );
	}

	[Fact]
	public void ExplicitEndAnchorRemainsIndependent() {
		var native = PcreNative16Oracle.ExecuteSequence( Words( @"\z" ), Words( "a\n" ), false, 0, dollarEndOnly: true, altCircumflex: true );
		Assert.Equal( native.Captures, Spans( Compile( @"\z", Options( 3 ) ).Match( "a\n".AsMemory() ).Match ) );
	}

	public static IEnumerable<object[]> BoundaryCases() {
		foreach ( var (newline, tail) in new[] { ("(*LF)", "\n"), ("(*CR)", "\r"), ("(*NUL)", "\0"), ("(*CRLF)", "\r\n"), ("(*ANYCRLF)", "\r\n"), ("(*ANY)", "\u2028") } ) {
			foreach ( var utf in new[] { false, true } ) {
				foreach ( var multiline in new[] { false, true } ) {
					foreach ( var flags in Enumerable.Range( 0, 4 ) ) {
						foreach ( var prefix in Prefixes ) {
							yield return new object[] { String.Concat( newline, prefix, @"(?<s>^)|(?<e>$)|(?<u>.)" ),
								String.Concat( "\0a\r\nb\n\u0085\u2028\u2029😀", utf ? "" : "\ud800_\udfff", tail ), utf, multiline, flags, prefix == "(*NO_JIT)" };
						}
					}
				}
			}
		}
	}

	[Theory]
	[MemberData( nameof( BoundaryCases ) )]
	public void CallerAnchorsPreserveNativeOriginalUnitNewlineBoundaries( string source, string subject, bool utf, bool multiline, int flags, bool noJit ) =>
		CompareNative( source, subject, Options( flags ) with { Utf16 = utf, Multiline = multiline }, noJit: noJit );

	public static IEnumerable<object[]> ConstructCases() {
		var bodies = new (string Source, string Subject)[] {
			("^", "a\n"), ("$", "a\n"), ("(?m:^)|$", "a\n"), ("(?m:$)|^", "a\n"),
			("(?m)^", "a\n"), ("(?-m)$", "a\n"), ("(?m)(?^)^|$", "a\n"),
			(@"(?m:^(?<x>a*))$", "ba\na\n"), ("(?m:^)(?-m:$)", "\n"), ("(?m:(?<x>^|$))", "a\n"),
			(@"(?^)(?<x>\A)|(?<y>\Z)|(?<z>\z)", "a\n"), (@"(?<x>a*)$", "ba\n"), (@"(?<x>.*?)$", "ba\n"),
			(@"(?:^|$){1,2}", "a\n"), (@"(?m:(?=^)(?<x>.+)$)", "ba\na\n"),
			(@"(?<=\n)(?<x>^a)$", "b\na\n"), (@"(?(?=^)(?<x>a)|(?<y>b))$", "b\na\n"),
			(@"(?(DEFINE)(?<line>^a$))(?&line)", "b\na\n"),
			(@"(?m:^(?<x>a)(*PRUNE)b|(?<y>^a))$", "a\nab\n"),
			(@"(?m:^(?<x>a)(*COMMIT)b|(?<y>^a))$", "a\nab\n"),
			(@"(?m:^(?<x>a)(*THEN)b|(?<y>^a))$", "a\nab\n"),
			(@"(*ANY)(*NO_AUTO_POSSESS)(?ms)(?=(?<x>.\K))(?<y>.)?$", "\u2028"),
			(@"(?m:^(?<x>a)(*MARK:N)$|(?<y>b)(*ACCEPT:N))", "a\nb\n"),
			(@"(?<x>a)?\k<x>$", "b\na\n")
		};
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var flags in Enumerable.Range( 0, 4 ) ) {
				foreach ( var prefix in Prefixes ) {
					foreach ( var body in bodies ) { yield return new object[] { String.Concat( prefix, body.Source ), body.Subject, utf, flags, prefix == "(*NO_JIT)" }; }
				}
			}
		}
	}

	[Theory]
	[MemberData( nameof( ConstructCases ) )]
	public void CallerAnchorsComposeWithScopesCapturesAndTransactions( string source, string subject, bool utf, int flags, bool noJit ) =>
		CompareNative( source, subject, Options( flags ) with { Utf16 = utf, Multiline = true, DuplicateNames = true, MatchUnsetBackreference = true, AllowLookaroundBackslashK = true }, noJit: noJit );

	public static IEnumerable<object[]> TailCases() {
		var bodies = new (string Source, string Subject, bool Multiline)[] {
			("^$", "", false), ("^$", "\n", false), ("(*CRLF)^$", "\r\n", false), ("^", "\n", true),
			("$", "\n", true), (@"(?<x>[^\r\n]+)$", "a\n\n", false),
			("(*ANYCRLF)^\n", "\r\n", true), ("(*ANYCRLF)$\n", "\r\n", true),
			("(*ANY)^\n", "\r\n", true), ("(*ANY)\r^\n", "\r\n", true),
			("(*ANYCRLF)\r^\n", "\r\n", true), ("(*CR)^\n", "\r\n", true),
			("(*CRLF)^\n", "\r\n", true), ("(*CRLF)$\n", "\r\n", true),
			("(*ANYCRLF)(?:^\n)", "\r\n", true), ("(*ANYCRLF)(?<x>^\n)", "\r\n", true),
			("(*ANYCRLF)(?>^\n)", "\r\n", true), ("(*ANYCRLF)(?=^)\n", "\r\n", true),
			("(*ANYCRLF)(*MARK:N)^\n", "\r\n", true), ("(*ANYCRLF)(?:^\n|^\r)", "\r\n", true),
			("(*ANY)^$", "\r\n\r\n", true), ("(*ANY)^", "a\u0085\u2028", true),
			("(*NUL)^$", "\0\0", true), ("(*UTF16)(?<x>😀)$", "😀\n", false),
			("(*UTF16)(?m)^", "😀\n", true), (@"(*ANYCRLF)(?<x>\r)$", "a\r\n", false)
		};
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var flags in Enumerable.Range( 0, 4 ) ) {
				foreach ( var prefix in Prefixes ) {
					foreach ( var body in bodies ) { yield return new object[] { String.Concat( prefix, body.Source ), body.Subject, utf, flags, body.Multiline,
						utf || body.Source.Contains( "(*UTF16)", StringComparison.Ordinal ), prefix == "(*NO_JIT)" }; }
				}
			}
		}
	}

	[Theory]
	[MemberData( nameof( TailCases ) )]
	public void TerminalEmptyAndCrLfTailsRetainNativePolicyRules( string source, string subject, bool utf, int flags, bool multiline, bool strict, bool noJit ) =>
		CompareNative( source, subject, Options( flags ) with { Utf16 = utf, Multiline = multiline }, strict, noJit );

	public static IEnumerable<object[]> CompositionCases() {
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var flags in Enumerable.Range( 0, 4 ) ) {
				foreach ( var earlier in new[] { 0, 1, 2, 4, 8, 16, 32, 64, 128, 255 } ) {
					foreach ( var noJit in new[] { false, true } ) { yield return new object[] { utf, flags, earlier, noJit }; }
				}
			}
		}
	}

	[Theory]
	[MemberData( nameof( CompositionCases ) )]
	public void BothAnchorFlagsComposeWithEachEarlierFlagAndTheirUnion( bool utf, int flags, int earlier, bool noJit ) =>
		CompareNative( String.Concat( noJit ? "(*NO_JIT)" : "", @"(?J)(?<x> ^ [ a \t]* $ ) | ( . + ? ) | (?<x> b )? \k<x>" ), " \na\nbb\n😀\n",
			Earlier( Options( flags ), earlier ) with { Utf16 = utf }, noJit: noJit );

	[Fact]
	public void NativeStartLineScanDiffersFromDirectAndConsumedCrEntry() {
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var flags in Enumerable.Range( 0, 4 ) ) {
				foreach ( var prefix in new[] { "", "(*NO_JIT)", "(*NO_START_OPT)", "(*NO_JIT)(*NO_START_OPT)" } ) {
					var source = String.Concat( prefix, "(*ANYCRLF)^\n" ); var options = Options( flags ) with { Utf16 = utf, Multiline = true };
					var pattern = Compile( source, options );
					foreach ( var start in new[] { 0, 1 } ) {
						foreach ( var mask in new[] { 0, 2 } ) {
							var skipped = start == 0 && !prefix.Contains( "(*NO_START_OPT)", StringComparison.Ordinal )
								&& ( mask == 2 || prefix.Contains( "(*NO_JIT)", StringComparison.Ordinal ) );
							var native = PcreNative16Oracle.ExecuteSequence( Words( source ), Words( "\r\n" ), utf, (uint)start, mask: mask,
								multiline: true, dollarEndOnly: options.DollarEndOnly, altCircumflex: options.AltCircumflex );
							Assert.Equal( skipped ? "N" : "M", native.Kind ); Assert.Equal( skipped ? "" : "1:1", native.Captures );
							Assert.Equal( native.Captures, Spans( pattern.Match( "\r\n".AsMemory(), PcreMatchPolicyConsumer.Policy( mask ), start ).Match ) );
						}
					}
					var consumed = String.Concat( prefix, "(*ANYCRLF)\r^\n" );
					var afterCr = PcreNative16Oracle.ExecuteSequence( Words( consumed ), Words( "\r\n" ), utf, 0,
						multiline: true, dollarEndOnly: options.DollarEndOnly, altCircumflex: options.AltCircumflex );
					Assert.Equal( "M", afterCr.Kind ); Assert.Equal( "0:2", afterCr.Captures );
					Assert.Equal( afterCr.Captures, Spans( Compile( consumed, options ).Match( "\r\n".AsMemory() ).Match ) );
				}
			}
		}
	}

	[Fact]
	public void NativeBatchesForwardAnchorBitsAndPreserveEarlierArguments() {
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var flags in Enumerable.Range( 0, 4 ) ) {
				foreach ( var earlier in new[] { false, true } ) {
					foreach ( var algebra in new[] { false, true } ) {
						foreach ( var defaults in new[] { 0, 1, 2, 63 } ) {
							const string source = "(?<x>^ [ a \t]* $)"; const string subject = " a\n";
							var options = Earlier( Options( flags ), earlier ? 255 : 0 ) with { Utf16 = utf, AltExtendedClass = algebra };
							var batch = PcreNative16Oracle.ExecuteSequenceStartPolicies( Words( source ), Words( subject ), utf, defaults,
								dotAll: earlier, multiline: earlier, noAutoCapture: earlier, ungreedy: earlier, extended: earlier, extendedMore: earlier,
								altExtendedClass: algebra, duplicateNames: earlier, matchUnsetBackreference: earlier, dollarEndOnly: options.DollarEndOnly, altCircumflex: options.AltCircumflex );
							for ( var start = 0; start <= subject.Length; start++ ) {
								var existing = PcreNative16Oracle.ExecuteSequencePolicies( Words( source ), Words( subject ), utf, (uint)start, defaults,
									altExtendedClass: algebra, dotAll: earlier, multiline: earlier, noAutoCapture: earlier, ungreedy: earlier, extended: earlier, extendedMore: earlier,
									duplicateNames: earlier, matchUnsetBackreference: earlier, dollarEndOnly: options.DollarEndOnly, altCircumflex: options.AltCircumflex );
								for ( var mask = 0; mask < 64; mask++ ) {
									var expected = existing[mask]; var actual = batch[start * 64 + mask];
									Assert.Equal( (expected.Kind, expected.ErrorCode, expected.ErrorOffset, expected.Captures, expected.Mark, expected.Names, expected.Options),
										(actual.Kind, actual.ErrorCode, actual.ErrorOffset, actual.Captures, actual.Mark, actual.Names, actual.Options) );
									Assert.Equal( options.DollarEndOnly, ( actual.Options & 0x10 ) != 0 ); Assert.Equal( options.AltCircumflex, ( actual.Options & 0x200000 ) != 0 );
									foreach ( var bit in new[] { 0x20u, 0x400u, 0x2000u, 0x40000u, 0x80u, 0x01000000u, 0x40u, 0x200u } ) { Assert.Equal( earlier, ( actual.Options & bit ) != 0 ); }
									Assert.Equal( algebra, ( actual.Options & 0x08000000 ) != 0 );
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
	public void EffectiveUtfValidationStillPrecedesAnchorParsing( int flags ) {
		var options = Options( flags ) with { ExtendedMore = true };
		const string header = "(*UTF16)^";
		foreach ( var suffix in new[] { "\ud800$", "(?#\udfff)", "#\ud800", "\\Q\udfff\\E", "[\ud800]", "(?:\ud800){0}", "(?(DEFINE)(?<x>\udfff))", "(*ACCEPT)\ud800" } ) {
			var source = String.Concat( header, suffix ); var offset = source.IndexOfAny( ['\ud800', '\udfff'] );
			var native = PcreNative16Oracle.ExecuteSequence( Words( source ), [], false, 0, extendedMore: true, dollarEndOnly: options.DollarEndOnly, altCircumflex: options.AltCircumflex );
			Assert.Equal( "E", native.Kind ); Assert.Equal( (uint)offset, native.ErrorOffset );
			Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidUtf16Pattern, offset ), PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), options ).Diagnostic );
		}
		var invalid = String.Concat( header, "\ud800" ).AsMemory();
		Assert.Equal( PcreWordDiagnosticCode.InvalidWorkLimit, PcreWordSequenceCompiler.CompileSequence( invalid, options with { MatchWorkLimit = 0, MaxPatternLength = 0 } ).Diagnostic?.Code );
		Assert.Equal( PcreWordDiagnosticCode.PatternLengthLimitExceeded, PcreWordSequenceCompiler.CompileSequence( invalid, options with { MaxPatternLength = 0 } ).Diagnostic?.Code );
		using var cancellation = new CancellationTokenSource(); cancellation.Cancel();
		Assert.Throws<OperationCanceledException>( () => PcreWordSequenceCompiler.CompileSequence( invalid, options, cancellation.Token ) );
	}

	[Fact]
	public void LiteralConflictsComposeWithAllEarlierFlagsBeforeSourceDiagnostics() {
		foreach ( var flags in new[] { 1, 2, 3 } ) {
			foreach ( var earlier in Enumerable.Range( 0, 256 ) ) {
				var options = Earlier( Options( flags ), earlier ) with { Utf16 = true };
				var native = PcreNative16Oracle.ExecuteLiteral( [0xd800], [], true, 0, dotAll: options.DotAll, multiline: options.Multiline,
					noAutoCapture: options.NoAutoCapture, ungreedy: options.Ungreedy, extended: options.Extended, extendedMore: options.ExtendedMore,
					duplicateNames: options.DuplicateNames, matchUnsetBackreference: options.MatchUnsetBackreference, dollarEndOnly: options.DollarEndOnly, altCircumflex: options.AltCircumflex );
				Assert.Equal( "E", native.Kind ); Assert.Equal( 192, native.ErrorCode ); Assert.Equal( 0u, native.ErrorOffset );
				Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidSyntax, 0 ), PcreWordLiteralCompiler.CompileLiteral( "\ud800".AsMemory(), options with { MaxPatternLength = 0 } ).Diagnostic );
				Assert.Equal( PcreWordDiagnosticCode.InvalidWorkLimit, PcreWordLiteralCompiler.CompileLiteral( "\ud800".AsMemory(), options with { MatchWorkLimit = 0 } ).Diagnostic?.Code );
				using var cancellation = new CancellationTokenSource(); cancellation.Cancel();
				Assert.Throws<OperationCanceledException>( () => PcreWordLiteralCompiler.CompileLiteral( "\ud800".AsMemory(), options, cancellation.Token ) );
			}
		}
		Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidSyntax, 0 ), PcreWordLiteralCompiler.CompileLiteral( "a".AsMemory(), new() { AltExtendedClass = true } ).Diagnostic );
	}

	[Theory]
	[InlineData( "$", "a\n", 1, false, 0 )]
	[InlineData( "(?m)^", "a\n", 2, false, 1 )]
	[InlineData( "(?<x>a*)$", "\n", 1, true, 0 )]
	[InlineData( "(?m:(?<x>^a$))", "b\na\n", 3, true, 0 )]
	[InlineData( @"(*ANY)(*NO_AUTO_POSSESS)(?ms)(?=(?<x>.\K))(?<y>.)?$", "\u2028", 3, true, 0 )]
	[InlineData( "(?m:^(?<x>a)(*PRUNE)b|(?<y>^a))$", "a\nab\n", 3, false, 0 )]
	[InlineData( "(*NO_JIT)(*ANYCRLF)(?m)^\n", "\r\n", 3, true, 0 )]
	[InlineData( "(*NO_JIT)(*ANYCRLF)(?m)^\n", "\r\n", 3, true, 1 )]
	[InlineData( "(*NO_JIT)(*NO_START_OPT)(*ANYCRLF)(?m)^\n", "\r\n", 3, true, 0 )]
	public void CallerAnchorsHaveExactWorkCancellationAndReuse( string source, string subject, int flags, bool utf, int start ) {
		var trace = new List<int>(); var options = Options( flags ) with { Utf16 = utf, AllowLookaroundBackslashK = true, WorkObserver = trace.Add };
		var observed = Compile( source, options ).Match( subject.AsMemory(), start ); Assert.True( observed.IsSuccess ); Assert.Equal( Enumerable.Range( 1, trace.Count ), trace );
		foreach ( var observer in new Action<int>?[] { null, _ => { } } ) {
			var exact = Compile( source, options with { WorkObserver = observer, MatchWorkLimit = trace.Count } ).Match( subject.AsMemory(), start );
			Assert.True( exact.IsSuccess ); Assert.Equal( Spans( observed.Match ), Spans( exact.Match ) );
			Assert.Equal( PcreWordDiagnosticCode.MatchWorkLimitExceeded, Compile( source, options with { WorkObserver = observer, MatchWorkLimit = trace.Count - 1 } ).Match( subject.AsMemory(), start ).Diagnostic?.Code );
		}
		for ( var stop = 1; stop <= trace.Count; stop++ ) {
			using var cancellation = new CancellationTokenSource(); var cancelAt = stop;
			var pattern = Compile( source, options with { WorkObserver = step => { if ( step == cancelAt ) { cancellation.Cancel(); } } } );
			Assert.Throws<OperationCanceledException>( () => pattern.Match( subject.AsMemory(), start, cancellation.Token ) );
			var reused = pattern.Match( subject.AsMemory(), start ); Assert.True( reused.IsSuccess ); Assert.Equal( Spans( observed.Match ), Spans( reused.Match ) );
		}
	}

	[Fact]
	public async Task CallerAnchorsRetainOwnedSourcesCapturesAndConcurrentReuse() {
		const string source = "(*UTF16)(*MARK:N)(?m:(?<x>.)$)";
		var buffer = String.Concat( "\ud800", source, "\udfff" ).ToCharArray();
		var options = Earlier( Options( 3 ), 255 );
		var result = PcreWordSequenceCompiler.CompileSequence( buffer.AsMemory( 1, source.Length ), options ); Assert.True( result.IsSuccess ); Array.Fill( buffer, 'z' );
		var pattern = result.Pattern!; Assert.Equal( new[] { "x" }, pattern.CaptureInfo.Names );
		var subject = "\ud800😀\n\udfff".ToCharArray(); var saved = pattern.Match( subject.AsMemory( 1, 3 ) ).Match; Assert.NotNull( saved ); Array.Fill( subject, 'z' );
		var matches = await Task.WhenAll( Enumerable.Range( 0, 32 ).Select( n => Task.Run( () => pattern.Match( ( n % 2 == 0 ? "😀\n" : "a\n" ).AsMemory() ) ) ) );
		for ( var n = 0; n < matches.Length; n++ ) {
			Assert.True( matches[n].IsSuccess ); var match = matches[n].Match; Assert.NotNull( match );
			Assert.Equal( new PcreWordCapture( 0, n % 2 == 0 ? 2 : 1 ), match.GetCapture( "x" ) ); Assert.Equal( "N", match.MarkName );
		}
		Assert.Equal( "0:2,0:2", Spans( saved ) ); Assert.Equal( "N", saved.MarkName ); Assert.False( options.Utf16 );
	}

	[Fact]
	public void FinalNewlineAnchorReadsTheObservedSubjectView() {
		foreach ( var utf in new[] { false, true } ) {
			var subject = "_aX_".ToCharArray(); var pattern = Compile( "(?m)^", Options( 3 ) with {
				Utf16 = utf, WorkObserver = step => { if ( step == 1 ) { subject[2] = '\n'; } } } );
			var match = pattern.Match( subject.AsMemory( 1, 2 ), 1 ).Match; Assert.NotNull( match ); Assert.Equal( "2:0", Spans( match ) );
		}
	}

	[Theory]
	[InlineData( "(?m:(?<x>^.+$))", "é😀\n", false )]
	[InlineData( @"(*ANY)(*NO_AUTO_POSSESS)(?ms)(?=(?<x>.\K))(?<y>.)?$", "\u2028", true )]
	public void CallerAnchorsKeepIndependentByteAndWordCoordinates( string source, string subject, bool notEmpty ) {
		var bytes = Encoding.UTF8.GetBytes( subject ); var policy = new PcreMatchPolicy { NotEmpty = notEmpty };
		var byteResult = PcreByteCompiler.Compile( Encoding.UTF8.GetBytes( source ), new() { Utf8 = true, DollarEndOnly = true, AltCircumflex = true, AllowLookaroundBackslashK = true } ); Assert.True( byteResult.IsSuccess );
		var byteMatch = byteResult.Pattern!.Match( bytes, policy );
		var wordMatch = Compile( source, Options( 3 ) with { Utf16 = true, AllowLookaroundBackslashK = true } ).Match( subject.AsMemory(), policy );
		Assert.True( byteMatch.IsSuccess ); Assert.True( wordMatch.IsSuccess ); Assert.NotNull( byteMatch.Match ); Assert.NotNull( wordMatch.Match );
		var spans = String.Join( ",", byteMatch.Match.Captures.Select( c => c is { } value ? FormattableString.Invariant( $"{value.ByteIndex}:{value.ByteLength}" ) : "-" ) );
		var coordinates = new PcreDualWidthCoordinates( bytes, subject ); Assert.Equal( coordinates.ByteCaptures( spans ), coordinates.WordCaptures( Spans( wordMatch.Match ) ) );
	}

	[Fact]
	public void StrictWindowsAndEmptyAnchorsRetainValidationPriority() {
		var options = Options( 3 ) with { Utf16 = true, Multiline = true };
		var pattern = Compile( "^|$", options );
		Assert.Equal( "0:0", Spans( pattern.Match( "\ud800😀\n\udfff".AsMemory( 1, 3 ) ).Match ) );
		Assert.Equal( "2:0", Spans( Compile( "$", options with { Multiline = false } ).Match( "\ud800a".AsMemory(), 1 ).Match ) );
		foreach ( var offset in new[] { -1, 1, 3 } ) { Assert.Equal( PcreWordDiagnosticCode.InvalidStartOffset, pattern.Match( "😀".AsMemory(), offset ).Diagnostic?.Code ); }
		Assert.Equal( "0:0", Spans( pattern.Match( "".AsMemory() ).Match ) );
		Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidUtf16Subject, 0 ), pattern.Match( "\udfff".AsMemory() ).Diagnostic );
		Assert.Equal( "X", PcreNative16Oracle.ExecuteSequence( Words( "^|$" ), [0xdfff], true, 0, dollarEndOnly: true, altCircumflex: true ).Kind );
		using var cancellation = new CancellationTokenSource(); cancellation.Cancel();
		Assert.Throws<OperationCanceledException>( () => pattern.Match( "😀".AsMemory(), -1, cancellation.Token ) );
	}

	[Fact]
	public void CallerAnchorsRetainIndependentAdmissionAndExpansionLimits() {
		var options = Options( 3 );
		Assert.Equal( PcreWordDiagnosticCode.PatternLengthLimitExceeded, PcreWordSequenceCompiler.CompileSequence( new string( 'a', 4097 ).AsMemory(), options ).Diagnostic?.Code );
		Assert.Equal( PcreWordDiagnosticCode.UnsupportedSyntax, PcreWordSequenceCompiler.CompileSequence( "(a){65}$".AsMemory(), options ).Diagnostic?.Code );
		foreach ( var source in new[] { @"(*UTF16)\C", "(*LIMIT_MATCH=1000000)a", "(*LIMIT_DEPTH=1000)a", "(*LIMIT_HEAP=1000)a", "(*TURKISH_CASING)a", "(*COMMIT:N)(?=a).",
			@"\A(?(DEFINE)(?<x>(a)(*ACCEPT:N)b))(?&x(2))\2" } ) {
			Assert.Equal( PcreWordDiagnosticCode.UnsupportedSyntax, PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), options ).Diagnostic?.Code );
		}
		Assert.Equal( PcreWordDiagnosticCode.UnsupportedSyntax, PcreWordSequenceCompiler.CompileSequence( ".*?(*ACCEPT)".AsMemory(), options with { Policy = new() { EndAnchored = true } } ).Diagnostic?.Code );
	}

	private static readonly string[] Prefixes = ["", "(*NO_JIT)", "(*NO_START_OPT)", "(*NO_DOTSTAR_ANCHOR)"];
	private static PcreWordOptions Options( int flags ) => new() { DollarEndOnly = ( flags & 1 ) != 0, AltCircumflex = ( flags & 2 ) != 0 };
	private static PcreWordOptions Earlier( PcreWordOptions options, int flags ) => options with {
		DotAll = ( flags & 1 ) != 0, Multiline = ( flags & 2 ) != 0, NoAutoCapture = ( flags & 4 ) != 0, Ungreedy = ( flags & 8 ) != 0,
		Extended = ( flags & 16 ) != 0, ExtendedMore = ( flags & 32 ) != 0, DuplicateNames = ( flags & 64 ) != 0, MatchUnsetBackreference = ( flags & 128 ) != 0
	};
	private static void CompareNative( string source, string subject, PcreWordOptions options, bool? effectiveUtf = null, bool noJit = false ) {
		foreach ( var defaults in new[] { 0, 1, 2, 4, 8, 16, 32, 63 } ) {
			var pattern = Compile( source, options with { Policy = PcreMatchPolicyConsumer.Policy( defaults ) } );
			var native = PcreNative16Oracle.ExecuteSequenceStartPolicies( Words( source ), Words( subject ), options.Utf16, defaults, options.Ucp,
				options.AllowLookaroundBackslashK, options.DotAll, options.Multiline, options.NoAutoCapture, options.Ungreedy, options.Extended, options.ExtendedMore,
				options.AltExtendedClass, options.DuplicateNames, options.MatchUnsetBackreference, options.DollarEndOnly, options.AltCircumflex );
			Assert.Equal( NativeNames( pattern.CaptureInfo ), CanonicalNativeNames( native[0].Names ) );
			for ( var start = 0; start <= subject.Length; start++ ) {
				if ( ( effectiveUtf ?? options.Utf16 ) && start < subject.Length && Char.IsLowSurrogate( subject[start] ) ) { continue; }
				for ( var mask = 0; mask < 64; mask++ ) {
					var expected = native[start * 64 + mask];
					if ( expected.Kind is not ( "M" or "N" ) ) { Assert.Fail( $"{source}: {expected}" ); }
					if ( noJit ) { Assert.Equal( (nuint)0, expected.JitSize ); }
					var actual = pattern.Match( subject.AsMemory(), PcreMatchPolicyConsumer.Policy( mask ), start ); Assert.True( actual.IsSuccess, actual.Diagnostic?.ToString() );
					var spans = Spans( actual.Match ); var mark = actual.Match is null ? "" : Hex( actual.Match.MarkName );
					if ( expected.Captures != spans || expected.Mark != mark || ( expected.Kind == "M" ) != ( actual.Match is not null ) ) {
						Assert.Fail( $"{source}/{options} [{String.Join( " ", Words( subject ).Select( u => u.ToString( "X4", CultureInfo.InvariantCulture ) ) )}] {start}/{defaults}/{mask}: {expected.Kind} {expected.Captures}|{expected.Mark} vs {spans}|{mark}" );
					}
					if ( actual.Match is { } match ) { Assert.Equal( pattern.CaptureInfo.CaptureCount + 1, match.Captures.Count ); Assert.Same( pattern.CaptureInfo, match.CaptureInfo ); }
				}
			}
		}
	}
	private static string NativeNames( PcreCaptureInfo info ) => String.Join( ";", info.Names.SelectMany( name => info.GetLookupGroupNumbers( name )
		.Select( number => String.Concat( Hex( name ), "=", number.ToString( CultureInfo.InvariantCulture ) ) ) ) );
	private static string CanonicalNativeNames( string table ) => String.Join( ";", table.Split( ';', StringSplitOptions.RemoveEmptyEntries )
		.OrderBy( entry => entry[..entry.IndexOf( '=', StringComparison.Ordinal )], StringComparer.Ordinal ) );
	private static string Hex( string value ) => String.Concat( value.Select( c => FormattableString.Invariant( $"{(int)c:X4}" ) ) );
	private static PcreCompiledWordPattern Compile( string source, PcreWordOptions options ) {
		var result = PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), options );
		Assert.True( result.IsSuccess, String.Concat( source, ": ", result.Diagnostic ) ); return result.Pattern!;
	}
	private static ushort[] Words( string source ) => source.Select( c => (ushort)c ).ToArray();
	private static string Spans( PcreWordMatch? match ) => match is null ? "" : String.Join( ",", match.Captures.Select( c => c is { } value
		? FormattableString.Invariant( $"{value.CodeUnitIndex}:{value.CodeUnitLength}" ) : "-" ) );
}
