using System.Globalization;
using System.Text;
using Icod.Expressions.PackageSmoke;
using Icod.Expressions.Pcre;
using Xunit;

namespace Icod.Expressions.Tests.Pcre;

public sealed class PcreWordCallerVerbNameTests {
	[Theory]
	[InlineData( @"(*MARK:\x{41})a", false )]
	[InlineData( "(*MARK:N)a", false )]
	[InlineData( "(*MARK:Ā😀)a", true )]
	[InlineData( @"(*MARK:\x{41})a", true )]
	[InlineData( @"(*MARK:\x41)a", true )]
	[InlineData( @"(*MARK:\Q)\Ea)a", true )]
	[InlineData( "(?x)(*MARK: A # ignored\n B )a", true )]
	[InlineData( @"(*MARK:\Q\E)a", true )]
	[InlineData( @"(*MARK:\x{100})a", true )]
	public void CallerVerbNamesUseNativeWordLabels( string source, bool alternate ) {
		var native = PcreNative16Oracle.ExecuteSequence( Words( source ), Words( "a" ), false, 0, altVerbNames: alternate );
		Assert.Equal( "M", native.Kind ); var actual = Compile( source, new() { AltVerbNames = alternate } ).Match( "a".AsMemory() );
		Assert.True( actual.IsSuccess ); Assert.NotNull( actual.Match ); Assert.Equal( native.Mark, Hex( actual.Match.MarkName ) );
	}
	public static IEnumerable<object[]> LabelCases() {
		var labels = new[] { "N", "é", "Ā😀", @"\x41", @"\x{100}", @"\x{0}Tail", @"\o{101}", @"\N{U+0100}",
			@"\a\cA\e\f\n\r\t", @"\é", @"\Ā", @"\😀", @"\Q A # X \E", @"\Q\E", @"\E", @"\u0041", @"\u{41}",
			@"\u{1G}", @"\U00000041", "N\0Tail", " A \t B ", "A# ignored\nB", "e\u0301", @"\)" };
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var alternate in new[] { false, true } ) {
				foreach ( var escapes in Enumerable.Range( 0, 4 ) ) {
					foreach ( var noJit in new[] { false, true } ) {
						foreach ( var label in labels ) {
							if ( alternate && !utf && label.Contains( @"\N{U+", StringComparison.Ordinal ) ) { continue; }
							if ( !alternate && label == @"\)" || alternate && escapes == 0 && ( label.Contains( @"\u", StringComparison.Ordinal ) || label.Contains( @"\U", StringComparison.Ordinal ) ) ) { continue; }
							yield return new object[] { String.Concat( noJit ? "(*NO_JIT)" : "", "(*MARK:", label, ")(?<x>a)" ), "za", utf, alternate, escapes };
						}
					}
				}
			}
		}
	}
	[Theory]
	[MemberData( nameof( LabelCases ) )]
	public void NativeLabelsPreserveUnitsEscapesQuotingAndRawControls( string source, string subject, bool utf, bool alternate, int escapes ) =>
		CompareNative( source, subject, Options( alternate, escapes ) with { Utf16 = utf } );

	public static IEnumerable<object[]> IdentityCases() {
		var pairs = new (string Left, string Right)[] { (@"\x41", "A"), ("A", @"\x41"), (@"\x{41}", "A"),
			("Ā😀", @"\x{100}😀"), (@"\x{41}\x{0}Tail", "A"), (@"\QA\E", "A"), ("N\0Tail", "N"),
			("é", "e\u0301"), ("N", "n"), (@"\x{100}", "Ā") };
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var alternate in new[] { false, true } ) {
				foreach ( var escapes in Enumerable.Range( 0, 4 ) ) {
					foreach ( var noJit in new[] { false, true } ) {
						foreach ( var caseless in new[] { false, true } ) {
							foreach ( var pair in pairs ) { yield return new object[] { String.Concat( noJit ? "(*NO_JIT)" : "", "a(*MARK:", pair.Left, ")b(*SKIP:", pair.Right, ")X|(?<x>ab)" ), utf, alternate, escapes, caseless }; }
						}
					}
				}
			}
		}
	}
	[Theory]
	[MemberData( nameof( IdentityCases ) )]
	public void DecodedNameIdentityControlsNativeSkipAndRemainsCaseSensitive( string source, bool utf, bool alternate, int escapes, bool caseless ) =>
		CompareNative( source, "zab", Options( alternate, escapes ) with { Utf16 = utf, Caseless = caseless } );

	public static IEnumerable<object[]> ConstructCases() {
		var bodies = new[] {
			@"(*MARK:\x41)(?<x>a)", @"(*:\x41)(?<x>a)", @"a(*ACCEPT:\x41)X", @"a(*FAIL:\x41)|(?<x>ab)",
			@"a(*F:\x41)|(?<x>ab)", @"a(*PRUNE:\x41)X|(?<x>ab)", @"a(*COMMIT:\x41)X|(?<x>ab)", @"a(*THEN:\x41)X|(?<x>ab)",
			@"a(*MARK:\x41)b(*SKIP:A)X|(?<x>ab)", @"(?:(*MARK:\x41)a|ab)c", @"(?=(*MARK:\x41)(a))a",
			@"(?*(*MARK:\x41)(a+))a", @"(?<=(*MARK:\x41)a)b", @"(?(?=(*MARK:\x41)a)a|b)",
			@"(?(DEFINE)(?<p>(*MARK:\x41)a))(?&p)b", @"(?<p>(*MARK:\x41)a(?&p)?b)",
			@"a(*MARK:\x41)(?:b(*MARK:B))?(*SKIP:A)X|b", @"a(*MARK:\Q\E)b(*SKIP:\Q\E)X|b",
			@"a(*MARK:\Q\E)b(*SKIP:)X|b", @"a(*MARK:\x{0}N)b(*SKIP:\x{0}Other)X|b",
			@"(*MARK:\x41)a\R(*SKIP:A)X|b", @"a\R(*MARK:\x41)(*SKIP:A)X|b",
			@"(*MARK:\x41)(?<x>a)\Kb", @"(?s).*?(*ACCEPT:\x41)", @"(*MARK:\x41)\Xb"
		};
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var alternate in new[] { false, true } ) {
				foreach ( var noJit in new[] { false, true } ) {
					foreach ( var body in bodies ) { yield return new object[] { String.Concat( noJit ? "(*NO_JIT)" : "", body ), utf, alternate }; }
				}
			}
		}
	}
	[Theory]
	[MemberData( nameof( ConstructCases ) )]
	public void WordLabelsRetainNativeVerbsCapturesCallsAndHistory( string source, bool utf, bool alternate ) =>
		CompareNative( source, "aab\nb", Options( alternate ) with { Utf16 = utf, FirstLine = true } );

	public static IEnumerable<object[]> TriviaCases() {
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var alternate in new[] { false, true } ) {
				foreach ( var prefix in new[] { "(?x)", "(?xx)", "(?x)(?-x)", "(?x)(?^)" } ) {
					foreach ( var dispatch in new[] { "", "(*NO_JIT)", "(*UTF16)(*UCP)(*NO_START_OPT)" } ) {
						foreach ( var label in new[] { " A # ignored\n B ", "A\u200eB", @"\Q A # B \E", "A(?#raw\nB" } ) {
							yield return new object[] { String.Concat( dispatch, prefix, "(*MARK:", label, ")(?<x>a)" ), utf, alternate };
						}
					}
				}
			}
		}
	}
	[Theory]
	[MemberData( nameof( TriviaCases ) )]
	public void AlternateNamesHonorSourceTriviaResetAndEffectiveWordMode( string source, bool utf, bool alternate ) =>
		CompareNative( source, "za", Options( alternate ) with { Utf16 = utf } );

	public static IEnumerable<object[]> CompositionCases() {
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var alternate in new[] { false, true } ) {
				foreach ( var escapes in Enumerable.Range( 0, 4 ) ) {
					foreach ( var noJit in new[] { false, true } ) {
						foreach ( var earlier in new[] { 0, 1, 2, 4, 8, 16, 32, 64, 128, 256, 512, 1024, 2048, 4096, 8191 } ) { yield return new object[] { utf, alternate, escapes, noJit, earlier }; }
					}
				}
			}
		}
	}
	[Theory]
	[MemberData( nameof( CompositionCases ) )]
	public void VerbNamesComposeWithEarlierCallerFlagsAndEscapePolicies( bool utf, bool alternate, int escapes, bool noJit, int earlier ) =>
		CompareNative( String.Concat( noJit ? "(*NO_JIT)" : "", @"(?J)(*MARK:\x41)(?<x> ^ [ A \t]* $ ) | ( . + ? ) | (?<x> b )? \k<x>" ), "A\nbb\n😀",
			Earlier( Options( alternate, escapes ), earlier ) with { Utf16 = utf, FirstLine = true, Caseless = true } );

	[Theory]
	[InlineData( @"(*MARK:\Q)\Ea)(?<x>a)", false, 0 )]
	[InlineData( @"(*MARK:\))(?<x>a)", true, 0 )]
	[InlineData( @"(*MARK:\x{10000})(?<x>a)", true, 0 )]
	[InlineData( @"(*MARK:\u{1F600})(?<x>a)", true, 2 )]
	[InlineData( @"(*MARK:\uD800)(?<x>a)", false, 1 )]
	[InlineData( "(*MARK:\ud800)(?<x>a)", false, 0 )]
	[InlineData( @"(*MARK:\u{1G})(?<x>a)", false, 2 )]
	[InlineData( @"(*MARK:\Q\E)(?<x>a)", true, 0 )]
	public void QuotedAndWideLabelsRetainOriginalUnits( string source, bool utf, int escapes ) => CompareNative( source, "za", Options( true, escapes ) with { Utf16 = utf } );

	[Theory]
	[InlineData( @"(*MARK:\d)a", 140, 9, 7 )]
	[InlineData( @"(*MARK:\1)a", 140, 9, 7 )]
	[InlineData( @"(*MARK:\Q)a", 160, 11, 11 )]
	[InlineData( "(*MARK:)a", 166, 7, 7 )]
	[InlineData( @"(*MARK:\uD800)a", 137, 9, 7 )]
	public void NativeNameErrorsKeepManagedOriginalDiagnostics( string source, int code, uint offset, int managed ) {
		var native = PcreNative16Oracle.ExecuteSequence( Words( source ), [], true, 0, altVerbNames: true );
		Assert.Equal( "E", native.Kind ); Assert.Equal( code, native.ErrorCode ); Assert.Equal( offset, native.ErrorOffset );
		Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidSyntax, managed ), PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), Options( true ) with { Utf16 = true } ).Diagnostic );
	}
	[Fact]
	public void UnicodeCodepointNamesRetainTheNativeUtfRequirement() {
		const string source = @"(*MARK:\N{U+0100})a";
		var native = PcreNative16Oracle.ExecuteSequence( Words( source ), [], false, 0, altVerbNames: true );
		Assert.Equal( "E", native.Kind ); Assert.Equal( 193, native.ErrorCode ); Assert.Equal( 17u, native.ErrorOffset );
		Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidSyntax, 7 ), PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), Options( true ) ).Diagnostic );
	}

	[Fact]
	public void EmptyDecodedNamesRemainNamedAndNamesAreNotNormalizedOrFolded() {
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var prefix in new[] { "", "(*NO_JIT)" } ) {
				foreach ( var pair in new[] { (@"a(*MARK:\Q\E)b(*SKIP:\Q\E)X|b", "M", "1:1"), (@"a(*MARK:\Q\E)b(*SKIP:)X|b", "N", ""), (@"a(*MARK:\x{0}N)b(*SKIP:\x{0}Other)X|b", "M", "1:1") } ) {
					var native = PcreNative16Oracle.ExecuteSequence( Words( String.Concat( prefix, pair.Item1 ) ), Words( "ab" ), utf, 0, altVerbNames: true );
					Assert.Equal( pair.Item2, native.Kind ); Assert.Equal( pair.Item3, native.Captures );
					var actual = Compile( String.Concat( prefix, pair.Item1 ), Options( true ) with { Utf16 = utf } ).Match( "ab".AsMemory() ); Assert.True( actual.IsSuccess ); Assert.Equal( native.Captures, Spans( actual.Match ) );
				}
			}
		}
	}

	[Fact]
	public void NativeVerbFlagsPreserveEveryBatchAndEarlierArgumentMeaning() {
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var alternate in new[] { false, true } ) {
				foreach ( var escapes in Enumerable.Range( 0, 4 ) ) {
					foreach ( var defaults in new[] { 0, 1, 2, 63 } ) {
						var o = Options( alternate, escapes ); const string source = @"(*MARK:\x41)(?<x>a)"; const string subject = "za";
						var batch = PcreNative16Oracle.ExecuteSequenceStartPolicies( Words( source ), Words( subject ), utf, defaults, altBsux: o.AltBsux, extraAltBsux: o.ExtraAltBsux, altVerbNames: alternate );
						Assert.Equal( alternate, ( batch[0].Options & 0x400000u ) != 0 );
						for ( var start = 0; start <= subject.Length; start++ ) {
							var row = PcreNative16Oracle.ExecuteSequencePolicies( Words( source ), Words( subject ), utf, (uint)start, defaults, altBsux: o.AltBsux, extraAltBsux: o.ExtraAltBsux, altVerbNames: alternate );
							for ( var mask = 0; mask < 64; mask++ ) {
								var single = PcreNative16Oracle.ExecuteSequence( Words( source ), Words( subject ), utf, (uint)start, defaults, mask, altBsux: o.AltBsux, extraAltBsux: o.ExtraAltBsux, altVerbNames: alternate );
								EqualProtocol( single, row[mask] ); EqualProtocol( single, batch[start * 64 + mask] );
							}
						}
						if ( alternate ) {
							var literal = PcreNative16Oracle.ExecuteLiteralStartPolicies( Words( "a" ), Words( "a" ), utf, defaults, firstLine: true, caseless: true, noStartOptimize: true, altBsux: o.AltBsux, extraAltBsux: o.ExtraAltBsux, altVerbNames: true );
							var row = PcreNative16Oracle.ExecuteLiteralPolicies( Words( "a" ), Words( "a" ), utf, 0, defaults, firstLine: true, caseless: true, noStartOptimize: true, altBsux: o.AltBsux, extraAltBsux: o.ExtraAltBsux, altVerbNames: true );
							Assert.All( literal, p => { Assert.Equal( "E", p.Kind ); Assert.Equal( 192, p.ErrorCode ); Assert.Equal( 0u, p.ErrorOffset ); } );
							for ( var mask = 0; mask < 64; mask++ ) { EqualProtocol( row[mask], literal[mask] ); }
						}
					}
				}
			}
		}
	}

	[Fact]
	public void FifteenLiteralConflictsRetainNativeErrorAndPriority() {
		foreach ( var flags in Enumerable.Range( 1, 32767 ) ) {
			var o = Earlier( Options( ( flags & 16384 ) != 0, ( ( flags & 4096 ) != 0 ? 1 : 0 ) | ( ( flags & 8192 ) != 0 ? 2 : 0 ) ), flags ) with { Utf16 = true,
				NoAutoPossess = ( flags & 1024 ) != 0, NoDotStarAnchor = ( flags & 2048 ) != 0, NoStartOptimize = true, FirstLine = true };
			var n = PcreNative16Oracle.ExecuteLiteral( [0xd800], [], true, 0, dotAll: o.DotAll, multiline: o.Multiline, noAutoCapture: o.NoAutoCapture, ungreedy: o.Ungreedy,
				extended: o.Extended, extendedMore: o.ExtendedMore, duplicateNames: o.DuplicateNames, matchUnsetBackreference: o.MatchUnsetBackreference, dollarEndOnly: o.DollarEndOnly,
				altCircumflex: o.AltCircumflex, firstLine: true, noAutoPossess: o.NoAutoPossess, noStartOptimize: true, noDotStarAnchor: o.NoDotStarAnchor, altBsux: o.AltBsux, extraAltBsux: o.ExtraAltBsux, altVerbNames: o.AltVerbNames );
			Assert.Equal( "E", n.Kind ); Assert.Equal( 192, n.ErrorCode ); Assert.Equal( 0u, n.ErrorOffset );
			Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidSyntax, 0 ), PcreWordLiteralCompiler.CompileLiteral( "\ud800".AsMemory(), o with { MaxPatternLength = 0 } ).Diagnostic );
			Assert.Equal( PcreWordDiagnosticCode.InvalidWorkLimit, PcreWordLiteralCompiler.CompileLiteral( "\ud800".AsMemory(), o with { MatchWorkLimit = 0 } ).Diagnostic?.Code );
			using var cancel = new CancellationTokenSource(); cancel.Cancel(); Assert.Throws<OperationCanceledException>( () => PcreWordLiteralCompiler.CompileLiteral( "\ud800".AsMemory(), o, cancel.Token ) );
		}
	}

	[Theory]
	[InlineData( @"(*MARK:\x41)(?<x>a)", "za" )]
	[InlineData( @"a(*MARK:\Q\E)b(*SKIP:\Q\E)X|b", "ab" )]
	[InlineData( @"a(*MARK:\x41)b(*SKIP:A)X|ab", "ab" )]
	[InlineData( @"(*UTF16)(*MARK:\x{1F600})(?<x>a)", "😀a" )]
	public void LabelsHaveExactWorkCancellationAndReuse( string source, string subject ) {
		var trace = new List<int>(); var o = Options( true ) with { WorkObserver = trace.Add }; var observed = Compile( source, o ).Match( subject.AsMemory() ); Assert.True( observed.IsSuccess ); Assert.Equal( Enumerable.Range( 1, trace.Count ), trace );
		foreach ( var observer in new Action<int>?[] { null, _ => { } } ) {
			var exact = Compile( source, o with { WorkObserver = observer, MatchWorkLimit = trace.Count } ).Match( subject.AsMemory() ); Assert.True( exact.IsSuccess ); Assert.Equal( Spans( observed.Match ), Spans( exact.Match ) );
			Assert.Equal( PcreWordDiagnosticCode.MatchWorkLimitExceeded, Compile( source, o with { WorkObserver = observer, MatchWorkLimit = trace.Count - 1 } ).Match( subject.AsMemory() ).Diagnostic?.Code );
		}
		for ( var stop = 1; stop <= trace.Count; stop++ ) {
			using var cancel = new CancellationTokenSource(); var at = stop; var pattern = Compile( source, o with { WorkObserver = step => { if ( step == at ) { cancel.Cancel(); } } } );
			Assert.Throws<OperationCanceledException>( () => pattern.Match( subject.AsMemory(), cancellationToken: cancel.Token ) );
			Assert.Equal( Spans( observed.Match ), Spans( pattern.Match( subject.AsMemory() ).Match ) );
		}
	}

	[Fact]
	public void WordNamesKeepSourceBudgetsStrictValidationAndIndependentGates() {
		foreach ( var size in new[] { 256, 1000, 3000 } ) {
			var source = String.Concat( "(*MARK:", new string( 'Ā', size ), ")a" );
			var actual = Compile( source, Options( true ) ).Match( "a".AsMemory() ); Assert.NotNull( actual.Match ); Assert.Equal( new string( 'Ā', size ), actual.Match.MarkName );
			var native = PcreNative16Oracle.ExecuteSequence( Words( source ), Words( "a" ), false, 0, altVerbNames: true ); Assert.Equal( Hex( actual.Match.MarkName ), native.Mark );
		}
		var o = Options( true ) with { Utf16 = true, FirstLine = true };
		foreach ( var source in new[] { "(*MARK:\ud800)a", "(*MARK:N)a(?#\udfff)", "(*MARK:N)a(?:\ud800){0}", "(*MARK:N)a#\udfff" } ) {
			Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidUtf16Pattern, source.IndexOfAny( ['\ud800', '\udfff'] ) ), PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), o with { Extended = true } ).Diagnostic );
		}
		var pattern = Compile( @"(*MARK:\x41)a", o );
		Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidUtf16Subject, 2 ), pattern.Match( "x\n\udfff".AsMemory() ).Diagnostic ); Assert.Equal( "1:1", Spans( pattern.Match( "\ud800a".AsMemory(), 1 ).Match ) );
		Assert.Equal( "1:1", Spans( pattern.Match( "\ud800xa\udfff".AsMemory( 1, 2 ) ).Match ) );
		foreach ( var start in new[] { -1, 1, 3 } ) { Assert.Equal( PcreWordDiagnosticCode.InvalidStartOffset, pattern.Match( "😀".AsMemory(), start ).Diagnostic?.Code ); }
		Assert.Equal( PcreWordDiagnosticCode.PatternLengthLimitExceeded, PcreWordSequenceCompiler.CompileSequence( String.Concat( "(*MARK:", new string( 'a', 4090 ), ")a" ).AsMemory(), o ).Diagnostic?.Code );
		Assert.Equal( PcreWordDiagnosticCode.UnsupportedSyntax, PcreWordSequenceCompiler.CompileSequence( "(*MARK:N)(a){65}".AsMemory(), o ).Diagnostic?.Code );
		foreach ( var source in new[] { @"(*UTF16)\C", "(*TURKISH_CASING)a", "(*LIMIT_MATCH=10000)a", "(*COMMIT:N)(?=a).", @"\A(?(DEFINE)(?<x>(a)(*ACCEPT:N)b))(?&x(2))\2" } ) { Assert.Equal( PcreWordDiagnosticCode.UnsupportedSyntax, PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), o ).Diagnostic?.Code ); }
	}

	[Fact]
	public async Task WordLabelsOwnSourceMetadataAndReadAuthoritativeSubjectsDuringReuse() {
		const string source = @"(*UTF16)(*MARK:\x{100}\x{1F600})(?<x>a)"; var input = String.Concat( "\ud800", source, "\udfff" ).ToCharArray();
		var compiled = PcreWordSequenceCompiler.CompileSequence( input.AsMemory( 1, source.Length ), Options( true ) with { FirstLine = true } ); Assert.True( compiled.IsSuccess ); Array.Fill( input, 'z' ); var pattern = compiled.Pattern!;
		var subject = "\ud800x\na\udfff".ToCharArray(); var saved = pattern.Match( subject.AsMemory( 1, 3 ), 2 ).Match; Assert.NotNull( saved ); Array.Fill( subject, 'z' );
		var results = await Task.WhenAll( Enumerable.Range( 0, 32 ).Select( n => Task.Run( () => pattern.Match( "x\na".AsMemory(), n % 2 == 0 ? 0 : 2 ) ) ) );
		for ( var n = 0; n < results.Length; n++ ) { Assert.True( results[n].IsSuccess ); Assert.Equal( n % 2 == 0 ? "" : "2:1,2:1", Spans( results[n].Match ) ); }
		Assert.Equal( "2:1,2:1", Spans( saved ) ); Assert.Equal( "Ā😀", saved.MarkName ); Assert.Equal( new[] { "x" }, saved.CaptureInfo.Names );
		var viewed = "_xZa_".ToCharArray(); var observed = Compile( @"(*MARK:\x41)a", Options( true ) with { FirstLine = true, WorkObserver = step => { if ( step == 1 ) { viewed[2] = '\n'; } } } ).Match( viewed.AsMemory( 1, 3 ) ); Assert.True( observed.IsSuccess ); Assert.Null( observed.Match );
	}

	[Fact]
	public void WordAndByteLabelsUseIndependentCoordinatesAndSharedVisibleIdentity() {
		const string source = @"(*MARK:\x{100}\x{1F600})(?<x>é)😀\K字"; const string subject = "é😀字"; var bytes = Encoding.UTF8.GetBytes( subject );
		var b = PcreByteCompiler.Compile( Encoding.UTF8.GetBytes( source ), new() { Utf8 = true, AltVerbNames = true } ); Assert.True( b.IsSuccess );
		var bm = b.Pattern!.Match( bytes ); var wm = Compile( source, Options( true ) with { Utf16 = true } ).Match( subject.AsMemory() ); Assert.True( bm.IsSuccess ); Assert.True( wm.IsSuccess ); Assert.NotNull( bm.Match ); Assert.NotNull( wm.Match );
		var spans = String.Join( ",", bm.Match.Captures.Select( c => c is { } v ? FormattableString.Invariant( $"{v.ByteIndex}:{v.ByteLength}" ) : "-" ) );
		var map = new PcreDualWidthCoordinates( bytes, subject ); Assert.Equal( map.ByteCaptures( spans ), map.WordCaptures( Spans( wm.Match ) ) ); Assert.Equal( "Ā😀", wm.Match.MarkName );
	}
	private static PcreWordOptions Options( bool alternate, int escapes = 0 ) => new() { AltVerbNames = alternate, AltBsux = ( escapes & 1 ) != 0, ExtraAltBsux = ( escapes & 2 ) != 0 };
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
	private static void CompareNative( string source, string subject, PcreWordOptions options, bool literal = false ) {
		foreach ( var defaults in new[] { 0, 1, 2, 4, 8, 16, 32, 63 } ) {
			var configured = options with { Policy = PcreMatchPolicyConsumer.Policy( defaults ) };
			var compiled = literal ? PcreWordLiteralCompiler.CompileLiteral( source.AsMemory(), configured ) : PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), configured );
			Assert.True( compiled.IsSuccess, String.Concat( source, ": ", compiled.Diagnostic ) ); var pattern = compiled.Pattern!;
			var native = literal ? PcreNative16Oracle.ExecuteLiteralStartPolicies( Words( source ), Words( subject ), options.Utf16, defaults, options.FirstLine, options.Caseless, options.NoAutoPossess, options.NoStartOptimize, options.NoDotStarAnchor, options.AltBsux, options.ExtraAltBsux, options.AltVerbNames )
				: PcreNative16Oracle.ExecuteSequenceStartPolicies( Words( source ), Words( subject ), options.Utf16, defaults, options.Ucp,
					options.AllowLookaroundBackslashK, options.DotAll, options.Multiline, options.NoAutoCapture, options.Ungreedy, options.Extended, options.ExtendedMore,
					options.AltExtendedClass, options.DuplicateNames, options.MatchUnsetBackreference, options.DollarEndOnly, options.AltCircumflex, options.FirstLine, options.Caseless, options.NoAutoPossess, options.NoStartOptimize, options.NoDotStarAnchor, options.AltBsux, options.ExtraAltBsux, options.AltVerbNames );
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
	private static ushort[] Words( string value ) => value.Select( c => (ushort)c ).ToArray();
	private static string Hex( string value ) => String.Concat( value.Select( c => FormattableString.Invariant( $"{(int)c:X4}" ) ) );
	private static string Spans( PcreWordMatch? match ) => match is null ? "" : String.Join( ",", match.Captures.Select( c => c is { } value
		? FormattableString.Invariant( $"{value.CodeUnitIndex}:{value.CodeUnitLength}" ) : "-" ) );
}
