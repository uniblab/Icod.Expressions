using System.Globalization;
using System.Text;
using Icod.Expressions.PackageSmoke;
using Icod.Expressions.Pcre;
using Xunit;

namespace Icod.Expressions.Tests.Pcre;

public sealed class PcreWordCallerEscapedCrTests {
	[Theory]
	[InlineData( @"\r", "\n", true, false, "M" )]
	[InlineData( @"\r", "\r", true, false, "N" )]
	[InlineData( @"[\r]", "\n", true, false, "M" )]
	[InlineData( @"(?<=\r)a", "\na", true, false, "M" )]
	[InlineData( @"(*MARK:\r)a", "a", true, false, "M" )]
	[InlineData( @"\r", "\n", true, true, "E" )]
	[InlineData( @"\r", "\r", false, false, "M" )]
	[InlineData( @"\x0d", "\r", true, false, "M" )]
	[InlineData( @"\Q\r\E", @"\r", true, false, "M" )]
	public void CallerEscapedCrUsesNativeWordRemapping( string source, string subject, bool remap, bool literal, string kind ) {
		var o = new PcreWordOptions { EscapedCrIsLf = remap, AltVerbNames = !literal };
		var n = literal ? PcreNative16Oracle.ExecuteLiteral( Words( source ), Words( subject ), false, 0, escapedCrIsLf: remap )
			: PcreNative16Oracle.ExecuteSequence( Words( source ), Words( subject ), false, 0, escapedCrIsLf: remap, altVerbNames: true ); Assert.Equal( kind, n.Kind );
		var c = literal ? PcreWordLiteralCompiler.CompileLiteral( source.AsMemory(), o ) : PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), o );
		if ( kind == "E" ) { Assert.False( c.IsSuccess ); Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidSyntax, 0 ), c.Diagnostic ); }
		else { Assert.True( c.IsSuccess ); var m = c.Pattern!.Match( subject.AsMemory() ); Assert.True( m.IsSuccess ); Assert.Equal( n.Captures, Spans( m.Match ) ); Assert.Equal( n.Mark, m.Match is null ? "" : Hex( m.Match.MarkName ) ); }
	}
	public static IEnumerable<object[]> EscapeCases() {
		foreach ( var mode in Enumerable.Range( 0, 4 ) ) {
			foreach ( var remap in new[] { false, true } ) {
				foreach ( var prefix in new[] { "", "(*NO_JIT)" } ) {
					foreach ( var source in new[] { @"\r", @"\n", @"\cM", @"\015", @"\x0d", @"\x{d}", @"\o{15}", "\r", "\\\r", "\n", @"\Q\r\E", @"\\r", @"\c\r", @"(?i:\r)", @"\r\Q\r\E", @"(?<x>\r)" } ) {
						yield return new object[] { String.Concat( prefix, source ), mode, remap };
					}
				}
			}
		}
	}
	[Theory]
	[MemberData( nameof( EscapeCases ) )]
	public void OnlyTheREscapeRemapsAcrossCallerModesAndDispatch( string source, int mode, bool remap ) =>
		CompareNative( source, "Ā😀\r\n\\r\u001cra", new() { Utf16 = ( mode & 1 ) != 0, Ucp = ( mode & 2 ) != 0, EscapedCrIsLf = remap } );

	public static IEnumerable<object[]> NewlineCases() {
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var remap in new[] { false, true } ) {
				foreach ( var prefix in new[] { "", "(*NO_JIT)" } ) {
					foreach ( var newline in new[] { "LF", "CR", "NUL", "CRLF", "ANYCRLF", "ANY" } ) {
						foreach ( var source in new[] { @"(?<x>\r)", @"(?m)^\r$", @"(?s)\r.", @"\r\R", @"(?<=\r)(?<x>a)", @"(?=(\r))\r",
							@"(?(?=\r)\r|a)", @"(?(DEFINE)(?<x>\r))(?&x)a", @"(?<x>\r)\k<x>", @"\r(*MARK:N)(*SKIP:N)X|a", @"\r(*ACCEPT:N)", @"(?<x>[\r])+a" } ) {
							yield return new object[] { String.Concat( prefix, "(*", newline, ")", source ), utf, remap };
						}
					}
				}
			}
		}
	}
	[Theory]
	[MemberData( nameof( NewlineCases ) )]
	public void NewlineConventionsKeepNativeCapturesAssertionsCallsAndCuts( string source, bool utf, bool remap ) =>
		CompareNative( source, "\r\na\n\r\0a", new() { Utf16 = utf, EscapedCrIsLf = remap } );

	public static IEnumerable<object[]> ClassCases() {
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var remap in new[] { false, true } ) {
				foreach ( var prefix in new[] { "", "(*NO_JIT)" } ) {
					foreach ( var source in new[] { @"[\r]", @"[^\r]", @"[\r-\n]", @"[\n-\r]", @"[\x0d-\r]", @"[\r-\x0d]", @"[\rĀ]",
						@"(?[ [\r] | [a] ])", @"[[\r]||[a]]", @"[[\r]--[a]]", @"(?xx)[ \r ]", @"[\Q\r\E]" } ) { yield return new object[] { String.Concat( prefix, source ), utf, remap }; }
				}
			}
		}
	}
	[Theory]
	[MemberData( nameof( ClassCases ) )]
	public void ClassRangesAndAlgebraRetainRemappingAndErrorOwnership( string source, bool utf, bool remap ) =>
		CompareNative( source, "\r\naĀ😀", new() { Utf16 = utf, EscapedCrIsLf = remap, AltExtendedClass = true } );

	public static IEnumerable<object[]> NameCases() {
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var remap in new[] { false, true } ) {
				foreach ( var escapes in Enumerable.Range( 0, 4 ) ) {
					foreach ( var prefix in new[] { "", "(*NO_JIT)" } ) {
						foreach ( var source in new[] { @"(*MARK:\r)(?<x>a)", @"(*MARK:\x0d)a", @"(*MARK:\cM)a", @"(*MARK:\Q\r\E)a", @"(*MARK:\r\u0041)a",
							"(?x)(*MARK:\\r A)(?<x>a)", @"a(*MARK:\r)b(*SKIP:\n)X|ab", @"a(*MARK:\r)b(*SKIP:\x0d)X|ab", @"a(*MARK:\r\0Tail)b(*SKIP:\n)X|ab" } ) {
							yield return new object[] { String.Concat( prefix, source ), utf, remap, escapes };
						}
					}
				}
			}
		}
	}
	[Theory]
	[MemberData( nameof( NameCases ) )]
	public void AlternateNamesKeepNativeDecodedIdentityAndVisibleNulPrefixes( string source, bool utf, bool remap, int escapes ) =>
		CompareNative( source, "zab", new() { Utf16 = utf, EscapedCrIsLf = remap, AltVerbNames = true, AltBsux = ( escapes & 1 ) != 0, ExtraAltBsux = ( escapes & 2 ) != 0 } );

	public static IEnumerable<object[]> ContextCases() {
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var remap in new[] { false, true } ) {
				foreach ( var escapes in Enumerable.Range( 0, 4 ) ) {
					foreach ( var numeric in Enumerable.Range( 0, 4 ) ) {
						foreach ( var source in new[] { @"\r\u0041", @"\r\0", @"(*MARK:\r)a", @"\r(?=(\u0041\K))A?" } ) { yield return new object[] { source, utf, remap, escapes, numeric }; }
					}
				}
			}
		}
	}
	[Theory]
	[MemberData( nameof( ContextCases ) )]
	public void ExtraContextBitsComposeWithNumericRecoveryEscapesNamesAndReset( string source, bool utf, bool remap, int escapes, int numeric ) =>
		CompareNative( source, "\r\nA\0\n0Au0041a", new() { Utf16 = utf, EscapedCrIsLf = remap, AltBsux = ( escapes & 1 ) != 0, ExtraAltBsux = ( escapes & 2 ) != 0,
			PythonOctal = ( numeric & 1 ) != 0, NoBackslashZero = ( numeric & 2 ) != 0, BadEscapeIsLiteral = true, AltVerbNames = true, NoAutoPossess = true, AllowLookaroundBackslashK = true } );

	public static IEnumerable<object[]> CompositionCases() {
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var remap in new[] { false, true } ) {
				foreach ( var prefix in new[] { "", "(*NO_JIT)" } ) {
					foreach ( var earlier in new[] { 0, 1, 2, 4, 8, 16, 32, 64, 128, 256, 512, 1024, 2048, 4096, 8191 } ) { yield return new object[] { utf, remap, prefix, earlier }; }
				}
			}
		}
	}
	[Theory]
	[MemberData( nameof( CompositionCases ) )]
	public void CallerFlagsSourceResetAndFirstLineRetainTheGlobalRemap( bool utf, bool remap, string prefix, int earlier ) =>
		CompareNative( String.Concat( prefix, @"(*UTF16)(*UCP)(?J)(?^)(?i)(*MARK:\r)(?<x>\r)[^]?\u0041|(?<x>b)?\k<x>" ), "\r😀A\nAA\nbb",
			Earlier( new() { Utf16 = utf, EscapedCrIsLf = remap, ExtraAltBsux = true, AltVerbNames = true, AllowEmptyClass = true, BadEscapeIsLiteral = true, PythonOctal = true, NoBackslashZero = true, FirstLine = true }, earlier ) );

	public static IEnumerable<object[]> SourceModeCases() {
		foreach ( var mode in Enumerable.Range( 0, 4 ) ) {
			foreach ( var remap in new[] { false, true } ) {
				foreach ( var prefix in new[] { "", "(*UCP)", "(*UTF16)", "(*UTF16)(*UCP)" } ) { yield return new object[] { prefix, mode, remap }; }
			}
		}
	}
	[Theory]
	[MemberData( nameof( SourceModeCases ) )]
	public void CallerAndSourceModesKeepRemappingAcrossReset( string prefix, int mode, bool remap ) =>
		CompareNative( String.Concat( prefix, @"(?^)(?<x>\r)\w" ), "\ra\nĀ", new() { Utf16 = ( mode & 1 ) != 0, Ucp = ( mode & 2 ) != 0, EscapedCrIsLf = remap } );

	public static IEnumerable<object[]> LiteralCases() {
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var remap in new[] { false, true } ) {
				foreach ( var source in new[] { @"\r", "\r", "a", "😀" } ) { yield return new object[] { source, utf, remap }; }
			}
		}
	}
	[Theory]
	[MemberData( nameof( LiteralCases ) )]
	public void CallerRemapRetainsNativeLiteralConflictAndBaselineText( string source, bool utf, bool remap ) {
		foreach ( var defaults in new[] { 0, 1, 2, 4, 8, 16, 32, 63 } ) {
			const string subject = "\\r\ra😀"; var n = PcreNative16Oracle.ExecuteLiteralStartPolicies( Words( source ), Words( subject ), utf, defaults, firstLine: true, noStartOptimize: true, escapedCrIsLf: remap );
			var c = PcreWordLiteralCompiler.CompileLiteral( source.AsMemory(), new() { Utf16 = utf, EscapedCrIsLf = remap, FirstLine = true, NoStartOptimize = true, Policy = PcreMatchPolicyConsumer.Policy( defaults ) } );
			if ( remap ) { Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidSyntax, 0 ), c.Diagnostic ); Assert.All( n, value => Assert.Equal( ("E", 192, 0u), (value.Kind, value.ErrorCode, value.ErrorOffset) ) ); continue; }
			Assert.True( c.IsSuccess );
			for ( var start = 0; start <= subject.Length; start++ ) { if ( utf && start < subject.Length && Char.IsLowSurrogate( subject[start] ) ) { continue; } for ( var mask = 0; mask < 64; mask++ ) { var actual = c.Pattern!.Match( subject.AsMemory(), PcreMatchPolicyConsumer.Policy( mask ), start ); Assert.True( actual.IsSuccess ); Assert.Equal( n[start * 64 + mask].Captures, Spans( actual.Match ) ); } }
		}
	}

	[Fact]
	public void EveryRawUnitRetainsExactlyTheNativeCrOrLfMembership() {
		foreach ( var remap in new[] { false, true } ) {
			var p = Compile( @"\r", new() { EscapedCrIsLf = remap, Policy = new() { Anchored = true } } );
			for ( var first = 0; first <= 0xFFFF; first += 4096 ) {
				var subject = new string( Enumerable.Range( first, 4096 ).Select( n => (char)n ).ToArray() ); var native = PcreNative16Oracle.ExecuteSequenceStarts( Words( @"\r" ), Words( subject ), false, 1, escapedCrIsLf: remap );
				for ( var start = 0; start <= subject.Length; start++ ) { var m = p.Match( subject.AsMemory(), start ); Assert.True( m.IsSuccess ); Assert.Equal( native[start].Captures, Spans( m.Match ) ); Assert.Equal( start < subject.Length && subject[start] == ( remap ? '\n' : '\r' ) ? "M" : "N", native[start].Kind ); }
			}
		}
	}

	[Fact]
	public void RawNamesAndQuotedNameTokensRemainUnchanged() {
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var remap in new[] { false, true } ) { CompareNative( @"(*MARK:\r)(?<x>a)", "a", new() { Utf16 = utf, EscapedCrIsLf = remap } ); CompareNative( @"(*MARK:\Q\r\E)(?<x>a)", "a", new() { Utf16 = utf, EscapedCrIsLf = remap, AltVerbNames = true } ); }
		}
	}

	[Fact]
	public void SevenNativeHelpersPreserveEarlierMeaningsAndTheRemapContext() {
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var remap in new[] { false, true } ) {
				foreach ( var defaults in new[] { 0, 63 } ) {
					const string source = @"\r"; const string subject = "\r\n";
					var batch = PcreNative16Oracle.ExecuteSequenceStartPolicies( Words( source ), Words( subject ), utf, defaults, extraAltBsux: true, pythonOctal: true, noBackslashZero: true, escapedCrIsLf: remap );
					var starts = PcreNative16Oracle.ExecuteSequenceStarts( Words( source ), Words( subject ), utf, defaults, pythonOctal: true, noBackslashZero: true, escapedCrIsLf: remap );
					for ( var start = 0; start <= subject.Length; start++ ) {
						var row = PcreNative16Oracle.ExecuteSequencePolicies( Words( source ), Words( subject ), utf, (uint)start, defaults, extraAltBsux: true, pythonOctal: true, noBackslashZero: true, escapedCrIsLf: remap );
						foreach ( var mask in new[] { 0, 1, 2, 4, 8, 16, 32, 63 } ) { var n = PcreNative16Oracle.ExecuteSequence( Words( source ), Words( subject ), utf, (uint)start, defaults, mask, extraAltBsux: true, pythonOctal: true, noBackslashZero: true, escapedCrIsLf: remap ); EqualProtocol( n, row[mask] ); EqualProtocol( n, batch[start * 64 + mask] ); if ( mask == 0 ) { EqualProtocol( n, starts[start] ); } }
					}
					var literal = PcreNative16Oracle.ExecuteLiteralStartPolicies( Words( "a" ), Words( "a" ), utf, defaults, escapedCrIsLf: remap ); var literalRow = PcreNative16Oracle.ExecuteLiteralPolicies( Words( "a" ), Words( "a" ), utf, 0, defaults, escapedCrIsLf: remap );
					for ( var mask = 0; mask < 64; mask++ ) { var n = PcreNative16Oracle.ExecuteLiteral( Words( "a" ), Words( "a" ), utf, 0, defaults, mask, escapedCrIsLf: remap ); EqualProtocol( n, literal[mask] ); EqualProtocol( n, literalRow[mask] ); }
				}
			}
		}
	}

	[Fact]
	public void TwentyThreeLiteralConflictsRetainNativeAndManagedPriority() {
		foreach ( var flags in new[] { 0 }.Concat( Enumerable.Range( 0, 22 ).Select( bit => 1 << bit ) ).Append( 4194303 ) ) {
			var o = LiteralConflicts( new() { EscapedCrIsLf = true }, flags ) with { Utf16 = true, FirstLine = true, NoStartOptimize = true };
			var n = PcreNative16Oracle.ExecuteLiteral( [0xD800], [], true, 0, dotAll: o.DotAll, multiline: o.Multiline, noAutoCapture: o.NoAutoCapture, ungreedy: o.Ungreedy, extended: o.Extended, extendedMore: o.ExtendedMore,
				duplicateNames: o.DuplicateNames, matchUnsetBackreference: o.MatchUnsetBackreference, dollarEndOnly: o.DollarEndOnly, altCircumflex: o.AltCircumflex, noAutoPossess: o.NoAutoPossess, noStartOptimize: true,
				noDotStarAnchor: o.NoDotStarAnchor, altBsux: o.AltBsux, extraAltBsux: o.ExtraAltBsux, altVerbNames: o.AltVerbNames, badEscapeIsLiteral: o.BadEscapeIsLiteral, allowEmptyClass: o.AllowEmptyClass,
				neverUtf: o.NeverUtf, neverUcp: o.NeverUcp, neverBackslashC: o.NeverBackslashC, pythonOctal: o.PythonOctal, noBackslashZero: o.NoBackslashZero, escapedCrIsLf: true );
			Assert.Equal( ("E", 192, 0u), (n.Kind, n.ErrorCode, n.ErrorOffset) ); Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidSyntax, 0 ), PcreWordLiteralCompiler.CompileLiteral( "\ud800".AsMemory(), o with { MaxPatternLength = 0 } ).Diagnostic );
			Assert.Equal( PcreWordDiagnosticCode.InvalidWorkLimit, PcreWordLiteralCompiler.CompileLiteral( "\ud800".AsMemory(), o with { MatchWorkLimit = 0 } ).Diagnostic?.Code ); using var cancel = new CancellationTokenSource(); cancel.Cancel(); Assert.Throws<OperationCanceledException>( () => PcreWordLiteralCompiler.CompileLiteral( "a".AsMemory(), o, cancel.Token ) );
		}
	}

	[Theory]
	[InlineData( @"(?<x>\r)a\k<x>", "\na\n" )]
	[InlineData( @"\r(*MARK:N)(*SKIP:N)X|a", "\na" )]
	[InlineData( @"(?<x>[\r])+a", "\n\na" )]
	public void RemappedAndCanonicalLfHaveIdenticalWorkCancellationAndReuse( string source, string subject ) {
		var trace = new List<int>(); var o = new PcreWordOptions { Utf16 = true, EscapedCrIsLf = true, WorkObserver = trace.Add }; var observed = Compile( source, o ).Match( subject.AsMemory() ); Assert.True( observed.IsSuccess ); Assert.NotEmpty( trace ); var work = trace.Count;
		var canonical = new List<int>(); var other = Compile( source.Replace( @"\r", @"\n", StringComparison.Ordinal ), o with { EscapedCrIsLf = false, WorkObserver = canonical.Add } ).Match( subject.AsMemory() ); Assert.True( other.IsSuccess ); Assert.Equal( Spans( observed.Match ), Spans( other.Match ) ); Assert.Equal( trace, canonical ); Assert.Equal( Enumerable.Range( 1, work ), trace );
		var exact = Compile( source, o with { WorkObserver = null, MatchWorkLimit = work } ).Match( subject.AsMemory() ); Assert.True( exact.IsSuccess ); Assert.Equal( Spans( observed.Match ), Spans( exact.Match ) ); Assert.Equal( PcreWordDiagnosticCode.MatchWorkLimitExceeded, Compile( source, o with { WorkObserver = null, MatchWorkLimit = work - 1 } ).Match( subject.AsMemory() ).Diagnostic?.Code );
		for ( var step = 1; step <= work; step++ ) { using var cancel = new CancellationTokenSource(); var stop = step; var p = Compile( source, o with { WorkObserver = n => { if ( n == stop ) { cancel.Cancel(); } } } ); Assert.Throws<OperationCanceledException>( () => p.Match( subject.AsMemory(), cancellationToken: cancel.Token ) ); Assert.Equal( Spans( observed.Match ), Spans( p.Match( subject.AsMemory() ).Match ) ); }
	}

	[Fact]
	public async Task RemappingPreservesOwnedSourceMetadataAndAuthoritativeConcurrentViews() {
		const string source = @"(*UTF16)\r(?<x>[^])"; var input = String.Concat( "\ud800", source, "\udfff" ).ToCharArray(); var o = new PcreWordOptions { EscapedCrIsLf = true, AllowEmptyClass = true }; var c = PcreWordSequenceCompiler.CompileSequence( input.AsMemory( 1, source.Length ), o ); Assert.True( c.IsSuccess ); Array.Fill( input, 'z' ); var p = c.Pattern!;
		var subject = "_\n😀_".ToCharArray(); var saved = p.Match( subject.AsMemory( 1, 3 ) ).Match; Assert.NotNull( saved ); Array.Fill( subject, 'z' ); var rows = await Task.WhenAll( Enumerable.Range( 0, 32 ).Select( _ => Task.Run( () => p.Match( "\n😀".AsMemory() ) ) ) );
		Assert.All( rows, r => { Assert.True( r.IsSuccess ); Assert.Equal( "0:3,1:2", Spans( r.Match ) ); } ); Assert.Equal( "0:3,1:2", Spans( saved ) ); Assert.Equal( new[] { "x" }, saved.CaptureInfo.Names ); var viewed = "_\r😀_".ToCharArray(); var mutable = Compile( source, o with { WorkObserver = n => { if ( n == 1 ) { viewed[1] = '\n'; } } } ); Assert.Equal( "0:3,1:2", Spans( mutable.Match( viewed.AsMemory( 1, 3 ) ).Match ) );
	}

	[Fact]
	public void ValidationLockoutsAndStructuralAdmissionKeepTheirPriority() {
		var o = new PcreWordOptions { Utf16 = true, EscapedCrIsLf = true }; using var cancel = new CancellationTokenSource(); cancel.Cancel(); Assert.Throws<OperationCanceledException>( () => PcreWordSequenceCompiler.CompileSequence( @"\r".AsMemory(), o, cancel.Token ) );
		Assert.Equal( PcreWordDiagnosticCode.InvalidWorkLimit, PcreWordSequenceCompiler.CompileSequence( "\ud800".AsMemory(), o with { MatchWorkLimit = 0 } ).Diagnostic?.Code ); Assert.Equal( PcreWordDiagnosticCode.PatternLengthLimitExceeded, PcreWordSequenceCompiler.CompileSequence( @"\r".AsMemory(), o with { MaxPatternLength = 0 } ).Diagnostic?.Code ); Assert.Equal( PcreWordDiagnosticCode.PatternLengthLimitExceeded, PcreWordSequenceCompiler.CompileSequence( new string( 'r', 4097 ).AsMemory(), o ).Diagnostic?.Code );
		Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidUtf16Pattern, 2 ), PcreWordSequenceCompiler.CompileSequence( "\\r\ud800".AsMemory(), o ).Diagnostic ); Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidSyntax, 0 ), PcreWordSequenceCompiler.CompileSequence( "\\r\ud800".AsMemory(), o with { NeverUtf = true } ).Diagnostic ); Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidUtf16Pattern, 6 ), PcreWordSequenceCompiler.CompileSequence( "(*UCP)\ud800".AsMemory(), o with { NeverUcp = true } ).Diagnostic );
		var p = Compile( @"\r", o ); Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidUtf16Subject, 2 ), p.Match( "\nX\ud800".AsMemory() ).Diagnostic ); Assert.Equal( "1:1", Spans( p.Match( "\ud800\n".AsMemory(), 1 ).Match ) ); Assert.Equal( "0:1", Spans( p.Match( "\ud800\n\udfff".AsMemory( 1, 1 ) ).Match ) ); foreach ( var start in new[] { -1, 1, 3 } ) { Assert.Equal( PcreWordDiagnosticCode.InvalidStartOffset, p.Match( "😀".AsMemory(), start ).Diagnostic?.Code ); }
		foreach ( var source in new[] { @"\r{65}", @"(*UTF16)\C", "(*TURKISH_CASING)a", "(*LIMIT_MATCH=10000)a", "(*COMMIT:N)(?=a).", @"\A(?(DEFINE)(?<x>(a)(*ACCEPT:N)b))(?&x(2))\2" } ) { Assert.Equal( PcreWordDiagnosticCode.UnsupportedSyntax, PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), o ).Diagnostic?.Code ); }
	}

	[Fact]
	public void RemappedLfRetainsIndependentNativeWidthCoordinates() {
		const string source = @"\r(?<x>é)😀\K字"; const string subject = "\né😀字"; var bytes = Encoding.UTF8.GetBytes( subject ); var b = PcreByteCompiler.Compile( Encoding.UTF8.GetBytes( source ), new() { Utf8 = true, EscapedCrIsLf = true } ); Assert.True( b.IsSuccess ); var bm = b.Pattern!.Match( bytes ); var wm = Compile( source, new() { Utf16 = true, EscapedCrIsLf = true } ).Match( subject.AsMemory() ); Assert.True( bm.IsSuccess ); Assert.True( wm.IsSuccess ); Assert.NotNull( bm.Match ); Assert.NotNull( wm.Match );
		var spans = String.Join( ",", bm.Match.Captures.Select( c => c is { } v ? FormattableString.Invariant( $"{v.ByteIndex}:{v.ByteLength}" ) : "-" ) ); var map = new PcreDualWidthCoordinates( bytes, subject ); Assert.Equal( map.ByteCaptures( spans ), map.WordCaptures( Spans( wm.Match ) ) );
	}
	[Theory]
	[InlineData( "005C0072005C", false, false, false, 101, 3, "InvalidSyntax", 2 )]
	[InlineData( "005C00720028", false, false, false, 114, 3, "InvalidSyntax", 2 )]
	[InlineData( "005B005C0072002D005C006E005D", false, false, false, 108, 6, "InvalidSyntax", 0 )]
	[InlineData( "0028003F005B0020005B005C0072002D005C006E005D0020005D0029", false, false, false, 108, 10, "InvalidSyntax", 0 )]
	[InlineData( "005B005B005C0072002D005C006E005D007C007C005B0061005D005D", false, false, false, 108, 7, "InvalidSyntax", 0 )]
	[InlineData( "0028002A004D00410052004B003A005C0072005C005100290061", false, false, false, 160, 13, "InvalidSyntax", 13 )]
	[InlineData( "0028002A004D00410052004B003A005C0072005C006400290061", false, false, false, 140, 11, "InvalidSyntax", 9 )]
	[InlineData( "0028002A005500540046003100360029005C0072D800", false, false, false, -24, 10, "InvalidUtf16Pattern", 10 )]
	[InlineData( "005B005C007800300064002D005C0072005D", false, true, false, 108, 8, "InvalidSyntax", 0 )]
	[InlineData( "005C0072005C", false, true, true, 192, 0, "InvalidSyntax", 0 )]
	[InlineData( "005C00720028", false, true, true, 192, 0, "InvalidSyntax", 0 )]
	[InlineData( "005B005C0072002D005C006E005D", false, true, true, 192, 0, "InvalidSyntax", 0 )]
	[InlineData( "005B005C007800300064002D005C0072005D", false, true, true, 192, 0, "InvalidSyntax", 0 )]
	[InlineData( "0028003F005B0020005B005C0072002D005C006E005D0020005D0029", false, true, true, 192, 0, "InvalidSyntax", 0 )]
	[InlineData( "005B005B005C0072002D005C006E005D007C007C005B0061005D005D", false, true, true, 192, 0, "InvalidSyntax", 0 )]
	[InlineData( "0028002A004D00410052004B003A005C0072005C005100290061", false, true, true, 192, 0, "InvalidSyntax", 0 )]
	[InlineData( "0028002A004D00410052004B003A005C0072005C006400290061", false, true, true, 192, 0, "InvalidSyntax", 0 )]
	[InlineData( "005C0072D800", false, true, true, 192, 0, "InvalidSyntax", 0 )]
	[InlineData( "000DD800", false, true, true, 192, 0, "InvalidSyntax", 0 )]
	[InlineData( "0028002A005500540046003100360029005C0072D800", false, true, true, 192, 0, "InvalidSyntax", 0 )]
	[InlineData( "005C0072D800", true, false, false, -24, 2, "InvalidUtf16Pattern", 2 )]
	[InlineData( "000DD800", true, false, false, -24, 1, "InvalidUtf16Pattern", 1 )]
	public void NativeErrorsKeepOriginalDiagnosticOwnership( string hex, bool utf, bool remap, bool literal, int code, int offset, string managedCode, int managedOffset ) {
		var source = new string( Enumerable.Range( 0, hex.Length / 4 ).Select( n => (char)UInt16.Parse( hex.AsSpan( n * 4, 4 ), NumberStyles.HexNumber, CultureInfo.InvariantCulture ) ).ToArray() );
		var o = new PcreWordOptions { Utf16 = utf, EscapedCrIsLf = remap, AltVerbNames = !literal, AltExtendedClass = !literal };
		var n = literal ? PcreNative16Oracle.ExecuteLiteral( Words( source ), [], utf, 0, escapedCrIsLf: remap ) : PcreNative16Oracle.ExecuteSequence( Words( source ), [], utf, 0, escapedCrIsLf: remap, altVerbNames: true, altExtendedClass: true );
		Assert.Equal( ("E", code, (uint)offset), (n.Kind, n.ErrorCode, n.ErrorOffset) ); var c = literal ? PcreWordLiteralCompiler.CompileLiteral( source.AsMemory(), o ) : PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), o );
		Assert.Equal( new PcreWordDiagnostic( Enum.Parse<PcreWordDiagnosticCode>( managedCode ), managedOffset ), c.Diagnostic );
	}
	private static PcreWordOptions LiteralConflicts( PcreWordOptions o, int flags ) => o with { DotAll = ( flags & 1 ) != 0, Multiline = ( flags & 2 ) != 0, NoAutoCapture = ( flags & 4 ) != 0, Ungreedy = ( flags & 8 ) != 0,
		Extended = ( flags & 16 ) != 0, ExtendedMore = ( flags & 32 ) != 0, DuplicateNames = ( flags & 64 ) != 0, MatchUnsetBackreference = ( flags & 128 ) != 0, DollarEndOnly = ( flags & 256 ) != 0, AltCircumflex = ( flags & 512 ) != 0,
		NoAutoPossess = ( flags & 1024 ) != 0, NoDotStarAnchor = ( flags & 2048 ) != 0, AltBsux = ( flags & 4096 ) != 0, ExtraAltBsux = ( flags & 8192 ) != 0, AltVerbNames = ( flags & 16384 ) != 0,
		BadEscapeIsLiteral = ( flags & 32768 ) != 0, AllowEmptyClass = ( flags & 65536 ) != 0, NeverUtf = ( flags & 131072 ) != 0, NeverUcp = ( flags & 262144 ) != 0, NeverBackslashC = ( flags & 524288 ) != 0, PythonOctal = ( flags & 1048576 ) != 0, NoBackslashZero = ( flags & 2097152 ) != 0 };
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
					options.AltExtendedClass, options.DuplicateNames, options.MatchUnsetBackreference, options.DollarEndOnly, options.AltCircumflex, options.FirstLine, options.Caseless, options.NoAutoPossess, options.NoStartOptimize, options.NoDotStarAnchor, options.AltBsux, options.ExtraAltBsux, options.AltVerbNames, options.BadEscapeIsLiteral, options.AllowEmptyClass, options.NeverUtf, options.NeverUcp, options.NeverBackslashC, options.PythonOctal, options.NoBackslashZero, options.EscapedCrIsLf );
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
	private static string Hex( string value ) => String.Concat( value.Select( c => FormattableString.Invariant( $"{(int)c:X4}" ) ) );
	private static ushort[] Words( string value ) => value.Select( c => (ushort)c ).ToArray();
	private static string Spans( PcreWordMatch? match ) => match is null ? "" : String.Join( ",", match.Captures.Select( c => c is { } v
		? FormattableString.Invariant( $"{v.CodeUnitIndex}:{v.CodeUnitLength}" ) : "-" ) );
}
