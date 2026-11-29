using System.Globalization;
using System.Text;
using Icod.Expressions.PackageSmoke;
using Icod.Expressions.Pcre;
using Xunit;

namespace Icod.Expressions.Tests.Pcre;

public sealed class PcreWordCodeUnitTests {
	[Theory]
	[InlineData( @"(\C)", "😀" )]
	[InlineData( @"(\C{2})", "😀" )]
	[InlineData( @"\C", "" )]
	[InlineData( @"(\C)\n", "\r\n" )]
	public void RawCodeUnitsAgreeWithNative( string source, string subject ) => CompareNative( source, subject );

	public static IEnumerable<object[]> BoundaryCases() {
		foreach ( var newline in new[] { "(*LF)", "(*CR)", "(*NUL)", "(*CRLF)", "(*ANYCRLF)", "(*ANY)" } ) {
			foreach ( var casing in new[] { "", "(?i)", "(*CASELESS_RESTRICT)(?i)", "(?irxa)" } ) {
				foreach ( var ucp in new[] { false, true } ) {
					foreach ( var dispatch in new[] { "", "(*NO_JIT)" } ) {
						yield return new object[] { String.Concat( newline, dispatch, casing, @"(\C)" ),
							"\0\r\nAé\u0085\ud7ff\ud800\udfff😀\ue000\uffff", ucp, dispatch.Length > 0 };
					}
				}
			}
		}
	}

	[Theory]
	[MemberData( nameof( BoundaryCases ) )]
	public void NewlineCasingAndRawSurrogateBoundariesAgreeWithNative( string source, string subject, bool ucp, bool noJit ) =>
		CompareNative( source, subject, ucp, requireNoJit: noJit );

	public static IEnumerable<object[]> FlowCases() {
		var bodies = new (string Source, string Subject)[] {
			(@"(\C*)", "😀a"), (@"(\C+?)a", "😀a"), (@"(\C{0,2}?)a", "😀a"), (@"(\C*+)a", "ba"),
			(@"(\C{0})a", "a"), (@"(\C)\1", "\ud800\ud800"), (@"(?<x>\C)\k<x>", "\udfff\udfff"),
			(@"(?<=(\C))(\C)", "😀@"), (@"(?<=\C{1,2})(\C)", "😀@"), (@"(?<!\C)(\C)", "😀"),
			(@"(?=(\C))\C", "😀"), (@"(?*(\C+))\1X", "aaX"), (@"(?!a)(\C)", "a\ud800"),
			(@"(?=(\C\K))\C?", "😀"), (@"(?(DEFINE)(?<x>\C))(?&x)(\C)", "😀"),
			(@"\A(?<x>\C(?&x)?z)\z", "abzz"), (@"(\C)?(?(1)a|b)", "ba"), (@"(?>(\C+))a", "ba"),
			(@"\C*?(*ACCEPT)", "ba"), (@"(\C*?)(*ACCEPT:N)", "ba"), (@"\C*?(*PRUNE)(*ACCEPT)", "ba"),
			(@"(*CRLF)(\C)A", "\r\nA"), (@"(*ANYCRLF)(?:(\C)A)", "\r\nA"), (@"(*CRLF)\C\n", "\r\n"),
			(@"(*ANY)(\C)$", "\r\n"), (@"(*BSR_ANYCRLF)(\C)\R", "a\r\n"),
			(@"a\C?(*SKIP:missing)X|(?<x>\C)", "a@"), (@"(*MARK:N)\C\K", "@"), (@"(*COMMIT)(\C)", "a@"),
			(@"\A(?|(\C)X|(\C))\1\z", "\ud800\ud800"), (@"(?<=(\C{2}))X", "😀X"), (@"\G(\C)", "😀")
		};
		foreach ( var ucp in new[] { false, true } ) {
			foreach ( var prefix in new[] { "", "(*NO_JIT)", "(*NO_START_OPT)", "(*NO_DOTSTAR_ANCHOR)", "(*NO_AUTO_POSSESS)" } ) {
				foreach ( var body in bodies ) { yield return new object[] { String.Concat( prefix, body.Source ), body.Subject, ucp,
					prefix.Contains( "(*NO_JIT)", StringComparison.Ordinal ) }; }
			}
		}
	}

