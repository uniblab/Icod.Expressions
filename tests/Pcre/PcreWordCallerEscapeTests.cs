using System.Globalization;
using System.Text;
using Icod.Expressions.PackageSmoke;
using Icod.Expressions.Pcre;
using Xunit;

namespace Icod.Expressions.Tests.Pcre;

public sealed class PcreWordCallerEscapeTests {
	[Theory]
	[InlineData( @"\x41", "A", false, 0 )]
	[InlineData( @"\u0041", "A", false, 1 )]
	[InlineData( @"\u{41}", "A", false, 2 )]
	[InlineData( @"\u0100", "Ā", false, 1 )]
	[InlineData( @"\u{100}", "Ā", false, 2 )]
	[InlineData( @"\u0100", "Ā", true, 1 )]
	[InlineData( @"\u{1F600}", "😀", true, 2 )]
	[InlineData( @"\x{100}", "Ā", true, 0 )]
	[InlineData( "a", "a", false, 0 )]
	public void CallerEscapesUseTheNativeWidthAndGrammar( string source, string subject, bool utf, int flags ) {
		var o = Options( flags ) with { Utf16 = utf };
		var native = PcreNative16Oracle.ExecuteSequence( Words( source ), Words( subject ), utf, 0, altBsux: o.AltBsux, extraAltBsux: o.ExtraAltBsux );
		Assert.Equal( "M", native.Kind ); Assert.Equal( native.Captures, Spans( Compile( source, o ).Match( subject.AsMemory() ).Match ) );
	}
	public static IEnumerable<object[]> TokenCases() {
		var bodies = new (string Source, string Subject)[] {
			(@"\u0041", "zA"), (@"\u00411", "A1"), (@"\u00e9", "zé"), (@"\u0100", "Ā"), (@"\uFFFF", "\uffff"),
			(@"\u", "u"), (@"\u1", "u1"), (@"\u123", "u123"), (@"\u01GX", "u01GX"), (@"\U00000041", "U00000041"),
			(@"\x41", "A"), (@"\x4", "x4"), (@"\x", "x"), (@"\xG1", "xG1"), (@"\x{2}", "xx"),
			(@"\u{41}", "A"), (@"\u{2}", "uu"), (@"\u{00000000000000000041}", "A"), (@"\u{1G}", "u{1G}"),
			(@"\u{}*", "u{}}}"), (@"\u{{2}", "u{{"), (@"\u{*", "u{{"), (@"(?x)\u{ 41}", "u{41}"),
			(@"[\u0041-\u005A]+", "zAZ"), (@"[^\u0041]", "BA"), (@"[\u0100-\u0102]+", "ĀĂ"),
			(@"[\u{}]", "}"), (@"[\x4]", "x"), (@"\Q\u0041\E", @"\u0041"), (@"\u005Cu0041", @"\u0041"),
			(@"\x5Cu0041", @"\u0041"), (@"(?i)(?<x>\u00e9)", "É"), (@"(?^)(?<x>\u0041)", "A"),
			(@"(?xx)[ \u0041 \t ]+", "A\t"), (@"(?[[\u0041]|[\u0042]])+", "AB"), (@"\u0000", "a\0b")
		};
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var flags in new[] { 1, 2, 3 } ) {
				foreach ( var prefix in new[] { "", "(*NO_JIT)", "(*UTF16)(*UCP)(*NO_START_OPT)", "(*NO_JIT)(*NO_START_OPT)" } ) {
					foreach ( var item in bodies ) { yield return new object[] { String.Concat( prefix, item.Source ), item.Subject, utf, flags }; }
				}
			}
		}
	}
	[Theory]
	[MemberData( nameof( TokenCases ) )]
	public void AlternateTokensClassesAndBraceOwnershipAgreeWithNative( string source, string subject, bool utf, int flags ) =>
		CompareNative( source, subject, Options( flags ) with { Utf16 = utf } );

	public static IEnumerable<object[]> ConstructCases() {
		var bodies = new (string Source, string Subject)[] {
			(@"(?<x>\u0041+)\k<x>", "AAAA"), (@"(\u0041|\u0041\u0042)C", "ABC"), (@"(?=(?<x>\u0041))\u0041", "A"),
			(@"(?<=\u00e9)(?<x>\u0041)", "éA"), (@"(?(DEFINE)(?<x>\u0041))(?&x)", "zA"), (@"(?<x>\u0041(?&x)?B)", "AABB"),
			(@"(?(?=\u0041)(?<x>\u0041)|B)", "A"), (@"(?<x>\u0041)\KB", "AB"), (@"(?=(\u0041\K))\u0041?", "A"),
			(@"\u0041(*PRUNE)B|(?<x>\u0041)", "AA"), (@"(*COMMIT)(?<x>\u0041)", "zA"), (@"\u0041(*THEN)B|(?<x>\u0041)", "A"),
			(@"\u0041(*SKIP)B|(?<x>C)", "AC"), (@"\u0041(*MARK:N)(*SKIP:N)B|C", "AC"), (@"\u0041(*ACCEPT:N)B", "A"),
			(@"(?J)(?<x>\u0041)|(?<x>B)\k<x>", "BB"), (@"(?*(?<x>\u0041+))\u0041", "AA"),
			(@"(?<x>\X)\u0041", "é\u0301A"), (@"(*sr:(\u0041+))", "AA"), (@"(?>\u0041|\u0041B)C", "ABC"),
			(@"(*CRLF)(?m)^\u0041$", "\r\nA\r\n"), (@"(?s).*?\u0041", "z\nA"),
			(@"\u0041\R(*SKIP)B|C", "A\nC"), (@"\u0041\R(*MARK:N)(*SKIP:N)B|C", "A\nC")
		};
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var flags in new[] { 1, 2, 3 } ) {
				foreach ( var noJit in new[] { false, true } ) {
					foreach ( var item in bodies ) { yield return new object[] { String.Concat( noJit ? "(*NO_JIT)" : "", item.Source ), item.Subject, utf, flags }; }
				}
			}
		}
	}
	[Theory]
	[MemberData( nameof( ConstructCases ) )]
	public void EscapesRetainNativeCapturesReferencesAssertionsCallsAndCuts( string source, string subject, bool utf, int flags ) =>
		CompareNative( source, subject, Options( flags ) with { Utf16 = utf, AllowLookaroundBackslashK = true, FirstLine = true } );

	public static IEnumerable<object[]> CompositionCases() {
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var flags in new[] { 1, 2, 3 } ) {
				foreach ( var noJit in new[] { false, true } ) {
					foreach ( var optimizer in Enumerable.Range( 0, 8 ) ) {
						foreach ( var earlier in new[] { 0, 1, 2, 4, 8, 16, 32, 64, 128, 256, 512, 1023 } ) { yield return new object[] { utf, flags, noJit, optimizer, earlier }; }
					}
				}
			}
		}
	}
	[Theory]
	[MemberData( nameof( CompositionCases ) )]
	public void EscapesComposeWithEarlierCallerAndOptimizationFlags( bool utf, int flags, bool noJit, int optimizer, int earlier ) =>
		CompareNative( String.Concat( noJit ? "(*NO_JIT)" : "", @"(?J)(?<x> ^ [ \u0041 \t]* $ ) | ( . + ? ) | (?<x> b )? \k<x>" ), "A\nbb\n😀",
			Earlier( Options( flags ), earlier ) with { Utf16 = utf, FirstLine = true, NoAutoPossess = ( optimizer & 1 ) != 0, NoStartOptimize = ( optimizer & 2 ) != 0, NoDotStarAnchor = ( optimizer & 4 ) != 0 } );

	[Theory]
	[InlineData( @"\uD83D\uDE00", "😀", false, 1 )]
	[InlineData( @"[\uD800-\uDFFF]+", "\ud800\udfff", false, 1 )]
	[InlineData( @"\u{D800}", "\ud800", false, 2 )]
	[InlineData( @"\u{FFFF}", "\uffff", false, 2 )]
	[InlineData( @"\u{1F600}", "😀", true, 2 )]
	[InlineData( @"[\u{10000}-\u{10FFFF}]+", "😀字😀", true, 2 )]
	[InlineData( @"(*UTF16)(?<x>\u{1F600})\K\u0041", "😀A", false, 3 )]
	[InlineData( @"(*UCP)(?<x>\u0100)\k<x>", "ĀĀ", false, 3 )]
	public void RawUnitsAndSupplementaryScalarsKeepTheirNativeLimits( string source, string subject, bool utf, int flags ) => CompareNative( source, subject, Options( flags ) with { Utf16 = utf } );

	[Theory]
	[InlineData( @"\u{10000}", false, 177, 9, 0 )]
	[InlineData( @"\u{110000}", false, 177, 10, 0 )]
	[InlineData( @"\u{110000}", true, 177, 10, 0 )]
	[InlineData( @"\u{FFFFFFFFF}", true, 177, 12, 0 )]
	[InlineData( @"[\u{110000}]", true, 177, 11, 1 )]
	[InlineData( @"\uD800", true, 173, 6, 0 )]
	[InlineData( @"\u{D800}", true, 173, 8, 0 )]
	[InlineData( @"😀\uD800", true, 173, 8, 2 )]
	[InlineData( @"(?#😀)\u{D800}", true, 173, 14, 6 )]
	public void InvalidEscapedValuesKeepOriginalOpeningDiagnostics( string source, bool utf, int nativeCode, uint nativeOffset, int opening ) {
		foreach ( var flags in new[] { 2, 3 } ) {
			var o = Options( flags ) with { Utf16 = utf };
			var native = PcreNative16Oracle.ExecuteSequence( Words( source ), [], utf, 0, altBsux: o.AltBsux, extraAltBsux: o.ExtraAltBsux );
			Assert.Equal( "E", native.Kind ); Assert.Equal( nativeCode, native.ErrorCode ); Assert.Equal( nativeOffset, native.ErrorOffset );
			Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidSyntax, opening ), PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), o ).Diagnostic );
		}
	}

	[Fact]
	public void NativeFlagsAndExtraOptionsSurvivePerStartAndBatchProtocols() {
		foreach ( var flags in Enumerable.Range( 0, 4 ) ) {
			foreach ( var utf in new[] { false, true } ) {
				foreach ( var defaults in new[] { 0, 1, 2, 63 } ) {
					var o = Options( flags ); const string source = @"(?<x>\x41)"; const string subject = "zA";
					var batch = PcreNative16Oracle.ExecuteSequenceStartPolicies( Words( source ), Words( subject ), utf, defaults, allowLookaroundBackslashK: true, altBsux: o.AltBsux, extraAltBsux: o.ExtraAltBsux );
					for ( var start = 0; start <= subject.Length; start++ ) {
						var row = PcreNative16Oracle.ExecuteSequencePolicies( Words( source ), Words( subject ), utf, (uint)start, defaults, allowLookaroundBackslashK: true, altBsux: o.AltBsux, extraAltBsux: o.ExtraAltBsux );
						for ( var mask = 0; mask < 64; mask++ ) {
							var single = PcreNative16Oracle.ExecuteSequence( Words( source ), Words( subject ), utf, (uint)start, defaults, mask, altBsux: o.AltBsux, extraAltBsux: o.ExtraAltBsux );
							EqualProtocol( single, row[mask] ); EqualProtocol( single, batch[start * 64 + mask] );
						}
					}
					var braced = PcreNative16Oracle.ExecuteSequencePolicies( Words( @"(?=(\u{41}\K))\u{41}?" ), Words( "A" ), utf, 0, allowLookaroundBackslashK: true, altBsux: o.AltBsux, extraAltBsux: o.ExtraAltBsux );
					if ( o.ExtraAltBsux ) { Assert.Equal( "M", braced[0].Kind ); Assert.Equal( "1:0,0:1", braced[0].Captures ); }
					if ( flags != 0 ) {
						var literal = PcreNative16Oracle.ExecuteLiteralStartPolicies( Words( "A" ), Words( "A" ), utf, defaults, firstLine: true, caseless: true, noStartOptimize: true, altBsux: o.AltBsux, extraAltBsux: o.ExtraAltBsux );
						Assert.All( literal, p => { Assert.Equal( "E", p.Kind ); Assert.Equal( 192, p.ErrorCode ); Assert.Equal( 0u, p.ErrorOffset ); } );
						var row = PcreNative16Oracle.ExecuteLiteralPolicies( Words( "A" ), Words( "A" ), utf, 0, defaults, firstLine: true, caseless: true, noStartOptimize: true, altBsux: o.AltBsux, extraAltBsux: o.ExtraAltBsux );
						for ( var mask = 0; mask < 64; mask++ ) { EqualProtocol( row[mask], literal[mask] ); }
					}
				}
			}
		}
	}

	[Fact]
	public void FourteenLiteralConflictsKeepNativeErrorAndPriority() {
		foreach ( var flags in Enumerable.Range( 1, 16383 ) ) {
			var o = Earlier( Options( ( flags >> 12 ) & 3 ), flags ) with { Utf16 = true, NoAutoPossess = ( flags & 1024 ) != 0, NoDotStarAnchor = ( flags & 2048 ) != 0, NoStartOptimize = true, FirstLine = true };
			var n = PcreNative16Oracle.ExecuteLiteral( [0xd800], [], true, 0, dotAll: o.DotAll, multiline: o.Multiline, noAutoCapture: o.NoAutoCapture, ungreedy: o.Ungreedy,
				extended: o.Extended, extendedMore: o.ExtendedMore, duplicateNames: o.DuplicateNames, matchUnsetBackreference: o.MatchUnsetBackreference,
				dollarEndOnly: o.DollarEndOnly, altCircumflex: o.AltCircumflex, firstLine: true, noAutoPossess: o.NoAutoPossess, noStartOptimize: true, noDotStarAnchor: o.NoDotStarAnchor, altBsux: o.AltBsux, extraAltBsux: o.ExtraAltBsux );
			Assert.Equal( "E", n.Kind ); Assert.Equal( 192, n.ErrorCode ); Assert.Equal( 0u, n.ErrorOffset );
			Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidSyntax, 0 ), PcreWordLiteralCompiler.CompileLiteral( "\ud800".AsMemory(), o with { MaxPatternLength = 0 } ).Diagnostic );
			Assert.Equal( PcreWordDiagnosticCode.InvalidWorkLimit, PcreWordLiteralCompiler.CompileLiteral( "\ud800".AsMemory(), o with { MatchWorkLimit = 0 } ).Diagnostic?.Code );
			using var cancel = new CancellationTokenSource(); cancel.Cancel(); Assert.Throws<OperationCanceledException>( () => PcreWordLiteralCompiler.CompileLiteral( "\ud800".AsMemory(), o, cancel.Token ) );
		}
	}

	[Theory]
	[InlineData( @"\u0100+", "ĀĀ", 1 )]
	[InlineData( @"\u{1G}*", "u{1G}}}", 2 )]
	[InlineData( @"\u0041\R(*SKIP)B|C", "A\nC", 3 )]
	[InlineData( @"(*UTF16)\u{1F600}", "a😀", 2 )]
	public void EscapesHaveExactWorkCancellationAndReuse( string source, string subject, int flags ) {
		var trace = new List<int>(); var o = Options( flags ) with { WorkObserver = trace.Add, FirstLine = true, NoStartOptimize = true };
		var observed = Compile( source, o ).Match( subject.AsMemory() ); Assert.True( observed.IsSuccess ); Assert.Equal( Enumerable.Range( 1, trace.Count ), trace );
		foreach ( var observer in new Action<int>?[] { null, _ => { } } ) {
			var exact = Compile( source, o with { WorkObserver = observer, MatchWorkLimit = trace.Count } ).Match( subject.AsMemory() );
			Assert.True( exact.IsSuccess ); Assert.Equal( Spans( observed.Match ), Spans( exact.Match ) );
			Assert.Equal( PcreWordDiagnosticCode.MatchWorkLimitExceeded, Compile( source, o with { WorkObserver = observer, MatchWorkLimit = trace.Count - 1 } ).Match( subject.AsMemory() ).Diagnostic?.Code );
		}
		for ( var stop = 1; stop <= trace.Count; stop++ ) {
			using var cancel = new CancellationTokenSource(); var at = stop;
			var pattern = Compile( source, o with { WorkObserver = step => { if ( step == at ) { cancel.Cancel(); } } } );
			Assert.Throws<OperationCanceledException>( () => pattern.Match( subject.AsMemory(), cancellationToken: cancel.Token ) );
			Assert.Equal( Spans( observed.Match ), Spans( pattern.Match( subject.AsMemory() ).Match ) );
		}
	}

	[Fact]
	public void EscapesRetainStrictSourceAndSubjectValidationAndLimits() {
		foreach ( var flags in new[] { 1, 2, 3 } ) {
			var o = Options( flags ) with { Utf16 = true, ExtendedMore = true, FirstLine = true };
			foreach ( var source in new[] { @"\u0041" + "\ud800", @"\u0041(?#" + "\udfff)", @"\u0041#" + "\ud800", @"\u0041(?:" + "\ud800){0}" } ) {
				Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidUtf16Pattern, source.IndexOfAny( ['\ud800', '\udfff'] ) ), PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), o ).Diagnostic );
				Assert.Equal( "E", PcreNative16Oracle.ExecuteSequence( Words( source ), [], true, 0, extendedMore: true, altBsux: o.AltBsux, extraAltBsux: o.ExtraAltBsux ).Kind );
			}
			var pattern = Compile( @"\u0041", o );
			Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidUtf16Subject, 2 ), pattern.Match( "x\n\udfff".AsMemory() ).Diagnostic );
			Assert.Equal( "1:1", Spans( pattern.Match( "\ud800A".AsMemory(), 1 ).Match ) ); Assert.Equal( "1:1", Spans( pattern.Match( "\ud800xA\udfff".AsMemory( 1, 2 ) ).Match ) );
			foreach ( var start in new[] { -1, 1, 3 } ) { Assert.Equal( PcreWordDiagnosticCode.InvalidStartOffset, pattern.Match( "😀".AsMemory(), start ).Diagnostic?.Code ); }
			Assert.Equal( PcreWordDiagnosticCode.PatternLengthLimitExceeded, PcreWordSequenceCompiler.CompileSequence( new string( 'a', 4097 ).AsMemory(), o ).Diagnostic?.Code );
			Assert.Equal( PcreWordDiagnosticCode.UnsupportedSyntax, PcreWordSequenceCompiler.CompileSequence( @"(\u0041){65}".AsMemory(), o ).Diagnostic?.Code );
			foreach ( var source in new[] { @"(*UTF16)\C", "(*TURKISH_CASING)a", "(*LIMIT_MATCH=10000)a", "(*COMMIT:N)(?=a).", @"\A(?(DEFINE)(?<x>(a)(*ACCEPT:N)b))(?&x(2))\2" } ) {
				Assert.Equal( PcreWordDiagnosticCode.UnsupportedSyntax, PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), o ).Diagnostic?.Code );
			}
		}
	}

	[Fact]
	public async Task EscapesKeepOwnedSourceMetadataAuthoritativeViewsAndConcurrentReuse() {
		foreach ( var flags in new[] { 1, 2, 3 } ) {
			const string source = @"(*UTF16)(*MARK:N)(?<x>\u0041)"; var buffer = String.Concat( "\ud800", source, "\udfff" ).ToCharArray();
			var result = PcreWordSequenceCompiler.CompileSequence( buffer.AsMemory( 1, source.Length ), Options( flags ) with { FirstLine = true } ); Assert.True( result.IsSuccess ); Array.Fill( buffer, 'z' );
			var pattern = result.Pattern!; var subject = "\ud800x\nA\udfff".ToCharArray(); var saved = pattern.Match( subject.AsMemory( 1, 3 ), 2 ).Match; Assert.NotNull( saved ); Array.Fill( subject, 'z' );
			var matches = await Task.WhenAll( Enumerable.Range( 0, 16 ).Select( n => Task.Run( () => pattern.Match( "x\nA".AsMemory(), n % 2 == 0 ? 0 : 2 ) ) ) );
			for ( var n = 0; n < matches.Length; n++ ) { Assert.True( matches[n].IsSuccess ); Assert.Equal( n % 2 == 0 ? "" : "2:1,2:1", Spans( matches[n].Match ) ); }
			Assert.Equal( "2:1,2:1", Spans( saved ) ); Assert.Equal( "N", saved.MarkName ); Assert.Equal( new[] { "x" }, saved.CaptureInfo.Names );
			var viewed = "_xZA_".ToCharArray(); var observed = Compile( @"\u0041", Options( flags ) with { FirstLine = true, WorkObserver = step => { if ( step == 1 ) { viewed[2] = '\n'; } } } ).Match( viewed.AsMemory( 1, 3 ) );
			Assert.True( observed.IsSuccess ); Assert.Null( observed.Match );
		}
	}

	[Fact]
	public void EscapeWidthLimitsPreserveBytesAndIndependentCoordinates() {
		foreach ( var flags in new[] { 1, 2, 3 } ) {
			var o = Options( flags );
			foreach ( var source in new[] { @"\u0100", @"[\u0100]" } ) {
				var rawByte = PcreByteCompiler.Compile( Encoding.UTF8.GetBytes( source ), new() { AltBsux = o.AltBsux, ExtraAltBsux = o.ExtraAltBsux } );
				Assert.Equal( PcreByteDiagnosticCode.InvalidSyntax, rawByte.Diagnostic?.Code ); Assert.True( PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), o ).IsSuccess );
			}
			const string expression = @"(?<x>\u00e9)😀\K字"; const string subject = "é😀字"; var bytes = Encoding.UTF8.GetBytes( subject );
			var b = PcreByteCompiler.Compile( Encoding.UTF8.GetBytes( expression ), new() { Utf8 = true, AltBsux = o.AltBsux, ExtraAltBsux = o.ExtraAltBsux } ); Assert.True( b.IsSuccess );
			var bm = b.Pattern!.Match( bytes ); var wm = Compile( expression, o with { Utf16 = true } ).Match( subject.AsMemory() ); Assert.True( bm.IsSuccess ); Assert.True( wm.IsSuccess ); Assert.NotNull( bm.Match ); Assert.NotNull( wm.Match );
			var spans = String.Join( ",", bm.Match.Captures.Select( c => c is { } v ? FormattableString.Invariant( $"{v.ByteIndex}:{v.ByteLength}" ) : "-" ) );
			var map = new PcreDualWidthCoordinates( bytes, subject ); Assert.Equal( map.ByteCaptures( spans ), map.WordCaptures( Spans( wm.Match ) ) );
		}
	}
	private static PcreWordOptions Earlier( PcreWordOptions options, int flags ) => options with {
		DotAll = ( flags & 1 ) != 0, Multiline = ( flags & 2 ) != 0, NoAutoCapture = ( flags & 4 ) != 0, Ungreedy = ( flags & 8 ) != 0,
		Extended = ( flags & 16 ) != 0, ExtendedMore = ( flags & 32 ) != 0, DuplicateNames = ( flags & 64 ) != 0, MatchUnsetBackreference = ( flags & 128 ) != 0,
		DollarEndOnly = ( flags & 256 ) != 0, AltCircumflex = ( flags & 512 ) != 0
	};
	private static PcreWordOptions Options( int flags ) => new() { AltBsux = ( flags & 1 ) != 0, ExtraAltBsux = ( flags & 2 ) != 0 };
	private static PcreCompiledWordPattern Compile( string source, PcreWordOptions options ) {
		var result = PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), options );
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
			var native = literal ? PcreNative16Oracle.ExecuteLiteralStartPolicies( Words( source ), Words( subject ), options.Utf16, defaults, options.FirstLine, options.Caseless, options.NoAutoPossess, options.NoStartOptimize, options.NoDotStarAnchor, options.AltBsux, options.ExtraAltBsux )
				: PcreNative16Oracle.ExecuteSequenceStartPolicies( Words( source ), Words( subject ), options.Utf16, defaults, options.Ucp,
					options.AllowLookaroundBackslashK, options.DotAll, options.Multiline, options.NoAutoCapture, options.Ungreedy, options.Extended, options.ExtendedMore,
					options.AltExtendedClass, options.DuplicateNames, options.MatchUnsetBackreference, options.DollarEndOnly, options.AltCircumflex, options.FirstLine, options.Caseless, options.NoAutoPossess, options.NoStartOptimize, options.NoDotStarAnchor, options.AltBsux, options.ExtraAltBsux );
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
