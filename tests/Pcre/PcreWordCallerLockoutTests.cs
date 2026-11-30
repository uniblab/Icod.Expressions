using System.Globalization;
using System.Text;
using Icod.Expressions.PackageSmoke;
using Icod.Expressions.Pcre;
using Xunit;

namespace Icod.Expressions.Tests.Pcre;

public sealed class PcreWordCallerLockoutTests {
	[Theory]
	[InlineData( "(*UTF16)a", false, false, 1, false, "E" )]
	[InlineData( "a", true, false, 1, false, "E" )]
	[InlineData( "(*UCP)a", false, false, 2, false, "E" )]
	[InlineData( "a", false, true, 2, false, "E" )]
	[InlineData( @"\C", false, false, 4, false, "E" )]
	[InlineData( @"\C", false, false, 4, true, "N" )]
	[InlineData( @"\C", true, false, 4, true, "N" )]
	[InlineData( @"\Q\C\E", false, false, 4, false, "N" )]
	[InlineData( "a", false, false, 7, false, "M" )]
	public void CallerLockoutsUseNativeCompileAndRecoveryStages( string source, bool utf, bool ucp, int locks, bool bad, string kind ) {
		var o = Options( locks ) with { Utf16 = utf, Ucp = ucp, BadEscapeIsLiteral = bad };
		var n = PcreNative16Oracle.ExecuteSequence( Words( source ), Words( "a" ), utf, 0, ucp: ucp, badEscapeIsLiteral: bad, neverUtf: o.NeverUtf, neverUcp: o.NeverUcp, neverBackslashC: o.NeverBackslashC );
		Assert.Equal( kind, n.Kind ); var c = PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), o );
		if ( kind == "E" ) { Assert.False( c.IsSuccess ); Assert.Equal( PcreWordDiagnosticCode.InvalidSyntax, c.Diagnostic?.Code ); }
		else { Assert.True( c.IsSuccess, c.Diagnostic?.ToString() ); var m = c.Pattern!.Match( "a".AsMemory() ); Assert.True( m.IsSuccess ); Assert.Equal( n.Captures, Spans( m.Match ) ); }
	}
	public static IEnumerable<object[]> ModeCases() {
		var sources = new[] { "", "(?<x>a)", "(*UTF)a", "(*UTF16)a", "(*UCP)(?<x>a)", "(*UTF16)(*UCP)a", "(*UCP)(*UTF16)(*NO_JIT)a",
			"(*NO_START_OPT)(*UTF16)a", "(*UTF16)(*NO_START_OPT)(?^)a", @"(*UCP)(?^)\w", "(*UTF16)(*UCP)(?<x>Ā😀)",
			"(*UTF8)a", "\ud800", "(*UTF16)\ud800", "(*UCP)\ud800", "(*UTF16)a(", "(*NEVER_UTF)a", "(*NEVER_UCP)a", "(*NEVER_BACKSLASH_C)a" };
		foreach ( var mode in Enumerable.Range( 0, 4 ) ) {
			foreach ( var locks in Enumerable.Range( 0, 8 ) ) {
				foreach ( var prefix in new[] { "", "(*NO_JIT)" } ) {
					foreach ( var source in sources ) { yield return new object[] { String.Concat( prefix, source ), mode, locks }; }
				}
			}
		}
	}
	[Theory]
	[MemberData( nameof( ModeCases ) )]
	public void CallerAndEffectiveSourceModesKeepNativeGlobalLockoutStages( string source, int mode, int locks ) =>
		CompareNative( source, "zĀ😀a", Mode( Options( locks ), mode ) );

	public static IEnumerable<object[]> LexicalCases() {
		var cases = new (string Source, string Subject, bool Gate)[] {
			(@"\C", "X", true), (@"(?<x>\C)\k<x>", "XX", true), (@"(?=\C)\C", "X", true), (@"(*UTF16)\C", "X", true),
			(@"(?i:\C)", "c", true), (@"(?i)(?-i:\C)", "c", true), (@"\Q\C\E", @"\C", false),
			(@"[\Q\C\E]", "C", false), (@"[\C]", "C", false), (@"(?[ [\C] ])", "C", false),
			(@"(*MARK:\C)a", "a", false), ("(?x)# \\C\nC", "C", false), ("(?# \\C)C", "C", false),
			(@"(?(DEFINE)(?<x>\C))(?&x)", "C", true), (@"\C(*MARK:N)(*SKIP:N)X|a", "Ca", true), (@"\c\C", "C", false)
		};
		foreach ( var mode in Enumerable.Range( 0, 4 ) ) {
			foreach ( var blocked in new[] { false, true } ) {
				foreach ( var bad in new[] { false, true } ) {
					foreach ( var prefix in new[] { "", "(*NO_JIT)" } ) {
						foreach ( var item in cases ) { yield return new object[] { String.Concat( prefix, item.Source ), item.Subject, mode, blocked, bad, item.Gate }; }
					}
				}
			}
		}
	}
	[Theory]
	[MemberData( nameof( LexicalCases ) )]
	public void BackslashCLockoutRetainsRecoveryQuotingCommentsClassesAndUtfGate( string source, string subject, int mode, bool blocked, bool bad, bool gate ) =>
		CompareNative( source, subject, Mode( new() { NeverBackslashC = blocked, BadEscapeIsLiteral = bad }, mode ), gate );

	public static IEnumerable<object[]> ContextCases() {
		foreach ( var mode in Enumerable.Range( 0, 4 ) ) {
			foreach ( var blocked in new[] { false, true } ) {
				foreach ( var escapes in Enumerable.Range( 0, 4 ) ) {
					foreach ( var source in new[] { @"\C\u0041", @"(*MARK:\C)a", @"(*MARK:\u{100})\C", @"(?=(\C\K))C?", @"[[\C]||[]]" } ) {
						yield return new object[] { source, mode, blocked, escapes };
					}
				}
			}
		}
	}
	[Theory]
	[MemberData( nameof( ContextCases ) )]
	public void NewFlagsComposeWithExtraContextsAndLiteralOnlyNameEscapes( string source, int mode, bool blocked, int escapes ) =>
		CompareNative( source, "CAĀ", Mode( new() { NeverBackslashC = blocked, BadEscapeIsLiteral = true, AllowEmptyClass = true, AltExtendedClass = true,
			AltVerbNames = true, AltBsux = ( escapes & 1 ) != 0, ExtraAltBsux = ( escapes & 2 ) != 0, NoAutoPossess = true, AllowLookaroundBackslashK = true }, mode ),
			source is @"\C\u0041" or @"(*MARK:\u{100})\C" or @"(?=(\C\K))C?" );

	public static IEnumerable<object[]> CompositionCases() {
		foreach ( var locks in Enumerable.Range( 0, 8 ) ) {
			foreach ( var mode in Enumerable.Range( 0, 4 ) ) {
				foreach ( var earlier in new[] { 0, 1, 2, 4, 8, 16, 32, 64, 128, 256, 512, 1024, 2048, 4096, 8191 } ) { yield return new object[] { locks, mode, earlier }; }
			}
		}
	}
	[Theory]
	[MemberData( nameof( CompositionCases ) )]
	public void EarlierCallerPoliciesAndSourceResetRetainGlobalProhibitions( int locks, int mode, int earlier ) =>
		CompareNative( @"(*UTF16)(*UCP)(?J)(?^)(?i)(*MARK:\x41)\C(?<x>[^]?)\u0041|(?<x>a)?\k<x>", "c😀A\naa",
			Mode( Earlier( Options( locks ), earlier ) with { BadEscapeIsLiteral = true, AllowEmptyClass = true, ExtraAltBsux = true, AltVerbNames = true, FirstLine = true }, mode ), true );

	public static IEnumerable<object[]> LiteralCases() {
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var locks in Enumerable.Range( 0, 8 ) ) {
				foreach ( var source in new[] { "a", @"\C", "(*UTF16)a", "😀" } ) { yield return new object[] { source, utf, locks }; }
			}
		}
	}
	[Theory]
	[MemberData( nameof( LiteralCases ) )]
	public void AllThreeLockoutsRetainNativeLiteralConflicts( string source, bool utf, int locks ) {
		foreach ( var defaults in new[] { 0, 1, 2, 4, 8, 16, 32, 63 } ) {
			var o = Options( locks ) with { Utf16 = utf, FirstLine = true, NoStartOptimize = true, Policy = PcreMatchPolicyConsumer.Policy( defaults ) };
			const string subject = "a\\C😀"; var native = PcreNative16Oracle.ExecuteLiteralStartPolicies( Words( source ), Words( subject ), utf, defaults, firstLine: true, noStartOptimize: true,
				neverUtf: o.NeverUtf, neverUcp: o.NeverUcp, neverBackslashC: o.NeverBackslashC );
			var c = PcreWordLiteralCompiler.CompileLiteral( source.AsMemory(), o );
			if ( locks != 0 ) {
				Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidSyntax, 0 ), c.Diagnostic );
				Assert.All( native, n => Assert.Equal( ("E", 192, 0u), (n.Kind, n.ErrorCode, n.ErrorOffset) ) ); continue;
			}
			Assert.True( c.IsSuccess );
			for ( var start = 0; start <= subject.Length; start++ ) {
				if ( utf && start < subject.Length && Char.IsLowSurrogate( subject[start] ) ) { continue; }
				for ( var mask = 0; mask < 64; mask++ ) { var m = c.Pattern!.Match( subject.AsMemory(), PcreMatchPolicyConsumer.Policy( mask ), start ); Assert.True( m.IsSuccess ); Assert.Equal( native[start * 64 + mask].Captures, Spans( m.Match ) ); }
			}
		}
	}

	[Fact]
	public void TwentyLiteralConflictsKeepNativeAndManagedPriority() {
		var oldFlags = new[] { 0 }.Concat( Enumerable.Range( 0, 17 ).Select( bit => 1 << bit ) ).Append( 131071 );
		foreach ( var locks in Enumerable.Range( 1, 7 ) ) {
			foreach ( var flags in oldFlags ) {
				var o = LiteralConflicts( Options( locks ), flags ) with { Utf16 = true, NoStartOptimize = true, FirstLine = true };
				var n = PcreNative16Oracle.ExecuteLiteral( [0xD800], [], true, 0, dotAll: o.DotAll, multiline: o.Multiline, noAutoCapture: o.NoAutoCapture, ungreedy: o.Ungreedy, extended: o.Extended, extendedMore: o.ExtendedMore,
					duplicateNames: o.DuplicateNames, matchUnsetBackreference: o.MatchUnsetBackreference, dollarEndOnly: o.DollarEndOnly, altCircumflex: o.AltCircumflex, noAutoPossess: o.NoAutoPossess, noStartOptimize: true,
					noDotStarAnchor: o.NoDotStarAnchor, altBsux: o.AltBsux, extraAltBsux: o.ExtraAltBsux, altVerbNames: o.AltVerbNames, badEscapeIsLiteral: o.BadEscapeIsLiteral, allowEmptyClass: o.AllowEmptyClass,
					neverUtf: o.NeverUtf, neverUcp: o.NeverUcp, neverBackslashC: o.NeverBackslashC );
				Assert.Equal( ("E", 192, 0u), (n.Kind, n.ErrorCode, n.ErrorOffset) );
				Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidSyntax, 0 ), PcreWordLiteralCompiler.CompileLiteral( "\ud800".AsMemory(), o with { MaxPatternLength = 0 } ).Diagnostic );
				Assert.Equal( PcreWordDiagnosticCode.InvalidWorkLimit, PcreWordLiteralCompiler.CompileLiteral( "\ud800".AsMemory(), o with { MatchWorkLimit = 0 } ).Diagnostic?.Code );
				using var cancel = new CancellationTokenSource(); cancel.Cancel(); Assert.Throws<OperationCanceledException>( () => PcreWordLiteralCompiler.CompileLiteral( "a".AsMemory(), o, cancel.Token ) );
			}
		}
	}

	[Fact]
	public void EveryNativeHelperPreservesEarlierPositionsAndNewFlagBits() {
		foreach ( var locks in new[] { 0, 1, 2, 4, 7 } ) {
			foreach ( var utf in new[] { false, true } ) {
				foreach ( var defaults in new[] { 0, 63 } ) {
					var o = Options( locks ); const string source = @"\C"; const string subject = "CX";
					var batch = PcreNative16Oracle.ExecuteSequenceStartPolicies( Words( source ), Words( subject ), utf, defaults, badEscapeIsLiteral: true, neverUtf: o.NeverUtf, neverUcp: o.NeverUcp, neverBackslashC: o.NeverBackslashC );
					var starts = PcreNative16Oracle.ExecuteSequenceStarts( Words( source ), Words( subject ), utf, defaults, badEscapeIsLiteral: true, neverUtf: o.NeverUtf, neverUcp: o.NeverUcp, neverBackslashC: o.NeverBackslashC );
					for ( var start = 0; start <= subject.Length; start++ ) {
						var row = PcreNative16Oracle.ExecuteSequencePolicies( Words( source ), Words( subject ), utf, (uint)start, defaults, badEscapeIsLiteral: true, neverUtf: o.NeverUtf, neverUcp: o.NeverUcp, neverBackslashC: o.NeverBackslashC );
						foreach ( var mask in new[] { 0, 1, 2, 4, 8, 16, 32, 63 } ) {
							var single = PcreNative16Oracle.ExecuteSequence( Words( source ), Words( subject ), utf, (uint)start, defaults, mask, badEscapeIsLiteral: true, neverUtf: o.NeverUtf, neverUcp: o.NeverUcp, neverBackslashC: o.NeverBackslashC );
							EqualProtocol( single, row[mask] ); EqualProtocol( single, batch[start * 64 + mask] ); if ( mask == 0 ) { EqualProtocol( single, starts[start] ); }
							if ( single.Kind != "E" ) { Assert.Equal( (uint)( ( o.NeverUtf ? 0x1000 : 0 ) | ( o.NeverUcp ? 0x800 : 0 ) | ( o.NeverBackslashC ? 0x100000 : 0 ) ), single.Options & 0x101800u ); }
						}
					}
					var literal = PcreNative16Oracle.ExecuteLiteralStartPolicies( Words( "a" ), Words( "a" ), utf, defaults, neverUtf: o.NeverUtf, neverUcp: o.NeverUcp, neverBackslashC: o.NeverBackslashC );
					var literalRow = PcreNative16Oracle.ExecuteLiteralPolicies( Words( "a" ), Words( "a" ), utf, 0, defaults, neverUtf: o.NeverUtf, neverUcp: o.NeverUcp, neverBackslashC: o.NeverBackslashC );
					for ( var mask = 0; mask < 64; mask++ ) {
						var n = PcreNative16Oracle.ExecuteLiteral( Words( "a" ), Words( "a" ), utf, 0, defaults, mask, neverUtf: o.NeverUtf, neverUcp: o.NeverUcp, neverBackslashC: o.NeverBackslashC ); EqualProtocol( n, literal[mask] ); EqualProtocol( n, literalRow[mask] );
					}
				}
			}
		}
	}

	[Fact]
	public void UtfLockoutPrecedesEveryOriginalUnitAndUcpRetainsValidationPriority() {
		for ( var value = 0; value <= 0xFFFF; value++ ) {
			var source = new string( (char)value, 1 ); Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidSyntax, 0 ),
				PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), new() { Utf16 = true, NeverUtf = true } ).Diagnostic );
		}
		foreach ( var source in new[] { "\0", "Ā", "\ud800", "\udfff", "\uffff" } ) {
			var n = PcreNative16Oracle.ExecuteSequence( Words( source ), [], true, 0, neverUtf: true ); Assert.Equal( ("E", 174, 0u), (n.Kind, n.ErrorCode, n.ErrorOffset) );
		}
		Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidUtf16Pattern, 6 ), PcreWordSequenceCompiler.CompileSequence( "(*UCP)\ud800".AsMemory(), new() { Utf16 = true, NeverUcp = true } ).Diagnostic );
	}

	[Theory]
	[InlineData( @"\C(?<x>a)\k<x>", "Caa" )]
	[InlineData( @"(?<x>\C)[^]", "C😀" )]
	[InlineData( @"\C(*MARK:N)(*SKIP:N)X|a", "Ca" )]
	public void RecoveredCodeUnitEscapesKeepExactWorkCancellationAndReuse( string source, string subject ) {
		var trace = new List<int>(); var o = new PcreWordOptions { Utf16 = true, NeverUcp = true, NeverBackslashC = true, BadEscapeIsLiteral = true, AllowEmptyClass = true, WorkObserver = trace.Add };
		var observed = Compile( source, o ).Match( subject.AsMemory() ); Assert.True( observed.IsSuccess ); Assert.NotEmpty( trace ); var work = trace.Count;
		Assert.Equal( Enumerable.Range( 1, work ), trace ); var exact = Compile( source, o with { WorkObserver = null, MatchWorkLimit = work } ).Match( subject.AsMemory() ); Assert.True( exact.IsSuccess ); Assert.Equal( Spans( observed.Match ), Spans( exact.Match ) );
		Assert.Equal( PcreWordDiagnosticCode.MatchWorkLimitExceeded, Compile( source, o with { WorkObserver = null, MatchWorkLimit = work - 1 } ).Match( subject.AsMemory() ).Diagnostic?.Code );
		for ( var step = 1; step <= work; step++ ) {
			using var cancel = new CancellationTokenSource(); var stop = step; var p = Compile( source, o with { WorkObserver = n => { if ( n == stop ) { cancel.Cancel(); } } } );
			Assert.Throws<OperationCanceledException>( () => p.Match( subject.AsMemory(), cancellationToken: cancel.Token ) ); Assert.Equal( Spans( observed.Match ), Spans( p.Match( subject.AsMemory() ).Match ) );
		}
	}

	[Fact]
	public async Task AcceptedLockoutsPreserveOwnershipAuthoritativeViewsAndConcurrentReuse() {
		const string source = @"(*UTF16)\C(?<x>[^])"; var input = String.Concat( "\ud800", source, "\udfff" ).ToCharArray();
		var o = new PcreWordOptions { NeverUcp = true, NeverBackslashC = true, BadEscapeIsLiteral = true, AllowEmptyClass = true };
		var c = PcreWordSequenceCompiler.CompileSequence( input.AsMemory( 1, source.Length ), o ); Assert.True( c.IsSuccess ); Array.Fill( input, 'z' ); var p = c.Pattern!;
		var subject = "_C😀_".ToCharArray(); var saved = p.Match( subject.AsMemory( 1, 3 ) ).Match; Assert.NotNull( saved ); Array.Fill( subject, 'z' );
		var results = await Task.WhenAll( Enumerable.Range( 0, 32 ).Select( _ => Task.Run( () => p.Match( "C😀".AsMemory() ) ) ) );
		Assert.All( results, r => { Assert.True( r.IsSuccess ); Assert.Equal( "0:3,1:2", Spans( r.Match ) ); } ); Assert.Equal( "0:3,1:2", Spans( saved ) ); Assert.Equal( new[] { "x" }, saved.CaptureInfo.Names );
		var viewed = "_X😀_".ToCharArray(); var mutable = Compile( source, o with { WorkObserver = n => { if ( n == 1 ) { viewed[1] = 'C'; } } } ); Assert.Equal( "0:3,1:2", Spans( mutable.Match( viewed.AsMemory( 1, 3 ) ).Match ) );
	}

	[Fact]
	public void ExistingValidationWindowResourceAndAdmissionGatesRemainIndependent() {
		var o = new PcreWordOptions { Utf16 = true, NeverUcp = true, NeverBackslashC = true, BadEscapeIsLiteral = true };
		using var cancel = new CancellationTokenSource(); cancel.Cancel(); Assert.Throws<OperationCanceledException>( () => PcreWordSequenceCompiler.CompileSequence( "a".AsMemory(), Options( 7 ), cancel.Token ) );
		Assert.Equal( PcreWordDiagnosticCode.InvalidWorkLimit, PcreWordSequenceCompiler.CompileSequence( "\ud800".AsMemory(), o with { MatchWorkLimit = 0 } ).Diagnostic?.Code );
		Assert.Equal( PcreWordDiagnosticCode.PatternLengthLimitExceeded, PcreWordSequenceCompiler.CompileSequence( "(*UTF16)a".AsMemory(), Options( 7 ) with { MaxPatternLength = 0 } ).Diagnostic?.Code );
		Assert.Equal( PcreWordDiagnosticCode.PatternLengthLimitExceeded, PcreWordSequenceCompiler.CompileSequence( new string( 'a', 4097 ).AsMemory(), Options( 7 ) ).Diagnostic?.Code );
		Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidUtf16Pattern, 2 ), PcreWordSequenceCompiler.CompileSequence( "\\C\ud800".AsMemory(), o ).Diagnostic );
		var p = Compile( @"\C", o ); Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidUtf16Subject, 2 ), p.Match( "CX\ud800".AsMemory() ).Diagnostic );
		Assert.Equal( "1:1", Spans( p.Match( "\ud800C".AsMemory(), 1 ).Match ) ); Assert.Equal( "0:1", Spans( p.Match( "\ud800C\udfff".AsMemory( 1, 1 ) ).Match ) );
		foreach ( var start in new[] { -1, 1, 3 } ) { Assert.Equal( PcreWordDiagnosticCode.InvalidStartOffset, p.Match( "😀".AsMemory(), start ).Diagnostic?.Code ); }
		foreach ( var source in new[] { @"\C{65}", "(*TURKISH_CASING)a", "(*LIMIT_MATCH=10000)a", "(*COMMIT:N)(?=a).", @"\A(?(DEFINE)(?<x>(a)(*ACCEPT:N)b))(?&x(2))\2" } ) { Assert.Equal( PcreWordDiagnosticCode.UnsupportedSyntax, PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), o ).Diagnostic?.Code ); }
		Assert.Equal( PcreWordDiagnosticCode.UnsupportedSyntax, PcreWordSequenceCompiler.CompileSequence( @"\C".AsMemory(), o with { NeverBackslashC = false } ).Diagnostic?.Code );
	}

	[Fact]
	public void SharedLockoutRecoveryRetainsIndependentWidthCoordinates() {
		const string source = @"\C(?<x>é)😀\K[^]"; const string subject = "Cé😀字"; var bytes = Encoding.UTF8.GetBytes( subject );
		var b = PcreByteCompiler.Compile( Encoding.UTF8.GetBytes( source ), new() { Utf8 = true, NeverUcp = true, NeverBackslashC = true, BadEscapeIsLiteral = true, AllowEmptyClass = true } ); Assert.True( b.IsSuccess );
		var bm = b.Pattern!.Match( bytes ); var wm = Compile( source, new() { Utf16 = true, NeverUcp = true, NeverBackslashC = true, BadEscapeIsLiteral = true, AllowEmptyClass = true } ).Match( subject.AsMemory() ); Assert.True( bm.IsSuccess ); Assert.True( wm.IsSuccess ); Assert.NotNull( bm.Match ); Assert.NotNull( wm.Match );
		var spans = String.Join( ",", bm.Match.Captures.Select( x => x is { } v ? FormattableString.Invariant( $"{v.ByteIndex}:{v.ByteLength}" ) : "-" ) ); var map = new PcreDualWidthCoordinates( bytes, subject ); Assert.Equal( map.ByteCaptures( spans ), map.WordCaptures( Spans( wm.Match ) ) );
	}
	[Theory]
	[InlineData( "005B005C0043005D", 0, 0, false, false, 107, 3, "InvalidSyntax", 1 )]
	[InlineData( "0028002A005500540046003100360029D800", 0, 0, false, false, -24, 8, "InvalidUtf16Pattern", 8 )]
	[InlineData( "0061", 0, 0, true, true, 192, 0, "InvalidSyntax", 0 )]
	[InlineData( "0028002A0055005400460031003600290061", 0, 0, true, true, 192, 0, "InvalidSyntax", 0 )]
	[InlineData( "0028002A00550043005000290061", 0, 0, true, true, 192, 0, "InvalidSyntax", 0 )]
	[InlineData( "0028002A00550054004600290028002A00550043005000290061", 0, 0, true, true, 192, 0, "InvalidSyntax", 0 )]
	[InlineData( "0028002A00550043005000290028002A0055005400460031003600290028002A004E004F005F004A0049005400290061", 0, 0, true, true, 192, 0, "InvalidSyntax", 0 )]
	[InlineData( "0028002A004E004F005F004A0049005400290028002A0055005400460031003600290061", 0, 0, true, true, 192, 0, "InvalidSyntax", 0 )]
	[InlineData( "0028002A0055005400460031003600290028002A004E004F005F004A0049005400290028002A00550043005000290061", 0, 0, true, true, 192, 0, "InvalidSyntax", 0 )]
	[InlineData( "005C0043", 0, 0, true, true, 192, 0, "InvalidSyntax", 0 )]
	[InlineData( "005B005C0043005D", 0, 0, true, true, 192, 0, "InvalidSyntax", 0 )]
	[InlineData( "0028002A004D00410052004B003A005C004300290061", 0, 0, true, true, 192, 0, "InvalidSyntax", 0 )]
	[InlineData( "D800", 0, 0, true, true, 192, 0, "InvalidSyntax", 0 )]
	[InlineData( "0028002A005500540046003100360029D800", 0, 0, true, true, 192, 0, "InvalidSyntax", 0 )]
	[InlineData( "0028002A0055004300500029D800", 0, 0, true, true, 192, 0, "InvalidSyntax", 0 )]
	[InlineData( "0028002A0055005400460031003600290061", 0, 1, false, false, 174, 8, "InvalidSyntax", 8 )]
	[InlineData( "0028002A00550054004600290028002A00550043005000290061", 0, 1, false, false, 174, 12, "InvalidSyntax", 12 )]
	[InlineData( "0028002A00550043005000290028002A0055005400460031003600290028002A004E004F005F004A0049005400290061", 0, 1, false, false, 174, 23, "InvalidSyntax", 23 )]
	[InlineData( "0028002A004E004F005F004A0049005400290028002A0055005400460031003600290061", 0, 1, false, false, 174, 17, "InvalidSyntax", 17 )]
	[InlineData( "0028002A0055005400460031003600290028002A004E004F005F004A0049005400290028002A00550043005000290061", 0, 1, false, false, 174, 23, "InvalidSyntax", 23 )]
	[InlineData( "0028002A005500540046003100360029D800", 0, 1, false, false, 174, 8, "InvalidSyntax", 8 )]
	[InlineData( "0028002A00550043005000290061", 0, 2, false, false, 175, 6, "InvalidSyntax", 6 )]
	[InlineData( "0028002A00550054004600290028002A00550043005000290061", 0, 2, false, false, 175, 12, "InvalidSyntax", 12 )]
	[InlineData( "0028002A00550043005000290028002A0055005400460031003600290028002A004E004F005F004A0049005400290061", 0, 2, false, false, 175, 23, "InvalidSyntax", 23 )]
	[InlineData( "0028002A0055005400460031003600290028002A004E004F005F004A0049005400290028002A00550043005000290061", 0, 2, false, false, 175, 23, "InvalidSyntax", 23 )]
	[InlineData( "0028002A0055004300500029D800", 0, 2, false, false, 175, 6, "InvalidSyntax", 6 )]
	[InlineData( "005C0043", 0, 4, false, false, 183, 2, "InvalidSyntax", 0 )]
	[InlineData( "D800", 1, 0, false, false, -24, 0, "InvalidUtf16Pattern", 0 )]
	[InlineData( "0028002A0055004300500029D800", 1, 0, false, false, -24, 6, "InvalidUtf16Pattern", 6 )]
	[InlineData( "0061", 1, 1, false, false, 174, 0, "InvalidSyntax", 0 )]
	[InlineData( "0028002A00550043005000290061", 1, 1, false, false, 174, 6, "InvalidSyntax", 6 )]
	[InlineData( "005C0043", 1, 1, false, false, 174, 0, "InvalidSyntax", 0 )]
	[InlineData( "005B005C0043005D", 1, 1, false, false, 174, 0, "InvalidSyntax", 0 )]
	[InlineData( "0028002A004D00410052004B003A005C004300290061", 1, 1, false, false, 174, 0, "InvalidSyntax", 0 )]
	[InlineData( "D800", 1, 1, false, false, 174, 0, "InvalidSyntax", 0 )]
	[InlineData( "0028002A0055004300500029D800", 1, 1, false, false, 174, 6, "InvalidSyntax", 6 )]
	[InlineData( "0061", 2, 2, false, false, 175, 0, "InvalidSyntax", 0 )]
	[InlineData( "0028002A0055005400460031003600290061", 2, 2, false, false, 175, 8, "InvalidSyntax", 8 )]
	[InlineData( "0028002A004E004F005F004A0049005400290028002A0055005400460031003600290061", 2, 2, false, false, 175, 17, "InvalidSyntax", 17 )]
	[InlineData( "005C0043", 2, 2, false, false, 175, 0, "InvalidSyntax", 0 )]
	[InlineData( "005B005C0043005D", 2, 2, false, false, 175, 0, "InvalidSyntax", 0 )]
	[InlineData( "0028002A004D00410052004B003A005C004300290061", 2, 2, false, false, 175, 0, "InvalidSyntax", 0 )]
	[InlineData( "D800", 2, 2, false, false, 175, 0, "InvalidSyntax", 0 )]
	public void NativeErrorsPinGlobalPriorityAndOriginalManagedOffsets( string hex, int mode, int locks, bool bad, bool literal, int code, int offset, string managedCode, int managedOffset ) {
		var source = new string( Enumerable.Range( 0, hex.Length / 4 ).Select( n => (char)UInt16.Parse( hex.AsSpan( n * 4, 4 ), NumberStyles.HexNumber, CultureInfo.InvariantCulture ) ).ToArray() );
		var o = Mode( Options( locks ), mode ) with { BadEscapeIsLiteral = bad };
		var native = literal ? PcreNative16Oracle.ExecuteLiteral( Words( source ), [], o.Utf16, 0, badEscapeIsLiteral: bad, neverUtf: o.NeverUtf, neverUcp: o.NeverUcp, neverBackslashC: o.NeverBackslashC )
			: PcreNative16Oracle.ExecuteSequence( Words( source ), [], o.Utf16, 0, ucp: o.Ucp, badEscapeIsLiteral: bad, neverUtf: o.NeverUtf, neverUcp: o.NeverUcp, neverBackslashC: o.NeverBackslashC );
		Assert.Equal( ("E", code, (uint)offset), (native.Kind, native.ErrorCode, native.ErrorOffset) );
		var result = literal ? PcreWordLiteralCompiler.CompileLiteral( source.AsMemory(), o ) : PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), o );
		Assert.Equal( new PcreWordDiagnostic( Enum.Parse<PcreWordDiagnosticCode>( managedCode ), managedOffset ), result.Diagnostic );
	}
	private static PcreWordOptions Mode( PcreWordOptions options, int mode ) => options with { Utf16 = ( mode & 1 ) != 0, Ucp = ( mode & 2 ) != 0 };
	private static PcreWordOptions LiteralConflicts( PcreWordOptions o, int flags ) => o with { DotAll = ( flags & 1 ) != 0, Multiline = ( flags & 2 ) != 0, NoAutoCapture = ( flags & 4 ) != 0, Ungreedy = ( flags & 8 ) != 0,
		Extended = ( flags & 16 ) != 0, ExtendedMore = ( flags & 32 ) != 0, DuplicateNames = ( flags & 64 ) != 0, MatchUnsetBackreference = ( flags & 128 ) != 0, DollarEndOnly = ( flags & 256 ) != 0, AltCircumflex = ( flags & 512 ) != 0,
		NoAutoPossess = ( flags & 1024 ) != 0, NoDotStarAnchor = ( flags & 2048 ) != 0, AltBsux = ( flags & 4096 ) != 0, ExtraAltBsux = ( flags & 8192 ) != 0, AltVerbNames = ( flags & 16384 ) != 0,
		BadEscapeIsLiteral = ( flags & 32768 ) != 0, AllowEmptyClass = ( flags & 65536 ) != 0 };
	private static PcreWordOptions Earlier( PcreWordOptions o, int flags ) => o with { DotAll = ( flags & 1 ) != 0, Multiline = ( flags & 2 ) != 0, NoAutoCapture = ( flags & 4 ) != 0, Ungreedy = ( flags & 8 ) != 0,
		Extended = ( flags & 16 ) != 0, ExtendedMore = ( flags & 32 ) != 0, DuplicateNames = ( flags & 64 ) != 0, MatchUnsetBackreference = ( flags & 128 ) != 0, DollarEndOnly = ( flags & 256 ) != 0, AltCircumflex = ( flags & 512 ) != 0,
		NoAutoPossess = ( flags & 1024 ) != 0, NoStartOptimize = ( flags & 2048 ) != 0, NoDotStarAnchor = ( flags & 4096 ) != 0 };
	private static PcreCompiledWordPattern Compile( string source, PcreWordOptions options ) {
		var result = PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), options );
		Assert.True( result.IsSuccess, String.Concat( source, ": ", result.Diagnostic ) ); return result.Pattern!;
	}
	private static void EqualProtocol( PcreNative16Protocol expected, PcreNative16Protocol actual ) =>
		Assert.Equal( (expected.Kind, expected.ErrorCode, expected.ErrorOffset, expected.Captures, expected.Mark, expected.Names, expected.Options),
			(actual.Kind, actual.ErrorCode, actual.ErrorOffset, actual.Captures, actual.Mark, actual.Names, actual.Options) );
	private static void CompareNative( string source, string subject, PcreWordOptions options, bool utfCodeUnitGate = false ) {
		foreach ( var defaults in new[] { 0, 1, 2, 4, 8, 16, 32, 63 } ) {
			var configured = options with { Policy = PcreMatchPolicyConsumer.Policy( defaults ) };
			var compiled = PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), configured );
			var native = PcreNative16Oracle.ExecuteSequenceStartPolicies( Words( source ), Words( subject ), options.Utf16, defaults, options.Ucp,
					options.AllowLookaroundBackslashK, options.DotAll, options.Multiline, options.NoAutoCapture, options.Ungreedy, options.Extended, options.ExtendedMore,
					options.AltExtendedClass, options.DuplicateNames, options.MatchUnsetBackreference, options.DollarEndOnly, options.AltCircumflex, options.FirstLine, options.Caseless, options.NoAutoPossess, options.NoStartOptimize, options.NoDotStarAnchor, options.AltBsux, options.ExtraAltBsux, options.AltVerbNames, options.BadEscapeIsLiteral, options.AllowEmptyClass, options.NeverUtf, options.NeverUcp, options.NeverBackslashC );
			if ( native[0].Kind == "E" ) { Assert.False( compiled.IsSuccess ); Assert.NotNull( compiled.Diagnostic ); Assert.Null( compiled.Pattern ); continue; }
			if ( utfCodeUnitGate && ( native[0].Options & 0x80000u ) != 0 && !options.NeverBackslashC ) {
				Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.UnsupportedSyntax, source.IndexOf( @"\C", StringComparison.Ordinal ) ), compiled.Diagnostic ); continue;
			}
			Assert.True( compiled.IsSuccess, String.Concat( source, ": ", compiled.Diagnostic ) ); var pattern = compiled.Pattern!;
			Assert.Equal( NativeNames( pattern.CaptureInfo ), CanonicalNativeNames( native[0].Names ) );
			for ( var start = 0; start <= subject.Length; start++ ) {
				if ( ( native[0].Options & 0x80000u ) != 0 && start < subject.Length && Char.IsLowSurrogate( subject[start] ) ) { continue; }
				for ( var mask = 0; mask < 64; mask++ ) {
					var expected = native[start * 64 + mask]; if ( expected.Kind is not ( "M" or "N" ) ) { Assert.Fail( $"{source}: {expected}" ); }
					if ( source.Contains( "(*NO_JIT)", StringComparison.Ordinal ) ) { Assert.Equal( (nuint)0, expected.JitSize ); }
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
	private static PcreWordOptions Options( int locks ) => new() { NeverUtf = ( locks & 1 ) != 0, NeverUcp = ( locks & 2 ) != 0, NeverBackslashC = ( locks & 4 ) != 0 };
	private static string Hex( string value ) => String.Concat( value.Select( c => FormattableString.Invariant( $"{(int)c:X4}" ) ) );
	private static ushort[] Words( string value ) => value.Select( c => (ushort)c ).ToArray();
	private static string Spans( PcreWordMatch? match ) => match is null ? "" : String.Join( ",", match.Captures.Select( c => c is { } v
		? FormattableString.Invariant( $"{v.CodeUnitIndex}:{v.CodeUnitLength}" ) : "-" ) );
}
