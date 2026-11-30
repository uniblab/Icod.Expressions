using System.Globalization;
using System.Text;
using Icod.Expressions.PackageSmoke;
using Icod.Expressions.Pcre;
using Xunit;

namespace Icod.Expressions.Tests.Pcre;

public sealed class PcreWordCallerDotAllMultilineTests {
	[Theory]
	[InlineData( ".", "\n", true, false )]
	[InlineData( "^a$", "x\na\n", false, true )]
	[InlineData( "^.$", "\nx\n", true, true )]
	[InlineData( "(?-s:.)", "\n", true, false )]
	public void CallerModesAgreeWithNative( string source, string subject, bool dotAll, bool multiline ) =>
		CompareNative( source, subject, false, false, dotAll, multiline );

	[Theory]
	[InlineData( 1 )]
	[InlineData( 2 )]
	[InlineData( 3 )]
	public void LiteralEntryRejectsNativeFlagConflicts( int flags ) {
		foreach ( var utf in new[] { false, true } ) {
			var native = PcreNative16Oracle.ExecuteLiteral( Words( "a" ), [], utf, 0,
				dotAll: ( flags & 1 ) != 0, multiline: ( flags & 2 ) != 0 );
			Assert.Equal( "E", native.Kind ); Assert.Equal( 192, native.ErrorCode ); Assert.Equal( 0u, native.ErrorOffset );
			Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidSyntax, 0 ),
				PcreWordLiteralCompiler.CompileLiteral( "a".AsMemory(), new() { Utf16 = utf, DotAll = ( flags & 1 ) != 0, Multiline = ( flags & 2 ) != 0 } ).Diagnostic );
		}
	}

	public static IEnumerable<object[]> BoundaryCases() {
		foreach ( var newline in new[] { "(*LF)", "(*CR)", "(*NUL)", "(*CRLF)", "(*ANYCRLF)", "(*ANY)" } ) {
			foreach ( var utf in new[] { false, true } ) {
				foreach ( var ucp in new[] { false, true } ) {
					foreach ( var flags in new[] { 0, 1, 2, 3 } ) {
						foreach ( var dispatch in new[] { "", "(*NO_JIT)" } ) {
							yield return new object[] { String.Concat( newline, dispatch, "(?<anchored>^.$)|(?<dot>.)" ),
								String.Concat( "\0a\r\n\n\u0085\u2028\u2029😀z", utf ? "" : "\ud800_\udfff" ), utf, ucp, ( flags & 1 ) != 0, ( flags & 2 ) != 0, dispatch.Length > 0 };
						}
					}
				}
			}
		}
	}

	[Theory]
	[MemberData( nameof( BoundaryCases ) )]
	public void CallerFlagsPreserveNativeNewlineAndOriginalWidthBoundaries( string source, string subject, bool utf, bool ucp,
		bool dotAll, bool multiline, bool noJit ) => CompareNative( source, subject, utf, ucp, dotAll, multiline, noJit: noJit );

	public static IEnumerable<object[]> FlowCases() {
		var bodies = new (string Source, string Subject)[] {
			("(?-s:.)(.)", "a\n"), ("(?s:.)(.)", "\n\na"), ("(?-m:^a$)|(?m:^a$)", "x\na\n"), ("(?^)(^.$)", "x\na\n"),
			(@"(?=(.))(.)\1", "\n\n"), ("(?<=(.))(^.$)", "a\nx\n"), (@"(*NO_AUTO_POSSESS)(?=(.\K)).?", "😀\n"),
			(@"(?(DEFINE)(?<n>^.$))(?&n)", "x\na\n"), ("(?:^.$)?(?<x>.)", "x\nz"), ("(?>(^.$))|(?<x>.)", "x\ny"),
			("(*MARK:N)(^.$)(*COMMIT)", "x\nz"), ("(*UTF16)(^.$)|(?<x>.)", "😀\nx"),
			("(*NO_DOTSTAR_ANCHOR)(.*?)(*ACCEPT:N)", "\na"), (@"(.)\K(?<x>^.$)", "a\nb\n")
		};
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var flags in new[] { 0, 1, 2, 3 } ) {
				foreach ( var prefix in new[] { "", "(*NO_JIT)", "(*NO_START_OPT)", "(*NO_DOTSTAR_ANCHOR)" } ) {
					foreach ( var body in bodies ) {
						yield return new object[] { String.Concat( prefix, body.Source ), body.Subject, utf, ( flags & 1 ) != 0, ( flags & 2 ) != 0,
							utf || body.Source.Contains( "(*UTF16)", StringComparison.Ordinal ), prefix.Contains( "(*NO_JIT)", StringComparison.Ordinal ) };
					}
				}
			}
		}
	}

	[Theory]
	[MemberData( nameof( FlowCases ) )]
	public void CallerInitializationAndSourceOverridesRetainNativeControlFlow( string source, string subject, bool utf,
		bool dotAll, bool multiline, bool strict, bool noJit ) =>
		CompareNative( source, subject, utf, false, dotAll, multiline, strict, noJit, allowLookaroundBackslashK: true );

	[Theory]
	[InlineData( 1 )]
	[InlineData( 2 )]
	[InlineData( 3 )]
	public void RegexValidationAndResourcePriorityRetainOriginalSourceOffsets( int flags ) {
		var options = new PcreWordOptions { DotAll = ( flags & 1 ) != 0, Multiline = ( flags & 2 ) != 0 };
		const string header = "(*UTF16)(.)";
		foreach ( var suffix in new[] { "\ud800(", "(?#\udfff)", "\\Q\ud800\\E", "(?:\ud800){0}", "(?(DEFINE)(?<x>\udfff))", "(*ACCEPT)\ud800" } ) {
			var source = String.Concat( header, suffix ); var offset = source.IndexOfAny( ['\ud800', '\udfff'] );
			var native = PcreNative16Oracle.ExecuteSequence( Words( source ), [], false, 0, dotAll: options.DotAll, multiline: options.Multiline );
			Assert.Equal( "E", native.Kind ); Assert.Equal( (uint)offset, native.ErrorOffset );
			Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidUtf16Pattern, offset ),
				PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), options ).Diagnostic );
		}
		var invalid = String.Concat( header, "\ud800" ).AsMemory();
		Assert.Equal( PcreWordDiagnosticCode.InvalidWorkLimit,
			PcreWordSequenceCompiler.CompileSequence( invalid, options with { MatchWorkLimit = 0, MaxPatternLength = 0 } ).Diagnostic?.Code );
		Assert.Equal( PcreWordDiagnosticCode.PatternLengthLimitExceeded,
			PcreWordSequenceCompiler.CompileSequence( invalid, options with { MaxPatternLength = 0 } ).Diagnostic?.Code );
		using var cancellation = new CancellationTokenSource(); cancellation.Cancel();
		Assert.Throws<OperationCanceledException>( () => PcreWordSequenceCompiler.CompileSequence( invalid, options, cancellation.Token ) );
		var syntax = PcreWordSequenceCompiler.CompileSequence( "😀(".AsMemory(), options with { Utf16 = true } );
		Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidSyntax, 2 ), syntax.Diagnostic );
	}

	[Fact]
	public void LiteralConflictPriorityDoesNotWidenOtherLiteralOptionDecisions() {
		foreach ( var flags in new[] { 1, 2, 3 } ) {
			var options = new PcreWordOptions { Utf16 = true, DotAll = ( flags & 1 ) != 0, Multiline = ( flags & 2 ) != 0 };
			var source = "\ud800".AsMemory();
			var native = PcreNative16Oracle.ExecuteLiteral( [0xd800], [], true, 0, dotAll: options.DotAll, multiline: options.Multiline );
			Assert.Equal( "E", native.Kind ); Assert.Equal( 192, native.ErrorCode ); Assert.Equal( 0u, native.ErrorOffset );
			Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidSyntax, 0 ),
				PcreWordLiteralCompiler.CompileLiteral( source, options with { MaxPatternLength = 0 } ).Diagnostic );
			Assert.Equal( PcreWordDiagnosticCode.InvalidWorkLimit,
				PcreWordLiteralCompiler.CompileLiteral( source, options with { MatchWorkLimit = 0 } ).Diagnostic?.Code );
			using var cancellation = new CancellationTokenSource(); cancellation.Cancel();
			Assert.Throws<OperationCanceledException>( () => PcreWordLiteralCompiler.CompileLiteral( source, options, cancellation.Token ) );
		}
		Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidSyntax, 0 ), PcreWordLiteralCompiler.CompileLiteral( "a".AsMemory(), new() { AltExtendedClass = true } ).Diagnostic );
		Assert.Equal( PcreWordDiagnosticCode.InvalidUtf16Pattern,
			PcreWordLiteralCompiler.CompileLiteral( "\ud800".AsMemory(), new() { Utf16 = true } ).Diagnostic?.Code );
	}

	[Fact]
	public void StrictSubjectWindowsAndSuppliedStartsStayNative() {
		foreach ( var (source, subject, start, invalid) in new[] {
			("(.)", "\ud800\n", 1, -1), (@"\b(.)", "\ud800a", 1, 0),
			("(?<=.)(.)", "\ud800a", 1, 0), ("(?<=.)(.)", "\ud800a\n", 2, -1)
		} ) {
			var options = new PcreWordOptions { Utf16 = true, DotAll = true, Multiline = true };
			var native = PcreNative16Oracle.ExecuteSequence( Words( source ), Words( subject ), true, (uint)start, dotAll: true, multiline: true );
			var actual = Compile( source, options ).Match( subject.AsMemory(), start );
			if ( invalid >= 0 ) {
				Assert.Equal( "X", native.Kind );
				Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidUtf16Subject, invalid ), actual.Diagnostic );
			} else { Assert.True( native.Kind is "M" or "N" ); Assert.True( actual.IsSuccess ); Assert.Equal( native.Captures, Spans( actual.Match ) ); }
		}
		var strict = Compile( "(.)", new() { Utf16 = true, DotAll = true, Multiline = true } );
		foreach ( var start in new[] { -1, 1, 3 } ) { Assert.Equal( PcreWordDiagnosticCode.InvalidStartOffset, strict.Match( "😀".AsMemory(), start ).Diagnostic?.Code ); }
		Assert.Equal( "0:2,0:2", Spans( strict.Match( "\ud800😀\udfff".AsMemory( 1, 2 ) ).Match ) );
		Assert.Equal( "1:1,1:1", Spans( Compile( "(.)", new() { DotAll = true, Multiline = true } ).Match( "😀".AsMemory(), 1 ).Match ) );
	}

	[Theory]
	[InlineData( "(.+?)a", "\nXa", 1 )]
	[InlineData( "(^a$)", "x\na\n", 2 )]
	[InlineData( "(?<=(.))(^.$)", "a\nx\n", 3 )]
	public void CallerModesHaveExactWorkCancellationAndInlineEquivalentTraces( string source, string subject, int flags ) {
		var trace = new List<int>(); var policy = new PcreMatchPolicy { NotEmpty = true };
		var options = new PcreWordOptions { DotAll = ( flags & 1 ) != 0, Multiline = ( flags & 2 ) != 0, WorkObserver = trace.Add };
		var observed = Compile( source, options ).Match( subject.AsMemory(), policy ); Assert.True( observed.IsSuccess ); Assert.NotNull( observed.Match );
		Assert.Equal( Enumerable.Range( 1, trace.Count ), trace );
		var inlineTrace = new List<int>(); var prefix = flags == 1 ? "(?s)" : flags == 2 ? "(?m)" : "(?sm)";
		var inline = Compile( String.Concat( prefix, source ), new() { WorkObserver = inlineTrace.Add } ).Match( subject.AsMemory(), policy );
		Assert.True( inline.IsSuccess ); Assert.Equal( Spans( observed.Match ), Spans( inline.Match ) ); Assert.Equal( trace, inlineTrace );
		foreach ( var observer in new Action<int>?[] { null, _ => { } } ) {
			var exact = Compile( source, options with { WorkObserver = observer, MatchWorkLimit = trace.Count } ).Match( subject.AsMemory(), policy );
			Assert.True( exact.IsSuccess ); Assert.Equal( Spans( observed.Match ), Spans( exact.Match ) );
			Assert.Equal( PcreWordDiagnosticCode.MatchWorkLimitExceeded,
				Compile( source, options with { WorkObserver = observer, MatchWorkLimit = trace.Count - 1 } ).Match( subject.AsMemory(), policy ).Diagnostic?.Code );
		}
		for ( var stop = 1; stop <= trace.Count; stop++ ) {
			using var cancellation = new CancellationTokenSource(); var cancelAt = stop;
			var compiled = Compile( source, options with { WorkObserver = step => { if ( step == cancelAt ) { cancellation.Cancel(); } } } );
			Assert.Throws<OperationCanceledException>( () => compiled.Match( subject.AsMemory(), policy, cancellationToken: cancellation.Token ) );
			var reused = compiled.Match( subject.AsMemory(), policy ); Assert.True( reused.IsSuccess ); Assert.Equal( Spans( observed.Match ), Spans( reused.Match ) );
		}
	}

	[Fact]
	public async Task CallerModesOwnSourceNamesAndSignedCapturesAcrossConcurrentReuse() {
		const string source = @"(*NO_AUTO_POSSESS)(*MARK:N)(?=(?<x>.\K)).?";
		var buffer = String.Concat( "\ud800", source, "\udfff" ).ToCharArray();
		var options = new PcreWordOptions { Utf16 = true, DotAll = true, Multiline = true, AllowLookaroundBackslashK = true, Policy = new() { NotEmpty = true } };
		var result = PcreWordSequenceCompiler.CompileSequence( buffer.AsMemory( 1, source.Length ), options ); Assert.True( result.IsSuccess ); Array.Fill( buffer, 'z' );
		var subject = "\ud800\n\udfff".ToCharArray(); var saved = result.Pattern!.Match( subject.AsMemory( 1, 1 ) ).Match;
		Assert.NotNull( saved ); Array.Fill( subject, 'z' );
		var results = await Task.WhenAll( Enumerable.Range( 0, 32 ).Select( index => Task.Run( () => result.Pattern.Match( ( index % 2 == 0 ? "\n" : "😀" ).AsMemory() ) ) ) );
		for ( var index = 0; index < results.Length; index++ ) {
			var width = index % 2 == 0 ? 1 : 2; var actual = results[index];
			Assert.True( actual.IsSuccess ); Assert.Equal( FormattableString.Invariant( $"{width}:{-width},0:{width}" ), Spans( actual.Match ) );
			Assert.Equal( "N", actual.Match?.MarkName );
		}
		Assert.Equal( "1:-1,0:1", Spans( saved ) ); Assert.Equal( new PcreWordCapture( 0, 1 ), saved.GetCapture( "x" ) ); Assert.Equal( "N", saved.MarkName );
		Assert.True( options.DotAll ); Assert.True( options.Multiline );
	}

	[Fact]
	public void CallerDotAllStillObservesTheAuthoritativeSubjectView() {
		var subject = "\nX".ToCharArray();
		var pattern = Compile( @"\A.z\z", new() { DotAll = true, Multiline = true, WorkObserver = step => { if ( step == 1 ) { subject[1] = 'z'; } } } );
		Assert.Equal( "0:2", Spans( pattern.Match( subject.AsMemory() ).Match ) );
	}

	[Theory]
	[InlineData( @"(.)\K(?<x>^.$)", "é\n😀\n", 3, false )]
	[InlineData( @"(*NO_AUTO_POSSESS)(?=(.\K)).?", "😀", 1, true )]
	public void CallerModesRetainIndependentNativeWidthCoordinates( string source, string subject, int flags, bool notEmpty ) {
		var bytes = Encoding.UTF8.GetBytes( subject ); var policy = new PcreMatchPolicy { NotEmpty = notEmpty };
		var byteResult = PcreByteCompiler.Compile( Encoding.UTF8.GetBytes( source ), new() {
			Utf8 = true, DotAll = ( flags & 1 ) != 0, Multiline = ( flags & 2 ) != 0, AllowLookaroundBackslashK = true
		} ); Assert.True( byteResult.IsSuccess );
		var byteMatch = byteResult.Pattern!.Match( bytes, policy );
		var wordMatch = Compile( source, new() { Utf16 = true, DotAll = ( flags & 1 ) != 0, Multiline = ( flags & 2 ) != 0, AllowLookaroundBackslashK = true } ).Match( subject.AsMemory(), policy );
		Assert.True( byteMatch.IsSuccess ); Assert.True( wordMatch.IsSuccess ); Assert.NotNull( byteMatch.Match ); Assert.NotNull( wordMatch.Match );
		var spans = String.Join( ",", byteMatch.Match.Captures.Select( c => c is { } value ? FormattableString.Invariant( $"{value.ByteIndex}:{value.ByteLength}" ) : "-" ) );
		var coordinates = new PcreDualWidthCoordinates( bytes, subject );
		Assert.Equal( coordinates.ByteCaptures( spans ), coordinates.WordCaptures( Spans( wordMatch.Match ) ) );
	}

	[Fact]
	public void CallerDotAllCannotBypassTheRetainedOrdinaryDotAcceptHostGate() {
		foreach ( var multiline in new[] { false, true } ) {
			var options = new PcreWordOptions { Multiline = multiline, Policy = new() { EndAnchored = true } };
			Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.UnsupportedSyntax, 0 ),
				PcreWordSequenceCompiler.CompileSequence( ".*?(*ACCEPT)".AsMemory(), options ).Diagnostic );
			Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.UnsupportedSyntax, 0 ),
				PcreWordSequenceCompiler.CompileSequence( "(?-s:.*?)(*ACCEPT)".AsMemory(), options with { DotAll = true } ).Diagnostic );
			var native = PcreNative16Oracle.ExecuteSequence( Words( ".*?(*ACCEPT)" ), Words( "ba" ), false, 0, defaults: 2, dotAll: true, multiline: multiline );
			Assert.Equal( "N", native.Kind );
			var actual = Compile( ".*?(*ACCEPT)", options with { DotAll = true } ).Match( "ba".AsMemory() );
			Assert.True( actual.IsSuccess ); Assert.Null( actual.Match );
		}
	}

	[Fact]
	public void CallerFlagsRetainSourceAndIndependentExecutionBounds() {
		var options = new PcreWordOptions { DotAll = true, Multiline = true };
		var exact = String.Concat( "(?s).", new string( 'a', 4091 ) );
		Assert.True( PcreWordSequenceCompiler.CompileSequence( exact.AsMemory(), options ).IsSuccess );
		Assert.Equal( PcreWordDiagnosticCode.PatternLengthLimitExceeded,
			PcreWordSequenceCompiler.CompileSequence( String.Concat( exact, "a" ).AsMemory(), options ).Diagnostic?.Code );
		foreach ( var source in new[] { ".{65}", @"(*UTF16)\C", "(*LIMIT_MATCH=1000000).", "(*LIMIT_DEPTH=1000).", "(*LIMIT_HEAP=1000).",
			"(*TURKISH_CASING).", "(*COMMIT:N)(?=a).", @"\A(?(DEFINE)(?<x>(a)(*ACCEPT:N)b))(?&x(2))\2" } ) {
			Assert.Equal( PcreWordDiagnosticCode.UnsupportedSyntax, PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), options ).Diagnostic?.Code );
		}
	}

	private static PcreCompiledWordPattern Compile( string source, PcreWordOptions options ) {
		var result = PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), options );
		Assert.True( result.IsSuccess, String.Concat( source, ": ", result.Diagnostic ) ); return result.Pattern!;
	}

	[Fact]
	public void NativeBatchUsesDirectCallerFlagsAndExistingStartMaskProtocol() {
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var flags in new[] { 0, 1, 2, 3 } ) {
				foreach ( var defaults in new[] { 0, 1, 2, 63 } ) {
					const string source = "(.)"; const string subject = "😀\n";
					var batch = PcreNative16Oracle.ExecuteSequenceStartPolicies( Words( source ), Words( subject ), utf, defaults,
						dotAll: ( flags & 1 ) != 0, multiline: ( flags & 2 ) != 0 );
					for ( var start = 0; start <= subject.Length; start++ ) {
						var existing = PcreNative16Oracle.ExecuteSequencePolicies( Words( source ), Words( subject ), utf, (uint)start, defaults,
							dotAll: ( flags & 1 ) != 0, multiline: ( flags & 2 ) != 0 );
						for ( var mask = 0; mask < 64; mask++ ) {
							var expected = existing[mask];
							var actual = batch[start * 64 + mask];
							Assert.Equal( (expected.Kind, expected.ErrorCode, expected.ErrorOffset, expected.Captures, expected.Mark, expected.Names, expected.Options),
								(actual.Kind, actual.ErrorCode, actual.ErrorOffset, actual.Captures, actual.Mark, actual.Names, actual.Options) );
							Assert.Equal( ( flags & 1 ) != 0, ( actual.Options & 0x20 ) != 0 );
							Assert.Equal( ( flags & 2 ) != 0, ( actual.Options & 0x400 ) != 0 );
						}
					}
				}
			}
		}
		Assert.Throws<ArgumentOutOfRangeException>( () => PcreNative16Oracle.ExecuteSequenceStartPolicies( [], new ushort[65], false ) );
		Assert.Throws<ArgumentNullException>( () => PcreNative16Oracle.ExecuteSequenceStartPolicies( [], null!, false ) );
		Assert.All( PcreNative16Oracle.ExecuteSequenceStartPolicies( Words( "(" ), [], false ), p => Assert.Equal( "E", p.Kind ) );
	}

	private static void CompareNative( string source, string subject, bool utf, bool ucp, bool dotAll, bool multiline,
		bool? effectiveUtf = null, bool noJit = false, bool allowLookaroundBackslashK = false ) {
		foreach ( var defaults in new[] { 0, 1, 2, 4, 8, 16, 32, 63 } ) {
			var result = PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), new() {
				Utf16 = utf, Ucp = ucp, DotAll = dotAll, Multiline = multiline, Policy = PcreMatchPolicyConsumer.Policy( defaults ),
				AllowLookaroundBackslashK = allowLookaroundBackslashK
			} );
			Assert.True( result.IsSuccess, String.Concat( source, ": ", result.Diagnostic ) );
			var native = PcreNative16Oracle.ExecuteSequenceStartPolicies( Words( source ), Words( subject ), utf, defaults, ucp,
				allowLookaroundBackslashK, dotAll, multiline );
			for ( var start = 0; start <= subject.Length; start++ ) {
				if ( ( effectiveUtf ?? utf ) && start < subject.Length && Char.IsLowSurrogate( subject[start] ) ) { continue; }
				for ( var mask = 0; mask < 64; mask++ ) {
					var expected = native[start * 64 + mask];
					Assert.True( expected.Kind is "M" or "N", $"{source}: {expected}" );
					if ( noJit ) { Assert.Equal( (nuint)0, expected.JitSize ); }
					var actual = result.Pattern!.Match( subject.AsMemory(), PcreMatchPolicyConsumer.Policy( mask ), start );
					Assert.True( actual.IsSuccess, actual.Diagnostic?.ToString() );
					var mark = actual.Match is null ? "" : String.Concat( actual.Match.MarkName.Select( c => FormattableString.Invariant( $"{(int)c:X4}" ) ) );
					Assert.True( expected.Captures == Spans( actual.Match ) && expected.Mark == mark && ( expected.Kind == "M" ) == ( actual.Match is not null ),
						$"{source}/{utf}/{ucp}/{dotAll}/{multiline} [{String.Join( " ", Words( subject ).Select( u => u.ToString( "X4", CultureInfo.InvariantCulture ) ) )}] {start}/{defaults}/{mask}: {expected.Kind} {expected.Captures}|{expected.Mark} vs {Spans( actual.Match )}|{mark}" );
				}
			}
		}
	}

	private static ushort[] Words( string source ) => source.Select( c => (ushort)c ).ToArray();
	private static string Spans( PcreWordMatch? match ) => match is null ? "" : String.Join( ",", match.Captures.Select( c => c is { } value
		? FormattableString.Invariant( $"{value.CodeUnitIndex}:{value.CodeUnitLength}" ) : "-" ) );
}
