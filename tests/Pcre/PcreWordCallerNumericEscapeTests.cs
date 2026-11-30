using System.Globalization;
using System.Text;
using Icod.Expressions.PackageSmoke;
using Icod.Expressions.Pcre;
using Xunit;

namespace Icod.Expressions.Tests.Pcre;

public sealed class PcreWordCallerNumericEscapeTests {
	[Theory]
	[InlineData( @"\777", "ǿ", false, 1, false, "E" )]
	[InlineData( @"\777", "777", true, 1, true, "M" )]
	[InlineData( @"\0", "\0", false, 2, false, "E" )]
	[InlineData( @"\0", "0", true, 2, true, "M" )]
	[InlineData( @"[\777]", "ǿ", true, 1, false, "E" )]
	[InlineData( @"\10", "\n", true, 1, false, "E" )]
	[InlineData( @"\00", "\0", true, 3, false, "M" )]
	[InlineData( @"\777", "ǿ", false, 0, false, "M" )]
	[InlineData( @"\o{777}", "ǿ", true, 3, false, "M" )]
	public void CallerNumericPoliciesUseNativeWordGrammar( string source, string subject, bool utf, int flags, bool bad, string kind ) {
		var o = Options( flags ) with { Utf16 = utf, BadEscapeIsLiteral = bad }; var n = Native( source, subject, o ); Assert.Equal( kind, n.Kind );
		var c = PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), o );
		if ( kind == "E" ) { Assert.False( c.IsSuccess ); Assert.Equal( PcreWordDiagnosticCode.InvalidSyntax, c.Diagnostic?.Code ); }
		else { Assert.True( c.IsSuccess, c.Diagnostic?.ToString() ); var m = c.Pattern!.Match( subject.AsMemory() ); Assert.True( m.IsSuccess ); Assert.Equal( n.Captures, Spans( m.Match ) ); }
	}
	public static IEnumerable<object[]> EscapeCases() {
		var cases = new (string Source, string Subject)[] {
			(@"\0", "\0"), (@"\00", "\0"), (@"\0000", "\00"), (@"\08", "\08"), (@"\09", "\09"), (@"\0777", "?7"),
			(@"\377", "ÿ"), (@"\400", "Ā400"), (@"\777", "ǿ777"), (@"\7777", "ǿ7777"), (@"\1234", "S4"),
			(@"\10", "\n"), (@"\18", "\u00018"), (@"\8", "8"), (@"\9", "9"), (@"\65535", "ƭ35 65535"),
			(@"\80000", "80000"), (@"\g{65535}", "g{65535}"), (@"\g{65536}", "g{65536}"), (@"\o{777}", "ǿ"),
			(@"\x{0}", "\0"), (@"\o{0}", "\0"), (@"(?<x>\101)\k<x>", "AA"), (@"(a)\1", "aa"),
			(@"\Q\0\777\E", @"\0\777"), (@"\c\0", "\u001c0"), (@"\\0", @"\0"), (@"\0{2}", String.Concat( "\0\0", "00" )),
			(@"\0\R(*SKIP)X|a", "\0\na"), (@"(?i:\101)", "a"), (@"\o{177777}", "\uffff"), (@"\o{154000}", "\ud800")
		};
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var flags in Enumerable.Range( 0, 4 ) ) {
				foreach ( var bad in new[] { false, true } ) {
					foreach ( var prefix in new[] { "", "(*NO_JIT)" } ) {
						foreach ( var item in cases ) { yield return new object[] { String.Concat( prefix, item.Source ), item.Subject, utf, flags, bad }; }
					}
				}
			}
		}
	}
	[Theory]
	[MemberData( nameof( EscapeCases ) )]
	public void NumericTokensKeepNativeOctalReferenceAndRecoveryBoundaries( string source, string subject, bool utf, int flags, bool bad ) =>
		CompareNative( source, subject, Options( flags ) with { Utf16 = utf, BadEscapeIsLiteral = bad } );

	public static IEnumerable<object[]> ClassCases() {
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var flags in Enumerable.Range( 0, 4 ) ) {
				foreach ( var bad in new[] { false, true } ) {
					foreach ( var prefix in new[] { "", "(*NO_JIT)" } ) {
						foreach ( var source in new[] { @"[\0]", @"[\00-\17]", @"[\777]", @"[\8\9]", @"[\0-a]", @"[a-\0]", @"[\o{777}]",
							@"[[\0]||[a]]", @"[[\777]--[a]]", @"(?[ [\0] ])", @"(?[ [\777] ])", @"(?[ [a] ])\0" } ) {
							yield return new object[] { String.Concat( prefix, source ), utf, flags, bad };
						}
					}
				}
			}
		}
	}
	[Theory]
	[MemberData( nameof( ClassCases ) )]
	public void OrdinaryUtsAndPerlClassesRetainNumericErrorOwnershipAndRecovery( string source, bool utf, int flags, bool bad ) =>
		CompareNative( source, "\0a0789ǿ", Options( flags ) with { Utf16 = utf, BadEscapeIsLiteral = bad, AltExtendedClass = true } );

	public static IEnumerable<object[]> NameCases() {
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var flags in Enumerable.Range( 0, 4 ) ) {
				foreach ( var bad in new[] { false, true } ) {
					foreach ( var prefix in new[] { "", "(*NO_JIT)" } ) {
						foreach ( var source in new[] { @"(*MARK:\0)(?<x>a)", @"(*MARK:\00)(?<x>a)", @"(*MARK:\101)(?<x>a)", @"(*MARK:\777)a", @"(*MARK:\o{777})a",
							@"a(*MARK:\0)b(*SKIP:\00)X|b", @"a(*MARK:\101)b(*SKIP:A)X|ab", @"(a)(*MARK:\1)" } ) { yield return new object[] { String.Concat( prefix, source ), utf, flags, bad }; }
					}
				}
			}
		}
	}
	[Theory]
	[MemberData( nameof( NameCases ) )]
	public void AlternateNamesUseNumericPoliciesWithoutGeneralBadEscapeRecovery( string source, bool utf, int flags, bool bad ) =>
		CompareNative( source, "zab", Options( flags ) with { Utf16 = utf, BadEscapeIsLiteral = bad, AltVerbNames = true } );

	public static IEnumerable<object[]> CompositionCases() {
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var flags in Enumerable.Range( 0, 4 ) ) {
				foreach ( var prefix in new[] { "", "(*NO_JIT)" } ) {
					foreach ( var earlier in new[] { 0, 1, 2, 4, 8, 16, 32, 64, 128, 256, 512, 1024, 2048, 4096, 8191 } ) { yield return new object[] { utf, flags, prefix, earlier }; }
				}
			}
		}
	}
	[Theory]
	[MemberData( nameof( CompositionCases ) )]
	public void EarlierCallerFlagsAndSourceResetPreserveBothNumericPolicies( bool utf, int flags, string prefix, int earlier ) =>
		CompareNative( String.Concat( prefix, @"(*UTF16)(*UCP)(?J)(?^)(?i)(*MARK:\x41)(?<x>\101)\0[^]?\u0041|(?<x>b)?\k<x>" ), "A\0😀A\nA0AA\nbb",
			Earlier( Options( flags ), earlier ) with { Utf16 = utf, ExtraAltBsux = true, AltVerbNames = true, BadEscapeIsLiteral = true, AllowEmptyClass = true, FirstLine = true } );

	public static IEnumerable<object[]> SourceModeCases() {
		foreach ( var mode in Enumerable.Range( 0, 4 ) ) {
			foreach ( var flags in Enumerable.Range( 0, 4 ) ) {
				foreach ( var bad in new[] { false, true } ) {
					foreach ( var prefix in new[] { "", "(*UCP)", "(*UTF16)", "(*UTF16)(*UCP)" } ) { yield return new object[] { prefix, mode, flags, bad }; }
				}
			}
		}
	}
	[Theory]
	[MemberData( nameof( SourceModeCases ) )]
	public void CallerUcpAndSourceModesComposeWithResetAndNumericRecovery( string prefix, int mode, int flags, bool bad ) =>
		CompareNative( String.Concat( prefix, @"(?^)(?<x>\0)\w" ), String.Concat( "\0Ā", "0Ā" ),
			Options( flags ) with { Utf16 = ( mode & 1 ) != 0, Ucp = ( mode & 2 ) != 0, BadEscapeIsLiteral = bad } );

	public static IEnumerable<object[]> ContextCases() {
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var flags in Enumerable.Range( 0, 4 ) ) {
				foreach ( var escapes in Enumerable.Range( 0, 4 ) ) {
					foreach ( var bad in new[] { false, true } ) {
						foreach ( var source in new[] { @"\101\u0041", @"\0\C", @"\0(?=(\u0041\K))A?", @"(*MARK:\0)a" } ) { yield return new object[] { source, utf, flags, escapes, bad }; }
					}
				}
			}
		}
	}
	[Theory]
	[MemberData( nameof( ContextCases ) )]
	public void ExtraContextBitsComposeWithEscapesRecoveryNamesAndLookaroundReset( string source, bool utf, int flags, int escapes, bool bad ) =>
		CompareNative( source, "\0AC0CAu0041", Options( flags ) with { Utf16 = utf, BadEscapeIsLiteral = bad, AltBsux = ( escapes & 1 ) != 0, ExtraAltBsux = ( escapes & 2 ) != 0,
			AltVerbNames = true, NeverBackslashC = true, NoAutoPossess = true, AllowLookaroundBackslashK = true } );

	[Fact]
	public void EveryThreeDigitOctalValueRetainsTheNativePythonByteCeiling() {
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var python in new[] { false, true } ) {
				for ( var value = 0; value <= 511; value++ ) {
					var source = String.Concat( "\\", Convert.ToString( value, 8 ).PadLeft( 3, '0' ) ); var subject = new string( (char)value, 1 );
					var o = new PcreWordOptions { Utf16 = utf, PythonOctal = python, NoBackslashZero = true }; var n = Native( source, subject, o ); var c = PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), o );
					if ( python && value > 255 ) { Assert.Equal( ("E", 202, 4u), (n.Kind, n.ErrorCode, n.ErrorOffset) ); Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidSyntax, 0 ), c.Diagnostic ); }
					else { Assert.Equal( "M", n.Kind ); Assert.True( c.IsSuccess, c.Diagnostic?.ToString() ); Assert.Equal( "0:1", Spans( c.Pattern!.Match( subject.AsMemory() ).Match ) ); }
				}
			}
		}
	}

	[Fact]
	public void ThreeOctalDigitsOverrideExistingCaptureNumbersOnlyInPythonMode() {
		foreach ( var count in new[] { 12, 123, 256 } ) {
			var source = String.Concat( String.Concat( Enumerable.Repeat( "()", count - 1 ) ), "(?<x>a)\\", count.ToString( CultureInfo.InvariantCulture ) );
			foreach ( var utf in new[] { false, true } ) {
				foreach ( var flags in Enumerable.Range( 0, 4 ) ) {
					var o = Options( flags ) with { Utf16 = utf }; var p = Compile( source, o ); Assert.Equal( count, p.CaptureInfo.CaptureCount );
					foreach ( var subject in new[] { "aa", "aS", "a®" } ) {
						foreach ( var mask in new[] { 0, 1, 2, 4, 8, 16, 32, 63 } ) {
							var n = PcreNative16Oracle.ExecuteSequence( Words( source ), Words( subject ), utf, 0, mask: mask, pythonOctal: o.PythonOctal, noBackslashZero: o.NoBackslashZero );
							var m = p.Match( subject.AsMemory(), PcreMatchPolicyConsumer.Policy( mask ) ); Assert.True( m.IsSuccess ); Assert.Equal( n.Captures, Spans( m.Match ) );
							Assert.Equal( NativeNames( p.CaptureInfo ), CanonicalNativeNames( n.Names ) );
						}
					}
				}
			}
		}
	}

	[Fact]
	public void RawVerbNamesAndQuotedNumericTextKeepTheirOriginalUnits() {
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var flags in Enumerable.Range( 0, 4 ) ) {
				CompareNative( @"(*MARK:\0\777)(?<x>a)", "a", Options( flags ) with { Utf16 = utf, BadEscapeIsLiteral = true } );
				CompareNative( @"\Q\0\777\E", @"\0\777", Options( flags ) with { Utf16 = utf } );
			}
		}
	}

	[Fact]
	public void SevenNativeHelpersKeepEarlierArgumentsAndNewContextFlags() {
		foreach ( var flags in Enumerable.Range( 0, 4 ) ) {
			foreach ( var utf in new[] { false, true } ) {
				foreach ( var defaults in new[] { 0, 63 } ) {
					var o = Options( flags ); const string source = @"\0|\777"; const string subject = "\0ǿ";
					var batch = PcreNative16Oracle.ExecuteSequenceStartPolicies( Words( source ), Words( subject ), utf, defaults, pythonOctal: o.PythonOctal, noBackslashZero: o.NoBackslashZero );
					var starts = PcreNative16Oracle.ExecuteSequenceStarts( Words( source ), Words( subject ), utf, defaults, pythonOctal: o.PythonOctal, noBackslashZero: o.NoBackslashZero );
					for ( var start = 0; start <= subject.Length; start++ ) {
						var row = PcreNative16Oracle.ExecuteSequencePolicies( Words( source ), Words( subject ), utf, (uint)start, defaults, pythonOctal: o.PythonOctal, noBackslashZero: o.NoBackslashZero );
						foreach ( var mask in new[] { 0, 1, 2, 4, 8, 16, 32, 63 } ) {
							var single = PcreNative16Oracle.ExecuteSequence( Words( source ), Words( subject ), utf, (uint)start, defaults, mask, pythonOctal: o.PythonOctal, noBackslashZero: o.NoBackslashZero );
							EqualProtocol( single, row[mask] ); EqualProtocol( single, batch[start * 64 + mask] ); if ( mask == 0 ) { EqualProtocol( single, starts[start] ); }
						}
					}
					var literal = PcreNative16Oracle.ExecuteLiteralStartPolicies( Words( "a" ), Words( "a" ), utf, defaults, pythonOctal: o.PythonOctal, noBackslashZero: o.NoBackslashZero );
					var literalRow = PcreNative16Oracle.ExecuteLiteralPolicies( Words( "a" ), Words( "a" ), utf, 0, defaults, pythonOctal: o.PythonOctal, noBackslashZero: o.NoBackslashZero );
					for ( var mask = 0; mask < 64; mask++ ) { var n = PcreNative16Oracle.ExecuteLiteral( Words( "a" ), Words( "a" ), utf, 0, defaults, mask, pythonOctal: o.PythonOctal, noBackslashZero: o.NoBackslashZero ); EqualProtocol( n, literal[mask] ); EqualProtocol( n, literalRow[mask] ); if ( flags != 0 ) { Assert.Equal( ("E", 192, 0u), (n.Kind, n.ErrorCode, n.ErrorOffset) ); } }
				}
			}
		}
	}

	[Fact]
	public void TwentyTwoLiteralConflictsPreserveNativeErrorAndGuardPriority() {
		var oldFlags = new[] { 0 }.Concat( Enumerable.Range( 0, 20 ).Select( bit => 1 << bit ) ).Append( 1048575 );
		foreach ( var flags in Enumerable.Range( 1, 3 ) ) {
			foreach ( var earlier in oldFlags ) {
				var o = LiteralConflicts( Options( flags ), earlier ) with { Utf16 = true, NoStartOptimize = true, FirstLine = true };
				var n = PcreNative16Oracle.ExecuteLiteral( [0xD800], [], true, 0, dotAll: o.DotAll, multiline: o.Multiline, noAutoCapture: o.NoAutoCapture, ungreedy: o.Ungreedy, extended: o.Extended, extendedMore: o.ExtendedMore,
					duplicateNames: o.DuplicateNames, matchUnsetBackreference: o.MatchUnsetBackreference, dollarEndOnly: o.DollarEndOnly, altCircumflex: o.AltCircumflex, noAutoPossess: o.NoAutoPossess, noStartOptimize: true,
					noDotStarAnchor: o.NoDotStarAnchor, altBsux: o.AltBsux, extraAltBsux: o.ExtraAltBsux, altVerbNames: o.AltVerbNames, badEscapeIsLiteral: o.BadEscapeIsLiteral, allowEmptyClass: o.AllowEmptyClass,
					neverUtf: o.NeverUtf, neverUcp: o.NeverUcp, neverBackslashC: o.NeverBackslashC, pythonOctal: o.PythonOctal, noBackslashZero: o.NoBackslashZero );
				Assert.Equal( ("E", 192, 0u), (n.Kind, n.ErrorCode, n.ErrorOffset) ); Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidSyntax, 0 ), PcreWordLiteralCompiler.CompileLiteral( "\ud800".AsMemory(), o with { MaxPatternLength = 0 } ).Diagnostic );
				Assert.Equal( PcreWordDiagnosticCode.InvalidWorkLimit, PcreWordLiteralCompiler.CompileLiteral( "\ud800".AsMemory(), o with { MatchWorkLimit = 0 } ).Diagnostic?.Code );
				using var cancel = new CancellationTokenSource(); cancel.Cancel(); Assert.Throws<OperationCanceledException>( () => PcreWordLiteralCompiler.CompileLiteral( "a".AsMemory(), o, cancel.Token ) );
			}
		}
	}

	[Theory]
	[InlineData( @"\00(?<x>\101)\1", "\0AA", 3 )]
	[InlineData( @"\0(?<x>a)\1", "0aa", 3 )]
	[InlineData( @"\777(*MARK:N)(*SKIP:N)X|a", "777a", 3 )]
	[InlineData( @"(?<x>\777)[^]", "ǿ😀", 2 )]
	public void NumericPoliciesRetainExactWorkCancellationAndReuse( string source, string subject, int flags ) {
		var trace = new List<int>(); var o = Options( flags ) with { Utf16 = true, BadEscapeIsLiteral = true, AllowEmptyClass = true, WorkObserver = trace.Add };
		var observed = Compile( source, o ).Match( subject.AsMemory() ); Assert.True( observed.IsSuccess ); Assert.NotEmpty( trace ); var work = trace.Count; Assert.Equal( Enumerable.Range( 1, work ), trace );
		var exact = Compile( source, o with { WorkObserver = null, MatchWorkLimit = work } ).Match( subject.AsMemory() ); Assert.True( exact.IsSuccess ); Assert.Equal( Spans( observed.Match ), Spans( exact.Match ) );
		Assert.Equal( PcreWordDiagnosticCode.MatchWorkLimitExceeded, Compile( source, o with { WorkObserver = null, MatchWorkLimit = work - 1 } ).Match( subject.AsMemory() ).Diagnostic?.Code );
		for ( var step = 1; step <= work; step++ ) { using var cancel = new CancellationTokenSource(); var stop = step; var p = Compile( source, o with { WorkObserver = n => { if ( n == stop ) { cancel.Cancel(); } } } ); Assert.Throws<OperationCanceledException>( () => p.Match( subject.AsMemory(), cancellationToken: cancel.Token ) ); Assert.Equal( Spans( observed.Match ), Spans( p.Match( subject.AsMemory() ).Match ) ); }
	}

	[Fact]
	public async Task NumericPoliciesPreserveOwnedSourceMetadataAndAuthoritativeConcurrentViews() {
		const string source = @"(*UTF16)\0(?<x>[^])"; var input = String.Concat( "\ud800", source, "\udfff" ).ToCharArray(); var o = Options( 3 ) with { BadEscapeIsLiteral = true, AllowEmptyClass = true };
		var c = PcreWordSequenceCompiler.CompileSequence( input.AsMemory( 1, source.Length ), o ); Assert.True( c.IsSuccess ); Array.Fill( input, 'z' ); var p = c.Pattern!; var subject = "_0😀_".ToCharArray();
		var saved = p.Match( subject.AsMemory( 1, 3 ) ).Match; Assert.NotNull( saved ); Array.Fill( subject, 'z' ); var results = await Task.WhenAll( Enumerable.Range( 0, 32 ).Select( _ => Task.Run( () => p.Match( "0😀".AsMemory() ) ) ) );
		Assert.All( results, r => { Assert.True( r.IsSuccess ); Assert.Equal( "0:3,1:2", Spans( r.Match ) ); } ); Assert.Equal( "0:3,1:2", Spans( saved ) ); Assert.Equal( new[] { "x" }, saved.CaptureInfo.Names );
		var viewed = "_X😀_".ToCharArray(); var mutable = Compile( source, o with { WorkObserver = n => { if ( n == 1 ) { viewed[1] = '0'; } } } ); Assert.Equal( "0:3,1:2", Spans( mutable.Match( viewed.AsMemory( 1, 3 ) ).Match ) );
	}

	[Fact]
	public void ValidationLockoutsAndExistingAdmissionQuotasPrecedeNumericInterpretation() {
		var o = Options( 3 ) with { Utf16 = true, BadEscapeIsLiteral = true }; using var cancel = new CancellationTokenSource(); cancel.Cancel(); Assert.Throws<OperationCanceledException>( () => PcreWordSequenceCompiler.CompileSequence( @"\0".AsMemory(), o, cancel.Token ) );
		Assert.Equal( PcreWordDiagnosticCode.InvalidWorkLimit, PcreWordSequenceCompiler.CompileSequence( "\ud800".AsMemory(), o with { MatchWorkLimit = 0 } ).Diagnostic?.Code );
		Assert.Equal( PcreWordDiagnosticCode.PatternLengthLimitExceeded, PcreWordSequenceCompiler.CompileSequence( @"\0".AsMemory(), o with { MaxPatternLength = 0 } ).Diagnostic?.Code );
		Assert.Equal( PcreWordDiagnosticCode.PatternLengthLimitExceeded, PcreWordSequenceCompiler.CompileSequence( new string( '0', 4097 ).AsMemory(), o ).Diagnostic?.Code );
		Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidUtf16Pattern, 2 ), PcreWordSequenceCompiler.CompileSequence( "\\0\ud800".AsMemory(), o ).Diagnostic );
		Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidSyntax, 0 ), PcreWordSequenceCompiler.CompileSequence( "\\0\ud800".AsMemory(), o with { NeverUtf = true } ).Diagnostic );
		Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidUtf16Pattern, 6 ), PcreWordSequenceCompiler.CompileSequence( "(*UCP)\ud800".AsMemory(), o with { NeverUcp = true } ).Diagnostic );
		var p = Compile( @"\0", o ); Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidUtf16Subject, 2 ), p.Match( "0X\ud800".AsMemory() ).Diagnostic );
		Assert.Equal( "1:1", Spans( p.Match( "\ud8000".AsMemory(), 1 ).Match ) ); Assert.Equal( "0:1", Spans( p.Match( "\ud8000\udfff".AsMemory( 1, 1 ) ).Match ) );
		foreach ( var start in new[] { -1, 1, 3 } ) { Assert.Equal( PcreWordDiagnosticCode.InvalidStartOffset, p.Match( "😀".AsMemory(), start ).Diagnostic?.Code ); }
		foreach ( var source in new[] { @"\0{65}", @"(*UTF16)\C", "(*TURKISH_CASING)a", "(*LIMIT_MATCH=10000)a", "(*COMMIT:N)(?=a).", @"\A(?(DEFINE)(?<x>(a)(*ACCEPT:N)b))(?&x(2))\2" } ) { Assert.Equal( PcreWordDiagnosticCode.UnsupportedSyntax, PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), o ).Diagnostic?.Code ); }
	}

	[Fact]
	public void NumericRecoveryRetainsIndependentByteAndWordCoordinates() {
		const string source = @"\0(?<x>é)😀\K[^]"; const string subject = "0é😀字"; var bytes = Encoding.UTF8.GetBytes( subject ); var b = PcreByteCompiler.Compile( Encoding.UTF8.GetBytes( source ), new() { Utf8 = true, PythonOctal = true, NoBackslashZero = true, BadEscapeIsLiteral = true, AllowEmptyClass = true } ); Assert.True( b.IsSuccess );
		var bm = b.Pattern!.Match( bytes ); var wm = Compile( source, Options( 3 ) with { Utf16 = true, BadEscapeIsLiteral = true, AllowEmptyClass = true } ).Match( subject.AsMemory() ); Assert.True( bm.IsSuccess ); Assert.True( wm.IsSuccess ); Assert.NotNull( bm.Match ); Assert.NotNull( wm.Match );
		var spans = String.Join( ",", bm.Match.Captures.Select( c => c is { } v ? FormattableString.Invariant( $"{v.ByteIndex}:{v.ByteLength}" ) : "-" ) ); var map = new PcreDualWidthCoordinates( bytes, subject ); Assert.Equal( map.ByteCaptures( spans ), map.WordCaptures( Spans( wm.Match ) ) );
	}
	[Theory]
	[InlineData( "005C0038", false, 0, false, false, 115, 2, "InvalidSyntax", 0 )]
	[InlineData( "005C00380030003000300030", false, 0, false, false, 161, 6, "InvalidSyntax", 0 )]
	[InlineData( "005C0067007B00360035003500330035007D", false, 0, false, false, 115, 9, "InvalidSyntax", 0 )]
	[InlineData( "005C0067007B00360035003500330036007D", false, 0, false, false, 161, 2, "InvalidSyntax", 0 )]
	[InlineData( "005C0067007B00360035003500330036007D", false, 0, true, false, 105, 8, "InvalidSyntax", 2 )]
	[InlineData( "005C0030", false, 0, true, true, 192, 0, "InvalidSyntax", 0 )]
	[InlineData( "005C00300038", false, 0, true, true, 192, 0, "InvalidSyntax", 0 )]
	[InlineData( "005B005C0030005D", false, 0, true, true, 192, 0, "InvalidSyntax", 0 )]
	[InlineData( "0028003F005B0020005B005C0030005D0020005D0029", false, 0, true, true, 192, 0, "InvalidSyntax", 0 )]
	[InlineData( "005B005B005C0030005D007C007C005B0061005D005D", false, 0, true, true, 192, 0, "InvalidSyntax", 0 )]
	[InlineData( "005C003700370037", false, 0, true, true, 192, 0, "InvalidSyntax", 0 )]
	[InlineData( "005B005C003700370037005D", false, 0, true, true, 192, 0, "InvalidSyntax", 0 )]
	[InlineData( "0028003F005B0020005B005C003700370037005D0020005D0029", false, 0, true, true, 192, 0, "InvalidSyntax", 0 )]
	[InlineData( "005B005B005C003700370037005D007C007C005B0061005D005D", false, 0, true, true, 192, 0, "InvalidSyntax", 0 )]
	[InlineData( "005C00310030", false, 0, true, true, 192, 0, "InvalidSyntax", 0 )]
	[InlineData( "005C0038", false, 0, true, true, 192, 0, "InvalidSyntax", 0 )]
	[InlineData( "005C00360035003500330035", false, 0, true, true, 192, 0, "InvalidSyntax", 0 )]
	[InlineData( "005C00360035003500330036", false, 0, true, true, 192, 0, "InvalidSyntax", 0 )]
	[InlineData( "005C00380030003000300030", false, 0, true, true, 192, 0, "InvalidSyntax", 0 )]
	[InlineData( "005C0067007B00360035003500330035007D", false, 0, true, true, 192, 0, "InvalidSyntax", 0 )]
	[InlineData( "005C0067007B00360035003500330036007D", false, 0, true, true, 192, 0, "InvalidSyntax", 0 )]
	[InlineData( "0028002A004D00410052004B003A005C003000290061", false, 0, true, true, 192, 0, "InvalidSyntax", 0 )]
	[InlineData( "0028002A004D00410052004B003A005C00310030003100290061", false, 0, true, true, 192, 0, "InvalidSyntax", 0 )]
	[InlineData( "0028002A004D00410052004B003A005C00370037003700290061", false, 0, true, true, 192, 0, "InvalidSyntax", 0 )]
	[InlineData( "005C006F007B003100350034003000300030007D", false, 0, true, true, 192, 0, "InvalidSyntax", 0 )]
	[InlineData( "D800", false, 0, true, true, 192, 0, "InvalidSyntax", 0 )]
	[InlineData( "005C003700370037", false, 1, false, false, 202, 4, "InvalidSyntax", 0 )]
	[InlineData( "005B005C003700370037005D", false, 1, false, false, 202, 5, "InvalidSyntax", 1 )]
	[InlineData( "0028003F005B0020005B005C003700370037005D0020005D0029", false, 1, false, false, 202, 9, "InvalidSyntax", 5 )]
	[InlineData( "005B005B005C003700370037005D007C007C005B0061005D005D", false, 1, false, false, 202, 6, "InvalidSyntax", 2 )]
	[InlineData( "005C00310030", false, 1, false, false, 115, 3, "InvalidSyntax", 0 )]
	[InlineData( "005C00360035003500330035", false, 1, false, false, 202, 4, "InvalidSyntax", 0 )]
	[InlineData( "005C00360035003500330036", false, 1, false, false, 202, 4, "InvalidSyntax", 0 )]
	[InlineData( "0028002A004D00410052004B003A005C00370037003700290061", false, 1, false, false, 202, 11, "InvalidSyntax", 7 )]
	[InlineData( "005C0030", false, 2, false, false, 198, 2, "InvalidSyntax", 0 )]
	[InlineData( "005C00300038", false, 2, false, false, 198, 2, "InvalidSyntax", 0 )]
	[InlineData( "005B005C0030005D", false, 2, false, false, 198, 3, "InvalidSyntax", 1 )]
	[InlineData( "0028003F005B0020005B005C0030005D0020005D0029", false, 2, false, false, 198, 7, "InvalidSyntax", 5 )]
	[InlineData( "005B005B005C0030005D007C007C005B0061005D005D", false, 2, false, false, 198, 4, "InvalidSyntax", 2 )]
	[InlineData( "0028002A004D00410052004B003A005C003000290061", false, 2, false, false, 198, 9, "InvalidSyntax", 7 )]
	[InlineData( "005C006F007B003100350034003000300030007D", true, 0, false, false, 173, 9, "InvalidSyntax", 0 )]
	[InlineData( "D800", true, 0, false, false, -24, 0, "InvalidUtf16Pattern", 0 )]
	[InlineData( "005C006F007B003100350034003000300030007D", true, 0, true, false, 105, 9, "InvalidSyntax", 2 )]
	public void NativeNumericErrorsKeepOriginalManagedDiagnosticOwnership( string hex, bool utf, int flags, bool bad, bool literal, int code, int offset, string managedCode, int managedOffset ) {
		var source = new string( Enumerable.Range( 0, hex.Length / 4 ).Select( n => (char)UInt16.Parse( hex.AsSpan( n * 4, 4 ), NumberStyles.HexNumber, CultureInfo.InvariantCulture ) ).ToArray() );
		var o = Options( flags ) with { Utf16 = utf, BadEscapeIsLiteral = bad, AltVerbNames = !literal, AltExtendedClass = !literal };
		var n = literal ? PcreNative16Oracle.ExecuteLiteral( Words( source ), [], utf, 0, badEscapeIsLiteral: bad, pythonOctal: o.PythonOctal, noBackslashZero: o.NoBackslashZero )
			: PcreNative16Oracle.ExecuteSequence( Words( source ), [], utf, 0, badEscapeIsLiteral: bad, pythonOctal: o.PythonOctal, noBackslashZero: o.NoBackslashZero, altVerbNames: true, altExtendedClass: true );
		Assert.Equal( ("E", code, (uint)offset), (n.Kind, n.ErrorCode, n.ErrorOffset) );
		var actual = literal ? PcreWordLiteralCompiler.CompileLiteral( source.AsMemory(), o ) : PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), o );
		Assert.Equal( new PcreWordDiagnostic( Enum.Parse<PcreWordDiagnosticCode>( managedCode ), managedOffset ), actual.Diagnostic );
	}
	private static PcreWordOptions LiteralConflicts( PcreWordOptions o, int flags ) => o with { DotAll = ( flags & 1 ) != 0, Multiline = ( flags & 2 ) != 0, NoAutoCapture = ( flags & 4 ) != 0, Ungreedy = ( flags & 8 ) != 0,
		Extended = ( flags & 16 ) != 0, ExtendedMore = ( flags & 32 ) != 0, DuplicateNames = ( flags & 64 ) != 0, MatchUnsetBackreference = ( flags & 128 ) != 0, DollarEndOnly = ( flags & 256 ) != 0, AltCircumflex = ( flags & 512 ) != 0,
		NoAutoPossess = ( flags & 1024 ) != 0, NoDotStarAnchor = ( flags & 2048 ) != 0, AltBsux = ( flags & 4096 ) != 0, ExtraAltBsux = ( flags & 8192 ) != 0, AltVerbNames = ( flags & 16384 ) != 0,
		BadEscapeIsLiteral = ( flags & 32768 ) != 0, AllowEmptyClass = ( flags & 65536 ) != 0, NeverUtf = ( flags & 131072 ) != 0, NeverUcp = ( flags & 262144 ) != 0, NeverBackslashC = ( flags & 524288 ) != 0 };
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
	private static void CompareNative( string source, string subject, PcreWordOptions options ) {
		foreach ( var defaults in new[] { 0, 1, 2, 4, 8, 16, 32, 63 } ) {
			var configured = options with { Policy = PcreMatchPolicyConsumer.Policy( defaults ) };
			var compiled = PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), configured );
			var native = PcreNative16Oracle.ExecuteSequenceStartPolicies( Words( source ), Words( subject ), options.Utf16, defaults, options.Ucp,
					options.AllowLookaroundBackslashK, options.DotAll, options.Multiline, options.NoAutoCapture, options.Ungreedy, options.Extended, options.ExtendedMore,
					options.AltExtendedClass, options.DuplicateNames, options.MatchUnsetBackreference, options.DollarEndOnly, options.AltCircumflex, options.FirstLine, options.Caseless, options.NoAutoPossess, options.NoStartOptimize, options.NoDotStarAnchor, options.AltBsux, options.ExtraAltBsux, options.AltVerbNames, options.BadEscapeIsLiteral, options.AllowEmptyClass, options.NeverUtf, options.NeverUcp, options.NeverBackslashC, options.PythonOctal, options.NoBackslashZero );
			if ( native[0].Kind == "E" ) { Assert.False( compiled.IsSuccess ); Assert.NotNull( compiled.Diagnostic ); Assert.Null( compiled.Pattern ); continue; }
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
	private static PcreWordOptions Options( int flags ) => new() { PythonOctal = ( flags & 1 ) != 0, NoBackslashZero = ( flags & 2 ) != 0 };
	private static PcreNative16Protocol Native( string source, string subject, PcreWordOptions o ) => PcreNative16Oracle.ExecuteSequence( Words( source ), Words( subject ), o.Utf16, 0, ucp: o.Ucp,
		badEscapeIsLiteral: o.BadEscapeIsLiteral, pythonOctal: o.PythonOctal, noBackslashZero: o.NoBackslashZero );
	private static string Hex( string value ) => String.Concat( value.Select( c => FormattableString.Invariant( $"{(int)c:X4}" ) ) );
	private static ushort[] Words( string value ) => value.Select( c => (ushort)c ).ToArray();
	private static string Spans( PcreWordMatch? match ) => match is null ? "" : String.Join( ",", match.Captures.Select( c => c is { } v
		? FormattableString.Invariant( $"{v.CodeUnitIndex}:{v.CodeUnitLength}" ) : "-" ) );
}
