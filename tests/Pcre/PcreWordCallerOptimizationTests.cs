using System.Globalization;
using System.Text;
using Icod.Expressions.PackageSmoke;
using Icod.Expressions.Pcre;
using Xunit;

namespace Icod.Expressions.Tests.Pcre;

public sealed class PcreWordCallerOptimizationTests {
	[Theory]
	[InlineData( 0, @"(?=(A\K))A?", "A", 4 )]
	[InlineData( 1, @"(?=(A\K))A?", "A", 4 )]
	[InlineData( 0, "(*COMMIT)(a)", "ba", 0 )]
	[InlineData( 2, "(*COMMIT)(a)", "ba", 0 )]
	[InlineData( 0, "(?s).*?(*ACCEPT)", "ba", 2 )]
	[InlineData( 4, "(?s).*?(*ACCEPT)", "ba", 2 )]
	public void CallerFlagsReachTheExistingNativeOptimizationControls( int flags, string source, string subject, int mask ) {
		var o = Options( flags ) with { AllowLookaroundBackslashK = true };
		var native = PcreNative16Oracle.ExecuteSequencePolicies( Words( source ), Words( subject ), false, 0,
			allowLookaroundBackslashK: true, noAutoPossess: o.NoAutoPossess, noStartOptimize: o.NoStartOptimize, noDotStarAnchor: o.NoDotStarAnchor )[mask];
		var actual = Compile( source, o ).Match( subject.AsMemory(), PcreMatchPolicyConsumer.Policy( mask ) );
		Assert.True( actual.IsSuccess ); Assert.Equal( native.Captures, Spans( actual.Match ) );
	}