	[Theory]
	[MemberData( nameof( FlowCases ) )]
	public void CodeUnitsInControlFlowAgreeWithNative( string source, string subject, bool ucp, bool noJit ) =>
		CompareNative( source, subject, ucp, requireNoJit: noJit, allowLookaroundBackslashK: true );

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public void EveryRawWordValueConsumesExactlyOneOriginalUnit( bool ucp ) {
		const string source = @"\G(\C)";
		var compiled = Compile( source, new() { Ucp = ucp, Policy = new() { Anchored = true } } );
		for ( var first = 0; first <= 0xffff; first += 4096 ) {
			var subject = Enumerable.Range( first, 4096 ).Select( unit => (char)unit ).ToArray();
			var native = PcreNative16Oracle.ExecuteSequenceStarts( Words( source ), subject.Select( unit => (ushort)unit ).ToArray(), false, defaults: 1, ucp: ucp );
			Assert.True( native[0].JitSize > 0 );
			for ( var start = 0; start <= subject.Length; start++ ) {
				var expected = native[start]; var actual = compiled.Match( subject.AsMemory(), start );
				Assert.True( actual.IsSuccess ); Assert.Equal( start < subject.Length ? "M" : "N", expected.Kind );
				Assert.Equal( expected.Captures, Spans( actual.Match ) );
				if ( start < subject.Length ) { Assert.Equal( new PcreWordCapture( start, 1 ), actual.Match?.Captures[1] ); }
			}
		}
	}

