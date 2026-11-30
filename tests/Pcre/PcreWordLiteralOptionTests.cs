using System.Globalization;
using System.Text;
using Icod.Expressions.Pcre;
using Xunit;

namespace Icod.Expressions.Tests.Pcre;

public sealed class PcreWordLiteralOptionTests {
	[Theory]
	[InlineData( 0 )]
	[InlineData( 1 )]
	[InlineData( 2 )]
	[InlineData( 4 )]
	[InlineData( 8 )]
	[InlineData( 16 )]
	[InlineData( 32 )]
	[InlineData( 64 )]
	[InlineData( 128 )]
	public void LiteralOptionAcceptanceAgreesWithNative( int selection ) {
		var o = Selection( new() { Utf16 = true, AnyCrLfNewline = true, BsrAnyCrLf = true, Caseless = true, NoStartOptimize = true }, selection );
		var n = NativeLiteral( "a", "a", o );
		Assert.Equal( selection == 0 ? "M" : "E", n.Kind );
		var c = PcreWordLiteralCompiler.CompileLiteral( "a".AsMemory(), o );
		if ( selection == 0 ) { Assert.True( c.IsSuccess ); Assert.Equal( n.Captures, Spans( c.Pattern!.Match( "a".AsMemory() ).Match ) ); }
		else { Assert.Equal( (192, 0u), (n.ErrorCode, n.ErrorOffset) ); Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidSyntax, 0 ), c.Diagnostic ); Assert.Null( c.Pattern ); }
	}

	public static IEnumerable<object[]> Combinations() => Enumerable.Range( 0, 256 ).Select( n => new object[] { n } );
	[Theory]
	[MemberData( nameof( Combinations ) )]
	public void EveryCombinationKeepsNativeLiteralAcceptanceAcrossContextsAndPolicies( int selection ) {
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var context in Enumerable.Range( 0, 4 ) ) {
				CompareLiteral( "a+", "\r\na+😀", Selection( Context( utf, context ) with { Caseless = true, FirstLine = true, NoStartOptimize = true }, selection ), reject: selection != 0 );
			}
		}
	}

	public static IEnumerable<object[]> PreviousCases() {
		foreach ( var selection in Singles.Append( 255 ) ) {
			foreach ( var previous in Enumerable.Range( 0, 23 ).Select( n => 1 << n ).Append( 8388607 ) ) { yield return new object[] { selection, previous }; }
		}
	}
	[Theory]
	[MemberData( nameof( PreviousCases ) )]
	public void NewAndEarlierLiteralConflictsKeepTheSameNativePriority( int selection, int previous ) {
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var context in Enumerable.Range( 0, 4 ) ) {
				var o = Previous( Selection( Context( utf, context ) with { NoStartOptimize = true }, selection ), previous );
				Error( NativeLiteral( "\ud800", "\udfff", o ) );
				Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidSyntax, 0 ), PcreWordLiteralCompiler.CompileLiteral( "\ud800".AsMemory(), o with { MaxPatternLength = 0 } ).Diagnostic );
			}
		}
	}

	[Theory]
	[InlineData( 1 )]
	[InlineData( 2 )]
	[InlineData( 4 )]
	[InlineData( 8 )]
	[InlineData( 16 )]
	[InlineData( 32 )]
	[InlineData( 64 )]
	[InlineData( 128 )]
	[InlineData( 255 )]
	public void ConflictPrecedesLiteralTextLengthAndUtfValidationButRetainsManagedGuards( int selection ) {
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var context in Enumerable.Range( 0, 4 ) ) {
				var trace = new List<int>(); var o = Selection( Context( utf, context ) with { WorkObserver = trace.Add, Caseless = true, FirstLine = true, NoStartOptimize = true }, selection );
				foreach ( var source in new[] { "", "a", @"(*UTF16)(*UCP)\R", "\ud800", "a\udfff", "(\\", new string( 'a', 4096 ) } ) {
					Error( NativeLiteral( source, "\udfff", o ) ); var c = PcreWordLiteralCompiler.CompileLiteral( source.AsMemory(), o with { MaxPatternLength = 0 } );
					Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidSyntax, 0 ), c.Diagnostic ); Assert.Null( c.Pattern );
				}
				Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidSyntax, 0 ), PcreWordLiteralCompiler.CompileLiteral( new string( 'a', 4097 ).AsMemory(), o ).Diagnostic );
				foreach ( var work in new[] { 0, -1 } ) { Assert.Equal( PcreWordDiagnosticCode.InvalidWorkLimit, PcreWordLiteralCompiler.CompileLiteral( "\ud800".AsMemory(), o with { MatchWorkLimit = work } ).Diagnostic?.Code ); }
				using var cancel = new CancellationTokenSource(); cancel.Cancel(); Assert.Throws<OperationCanceledException>( () => PcreWordLiteralCompiler.CompileLiteral( "\ud800".AsMemory(), o with { MatchWorkLimit = 0 }, cancel.Token ) ); Assert.Empty( trace );
				var cleared = PcreWordLiteralCompiler.CompileLiteral( "a".AsMemory(), Selection( o, 0 ) ); Assert.True( cleared.IsSuccess ); Assert.NotNull( cleared.Pattern!.Match( "a".AsMemory() ).Match );
			}
		}
	}

	public static IEnumerable<object[]> AllowedCases() {
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var context in Enumerable.Range( 0, 4 ) ) {
				foreach ( var profile in Enumerable.Range( 0, 8 ) ) {
					foreach ( var source in new[] { "a+", "\n", "\r\n", @"(*UCP)\w", @"\R", "é😀" } ) { yield return new object[] { source, utf, context, profile }; }
				}
			}
		}
	}
	[Theory]
	[MemberData( nameof( AllowedCases ) )]
	public void AcceptedLiteralSettingsPreserveTextCasingFirstLineAndCrLfEntry( string source, bool utf, int context, int profile ) =>
		CompareLiteral( source, "\r\nA+é😀(*UCP)\\w\\R", Context( utf, context ) with { FirstLine = ( profile & 1 ) != 0, Caseless = ( profile & 2 ) != 0, NoStartOptimize = ( profile & 4 ) != 0 }, reject: false );

	public static IEnumerable<object[]> RegexCases() {
		var fixtures = new[] { ( 1, @"\w+", "éĀ A" ), ( 2, "[[Ā]||[a]]", "Āa" ), ( 4, @"(?=(?<x>a\K))a?", "za" ),
			( 8, @"(*UCP)\d", "٣3" ), ( 16, @"(*UCP)\s", "\u2003 " ), ( 32, @"(*UCP)\w", "éA" ),
			( 64, "(*UCP)[[:alpha:]]", "éA" ), ( 128, "(*UCP)[[:xdigit:]]", "ＦF" ) };
		foreach ( var (selection, pattern, subject) in fixtures ) {
			foreach ( var enabled in new[] { false, true } ) {
				foreach ( var utf in new[] { false, true } ) {
					foreach ( var prefix in new[] { "", "(*NO_JIT)" } ) {
						var source = !enabled && selection == 2 ? "[Āa]" : !enabled && selection == 4 ? @"(?=(?<x>a))a?" : pattern;
						yield return new object[] { String.Concat( prefix, source ), subject, enabled ? selection : 0, utf };
					}
				}
			}
		}
	}
	[Theory]
	[MemberData( nameof( RegexCases ) )]
	public void TheEightOptionsRetainTheirRegexMeaningsInBothDispatchModes( string source, string subject, int selection, bool utf ) {
		foreach ( var context in Enumerable.Range( 0, 4 ) ) { CompareRegex( source, subject, Selection( Context( utf, context ), selection ) ); }
	}

	[Theory]
	[MemberData( nameof( Combinations ) )]
	public void CombinedCallerClassesStillAgreeWithNativeOutsideLiteralEntry( int selection ) {
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var prefix in new[] { "", "(*NO_JIT)" } ) { CompareRegex( String.Concat( prefix, @"(*MARK:N)(?<x>[\w\d\s[:xdigit:]])" ), "é٣Ｆ A😀", Selection( Context( utf, 3 ), selection ) ); }
		}
	}

	[Theory]
	[InlineData( 0 )]
	[InlineData( 1 )]
	[InlineData( 2 )]
	[InlineData( 4 )]
	[InlineData( 8 )]
	[InlineData( 16 )]
	[InlineData( 32 )]
	[InlineData( 64 )]
	[InlineData( 128 )]
	[InlineData( 255 )]
	public void SevenNativeHelpersKeepEarlierMeaningsAndNewLiteralAndAsciiOptions( int selection ) {
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var context in Enumerable.Range( 0, 4 ) ) {
				var o = Selection( Context( utf, context ), selection ); var source = Words( "a" ); var subject = Words( "\ra" );
				foreach ( var defaults in new[] { 0, 63 } ) {
					var literals = NativeLiterals( "a", "\ra", o, defaults );
					var sequences = NativeSequences( "a", "\ra", o, defaults );
					var starts = PcreNative16Oracle.ExecuteSequenceStarts( source, subject, utf, defaults, ucp: o.Ucp, allowLookaroundBackslashK: o.AllowLookaroundBackslashK, altExtendedClass: o.AltExtendedClass, asciiBsD: o.AsciiBsD, asciiBsS: o.AsciiBsS, asciiBsW: o.AsciiBsW, asciiPosix: o.AsciiPosix, asciiDigit: o.AsciiDigit, anyCrLfNewline: o.AnyCrLfNewline, bsrAnyCrLf: o.BsrAnyCrLf );
					for ( var start = 0; start <= subject.Length; start++ ) {
						var literalRow = PcreNative16Oracle.ExecuteLiteralPolicies( source, subject, utf, (uint)start, defaults, ucp: o.Ucp, allowLookaroundBackslashK: o.AllowLookaroundBackslashK, altExtendedClass: o.AltExtendedClass, asciiBsD: o.AsciiBsD, asciiBsS: o.AsciiBsS, asciiBsW: o.AsciiBsW, asciiPosix: o.AsciiPosix, asciiDigit: o.AsciiDigit, anyCrLfNewline: o.AnyCrLfNewline, bsrAnyCrLf: o.BsrAnyCrLf );
						var row = PcreNative16Oracle.ExecuteSequencePolicies( source, subject, utf, (uint)start, defaults, ucp: o.Ucp, allowLookaroundBackslashK: o.AllowLookaroundBackslashK, altExtendedClass: o.AltExtendedClass, asciiBsD: o.AsciiBsD, asciiBsS: o.AsciiBsS, asciiBsW: o.AsciiBsW, asciiPosix: o.AsciiPosix, asciiDigit: o.AsciiDigit, anyCrLfNewline: o.AnyCrLfNewline, bsrAnyCrLf: o.BsrAnyCrLf );
						foreach ( var mask in new[] { 0, 1, 2, 4, 8, 16, 32, 63 } ) {
							EqualProtocol( NativeLiteral( "a", "\ra", o, defaults, mask, (uint)start ), literalRow[mask] ); EqualProtocol( literalRow[mask], literals[start * 64 + mask] );
							var n = PcreNative16Oracle.ExecuteSequence( source, subject, utf, (uint)start, defaults, mask, ucp: o.Ucp, allowLookaroundBackslashK: o.AllowLookaroundBackslashK, altExtendedClass: o.AltExtendedClass, asciiBsD: o.AsciiBsD, asciiBsS: o.AsciiBsS, asciiBsW: o.AsciiBsW, asciiPosix: o.AsciiPosix, asciiDigit: o.AsciiDigit, anyCrLfNewline: o.AnyCrLfNewline, bsrAnyCrLf: o.BsrAnyCrLf );
							EqualProtocol( n, row[mask] ); EqualProtocol( n, sequences[start * 64 + mask] ); if ( mask == 0 ) { EqualProtocol( n, starts[start] ); }
						}
					}
				}
			}
		}
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public void RejectedOptionsLeaveAllowedWorkCancellationAndReuseIntact( bool utf ) {
		var trace = new List<int>(); var o = Context( utf, 3 ) with { Caseless = true, NoStartOptimize = true, WorkObserver = trace.Add }; const string source = "a+"; const string subject = "A+";
		foreach ( var selection in Singles.Append( 255 ) ) { Assert.False( PcreWordLiteralCompiler.CompileLiteral( source.AsMemory(), Selection( o, selection ) ).IsSuccess ); } Assert.Empty( trace );
		var observed = Literal( source, o ).Match( subject.AsMemory() ); Assert.True( observed.IsSuccess ); Assert.NotNull( observed.Match ); var work = trace.Count; Assert.Equal( Enumerable.Range( 1, work ), trace );
		var exact = Literal( source, o with { WorkObserver = null, MatchWorkLimit = work } ).Match( subject.AsMemory() ); Assert.True( exact.IsSuccess ); Assert.Equal( Spans( observed.Match ), Spans( exact.Match ) ); Assert.Equal( PcreWordDiagnosticCode.MatchWorkLimitExceeded, Literal( source, o with { WorkObserver = null, MatchWorkLimit = work - 1 } ).Match( subject.AsMemory() ).Diagnostic?.Code );
		for ( var step = 1; step <= work; step++ ) { using var cancel = new CancellationTokenSource(); var stop = step; var p = Literal( source, o with { WorkObserver = n => { if ( n == stop ) { cancel.Cancel(); } } } ); Assert.Throws<OperationCanceledException>( () => p.Match( subject.AsMemory(), cancellationToken: cancel.Token ) ); Assert.Equal( Spans( observed.Match ), Spans( p.Match( subject.AsMemory() ).Match ) ); }
	}

	[Fact]
	public async Task AllowedLiteralsRetainOwnedSourceAndConcurrentOriginalUnitViews() {
		var source = "_\n😀_".ToCharArray(); var options = Context( true, 3 ); var c = PcreWordLiteralCompiler.CompileLiteral( source.AsMemory( 1, 3 ), options ); Assert.True( c.IsSuccess ); Array.Fill( source, 'z' ); var p = c.Pattern!;
		var input = "_\r\n😀_".ToCharArray(); var saved = p.Match( input.AsMemory( 1, 4 ) ).Match; Assert.NotNull( saved ); Array.Fill( input, 'z' );
		var rows = await Task.WhenAll( Enumerable.Range( 0, 32 ).Select( index => Task.Run( () => { var rejected = PcreWordLiteralCompiler.CompileLiteral( "a".AsMemory(), Selection( options, Singles[index % 8] ) ); Assert.False( rejected.IsSuccess ); return p.Match( "\r\n😀".AsMemory() ); } ) ) );
		Assert.All( rows, r => { Assert.True( r.IsSuccess ); Assert.Equal( "1:3", Spans( r.Match ) ); } ); Assert.Equal( "1:3", Spans( saved ) ); Assert.Empty( saved.CaptureInfo.Names ); Assert.Equal( 0, saved.CaptureInfo.CaptureCount );
	}

	[Theory]
	[InlineData( "D800", 0, -24 )]
	[InlineData( "0061DC00", 1, -26 )]
	[InlineData( "D8000061", 0, -25 )]
	public void ClearedFlagsRetainNativeUtfErrorsAndRawSurrogateText( string hex, int offset, int code ) {
		var source = new string( Enumerable.Range( 0, hex.Length / 4 ).Select( n => (char)UInt16.Parse( hex.AsSpan( n * 4, 4 ), NumberStyles.HexNumber, CultureInfo.InvariantCulture ) ).ToArray() );
		foreach ( var context in Enumerable.Range( 0, 4 ) ) {
			var utf = Context( true, context ); var n = NativeLiteral( source, "", utf ); Assert.Equal( ("E", code, (uint)offset), (n.Kind, n.ErrorCode, n.ErrorOffset) ); Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidUtf16Pattern, offset ), PcreWordLiteralCompiler.CompileLiteral( source.AsMemory(), utf ).Diagnostic );
			foreach ( var selection in Singles.Append( 255 ) ) { var o = Selection( utf, selection ); Error( NativeLiteral( source, "", o ) ); Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidSyntax, 0 ), PcreWordLiteralCompiler.CompileLiteral( source.AsMemory(), o ).Diagnostic ); }
			var raw = Context( false, context ); var rn = NativeLiteral( source, source, raw ); Assert.Equal( "M", rn.Kind ); Assert.Equal( rn.Captures, Spans( Literal( source, raw ).Match( source.AsMemory() ).Match ) );
		}
	}

	[Fact]
	public void LiteralConflictsAndAcceptedCoordinatesStayIndependentOfWidth() {
		foreach ( var selection in Singles.Append( 255 ) ) {
			var o = Selection( new() { Utf16 = true }, selection ); var b = PcreByteCompiler.Compile( "a"u8.ToArray(), new() { Literal = true, Utf8 = true, Ucp = o.Ucp, AltExtendedClass = o.AltExtendedClass, AllowLookaroundBackslashK = o.AllowLookaroundBackslashK, AsciiBsD = o.AsciiBsD, AsciiBsS = o.AsciiBsS, AsciiBsW = o.AsciiBsW, AsciiPosix = o.AsciiPosix, AsciiDigit = o.AsciiDigit } );
			Assert.Equal( PcreByteDiagnosticCode.InvalidSyntax, b.Diagnostic?.Code ); Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidSyntax, 0 ), PcreWordLiteralCompiler.CompileLiteral( "a".AsMemory(), o ).Diagnostic );
		}
		foreach ( var context in Enumerable.Range( 0, 4 ) ) {
			const string source = "\né😀"; const string subject = "\r\né😀"; var bytes = Encoding.UTF8.GetBytes( subject ); var b = PcreByteCompiler.Compile( Encoding.UTF8.GetBytes( source ), new() { Literal = true, Utf8 = true, AnyCrLfNewline = ( context & 1 ) != 0, BsrAnyCrLf = ( context & 2 ) != 0 } ); Assert.True( b.IsSuccess ); var bm = b.Pattern!.Match( bytes ); var wm = Literal( source, Context( true, context ) ).Match( subject.AsMemory() ); Assert.True( bm.IsSuccess ); Assert.True( wm.IsSuccess ); Assert.NotNull( bm.Match ); Assert.NotNull( wm.Match );
			var spans = String.Join( ",", bm.Match.Captures.Select( c => c is { } v ? FormattableString.Invariant( $"{v.ByteIndex}:{v.ByteLength}" ) : "-" ) ); var map = new PcreDualWidthCoordinates( bytes, subject ); Assert.Equal( map.ByteCaptures( spans ), map.WordCaptures( Spans( wm.Match ) ) );
		}
	}

	private static readonly int[] Singles = [1, 2, 4, 8, 16, 32, 64, 128];
	private static PcreWordOptions Context( bool utf, int context ) => new() { Utf16 = utf, AnyCrLfNewline = ( context & 1 ) != 0, BsrAnyCrLf = ( context & 2 ) != 0 };
	private static PcreMatchPolicy Policy( int mask ) => new() { Anchored = ( mask & 1 ) != 0, EndAnchored = ( mask & 2 ) != 0, NotEmpty = ( mask & 4 ) != 0, NotEmptyAtStart = ( mask & 8 ) != 0, NotBol = ( mask & 16 ) != 0, NotEol = ( mask & 32 ) != 0 };
	private static PcreCompiledWordPattern Literal( string text, PcreWordOptions options ) { var c = PcreWordLiteralCompiler.CompileLiteral( text.AsMemory(), options ); Assert.True( c.IsSuccess, c.Diagnostic?.ToString() ); return c.Pattern!; }
	private static void Error( PcreNative16Protocol p ) => Assert.Equal( ("E", 192, 0u), (p.Kind, p.ErrorCode, p.ErrorOffset) );
	private static void EqualProtocol( PcreNative16Protocol a, PcreNative16Protocol b ) => Assert.Equal( (a.Kind, a.ErrorCode, a.ErrorOffset, a.Captures, a.Mark, a.Names, a.Options), (b.Kind, b.ErrorCode, b.ErrorOffset, b.Captures, b.Mark, b.Names, b.Options) );
	private static PcreNative16Protocol[] NativeLiterals( string source, string subject, PcreWordOptions o, int defaults ) => PcreNative16Oracle.ExecuteLiteralStartPolicies( Words( source ), Words( subject ), o.Utf16, defaults,
		firstLine: o.FirstLine, caseless: o.Caseless, noStartOptimize: o.NoStartOptimize, anyCrLfNewline: o.AnyCrLfNewline, bsrAnyCrLf: o.BsrAnyCrLf,
		ucp: o.Ucp, altExtendedClass: o.AltExtendedClass, allowLookaroundBackslashK: o.AllowLookaroundBackslashK, asciiBsD: o.AsciiBsD, asciiBsS: o.AsciiBsS, asciiBsW: o.AsciiBsW, asciiPosix: o.AsciiPosix, asciiDigit: o.AsciiDigit );
	private static PcreNative16Protocol[] NativeSequences( string source, string subject, PcreWordOptions o, int defaults ) => PcreNative16Oracle.ExecuteSequenceStartPolicies( Words( source ), Words( subject ), o.Utf16, defaults,
		ucp: o.Ucp, altExtendedClass: o.AltExtendedClass, allowLookaroundBackslashK: o.AllowLookaroundBackslashK, anyCrLfNewline: o.AnyCrLfNewline, bsrAnyCrLf: o.BsrAnyCrLf,
		asciiBsD: o.AsciiBsD, asciiBsS: o.AsciiBsS, asciiBsW: o.AsciiBsW, asciiPosix: o.AsciiPosix, asciiDigit: o.AsciiDigit );
	private static void CompareLiteral( string source, string subject, PcreWordOptions options, bool reject ) {
		foreach ( var defaults in new[] { 0, 1, 2, 4, 8, 16, 32, 63 } ) {
			var o = options with { Policy = Policy( defaults ) }; var c = PcreWordLiteralCompiler.CompileLiteral( source.AsMemory(), o ); var native = NativeLiterals( source, subject, o, defaults );
			if ( reject ) { Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidSyntax, 0 ), c.Diagnostic ); Assert.Null( c.Pattern ); Assert.All( native, Error ); continue; }
			Assert.True( c.IsSuccess, c.Diagnostic?.ToString() ); Assert.All( native, n => Assert.True( n.Kind is "M" or "N" or "X" ) ); CompareMatches( source, subject, o, defaults, c.Pattern!, native );
		}
	}
	private static void CompareRegex( string source, string subject, PcreWordOptions options ) {
		foreach ( var defaults in new[] { 0, 1, 2, 4, 8, 16, 32, 63 } ) {
			var o = options with { Policy = Policy( defaults ) }; var c = PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), o ); Assert.True( c.IsSuccess, String.Concat( source, ": ", c.Diagnostic ) ); var n = NativeSequences( source, subject, o, defaults ); Assert.NotEqual( "E", n[0].Kind );
			if ( source.StartsWith( "(*NO_JIT)", StringComparison.Ordinal ) ) { Assert.All( n, value => Assert.Equal( (nuint)0, value.JitSize ) ); } CompareMatches( source, subject, o, defaults, c.Pattern!, n );
		}
	}
	private static void CompareMatches( string source, string subject, PcreWordOptions o, int defaults, PcreCompiledWordPattern p, PcreNative16Protocol[] native ) {
		Assert.Equal( String.Join( ";", p.CaptureInfo.Names.SelectMany( name => p.CaptureInfo.GetLookupGroupNumbers( name ).Select( number => String.Concat( Hex( name ), "=", number.ToString( CultureInfo.InvariantCulture ) ) ) ) ), String.Join( ";", native[0].Names.Split( ';', StringSplitOptions.RemoveEmptyEntries ).OrderBy( n => n[..n.IndexOf( '=', StringComparison.Ordinal )], StringComparer.Ordinal ) ) );
		for ( var start = 0; start <= subject.Length; start++ ) {
			if ( ( native[0].Options & 0x80000u ) != 0 && start < subject.Length && Char.IsLowSurrogate( subject[start] ) ) { continue; }
			for ( var mask = 0; mask < 64; mask++ ) {
				var n = native[start * 64 + mask]; Assert.True( n.Kind is "M" or "N", n.ToString() ); var m = p.Match( subject.AsMemory(), Policy( mask ), start ); Assert.True( m.IsSuccess, m.Diagnostic?.ToString() );
				if ( n.Captures != Spans( m.Match ) || n.Mark != ( m.Match is null ? "" : Hex( m.Match.MarkName ) ) || ( n.Kind == "M" ) != ( m.Match is not null ) ) { Assert.Fail( $"{Hex( source )}/{o} [{Hex( subject )}] {start}/{defaults}/{mask}: {n.Kind} {n.Captures}|{n.Mark} vs {Spans( m.Match )}|{m.Match?.MarkName}" ); }
				if ( m.Match is { } match ) { Assert.Same( p.CaptureInfo, match.CaptureInfo ); Assert.Equal( p.CaptureInfo.CaptureCount + 1, match.Captures.Count ); }
			}
		}
	}

	private static PcreWordOptions Previous( PcreWordOptions o, int flags ) => o with { DotAll = ( flags & 1 ) != 0, Multiline = ( flags & 2 ) != 0, NoAutoCapture = ( flags & 4 ) != 0, Ungreedy = ( flags & 8 ) != 0,
		Extended = ( flags & 16 ) != 0, ExtendedMore = ( flags & 32 ) != 0, DuplicateNames = ( flags & 64 ) != 0, MatchUnsetBackreference = ( flags & 128 ) != 0, DollarEndOnly = ( flags & 256 ) != 0, AltCircumflex = ( flags & 512 ) != 0,
		NoAutoPossess = ( flags & 1024 ) != 0, NoDotStarAnchor = ( flags & 2048 ) != 0, AltBsux = ( flags & 4096 ) != 0, ExtraAltBsux = ( flags & 8192 ) != 0, AltVerbNames = ( flags & 16384 ) != 0,
		BadEscapeIsLiteral = ( flags & 32768 ) != 0, AllowEmptyClass = ( flags & 65536 ) != 0, NeverUtf = ( flags & 131072 ) != 0, NeverUcp = ( flags & 262144 ) != 0, NeverBackslashC = ( flags & 524288 ) != 0, PythonOctal = ( flags & 1048576 ) != 0, NoBackslashZero = ( flags & 2097152 ) != 0, EscapedCrIsLf = ( flags & 4194304 ) != 0 };
	private static PcreNative16Protocol NativeLiteral( string source, string subject, PcreWordOptions o, int defaults = 0, int mask = 0, uint start = 0 ) => PcreNative16Oracle.ExecuteLiteral( Words( source ), Words( subject ), o.Utf16, start, defaults, mask,
		dotAll: o.DotAll, multiline: o.Multiline, noAutoCapture: o.NoAutoCapture, ungreedy: o.Ungreedy, extended: o.Extended, extendedMore: o.ExtendedMore, duplicateNames: o.DuplicateNames, matchUnsetBackreference: o.MatchUnsetBackreference, dollarEndOnly: o.DollarEndOnly, altCircumflex: o.AltCircumflex, noAutoPossess: o.NoAutoPossess, noDotStarAnchor: o.NoDotStarAnchor, altBsux: o.AltBsux, extraAltBsux: o.ExtraAltBsux, altVerbNames: o.AltVerbNames, badEscapeIsLiteral: o.BadEscapeIsLiteral, allowEmptyClass: o.AllowEmptyClass, neverUtf: o.NeverUtf, neverUcp: o.NeverUcp, neverBackslashC: o.NeverBackslashC, pythonOctal: o.PythonOctal, noBackslashZero: o.NoBackslashZero, escapedCrIsLf: o.EscapedCrIsLf,
		firstLine: o.FirstLine, caseless: o.Caseless, noStartOptimize: o.NoStartOptimize, anyCrLfNewline: o.AnyCrLfNewline, bsrAnyCrLf: o.BsrAnyCrLf,
		ucp: o.Ucp, altExtendedClass: o.AltExtendedClass, allowLookaroundBackslashK: o.AllowLookaroundBackslashK, asciiBsD: o.AsciiBsD, asciiBsS: o.AsciiBsS, asciiBsW: o.AsciiBsW, asciiPosix: o.AsciiPosix, asciiDigit: o.AsciiDigit );
	private static PcreWordOptions Selection( PcreWordOptions o, int mask ) => o with { Ucp = ( mask & 1 ) != 0, AltExtendedClass = ( mask & 2 ) != 0, AllowLookaroundBackslashK = ( mask & 4 ) != 0,
		AsciiBsD = ( mask & 8 ) != 0, AsciiBsS = ( mask & 16 ) != 0, AsciiBsW = ( mask & 32 ) != 0, AsciiPosix = ( mask & 64 ) != 0, AsciiDigit = ( mask & 128 ) != 0 };
	private static ushort[] Words( string text ) => text.Select( c => (ushort)c ).ToArray();
	private static string Hex( string text ) => String.Concat( text.Select( c => FormattableString.Invariant( $"{(int)c:X4}" ) ) );
	private static string Spans( PcreWordMatch? match ) => match is null ? "" : String.Join( ",", match.Captures.Select( c => c is { } v ? FormattableString.Invariant( $"{v.CodeUnitIndex}:{v.CodeUnitLength}" ) : "-" ) );
}
