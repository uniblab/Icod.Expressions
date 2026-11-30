using System.Globalization;
using System.Text;
using Icod.Expressions.Pcre;
using Xunit;

namespace Icod.Expressions.Tests.Pcre;

public sealed class PcreWordCallerContextTests {
	[Theory]
	[InlineData( ".", "\r", true, false, false, false, "N" )]
	[InlineData( "(?m)^a$", "\ra\r", true, false, false, false, "M" )]
	[InlineData( @"\R", "\u0085", false, true, false, false, "N" )]
	[InlineData( "a", "\ra", true, false, false, true, "N" )]
	[InlineData( "a", "\ra", true, false, true, true, "N" )]
	[InlineData( "(*LF).", "\r", true, false, false, false, "M" )]
	[InlineData( @"(*BSR_UNICODE)\R", "\u0085", false, true, false, false, "M" )]
	[InlineData( ".", "\r", false, true, false, false, "M" )]
	[InlineData( @"\R", "\u0085", true, false, false, false, "M" )]
	public void CallerContextsUseNativeCompileSettings( string source, string subject, bool newline, bool bsr, bool literal, bool firstLine, string kind ) {
		var o = new PcreWordOptions { AnyCrLfNewline = newline, BsrAnyCrLf = bsr, FirstLine = firstLine };
		var n = literal ? PcreNative16Oracle.ExecuteLiteral( Words( source ), Words( subject ), false, 0, firstLine: firstLine, anyCrLfNewline: newline, bsrAnyCrLf: bsr )
			: PcreNative16Oracle.ExecuteSequence( Words( source ), Words( subject ), false, 0, firstLine: firstLine, anyCrLfNewline: newline, bsrAnyCrLf: bsr );
		Assert.Equal( kind, n.Kind ); var c = literal ? PcreWordLiteralCompiler.CompileLiteral( source.AsMemory(), o ) : PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), o ); Assert.True( c.IsSuccess );
		var m = c.Pattern!.Match( subject.AsMemory() ); Assert.True( m.IsSuccess ); Assert.Equal( kind == "M", m.Match is not null ); Assert.Equal( n.Captures, Spans( m.Match ) );
	}

	public static IEnumerable<object[]> ContextCases() {
		foreach ( var mode in Enumerable.Range( 0, 4 ) ) {
			foreach ( var context in Enumerable.Range( 0, 4 ) ) {
				foreach ( var prefix in new[] { "", "(*NO_JIT)" } ) {
					foreach ( var source in new[] { ".", @"\N", @"\R", @"(?<x>\R)", @"(?m)^(?<x>a)$", @"a$", @"a\Z", @"(?<x>\R)a\k<x>",
						@"(?<=\R)(?<x>a)", @"(?(?=\R)\R|a)", @"(?(DEFINE)(?<x>\R))(?&x)a", @"\R(*MARK:N)(*SKIP:N)X|a", @"\R(*ACCEPT:N)" } ) {
						yield return new object[] { String.Concat( prefix, source ), mode, context };
					}
				}
			}
		}
	}
	[Theory]
	[MemberData( nameof( ContextCases ) )]
	public void ContextsKeepNativeAtomsAnchorsCapturesCallsAndCuts( string source, int mode, int context ) =>
		CompareNative( source, "\r\na\r\u0085a\u2028a😀\na", Options( mode, context ) );

	public static IEnumerable<object[]> OverrideCases() {
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var context in Enumerable.Range( 0, 4 ) ) {
				foreach ( var dispatch in new[] { "", "(*NO_JIT)" } ) {
					foreach ( var prefix in new[] { "(*LF)", "(*CR)", "(*NUL)", "(*CRLF)", "(*ANYCRLF)", "(*ANY)", "(*BSR_UNICODE)", "(*BSR_ANYCRLF)",
						"(*ANYCRLF)(*LF)(*BSR_ANYCRLF)(*BSR_UNICODE)", "(*LF)(*ANYCRLF)(*BSR_UNICODE)(*BSR_ANYCRLF)" } ) {
						foreach ( var source in new[] { @"(?^)(?<x>.)", @"(?^)(?<x>\R)" } ) { yield return new object[] { String.Concat( dispatch, prefix, source ), utf, context }; }
					}
				}
			}
		}
	}
	[Theory]
	[MemberData( nameof( OverrideCases ) )]
	public void SourceDirectivesOverrideCallerContextsInOrderAcrossReset( string source, bool utf, int context ) =>
		CompareNative( source, "\r\na\0\u000b\u000c\u0085\u2028\u2029😀", Options( utf ? 1 : 0, context ) );

	public static IEnumerable<object[]> CandidateCases() {
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var context in Enumerable.Range( 0, 4 ) ) {
				foreach ( var prefix in new[] { "", "(*NO_JIT)", "(*NO_START_OPT)" } ) {
					foreach ( var source in new[] { "a", "(?m)^a$", @"(?<x>\n)", @"[\n]a", @"(?s:.{2})a", @"\ra", @"a(*MARK:N)(*SKIP:N)X|a", @"(?s).+a" } ) { yield return new object[] { String.Concat( prefix, source ), utf, context }; }
				}
			}
		}
	}
	[Theory]
	[MemberData( nameof( CandidateCases ) )]
	public void FirstLineAndCrLfTailSearchKeepDirectAndLaterEntry( string source, bool utf, int context ) =>
		CompareNative( source, "x\r\na\r\na", Options( utf ? 1 : 0, context ) with { FirstLine = true } );

	public static IEnumerable<object[]> LexicalCases() {
		foreach ( var mode in Enumerable.Range( 0, 4 ) ) {
			foreach ( var context in Enumerable.Range( 0, 4 ) ) {
				foreach ( var source in new[] { "(?x)# c\ra", "(?xx)[ a ]# c\r\na", @"(?^)(?<x>\r)\R", @"(*MARK:\r)(?<x>\R)", @"(?i)(?<x>\R)\u0041" } ) { yield return new object[] { source, mode, context }; }
			}
		}
	}
	[Theory]
	[MemberData( nameof( LexicalCases ) )]
	public void NewlineCommentsAndEarlierEscapeFlagsKeepTheirIndependentMeanings( string source, int mode, int context ) =>
		CompareNative( source, "\r\nA\r\u0085a", Options( mode, context ) with { EscapedCrIsLf = true, ExtraAltBsux = true, AltVerbNames = true, NoAutoPossess = true } );

	public static IEnumerable<object[]> LiteralCases() {
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var context in Enumerable.Range( 0, 4 ) ) {
				foreach ( var profile in Enumerable.Range( 0, 4 ) ) {
					foreach ( var source in new[] { "a", "\n", "\r\n", "(*LF)a", @"\R", "😀" } ) { yield return new object[] { source, utf, context, profile }; }
				}
			}
		}
	}
	[Theory]
	[MemberData( nameof( LiteralCases ) )]
	public void LiteralEntryAcceptsBothContextsWithoutReadingSourceDirectives( string source, bool utf, int context, int profile ) =>
		CompareNative( source, "\r\nA\r\n(*LF)a\\R😀", Options( utf ? 1 : 0, context ) with { FirstLine = ( profile & 1 ) != 0, Caseless = true, NoStartOptimize = ( profile & 2 ) != 0 }, literal: true );

	[Fact]
	public void SourceModesAndResetPreserveGlobalContexts() {
		foreach ( var mode in Enumerable.Range( 0, 4 ) ) {
			foreach ( var context in Enumerable.Range( 0, 4 ) ) {
				foreach ( var prefix in new[] { "", "(*UTF16)", "(*UCP)", "(*UTF16)(*UCP)" } ) { CompareNative( String.Concat( prefix, @"(?^)(?<x>\R)\w" ), "\r\na\u0085Ā😀", Options( mode, context ) ); }
			}
		}
	}

	[Fact]
	public void SevenNativeHelpersRetainEarlierDefaultsAndShareBothContexts() {
		foreach ( var context in Enumerable.Range( 0, 4 ) ) {
			var newline = ( context & 1 ) != 0; var bsr = ( context & 2 ) != 0;
			foreach ( var utf in new[] { false, true } ) {
				foreach ( var defaults in new[] { 0, 63 } ) {
					var source = Words( @"\R" ); var subject = Words( "\r\n\u0085" );
					var batch = PcreNative16Oracle.ExecuteSequenceStartPolicies( source, subject, utf, defaults, anyCrLfNewline: newline, bsrAnyCrLf: bsr );
					var starts = PcreNative16Oracle.ExecuteSequenceStarts( source, subject, utf, defaults, anyCrLfNewline: newline, bsrAnyCrLf: bsr );
					for ( var start = 0; start <= subject.Length; start++ ) {
						var row = PcreNative16Oracle.ExecuteSequencePolicies( source, subject, utf, (uint)start, defaults, anyCrLfNewline: newline, bsrAnyCrLf: bsr );
						foreach ( var mask in new[] { 0, 1, 2, 4, 8, 16, 32, 63 } ) { var n = PcreNative16Oracle.ExecuteSequence( source, subject, utf, (uint)start, defaults, mask, anyCrLfNewline: newline, bsrAnyCrLf: bsr ); EqualProtocol( n, row[mask] ); EqualProtocol( n, batch[start * 64 + mask] ); if ( mask == 0 ) { EqualProtocol( n, starts[start] ); } }
					}
					var all = PcreNative16Oracle.ExecuteLiteralStartPolicies( Words( "a" ), Words( "\ra" ), utf, defaults, firstLine: true, anyCrLfNewline: newline, bsrAnyCrLf: bsr );
					for ( var start = 0; start <= 2; start++ ) {
						var row = PcreNative16Oracle.ExecuteLiteralPolicies( Words( "a" ), Words( "\ra" ), utf, (uint)start, defaults, firstLine: true, anyCrLfNewline: newline, bsrAnyCrLf: bsr );
						for ( var mask = 0; mask < 64; mask++ ) { var n = PcreNative16Oracle.ExecuteLiteral( Words( "a" ), Words( "\ra" ), utf, (uint)start, defaults, mask, firstLine: true, anyCrLfNewline: newline, bsrAnyCrLf: bsr ); EqualProtocol( n, row[mask] ); EqualProtocol( n, all[start * 64 + mask] ); }
					}
				}
			}
		}
	}

	[Theory]
	[InlineData( @"(?<x>\R)a\k<x>", "\r\na\r\n" )]
	[InlineData( @"\R(*MARK:N)(*SKIP:N)X|a", "\r\na" )]
	[InlineData( @"(?m)^(?<x>a)$", "\ra\r" )]
	public void ExplicitAndCallerContextsHaveIdenticalWorkLimitsCancellationAndReuse( string source, string subject ) {
		foreach ( var context in Enumerable.Range( 0, 4 ) ) {
			var trace = new List<int>(); var o = Options( 1, context ) with { WorkObserver = trace.Add }; var observed = Compile( source, o ).Match( subject.AsMemory() ); Assert.True( observed.IsSuccess ); Assert.NotEmpty( trace ); var work = trace.Count;
			var canonical = new List<int>(); var prefix = String.Concat( ( context & 1 ) != 0 ? "(*ANYCRLF)" : "(*LF)", ( context & 2 ) != 0 ? "(*BSR_ANYCRLF)" : "(*BSR_UNICODE)" );
			var other = Compile( String.Concat( prefix, source ), o with { AnyCrLfNewline = false, BsrAnyCrLf = false, WorkObserver = canonical.Add } ).Match( subject.AsMemory() ); Assert.True( other.IsSuccess ); Assert.Equal( Spans( observed.Match ), Spans( other.Match ) ); Assert.Equal( trace, canonical ); Assert.Equal( Enumerable.Range( 1, work ), trace );
			var exact = Compile( source, o with { WorkObserver = null, MatchWorkLimit = work } ).Match( subject.AsMemory() ); Assert.True( exact.IsSuccess ); Assert.Equal( Spans( observed.Match ), Spans( exact.Match ) );
			Assert.Equal( PcreWordDiagnosticCode.MatchWorkLimitExceeded, Compile( source, o with { WorkObserver = null, MatchWorkLimit = work - 1 } ).Match( subject.AsMemory() ).Diagnostic?.Code );
			for ( var step = 1; step <= work; step++ ) { using var cancel = new CancellationTokenSource(); var stop = step; var p = Compile( source, o with { WorkObserver = n => { if ( n == stop ) { cancel.Cancel(); } } } ); Assert.Throws<OperationCanceledException>( () => p.Match( subject.AsMemory(), cancellationToken: cancel.Token ) ); Assert.Equal( Spans( observed.Match ), Spans( p.Match( subject.AsMemory() ).Match ) ); }
		}
	}

	[Fact]
	public async Task ContextsPreserveOwnedSourceMetadataAndAuthoritativeConcurrentViews() {
		const string source = @"(*UTF16)(?<x>\R)."; var input = String.Concat( "\ud800", source, "\udfff" ).ToCharArray(); var c = PcreWordSequenceCompiler.CompileSequence( input.AsMemory( 1, source.Length ), Options( 0, 3 ) ); Assert.True( c.IsSuccess ); Array.Fill( input, 'z' ); var p = c.Pattern!;
		var subject = "_\r\n😀_".ToCharArray(); var saved = p.Match( subject.AsMemory( 1, 4 ) ).Match; Assert.NotNull( saved ); Array.Fill( subject, 'z' ); var rows = await Task.WhenAll( Enumerable.Range( 0, 32 ).Select( _ => Task.Run( () => p.Match( "\r\n😀".AsMemory() ) ) ) );
		Assert.All( rows, r => { Assert.True( r.IsSuccess ); Assert.Equal( "0:4,0:2", Spans( r.Match ) ); } ); Assert.Equal( "0:4,0:2", Spans( saved ) ); Assert.Equal( new[] { "x" }, saved.CaptureInfo.Names );
		var viewed = "_\u0085a_".ToCharArray(); var mutable = Compile( @"\R.", Options( 1, 3 ) with { WorkObserver = n => { if ( n == 1 ) { viewed[1] = '\r'; } } } ); Assert.Equal( "0:2", Spans( mutable.Match( viewed.AsMemory( 1, 2 ) ).Match ) );
	}

	[Fact]
	public void ValidationAndAdmissionKeepTheirPriorityUnderBothContexts() {
		foreach ( var context in Enumerable.Range( 0, 4 ) ) {
			var o = Options( 1, context ); using var cancel = new CancellationTokenSource(); cancel.Cancel(); Assert.Throws<OperationCanceledException>( () => PcreWordSequenceCompiler.CompileSequence( @"\R".AsMemory(), o, cancel.Token ) ); Assert.Throws<OperationCanceledException>( () => PcreWordLiteralCompiler.CompileLiteral( "a".AsMemory(), o, cancel.Token ) );
			foreach ( var literal in new[] { false, true } ) {
				PcreWordCompileResult Run( string text, PcreWordOptions options ) => literal ? PcreWordLiteralCompiler.CompileLiteral( text.AsMemory(), options ) : PcreWordSequenceCompiler.CompileSequence( text.AsMemory(), options );
				Assert.Equal( PcreWordDiagnosticCode.InvalidWorkLimit, Run( "\ud800", o with { MatchWorkLimit = 0 } ).Diagnostic?.Code ); Assert.Equal( PcreWordDiagnosticCode.PatternLengthLimitExceeded, Run( "\ud800", o with { MaxPatternLength = 0 } ).Diagnostic?.Code ); Assert.Equal( PcreWordDiagnosticCode.PatternLengthLimitExceeded, Run( new string( 'a', 4097 ), o ).Diagnostic?.Code ); Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidUtf16Pattern, 1 ), Run( "a\ud800", o ).Diagnostic );
				var c = Run( "a", o with { FirstLine = true } ); Assert.True( c.IsSuccess ); var p = c.Pattern!;
				Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidUtf16Subject, 2 ), p.Match( "a\r\ud800".AsMemory() ).Diagnostic ); Assert.Equal( "1:1", Spans( p.Match( "\ud800a".AsMemory(), 1 ).Match ) ); Assert.Equal( "0:1", Spans( p.Match( "\ud800a\udfff".AsMemory( 1, 1 ) ).Match ) ); foreach ( var start in new[] { -1, 1, 3 } ) { Assert.Equal( PcreWordDiagnosticCode.InvalidStartOffset, p.Match( "😀".AsMemory(), start ).Diagnostic?.Code ); }
			}
			Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidUtf16Subject, 0 ), Compile( @"(?<=.)a", o ).Match( "\ud800a".AsMemory(), 1 ).Diagnostic );
			foreach ( var source in new[] { @"\R{65}", @"(*UTF16)\C", "(*TURKISH_CASING)a", "(*LIMIT_MATCH=10000)a", "(*COMMIT:N)(?=a).", @"\A(?(DEFINE)(?<x>(a)(*ACCEPT:N)b))(?&x(2))\2" } ) { Assert.Equal( PcreWordDiagnosticCode.UnsupportedSyntax, PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), o ).Diagnostic?.Code ); }
		}
	}

	[Fact]
	public void CallerContextsRetainIndependentNativeWidthCoordinates() {
		foreach ( var context in Enumerable.Range( 0, 4 ) ) {
			const string source = @"\R(?<x>é)😀\K字"; const string subject = "\r\né😀字"; var bytes = Encoding.UTF8.GetBytes( subject ); var b = PcreByteCompiler.Compile( Encoding.UTF8.GetBytes( source ), new() { Utf8 = true, AnyCrLfNewline = ( context & 1 ) != 0, BsrAnyCrLf = ( context & 2 ) != 0 } ); Assert.True( b.IsSuccess ); var bm = b.Pattern!.Match( bytes ); var wm = Compile( source, Options( 1, context ) ).Match( subject.AsMemory() ); Assert.True( bm.IsSuccess ); Assert.True( wm.IsSuccess ); Assert.NotNull( bm.Match ); Assert.NotNull( wm.Match );
			var spans = String.Join( ",", bm.Match.Captures.Select( c => c is { } v ? FormattableString.Invariant( $"{v.ByteIndex}:{v.ByteLength}" ) : "-" ) ); var map = new PcreDualWidthCoordinates( bytes, subject ); Assert.Equal( map.ByteCaptures( spans ), map.WordCaptures( Spans( wm.Match ) ) );
		}
	}


	[Theory]
	[InlineData( 0 )]
	[InlineData( 1 )]
	[InlineData( 2 )]
	[InlineData( 3 )]
	public void ContextsPreserveAllTwentyThreeLiteralConflictsAndErrorPriority( int context ) {
		foreach ( var flags in Enumerable.Range( 0, 23 ).Select( n => 1 << n ).Append( 8388607 ) ) {
			var o = LiteralConflicts( Options( 1, context ) with { FirstLine = true, NoStartOptimize = true }, flags );
			var n = PcreNative16Oracle.ExecuteLiteral( [0xD800], [], true, 0, dotAll: o.DotAll, multiline: o.Multiline, noAutoCapture: o.NoAutoCapture, ungreedy: o.Ungreedy, extended: o.Extended, extendedMore: o.ExtendedMore,
				duplicateNames: o.DuplicateNames, matchUnsetBackreference: o.MatchUnsetBackreference, dollarEndOnly: o.DollarEndOnly, altCircumflex: o.AltCircumflex, noAutoPossess: o.NoAutoPossess, noStartOptimize: true,
				noDotStarAnchor: o.NoDotStarAnchor, altBsux: o.AltBsux, extraAltBsux: o.ExtraAltBsux, altVerbNames: o.AltVerbNames, badEscapeIsLiteral: o.BadEscapeIsLiteral, allowEmptyClass: o.AllowEmptyClass,
				neverUtf: o.NeverUtf, neverUcp: o.NeverUcp, neverBackslashC: o.NeverBackslashC, pythonOctal: o.PythonOctal, noBackslashZero: o.NoBackslashZero, escapedCrIsLf: o.EscapedCrIsLf, anyCrLfNewline: o.AnyCrLfNewline, bsrAnyCrLf: o.BsrAnyCrLf );
			Assert.Equal( ("E", 192, 0u), (n.Kind, n.ErrorCode, n.ErrorOffset) ); Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidSyntax, 0 ), PcreWordLiteralCompiler.CompileLiteral( "\ud800".AsMemory(), o with { MaxPatternLength = 0 } ).Diagnostic );
			Assert.Equal( PcreWordDiagnosticCode.InvalidWorkLimit, PcreWordLiteralCompiler.CompileLiteral( "\ud800".AsMemory(), o with { MatchWorkLimit = 0 } ).Diagnostic?.Code ); using var cancel = new CancellationTokenSource(); cancel.Cancel(); Assert.Throws<OperationCanceledException>( () => PcreWordLiteralCompiler.CompileLiteral( "a".AsMemory(), o, cancel.Token ) );
		}
	}

	[Theory]
	[InlineData( "0028", false, false, 114, 1, "InvalidSyntax", 0 )]
	[InlineData( "005B007A002D0061005D", false, false, 108, 4, "InvalidSyntax", 0 )]
	[InlineData( "005C0052005C", false, false, 101, 3, "InvalidSyntax", 2 )]
	[InlineData( "0028002A005500540046003100360029D800", false, false, -24, 8, "InvalidUtf16Pattern", 8 )]
	[InlineData( "0061D800", true, false, -24, 1, "InvalidUtf16Pattern", 1 )]
	[InlineData( "0061D800", true, true, -24, 1, "InvalidUtf16Pattern", 1 )]
	public void NativeDiagnosticsRetainOriginalUnitsAndOwningPositions( string hex, bool utf, bool literal, int code, int offset, string managedCode, int managedOffset ) {
		var source = new string( Enumerable.Range( 0, hex.Length / 4 ).Select( n => (char)UInt16.Parse( hex.AsSpan( n * 4, 4 ), NumberStyles.HexNumber, CultureInfo.InvariantCulture ) ).ToArray() );
		foreach ( var context in Enumerable.Range( 0, 4 ) ) {
			var o = Options( utf ? 1 : 0, context ); var n = literal ? PcreNative16Oracle.ExecuteLiteral( Words( source ), [], utf, 0, anyCrLfNewline: o.AnyCrLfNewline, bsrAnyCrLf: o.BsrAnyCrLf ) : PcreNative16Oracle.ExecuteSequence( Words( source ), [], utf, 0, anyCrLfNewline: o.AnyCrLfNewline, bsrAnyCrLf: o.BsrAnyCrLf );
			Assert.Equal( ("E", code, (uint)offset), (n.Kind, n.ErrorCode, n.ErrorOffset) ); var c = literal ? PcreWordLiteralCompiler.CompileLiteral( source.AsMemory(), o ) : PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), o ); Assert.Equal( new PcreWordDiagnostic( Enum.Parse<PcreWordDiagnosticCode>( managedCode ), managedOffset ), c.Diagnostic );
		}
	}


	[Theory]
	[InlineData( @"\A\R\n\z", "\r\n" )]
	[InlineData( @"\A\R*\r\n\z", "\r\n" )]
	[InlineData( @"\A\r\R\z", "\r\n" )]
	[InlineData( @"\A\R\z", "\u000b" )]
	public void BsrKeepsAtomicCrLfFallbackAndConsumedCrEntry( string source, string subject ) {
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var context in Enumerable.Range( 0, 4 ) ) {
				foreach ( var prefix in new[] { "", "(*NO_JIT)" } ) { CompareNative( String.Concat( prefix, source ), subject, Options( utf ? 1 : 0, context ) ); }
			}
		}
	}

	private static PcreWordOptions LiteralConflicts( PcreWordOptions o, int flags ) => o with { DotAll = ( flags & 1 ) != 0, Multiline = ( flags & 2 ) != 0, NoAutoCapture = ( flags & 4 ) != 0, Ungreedy = ( flags & 8 ) != 0,
		Extended = ( flags & 16 ) != 0, ExtendedMore = ( flags & 32 ) != 0, DuplicateNames = ( flags & 64 ) != 0, MatchUnsetBackreference = ( flags & 128 ) != 0, DollarEndOnly = ( flags & 256 ) != 0, AltCircumflex = ( flags & 512 ) != 0,
		NoAutoPossess = ( flags & 1024 ) != 0, NoDotStarAnchor = ( flags & 2048 ) != 0, AltBsux = ( flags & 4096 ) != 0, ExtraAltBsux = ( flags & 8192 ) != 0, AltVerbNames = ( flags & 16384 ) != 0,
		BadEscapeIsLiteral = ( flags & 32768 ) != 0, AllowEmptyClass = ( flags & 65536 ) != 0, NeverUtf = ( flags & 131072 ) != 0, NeverUcp = ( flags & 262144 ) != 0, NeverBackslashC = ( flags & 524288 ) != 0, PythonOctal = ( flags & 1048576 ) != 0, NoBackslashZero = ( flags & 2097152 ) != 0, EscapedCrIsLf = ( flags & 4194304 ) != 0 };
	private static PcreWordOptions Options( int mode, int context ) => new() { Utf16 = ( mode & 1 ) != 0, Ucp = ( mode & 2 ) != 0, AnyCrLfNewline = ( context & 1 ) != 0, BsrAnyCrLf = ( context & 2 ) != 0 };
	private static PcreMatchPolicy Policy( int mask ) => new() { Anchored = ( mask & 1 ) != 0, EndAnchored = ( mask & 2 ) != 0, NotEmpty = ( mask & 4 ) != 0, NotEmptyAtStart = ( mask & 8 ) != 0, NotBol = ( mask & 16 ) != 0, NotEol = ( mask & 32 ) != 0 };
	private static PcreCompiledWordPattern Compile( string source, PcreWordOptions o ) { var c = PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), o ); Assert.True( c.IsSuccess, c.Diagnostic?.ToString() ); return c.Pattern!; }
	private static void EqualProtocol( PcreNative16Protocol a, PcreNative16Protocol b ) => Assert.Equal( (a.Kind, a.ErrorCode, a.ErrorOffset, a.Captures, a.Mark, a.Names, a.Options), (b.Kind, b.ErrorCode, b.ErrorOffset, b.Captures, b.Mark, b.Names, b.Options) );
	private static void CompareNative( string source, string subject, PcreWordOptions options, bool literal = false ) {
		foreach ( var defaults in new[] { 0, 1, 2, 4, 8, 16, 32, 63 } ) {
			var configured = options with { Policy = Policy( defaults ) }; var compiled = literal ? PcreWordLiteralCompiler.CompileLiteral( source.AsMemory(), configured ) : PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), configured );
			var native = literal ? PcreNative16Oracle.ExecuteLiteralStartPolicies( Words( source ), Words( subject ), options.Utf16, defaults, firstLine: options.FirstLine, caseless: options.Caseless, noStartOptimize: options.NoStartOptimize, anyCrLfNewline: options.AnyCrLfNewline, bsrAnyCrLf: options.BsrAnyCrLf )
				: PcreNative16Oracle.ExecuteSequenceStartPolicies( Words( source ), Words( subject ), options.Utf16, defaults, ucp: options.Ucp, firstLine: options.FirstLine, extraAltBsux: options.ExtraAltBsux, altVerbNames: options.AltVerbNames, noAutoPossess: options.NoAutoPossess, escapedCrIsLf: options.EscapedCrIsLf, anyCrLfNewline: options.AnyCrLfNewline, bsrAnyCrLf: options.BsrAnyCrLf );
			Assert.NotEqual( "E", native[0].Kind ); Assert.True( compiled.IsSuccess, String.Concat( source, ": ", compiled.Diagnostic ) ); var pattern = compiled.Pattern!;
			Assert.Equal( NativeNames( pattern.CaptureInfo ), CanonicalNativeNames( native[0].Names ) );
			for ( var start = 0; start <= subject.Length; start++ ) {
				if ( ( native[0].Options & 0x80000u ) != 0 && start < subject.Length && Char.IsLowSurrogate( subject[start] ) ) { continue; }
				for ( var mask = 0; mask < 64; mask++ ) {
					var expected = native[start * 64 + mask]; Assert.True( expected.Kind is "M" or "N", expected.ToString() ); if ( source.StartsWith( "(*NO_JIT)", StringComparison.Ordinal ) && !literal ) { Assert.Equal( (nuint)0, expected.JitSize ); }
					var actual = pattern.Match( subject.AsMemory(), Policy( mask ), start ); Assert.True( actual.IsSuccess, actual.Diagnostic?.ToString() );
					var spans = Spans( actual.Match ); var mark = actual.Match is null ? "" : Hex( actual.Match.MarkName );
					if ( expected.Captures != spans || expected.Mark != mark || ( expected.Kind == "M" ) != ( actual.Match is not null ) ) { Assert.Fail( $"{Hex( source )}/{options} [{Hex( subject )}] start/defaults/mask={start}/{defaults}/{mask}: {expected.Kind} {expected.Captures}|{expected.Mark} vs {spans}|{mark}" ); }
					if ( actual.Match is { } match ) { Assert.Equal( pattern.CaptureInfo.CaptureCount + 1, match.Captures.Count ); Assert.Same( pattern.CaptureInfo, match.CaptureInfo ); }
				}
			}
		}
	}
	private static string NativeNames( PcreCaptureInfo info ) => String.Join( ";", info.Names.SelectMany( name => info.GetLookupGroupNumbers( name ).Select( number => String.Concat( Hex( name ), "=", number.ToString( CultureInfo.InvariantCulture ) ) ) ) );
	private static string CanonicalNativeNames( string table ) => String.Join( ";", table.Split( ';', StringSplitOptions.RemoveEmptyEntries ).OrderBy( entry => entry[..entry.IndexOf( '=', StringComparison.Ordinal )], StringComparer.Ordinal ) );
	private static string Hex( string value ) => String.Concat( value.Select( c => FormattableString.Invariant( $"{(int)c:X4}" ) ) );

	private static ushort[] Words( string value ) => value.Select( c => (ushort)c ).ToArray();
	private static string Spans( PcreWordMatch? match ) => match is null ? "" : String.Join( ",", match.Captures.Select( c => c is { } v ? FormattableString.Invariant( $"{v.CodeUnitIndex}:{v.CodeUnitLength}" ) : "-" ) );
}