	public static IEnumerable<object[]> SearchCases() {
		var bodies = new (string Source, string Subject)[] {
			(@"(?=(A\K))A?", "A"), (@"(?=(A\K))(A?)", "A"), (@"(?=(😀\K))😀?", "😀"),
			(@"(?=(A\K))A??", "A"), (@"(?=(A\K))A?+", "A"), (@"(?=(A\K))[AB]{0,2}", "A"),
			("(*COMMIT)(a)", "ba"), ("a(*COMMIT)b|ac", "zabac"), ("(*COMMIT:N)(a)", "ba"),
			("a+(*PRUNE)b|(a)", "aa"), (@"a+\K(*PRUNE)b|(a)", "aa"), ("(?:a+(*PRUNE)b|(a))", "aaa"),
			("(?s).*?(*ACCEPT)", "ba"), ("(?s)(.*?)(*ACCEPT:N)", "ba"), ("(?s).*?(*COMMIT)a", "ba"),
			(@"[\s\S]*?(*ACCEPT)", "ba"), (@"(?s)(.*?)\1(*ACCEPT)", "ba"), (@"(?s)\G.*?(*ACCEPT)", "ba"),
			(@"(*CRLF)([\t-\f])", "\r\n"), (@"(*ANYCRLF)(?m)^\n", "\r\na"), (@"(*CRLF)(.a)", "\r\na"),
			(@"a(*MARK:M)(*SKIP:M)X|(b)", "ab"), (@"(a)(*SKIP:missing)X|(ab)", "ab"),
			(@"(?(DEFINE)(?<x>a))(?&x)(b)", "zab"), (@"(?<x>a)\k<x>", "zaa"),
			(@"(?<=é)(?<x>a)", "éa"), (@"\G(\X*)\X\z", "a\u0301b\u0308c"), (@"(*sr:(\p{L}+))", "βγ"),
			(@"(?[[a]|[b]])+", "zab"), (@"(?i)(k)", "KK"), ("(?<p>a(?&p)?b)", "zaabb"),
			(@"(?m).*?b", "a\nb"), (@"(?<x>é)\R😀\K字", "é\n😀字"), (@"(?*(?<x>a+))a", "aa")
		};
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var flags in Enumerable.Range( 0, 8 ) ) {
				foreach ( var noJit in new[] { false, true } ) {
					foreach ( var item in bodies ) { yield return new object[] { String.Concat( noJit ? "(*NO_JIT)" : "", item.Source ), item.Subject, utf, flags }; }
				}
			}
		}
	}
	[Theory]
	[MemberData( nameof( SearchCases ) )]
	public void EveryFlagCombinationPreservesNativeCandidatesCapturesAndCuts( string source, string subject, bool utf, int flags ) =>
		CompareNative( source, subject, Options( flags ) with { Utf16 = utf, AllowLookaroundBackslashK = true } );

	public static IEnumerable<object[]> SourceCases() {
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var flags in Enumerable.Range( 0, 8 ) ) {
				foreach ( var sourceFlags in Enumerable.Range( 0, 8 ) ) {
					foreach ( var item in new[] { (@"(?^)(?=(A\K))A?", "A"), ("(*COMMIT)(a)", "ba"), ("(?s).*?(*ACCEPT)", "ba"), (@"(*ANYCRLF)(?m)^\n", "\r\na") } ) {
						yield return new object[] { String.Concat( SourceOptions( sourceFlags ), "(*UTF16)(*UCP)(*NO_JIT)", SourceOptions( sourceFlags ), item.Item1 ), item.Item2, utf, flags };
					}
				}
			}
		}
	}
	[Theory]
	[MemberData( nameof( SourceCases ) )]
	public void SourceControlsAccumulateIdempotentlyAndSurviveReset( string source, string subject, bool utf, int flags ) =>
		CompareNative( source, subject, Options( flags ) with { Utf16 = utf, AllowLookaroundBackslashK = true } );

	public static IEnumerable<object[]> FirstLineCases() {
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var flags in Enumerable.Range( 0, 8 ) ) {
				foreach ( var firstLine in new[] { false, true } ) {
					foreach ( var noJit in new[] { false, true } ) {
						foreach ( var item in new[] {
							(@"a\R(*SKIP)b|c", "a\nc"), (@"a\R(*MARK:N)(*SKIP:N)b|c", "a\nc"),
							(@"(?(?=a)a\R(*SKIP)b|c)", "a\nc"), (@"a\R(*SKIP)b|c", "a\nxc"),
							(@"(*MARK:N)a\R(*SKIP:N)b|c", "a\nx\nc"), (@"a\R(*SKIP:missing)b|c", "a\nc"),
							(@"(*ANYCRLF)a\R(*SKIP)b|c", "a\r\nc"), (@"a\R(*SKIP)b|\p{L}", "a\nc"),
							(@"(?s)(?<x>a.*b)\K", "a\nb"), (@"(*COMMIT)(?<x>b)", "a\nb"),
							(@"(?m).*?b", "a\nb"), (@"(*UTF16)(?<x>é)\R😀\K字", "é\n😀字")
						} ) { yield return new object[] { String.Concat( noJit ? "(*NO_JIT)" : "", item.Item1 ), item.Item2, utf, flags, firstLine }; }
					}
				}
			}
		}
	}
	[Theory]
	[MemberData( nameof( FirstLineCases ) )]
	public void OptimizationFlagsComposeWithFirstLineAndSkipWindows( string source, string subject, bool utf, int flags, bool firstLine ) =>
		CompareNative( source, subject, Options( flags ) with { Utf16 = utf, FirstLine = firstLine } );

	public static IEnumerable<object[]> LiteralCases() {
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var disabled in new[] { false, true } ) {
				foreach ( var firstLine in new[] { false, true } ) {
					foreach ( var caseless in new[] { false, true } ) {
						foreach ( var item in new[] { ("b", "B\nb"), ("é", "É\né"), ("", "a\nb"), ("", ""), ("b", ""), ("a\nb", "a\nb"),
							("😀", "a\n😀"), ("$", "a\n$"), ("(*NO_START_OPT)", "(*NO_START_OPT)"), ("(*UTF16)", "(*UTF16)"), ("\0", "a\0b"), ("b", "b\n") } ) {
							yield return new object[] { item.Item1, item.Item2, utf, disabled, firstLine, caseless };
						}
					}
				}
			}
		}
	}
	[Theory]
	[MemberData( nameof( LiteralCases ) )]
	public void LiteralEntryAcceptsNoStartOptimizeAndPreservesCasingAndWindows( string source, string subject, bool utf, bool disabled, bool firstLine, bool caseless ) =>
		CompareNative( source, subject, new() { Utf16 = utf, NoStartOptimize = disabled, FirstLine = firstLine, Caseless = caseless }, literal: true );

	public static IEnumerable<object[]> CompositionCases() {
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var flags in Enumerable.Range( 0, 8 ) ) {
				foreach ( var noJit in new[] { false, true } ) {
					foreach ( var earlier in new[] { 0, 1, 2, 4, 8, 16, 32, 64, 128, 256, 512, 1023 } ) { yield return new object[] { utf, flags, noJit, earlier }; }
				}
			}
		}
	}
	[Theory]
	[MemberData( nameof( CompositionCases ) )]
	public void OptimizationFlagsRetainEarlierCallerInitialization( bool utf, int flags, bool noJit, int earlier ) =>
		CompareNative( String.Concat( noJit ? "(*NO_JIT)" : "", @"(?J)(?<x> ^ [ a \t]* $ ) | ( . + ? ) | (?<x> b )? \k<x>" ), "a\nbb\n😀",
			Earlier( Options( flags ), earlier ) with { Utf16 = utf, FirstLine = true } );

	[Fact]
	public void NativeFlagsRemainIndependentInPerStartAndBatchProtocols() {
		foreach ( var flags in Enumerable.Range( 0, 8 ) ) {
			foreach ( var utf in new[] { false, true } ) {
				var o = Options( flags ); const string source = "(*COMMIT)(a)"; const string subject = "ba";
				foreach ( var defaults in new[] { 0, 1, 2, 63 } ) {
					var batch = PcreNative16Oracle.ExecuteSequenceStartPolicies( Words( source ), Words( subject ), utf, defaults,
						noAutoPossess: o.NoAutoPossess, noStartOptimize: o.NoStartOptimize, noDotStarAnchor: o.NoDotStarAnchor );
					Assert.Equal( FlagBits( flags ), batch[0].Options & 0x1c000u );
					for ( var start = 0; start <= subject.Length; start++ ) {
						var row = PcreNative16Oracle.ExecuteSequencePolicies( Words( source ), Words( subject ), utf, (uint)start, defaults,
							noAutoPossess: o.NoAutoPossess, noStartOptimize: o.NoStartOptimize, noDotStarAnchor: o.NoDotStarAnchor );
						for ( var mask = 0; mask < 64; mask++ ) {
							var single = PcreNative16Oracle.ExecuteSequence( Words( source ), Words( subject ), utf, (uint)start, defaults, mask,
								noAutoPossess: o.NoAutoPossess, noStartOptimize: o.NoStartOptimize, noDotStarAnchor: o.NoDotStarAnchor );
							EqualProtocol( single, row[mask] ); EqualProtocol( single, batch[start * 64 + mask] );
						}
					}
				}
			}
		}
		foreach ( var disabled in new[] { false, true } ) {
			var batch = PcreNative16Oracle.ExecuteLiteralStartPolicies( Words( "b" ), Words( "B\nb" ), true, firstLine: true, caseless: true, noStartOptimize: disabled );
			for ( var start = 0; start < 4; start++ ) {
				var row = PcreNative16Oracle.ExecuteLiteralPolicies( Words( "b" ), Words( "B\nb" ), true, (uint)start, firstLine: true, caseless: true, noStartOptimize: disabled );
				for ( var mask = 0; mask < 64; mask++ ) {
					EqualProtocol( row[mask], batch[start * 64 + mask] );
					EqualProtocol( row[mask], PcreNative16Oracle.ExecuteLiteral( Words( "b" ), Words( "B\nb" ), true, (uint)start, mask: mask, firstLine: true, caseless: true, noStartOptimize: disabled ) );
				}
			}
			Assert.Equal( disabled, ( batch[0].Options & 0x10000u ) != 0 );
		}
	}

	[Fact]
	public void LiteralConflictsRetainNativeDiagnosticAndValidationPriority() {
		foreach ( var firstLine in new[] { false, true } ) {
			foreach ( var noStart in new[] { false, true } ) {
				foreach ( var bits in Enumerable.Range( 1, 4095 ) ) {
					var o = Earlier( Options( ( ( bits & 1024 ) != 0 ? 1 : 0 ) | ( ( bits & 2048 ) != 0 ? 4 : 0 ) ), bits ) with { Utf16 = true, NoStartOptimize = noStart, FirstLine = firstLine };
					var native = PcreNative16Oracle.ExecuteLiteral( [0xd800], [], true, 0, dotAll: o.DotAll, multiline: o.Multiline, noAutoCapture: o.NoAutoCapture,
						ungreedy: o.Ungreedy, extended: o.Extended, extendedMore: o.ExtendedMore, duplicateNames: o.DuplicateNames, matchUnsetBackreference: o.MatchUnsetBackreference,
						dollarEndOnly: o.DollarEndOnly, altCircumflex: o.AltCircumflex, firstLine: firstLine, noAutoPossess: o.NoAutoPossess, noStartOptimize: noStart, noDotStarAnchor: o.NoDotStarAnchor );
					Assert.Equal( "E", native.Kind ); Assert.Equal( 192, native.ErrorCode ); Assert.Equal( 0u, native.ErrorOffset );
					Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidSyntax, 0 ), PcreWordLiteralCompiler.CompileLiteral( "\ud800".AsMemory(), o with { MaxPatternLength = 0 } ).Diagnostic );
					Assert.Equal( PcreWordDiagnosticCode.InvalidWorkLimit, PcreWordLiteralCompiler.CompileLiteral( "\ud800".AsMemory(), o with { MatchWorkLimit = 0 } ).Diagnostic?.Code );
					using var cancel = new CancellationTokenSource(); cancel.Cancel();
					Assert.Throws<OperationCanceledException>( () => PcreWordLiteralCompiler.CompileLiteral( "\ud800".AsMemory(), o, cancel.Token ) );
				}
			}
		}
	}

	[Theory]
	[InlineData( "(*COMMIT)(a)", "ba", 0, false )]
	[InlineData( "a+(*PRUNE)b|(a)", "aa", 0, false )]
	[InlineData( "(?s).*?a", "ba", 0, false )]
	[InlineData( @"a\R(*SKIP)b|c", "a\nc", 0, false )]
	[InlineData( "b", "a\nb", 2, false )]
	[InlineData( "b", "B\nb", 0, true )]
	public void CallerOptimizationHasExactWorkCancellationAndReuse( string source, string subject, int start, bool literal ) {
		foreach ( var flags in literal ? new[] { 0, 2 } : Enumerable.Range( 0, 8 ) ) {
			foreach ( var utf in new[] { false, true } ) {
				var trace = new List<int>(); var o = Options( flags ) with { Utf16 = utf, FirstLine = true, Caseless = true, WorkObserver = trace.Add };
				var observed = Compile( source, o, literal ).Match( subject.AsMemory(), start ); Assert.True( observed.IsSuccess ); Assert.Equal( Enumerable.Range( 1, trace.Count ), trace );
				foreach ( var observer in new Action<int>?[] { null, _ => { } } ) {
					var exact = Compile( source, o with { WorkObserver = observer, MatchWorkLimit = trace.Count }, literal ).Match( subject.AsMemory(), start );
					Assert.True( exact.IsSuccess ); Assert.Equal( Spans( observed.Match ), Spans( exact.Match ) );
					Assert.Equal( PcreWordDiagnosticCode.MatchWorkLimitExceeded, Compile( source, o with { WorkObserver = observer, MatchWorkLimit = trace.Count - 1 }, literal ).Match( subject.AsMemory(), start ).Diagnostic?.Code );
				}
				for ( var stop = 1; stop <= trace.Count; stop++ ) {
					using var cancel = new CancellationTokenSource(); var at = stop;
					var pattern = Compile( source, o with { WorkObserver = step => { if ( step == at ) { cancel.Cancel(); } } }, literal );
					Assert.Throws<OperationCanceledException>( () => pattern.Match( subject.AsMemory(), start, cancel.Token ) );
					Assert.Equal( Spans( observed.Match ), Spans( pattern.Match( subject.AsMemory(), start ).Match ) );
				}
			}
		}
	}

	[Fact]
	public void OptimizationReadsAuthoritativeSubjectsAndRetainsStrictWindows() {
		foreach ( var flags in Enumerable.Range( 0, 8 ) ) {
			foreach ( var utf in new[] { false, true } ) {
				foreach ( var remove in new[] { false, true } ) {
					var buffer = ( remove ? "_a\nb_" : "_aXb_" ).ToCharArray();
					var result = Compile( "b", Options( flags ) with { Utf16 = utf, FirstLine = true, WorkObserver = step => { if ( step == 1 ) { buffer[2] = remove ? 'x' : '\n'; } } } ).Match( buffer.AsMemory( 1, 3 ) );
					Assert.True( result.IsSuccess ); Assert.Equal( remove ? "2:1" : "", Spans( result.Match ) );
				}
			}
			var o = Options( flags ) with { Utf16 = true, FirstLine = true, ExtendedMore = true };
			foreach ( var source in new[] { "b\ud800", "b(?#\udfff)", "b#\ud800", "b(?:\ud800){0}", "b(*ACCEPT)\udfff" } ) {
				Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidUtf16Pattern, source.IndexOfAny( ['\ud800', '\udfff'] ) ), PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), o ).Diagnostic );
				Assert.Equal( "E", PcreNative16Oracle.ExecuteSequence( Words( source ), [], true, 0, extendedMore: true, noAutoPossess: o.NoAutoPossess, noStartOptimize: o.NoStartOptimize, noDotStarAnchor: o.NoDotStarAnchor ).Kind );
			}
			var pattern = Compile( "b", o );
			Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidUtf16Subject, 2 ), pattern.Match( "a\n\udfff".AsMemory() ).Diagnostic );
			Assert.Equal( "X", PcreNative16Oracle.ExecuteSequence( Words( "b" ), [0x61, 0xa, 0xdfff], true, 0, firstLine: true, noAutoPossess: o.NoAutoPossess, noStartOptimize: o.NoStartOptimize, noDotStarAnchor: o.NoDotStarAnchor ).Kind );
			Assert.Equal( "1:1", Spans( pattern.Match( "\ud800b".AsMemory(), 1 ).Match ) ); Assert.Equal( "1:1", Spans( pattern.Match( "\ud800ab\udfff".AsMemory( 1, 2 ) ).Match ) );
			foreach ( var start in new[] { -1, 1, 3 } ) { Assert.Equal( PcreWordDiagnosticCode.InvalidStartOffset, pattern.Match( "😀".AsMemory(), start ).Diagnostic?.Code ); }
			using var cancel = new CancellationTokenSource(); cancel.Cancel(); Assert.Throws<OperationCanceledException>( () => pattern.Match( "😀".AsMemory(), -1, cancel.Token ) );
		}
	}

	[Fact]
	public async Task OptimizationRetainsOwnedSourceMetadataAndConcurrentReuse() {
		foreach ( var flags in Enumerable.Range( 0, 8 ) ) {
			const string source = "(*UTF16)(*MARK:N)(?<x>b)"; var sourceBuffer = String.Concat( "\ud800", source, "\udfff" ).ToCharArray();
			var o = Options( flags ) with { FirstLine = true, Caseless = true }; var result = PcreWordSequenceCompiler.CompileSequence( sourceBuffer.AsMemory( 1, source.Length ), o ); Assert.True( result.IsSuccess );
			Array.Fill( sourceBuffer, 'z' ); var pattern = result.Pattern!; var subject = "\ud800a\nB\udfff".ToCharArray();
			var saved = pattern.Match( subject.AsMemory( 1, 3 ), 2 ).Match; Assert.NotNull( saved ); Array.Fill( subject, 'z' );
			var matches = await Task.WhenAll( Enumerable.Range( 0, 16 ).Select( n => Task.Run( () => pattern.Match( ( n % 2 == 0 ? "a\nb" : "a\nB" ).AsMemory(), n % 3 == 0 ? 0 : 2 ) ) ) );
			for ( var n = 0; n < matches.Length; n++ ) { Assert.True( matches[n].IsSuccess ); Assert.Equal( n % 3 == 0 ? "" : "2:1,2:1", Spans( matches[n].Match ) ); }
			Assert.Equal( "2:1,2:1", Spans( saved ) ); Assert.Equal( "N", saved.MarkName ); Assert.Equal( new[] { "x" }, saved.CaptureInfo.Names ); Assert.False( o.Utf16 );
		}
	}

	[Fact]
	public void OptimizationRetainsIndependentWidthCoordinatesAndAdmissionLimits() {
		foreach ( var flags in Enumerable.Range( 0, 8 ) ) {
			var o = Options( flags ) with { Utf16 = true, FirstLine = true }; const string source = @"(?<x>é)\R😀\K字"; const string subject = "é\n😀字";
			var bytes = Encoding.UTF8.GetBytes( subject ); var byteResult = PcreByteCompiler.Compile( Encoding.UTF8.GetBytes( source ), new() { Utf8 = true, FirstLine = true, NoAutoPossess = o.NoAutoPossess, NoStartOptimize = o.NoStartOptimize, NoDotStarAnchor = o.NoDotStarAnchor } );
			Assert.True( byteResult.IsSuccess ); var byteMatch = byteResult.Pattern!.Match( bytes ); var wordMatch = Compile( source, o ).Match( subject.AsMemory() );
			Assert.True( byteMatch.IsSuccess ); Assert.True( wordMatch.IsSuccess ); Assert.NotNull( byteMatch.Match ); Assert.NotNull( wordMatch.Match );
			var spans = String.Join( ",", byteMatch.Match.Captures.Select( c => c is { } v ? FormattableString.Invariant( $"{v.ByteIndex}:{v.ByteLength}" ) : "-" ) );
			var map = new PcreDualWidthCoordinates( bytes, subject ); Assert.Equal( map.ByteCaptures( spans ), map.WordCaptures( Spans( wordMatch.Match ) ) );
			Assert.Equal( PcreWordDiagnosticCode.PatternLengthLimitExceeded, PcreWordSequenceCompiler.CompileSequence( new string( 'a', 4097 ).AsMemory(), o ).Diagnostic?.Code );
			Assert.Equal( PcreWordDiagnosticCode.UnsupportedSyntax, PcreWordSequenceCompiler.CompileSequence( "(a){65}".AsMemory(), o ).Diagnostic?.Code );
			foreach ( var rejected in new[] { @"(*UTF16)\C", "(*LIMIT_MATCH=1000000)a", "(*LIMIT_DEPTH=1000)a", "(*LIMIT_HEAP=1000)a", "(*TURKISH_CASING)a", "(*COMMIT:N)(?=a).", @"\A(?(DEFINE)(?<x>(a)(*ACCEPT:N)b))(?&x(2))\2" } ) {
				Assert.Equal( PcreWordDiagnosticCode.UnsupportedSyntax, PcreWordSequenceCompiler.CompileSequence( rejected.AsMemory(), o ).Diagnostic?.Code );
			}
			if ( !o.NoStartOptimize && !o.NoDotStarAnchor ) { Assert.Equal( PcreWordDiagnosticCode.UnsupportedSyntax, PcreWordSequenceCompiler.CompileSequence( ".*?(*ACCEPT)".AsMemory(), o with { Policy = new() { EndAnchored = true } } ).Diagnostic?.Code ); }
		}
	}

	private static PcreWordOptions Options( int flags ) => new() { NoAutoPossess = ( flags & 1 ) != 0, NoStartOptimize = ( flags & 2 ) != 0, NoDotStarAnchor = ( flags & 4 ) != 0 };
	private static uint FlagBits( int flags ) => ( ( flags & 1 ) != 0 ? 0x4000u : 0u ) | ( ( flags & 2 ) != 0 ? 0x10000u : 0u ) | ( ( flags & 4 ) != 0 ? 0x8000u : 0u );
	private static string SourceOptions( int flags ) => String.Concat( ( flags & 1 ) != 0 ? "(*NO_AUTO_POSSESS)" : "", ( flags & 2 ) != 0 ? "(*NO_START_OPT)" : "", ( flags & 4 ) != 0 ? "(*NO_DOTSTAR_ANCHOR)" : "" );
	private static PcreWordOptions Earlier( PcreWordOptions options, int flags ) => options with {
		DotAll = ( flags & 1 ) != 0, Multiline = ( flags & 2 ) != 0, NoAutoCapture = ( flags & 4 ) != 0, Ungreedy = ( flags & 8 ) != 0,
		Extended = ( flags & 16 ) != 0, ExtendedMore = ( flags & 32 ) != 0, DuplicateNames = ( flags & 64 ) != 0, MatchUnsetBackreference = ( flags & 128 ) != 0,
		DollarEndOnly = ( flags & 256 ) != 0, AltCircumflex = ( flags & 512 ) != 0
	};
	private static PcreCompiledWordPattern Compile( string source, PcreWordOptions options, bool literal = false ) {
		var result = literal ? PcreWordLiteralCompiler.CompileLiteral( source.AsMemory(), options ) : PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), options );
		Assert.True( result.IsSuccess, String.Concat( source, ": ", result.Diagnostic ) ); return result.Pattern!;
	}
	private static void EqualProtocol( PcreNative16Protocol expected, PcreNative16Protocol actual ) =>
		Assert.Equal( (expected.Kind, expected.ErrorCode, expected.ErrorOffset, expected.Captures, expected.Mark, expected.Names, expected.Options),
			(actual.Kind, actual.ErrorCode, actual.ErrorOffset, actual.Captures, actual.Mark, actual.Names, actual.Options) );
	private static void CompareNative( string source, string subject, PcreWordOptions options, bool literal = false ) {
		foreach ( var defaults in new[] { 0, 1, 2, 4, 8, 16, 32, 63 } ) {
			var configured = options with { Policy = PcreMatchPolicyConsumer.Policy( defaults ) };
			var compiled = literal ? PcreWordLiteralCompiler.CompileLiteral( source.AsMemory(), configured ) : PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), configured );
			Assert.True( compiled.IsSuccess, String.Concat( source, ": ", compiled.Diagnostic ) ); var pattern = compiled.Pattern!;
			var equivalent = literal ? null : Compile( String.Concat( SourceOptions( ( options.NoAutoPossess ? 1 : 0 ) | ( options.NoStartOptimize ? 2 : 0 ) | ( options.NoDotStarAnchor ? 4 : 0 ) ), source ), configured with { NoAutoPossess = false, NoStartOptimize = false, NoDotStarAnchor = false } );
			var native = literal ? PcreNative16Oracle.ExecuteLiteralStartPolicies( Words( source ), Words( subject ), options.Utf16, defaults, options.FirstLine, options.Caseless, options.NoAutoPossess, options.NoStartOptimize, options.NoDotStarAnchor )
				: PcreNative16Oracle.ExecuteSequenceStartPolicies( Words( source ), Words( subject ), options.Utf16, defaults, options.Ucp,
					options.AllowLookaroundBackslashK, options.DotAll, options.Multiline, options.NoAutoCapture, options.Ungreedy, options.Extended, options.ExtendedMore,
					options.AltExtendedClass, options.DuplicateNames, options.MatchUnsetBackreference, options.DollarEndOnly, options.AltCircumflex, options.FirstLine, options.Caseless, options.NoAutoPossess, options.NoStartOptimize, options.NoDotStarAnchor );
			Assert.Equal( NativeNames( pattern.CaptureInfo ), CanonicalNativeNames( native[0].Names ) );
			for ( var start = 0; start <= subject.Length; start++ ) {
				if ( ( options.Utf16 || !literal && source.Contains( "(*UTF16)", StringComparison.Ordinal ) ) && start < subject.Length && Char.IsLowSurrogate( subject[start] ) ) { continue; }
				for ( var mask = 0; mask < 64; mask++ ) {
					var expected = native[start * 64 + mask]; if ( expected.Kind is not ( "M" or "N" ) ) { Assert.Fail( $"{source}: {expected}" ); }
					if ( source.Contains( "(*NO_JIT)", StringComparison.Ordinal ) && !literal ) { Assert.Equal( (nuint)0, expected.JitSize ); }
					var actual = pattern.Match( subject.AsMemory(), PcreMatchPolicyConsumer.Policy( mask ), start ); Assert.True( actual.IsSuccess, actual.Diagnostic?.ToString() );
					var spans = Spans( actual.Match ); var mark = actual.Match is null ? "" : Hex( actual.Match.MarkName );
					if ( expected.Captures != spans || expected.Mark != mark || ( expected.Kind == "M" ) != ( actual.Match is not null ) ) {
						Assert.Fail( $"{source}/{options} [{String.Join( " ", Words( subject ).Select( u => u.ToString( "X4", CultureInfo.InvariantCulture ) ) )}] {start}/{defaults}/{mask}: {expected.Kind} {expected.Captures}|{expected.Mark} vs {spans}|{mark}" );
					}
					if ( equivalent is not null ) { var other = equivalent.Match( subject.AsMemory(), PcreMatchPolicyConsumer.Policy( mask ), start ); Assert.True( other.IsSuccess ); Assert.Equal( spans, Spans( other.Match ) ); Assert.Equal( actual.Match?.MarkName, other.Match?.MarkName ); }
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
	private static ushort[] Words( string value ) => value.Select( c => (ushort)c ).ToArray();
	private static string Spans( PcreWordMatch? match ) => match is null ? "" : String.Join( ",", match.Captures.Select( c => c is { } value
		? FormattableString.Invariant( $"{value.CodeUnitIndex}:{value.CodeUnitLength}" ) : "-" ) );
}
