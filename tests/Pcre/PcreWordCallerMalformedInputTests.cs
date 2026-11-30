using System.Globalization;
using System.Text;
using Icod.Expressions.PackageSmoke;
using Icod.Expressions.Pcre;
using Xunit;

namespace Icod.Expressions.Tests.Pcre;

public sealed class PcreWordCallerMalformedInputTests {
	[Theory]
	[InlineData( @"\q", "q", true, false, "M" )]
	[InlineData( @"\u0041", "u0041", true, false, "M" )]
	[InlineData( @"[\q]", "q", true, false, "M" )]
	[InlineData( "[]", "a", false, true, "N" )]
	[InlineData( "[^]", "\n", false, true, "M" )]
	[InlineData( "[]{0}a", "a", false, true, "M" )]
	[InlineData( @"\q[^]", "q😀", true, true, "M" )]
	[InlineData( "a", "a", false, false, "M" )]
	[InlineData( "[]]", "]", false, false, "M" )]
	public void CallerMalformedPoliciesUseNativeWordSemantics( string source, string subject, bool bad, bool empty, string kind ) {
		var n = PcreNative16Oracle.ExecuteSequence( Words( source ), Words( subject ), true, 0, badEscapeIsLiteral: bad, allowEmptyClass: empty );
		Assert.Equal( kind, n.Kind ); var c = PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), new() { Utf16 = true, BadEscapeIsLiteral = bad, AllowEmptyClass = empty } );
		Assert.True( c.IsSuccess, c.Diagnostic?.ToString() ); var r = c.Pattern!.Match( subject.AsMemory() ); Assert.True( r.IsSuccess ); Assert.Equal( n.Captures, Spans( r.Match ) );
	}
	public static IEnumerable<object[]> RecoveryCases() {
		var cases = new (string Source, string Subject)[] {
			(@"(*MARK:\q)a", "a"), ("\\q(?<x>\ud800)", "q\ud800"), (@"\q", "zq"), (@"\j", "j"), (@"\l", "l"), (@"\m", "m"), (@"\y", "y"), (@"\", @"\"),
			(@"[\q]", "q"), (@"\u0041", "u0041"), (@"\U00000041", "U00000041"), (@"\x{2z}", "x{2z}"),
			(@"\o{8}", "oooooooo"), (@"\p{Missing}", "p{Missing}"), (@"[\p{Missing}]", "pMissing"),
			(@"\g<bad-name>(a)\1", "g<bad-name>aa"), (@"\g{0}(a)\1", "g{0}aa"), (@"\g{65536}", "g{65536}"),
			(@"\g{65535}", "g{65535}"), (@"\k<missing>", "k<missing>"), (@"\N{U+0100}", "ĀN{U+0100}"),
			(@"\x{1000}", "x{1000}"), (@"\x{D800}", "x{D800}"), (@"\x{110000}", "x{110000}"),
			(@"\q(?<x>a)\k<x>(*MARK:N)", "qaa"), (@"\g<bad-name>(?<x>é)\k<x>", "g<bad-name>éé"),
			(@"[\N]", "N"), (@"[\R]", "R"), (@"\é", "é"), (@"\Ā", "Ā"), (@"\😀", "😀"),
			(@"\p{L}\o{101}\x{41}", "éAA"), (@"\q|(?<x>ab)", "ab"), (@"(?[ [a] ])\q", "aq")
		};
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var flags in Enumerable.Range( 0, 4 ) ) {
				foreach ( var prefix in new[] { "", "(*NO_JIT)" } ) {
					foreach ( var item in cases ) {
						if ( utf && item.Source.Contains( '\ud800' ) ) { continue; }
						yield return new object[] { String.Concat( prefix, item.Source ), item.Subject, utf, flags };
					}
				}
			}
		}
	}
	[Theory]
	[MemberData( nameof( RecoveryCases ) )]
	public void RecoveryAndRetainedRejectionsFollowDirectNativeContext( string source, string subject, bool utf, int flags ) =>
		CompareNative( source, subject, Options( flags ) with { Utf16 = utf } );

	public static IEnumerable<object[]> EmptyCases() {
		var cases = new (string Source, string Subject)[] {
			("[]", ""), ("[]", "a"), ("[^]", "\r\n😀"), ("[]]", "]"), ("[^]]", "a]"), ("[^^]", "a^"),
			("[]*", "a"), ("[]+", "a"), ("[]?", "a"), ("[]{0}a", "a"), ("[]{0,2}a", "a"),
			("[]*+a", "a"), ("[]*?a", "a"), ("(?:[]|(?<x>a))b", "ab"), ("(?<x>[])?a", "a"),
			("(?=[])a|(?<x>b)", "ab"), ("(?![])(?<x>a)", "a"), ("(?<=[])a", "a"), ("(?<=[]{0})a", "a"),
			("(?<=[^])(?<x>a)", "😀a"), ("(?(?=[])a|(?<x>b))", "b"), ("(?(DEFINE)(?<x>[^]))(?&x)", "😀"),
			("(?<x>[^])\\k<x>", "😀😀"), ("(?xx)[ ]", " a]"), ("(?x)[ ]", " ]"), ("(?xx)[^ ]", "\n ]"),
			("(?xx)[\\Q\\E]", "]"), ("(?x)(?^)[ ]", " ]"), (@"[^]\R", "a\n"),
			(@"[^](*MARK:N)(*SKIP:N)X|b", "ab"), (@"[](*COMMIT)X|(?<x>ab)", "ab"), (@"[^](*ACCEPT:N)", "😀")
		};
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var flags in Enumerable.Range( 0, 4 ) ) {
				foreach ( var prefix in new[] { "", "(*NO_JIT)" } ) {
					foreach ( var item in cases ) { yield return new object[] { String.Concat( prefix, item.Source ), item.Subject, utf, flags }; }
				}
			}
		}
	}
	[Theory]
	[MemberData( nameof( EmptyCases ) )]
	public void EmptyClassRecognitionPreservesNativeAtomsQuantifiersAndControls( string source, string subject, bool utf, int flags ) =>
		CompareNative( source, subject, Options( flags ) with { Utf16 = utf } );

	public static IEnumerable<object[]> EscapeProfileCases() {
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var flags in Enumerable.Range( 0, 4 ) ) {
				foreach ( var escapes in Enumerable.Range( 0, 4 ) ) {
					foreach ( var source in new[] { @"\q\u0041", @"\u{8}", @"\u{1G}", @"[\uD800]", @"[\q]", @"(*MARK:\q)a", @"(*MARK:\u{100})\q", @"(?=(\q\K))q?" } ) {
						foreach ( var prefix in new[] { "", "(*NO_JIT)" } ) { yield return new object[] { String.Concat( prefix, source ), utf, flags, escapes }; }
					}
				}
			}
		}
	}
	[Theory]
	[MemberData( nameof( EscapeProfileCases ) )]
	public void CompileContextBitsComposeWithoutRelaxingAlternateVerbNames( string source, bool utf, int flags, int escapes ) =>
		CompareNative( source, "qu0041qAĀ", Options( flags ) with { Utf16 = utf, AltBsux = ( escapes & 1 ) != 0, ExtraAltBsux = ( escapes & 2 ) != 0,
			AltVerbNames = true, AllowLookaroundBackslashK = true, NoAutoPossess = true } );

	public static IEnumerable<object[]> AlgebraCases() {
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var flags in Enumerable.Range( 0, 4 ) ) {
				foreach ( var prefix in new[] { "", "(*NO_JIT)" } ) {
					foreach ( var source in new[] { "[[a]||[]]", "[[a]&&[]]", "[[^]--[a]]", "[[^]~~[a]]", @"[[\q]||[]]", @"(?[ [\q] ])", @"(?[ [a] | [] ])", @"(?[ [a] ])\q" } ) {
						yield return new object[] { String.Concat( prefix, source ), utf, flags };
					}
				}
			}
		}
	}
	[Theory]
	[MemberData( nameof( AlgebraCases ) )]
	public void OrdinaryUtsAndPerlClassesKeepTheirNativeRecognitionBoundaries( string source, bool utf, int flags ) =>
		CompareNative( source, "aq😀", Options( flags ) with { Utf16 = utf, AltExtendedClass = true } );

	public static IEnumerable<object[]> CompositionCases() {
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var flags in Enumerable.Range( 0, 4 ) ) {
				foreach ( var prefix in new[] { "", "(*NO_JIT)" } ) {
					foreach ( var earlier in new[] { 0, 1, 2, 4, 8, 16, 32, 64, 128, 256, 512, 1024, 2048, 4096, 8191 } ) {
						yield return new object[] { utf, flags, prefix, earlier };
					}
				}
			}
		}
	}
	[Theory]
	[MemberData( nameof( CompositionCases ) )]
	public void BothPoliciesComposeWithEarlierFlagsSourceResetAndEffectiveMode( bool utf, int flags, string prefix, int earlier ) =>
		CompareNative( String.Concat( prefix, @"(*UTF16)(*UCP)(?J)(?^)(*MARK:\x41)(?<x>\q[^]?) | (?<x>a)?\k<x>" ), "qa\naa",
			Earlier( Options( flags ), earlier ) with { Utf16 = utf, FirstLine = true, Caseless = true, AltVerbNames = true } );

	[Fact]
	public void RawEmptyClassesClassifyEveryOriginalCodeUnitIncludingSurrogates() {
		foreach ( var source in new[] { "[]", "[^]" } ) {
			var p = Compile( source, new() { AllowEmptyClass = true, Policy = new() { Anchored = true } } );
			for ( var first = 0; first <= 0xFFFF; first += 4096 ) {
				var subject = new string( Enumerable.Range( first, 4096 ).Select( n => (char)n ).ToArray() );
				var native = PcreNative16Oracle.ExecuteSequenceStarts( Words( source ), Words( subject ), false, 1, allowEmptyClass: true );
				for ( var start = 0; start <= subject.Length; start++ ) {
					var actual = p.Match( subject.AsMemory(), start ); Assert.True( actual.IsSuccess ); Assert.Equal( native[start].Captures, Spans( actual.Match ) );
					Assert.Equal( source == "[]" || start == subject.Length ? "N" : "M", native[start].Kind );
				}
			}
		}
	}

	[Fact]
	public void EveryNativeHelperForwardsPoliciesWithoutChangingEarlierArguments() {
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var flags in Enumerable.Range( 0, 4 ) ) {
				foreach ( var defaults in new[] { 0, 1, 2, 63 } ) {
					const string source = @"\q[^]?"; const string subject = "qa"; var o = Options( flags );
					var batch = PcreNative16Oracle.ExecuteSequenceStartPolicies( Words( source ), Words( subject ), utf, defaults, badEscapeIsLiteral: o.BadEscapeIsLiteral, allowEmptyClass: o.AllowEmptyClass );
					var starts = PcreNative16Oracle.ExecuteSequenceStarts( Words( source ), Words( subject ), utf, defaults, badEscapeIsLiteral: o.BadEscapeIsLiteral, allowEmptyClass: o.AllowEmptyClass );
					for ( var start = 0; start <= subject.Length; start++ ) {
						var row = PcreNative16Oracle.ExecuteSequencePolicies( Words( source ), Words( subject ), utf, (uint)start, defaults, badEscapeIsLiteral: o.BadEscapeIsLiteral, allowEmptyClass: o.AllowEmptyClass );
						for ( var mask = 0; mask < 64; mask++ ) {
							var single = PcreNative16Oracle.ExecuteSequence( Words( source ), Words( subject ), utf, (uint)start, defaults, mask, badEscapeIsLiteral: o.BadEscapeIsLiteral, allowEmptyClass: o.AllowEmptyClass );
							EqualProtocol( single, row[mask] ); EqualProtocol( single, batch[start * 64 + mask] );
							if ( mask == 0 ) { EqualProtocol( single, starts[start] ); }
						}
					}
					var literalBatch = PcreNative16Oracle.ExecuteLiteralStartPolicies( Words( "a" ), Words( "a" ), utf, defaults, firstLine: true, caseless: true, noStartOptimize: true, badEscapeIsLiteral: o.BadEscapeIsLiteral, allowEmptyClass: o.AllowEmptyClass );
					var literalRow = PcreNative16Oracle.ExecuteLiteralPolicies( Words( "a" ), Words( "a" ), utf, 0, defaults, firstLine: true, caseless: true, noStartOptimize: true, badEscapeIsLiteral: o.BadEscapeIsLiteral, allowEmptyClass: o.AllowEmptyClass );
					for ( var mask = 0; mask < 64; mask++ ) {
						var single = PcreNative16Oracle.ExecuteLiteral( Words( "a" ), Words( "a" ), utf, 0, defaults, mask, firstLine: true, caseless: true, noStartOptimize: true, badEscapeIsLiteral: o.BadEscapeIsLiteral, allowEmptyClass: o.AllowEmptyClass );
						EqualProtocol( single, literalRow[mask] ); EqualProtocol( single, literalBatch[mask] );
						if ( flags != 0 ) { Assert.Equal( ("E", 192, 0u), (single.Kind, single.ErrorCode, single.ErrorOffset) ); }
					}
				}
			}
		}
	}

	[Fact]
	public void SeventeenLiteralConflictsKeepNativePriorityOverLengthAndUtf() {
		foreach ( var flags in new[] { 1, 2, 3 } ) {
			foreach ( var earlier in new[] { 0, 1, 2, 4, 8, 16, 32, 64, 128, 256, 512, 1024, 2048, 4096, 8191 } ) {
				foreach ( var escapes in Enumerable.Range( 0, 4 ) ) {
					var o = Earlier( Options( flags ), earlier ) with { Utf16 = true, AltBsux = ( escapes & 1 ) != 0, ExtraAltBsux = ( escapes & 2 ) != 0, AltVerbNames = ( escapes & 1 ) != 0, FirstLine = true, Caseless = true };
					var n = PcreNative16Oracle.ExecuteLiteral( [0xD800], [], true, 0, dotAll: o.DotAll, multiline: o.Multiline, noAutoCapture: o.NoAutoCapture, ungreedy: o.Ungreedy, extended: o.Extended, extendedMore: o.ExtendedMore,
						duplicateNames: o.DuplicateNames, matchUnsetBackreference: o.MatchUnsetBackreference, dollarEndOnly: o.DollarEndOnly, altCircumflex: o.AltCircumflex, noAutoPossess: o.NoAutoPossess, noStartOptimize: o.NoStartOptimize,
						noDotStarAnchor: o.NoDotStarAnchor, altBsux: o.AltBsux, extraAltBsux: o.ExtraAltBsux, altVerbNames: o.AltVerbNames, badEscapeIsLiteral: o.BadEscapeIsLiteral, allowEmptyClass: o.AllowEmptyClass );
					Assert.Equal( ("E", 192, 0u), (n.Kind, n.ErrorCode, n.ErrorOffset) );
					Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidSyntax, 0 ), PcreWordLiteralCompiler.CompileLiteral( "\ud800".AsMemory(), o with { MaxPatternLength = 0 } ).Diagnostic );
					Assert.Equal( PcreWordDiagnosticCode.InvalidWorkLimit, PcreWordLiteralCompiler.CompileLiteral( "\ud800".AsMemory(), o with { MatchWorkLimit = 0 } ).Diagnostic?.Code );
					using var cancel = new CancellationTokenSource(); cancel.Cancel(); Assert.Throws<OperationCanceledException>( () => PcreWordLiteralCompiler.CompileLiteral( "a".AsMemory(), o, cancel.Token ) );
				}
			}
		}
	}

	[Theory]
	[InlineData( @"\q(?<x>a)\k<x>", "qaa" )]
	[InlineData( "[]*a", "a" )]
	[InlineData( "(?<x>[^])+b", "😀b" )]
	[InlineData( @"\q(*MARK:N)(*SKIP:N)X|a", "qa" )]
	public void RecoveryAndEmptyClassesHaveExactWorkCancellationAndReuse( string source, string subject ) {
		var trace = new List<int>(); var o = Options( 3 ) with { Utf16 = true, WorkObserver = trace.Add };
		var observed = Compile( source, o ).Match( subject.AsMemory() ); Assert.True( observed.IsSuccess ); Assert.NotEmpty( trace ); var work = trace.Count;
		Assert.Equal( Enumerable.Range( 1, work ), trace );
		Assert.Equal( Spans( observed.Match ), Spans( Compile( source, o with { WorkObserver = null, MatchWorkLimit = work } ).Match( subject.AsMemory() ).Match ) );
		Assert.Equal( PcreWordDiagnosticCode.MatchWorkLimitExceeded, Compile( source, o with { WorkObserver = null, MatchWorkLimit = work - 1 } ).Match( subject.AsMemory() ).Diagnostic?.Code );
		for ( var step = 1; step <= work; step++ ) {
			using var cancel = new CancellationTokenSource(); var stop = step;
			var p = Compile( source, o with { WorkObserver = value => { if ( value == stop ) { cancel.Cancel(); } } } );
			Assert.Throws<OperationCanceledException>( () => p.Match( subject.AsMemory(), cancellationToken: cancel.Token ) );
			Assert.Equal( Spans( observed.Match ), Spans( p.Match( subject.AsMemory() ).Match ) );
		}
	}

	[Fact]
	public async Task RecoveredPatternsOwnSourceMetadataAndReadAuthoritativeWindows() {
		const string source = @"(*UTF16)\q(?<x>[^])"; var input = String.Concat( "\ud800", source, "\udfff" ).ToCharArray();
		var c = PcreWordSequenceCompiler.CompileSequence( input.AsMemory( 1, source.Length ), Options( 3 ) ); Assert.True( c.IsSuccess ); Array.Fill( input, 'z' );
		var p = c.Pattern!; var subject = "_q😀_".ToCharArray(); var saved = p.Match( subject.AsMemory( 1, 3 ) ).Match; Assert.NotNull( saved ); Array.Fill( subject, 'z' );
		var results = await Task.WhenAll( Enumerable.Range( 0, 32 ).Select( _ => Task.Run( () => p.Match( "q😀".AsMemory() ) ) ) );
		Assert.All( results, r => { Assert.True( r.IsSuccess ); Assert.Equal( "0:3,1:2", Spans( r.Match ) ); } );
		Assert.Equal( "0:3,1:2", Spans( saved ) ); Assert.Equal( new[] { "x" }, saved.CaptureInfo.Names );
		var viewed = "_X😀_".ToCharArray(); var mutable = Compile( source, Options( 3 ) with { WorkObserver = n => { if ( n == 1 ) { viewed[1] = 'q'; } } } );
		Assert.Equal( "0:3,1:2", Spans( mutable.Match( viewed.AsMemory( 1, 3 ) ).Match ) );
	}

	[Fact]
	public void ValidationAndStructuralAdmissionStillPrecedeMalformedPolicies() {
		var o = Options( 3 ) with { Utf16 = true };
		using var cancel = new CancellationTokenSource(); cancel.Cancel();
		Assert.Throws<OperationCanceledException>( () => PcreWordSequenceCompiler.CompileSequence( @"\q[]".AsMemory(), o, cancel.Token ) );
		Assert.Equal( PcreWordDiagnosticCode.InvalidWorkLimit, PcreWordSequenceCompiler.CompileSequence( "\ud800".AsMemory(), o with { MatchWorkLimit = 0 } ).Diagnostic?.Code );
		Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidUtf16Pattern, 2 ), PcreWordSequenceCompiler.CompileSequence( "\\q\ud800".AsMemory(), o ).Diagnostic );
		Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidUtf16Pattern, 10 ), PcreWordSequenceCompiler.CompileSequence( "(*UTF16)\\q\ud800".AsMemory(), o with { Utf16 = false } ).Diagnostic );
		var p = Compile( @"\q", o ); Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidUtf16Subject, 2 ), p.Match( "qX\ud800".AsMemory() ).Diagnostic );
		Assert.Equal( "1:1", Spans( p.Match( "\ud800q".AsMemory(), 1 ).Match ) ); Assert.Equal( "0:1", Spans( p.Match( "\ud800q\udfff".AsMemory( 1, 1 ) ).Match ) );
		foreach ( var start in new[] { -1, 1, 3 } ) { Assert.Equal( PcreWordDiagnosticCode.InvalidStartOffset, p.Match( "😀".AsMemory(), start ).Diagnostic?.Code ); }
		Assert.Equal( PcreWordDiagnosticCode.PatternLengthLimitExceeded, PcreWordSequenceCompiler.CompileSequence( @"\q".AsMemory(), o with { MaxPatternLength = 1 } ).Diagnostic?.Code );
		Assert.Equal( PcreWordDiagnosticCode.PatternLengthLimitExceeded, PcreWordSequenceCompiler.CompileSequence( new string( 'q', 4097 ).AsMemory(), o ).Diagnostic?.Code );
		foreach ( var source in new[] { @"\q{65}", @"(*UTF16)\C", "(*TURKISH_CASING)a", "(*LIMIT_MATCH=10000)a", "(*COMMIT:N)(?=a).", @"\A(?(DEFINE)(?<x>(a)(*ACCEPT:N)b))(?&x(2))\2" } ) {
			Assert.Equal( PcreWordDiagnosticCode.UnsupportedSyntax, PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), o ).Diagnostic?.Code );
		}
	}

	[Fact]
	public void SharedPoliciesRetainIndependentByteAndWordCoordinates() {
		const string source = @"\q(?<x>é)😀\K[^]"; const string subject = "qé😀字"; var bytes = Encoding.UTF8.GetBytes( subject );
		var b = PcreByteCompiler.Compile( Encoding.UTF8.GetBytes( source ), new() { Utf8 = true, BadEscapeIsLiteral = true, AllowEmptyClass = true } ); Assert.True( b.IsSuccess );
		var bm = b.Pattern!.Match( bytes ); var wm = Compile( source, Options( 3 ) with { Utf16 = true } ).Match( subject.AsMemory() ); Assert.True( bm.IsSuccess ); Assert.True( wm.IsSuccess ); Assert.NotNull( bm.Match ); Assert.NotNull( wm.Match );
		var spans = String.Join( ",", bm.Match.Captures.Select( c => c is { } v ? FormattableString.Invariant( $"{v.ByteIndex}:{v.ByteLength}" ) : "-" ) );
		var map = new PcreDualWidthCoordinates( bytes, subject ); Assert.Equal( map.ByteCaptures( spans ), map.WordCaptures( Spans( wm.Match ) ) );
	}
	[Theory]
	[InlineData( "\\q", false, false, true, 103, 2, "UnsupportedSyntax", 0 )]
	[InlineData( "\\", false, false, true, 101, 1, "InvalidSyntax", 0 )]
	[InlineData( "\\x{2z}", false, false, true, 167, 5, "InvalidSyntax", 0 )]
	[InlineData( "\\o{888}", false, false, true, 164, 4, "InvalidSyntax", 0 )]
	[InlineData( "\\x{110000}", false, false, true, 134, 9, "InvalidSyntax", 0 )]
	[InlineData( "\\x{110000}", false, true, true, 105, 9, "InvalidSyntax", 2 )]
	[InlineData( "\\x{10000}", false, false, true, 134, 8, "InvalidSyntax", 0 )]
	[InlineData( "\\p{Missing}", false, false, true, 147, 11, "UnsupportedSyntax", 0 )]
	[InlineData( "[\\p{Missing}]", false, false, true, 147, 12, "UnsupportedSyntax", 0 )]
	[InlineData( "[\\p{Missing}]", false, true, true, 147, 12, "UnsupportedSyntax", 0 )]
	[InlineData( "\\g{65535}", false, false, true, 115, 9, "InvalidSyntax", 0 )]
	[InlineData( "\\g{65535}", false, true, true, 115, 9, "InvalidSyntax", 0 )]
	[InlineData( "\\g{65536}", false, false, true, 161, 2, "InvalidSyntax", 0 )]
	[InlineData( "\\g{65536}", false, true, true, 105, 8, "InvalidSyntax", 2 )]
	[InlineData( "\\g<bad-name>(a)\\1", false, false, true, 142, 6, "InvalidSyntax", 0 )]
	[InlineData( "\\k<missing>", false, false, true, 115, 3, "InvalidSyntax", 0 )]
	[InlineData( "\\k<missing>", false, true, true, 115, 3, "InvalidSyntax", 0 )]
	[InlineData( "[\\N]", false, false, true, 171, 3, "InvalidSyntax", 1 )]
	[InlineData( "[\\N]", false, true, true, 171, 3, "InvalidSyntax", 1 )]
	[InlineData( "(?[ [\\q] ])", false, false, true, 103, 7, "UnsupportedSyntax", 0 )]
	[InlineData( "(?[ [\\q] ])", false, true, true, 103, 7, "UnsupportedSyntax", 0 )]
	[InlineData( "(*MARK:\\q)a", false, false, true, 103, 9, "InvalidSyntax", 7 )]
	[InlineData( "(*MARK:\\q)a", false, true, true, 103, 9, "InvalidSyntax", 7 )]
	[InlineData( "[", false, false, true, 106, 1, "InvalidSyntax", 0 )]
	[InlineData( "[", false, true, true, 106, 1, "InvalidSyntax", 0 )]
	[InlineData( "(?<=[])a", false, false, true, 125, 0, "InvalidSyntax", 0 )]
	[InlineData( "(?<=[])a", false, true, true, 125, 0, "InvalidSyntax", 0 )]
	[InlineData( "(?<=[]{0})a", false, false, true, 125, 0, "InvalidSyntax", 0 )]
	[InlineData( "(?<=[]{0})a", false, true, true, 125, 0, "InvalidSyntax", 0 )]
	[InlineData( "\\N{U+0100}", false, false, true, 193, 10, "InvalidSyntax", 0 )]
	[InlineData( "[\\x{10000}]", false, false, true, 134, 9, "InvalidSyntax", 1 )]
	[InlineData( "(?[[a] | []])", false, false, true, 122, 13, "InvalidSyntax", 0 )]
	[InlineData( "(?[[a] | []])", false, true, true, 122, 13, "InvalidSyntax", 0 )]
	[InlineData( "\\q", true, false, true, 103, 2, "UnsupportedSyntax", 0 )]
	[InlineData( "\\", true, false, true, 101, 1, "InvalidSyntax", 0 )]
	[InlineData( "\\x{2z}", true, false, true, 167, 5, "InvalidSyntax", 0 )]
	[InlineData( "\\o{888}", true, false, true, 164, 4, "InvalidSyntax", 0 )]
	[InlineData( "\\x{110000}", true, false, true, 134, 9, "InvalidSyntax", 0 )]
	[InlineData( "\\x{110000}", true, true, true, 105, 9, "InvalidSyntax", 2 )]
	[InlineData( "\\p{Missing}", true, false, true, 147, 11, "UnsupportedSyntax", 0 )]
	[InlineData( "[\\p{Missing}]", true, false, true, 147, 12, "UnsupportedSyntax", 0 )]
	[InlineData( "[\\p{Missing}]", true, true, true, 147, 12, "UnsupportedSyntax", 0 )]
	[InlineData( "\\g{65535}", true, false, true, 115, 9, "InvalidSyntax", 0 )]
	[InlineData( "\\g{65535}", true, true, true, 115, 9, "InvalidSyntax", 0 )]
	[InlineData( "\\g{65536}", true, false, true, 161, 2, "InvalidSyntax", 0 )]
	[InlineData( "\\g{65536}", true, true, true, 105, 8, "InvalidSyntax", 2 )]
	[InlineData( "\\g<bad-name>(a)\\1", true, false, true, 142, 6, "InvalidSyntax", 0 )]
	[InlineData( "\\k<missing>", true, false, true, 115, 3, "InvalidSyntax", 0 )]
	[InlineData( "\\k<missing>", true, true, true, 115, 3, "InvalidSyntax", 0 )]
	[InlineData( "[\\N]", true, false, true, 171, 3, "InvalidSyntax", 1 )]
	[InlineData( "[\\N]", true, true, true, 171, 3, "InvalidSyntax", 1 )]
	[InlineData( "(?[ [\\q] ])", true, false, true, 103, 7, "UnsupportedSyntax", 0 )]
	[InlineData( "(?[ [\\q] ])", true, true, true, 103, 7, "UnsupportedSyntax", 0 )]
	[InlineData( "(*MARK:\\q)a", true, false, true, 103, 9, "InvalidSyntax", 7 )]
	[InlineData( "(*MARK:\\q)a", true, true, true, 103, 9, "InvalidSyntax", 7 )]
	[InlineData( "[", true, false, true, 106, 1, "InvalidSyntax", 0 )]
	[InlineData( "[", true, true, true, 106, 1, "InvalidSyntax", 0 )]
	[InlineData( "(?<=[])a", true, false, true, 125, 0, "InvalidSyntax", 0 )]
	[InlineData( "(?<=[])a", true, true, true, 125, 0, "InvalidSyntax", 0 )]
	[InlineData( "(?<=[]{0})a", true, false, true, 125, 0, "InvalidSyntax", 0 )]
	[InlineData( "(?<=[]{0})a", true, true, true, 125, 0, "InvalidSyntax", 0 )]
	[InlineData( "\\x{D800}", true, false, true, 173, 7, "InvalidSyntax", 0 )]
	[InlineData( "(?[[a] | []])", true, false, true, 122, 13, "InvalidSyntax", 0 )]
	[InlineData( "(?[[a] | []])", true, true, true, 122, 13, "InvalidSyntax", 0 )]
	[InlineData( "[]", true, false, false, 106, 2, "InvalidSyntax", 0 )]
	[InlineData( "[^]", true, true, false, 106, 3, "InvalidSyntax", 0 )]
	public void NativeErrorsRetainDistinctOriginalManagedDiagnostics( string source, bool utf, bool bad, bool empty, int code, int offset, string managedCode, int managedOffset ) {
		var n = PcreNative16Oracle.ExecuteSequence( Words( source ), [], utf, 0, badEscapeIsLiteral: bad, allowEmptyClass: empty, altVerbNames: true );
		Assert.Equal( ("E", code, (uint)offset), (n.Kind, n.ErrorCode, n.ErrorOffset) );
		Assert.Equal( new PcreWordDiagnostic( Enum.Parse<PcreWordDiagnosticCode>( managedCode ), managedOffset ),
			PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), new() { Utf16 = utf, BadEscapeIsLiteral = bad, AllowEmptyClass = empty, AltVerbNames = true } ).Diagnostic );
	}
	[Fact]
	public void RecoveryRetainsReferenceAndRepeatAdmissionCeilings() {
		foreach ( var source in new[] { @"\o{888}", @"\x{10000}", @"\u{100}" } ) {
			var o = new PcreWordOptions { BadEscapeIsLiteral = true, AltBsux = true }; var n = PcreNative16Oracle.ExecuteSequence( Words( source ), [], false, 0, badEscapeIsLiteral: true, altBsux: true );
			Assert.Equal( "N", n.Kind ); Assert.Equal( PcreWordDiagnosticCode.UnsupportedSyntax, PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), o ).Diagnostic?.Code );
		}
		var reference = String.Concat( @"\g{300}", String.Concat( Enumerable.Repeat( "()", 300 ) ) );
		var enabled = PcreWordSequenceCompiler.CompileSequence( reference.AsMemory(), new() { BadEscapeIsLiteral = true } );
		Assert.Equal( PcreWordSequenceCompiler.CompileSequence( reference.AsMemory() ).Diagnostic, enabled.Diagnostic ); Assert.NotNull( enabled.Diagnostic );
	}
	private static PcreWordOptions Options( int flags ) => new() { BadEscapeIsLiteral = ( flags & 1 ) != 0, AllowEmptyClass = ( flags & 2 ) != 0 };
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
					options.AltExtendedClass, options.DuplicateNames, options.MatchUnsetBackreference, options.DollarEndOnly, options.AltCircumflex, options.FirstLine, options.Caseless, options.NoAutoPossess, options.NoStartOptimize, options.NoDotStarAnchor, options.AltBsux, options.ExtraAltBsux, options.AltVerbNames, options.BadEscapeIsLiteral, options.AllowEmptyClass );
			if ( native[0].Kind == "E" ) { Assert.False( compiled.IsSuccess ); Assert.NotNull( compiled.Diagnostic ); Assert.Null( compiled.Pattern ); continue; }
			Assert.True( compiled.IsSuccess, String.Concat( source, ": ", compiled.Diagnostic ) ); var pattern = compiled.Pattern!;
			Assert.Equal( NativeNames( pattern.CaptureInfo ), CanonicalNativeNames( native[0].Names ) );
			for ( var start = 0; start <= subject.Length; start++ ) {
				if ( ( options.Utf16 || source.Contains( "(*UTF16)", StringComparison.Ordinal ) ) && start < subject.Length && Char.IsLowSurrogate( subject[start] ) ) { continue; }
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
