using System.Globalization;
using System.Text;
using Icod.Expressions.PackageSmoke;
using Icod.Expressions.Pcre;
using Xunit;

namespace Icod.Expressions.Tests.Pcre;

public sealed class PcreWordNoDotStarAnchorTests {
	public static IEnumerable<object[]> Cases() {
		var prefixes = new[] { "", "(*NO_JIT)", "(*NO_START_OPT)", "(*NO_START_OPT)(*NO_JIT)",
			"(*NO_DOTSTAR_ANCHOR)", "(*NO_JIT)(*NO_DOTSTAR_ANCHOR)", "(*NO_START_OPT)(*NO_DOTSTAR_ANCHOR)",
			"(*UTF16)(*NO_DOTSTAR_ANCHOR)(*NO_AUTO_POSSESS)(*NO_JIT)(*NO_DOTSTAR_ANCHOR)" };
		var bodies = new (string Source, string Subject)[] {
			("(?s).*?(*ACCEPT)", "ba"), ("(?s)(.*?)(*ACCEPT:N)", "ba"), ("(?s).*(*ACCEPT)", "ba"),
			("(?s).*+(*ACCEPT)", "ba"), ("(?s).{0,}?(*ACCEPT)", "ba"), ("(?s).{0,3}?(*ACCEPT)", "ba"),
			("(?s)(?:.*?)(*ACCEPT)", "ba"), ("(?s)(?:(.*?))(*ACCEPT)", "ba"), ("(?s)(?:.*?|.*?)(*ACCEPT)", "ba"),
			("(?s).*?(*ACCEPT)|.*?a", "ba"), ("(?s).*?(*ACCEPT)|a", "ba"), ("(?s)(?>.*?)(*ACCEPT)", "ba"),
			("(?s)(?:.*?){1}(*ACCEPT)", "ba"), ("(?s)(?:.*?){0,1}(*ACCEPT)", "ba"),
			(@"(?s)(.*?)\1(*ACCEPT)", "ba"), (@"(?s)(.*?)(a?)\2(*ACCEPT)", "ba"),
			(@"(?s)(?<x>.*?)\k<x>(*ACCEPT)", "ba"), ("(?s).*?(*PRUNE)(*ACCEPT)", "ba"),
			("(?s).*?(*SKIP)(*ACCEPT)", "ba"), ("(?s).*?(*SKIP:missing)(*ACCEPT)", "ba"),
			("(?s).*?(*ACCEPT)(?:(*PRUNE)){0}", "ba"), ("(?s).*?(*ACCEPT)(?(DEFINE)(a(*SKIP)))", "ba"),
			("(?s).*?(*ACCEPT)(?:(*THEN)){0}", "ba"), ("(?s).*?(*ACCEPT)(?:(*COMMIT)){0}", "ba"),
			("(?s).*?(*COMMIT)a", "ba"), ("(?s).*?(*THEN)a|.*?b", "ba"), ("(?s).*?a(*ACCEPT)", "aba"),
			(@"(?s).*?a\K(*ACCEPT)", "aba"), (@"(?s).*(?=a\K)", "ba"), (@"(?s).*?(?=(a\K))a?", "ba"),
			(@"[\s\S]*?(*ACCEPT)", "ba"), (@"[\d\D]*?(*ACCEPT)", "ba"), (@"[\w\W]*?(*ACCEPT)", "ba"),
			(@"[\h\H]*?(*ACCEPT)", "ba"), (@"[\v\V]*?(*ACCEPT)", "ba"), (@"[\p{L}\P{L}]*?(*ACCEPT)", "ba"),
			(@"(?[\p{Any}])*?(*ACCEPT)", "ba"), (@"(?[!\P{Any}])*?(*ACCEPT)", "ba"),
			(@"[\x{0}-\x{ffff}]*?(*ACCEPT)", "ba"), (@"[\x{8000}-\x{ffff}\x{0}-\x{7fff}]*?(*ACCEPT)", "ba"),
			(@"(?[[a]|[^a]])*?(*ACCEPT)", "ba"), (@"(?s)\A.*?(*ACCEPT)", "ba"), (@"(?s)\G.*?(*ACCEPT)", "ba"),
			(@"(?s)^.*?(*ACCEPT)", "ba"), (@"(?s).*?\z", "ba"), (".*?(*ACCEPT)", "b\na"),
			("(*CRLF)(?s).*?(*ACCEPT)", "\r\na"), ("(*ANY)(?s).*?a(*ACCEPT)", "b\ra"),
			("(*CRLF).*?(*ACCEPT)", "\r\na"), ("(?s).*?(*ACCEPT)", "😀a"),
			(@"(?(DEFINE)(?<x>(?s:.*?)))(?&x)(*ACCEPT)", "ba"), (@"(*sr:(?s:.*?))(*ACCEPT)", "βγ"),
			(@"(?[[\p{L}]|[\P{L}]])*?(*ACCEPT)", "ba"), (@"(?[[\d]|[\D]])*?(*ACCEPT)", "ba"),
			(@"(?[[a]^[^a]])*?(*ACCEPT)", "ba"), (@"(?i)(?[[a]|[^a]])*?(*ACCEPT)", "ba"),
			("(?s)(?:.*?){1,2}(*ACCEPT)", "ba"), ("(?s)(?:.*?){2}(*ACCEPT)", "ba"), ("(?s)(?:.*?)+(*ACCEPT)", "ba"),
			("(?s:.*?)(*ACCEPT)|^b", "ba"), (@"(?s:.*?)(*ACCEPT)|\Ab", "ba"), (@"(?s:.*?)(*ACCEPT)|\Gb", "ba"),
			(@".*?(*ACCEPT)(\n)?", "b\na"), ("(*CR).*?(*ACCEPT)", "b\ra"), ("(*NUL).*?(*ACCEPT)", "b\0a"),
			("(*ANYCRLF).*?(*ACCEPT)", "b\r\na"), ("(*ANY).*?(*ACCEPT)", "b\u2028a")
		};
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var ucp in new[] { false, true } ) {
				foreach ( var prefix in prefixes ) {
					foreach ( var body in bodies ) {
						yield return new object[] { String.Concat( prefix, body.Source ), body.Subject, utf, ucp,
							utf || prefix.Contains( "(*UTF16)", StringComparison.Ordinal ), prefix.Contains( "(*NO_JIT)", StringComparison.Ordinal ) };
					}
				}
			}
		}
	}

	[Theory]
	[MemberData( nameof( Cases ) )]
	public void InferredAndDisabledAnchoringAgreeWithNative( string source, string subject, bool utf, bool ucp, bool strict, bool noJit ) =>
		CompareNative( source, subject, utf, ucp, effectiveUtf: strict, requireNoJit: noJit, allowLookaroundBackslashK: true );

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public void NativeLazyAcceptWitnessDistinguishesAnchoringFromStudyAndDispatch( bool utf ) {
		foreach ( var dispatch in new[] { "", "(*NO_JIT)" } ) {
			foreach ( var study in new[] { "", "(*NO_START_OPT)" } ) {
				foreach ( var disabled in new[] { false, true } ) {
					var source = String.Concat( dispatch, study, disabled ? "(*NO_DOTSTAR_ANCHOR)" : "", "(?s).*?(*ACCEPT)" );
					var native = PcreNative16Oracle.ExecuteSequencePolicies( Words( source ), Words( "ba" ), utf, 0 )[2];
					Assert.Equal( disabled ? "M" : "N", native.Kind ); Assert.Equal( disabled ? "2:0" : "", native.Captures );
					Assert.Equal( disabled ? 0u : 0x80000000u, native.Options & 0x80000000u );
					Assert.Equal( disabled ? 0x8000u : 0u, native.Options & 0x8000u );
					if ( dispatch.Length > 0 ) { Assert.Equal( (nuint)0, native.JitSize ); } else { Assert.True( native.JitSize > 0 ); }
					var result = PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), new() { Utf16 = utf } );
					Assert.True( result.IsSuccess, result.Diagnostic?.ToString() );
					var actual = result.Pattern!.Match( "ba".AsMemory(), new PcreMatchPolicy { EndAnchored = true } );
					Assert.True( actual.IsSuccess ); Assert.Equal( native.Captures, Spans( actual.Match ) );
				}
			}
		}
	}

	[Theory]
	[InlineData( "(*NO_DOTSTAR_ANCHOR)(*UTF16)" )]
	[InlineData( "(*UTF)(*NO_DOTSTAR_ANCHOR)(*UCP)" )]
	[InlineData( "(*NOTEMPTY)(*NO_DOTSTAR_ANCHOR)(*UTF16)" )]
	[InlineData( "(*NO_JIT)(*UTF16)(*NO_DOTSTAR_ANCHOR)" )]
	public void SourceValidationPriorityAndOffsetsRemainOriginal( string header ) {
		foreach ( var suffix in new[] { "\ud800(", "(?#\udfff)", "\\Q\ud800\\E", "(?:\ud800){0}",
			"(?(DEFINE)(?<x>\ud800))a", "(*ACCEPT)\udfff" } ) {
			var source = String.Concat( header, suffix ); var offset = source.IndexOfAny( ['\ud800', '\udfff'] );
			var native = PcreNative16Oracle.ExecuteSequence( Words( source ), [], false, 0 );
			Assert.Equal( "E", native.Kind ); Assert.Equal( offset, (int)native.ErrorOffset );
			var actual = PcreWordSequenceCompiler.CompileSequence( source.AsMemory() );
			Assert.Equal( PcreWordDiagnosticCode.InvalidUtf16Pattern, actual.Diagnostic?.Code );
			Assert.Equal( offset, actual.Diagnostic?.CodeUnitOffset );
		}
		var invalid = String.Concat( header, "\ud800" ).AsMemory();
		Assert.Equal( PcreWordDiagnosticCode.InvalidWorkLimit,
			PcreWordSequenceCompiler.CompileSequence( invalid, new() { MatchWorkLimit = 0, MaxPatternLength = 0 } ).Diagnostic?.Code );
		Assert.Equal( PcreWordDiagnosticCode.PatternLengthLimitExceeded,
			PcreWordSequenceCompiler.CompileSequence( invalid, new() { MaxPatternLength = 0 } ).Diagnostic?.Code );
		using var cancellation = new CancellationTokenSource(); cancellation.Cancel();
		Assert.Throws<OperationCanceledException>( () => PcreWordSequenceCompiler.CompileSequence( invalid, cancellationToken: cancellation.Token ) );
		var syntax = PcreWordSequenceCompiler.CompileSequence( String.Concat( header, "😀\\" ).AsMemory() );
		Assert.Equal( PcreWordDiagnosticCode.InvalidSyntax, syntax.Diagnostic?.Code );
		Assert.Equal( header.Length + 2, syntax.Diagnostic?.CodeUnitOffset );
	}

	[Fact]
	public void ValidationWindowHasNativeOriginalUnitBounds() {
		// Attribute string metadata replaces isolated surrogates. Construct these
		// original-unit subjects at runtime, before either engine receives them.
		foreach ( var (body, subject, start, invalid) in new[] {
			("(.)", "\ud800a", 1, -1), ("\\b(a)", "\ud800a", 1, 0), ("(?<=b)a", "\ud800ba", 2, -1),
			("(?<=.b)a", "\ud800ba", 2, 0), ("(.)", "a\udfff", 0, 1)
		} ) {
			Assert.Contains( subject, unit => Char.IsSurrogate( unit ) );
			var source = String.Concat( "(*UTF16)(*NO_DOTSTAR_ANCHOR)", body );
			var expected = PcreNative16Oracle.ExecuteSequence( Words( source ), Words( subject ), false, (uint)start );
			var actual = Compile( source, new() ).Match( subject.AsMemory(), start );
			if ( invalid >= 0 ) {
				Assert.True( expected.Kind == "X", $"{source}: {expected}" ); Assert.InRange( expected.ErrorCode, -26, -24 );
				Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidUtf16Subject, invalid ), actual.Diagnostic );
			} else {
				Assert.True( expected.Kind is "M" or "N" ); Assert.True( actual.IsSuccess );
				Assert.Equal( expected.Captures, Spans( actual.Match ) );
			}
		}
		var strict = Compile( "(*NO_DOTSTAR_ANCHOR)(*UTF16)(.)", new() );
		Assert.Equal( PcreWordDiagnosticCode.InvalidStartOffset, strict.Match( "😀".AsMemory(), 1 ).Diagnostic?.Code );
		Assert.Equal( PcreWordDiagnosticCode.InvalidStartOffset, strict.Match( "a".AsMemory(), -1 ).Diagnostic?.Code );
		Assert.Equal( PcreWordDiagnosticCode.InvalidStartOffset, strict.Match( "a".AsMemory(), 2 ).Diagnostic?.Code );
		Assert.Equal( "0:2,0:2", Spans( strict.Match( "\ud800😀\udfff".AsMemory( 1, 2 ) ).Match ) );
	}

	[Fact]
	public void PrefixPlacementLiteralEntryRawUnitsAndBoundsStayExplicit() {
		foreach ( var source in new[] { "a(*NO_DOTSTAR_ANCHOR)", "(?i)(*NO_DOTSTAR_ANCHOR)a", "(?#note)(*NO_DOTSTAR_ANCHOR)a", "(?x) (*NO_DOTSTAR_ANCHOR)a" } ) {
			var result = PcreWordSequenceCompiler.CompileSequence( source.AsMemory() );
			Assert.Equal( PcreWordDiagnosticCode.UnsupportedSyntax, result.Diagnostic?.Code );
			Assert.Equal( source.IndexOf( "(*NO_DOTSTAR_ANCHOR)", StringComparison.Ordinal ), result.Diagnostic?.CodeUnitOffset );
		}
		foreach ( var utf in new[] { false, true } ) {
			var literal = PcreWordLiteralCompiler.CompileLiteral( "(*NO_DOTSTAR_ANCHOR)a".AsMemory(), new() { Utf16 = utf } );
			Assert.True( literal.IsSuccess ); Assert.Equal( "0:21", Spans( literal.Pattern!.Match( "(*NO_DOTSTAR_ANCHOR)a".AsMemory() ).Match ) );
			CompareNative( @"\Q(*NO_DOTSTAR_ANCHOR)\E", "(*NO_DOTSTAR_ANCHOR)", utf, requireNoJit: false );
			CompareNative( "(?#(*NO_DOTSTAR_ANCHOR)a", "a", utf, requireNoJit: false );
			CompareNative( "[(*NO_DOTSTAR_ANCHOR)]", "A", utf, requireNoJit: false );
		}
		CompareNative( "(*NO_DOTSTAR_ANCHOR)(\ud800)", "\ud800", false );
		var exact = String.Concat( "(*NO_DOTSTAR_ANCHOR)", new string( 'a', 4076 ) );
		Assert.True( PcreWordSequenceCompiler.CompileSequence( exact.AsMemory() ).IsSuccess );
		Assert.Equal( PcreWordDiagnosticCode.PatternLengthLimitExceeded,
			PcreWordSequenceCompiler.CompileSequence( String.Concat( exact, "a" ).AsMemory() ).Diagnostic?.Code );
	}

	private static PcreCompiledWordPattern Compile( string source, PcreWordOptions options ) {
		var result = PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), options );
		Assert.True( result.IsSuccess, String.Concat( source, ": ", result.Diagnostic ) ); return result.Pattern!;
	}


	[Theory]
	[InlineData( "(?s).*?(*ACCEPT)", "ba" )]
	[InlineData( "(*NO_DOTSTAR_ANCHOR)(?s).*?(*ACCEPT)", "ba" )]
	[InlineData( ".*?a", "b\na" )]
	[InlineData( "(*NO_START_OPT).*?(*ACCEPT)", "b\na" )]
	[InlineData( "(*NO_JIT).*?(*ACCEPT)", "b\na" )]
	[InlineData( "(*NO_DOTSTAR_ANCHOR).*?(*ACCEPT)", "b\na" )]
	public void InferredAndDisabledSearchShareExactWorkCancellationAndReuse( string source, string subject ) {
		foreach ( var utf in new[] { false, true } ) {
			var work = 0; var trace = new List<int>();
			var options = new PcreWordOptions { Utf16 = utf, Policy = new() { EndAnchored = true }, WorkObserver = step => { work = step; trace.Add( step ); } };
			var observed = Compile( source, options ).Match( subject.AsMemory() );
			Assert.True( observed.IsSuccess ); Assert.Equal( Enumerable.Range( 1, work ), trace );
			foreach ( var observer in new Action<int>?[] { null, _ => { } } ) {
				var exact = Compile( source, options with { WorkObserver = observer, MatchWorkLimit = work } ).Match( subject.AsMemory() );
				Assert.True( exact.IsSuccess ); Assert.Equal( Spans( observed.Match ), Spans( exact.Match ) );
				Assert.Equal( observed.Match?.MarkName, exact.Match?.MarkName );
				Assert.Equal( PcreWordDiagnosticCode.MatchWorkLimitExceeded,
					Compile( source, options with { WorkObserver = observer, MatchWorkLimit = work - 1 } ).Match( subject.AsMemory() ).Diagnostic?.Code );
			}
			for ( var stop = 1; stop <= work; stop++ ) {
				using var cancellation = new CancellationTokenSource(); var cancelAt = stop;
				var compiled = Compile( source, options with { WorkObserver = step => { if ( step == cancelAt ) { cancellation.Cancel(); } } } );
				Assert.Throws<OperationCanceledException>( () => compiled.Match( subject.AsMemory(), cancellationToken: cancellation.Token ) );
				Assert.Equal( Spans( observed.Match ), Spans( compiled.Match( subject.AsMemory() ).Match ) );
			}
		}
	}

	[Theory]
	[InlineData( @"(*NO_DOTSTAR_ANCHOR)(*NO_AUTO_POSSESS)(*UTF)(?=(é\K))é?", "é" )]
	[InlineData( @"(*NO_DOTSTAR_ANCHOR)(*NO_AUTO_POSSESS)(*UTF)(?=(😀\K))😀{0,1}", "😀" )]
	public void DisabledRetriesKeepIndependentByteAndWordCoordinates( string source, string subject ) {
		var bytes = Encoding.UTF8.GetBytes( subject ); var policy = new PcreMatchPolicy { NotEmpty = true };
		var bytePattern = PcreByteCompiler.Compile( Encoding.UTF8.GetBytes( source ), new() { AllowLookaroundBackslashK = true } );
		Assert.True( bytePattern.IsSuccess ); var byteMatch = bytePattern.Pattern!.Match( bytes, policy );
		var wordMatch = Compile( source, new() { AllowLookaroundBackslashK = true } ).Match( subject.AsMemory(), policy );
		Assert.True( byteMatch.IsSuccess ); Assert.True( wordMatch.IsSuccess ); Assert.NotNull( byteMatch.Match ); Assert.NotNull( wordMatch.Match );
		var byteSpans = String.Join( ",", byteMatch.Match.Captures.Select( capture => capture is { } value
			? FormattableString.Invariant( $"{value.ByteIndex}:{value.ByteLength}" ) : "-" ) );
		var positions = new PcreDualWidthCoordinates( bytes, subject );
		Assert.Equal( positions.ByteCaptures( byteSpans ), positions.WordCaptures( Spans( wordMatch.Match ) ) );
	}

	[Fact]
	public async Task OwnedDisabledSearchNamesAndViewsSurviveConcurrentReuse() {
		const string pattern = "(*UTF16)(*NO_DOTSTAR_ANCHOR)(?s)(?<x>.*?)(*ACCEPT:N)";
		var source = String.Concat( "\ud800", pattern, "\udfff" ).ToCharArray();
		var options = new PcreWordOptions { Policy = new() { EndAnchored = true } };
		var result = PcreWordSequenceCompiler.CompileSequence( source.AsMemory( 1, pattern.Length ), options );
		Assert.True( result.IsSuccess ); var compiled = result.Pattern!; Array.Fill( source, 'z' );
		var subject = "\ud800😀\udfff".ToCharArray(); var saved = compiled.Match( subject.AsMemory( 1, 2 ) ).Match;
		Assert.NotNull( saved ); Array.Fill( subject, 'z' );
		var matches = await Task.WhenAll( Enumerable.Range( 0, 32 ).Select( index => Task.Run( () => compiled.Match( ( index % 2 == 0 ? "😀" : "a" ).AsMemory() ) ) ) );
		for ( var index = 0; index < matches.Length; index++ ) {
			Assert.True( matches[index].IsSuccess ); var match = matches[index].Match; Assert.NotNull( match );
			var end = index % 2 == 0 ? 2 : 1;
			Assert.Equal( FormattableString.Invariant( $"{end}:0,{end}:0" ), Spans( match ) ); Assert.Equal( "N", match.MarkName );
		}
		Assert.Equal( "2:0,2:0", Spans( saved ) ); Assert.Equal( "N", saved.MarkName );
		Assert.Equal( new PcreWordCapture( 2, 0 ), saved.GetCapture( "x" ) ); Assert.False( options.Utf16 );
	}

	[Fact]
	public void RawUniverseAndNativeCaptureBitmapAliasesStayQualified() {
		foreach ( var prefix in new[] { "", "(*NO_DOTSTAR_ANCHOR)" } ) {
			CompareNative( String.Concat( prefix, @"[\x{0}-\x{ffff}]*?(*ACCEPT)" ), "\ud800\uffff😀", false );
			var body = String.Concat( "(?s)", new string( '(', 32 ), ".*?", new string( ')', 32 ), @"(a?)\g{33}(*ACCEPT)" );
			CompareNative( String.Concat( prefix, body ), "ba", true );
		}
	}

	[Fact]
	public void DisablingInferenceRetainsOtherAdmissionGates() {
		foreach ( var body in new[] { "(*COMMIT:N)(?=a).", "(*TURKISH_CASING)a", "(*LIMIT_MATCH=1000000)a",
			@"(*LIMIT_DEPTH=1000)\p{Any}", @"(*LIMIT_HEAP=1000)\p{Xuc}", @"(*UTF16)\C", "(*UTF8)a", "(*ACCEPT)(?:a){65}",
			@"\A(?(DEFINE)(?<x>(a)(*ACCEPT:N)b))(?&x(2))\2" } ) {
			Assert.Equal( PcreWordDiagnosticCode.UnsupportedSyntax,
				PcreWordSequenceCompiler.CompileSequence( String.Concat( "(*NO_DOTSTAR_ANCHOR)", body ).AsMemory() ).Diagnostic?.Code );
		}
	}

	[Theory]
	[InlineData( "(*CRLF)(*UTF)(*NO_JIT)(*NO_START_OPT)(*NO_DOTSTAR_ANCHOR)a|^b" )]
	[InlineData( "(*ANY)(*UTF)(*NO_JIT)(*NO_START_OPT)(*NO_DOTSTAR_ANCHOR)(?(R)a|b)" )]
	[InlineData( "(*NO_JIT)(*NO_START_OPT)(*NO_DOTSTAR_ANCHOR)a" )]
	[InlineData( "(*NO_START_OPT)(*NO_DOTSTAR_ANCHOR)a" )]
	[InlineData( @"(*UTF)(*NO_JIT)(*NO_START_OPT)(*NO_DOTSTAR_ANCHOR)\X" )]
	[InlineData( "(*UTF)(*NO_JIT)(*NO_START_OPT)(*NO_DOTSTAR_ANCHOR)a" )]
	[InlineData( "(*UCP)(*NOTEMPTY)(*NO_JIT)(*NO_START_OPT)(*NO_DOTSTAR_ANCHOR)a" )]
	[InlineData( "(*CRLF)(*UTF)(*NO_JIT)(*NO_START_OPT)(*NO_DOTSTAR_ANCHOR)^a$" )]
	[InlineData( "(*ANYCRLF)(*UTF)(*NO_JIT)(*NO_START_OPT)(*NO_DOTSTAR_ANCHOR)^a$" )]
	[InlineData( "(*ANY)(*UTF)(*NO_JIT)(*NO_START_OPT)(*NO_DOTSTAR_ANCHOR)^a$" )]
	[InlineData( "(*CR)(*UTF)(*NO_JIT)(*NO_START_OPT)(*NO_DOTSTAR_ANCHOR)a" )]
	[InlineData( "(*UTF)(*CR)(*NO_JIT)(*NO_START_OPT)(*NO_DOTSTAR_ANCHOR)a" )]
	[InlineData( "(*NUL)(*UCP)(*NO_JIT)(*NO_START_OPT)(*NO_DOTSTAR_ANCHOR)a" )]
	[InlineData( "(*BSR_ANYCRLF)(*NOTEMPTY)(*NO_JIT)(*NO_START_OPT)(*NO_DOTSTAR_ANCHOR)a" )]
	[InlineData( "(*LF)(*NO_START_OPT)(*NO_DOTSTAR_ANCHOR)a" )]
	[InlineData( "(*BSR_UNICODE)(*CASELESS_RESTRICT)(*NO_JIT)(*NO_START_OPT)(*NO_DOTSTAR_ANCHOR)a" )]
	[InlineData( @"(*ANYCRLF)(*UTF)(*NO_JIT)(*NO_START_OPT)(*NO_DOTSTAR_ANCHOR)\R" )]
	[InlineData( @"(*ANY)(*UTF)(*NO_JIT)(*NO_START_OPT)(*NO_DOTSTAR_ANCHOR)\R" )]
	[InlineData( "(*NO_AUTO_POSSESS)(*NO_START_OPT)(*NO_DOTSTAR_ANCHOR)a" )]
	[InlineData( "(*NO_AUTO_POSSESS)(*NO_JIT)(*NO_START_OPT)(*NO_DOTSTAR_ANCHOR)a" )]
	[InlineData( "(*NO_AUTO_POSSESS)(*NO_DOTSTAR_ANCHOR)a" )]
	[InlineData( "(*NO_JIT)(*NO_AUTO_POSSESS)(*NO_START_OPT)(*NO_DOTSTAR_ANCHOR)a" )]
	[InlineData( "(*NO_JIT)(*NO_DOTSTAR_ANCHOR)a" )]
	[InlineData( "(*ANY)(*UTF)(*NO_JIT)(*NO_START_OPT)(*NO_DOTSTAR_ANCHOR)(?(DEFINE)(?<g>.))(?&g)" )]
	public void FormerDeferredPrefixCompositionsNowHaveNativeResults( string source ) {
		CompareNative( source, "a", false, allowLookaroundBackslashK: true );
		CompareNative( source, "\r\na", true, allowLookaroundBackslashK: true );
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public void CompiledEndAnchoredStarAcceptHasAnExplicitCrossHostGate( bool utf ) {
		var options = new PcreWordOptions { Utf16 = utf, Policy = new() { EndAnchored = true } };
		var windows = OperatingSystem.IsWindows();
		var arm64 = System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture == System.Runtime.InteropServices.Architecture.Arm64;
		foreach ( var (source, subject) in new[] {
			(".*?(*ACCEPT)", "b\na"), ("(*CR).*?(*ACCEPT)", "b\ra"), ("(*NUL).*?(*ACCEPT)", "b\0a"),
			("(*CRLF).*?(*ACCEPT)", "\r\na"), ("(*ANYCRLF).*?(*ACCEPT)", "b\r\na")
		} ) {
			var native = PcreNative16Oracle.ExecuteSequencePolicies( Words( source ), Words( subject ), utf, 0, 2 )[0];
			var nativeMatch = windows && ( arm64 || source.StartsWith( "(*CRLF)", StringComparison.Ordinal ) );
			Assert.Equal( nativeMatch ? "M" : "N", native.Kind );
			var spans = FormattableString.Invariant( $"{subject.Length}:0" );
			Assert.Equal( nativeMatch ? spans : "", native.Captures ); Assert.True( native.JitSize > 0 );
			Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.UnsupportedSyntax, 0 ),
				PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), options ).Diagnostic );
			foreach ( var prefix in new[] { "(*NO_DOTSTAR_ANCHOR)", "(*NO_START_OPT)", "(*NO_JIT)" } ) {
				var stable = String.Concat( prefix, source );
				var expected = PcreNative16Oracle.ExecuteSequencePolicies( Words( stable ), Words( subject ), utf, 0, 2 )[0];
				Assert.Equal( "M", expected.Kind ); Assert.Equal( spans, expected.Captures );
				var actual = Compile( stable, options ).Match( subject.AsMemory() );
				Assert.True( actual.IsSuccess ); Assert.Equal( spans, Spans( actual.Match ) );
			}
		}
	}

	private static void CompareNative( string source, string subject, bool utf, bool ucp = false, bool allDefaults = true,
		bool? effectiveUtf = null, bool requireNoJit = false, bool allowLookaroundBackslashK = false ) {
		foreach ( var defaults in allDefaults ? new[] { 0, 1, 2, 4, 8, 16, 32, 63 } : new[] { 0 } ) {
			var compiled = PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), new() {
				Utf16 = utf, Ucp = ucp, Policy = PcreMatchPolicyConsumer.Policy( defaults ), AllowLookaroundBackslashK = allowLookaroundBackslashK
			} );
			if ( defaults == 2 && source is ".*?(*ACCEPT)" or @".*?(*ACCEPT)(\n)?"
				or "(*CR).*?(*ACCEPT)" or "(*NUL).*?(*ACCEPT)" or "(*CRLF).*?(*ACCEPT)" or "(*ANYCRLF).*?(*ACCEPT)" ) {
				Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.UnsupportedSyntax, 0 ), compiled.Diagnostic );
				continue; // The cross-host native disagreement is pinned separately.
			}
			Assert.True( compiled.IsSuccess, String.Concat( source, ": ", compiled.Diagnostic ) );
			for ( var start = 0; start <= subject.Length; start++ ) {
				if ( ( effectiveUtf ?? utf ) && start < subject.Length && Char.IsLowSurrogate( subject[start] ) ) { continue; }
				var native = PcreNative16Oracle.ExecuteSequencePolicies( Words( source ), Words( subject ), utf, (uint)start, defaults, ucp, allowLookaroundBackslashK );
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
