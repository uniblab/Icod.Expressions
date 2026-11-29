using System.Globalization;
using System.Text;
using Icod.Expressions.PackageSmoke;
using Icod.Expressions.Pcre;
using Xunit;

namespace Icod.Expressions.Tests.Pcre;

public sealed class PcreWordCallerFirstLineTests {
	[Theory]
	[InlineData( "b", "a\nb", 0, false )]
	[InlineData( "b", "a\nb", 0, true )]
	[InlineData( "a\\n(*SKIP)b|c", "a\nc", 0, false )]
	[InlineData( "b", "a\nb", 2, false )]
	[InlineData( "(?s)a.*b", "a\nb", 0, false )]
	[InlineData( "(*NO_JIT)a\\n(*SKIP)b|c", "a\nc", 0, false )]
	public void CallerFirstLineUsesNativeSearchWindows( string source, string subject, int start, bool literal ) {
		var options = Options( true );
		var native = literal ? PcreNative16Oracle.ExecuteLiteral( Words( source ), Words( subject ), false, (uint)start, firstLine: true )
			: PcreNative16Oracle.ExecuteSequence( Words( source ), Words( subject ), false, (uint)start, firstLine: true );
		var compiled = literal ? PcreWordLiteralCompiler.CompileLiteral( source.AsMemory(), options ) : PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), options );
		Assert.True( compiled.IsSuccess ); Assert.Equal( native.Captures, Spans( compiled.Pattern!.Match( subject.AsMemory(), start ).Match ) );
	}

	public static IEnumerable<object[]> BoundaryCases() {
		foreach ( var (prefix, newline) in Newlines ) {
			foreach ( var utf in new[] { false, true } ) {
				foreach ( var firstLine in new[] { false, true } ) {
					foreach ( var study in Prefixes ) {
						foreach ( var source in new[] { @"(?<x>b)", @"(?s:(?<x>.+b))", @"(?<x>\R)", @"(?m)(?<x>^b|$)", @"(?<x>b?)", @"(?<x>.)b" } ) {
							yield return new object[] { String.Concat( prefix, study, source ), String.Concat( utf ? "a" : "\ud800_\udfff", newline, "b😀b", newline, "b" ), utf, firstLine, study == "(*NO_JIT)" };
						}
					}
				}
			}
		}
	}

	[Theory]
	[MemberData( nameof( BoundaryCases ) )]
	public void FirstLineUsesEveryNativeNewlineAtEveryOriginalStart( string source, string subject, bool utf, bool firstLine, bool noJit ) =>
		CompareNative( source, subject, Options( firstLine ) with { Utf16 = utf }, noJit: noJit );

	public static IEnumerable<object[]> ConstructCases() {
		var bodies = new (string Source, string Subject)[] {
			("(?m)^b", "a\nb"), ("(?-m)^b", "a\nb"), ("(?m)(?^)(?<x>b)", "a\nb"),
			(@"(?<x>a\Rb)", "a\nb"), (@"(?s)(?<x>.*b)", "a\nb"), (@"(?s)(?<x>.*?b)", "a\nb"),
			(@"(*NO_DOTSTAR_ANCHOR)(?s)(?<x>.*b)", "a\nb"), (@"(?<x>a*)b", "a\nb"), (@"(?<x>a*?)b", "a\nb"),
			("(?i)(?<x>B)", "a\nb"), ("(?J)(?<x>b)|(?<x>c)", "a\nbc"), (@"(?<x>b)?\k<x>", "a\nbb"),
			(@"(?=(?<x>b))b", "a\nb"), (@"(?!(?<x>a))(?<y>b)", "a\nb"), (@"(?*(?<x>b+))b", "a\nbb"),
			(@"(?<=a\R)(?<x>b)", "a\nb"), (@"(?(?=a)(?<x>a)|(?<y>b))", "a\nb"),
			(@"(?(DEFINE)(?<p>b))(?&p)", "a\nb"), (@"(?<p>a(?&p)?b)", "aa\nbb"),
			(@"(?<x>a)\Rb\Kc", "a\nbc"), (@"(*NO_AUTO_POSSESS)(?=(?<x>.\K))(?<y>.)?", "😀\n"),
			(@"a(*PRUNE)b|(?<x>b)", "a\nb"), (@"a(*COMMIT)b|(?<x>b)", "a\nb"), (@"a(*THEN)b|(?<x>b)", "a\nb"),
			(@"(?<x>a)(*ACCEPT:N)|b", "a\nb"), (@"(?<x>\X)b", "a\n😀b"), (@"(?<x>\p{L}+)b", "a\néb")
		};
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var firstLine in new[] { false, true } ) {
				foreach ( var prefix in Prefixes ) {
					foreach ( var item in bodies ) { yield return new object[] { String.Concat( prefix, item.Source ), item.Subject, utf, firstLine, prefix == "(*NO_JIT)" }; }
				}
			}
		}
	}

	[Theory]
	[MemberData( nameof( ConstructCases ) )]
	public void FirstLinePreservesScopesCapturesCallsAndReportedResets( string source, string subject, bool utf, bool firstLine, bool noJit ) =>
		CompareNative( source, subject, Options( firstLine ) with { Utf16 = utf, MatchUnsetBackreference = true, AllowLookaroundBackslashK = true }, noJit: noJit );

	public static IEnumerable<object[]> SkipCases() {
		var bodies = new (string Source, string Subject)[] {
			(@"a\R(*SKIP)b|c", "a\nc"), (@"(*MARK:N)a\R(*SKIP)b|c", "a\nc"),
			(@"a\R(*SKIP)(*FAIL)|c", "a\nc"), (@"(*MARK:N)a\R(*SKIP:N)b|c", "a\nc"),
			(@"a\R(*SKIP)b|.", "a\nc"), (@"a\R(*SKIP)b|[\s\S]", "a\nc"),
			(@"a\R(*SKIP)b|\p{L}", "a\nc"), (@"a\R(*SKIP)b|[^x]", "a\nc"),
			(@"a\R(*SKIP)b|[bc]", "a\nc"), (@"a\R(*SKIP)b|c?", "a\nc"),
			(@"a\R(*SKIP)b|c*", "a\nc"), (@"a\R(*SKIP)b|c+", "a\nc"),
			(@"a\R(*SKIP)b|(?<x>c)", "a\nc"), (@"a\R(*SKIP)b|(?i:c)", "a\nC"),
			(@"a\R(*SKIP)b|(?=c)c", "a\nc"), (@"a\R(*SKIP)b|(?<x>\p{L})", "a\nc"),
			(@"a\R(*SKIP)b|(?(DEFINE)(?<p>c))(?&p)", "a\nc"),
			(@"(?<x>a\R)(*SKIP)b|(?<y>c)", "a\nc"), (@"a(?<x>\R)(*SKIP)b|c", "a\nc"),
			(@"(*MARK:N)a\R(*SKIP:N)(*FAIL)|(?<x>c)", "a\nc"),
			(@"a\R(*SKIP:missing)b|c", "a\nc"), (@"(*MARK:N)a\R(*SKIP:N)b|(*MARK:N)c", "a\nc"),
			(@"(?=a\R)a\R(*SKIP)b|c", "a\nc"), (@"(?s:a.)\K(*SKIP)b|c", "a\nc"),
			(@"(?:a\R(*SKIP)b)|c", "a\nc"), (@"(?>(?:a\R(*SKIP)b))|c", "a\nc"),
			(@"(?(?=a)a\R(*SKIP)b|c)", "a\nc"), (@"\R(*SKIP)b|c", "\nc"),
			(@"(?s:.)(*SKIP)b|c", "a\nc"), (@"a\R(*SKIP)b|(?:)", "a\nc"),
			(@"a\R(*SKIP)b|😀", "a\n😀"), (@"(*MARK:N)a\R(*SKIP:N)b|😀", "a\n😀"),
			 (@"a\R(*SKIP)b|c", "a\nxc"), (@"(*MARK:N)a\R(*SKIP)b|c", "a\nxc"),
			(@"a\R(*SKIP)b|c", "a\nx\nc"), (@"(*MARK:N)a\R(*SKIP:N)b|c", "a\nxc"),
			(@"(*CRLF)a\R(*SKIP)b|c", "a\r\nxc"), (@"(*ANYCRLF)(*MARK:N)a\R(*SKIP:N)b|c", "a\r\nc")
		};
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var firstLine in new[] { false, true } ) {
				foreach ( var prefix in Prefixes ) {
					foreach ( var item in bodies ) { yield return new object[] { String.Concat( prefix, item.Source ), item.Subject, utf, firstLine, prefix == "(*NO_JIT)" }; }
				}
			}
		}
	}

	[Theory]
	[MemberData( nameof( SkipCases ) )]
	public void FirstLinePreservesNativeForwardAndNamedSkipWindows( string source, string subject, bool utf, bool firstLine, bool noJit ) =>
		CompareNative( source, subject, Options( firstLine ) with { Utf16 = utf }, noJit: noJit );

	public static IEnumerable<object[]> LiteralCases() {
		foreach ( var (source, subject) in new[] { ("b", "a\nb"), ("\n", "a\nb"), ("\r", "a\r\nb"), ("", "a\nb"),
			("", ""), ("b", ""), ("b", "B\nb"), ("é", "É\né"), ("😀", "a\n😀"), ("b", "a\r\nb"),
			("\0", "a\0\nb"), ("$", "a\n$"), ("(*UTF16)", "a\n(*UTF16)"), ("a\nb", "a\nb"), ("b", "a\u2028b"), ("b", "b\n") } ) {
			foreach ( var utf in new[] { false, true } ) {
				foreach ( var firstLine in new[] { false, true } ) {
					foreach ( var caseless in new[] { false, true } ) { yield return new object[] { source, subject, utf, firstLine, caseless }; }
				}
			}
		}
	}

	[Theory]
	[MemberData( nameof( LiteralCases ) )]
	public void LiteralFirstLineRemainsAcceptedAndHonorsNativePolicies( string source, string subject, bool utf, bool firstLine, bool caseless ) =>
		CompareNative( source, subject, Options( firstLine ) with { Utf16 = utf, Caseless = caseless }, literal: true );

	public static IEnumerable<object[]> TailCases() {
		var bodies = new (string Source, string Subject)[] {
			("b", ""), ("", ""), ("", "\n"), ("b", "\nb"), ("b", "a\n\nb"),
			("(*CRLF)\\n", "a\r\nb"), ("(*ANYCRLF)\\n", "a\r\nb"), ("(*ANY)\\n", "a\r\nb"),
			("(*ANYCRLF)b", "a\r\nb"), ("(*CRLF)\\r", "a\r\nb"),
			("(*NUL)b", "a\0b"), ("(*ANY)b", "a\u2028b"),
			("(*UTF16)(?<x>😀)", "a\n😀"), ("(*UTF16)(?s)(?<x>a.😀)", "a\n😀"),
			(@"(*UTF16)(?<=(?<x>😀)\n)b", "😀\nb"), (@"(*UTF16)(?<x>字+)b", "字\n字b")
		};
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var firstLine in new[] { false, true } ) {
				foreach ( var prefix in Prefixes ) {
					foreach ( var item in bodies ) { yield return new object[] { String.Concat( prefix, item.Source ), item.Subject, utf, firstLine,
						utf || item.Source.Contains( "(*UTF16)", StringComparison.Ordinal ), prefix == "(*NO_JIT)" }; }
				}
			}
		}
	}

	[Theory]
	[MemberData( nameof( TailCases ) )]
	public void FirstLineRetainsEmptyCrLfAndEffectiveUtfWindows( string source, string subject, bool utf, bool firstLine, bool strict, bool noJit ) =>
		CompareNative( source, subject, Options( firstLine ) with { Utf16 = utf }, strict, noJit );

	public static IEnumerable<object[]> CompositionCases() {
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var firstLine in new[] { false, true } ) {
				foreach ( var earlier in new[] { 0, 1, 2, 4, 8, 16, 32, 64, 128, 256, 512, 1023 } ) {
					foreach ( var noJit in new[] { false, true } ) { yield return new object[] { utf, firstLine, earlier, noJit }; }
				}
			}
		}
	}

	[Theory]
	[MemberData( nameof( CompositionCases ) )]
	public void FirstLineComposesWithTheTenQualifiedCallerFlags( bool utf, bool firstLine, int earlier, bool noJit ) =>
		CompareNative( String.Concat( noJit ? "(*NO_JIT)" : "", @"(?J)(?<x> ^ [ a \t]* $ ) | ( . + ? ) | (?<x> b )? \k<x>" ), "a\nbb\n😀",
			Earlier( Options( firstLine ), earlier ) with { Utf16 = utf }, noJit: noJit );

	[Fact]
	public void NativeFirstLineAllowsLiteralEntryAndSpanningMatches() {
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var (prefix, newline) in Newlines ) {
				var subject = String.Concat( "a", newline, "b" );
				foreach ( var study in Prefixes ) {
					var limited = PcreNative16Oracle.ExecuteSequence( Words( String.Concat( study, prefix, "b" ) ), Words( subject ), utf, 0, firstLine: true );
					Assert.Equal( "N", limited.Kind ); Assert.True( ( limited.Options & 0x100 ) != 0 );
					var later = PcreNative16Oracle.ExecuteSequence( Words( String.Concat( study, prefix, "b" ) ), Words( subject ), utf, (uint)( 1 + newline.Length ), firstLine: true );
					Assert.Equal( String.Concat( 1 + newline.Length, ":1" ), later.Captures );
					var spanning = PcreNative16Oracle.ExecuteSequence( Words( String.Concat( study, prefix, "a.*b" ) ), Words( subject ), utf, 0, dotAll: true, firstLine: true );
					Assert.Equal( String.Concat( "0:", subject.Length ), spanning.Captures );
				}
			}
			var literal = PcreNative16Oracle.ExecuteLiteral( Words( "b" ), Words( "a\nb" ), utf, 0, firstLine: true );
			Assert.Equal( "N", literal.Kind ); Assert.True( ( literal.Options & 0x100 ) != 0 );
			Assert.Equal( "0:1", PcreNative16Oracle.ExecuteLiteral( Words( "b" ), Words( "B\nb" ), utf, 0, firstLine: true, caseless: true ).Captures );
			foreach ( var prefix in Prefixes ) {
				var skipped = PcreNative16Oracle.ExecuteSequence( Words( String.Concat( prefix, "a\\n(*SKIP)b|c" ) ), Words( "a\nc" ), utf, 0, firstLine: true );
				Assert.Equal( prefix.Length == 0 ? "N" : "M", skipped.Kind ); Assert.Equal( prefix.Length == 0 ? "" : "2:1", skipped.Captures );
			}
		}
	}

	[Fact]
	public void NativeBatchFlagsAndEarlierProtocolsRemainIndependent() {
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var firstLine in new[] { false, true } ) {
				foreach ( var caseless in new[] { false, true } ) {
					foreach ( var earlier in new[] { 0, 1023 } ) {
						foreach ( var defaults in new[] { 0, 1, 2, 63 } ) {
							const string source = "(?<x>^ [ a \t]* $)"; const string subject = " a\n"; var o = Earlier( Options( firstLine ), earlier );
							var batch = PcreNative16Oracle.ExecuteSequenceStartPolicies( Words( source ), Words( subject ), utf, defaults,
								dotAll: o.DotAll, multiline: o.Multiline, noAutoCapture: o.NoAutoCapture, ungreedy: o.Ungreedy, extended: o.Extended, extendedMore: o.ExtendedMore,
								duplicateNames: o.DuplicateNames, matchUnsetBackreference: o.MatchUnsetBackreference, dollarEndOnly: o.DollarEndOnly, altCircumflex: o.AltCircumflex, firstLine: firstLine, caseless: caseless );
							for ( var start = 0; start <= subject.Length; start++ ) {
								var row = PcreNative16Oracle.ExecuteSequencePolicies( Words( source ), Words( subject ), utf, (uint)start, defaults,
									dotAll: o.DotAll, multiline: o.Multiline, noAutoCapture: o.NoAutoCapture, ungreedy: o.Ungreedy, extended: o.Extended, extendedMore: o.ExtendedMore,
									duplicateNames: o.DuplicateNames, matchUnsetBackreference: o.MatchUnsetBackreference, dollarEndOnly: o.DollarEndOnly, altCircumflex: o.AltCircumflex, firstLine: firstLine, caseless: caseless );
								for ( var mask = 0; mask < 64; mask++ ) { EqualProtocol( row[mask], batch[start * 64 + mask] ); }
							}
							Assert.Equal( firstLine, ( batch[0].Options & 0x100 ) != 0 ); Assert.Equal( caseless, ( batch[0].Options & 8 ) != 0 );
							foreach ( var bit in new[] { 0x20u, 0x400u, 0x2000u, 0x40000u, 0x80u, 0x01000000u, 0x40u, 0x200u, 0x10u, 0x200000u } ) { Assert.Equal( earlier != 0, ( batch[0].Options & bit ) != 0 ); }
						}
					}
					foreach ( var defaults in new[] { 0, 1, 2, 63 } ) {
						const string source = "b"; const string subject = "B\nb";
						var batch = PcreNative16Oracle.ExecuteLiteralStartPolicies( Words( source ), Words( subject ), utf, defaults, firstLine, caseless );
						for ( var start = 0; start <= subject.Length; start++ ) {
							var row = PcreNative16Oracle.ExecuteLiteralPolicies( Words( source ), Words( subject ), utf, (uint)start, defaults, firstLine, caseless );
							for ( var mask = 0; mask < 64; mask++ ) { EqualProtocol( row[mask], batch[start * 64 + mask] ); }
						}
						Assert.Equal( firstLine, ( batch[0].Options & 0x100 ) != 0 ); Assert.Equal( caseless, ( batch[0].Options & 8 ) != 0 );
					}
				}
			}
		}
	}

	[Fact]
	public void FirstLineDoesNotRelaxTheTenLiteralConflicts() {
		foreach ( var firstLine in new[] { false, true } ) {
			foreach ( var flags in Enumerable.Range( 1, 1023 ) ) {
				var o = Earlier( Options( firstLine ), flags ) with { Utf16 = true };
				var native = PcreNative16Oracle.ExecuteLiteral( [0xd800], [], true, 0, dotAll: o.DotAll, multiline: o.Multiline,
					noAutoCapture: o.NoAutoCapture, ungreedy: o.Ungreedy, extended: o.Extended, extendedMore: o.ExtendedMore, duplicateNames: o.DuplicateNames,
					matchUnsetBackreference: o.MatchUnsetBackreference, dollarEndOnly: o.DollarEndOnly, altCircumflex: o.AltCircumflex, firstLine: firstLine );
				Assert.Equal( "E", native.Kind ); Assert.Equal( 192, native.ErrorCode ); Assert.Equal( 0u, native.ErrorOffset );
				Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidSyntax, 0 ), PcreWordLiteralCompiler.CompileLiteral( "\ud800".AsMemory(), o with { MaxPatternLength = 0 } ).Diagnostic );
				Assert.Equal( PcreWordDiagnosticCode.InvalidWorkLimit, PcreWordLiteralCompiler.CompileLiteral( "\ud800".AsMemory(), o with { MatchWorkLimit = 0 } ).Diagnostic?.Code );
				using var cancel = new CancellationTokenSource(); cancel.Cancel();
				Assert.Throws<OperationCanceledException>( () => PcreWordLiteralCompiler.CompileLiteral( "\ud800".AsMemory(), o, cancel.Token ) );
			}
		}
	}

	[Theory]
	[InlineData( "b", "a\nb", 0, false, false )]
	[InlineData( "b", "a\nb", 2, false, true )]
	[InlineData( "b", "a\nb", 0, true, false )]
	[InlineData( "b", "B\nb", 0, true, true )]
	[InlineData( "a\\n(*SKIP)b|c", "a\nc", 0, false, false )]
	[InlineData( "(*NO_JIT)a\\n(*SKIP)b|c", "a\nc", 0, false, true )]
	[InlineData( "(*NO_START_OPT)a\\n(*SKIP)b|c", "a\nc", 0, false, true )]
	[InlineData( "(?(?=a)a\\R(*SKIP)b|c)", "a\nc", 0, false, true )]
	[InlineData( "b", "😀\nb", 3, false, true )]
	public void FirstLineHasExactWorkCancellationAndReuse( string source, string subject, int start, bool literal, bool utf ) {
		var trace = new List<int>(); var o = Options( true ) with { Utf16 = utf, Caseless = true, WorkObserver = trace.Add };
		var observed = Compile( source, o, literal ).Match( subject.AsMemory(), start ); Assert.True( observed.IsSuccess ); Assert.Equal( Enumerable.Range( 1, trace.Count ), trace );
		foreach ( var observer in new Action<int>?[] { null, _ => { } } ) {
			var exact = Compile( source, o with { WorkObserver = observer, MatchWorkLimit = trace.Count }, literal ).Match( subject.AsMemory(), start );
			Assert.True( exact.IsSuccess ); Assert.Equal( Spans( observed.Match ), Spans( exact.Match ) );
			Assert.Equal( PcreWordDiagnosticCode.MatchWorkLimitExceeded, Compile( source, o with { WorkObserver = observer, MatchWorkLimit = trace.Count - 1 }, literal ).Match( subject.AsMemory(), start ).Diagnostic?.Code );
		}
		for ( var stop = 1; stop <= trace.Count; stop++ ) {
			using var cancel = new CancellationTokenSource(); var cancelAt = stop;
			var pattern = Compile( source, o with { WorkObserver = step => { if ( step == cancelAt ) { cancel.Cancel(); } } }, literal );
			Assert.Throws<OperationCanceledException>( () => pattern.Match( subject.AsMemory(), start, cancel.Token ) );
			var reused = pattern.Match( subject.AsMemory(), start ); Assert.True( reused.IsSuccess ); Assert.Equal( Spans( observed.Match ), Spans( reused.Match ) );
		}
	}

	[Fact]
	public void FirstLineReadsTheAuthoritativeSubjectDuringSearch() {
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var remove in new[] { false, true } ) {
				var buffer = ( remove ? "_a\nb_" : "_aXb_" ).ToCharArray();
				var pattern = Compile( "b", Options( true ) with { Utf16 = utf, WorkObserver = step => { if ( step == 1 ) { buffer[2] = remove ? 'x' : '\n'; } } } );
				var result = pattern.Match( buffer.AsMemory( 1, 3 ) ); Assert.True( result.IsSuccess ); Assert.Equal( remove ? "2:1" : "", Spans( result.Match ) );
			}
		}
	}

	[Fact]
	public async Task FirstLineRetainsOwnedSourceMetadataAndConcurrentReuse() {
		const string source = "(*UTF16)(*MARK:N)(?<x>b)"; var sourceBuffer = String.Concat( "\ud800", source, "\udfff" ).ToCharArray();
		var o = Options( true ) with { Caseless = true }; var compiled = PcreWordSequenceCompiler.CompileSequence( sourceBuffer.AsMemory( 1, source.Length ), o );
		Assert.True( compiled.IsSuccess ); Array.Fill( sourceBuffer, 'z' ); var pattern = compiled.Pattern!;
		var subject = "\ud800a\nB\udfff".ToCharArray(); var saved = pattern.Match( subject.AsMemory( 1, 3 ), 2 ).Match; Assert.NotNull( saved ); Array.Fill( subject, 'z' );
		var results = await Task.WhenAll( Enumerable.Range( 0, 32 ).Select( n => Task.Run( () => pattern.Match( ( n % 2 == 0 ? "a\nb" : "a\nB" ).AsMemory(), n % 3 == 0 ? 0 : 2 ) ) ) );
		for ( var n = 0; n < results.Length; n++ ) {
			Assert.True( results[n].IsSuccess ); Assert.Equal( n % 3 == 0 ? "" : "2:1,2:1", Spans( results[n].Match ) );
		}
		Assert.Equal( "2:1,2:1", Spans( saved ) ); Assert.Equal( "N", saved.MarkName ); Assert.Equal( new[] { "x" }, saved.CaptureInfo.Names ); Assert.False( o.Utf16 );
	}

	[Theory]
	[InlineData( "(?<x>é)\\R😀\\K字", "é\n😀字", false )]
	[InlineData( "(*NO_AUTO_POSSESS)(?=(?<x>.\\K))(?<y>.)?", "😀\n", true )]
	public void FirstLineUsesCandidatePositionsAndIndependentWidthCoordinates( string source, string subject, bool notEmpty ) {
		var bytes = Encoding.UTF8.GetBytes( subject ); var policy = new PcreMatchPolicy { NotEmpty = notEmpty };
		var byteResult = PcreByteCompiler.Compile( Encoding.UTF8.GetBytes( source ), new() { Utf8 = true, FirstLine = true, AllowLookaroundBackslashK = true } ); Assert.True( byteResult.IsSuccess );
		var byteMatch = byteResult.Pattern!.Match( bytes, policy ); var wordMatch = Compile( source, Options( true ) with { Utf16 = true, AllowLookaroundBackslashK = true } ).Match( subject.AsMemory(), policy );
		Assert.True( byteMatch.IsSuccess ); Assert.True( wordMatch.IsSuccess ); Assert.NotNull( byteMatch.Match ); Assert.NotNull( wordMatch.Match );
		var spans = String.Join( ",", byteMatch.Match.Captures.Select( c => c is { } value ? FormattableString.Invariant( $"{value.ByteIndex}:{value.ByteLength}" ) : "-" ) );
		var coordinates = new PcreDualWidthCoordinates( bytes, subject ); Assert.Equal( coordinates.ByteCaptures( spans ), coordinates.WordCaptures( Spans( wordMatch.Match ) ) );
	}

	[Fact]
	public void FirstLineDoesNotShortCircuitStrictSourceOrSubjectValidation() {
		var o = Options( true ) with { Utf16 = true, ExtendedMore = true };
		foreach ( var source in new[] { "b\ud800", "b(?#\udfff)", "b#\ud800", "b(?:\ud800){0}", "b(*ACCEPT)\udfff" } ) {
			var native = PcreNative16Oracle.ExecuteSequence( Words( source ), [], true, 0, extendedMore: true, firstLine: true );
			Assert.Equal( "E", native.Kind ); Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidUtf16Pattern, source.IndexOfAny( ['\ud800', '\udfff'] ) ), PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), o ).Diagnostic );
		}
		foreach ( var literal in new[] { false, true } ) {
			var pattern = Compile( "b", o, literal: false );
			if ( literal ) { pattern = Compile( "b", o with { ExtendedMore = false }, true ); }
			Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidUtf16Subject, 2 ), pattern.Match( "a\n\udfff".AsMemory() ).Diagnostic );
			Assert.Equal( "X", literal ? PcreNative16Oracle.ExecuteLiteral( Words( "b" ), [0x61, 0xa, 0xdfff], true, 0, firstLine: true ).Kind
				: PcreNative16Oracle.ExecuteSequence( Words( "b" ), [0x61, 0xa, 0xdfff], true, 0, firstLine: true ).Kind );
			Assert.Equal( "1:1", Spans( pattern.Match( "\ud800b".AsMemory(), 1 ).Match ) );
			foreach ( var start in new[] { -1, 1, 3 } ) { Assert.Equal( PcreWordDiagnosticCode.InvalidStartOffset, pattern.Match( "😀".AsMemory(), start ).Diagnostic?.Code ); }
			Assert.Equal( "1:1", Spans( pattern.Match( "\ud800ab\udfff".AsMemory( 1, 2 ) ).Match ) );
			using var cancel = new CancellationTokenSource(); cancel.Cancel(); Assert.Throws<OperationCanceledException>( () => pattern.Match( "😀".AsMemory(), -1, cancel.Token ) );
		}
	}

	[Fact]
	public void FirstLineRetainsIndependentAdmissionAndExpansionLimits() {
		var o = Options( true );
		Assert.Equal( PcreWordDiagnosticCode.PatternLengthLimitExceeded, PcreWordSequenceCompiler.CompileSequence( new string( 'a', 4097 ).AsMemory(), o ).Diagnostic?.Code );
		Assert.Equal( PcreWordDiagnosticCode.UnsupportedSyntax, PcreWordSequenceCompiler.CompileSequence( "(a){65}".AsMemory(), o ).Diagnostic?.Code );
		foreach ( var source in new[] { @"(*UTF16)\C", "(*LIMIT_MATCH=1000000)a", "(*LIMIT_DEPTH=1000)a", "(*LIMIT_HEAP=1000)a", "(*TURKISH_CASING)a", "(*COMMIT:N)(?=a).",
			@"\A(?(DEFINE)(?<x>(a)(*ACCEPT:N)b))(?&x(2))\2" } ) { Assert.Equal( PcreWordDiagnosticCode.UnsupportedSyntax, PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), o ).Diagnostic?.Code ); }
		Assert.Equal( PcreWordDiagnosticCode.UnsupportedSyntax, PcreWordSequenceCompiler.CompileSequence( ".*?(*ACCEPT)".AsMemory(), o with { Policy = new() { EndAnchored = true } } ).Diagnostic?.Code );
	}

	private static PcreCompiledWordPattern Compile( string source, PcreWordOptions options, bool literal = false ) {
		var result = literal ? PcreWordLiteralCompiler.CompileLiteral( source.AsMemory(), options ) : PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), options );
		Assert.True( result.IsSuccess, String.Concat( source, ": ", result.Diagnostic ) ); return result.Pattern!;
	}
	private static void EqualProtocol( PcreNative16Protocol expected, PcreNative16Protocol actual ) =>
		Assert.Equal( (expected.Kind, expected.ErrorCode, expected.ErrorOffset, expected.Captures, expected.Mark, expected.Names, expected.Options),
			(actual.Kind, actual.ErrorCode, actual.ErrorOffset, actual.Captures, actual.Mark, actual.Names, actual.Options) );
	private static readonly (string Prefix, string Newline)[] Newlines = [("(*LF)", "\n"), ("(*CR)", "\r"), ("(*NUL)", "\0"), ("(*CRLF)", "\r\n"), ("(*ANYCRLF)", "\r\n"), ("(*ANY)", "\u2028")];
	private static readonly string[] Prefixes = ["", "(*NO_JIT)", "(*NO_START_OPT)", "(*NO_JIT)(*NO_START_OPT)"];
	private static PcreWordOptions Options( bool firstLine ) => new() { FirstLine = firstLine };
	private static PcreWordOptions Earlier( PcreWordOptions options, int flags ) => options with {
		DotAll = ( flags & 1 ) != 0, Multiline = ( flags & 2 ) != 0, NoAutoCapture = ( flags & 4 ) != 0, Ungreedy = ( flags & 8 ) != 0,
		Extended = ( flags & 16 ) != 0, ExtendedMore = ( flags & 32 ) != 0, DuplicateNames = ( flags & 64 ) != 0, MatchUnsetBackreference = ( flags & 128 ) != 0,
		DollarEndOnly = ( flags & 256 ) != 0, AltCircumflex = ( flags & 512 ) != 0
	};
	private static void CompareNative( string source, string subject, PcreWordOptions options, bool? effectiveUtf = null, bool noJit = false, bool literal = false ) {
		foreach ( var defaults in new[] { 0, 1, 2, 4, 8, 16, 32, 63 } ) {
			var configured = options with { Policy = PcreMatchPolicyConsumer.Policy( defaults ) };
			var compiled = literal ? PcreWordLiteralCompiler.CompileLiteral( source.AsMemory(), configured ) : PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), configured );
			Assert.True( compiled.IsSuccess, String.Concat( source, ": ", compiled.Diagnostic ) ); var pattern = compiled.Pattern!;
			var native = literal ? PcreNative16Oracle.ExecuteLiteralStartPolicies( Words( source ), Words( subject ), options.Utf16, defaults, options.FirstLine, options.Caseless )
				: PcreNative16Oracle.ExecuteSequenceStartPolicies( Words( source ), Words( subject ), options.Utf16, defaults, options.Ucp,
					options.AllowLookaroundBackslashK, options.DotAll, options.Multiline, options.NoAutoCapture, options.Ungreedy, options.Extended, options.ExtendedMore,
					options.AltExtendedClass, options.DuplicateNames, options.MatchUnsetBackreference, options.DollarEndOnly, options.AltCircumflex, options.FirstLine, options.Caseless );
			Assert.Equal( NativeNames( pattern.CaptureInfo ), CanonicalNativeNames( native[0].Names ) );
			for ( var start = 0; start <= subject.Length; start++ ) {
				if ( ( effectiveUtf ?? options.Utf16 ) && start < subject.Length && Char.IsLowSurrogate( subject[start] ) ) { continue; }
				for ( var mask = 0; mask < 64; mask++ ) {
					var expected = native[start * 64 + mask]; if ( expected.Kind is not ( "M" or "N" ) ) { Assert.Fail( $"{source}: {expected}" ); }
					if ( noJit || source.Contains( "(*NO_JIT)", StringComparison.Ordinal ) && !literal ) { Assert.Equal( (nuint)0, expected.JitSize ); }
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
	private static ushort[] Words( string source ) => source.Select( c => (ushort)c ).ToArray();
	private static string Spans( PcreWordMatch? match ) => match is null ? "" : String.Join( ",", match.Captures.Select( c => c is { } value
		? FormattableString.Invariant( $"{value.CodeUnitIndex}:{value.CodeUnitLength}" ) : "-" ) );
}
