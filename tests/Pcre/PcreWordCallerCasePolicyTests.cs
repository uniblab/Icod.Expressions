using System.Globalization;
using System.Text;
using Icod.Expressions.Pcre;
using Xunit;

namespace Icod.Expressions.Tests.Pcre;

public sealed class PcreWordCallerCasePolicyTests {
	[Theory]
	[InlineData( "K", "K", 3, 0, false, "N" )]
	[InlineData( "K", "K", 3, 1, false, "M" )]
	[InlineData( "K", "K", 3, 3, false, "N" )]
	[InlineData( "K", "k", 3, 2, false, "N" )]
	[InlineData( "K", "k", 3, 3, false, "M" )]
	[InlineData( "É", "é", 3, 3, false, "M" )]
	[InlineData( "Σ", "ς", 3, 3, false, "M" )]
	[InlineData( "𐐀", "𐐨", 1, 3, false, "M" )]
	[InlineData( "K", "K", 1, 1, true, "M" )]
	[InlineData( "K", "K", 1, 3, true, "N" )]
	[InlineData( "K", "k", 1, 2, true, "N" )]
	[InlineData( "(?-r)K", "K", 3, 3, false, "M" )]
	[InlineData( "(*CASELESS_RESTRICT)(?i)K", "K", 3, 0, false, "N" )]
	[InlineData( "(?ir)K", "K", 3, 0, false, "N" )]
	[InlineData( "K", "K", 3, 3, true, "E" )]
	public void CallerCaseAndRestrictionUseTheNativeFlagAndExtraContext( string source, string subject, int mode, int flags, bool literal, string kind ) {
		var o = Options( mode, flags ); var n = literal ? PcreNative16Oracle.ExecuteLiteral( Words( source ), Words( subject ), o.Utf16, 0, caseless: o.Caseless, ucp: o.Ucp, caselessRestricted: o.CaselessRestricted )
			: PcreNative16Oracle.ExecuteSequence( Words( source ), Words( subject ), o.Utf16, 0, ucp: o.Ucp, caseless: o.Caseless, caselessRestricted: o.CaselessRestricted ); Assert.Equal( kind, n.Kind );
		var c = literal ? PcreWordLiteralCompiler.CompileLiteral( source.AsMemory(), o ) : PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), o );
		if ( kind == "E" ) { Assert.Equal( (192, 0u), (n.ErrorCode, n.ErrorOffset) ); Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidSyntax, 0 ), c.Diagnostic ); }
		else { Assert.True( c.IsSuccess ); var m = c.Pattern!.Match( subject.AsMemory() ); Assert.True( m.IsSuccess ); Assert.Equal( n.Captures, Spans( m.Match ) ); Assert.Equal( kind == "M", m.Match is not null ); }
	}
	public static IEnumerable<object[]> RegexCases() {
		var fixtures = new (string Source, string Subject)[] {
			("K", "KKk"), ("ſ", "Sſs"), ("é", "Éé"), ("Σ", "ςΣσ"), ("𐐀", "𐐨𐐀"),
			("[K]", "KKk"), ("[a-z]", "KſK"), ("[^K]", "KKk"), ("[Σ]", "ςΣσ"),
			(@"\QKΣ\E", "KςKΣ"), (@"\p{Lu}", "KςKΣ"), ("(?[[K]|[Σ]])", "KςKΣ"),
			("[[K]||[Σ]]", "KςKΣ"),
			("(?-r)(?<x>K)", "KK"), ("(?r)(?<x>K)", "KK"), ("(?^i)(?<x>K)", "KK"),
			("(?i)(?-r:K)(?<x>K)", "KKKK"), ("(?r:K)|(?-r:(?<x>K))", "KK"),
			("(*CASELESS_RESTRICT)(?^i)(?<x>K)", "KK"), ("(*CASELESS_RESTRICT)(?-r)(?i)K", "KK"),
			("(*UTF16)(*UCP)(?-r)(?<x>K)", "KK"),
			(@"(?<x>K)\k<x>", "KKKK"), (@"(?<x>K)(?-r:\k<x>)", "KKKK"),
			("(?=(?<x>K))K", "KK"), ("(?<=(?<x>K))Σ", "KςKΣ"),
			("(?(DEFINE)(?<x>(?-r:K)))(?&x)", "KK"), ("(?r:K)(*COMMIT)X|(?-r:K)", "KKX"),
			("K(*PRUNE)X|(?<x>K)", "KK"), ("K(*MARK:K)(*SKIP:k)X|(?<K>K)", "KK")
		};
		foreach ( var mode in Enumerable.Range( 0, 4 ) ) {
			foreach ( var flags in Enumerable.Range( 0, 4 ) ) {
				foreach ( var prefix in new[] { "", "(*NO_JIT)" } ) {
					foreach ( var item in fixtures ) { yield return new object[] { String.Concat( prefix, item.Source ), item.Subject, mode, flags }; }
				}
			}
		}
	}
	[Theory]
	[MemberData( nameof( RegexCases ) )]
	public void CallerFlagsComposeWithClassesLexicalScopesReferencesCallsAndCuts( string source, string subject, int mode, int flags ) =>
		Compare( source, subject, Options( mode, flags ) with { AltExtendedClass = source.Contains( "||", StringComparison.Ordinal ) }, false );

	public static IEnumerable<object[]> LiteralCases() {
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var flags in Enumerable.Range( 0, 4 ) ) {
				foreach ( var text in new[] { "K", "ſ", "é", "Σ", "𐐀", "(?-r)K", "(*CASELESS_RESTRICT)" } ) { yield return new object[] { text, utf, flags }; }
			}
		}
	}
	[Theory]
	[MemberData( nameof( LiteralCases ) )]
	public void LiteralEntryAcceptsRestrictionWithoutInterpretingSourcePolicies( string source, bool utf, int flags ) {
		foreach ( var context in new[] { false, true } ) {
			foreach ( var limited in new[] { false, true } ) {
				Compare( source, String.Concat( "KSſÉς𐐨\r\n", source ), Options( utf ? 1 : 0, flags ) with { AnyCrLfNewline = context, BsrAnyCrLf = context, FirstLine = limited, NoStartOptimize = limited }, true );
			}
		}
	}

	[Theory]
	[InlineData( "K" )]
	[InlineData( "ſ" )]
	[InlineData( "Σ" )]
	public void RawCallerCasingAgreesAtEveryOriginalUnit( string source ) {
		foreach ( var flags in Enumerable.Range( 0, 4 ) ) {
			foreach ( var ucp in new[] { false, true } ) {
				var o = Options( ucp ? 2 : 0, flags ) with { Policy = Policy( 1 ) }; var p = Compile( source, o, false );
				for ( var first = 0; first < 65536; first += 4096 ) {
					var subject = new string( Enumerable.Range( first, 4096 ).Select( value => (char)value ).ToArray() );
					var native = PcreNative16Oracle.ExecuteSequenceStarts( Words( source ), Words( subject ), false, 1, ucp: ucp, caseless: o.Caseless, caselessRestricted: o.CaselessRestricted );
					for ( var start = 0; start < subject.Length; start++ ) { EqualMatch( native[start], p.Match( subject.AsMemory(), startOffset: start ), source ); }
				}
			}
		}
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public void RestrictionUsesTheSameFlagInAllSevenNativeEntryPoints( bool utf ) {
		foreach ( var flags in Enumerable.Range( 0, 4 ) ) {
			var o = Options( utf ? 1 : 0, flags ); var source = Words( "K" ); var subject = Words( "KKk" );
			foreach ( var defaults in new[] { 0, 63 } ) {
				var literals = Native( "K", "KKk", o, defaults, true ); var sequences = Native( "K", "KKk", o, defaults, false );
				var starts = PcreNative16Oracle.ExecuteSequenceStarts( source, subject, utf, defaults, caseless: o.Caseless, caselessRestricted: o.CaselessRestricted );
				for ( uint start = 0; start <= subject.Length; start++ ) {
					var literalRow = PcreNative16Oracle.ExecuteLiteralPolicies( source, subject, utf, start, defaults, caseless: o.Caseless, caselessRestricted: o.CaselessRestricted );
					var row = PcreNative16Oracle.ExecuteSequencePolicies( source, subject, utf, start, defaults, caseless: o.Caseless, caselessRestricted: o.CaselessRestricted );
					for ( var mask = 0; mask < 64; mask++ ) {
						var n = PcreNative16Oracle.ExecuteLiteral( source, subject, utf, start, defaults, mask, caseless: o.Caseless, caselessRestricted: o.CaselessRestricted ); EqualProtocol( n, literalRow[mask] ); EqualProtocol( n, literals[start * 64 + mask] );
						n = PcreNative16Oracle.ExecuteSequence( source, subject, utf, start, defaults, mask, caseless: o.Caseless, caselessRestricted: o.CaselessRestricted ); EqualProtocol( n, row[mask] ); EqualProtocol( n, sequences[start * 64 + mask] ); if ( mask == 0 ) { EqualProtocol( n, starts[start] ); }
					}
				}
			}
		}
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public void ExactWorkCancellationAndReuseKeepCallerCasing( bool literal ) {
		const string source = "KΣ"; const string subject = "Kςkς";
		var trace = new List<int>(); var o = Options( 1, 3 ) with { WorkObserver = trace.Add }; var p = Compile( source, o, literal ); var observed = p.Match( subject.AsMemory() ); Assert.NotNull( observed.Match ); var work = trace.Count; Assert.Equal( Enumerable.Range( 1, work ), trace );
		var exact = Compile( source, o with { WorkObserver = null, MatchWorkLimit = work }, literal ).Match( subject.AsMemory() ); Assert.True( exact.IsSuccess ); Assert.Equal( Spans( observed.Match ), Spans( exact.Match ) );
		Assert.Equal( PcreWordDiagnosticCode.MatchWorkLimitExceeded, Compile( source, o with { WorkObserver = null, MatchWorkLimit = work - 1 }, literal ).Match( subject.AsMemory() ).Diagnostic?.Code );
		for ( var step = 1; step <= work; step++ ) { using var cancel = new CancellationTokenSource(); var stop = step; var reusable = Compile( source, o with { WorkObserver = n => { if ( n == stop ) { cancel.Cancel(); } } }, literal ); Assert.Throws<OperationCanceledException>( () => reusable.Match( subject.AsMemory(), cancellationToken: cancel.Token ) ); Assert.Equal( Spans( observed.Match ), Spans( reusable.Match( subject.AsMemory() ).Match ) ); }
	}

	[Fact]
	public async Task CallerRestrictionRetainsOwnedSourceAndConcurrentSlicedSubjects() {
		var original = "_(?<x>KΣ)_".ToCharArray(); var compiled = PcreWordSequenceCompiler.CompileSequence( original.AsMemory( 1, original.Length - 2 ), Options( 1, 3 ) ); Assert.True( compiled.IsSuccess ); var p = compiled.Pattern!; Array.Fill( original, 'z' );
		var subject = "_Kςkς_".ToCharArray(); var saved = p.Match( subject.AsMemory( 1, 4 ) ).Match; Assert.NotNull( saved ); Array.Fill( subject, 'z' );
		var rows = await Task.WhenAll( Enumerable.Range( 0, 32 ).Select( _ => Task.Run( () => p.Match( "_Kςkς_".AsMemory( 1, 4 ) ) ) ) ); Assert.All( rows, row => { Assert.True( row.IsSuccess ); Assert.Equal( "2:2,2:2", Spans( row.Match ) ); } ); Assert.Equal( "2:2,2:2", Spans( saved ) ); Assert.Same( p.CaptureInfo, saved.CaptureInfo );
	}

	[Theory]
	[InlineData( "D800", 0, -24 )]
	[InlineData( "0061DC00", 1, -26 )]
	[InlineData( "D8000061", 0, -25 )]
	public void StrictUtfValidationRemainsWholeAndUsesOriginalOffsets( string hex, int offset, int error ) {
		var text = new string( Enumerable.Range( 0, hex.Length / 4 ).Select( i => (char)UInt16.Parse( hex.AsSpan( i * 4, 4 ), NumberStyles.HexNumber, CultureInfo.InvariantCulture ) ).ToArray() );
		foreach ( var literal in new[] { false, true } ) {
			var o = Options( 1, 3 ); var native = literal ? PcreNative16Oracle.ExecuteLiteral( Words( "K" ), Words( text ), true, 0, caseless: true, caselessRestricted: true ) : PcreNative16Oracle.ExecuteSequence( Words( "K" ), Words( text ), true, 0, caseless: true, caselessRestricted: true ); Assert.Equal( ("X", error), (native.Kind, native.ErrorCode) );
			Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidUtf16Subject, offset ), Compile( "K", o, literal ).Match( text.AsMemory() ).Diagnostic );
			var c = literal ? PcreWordLiteralCompiler.CompileLiteral( text.AsMemory(), o ) : PcreWordSequenceCompiler.CompileSequence( text.AsMemory(), o ); Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidUtf16Pattern, offset ), c.Diagnostic );
		}
	}

	[Fact]
	public void NativeLiteralConflictsAndIndependentExecutionGatesRemainExplicit() {
		var o = Options( 3, 3 ); var n = PcreNative16Oracle.ExecuteLiteral( Words( "\ud800" ), [], true, 0, ucp: true, caseless: true, caselessRestricted: true ); Assert.Equal( ("E", 192, 0u), (n.Kind, n.ErrorCode, n.ErrorOffset) );
		Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidSyntax, 0 ), PcreWordLiteralCompiler.CompileLiteral( "\ud800".AsMemory(), o with { MaxPatternLength = 0 } ).Diagnostic );
		foreach ( var source in new[] { "(*TURKISH_CASING)K", @"\C", "(*LIMIT_MATCH=10)K", "(?C1)K", "(*COMMIT:N)(?=K)." } ) { Assert.Equal( PcreWordDiagnosticCode.UnsupportedSyntax, PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), o ).Diagnostic?.Code ); }
		Assert.Equal( PcreWordDiagnosticCode.InvalidSyntax, PcreWordSequenceCompiler.CompileSequence( @"\x{d800}".AsMemory(), o ).Diagnostic?.Code );
	}

	[Fact]
	public void SourceUtfStillValidatesOriginalUnitsWithCallerRestriction() {
		foreach ( var flags in Enumerable.Range( 0, 4 ) ) {
			const string source = "(*CASELESS_RESTRICT)(*UTF16)(?-r)K\udfff"; var o = Options( 0, flags ); var offset = source.Length - 1;
			var n = PcreNative16Oracle.ExecuteSequence( Words( source ), [], false, 0, caseless: o.Caseless, caselessRestricted: o.CaselessRestricted ); Assert.Equal( "E", n.Kind ); Assert.Equal( (uint)offset, n.ErrorOffset );
			Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidUtf16Pattern, offset ), PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), o ).Diagnostic );
		}
	}

	[Theory]
	[InlineData( 0 )]
	[InlineData( 1 )]
	[InlineData( 2 )]
	[InlineData( 3 )]
	public void UtfWidthsAgreeInIndependentScalarCoordinates( int flags ) {
		foreach ( var source in new[] { "(?<x>K)", "(?^i)(?<x>K)", @"(?<x>Σ)\k<x>", "(?<x>𐐀)", "(?-r)(?<x>K)" } ) {
			const string subject = "KKςΣ𐐨"; var bytes = Encoding.UTF8.GetBytes( subject ); var o = Options( 3, flags );
			var b = PcreByteCompiler.Compile( Encoding.UTF8.GetBytes( source ), new() { Utf8 = true, Ucp = true, Caseless = o.Caseless, CaselessRestricted = o.CaselessRestricted } ); Assert.True( b.IsSuccess ); var bm = b.Pattern!.Match( bytes ); var wm = Compile( source, o, false ).Match( subject.AsMemory() ); Assert.True( bm.IsSuccess ); Assert.True( wm.IsSuccess );
			var captures = bm.Match is null ? "" : String.Join( ",", bm.Match.Captures.Select( c => c is { } v ? FormattableString.Invariant( $"{v.ByteIndex}:{v.ByteLength}" ) : "-" ) ); var map = new PcreDualWidthCoordinates( bytes, subject ); Assert.Equal( map.ByteCaptures( captures ), map.WordCaptures( Spans( wm.Match ) ) );
		}
	}

	private static void Compare( string source, string subject, PcreWordOptions options, bool literal ) {
		foreach ( var defaults in new[] { 0, 1, 2, 4, 8, 16, 32, 63 } ) {
			var o = options with { Policy = Policy( defaults ) }; var p = Compile( source, o, literal ); var native = Native( source, subject, o, defaults, literal ); Assert.NotEqual( "E", native[0].Kind );
			Assert.Equal( String.Join( ";", p.CaptureInfo.Names.SelectMany( name => p.CaptureInfo.GetLookupGroupNumbers( name ).Select( number => String.Concat( Hex( name ), "=", number.ToString( CultureInfo.InvariantCulture ) ) ) ) ), String.Join( ";", native[0].Names.Split( ';', StringSplitOptions.RemoveEmptyEntries ).OrderBy( n => n[..n.IndexOf( '=', StringComparison.Ordinal )], StringComparer.Ordinal ) ) );
			if ( source.StartsWith( "(*NO_JIT)", StringComparison.Ordinal ) && !literal ) { Assert.All( native, n => Assert.Equal( (nuint)0, n.JitSize ) ); }
			for ( var start = 0; start <= subject.Length; start++ ) {
				if ( ( native[0].Options & 0x80000u ) != 0 && start < subject.Length && Char.IsLowSurrogate( subject[start] ) ) { continue; }
				for ( var mask = 0; mask < 64; mask++ ) { EqualMatch( native[start * 64 + mask], p.Match( subject.AsMemory(), Policy( mask ), start ), source ); }
			}
		}
	}
	private static void EqualMatch( PcreNative16Protocol n, PcreWordMatchResult m, string source ) {
		Assert.True( m.IsSuccess, String.Concat( source, ": ", m.Diagnostic ) );
		Assert.Equal( (n.Kind, n.Captures, n.Mark), (m.Match is null ? "N" : "M", Spans( m.Match ), m.Match is null ? "" : Hex( m.Match.MarkName )) );
	}
	private static PcreCompiledWordPattern Compile( string source, PcreWordOptions o, bool literal ) { var c = literal ? PcreWordLiteralCompiler.CompileLiteral( source.AsMemory(), o ) : PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), o ); Assert.True( c.IsSuccess, String.Concat( source, ": ", c.Diagnostic ) ); return c.Pattern!; }
	private static PcreNative16Protocol[] Native( string source, string subject, PcreWordOptions o, int defaults, bool literal ) => literal
		? PcreNative16Oracle.ExecuteLiteralStartPolicies( Words( source ), Words( subject ), o.Utf16, defaults, caseless: o.Caseless, caselessRestricted: o.CaselessRestricted, anyCrLfNewline: o.AnyCrLfNewline, bsrAnyCrLf: o.BsrAnyCrLf, firstLine: o.FirstLine, noStartOptimize: o.NoStartOptimize )
		: PcreNative16Oracle.ExecuteSequenceStartPolicies( Words( source ), Words( subject ), o.Utf16, defaults, ucp: o.Ucp, caseless: o.Caseless, caselessRestricted: o.CaselessRestricted, altExtendedClass: o.AltExtendedClass );
	private static void EqualProtocol( PcreNative16Protocol a, PcreNative16Protocol b ) => Assert.Equal( (a.Kind, a.ErrorCode, a.ErrorOffset, a.Captures, a.Mark, a.Names, a.Options), (b.Kind, b.ErrorCode, b.ErrorOffset, b.Captures, b.Mark, b.Names, b.Options) );
	private static PcreMatchPolicy Policy( int mask ) => new() { Anchored = ( mask & 1 ) != 0, EndAnchored = ( mask & 2 ) != 0, NotEmpty = ( mask & 4 ) != 0, NotEmptyAtStart = ( mask & 8 ) != 0, NotBol = ( mask & 16 ) != 0, NotEol = ( mask & 32 ) != 0 };
	private static PcreWordOptions Options( int mode, int flags ) => new() { Utf16 = ( mode & 1 ) != 0, Ucp = ( mode & 2 ) != 0, Caseless = ( flags & 1 ) != 0, CaselessRestricted = ( flags & 2 ) != 0 };
	private static ushort[] Words( string text ) => text.Select( c => (ushort)c ).ToArray();
	private static string Hex( string text ) => String.Concat( text.Select( c => FormattableString.Invariant( $"{(int)c:X4}" ) ) );
	private static string Spans( PcreWordMatch? match ) => match is null ? "" : String.Join( ",", match.Captures.Select( c => c is { } v ? FormattableString.Invariant( $"{v.CodeUnitIndex}:{v.CodeUnitLength}" ) : "-" ) );
}
