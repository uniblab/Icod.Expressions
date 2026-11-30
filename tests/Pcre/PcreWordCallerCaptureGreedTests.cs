using System.Globalization;
using System.Text;
using Icod.Expressions.PackageSmoke;
using Icod.Expressions.Pcre;
using Xunit;

namespace Icod.Expressions.Tests.Pcre;

public sealed class PcreWordCallerCaptureGreedTests {
	[Theory]
	[InlineData( "(a)(?<x>b)", "ab", true, false )]
	[InlineData( "(a+)", "aaa", false, true )]
	[InlineData( "(a+?)", "aaa", false, true )]
	[InlineData( "(?-n:(a))", "a", true, false )]
	public void CallerCaptureAndRepeatDefaultsAgreeWithNative( string source, string subject, bool noAutoCapture, bool ungreedy ) =>
		CompareNative( source, subject, false, false, noAutoCapture, ungreedy );

	[Theory]
	[InlineData( 1 )]
	[InlineData( 2 )]
	[InlineData( 3 )]
	public void LiteralEntryRejectsNativeCaptureAndGreedFlags( int flags ) {
		foreach ( var utf in new[] { false, true } ) {
			var native = PcreNative16Oracle.ExecuteLiteral( Words( "a" ), [], utf, 0,
				noAutoCapture: ( flags & 1 ) != 0, ungreedy: ( flags & 2 ) != 0 );
			Assert.Equal( "E", native.Kind ); Assert.Equal( 192, native.ErrorCode ); Assert.Equal( 0u, native.ErrorOffset );
			Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidSyntax, 0 ),
				PcreWordLiteralCompiler.CompileLiteral( "a".AsMemory(), new() { Utf16 = utf, NoAutoCapture = ( flags & 1 ) != 0, Ungreedy = ( flags & 2 ) != 0 } ).Diagnostic );
		}
	}

	public static IEnumerable<object[]> BoundaryCases() {
		foreach ( var newline in new[] { "(*LF)", "(*CR)", "(*NUL)", "(*CRLF)", "(*ANYCRLF)", "(*ANY)" } ) {
			foreach ( var utf in new[] { false, true } ) {
				foreach ( var ucp in new[] { false, true } ) {
					foreach ( var flags in new[] { 0, 1, 2, 3 } ) {
						foreach ( var dispatch in new[] { "", "(*NO_JIT)" } ) {
							yield return new object[] { String.Concat( newline, dispatch, "(.)+(?<x>.)?" ),
								String.Concat( "\0a\r\n\n\u0085\u2028\u2029😀z", utf ? "" : "\ud800_\udfff" ), utf, ucp,
								( flags & 1 ) != 0, ( flags & 2 ) != 0, dispatch.Length > 0 };
						}
					}
				}
			}
		}
	}

	[Theory]
	[MemberData( nameof( BoundaryCases ) )]
	public void CaptureAndRepeatDefaultsPreserveNativeWidthAndNewlineBoundaries( string source, string subject, bool utf, bool ucp,
		bool noAutoCapture, bool ungreedy, bool noJit ) => CompareNative( source, subject, utf, ucp, noAutoCapture, ungreedy, noJit: noJit );

	public static IEnumerable<object[]> FlowCases() {
		var bodies = new (string Source, string Subject)[] {
			("(a+)(?<x>a?)", "aaa"), ("(a+?)(?<x>a?)", "aaa"), ("(a++)(?<x>a?)", "aaa"),
			("(a{1,3})(?<x>a?)", "aaa"), ("(a{1,3}?)(?<x>a?)", "aaa"), ("(a{1,3}+)(?<x>a?)", "aaa"),
			(@"(a)(?<x>b)\k<x>", "abb"), (@"(a)(?<x>b)\1", "abaabb"),
			("(?-n:(a))(?n:(b))(c)(?<x>d)", "abcd"), ("(?n)(a)(?<x>b)", "ab"), ("(?-n)(a)(?<x>b)", "ab"),
			("(?U)(a+)(?<x>a?)", "aaa"), ("(?-U)(a+)(?<x>a?)", "aaa"), ("(?^)(a+)(?<x>a?)", "aaa"),
			("(?=(a+))(?<x>a+)", "aaa"), (@"(?*(a+))(?<x>a+)\k<x>", "aaaa"), ("(?<=(a))(?<x>b+)", "abbb"),
			("(?(DEFINE)(?<part>(a)+))(?&part)(?<x>b)", "aab"), ("(a)?(?<x>b)(?(1)c|d)", "abcbd"),
			("(?|(?<x>a+)|(?<x>b+))", "aaa"), ("(?>(a+))(?<x>a)", "aaa"),
			("(a+)(?<x>a?)(*ACCEPT:N)", "aaa"), ("(a+)(*COMMIT)(?<x>a)", "aaa"),
			(@"(*NO_AUTO_POSSESS)(?=(?<x>a+\K))a?", "aaa"), ("(*UTF16)((?<x>.)+)", "😀a"),
			("(a+)(*PRUNE)(?<x>a)", "aaa")
		};
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var flags in new[] { 0, 1, 2, 3 } ) {
				foreach ( var prefix in new[] { "", "(*NO_JIT)", "(*NO_START_OPT)", "(*NO_DOTSTAR_ANCHOR)" } ) {
					foreach ( var body in bodies ) {
						yield return new object[] { String.Concat( prefix, body.Source ), body.Subject, utf, ( flags & 1 ) != 0, ( flags & 2 ) != 0,
							utf || body.Source.Contains( "(*UTF16)", StringComparison.Ordinal ), prefix.Contains( "(*NO_JIT)", StringComparison.Ordinal ) };
					}
				}
			}
		}
	}

	[Theory]
	[MemberData( nameof( FlowCases ) )]
	public void CallerDefaultsAndSourceScopesRetainNativeCaptureTransactions( string source, string subject, bool utf,
		bool noAutoCapture, bool ungreedy, bool strict, bool noJit ) =>
		CompareNative( source, subject, utf, false, noAutoCapture, ungreedy, strict, noJit, allowLookaroundBackslashK: true );

	public static IEnumerable<object[]> LazyRetryCases() {
		foreach ( var (source, unit, ungreedy) in new[] {
			("a+(*PRUNE)a", "a", true), ("a+?(*PRUNE)a", "a", false),
			("a+a?(*ACCEPT)", "a", true), ("a+?a??(*ACCEPT)", "a", false),
			("😀+(*PRUNE)😀", "😀", true), ("😀+😀?(*ACCEPT)", "😀", true)
		} ) {
			foreach ( var utf in new[] { false, true } ) {
				foreach ( var prefix in new[] { "", "(*NO_JIT)", "(*NO_START_OPT)", "(*NO_DOTSTAR_ANCHOR)", "(*NO_AUTO_POSSESS)" } ) {
					foreach ( var subject in new[] { String.Concat( unit, unit, unit ), String.Concat( "b", unit, unit, unit ), String.Concat( unit, unit, unit, "b", unit, unit ) } ) {
						yield return new object[] { String.Concat( prefix, source ), subject, utf, ungreedy, prefix == "(*NO_JIT)" };
					}
				}
			}
		}
	}

	[Theory]
	[MemberData( nameof( LazyRetryCases ) )]
	public void LeadingLazyLiteralRetriesPreserveNativeCandidateEndpoints( string source, string subject, bool utf, bool ungreedy, bool noJit ) =>
		CompareNative( source, subject, utf, false, false, ungreedy, noJit: noJit );

	public static IEnumerable<object[]> CombinedCases() {
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var flags in Enumerable.Range( 0, 16 ) ) {
				foreach ( var noJit in new[] { false, true } ) { yield return new object[] { utf, flags, noJit }; }
			}
		}
	}

	[Theory]
	[MemberData( nameof( CombinedCases ) )]
	public void AllFourCallerFlagsComposeWithoutChangingTheirRoles( bool utf, int flags, bool noJit ) =>
		CompareNative( String.Concat( noJit ? "(*NO_JIT)" : "", "(?<x>^.$)|(.)+" ), "a\n😀", utf, false,
			( flags & 1 ) != 0, ( flags & 2 ) != 0, noJit: noJit, dotAll: ( flags & 4 ) != 0, multiline: ( flags & 8 ) != 0 );

	[Fact]
	public void NativeBatchReceivesDirectCaptureAndGreedBits() {
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var flags in Enumerable.Range( 0, 16 ) ) {
				foreach ( var defaults in new[] { 0, 1, 2, 63 } ) {
					const string source = "((?<x>a+))"; const string subject = "aa\n";
					var batch = PcreNative16Oracle.ExecuteSequenceStartPolicies( Words( source ), Words( subject ), utf, defaults,
						dotAll: ( flags & 4 ) != 0, multiline: ( flags & 8 ) != 0, noAutoCapture: ( flags & 1 ) != 0, ungreedy: ( flags & 2 ) != 0 );
					for ( var start = 0; start <= subject.Length; start++ ) {
						var existing = PcreNative16Oracle.ExecuteSequencePolicies( Words( source ), Words( subject ), utf, (uint)start, defaults,
							dotAll: ( flags & 4 ) != 0, multiline: ( flags & 8 ) != 0, noAutoCapture: ( flags & 1 ) != 0, ungreedy: ( flags & 2 ) != 0 );
						for ( var mask = 0; mask < 64; mask++ ) {
							var expected = existing[mask]; var actual = batch[start * 64 + mask];
							Assert.Equal( (expected.Kind, expected.ErrorCode, expected.ErrorOffset, expected.Captures, expected.Mark, expected.Names, expected.Options),
								(actual.Kind, actual.ErrorCode, actual.ErrorOffset, actual.Captures, actual.Mark, actual.Names, actual.Options) );
							Assert.Equal( ( flags & 1 ) != 0, ( actual.Options & 0x2000 ) != 0 );
							Assert.Equal( ( flags & 2 ) != 0, ( actual.Options & 0x40000 ) != 0 );
							Assert.Equal( ( flags & 4 ) != 0, ( actual.Options & 0x20 ) != 0 );
							Assert.Equal( ( flags & 8 ) != 0, ( actual.Options & 0x400 ) != 0 );
						}
					}
				}
			}
		}
	}

	[Fact]
	public void NamedMetadataRemainsOwnedAndNumberedAfterAnonymousGroupsDisappear() {
		const string source = "(a)(?<x>b)(c)(?<y>d)";
		foreach ( var noAutoCapture in new[] { false, true } ) {
			var pattern = Compile( source, new() { NoAutoCapture = noAutoCapture, Ungreedy = true } );
			Assert.Equal( noAutoCapture ? 2 : 4, pattern.CaptureInfo.CaptureCount );
			Assert.Equal( new[] { "x", "y" }, pattern.CaptureInfo.Names );
			Assert.Equal( new[] { noAutoCapture ? 1 : 2 }, pattern.CaptureInfo.GetGroupNumbers( "x" ) );
			Assert.Equal( new[] { noAutoCapture ? 2 : 4 }, pattern.CaptureInfo.GetGroupNumbers( "y" ) );
			var match = pattern.Match( "abcd".AsMemory() ).Match; Assert.NotNull( match );
			Assert.Equal( new PcreWordCapture( 1, 1 ), match.GetCapture( "x" ) );
			Assert.Equal( new PcreWordCapture( 3, 1 ), match.GetCapture( "y" ) );
		}
	}

	[Theory]
	[InlineData( "(a)\\1", 3 )]
	[InlineData( "😀(a)\\1", 5 )]
	[InlineData( "(?<x>a)(b)\\2", 10 )]
	public void ReferencesToSuppressedSlotsRetainOriginalSyntaxDiagnostics( string source, int offset ) {
		var native = PcreNative16Oracle.ExecuteSequence( Words( source ), [], true, 0, noAutoCapture: true );
		Assert.Equal( "E", native.Kind );
		Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidSyntax, offset ),
			PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), new() { Utf16 = true, NoAutoCapture = true } ).Diagnostic );
		Assert.True( PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), new() { Utf16 = true } ).IsSuccess );
	}

	[Theory]
	[InlineData( 1 )]
	[InlineData( 2 )]
	[InlineData( 3 )]
	public void WholeSourceValidationPrecedesCaptureAndGreedParsing( int flags ) {
		var options = new PcreWordOptions { NoAutoCapture = ( flags & 1 ) != 0, Ungreedy = ( flags & 2 ) != 0 };
		const string header = "(*UTF16)(a+)(?<x>a?)";
		foreach ( var suffix in new[] { "\ud800(", "(?#\udfff)", "\\Q\ud800\\E", "(?:\ud800){0}", "(?(DEFINE)(?<y>\udfff))", "(*ACCEPT)\ud800" } ) {
			var source = String.Concat( header, suffix ); var offset = source.IndexOfAny( ['\ud800', '\udfff'] );
			var native = PcreNative16Oracle.ExecuteSequence( Words( source ), [], false, 0, noAutoCapture: options.NoAutoCapture, ungreedy: options.Ungreedy );
			Assert.Equal( "E", native.Kind ); Assert.Equal( (uint)offset, native.ErrorOffset );
			Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidUtf16Pattern, offset ),
				PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), options ).Diagnostic );
		}
		var invalid = String.Concat( header, "\ud800" ).AsMemory();
		Assert.Equal( PcreWordDiagnosticCode.InvalidWorkLimit,
			PcreWordSequenceCompiler.CompileSequence( invalid, options with { MatchWorkLimit = 0, MaxPatternLength = 0 } ).Diagnostic?.Code );
		Assert.Equal( PcreWordDiagnosticCode.PatternLengthLimitExceeded,
			PcreWordSequenceCompiler.CompileSequence( invalid, options with { MaxPatternLength = 0 } ).Diagnostic?.Code );
		using var cancellation = new CancellationTokenSource(); cancellation.Cancel();
		Assert.Throws<OperationCanceledException>( () => PcreWordSequenceCompiler.CompileSequence( invalid, options, cancellation.Token ) );
	}

	[Fact]
	public void LiteralConflictsComposeAndRetainValidationPriority() {
		foreach ( var flags in new[] { 1, 2, 3 } ) {
			foreach ( var earlier in new[] { 0, 1, 2, 3 } ) {
				var options = new PcreWordOptions { Utf16 = true, NoAutoCapture = ( flags & 1 ) != 0, Ungreedy = ( flags & 2 ) != 0,
					DotAll = ( earlier & 1 ) != 0, Multiline = ( earlier & 2 ) != 0 };
				var native = PcreNative16Oracle.ExecuteLiteral( [0xd800], [], true, 0, dotAll: options.DotAll, multiline: options.Multiline,
					noAutoCapture: options.NoAutoCapture, ungreedy: options.Ungreedy );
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

	[Fact]
	public void SuppressionChangesCaptureUseWithoutRaisingStructuralLimits() {
		var source = String.Concat( Enumerable.Repeat( "(a)", 257 ) );
		Assert.Equal( PcreWordDiagnosticCode.InvalidSyntax, PcreWordSequenceCompiler.CompileSequence( source.AsMemory() ).Diagnostic?.Code );
		var result = PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), new() { NoAutoCapture = true } ); Assert.True( result.IsSuccess );
		Assert.Equal( 0, result.Pattern!.CaptureInfo.CaptureCount );
		var native = PcreNative16Oracle.ExecuteSequence( Words( source ), Words( new string( 'a', 257 ) ), false, 0, noAutoCapture: true );
		Assert.Equal( "M", native.Kind ); Assert.Equal( native.Captures, Spans( result.Pattern.Match( new string( 'a', 257 ).AsMemory() ).Match ) );
		var named = String.Concat( Enumerable.Range( 0, 257 ).Select( n => FormattableString.Invariant( $"(?<n{n}>a)" ) ) );
		Assert.Equal( PcreWordDiagnosticCode.InvalidSyntax,
			PcreWordSequenceCompiler.CompileSequence( named.AsMemory(), new() { NoAutoCapture = true } ).Diagnostic?.Code );
		Assert.Equal( PcreWordDiagnosticCode.UnsupportedSyntax,
			PcreWordSequenceCompiler.CompileSequence( "(a){65}".AsMemory(), new() { NoAutoCapture = true, Ungreedy = true } ).Diagnostic?.Code );
	}

	[Theory]
	[InlineData( "(a+)(?<x>a?)", "aaa", 1, false )]
	[InlineData( "(?<x>a+)(a?)", "aaa", 2, false )]
	[InlineData( "(a+?)(?<x>a?)", "aaa", 3, false )]
	[InlineData( "(a+)(*PRUNE)(?<x>a)", "aaa", 3, true )]
	[InlineData( "(a+)(?<x>a?)(*ACCEPT:N)", "baaa", 2, true )]
	public void CallerDefaultsHaveExactWorkCancellationAndInlineEquivalentTraces( string source, string subject, int flags, bool endAnchored ) {
		var trace = new List<int>(); var options = new PcreWordOptions { NoAutoCapture = ( flags & 1 ) != 0, Ungreedy = ( flags & 2 ) != 0,
			Policy = new() { EndAnchored = endAnchored }, WorkObserver = trace.Add };
		var observed = Compile( source, options ).Match( subject.AsMemory() ); Assert.True( observed.IsSuccess );
		Assert.Equal( Enumerable.Range( 1, trace.Count ), trace );
		var inlineTrace = new List<int>(); var prefix = flags == 1 ? "(?n)" : flags == 2 ? "(?U)" : "(?nU)";
		var inline = Compile( String.Concat( prefix, source ), new() { WorkObserver = inlineTrace.Add, Policy = options.Policy } ).Match( subject.AsMemory() );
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
	public async Task EffectiveUtfModeRetainsCallerDefaultsAndOwnedNamedResults() {
		const string source = "(*UTF16)(*NO_AUTO_POSSESS)(*MARK:N)(.+?)(?<x>.+)";
		var buffer = String.Concat( "\ud800", source, "\udfff" ).ToCharArray();
		var options = new PcreWordOptions { NoAutoCapture = true, Ungreedy = true, DotAll = true, Multiline = true };
		var compiled = PcreWordSequenceCompiler.CompileSequence( buffer.AsMemory( 1, source.Length ), options ); Assert.True( compiled.IsSuccess ); Array.Fill( buffer, 'z' );
		Assert.Equal( 1, compiled.Pattern!.CaptureInfo.CaptureCount );
		var subject = "\ud800😀ab\udfff".ToCharArray(); var saved = compiled.Pattern.Match( subject.AsMemory( 1, 4 ) ).Match; Assert.NotNull( saved ); Array.Fill( subject, 'z' );
		var results = await Task.WhenAll( Enumerable.Range( 0, 32 ).Select( n => Task.Run( () => compiled.Pattern.Match( ( n % 2 == 0 ? "😀ab" : "a😀" ).AsMemory() ) ) ) );
		for ( var n = 0; n < results.Length; n++ ) {
			Assert.True( results[n].IsSuccess ); var match = results[n].Match; Assert.NotNull( match );
			var expected = n % 2 == 0 ? new PcreWordCapture( 3, 1 ) : new PcreWordCapture( 1, 2 );
			Assert.Equal( expected, match.GetCapture( "x" ) ); Assert.Equal( "N", match.MarkName );
		}
		Assert.Equal( "0:4,3:1", Spans( saved ) ); Assert.Equal( new PcreWordCapture( 3, 1 ), saved.GetCapture( "x" ) ); Assert.Equal( "N", saved.MarkName );
		Assert.False( options.Utf16 ); Assert.True( options.NoAutoCapture ); Assert.True( options.Ungreedy );
	}

	[Fact]
	public void CallerDefaultsDoNotSnapshotTheSubjectView() {
		var subject = "aX".ToCharArray();
		var pattern = Compile( "(a)(?<x>z)", new() { NoAutoCapture = true, Ungreedy = true,
			WorkObserver = step => { if ( step == 1 ) { subject[1] = 'z'; } } } );
		Assert.Equal( "0:2,1:1", Spans( pattern.Match( subject.AsMemory() ).Match ) );
	}

	[Theory]
	[InlineData( "(.)+(?<x>.)?", "é😀a", false )]
	[InlineData( @"(*NO_AUTO_POSSESS)(?=(?<x>.+\K)).?", "😀", true )]
	public void CaptureAndRepeatDefaultsRetainIndependentWidthCoordinates( string source, string subject, bool notEmpty ) {
		var bytes = Encoding.UTF8.GetBytes( subject ); var policy = new PcreMatchPolicy { NotEmpty = notEmpty };
		var byteResult = PcreByteCompiler.Compile( Encoding.UTF8.GetBytes( source ), new() {
			Utf8 = true, NoAutoCapture = true, Ungreedy = true, AllowLookaroundBackslashK = true
		} ); Assert.True( byteResult.IsSuccess );
		var byteMatch = byteResult.Pattern!.Match( bytes, policy );
		var wordMatch = Compile( source, new() { Utf16 = true, NoAutoCapture = true, Ungreedy = true, AllowLookaroundBackslashK = true } ).Match( subject.AsMemory(), policy );
		Assert.True( byteMatch.IsSuccess ); Assert.True( wordMatch.IsSuccess ); Assert.NotNull( byteMatch.Match ); Assert.NotNull( wordMatch.Match );
		var spans = String.Join( ",", byteMatch.Match.Captures.Select( c => c is { } value ? FormattableString.Invariant( $"{value.ByteIndex}:{value.ByteLength}" ) : "-" ) );
		var coordinates = new PcreDualWidthCoordinates( bytes, subject );
		Assert.Equal( coordinates.ByteCaptures( spans ), coordinates.WordCaptures( Spans( wordMatch.Match ) ) );
	}

	[Fact]
	public void CallerDefaultsPreserveIndependentExecutionGates() {
		foreach ( var source in new[] { @"(*UTF16)\C", "(*LIMIT_MATCH=1000000)a", "(*LIMIT_DEPTH=1000)a", "(*LIMIT_HEAP=1000)a",
			"(*TURKISH_CASING)a", "(*COMMIT:N)(?=a).", @"(?-n)\A(?(DEFINE)(?<x>(a)(*ACCEPT:N)b))(?&x(2))\2" } ) {
			Assert.Equal( PcreWordDiagnosticCode.UnsupportedSyntax,
				PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), new() { NoAutoCapture = true, Ungreedy = true } ).Diagnostic?.Code );
		}
		Assert.Equal( PcreWordDiagnosticCode.UnsupportedSyntax,
			PcreWordSequenceCompiler.CompileSequence( ".*?(*ACCEPT)".AsMemory(), new() {
				NoAutoCapture = true, Ungreedy = true, Policy = new() { EndAnchored = true }
			} ).Diagnostic?.Code );
	}

	[Fact]
	public void StrictSubjectWindowsAndCallerOffsetsRetainTheirPriority() {
		var pattern = Compile( "(a)?(?<x>.)+", new() { Utf16 = true, NoAutoCapture = true, Ungreedy = true } );
		Assert.Equal( "0:2,0:2", Spans( pattern.Match( "\ud800😀\udfff".AsMemory( 1, 2 ) ).Match ) );
		foreach ( var offset in new[] { -1, 1, 3 } ) { Assert.Equal( PcreWordDiagnosticCode.InvalidStartOffset, pattern.Match( "😀".AsMemory(), offset ).Diagnostic?.Code ); }
		Assert.Equal( PcreWordDiagnosticCode.InvalidUtf16Subject, pattern.Match( "\ud800".AsMemory() ).Diagnostic?.Code );
		using var cancellation = new CancellationTokenSource(); cancellation.Cancel();
		Assert.Throws<OperationCanceledException>( () => pattern.Match( "😀".AsMemory(), -1, cancellationToken: cancellation.Token ) );
	}

	private static PcreCompiledWordPattern Compile( string source, PcreWordOptions options ) {
		var result = PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), options );
		Assert.True( result.IsSuccess, String.Concat( source, ": ", result.Diagnostic ) ); return result.Pattern!;
	}

	private static void CompareNative( string source, string subject, bool utf, bool ucp, bool noAutoCapture, bool ungreedy,
		bool? effectiveUtf = null, bool noJit = false, bool allowLookaroundBackslashK = false, bool dotAll = false, bool multiline = false ) {
		foreach ( var defaults in new[] { 0, 1, 2, 4, 8, 16, 32, 63 } ) {
			var result = PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), new() {
				Utf16 = utf, Ucp = ucp, NoAutoCapture = noAutoCapture, Ungreedy = ungreedy, DotAll = dotAll, Multiline = multiline,
				Policy = PcreMatchPolicyConsumer.Policy( defaults ), AllowLookaroundBackslashK = allowLookaroundBackslashK
			} );
			Assert.True( result.IsSuccess, String.Concat( source, ": ", result.Diagnostic ) );
			var native = PcreNative16Oracle.ExecuteSequenceStartPolicies( Words( source ), Words( subject ), utf, defaults, ucp,
				allowLookaroundBackslashK, dotAll, multiline, noAutoCapture, ungreedy );
			Assert.Equal( NativeNames( result.Pattern!.CaptureInfo ), native[0].Names );
			for ( var start = 0; start <= subject.Length; start++ ) {
				if ( ( effectiveUtf ?? utf ) && start < subject.Length && Char.IsLowSurrogate( subject[start] ) ) { continue; }
				for ( var mask = 0; mask < 64; mask++ ) {
					var expected = native[start * 64 + mask];
					Assert.True( expected.Kind is "M" or "N", $"{source}: {expected}" );
					if ( noJit ) { Assert.Equal( (nuint)0, expected.JitSize ); }
					var actual = result.Pattern.Match( subject.AsMemory(), PcreMatchPolicyConsumer.Policy( mask ), start );
					Assert.True( actual.IsSuccess, actual.Diagnostic?.ToString() );
					var mark = actual.Match is null ? "" : Hex( actual.Match.MarkName );
					Assert.True( expected.Captures == Spans( actual.Match ) && expected.Mark == mark && ( expected.Kind == "M" ) == ( actual.Match is not null ),
						$"{source}/{utf}/{ucp}/{noAutoCapture}/{ungreedy}/{dotAll}/{multiline} [{String.Join( " ", Words( subject ).Select( u => u.ToString( "X4", CultureInfo.InvariantCulture ) ) )}] {start}/{defaults}/{mask}: {expected.Kind} {expected.Captures}|{expected.Mark} vs {Spans( actual.Match )}|{mark}" );
					if ( actual.Match is { } match ) {
						Assert.Equal( result.Pattern.CaptureInfo.CaptureCount + 1, match.Captures.Count );
						Assert.Same( result.Pattern.CaptureInfo, match.CaptureInfo );
					}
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