	[Theory]
	[InlineData( @"\C", 0 )]
	[InlineData( @"(*UTF)\C", 6 )]
	[InlineData( @"(*UTF16)\C", 8 )]
	[InlineData( @"(*UCP)(*UTF16)\C", 14 )]
	[InlineData( @"(?=\C)", 3 )]
	[InlineData( @"(?<=\C)X", 0 )]
	[InlineData( @"x(?<!\C)X", 1 )]
	public void UtfCodeUnitExecutionKeepsItsSeparateDiagnostic( string source, int offset ) {
		foreach ( var ucp in new[] { false, true } ) {
			var actual = PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), new() { Utf16 = true, Ucp = ucp } );
			Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.UnsupportedSyntax, offset ), actual.Diagnostic );
		}
		if ( source.StartsWith( "(*", StringComparison.Ordinal ) ) {
			Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.UnsupportedSyntax, offset ),
				PcreWordSequenceCompiler.CompileSequence( source.AsMemory() ).Diagnostic );
		}
	}

	[Fact]
	public void NativeUtfSplitScalarWitnessIsNotAdmittedAsScalarMatching() {
		var native = PcreNative16Oracle.ExecuteSequence( Words( @"(\C)" ), Words( "😀" ), true, 0 );
		Assert.Equal( "M", native.Kind ); Assert.Equal( "0:1,0:1", native.Captures ); Assert.Equal( (nuint)0, native.JitSize );
		var split = PcreNative16Oracle.ExecuteSequence( Words( @"(\C)" ), Words( "😀" ), true, 1 );
		Assert.Equal( "X", split.Kind ); Assert.Equal( -36, split.ErrorCode );
		Assert.Equal( PcreWordDiagnosticCode.UnsupportedSyntax,
			PcreWordSequenceCompiler.CompileSequence( @"(\C)".AsMemory(), new() { Utf16 = true } ).Diagnostic?.Code );
	}

	[Theory]
	[InlineData( @"[\C]", 1 )]
	[InlineData( @"[a-\C]", 3 )]
	[InlineData( @"x[\C]", 2 )]
	[InlineData( @"(*UCP)[\C]", 7 )]
	public void BracketsRetainInvalidSyntaxAtTheEscape( string source, int offset ) {
		foreach ( var utf in new[] { false, true } ) {
			Assert.Equal( "E", PcreNative16Oracle.ExecuteSequence( Words( source ), [], utf, 0 ).Kind );
			Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidSyntax, offset ),
				PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), new() { Utf16 = utf } ).Diagnostic );
		}
	}

	[Fact]
	public void StrictWholeSourceValidationPrecedesTheCodeUnitGate() {
		const string header = @"(*UTF16)\C";
		foreach ( var suffix in new[] { "\ud800(", "(?#\udfff)", "\\Q\ud800\\E", "(?:\ud800){0}", "(?(DEFINE)(?<x>\udfff))", "(*ACCEPT)\ud800" } ) {
			var source = String.Concat( header, suffix ); var offset = source.IndexOfAny( ['\ud800', '\udfff'] );
			var native = PcreNative16Oracle.ExecuteSequence( Words( source ), [], false, 0 );
			Assert.Equal( "E", native.Kind ); Assert.Equal( offset, (int)native.ErrorOffset );
			Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidUtf16Pattern, offset ),
				PcreWordSequenceCompiler.CompileSequence( source.AsMemory() ).Diagnostic );
		}
		var invalid = String.Concat( header, "\ud800" ).AsMemory();
		Assert.Equal( PcreWordDiagnosticCode.InvalidWorkLimit,
			PcreWordSequenceCompiler.CompileSequence( invalid, new() { MatchWorkLimit = 0, MaxPatternLength = 0 } ).Diagnostic?.Code );
		Assert.Equal( PcreWordDiagnosticCode.PatternLengthLimitExceeded,
			PcreWordSequenceCompiler.CompileSequence( invalid, new() { MaxPatternLength = 0 } ).Diagnostic?.Code );
		using var cancellation = new CancellationTokenSource(); cancellation.Cancel();
		Assert.Throws<OperationCanceledException>( () => PcreWordSequenceCompiler.CompileSequence( invalid, cancellationToken: cancellation.Token ) );
	}

	[Fact]
	public void QuotingCommentsLowercaseControlAndLiteralEntryKeepTheirMeaning() {
		CompareNative( @"\A\Q\C\E\z", @"\C" ); CompareNative( @"\A\\C\z", @"\C" );
		CompareNative( "(?x)\\A(\\C) # \\C ignored\n(\\cC)(?#\\C)\\z", "\ud800\u0003" );
		var literal = PcreWordLiteralCompiler.CompileLiteral( @"\C".AsMemory() ); Assert.True( literal.IsSuccess );
		Assert.Equal( "0:2", Spans( literal.Pattern!.Match( @"\C".AsMemory() ).Match ) );
		var raw = Compile( @"(\C)", new() );
		Assert.Equal( "1:1,1:1", Spans( raw.Match( "😀".AsMemory(), 1 ).Match ) );
		foreach ( var start in new[] { -1, 3 } ) { Assert.Equal( PcreWordDiagnosticCode.InvalidStartOffset, raw.Match( "😀".AsMemory(), start ).Diagnostic?.Code ); }
		using var cancellation = new CancellationTokenSource(); cancellation.Cancel();
		Assert.Throws<OperationCanceledException>( () => raw.Match( "😀".AsMemory(), -1, cancellationToken: cancellation.Token ) );
	}

	[Theory]
	[InlineData( @"(\C+?)a", "baa" )]
	[InlineData( @"(*NO_AUTO_POSSESS)(?=(\C\K))\C?", "😀" )]
	[InlineData( @"\C*?z", "abz" )]
	public void CodeUnitRetriesHaveExactWorkCancellationAndReuse( string source, string subject ) {
		var work = 0; var trace = new List<int>(); var policy = new PcreMatchPolicy { NotEmpty = true };
		var options = new PcreWordOptions { AllowLookaroundBackslashK = true, WorkObserver = step => { work = step; trace.Add( step ); } };
		var observed = Compile( source, options ).Match( subject.AsMemory(), policy ); Assert.True( observed.IsSuccess ); Assert.NotNull( observed.Match );
		Assert.Equal( Enumerable.Range( 1, work ), trace );
		var dotTrace = new List<int>();
		var dotSource = source.Replace( @"\C", ".", StringComparison.Ordinal );
		if ( dotSource.StartsWith( "(*NO_AUTO_POSSESS)", StringComparison.Ordinal ) ) {
			dotSource = dotSource.Replace( "(*NO_AUTO_POSSESS)", "(*NO_AUTO_POSSESS)(?s)", StringComparison.Ordinal );
		} else { dotSource = String.Concat( "(?s)", dotSource ); }
		var dot = Compile( dotSource, options with { WorkObserver = dotTrace.Add } )
			.Match( subject.AsMemory(), policy );
		Assert.True( dot.IsSuccess ); Assert.Equal( Spans( observed.Match ), Spans( dot.Match ) ); Assert.Equal( trace, dotTrace );
		foreach ( var observer in new Action<int>?[] { null, _ => { } } ) {
			var exact = Compile( source, options with { WorkObserver = observer, MatchWorkLimit = work } ).Match( subject.AsMemory(), policy );
			Assert.True( exact.IsSuccess ); Assert.Equal( Spans( observed.Match ), Spans( exact.Match ) );
			Assert.Equal( PcreWordDiagnosticCode.MatchWorkLimitExceeded,
				Compile( source, options with { WorkObserver = observer, MatchWorkLimit = work - 1 } ).Match( subject.AsMemory(), policy ).Diagnostic?.Code );
		}
		for ( var stop = 1; stop <= work; stop++ ) {
			using var cancellation = new CancellationTokenSource(); var cancelAt = stop;
			var compiled = Compile( source, options with { WorkObserver = step => { if ( step == cancelAt ) { cancellation.Cancel(); } } } );
			Assert.Throws<OperationCanceledException>( () => compiled.Match( subject.AsMemory(), policy, cancellationToken: cancellation.Token ) );
			var reused = compiled.Match( subject.AsMemory(), policy ); Assert.True( reused.IsSuccess ); Assert.Equal( Spans( observed.Match ), Spans( reused.Match ) );
		}
	}

	[Fact]
	public async Task OwnedSourceNamesAndSignedRawCapturesSurviveConcurrentReuse() {
		const string source = @"(*NO_AUTO_POSSESS)(*MARK:N)(?=(?<x>\C\K))\C?";
		var buffer = String.Concat( "!", source, "!" ).ToCharArray();
		var result = PcreWordSequenceCompiler.CompileSequence( buffer.AsMemory( 1, source.Length ), new() {
			AllowLookaroundBackslashK = true, Policy = new() { NotEmpty = true }
		} );
		Assert.True( result.IsSuccess ); Array.Fill( buffer, 'z' );
		var subject = "!😀!".ToCharArray(); var saved = result.Pattern!.Match( subject.AsMemory( 1, 2 ) ).Match;
		Assert.NotNull( saved ); Array.Fill( subject, 'z' );
		var results = await Task.WhenAll( Enumerable.Range( 0, 32 ).Select( index => Task.Run( () => result.Pattern.Match( ( index % 2 == 0 ? "\ud800" : "@" ).AsMemory() ) ) ) );
		foreach ( var actual in results ) {
			Assert.True( actual.IsSuccess ); Assert.Equal( "1:-1,0:1", Spans( actual.Match ) ); Assert.Equal( "N", actual.Match?.MarkName );
		}
		Assert.Equal( "1:-1,0:1", Spans( saved ) ); Assert.Equal( new PcreWordCapture( 0, 1 ), saved.GetCapture( "x" ) ); Assert.Equal( "N", saved.MarkName );
	}

	[Fact]
	public void ObservedSubjectStillUsesOriginalMemory() {
		var subject = "aX".ToCharArray();
		var pattern = Compile( @"\A\Cz\z", new() { WorkObserver = step => { if ( step == 1 ) { subject[1] = 'z'; } } } );
		Assert.Equal( "0:2", Spans( pattern.Match( subject.AsMemory() ).Match ) );
	}

	[Theory]
	[InlineData( @"\C\K(?<x>\C)", "\0X", false )]
	[InlineData( @"(*NO_AUTO_POSSESS)(?=(\C\K))\C?", "AZ", true )]
	public void CompatibleRawInputsHaveIndependentByteAndWordCoordinates( string source, string subject, bool notEmpty ) {
		var bytes = Encoding.UTF8.GetBytes( subject ); var policy = new PcreMatchPolicy { NotEmpty = notEmpty };
		var bytePattern = PcreByteCompiler.Compile( Encoding.ASCII.GetBytes( source ), new() { AllowLookaroundBackslashK = true } );
		Assert.True( bytePattern.IsSuccess ); var byteMatch = bytePattern.Pattern!.Match( bytes, policy );
		var wordMatch = Compile( source, new() { AllowLookaroundBackslashK = true } ).Match( subject.AsMemory(), policy );
		Assert.True( byteMatch.IsSuccess ); Assert.True( wordMatch.IsSuccess ); Assert.NotNull( byteMatch.Match ); Assert.NotNull( wordMatch.Match );
		var spans = String.Join( ",", byteMatch.Match.Captures.Select( c => c is { } value ? FormattableString.Invariant( $"{value.ByteIndex}:{value.ByteLength}" ) : "-" ) );
		var coordinates = new PcreDualWidthCoordinates( bytes, subject );
		Assert.Equal( coordinates.ByteCaptures( spans ), coordinates.WordCaptures( Spans( wordMatch.Match ) ) );
	}

	[Fact]
	public void SourceExpansionAndIndependentAdmissionLimitsRemainBounded() {
		Assert.True( PcreWordSequenceCompiler.CompileSequence( String.Concat( @"\C", new string( 'a', 4094 ) ).AsMemory() ).IsSuccess );
		Assert.Equal( PcreWordDiagnosticCode.PatternLengthLimitExceeded,
			PcreWordSequenceCompiler.CompileSequence( String.Concat( @"\C", new string( 'a', 4095 ) ).AsMemory() ).Diagnostic?.Code );
		foreach ( var source in new[] { @"\C{65}", @"(*UTF)\C", @"(*LIMIT_DEPTH=1000)\C", @"(*LIMIT_HEAP=1000)\C", @"(*LIMIT_MATCH=1000000)\C",
			@"(*TURKISH_CASING)\C", @"(*COMMIT:N)(?=a)\C", @"\A(?(DEFINE)(?<x>(a)(*ACCEPT:N)b))(?&x(2))\2" } ) {
			Assert.Equal( PcreWordDiagnosticCode.UnsupportedSyntax, PcreWordSequenceCompiler.CompileSequence( source.AsMemory() ).Diagnostic?.Code );
		}
	}

	private static PcreCompiledWordPattern Compile( string source, PcreWordOptions options ) {
		var result = PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), options );
		Assert.True( result.IsSuccess, String.Concat( source, ": ", result.Diagnostic ) ); return result.Pattern!;
	}

	private static void CompareNative( string source, string subject, bool ucp = false, bool requireNoJit = false, bool allowLookaroundBackslashK = false ) {
		foreach ( var defaults in new[] { 0, 1, 2, 4, 8, 16, 32, 63 } ) {
			var compiled = PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), new() {
				Ucp = ucp, Policy = PcreMatchPolicyConsumer.Policy( defaults ), AllowLookaroundBackslashK = allowLookaroundBackslashK
			} );
			Assert.True( compiled.IsSuccess, String.Concat( source, ": ", compiled.Diagnostic ) );
			for ( var start = 0; start <= subject.Length; start++ ) {
				var native = PcreNative16Oracle.ExecuteSequencePolicies( Words( source ), Words( subject ), false, (uint)start, defaults, ucp, allowLookaroundBackslashK );
				for ( var mask = 0; mask < native.Length; mask++ ) {
					var expected = native[mask];
					Assert.True( expected.Kind is "M" or "N", $"Native {source} {start}/{defaults}/{mask}: {expected}" );
					if ( requireNoJit ) { Assert.Equal( (nuint)0, expected.JitSize ); }
					var actual = compiled.Pattern!.Match( subject.AsMemory(), PcreMatchPolicyConsumer.Policy( mask ), start );
					Assert.True( actual.IsSuccess, actual.Diagnostic?.ToString() );
					var spans = Spans( actual.Match );
					var mark = actual.Match is null ? "" : String.Concat( actual.Match.MarkName.Select( unit => FormattableString.Invariant( $"{(int)unit:X4}" ) ) );
					Assert.True( expected.Captures == spans && expected.Mark == mark && ( expected.Kind == "M" ) == ( actual.Match is not null ),
						$"{source} [{String.Join( " ", Words( subject ).Select( value => value.ToString( "X4", CultureInfo.InvariantCulture ) ) )}] {start}/{defaults}/{mask}: expected {expected.Kind} {expected.Captures}|{expected.Mark}, actual {spans}|{mark}" );
				}
			}
		}
	}

	private static ushort[] Words( string text ) => text.Select( unit => (ushort)unit ).ToArray();
	private static string Spans( PcreWordMatch? match ) => match is null ? "" : String.Join( ",",
		match.Captures.Select( capture => capture is { } value ? FormattableString.Invariant( $"{value.CodeUnitIndex}:{value.CodeUnitLength}" ) : "-" ) );
}
