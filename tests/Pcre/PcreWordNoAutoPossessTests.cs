using System.Globalization;
using System.Text;
using Icod.Expressions.PackageSmoke;
using Icod.Expressions.Pcre;
using Xunit;

namespace Icod.Expressions.Tests.Pcre;

public sealed class PcreWordNoAutoPossessTests {
	public static IEnumerable<object[]> Cases() {
		var prefixes = new (string Source, bool Disabled, bool Utf)[] {
			("", false, false), ("(*NO_AUTO_POSSESS)", true, false), ("(*NO_JIT)", false, false),
			("(*NO_JIT)(*NO_AUTO_POSSESS)", true, false), ("(*UTF)(*NO_AUTO_POSSESS)(*NO_AUTO_POSSESS)", true, true),
			("(*UCP)(*NO_AUTO_POSSESS)(*NO_JIT)(*UTF16)(*CASELESS_RESTRICT)(*NOTEMPTY_ATSTART)", true, true)
		};
		var bodies = new (string Source, string Subject, bool DefaultQualified)[] {
			("A?", "A", true), (@"(?=(A\K))A?", "A", true), (@"(?=(A\K))A{0,1}", "A", true),
			(@"(?=(A\K))A*", "A", true), (@"(?=(A\K))A{0,2}", "A", true), (@"(?=(A\K))A{0,3}", "AA", true),
			(@"(?=(AA\K))A{1,2}", "AA", true), (@"(?=(AA\K))A+", "AA", true), (@"(?=(AA\K))A{2}", "AA", true),
			(@"(?=(A\K))A{0}", "A", true), (@"(?=(A\K))A??", "A", true), (@"(?=(A\K))A?+", "A", true),
			(@"(?=(A\K))A{0,1}?", "A", true), (@"(?=(A\K))A{0,2}+", "A", true),
			(@"(*MARK:N)(?=(A\K))A?", "A", true), (@"(*NOTEMPTY)(?=(A\K))A?", "A", true),
			(@"(*NOTEMPTY_ATSTART)(?=(A\K))A?", "A", true), (@"(?^)(?=(A\K))A?", "A", true),
			(@"\G(?=(A\K))A?", "A", true), (@"(?i)(?=(A\K))a?", "A", true), (@"(?i)(?=(k\K))k?", "K", true),
			(@"(?=(é\K))é?", "é", true), (@"(?=(😀\K))😀?", "😀", true),
			(@"(?=(A\K))[A]?", "A", true), (@"(?=(A\K))[AB]{0,2}", "A", true), (@"(?=(A\K))[^B]?", "A", true),
			(@"(?=(A\K))\w?", "A", true), (@"(?=(A\K)).?", "A", true), (@"(?=(A\K))(?[[A]|[B]])?", "A", true),
			(@"(?=(A\K))\p{L}{0,2}", "A", true), (@"(?=(A\K))\X*", "A", true),
			(@"(*CRLF)(?=(\R\K))\R?", "\r\n", true), (@"(?=(A\K))(?:A?)", "A", true),
			(@"(?=(A\K))(A?)", "A", true), (@"(?=(A\K))(?<x>A{0,2})", "A", true),
			(@"(?=(A\K))(?:(A*))", "A", true), (@"(?=(A\K))A?|B?", "A", true),
			(@"(?=(A\K))(A?|B?)", "A", true), (@"(?=(A\K))A?A?", "A", false),
			(@"(?*(A\K))A?", "A", true), (@"(?=(A\K)|B)A?", "A", true),
			(@"(?=(A\K))(?:A?){1}", "A", false), (@"(?=(A\K))A?(*MARK:E)", "A", false),
			(@"(?(DEFINE)(?<x>A?))(?=(A\K))(?&x)", "A", false),
			(@"(?=(A\K))(?>A?)", "A", true), (@"(?=(A\K))(?(?=A)A?|B?)", "A", false),
			(@"\G(\X*)", "a\u0301b\u0308c", true), (@"\G(\X*)\X\z", "🇦🇧🇨🇩", true),
			(@"\A(*sr:(.*))β\z", "aβ", false), (@"A(*SKIP:missing)X|(?=(A\K))A?", "A", true)
		};
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var ucp in new[] { false, true } ) {
				foreach ( var prefix in prefixes ) {
					foreach ( var body in bodies ) {
						if ( !prefix.Disabled && !body.DefaultQualified ) { continue; }
						yield return new object[] { String.Concat( prefix.Source, body.Source ), body.Subject, utf, ucp,
							utf || prefix.Utf, prefix.Source.Contains( "(*NO_JIT)", StringComparison.Ordinal ) };
					}
				}
			}
		}
	}

	[Theory]
	[MemberData( nameof( Cases ) )]
	public void TerminalRepeatsAndDisabledRetriesAgreeWithNative( string source, string subject, bool utf, bool ucp, bool strict, bool noJit ) =>
		CompareNative( source, subject, utf, ucp, effectiveUtf: strict, requireNoJit: noJit, allowLookaroundBackslashK: true );
	[Theory]
	[InlineData( "(*NO_AUTO_POSSESS)(a)", "a", false )]
	[InlineData( @"(*NO_AUTO_POSSESS)(?=(A\K))A?", "A", true )]
	[InlineData( @"(?=(A\K))A?", "A", true )]
	public void GlobalSelectionAndDefaultQueryAgreeWithNative( string source, string subject, bool allowReset ) => CompareNative( source, subject, true, allowLookaroundBackslashK: allowReset );

	[Theory]
	[InlineData( @"(?=(A\K))A?", "A", true, "1:-1,0:1" )]
	[InlineData( @"(?=(A\K))A{0,2}", "A", true, "1:-1,0:1" )]
	[InlineData( @"(?=(A\K))A*", "A", true, "1:-1,0:1" )]
	[InlineData( @"(?=(A\K))(A?)", "A", true, "1:-1,0:1,0:0" )]
	[InlineData( @"(?=(😀\K))😀?", "😀", true, "2:-2,0:2" )]
	[InlineData( @"(?=(😀\K))😀?", "😀", false, "2:-1,0:2" )]
	public void NativeWitnessesDistinguishAutomaticAndDisabledRetries( string body, string subject, bool utf, string spans ) {
		foreach ( var dispatch in new[] { "", "(*NO_JIT)" } ) {
			foreach ( var disabled in new[] { false, true } ) {
				var source = String.Concat( dispatch, disabled ? "(*NO_AUTO_POSSESS)" : "", body );
				var native = PcreNative16Oracle.ExecuteSequencePolicies( Words( source ), Words( subject ), utf, 0,
					allowLookaroundBackslashK: true )[4];
				Assert.Equal( disabled ? "M" : "N", native.Kind ); Assert.Equal( disabled ? spans : "", native.Captures );
				Assert.Equal( disabled ? 0x4000u : 0u, native.Options & 0x4000u );
				if ( dispatch.Length > 0 ) { Assert.Equal( (nuint)0, native.JitSize ); } else { Assert.True( native.JitSize > 0 ); }
				var actual = Compile( source, new() { Utf16 = utf, AllowLookaroundBackslashK = true } ).Match(
					subject.AsMemory(), new PcreMatchPolicy { NotEmpty = true } );
				Assert.True( actual.IsSuccess ); Assert.Equal( disabled, actual.Match is not null );
				Assert.Equal( native.Captures, Spans( actual.Match ) );
			}
		}
	}

	[Theory]
	[InlineData( "" )]
	[InlineData( "(*NO_AUTO_POSSESS)" )]
	public void LoweringRetainsChoiceExpansionAndRepeatAdmissionLimits( string prefix ) {
		Assert.True( CompileResult( String.Concat( prefix, "a{0,63}" ) ).IsSuccess );
		Assert.Equal( PcreWordDiagnosticCode.UnsupportedSyntax, CompileResult( String.Concat( prefix, "a{0,64}" ) ).Diagnostic?.Code );
		Assert.True( CompileResult( String.Concat( prefix, String.Concat( Enumerable.Repeat( "a?", 6 ) ) ) ).IsSuccess );
		Assert.Equal( PcreWordDiagnosticCode.UnsupportedSyntax,
			CompileResult( String.Concat( prefix, String.Concat( Enumerable.Repeat( "a?", 7 ) ) ) ).Diagnostic?.Code );
		Assert.True( CompileResult( String.Concat( prefix, new string( 'a', 4033 ), "b{0,63}" ) ).IsSuccess );
		Assert.Equal( PcreWordDiagnosticCode.UnsupportedSyntax,
			CompileResult( String.Concat( prefix, new string( 'a', 4034 ), "b{0,63}" ) ).Diagnostic?.Code );
		Assert.True( CompileResult( String.Concat( prefix, String.Concat( Enumerable.Repeat( "a*", 64 ) ) ) ).IsSuccess );
		Assert.Equal( PcreWordDiagnosticCode.UnsupportedSyntax,
			CompileResult( String.Concat( prefix, String.Concat( Enumerable.Repeat( "a*", 65 ) ) ) ).Diagnostic?.Code );
	}

	[Theory]
	[InlineData( "(?=(A\\K))A?", "A" )]
	[InlineData( "(?=(A\\K))A*", "A" )]
	[InlineData( "(?=(A\\K))\\X*", "A" )]
	public void DisabledRetriesKeepExactWorkCancellationAndReuse( string body, string subject ) {
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var dispatch in new[] { "", "(*NO_JIT)" } ) {
				var source = String.Concat( "(*NO_AUTO_POSSESS)", dispatch, body );
				var policy = new PcreMatchPolicy { NotEmpty = true }; var work = 0;
				var options = new PcreWordOptions { Utf16 = utf, AllowLookaroundBackslashK = true, WorkObserver = step => work = step };
				var observed = Compile( source, options ).Match( subject.AsMemory(), policy );
				Assert.True( observed.IsSuccess ); Assert.NotNull( observed.Match ); Assert.Equal( "1:-1,0:1", Spans( observed.Match ) );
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
					Assert.Equal( Spans( observed.Match ), Spans( compiled.Match( subject.AsMemory(), policy ).Match ) );
				}
			}
		}
	}

	[Fact]
	public async Task OwnedDisableFlagNamesAndSignedViewsSurviveConcurrentReuse() {
		const string pattern = @"(*UTF16)(*NO_AUTO_POSSESS)(*MARK:N)(?=(?<x>😀\K))😀?";
		var source = String.Concat( "\ud800", pattern, "\udfff" ).ToCharArray();
		var options = new PcreWordOptions { AllowLookaroundBackslashK = true, Policy = new() { NotEmpty = true } };
		var result = PcreWordSequenceCompiler.CompileSequence( source.AsMemory( 1, pattern.Length ), options );
		Assert.True( result.IsSuccess ); var compiled = result.Pattern!; Array.Fill( source, 'z' );
		var subject = "\ud800_😀_\udfff".ToCharArray();
		var saved = compiled.Match( subject.AsMemory( 2, 2 ) ).Match; Assert.NotNull( saved ); Array.Fill( subject, 'z' );
		var results = await Task.WhenAll( Enumerable.Range( 0, 32 ).Select( index => Task.Run( () =>
			compiled.Match( ( index % 2 == 0 ? "😀" : "x" ).AsMemory() ) ) ) );
		for ( var index = 0; index < results.Length; index++ ) {
			Assert.True( results[index].IsSuccess ); Assert.Equal( index % 2 == 0, results[index].Match is not null );
			if ( results[index].Match is { } match ) { Assert.Equal( "2:-2,0:2", Spans( match ) ); Assert.Equal( "N", match.MarkName ); }
		}
		Assert.Equal( "2:-2,0:2", Spans( saved ) ); Assert.Equal( new PcreWordCapture( 0, 2 ), saved.GetCapture( "x" ) );
		Assert.Equal( "N", saved.MarkName ); Assert.False( options.Utf16 ); Assert.True( options.Policy.NotEmpty );
	}

	[Theory]
	[InlineData( @"(*NO_AUTO_POSSESS)(*UTF)(?=(é\K))é?", "é" )]
	[InlineData( @"(*NO_AUTO_POSSESS)(*UTF)(?=(😀\K))😀{0,1}", "😀" )]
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

	[Theory]
	[InlineData( false, 6 )]
	[InlineData( true, 7 )]
	public void AutomaticTerminalRepeatHasAnExactReducedWorkCost( bool utf, int required ) {
		foreach ( var budget in new[] { required - 1, required } ) {
			var trace = new List<int>();
			var pattern = Compile( "a?a?", new() { Utf16 = utf, MatchWorkLimit = budget, WorkObserver = trace.Add } );
			var actual = pattern.Match( "a".AsMemory() );
			if ( budget < required ) { Assert.Equal( PcreWordDiagnosticCode.MatchWorkLimitExceeded, actual.Diagnostic?.Code ); }
			else { Assert.True( actual.IsSuccess ); Assert.Equal( "0:1", Spans( actual.Match ) ); }
			Assert.Equal( Enumerable.Range( 1, budget ), trace );
		}
	}

	[Fact]
	public void DisablingPossessionDoesNotImplicitlyEnableAssertionReset() {
		const string source = @"(*NO_AUTO_POSSESS)(?=A\K)A?";
		var native = PcreNative16Oracle.ExecuteSequence( Words( source ), Words( "A" ), true, 0 );
		Assert.Equal( "E", native.Kind );
		var managed = CompileResult( source ); Assert.Equal( PcreWordDiagnosticCode.InvalidSyntax, managed.Diagnostic?.Code );
		Assert.Equal( 18, managed.Diagnostic?.CodeUnitOffset );
	}

	private static PcreWordCompileResult CompileResult( string source ) => PcreWordSequenceCompiler.CompileSequence( source.AsMemory() );

	private static PcreCompiledWordPattern Compile( string source, PcreWordOptions options ) {
		var result = PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), options );
		Assert.True( result.IsSuccess, String.Concat( source, ": ", result.Diagnostic ) ); return result.Pattern!;
	}

	private static string Hex( string value ) => String.Concat( value.Select( unit => FormattableString.Invariant( $"{(int)unit:X4}" ) ) );

	[Theory]
	[InlineData( "(*NO_AUTO_POSSESS)(*UTF16)" )]
	[InlineData( "(*UTF)(*NO_AUTO_POSSESS)(*UCP)" )]
	[InlineData( "(*NOTEMPTY)(*NO_AUTO_POSSESS)(*UTF16)" )]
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
	public void InterpreterValidationWindowHasNativeOriginalUnitBounds() {
		// Attribute string metadata replaces isolated surrogates. Construct these
		// original-unit subjects at runtime, before either engine receives them.
		foreach ( var (body, subject, start, invalid) in new[] {
			("(.)", "\ud800a", 1, -1), ("\\b(a)", "\ud800a", 1, 0), ("(?<=b)a", "\ud800ba", 2, -1),
			("(?<=.b)a", "\ud800ba", 2, 0), ("(.)", "a\udfff", 0, 1)
		} ) {
			Assert.Contains( subject, unit => Char.IsSurrogate( unit ) );
			var source = String.Concat( "(*UTF16)(*NO_AUTO_POSSESS)", body );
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
		var strict = Compile( "(*NO_AUTO_POSSESS)(*UTF16)(.)", new() );
		Assert.Equal( PcreWordDiagnosticCode.InvalidStartOffset, strict.Match( "😀".AsMemory(), 1 ).Diagnostic?.Code );
		Assert.Equal( PcreWordDiagnosticCode.InvalidStartOffset, strict.Match( "a".AsMemory(), -1 ).Diagnostic?.Code );
		Assert.Equal( PcreWordDiagnosticCode.InvalidStartOffset, strict.Match( "a".AsMemory(), 2 ).Diagnostic?.Code );
		Assert.Equal( "0:2,0:2", Spans( strict.Match( "\ud800😀\udfff".AsMemory( 1, 2 ) ).Match ) );
	}

	[Fact]
	public void PrefixPlacementLiteralEntryRawUnitsAndBoundsStayExplicit() {
		foreach ( var source in new[] { "a(*NO_AUTO_POSSESS)", "(?i)(*NO_AUTO_POSSESS)a", "(?#note)(*NO_AUTO_POSSESS)a", "(?x) (*NO_AUTO_POSSESS)a" } ) {
			var result = PcreWordSequenceCompiler.CompileSequence( source.AsMemory() );
			Assert.Equal( PcreWordDiagnosticCode.UnsupportedSyntax, result.Diagnostic?.Code );
			Assert.Equal( source.IndexOf( "(*NO_AUTO_POSSESS)", StringComparison.Ordinal ), result.Diagnostic?.CodeUnitOffset );
		}
		foreach ( var utf in new[] { false, true } ) {
			var literal = PcreWordLiteralCompiler.CompileLiteral( "(*NO_AUTO_POSSESS)a".AsMemory(), new() { Utf16 = utf } );
			Assert.True( literal.IsSuccess ); Assert.Equal( "0:19", Spans( literal.Pattern!.Match( "(*NO_AUTO_POSSESS)a".AsMemory() ).Match ) );
			CompareNative( @"\Q(*NO_AUTO_POSSESS)\E", "(*NO_AUTO_POSSESS)", utf, requireNoJit: false );
			CompareNative( "(?#(*NO_AUTO_POSSESS)a", "a", utf, requireNoJit: false );
			CompareNative( "[(*NO_AUTO_POSSESS)]", "A", utf, requireNoJit: false );
		}
		CompareNative( "(*NO_AUTO_POSSESS)(\ud800)", "\ud800", false );
		var exact = String.Concat( "(*NO_AUTO_POSSESS)", new string( 'a', 4078 ) );
		Assert.True( PcreWordSequenceCompiler.CompileSequence( exact.AsMemory() ).IsSuccess );
		Assert.Equal( PcreWordDiagnosticCode.PatternLengthLimitExceeded,
			PcreWordSequenceCompiler.CompileSequence( String.Concat( exact, "a" ).AsMemory() ).Diagnostic?.Code );
	}

	[Fact]
	public void DispatchRetainsIndependentAdmissionGates() {
		const string selected = @"(*NO_AUTO_POSSESS)(*NO_JIT)\A(?(DEFINE)(?<x>(a)(*ACCEPT:N)b))(?&x(2))\2";
		var native = PcreNative16Oracle.ExecuteSequence( Words( selected ), Words( "aa" ), true, 0 );
		Assert.Equal( "X", native.Kind ); Assert.Equal( -44, native.ErrorCode ); Assert.Equal( (nuint)0, native.JitSize );
		foreach ( var source in new[] { selected, "(*NO_AUTO_POSSESS)(*COMMIT:N)(?=a).", "(*NO_AUTO_POSSESS)(*ACCEPT)(?:a){65}",
			"(*NO_AUTO_POSSESS)(*NO_START_OPT)(*NO_DOTSTAR_ANCHOR)(*LIMIT_MATCH=1000000)a", "(*NO_AUTO_POSSESS)(*NO_JIT)(*NO_START_OPT)(*NO_DOTSTAR_ANCHOR)(*LIMIT_MATCH=1000000)a", "(*NO_AUTO_POSSESS)(*NO_DOTSTAR_ANCHOR)(*LIMIT_MATCH=1000000)a",
			"(*NO_AUTO_POSSESS)(*TURKISH_CASING)a", "(*NO_AUTO_POSSESS)(*UTF16)\\C", "(*NO_AUTO_POSSESS)(*UTF8)a" } ) {
			Assert.Equal( PcreWordDiagnosticCode.UnsupportedSyntax,
				PcreWordSequenceCompiler.CompileSequence( source.AsMemory() ).Diagnostic?.Code );
		}
	}

	private static void CompareNative( string source, string subject, bool utf, bool ucp = false, bool allDefaults = true,
		bool? effectiveUtf = null, bool requireNoJit = false, bool allowLookaroundBackslashK = false ) {
		foreach ( var defaults in allDefaults ? new[] { 0, 1, 2, 4, 8, 16, 32, 63 } : new[] { 0 } ) {
			var compiled = PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), new() {
				Utf16 = utf, Ucp = ucp, Policy = PcreMatchPolicyConsumer.Policy( defaults ), AllowLookaroundBackslashK = allowLookaroundBackslashK
			} );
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
