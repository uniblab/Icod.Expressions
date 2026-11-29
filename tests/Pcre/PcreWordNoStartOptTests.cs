using System.Globalization;
using System.Text;
using Icod.Expressions.PackageSmoke;
using Icod.Expressions.Pcre;
using Xunit;

namespace Icod.Expressions.Tests.Pcre;

public sealed class PcreWordNoStartOptTests {
	public static IEnumerable<object[]> Cases() {
		var prefixes = new[] { "", "(*NO_JIT)", "(*NO_START_OPT)", "(*NO_START_OPT)(*NO_JIT)",
			"(*NO_AUTO_POSSESS)(*NO_START_OPT)", "(*UTF16)(*NO_JIT)(*NO_START_OPT)(*NO_START_OPT)",
			"(*NO_START_OPT)(*UCP)(*CASELESS_RESTRICT)(*NOTEMPTY_ATSTART)" };
		var bodies = new (string Source, string Subject)[] {
			("(*COMMIT)(a)", "ba"), ("a(*COMMIT)b|ac", "zabac"), ("(*COMMIT:N)(a)", "ba"),
			("a+(*PRUNE)b|(a)", "aa"), (@"a+\K(*PRUNE)b|(a)", "aa"), ("(?:a+(*PRUNE)b|(a))", "aaa"),
			("a(*MARK:M)(*SKIP:M)X|(b)", "ab"), ("(a)(*SKIP:missing)X|(ab)", "ab"),
			("^a|b", "ab"), (@"\G(a*)", "aa"), (@"(?m)^a$", "x\na"),
			("(*CRLF)([\n])", "\r\n"), ("(*ANYCRLF)([\n])", "\r\n"), ("(*ANY)([\n])", "\r\n"),
			("(*CRLF)(.a)", "\r\na"), (@"(*CRLF)(\s\sa)", "\r\n\na"),
			("(*CRLF)(.a|b)", "\r\na"), (@"(*CRLF)(\R)", "\r\n"),
			(@"(*CRLF)(\n)", "\r\n"), (@"(*CRLF)a(*SKIP)X|(\n)", "a\r\n"),
			(@"(?=(A\K))A?", "A"), (@"(?=(😀\K))😀?", "😀"),
			(@"(?=(a))a", "za"), (@"(?<=é)(a)", "éa"),
			(@"(?(DEFINE)(?<x>a))(?&x)(b)", "zab"), (@"(?<x>a)\k<x>", "zaa"),
			(@"\G(\X*)\X\z", "a\u0301b\u0308c"), (@"(*sr:(\p{L}+))", "βγ"),
			(@"(?[[a]|[b]])+", "zab"), (@"(?i)(k)", "KK"), ("(*ACCEPT:N)X|a", "a"),
			(@"(a)\K(*ACCEPT:N)", "a"),
			(@"(*CRLF)([\t-\f])", "\r\n"), (@"(*ANYCRLF)([\t-\f]+)a", "\r\na"),
			(@"(*ANY)([^\r]a)", "\r\na"), (@"(*CRLF)(\s\sa)", "\t\r\na"),
			(@"(*ANY)(?m)(^)\1", "\r\na"), (@"(*CRLF)(?s:.a)", "\r\na"),
			(@"(*CRLF)(.)(*SKIP)X|a", "\r\na"), (@"(?s).*a", "ba")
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
	public void DisabledStartSearchAgreesWithNative( string source, string subject, bool utf, bool ucp, bool strict, bool noJit ) =>
		CompareNative( source, subject, utf, ucp, effectiveUtf: strict, requireNoJit: noJit, allowLookaroundBackslashK: true );

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public void NativeCommitWitnessSeparatesDisabledStudyFromDispatch( bool utf ) {
		foreach ( var dispatch in new[] { "", "(*NO_JIT)" } ) {
			foreach ( var disabled in new[] { false, true } ) {
				var source = String.Concat( dispatch, disabled ? "(*NO_START_OPT)" : "", "(*COMMIT)(a)" );
				var native = PcreNative16Oracle.ExecuteSequence( Words( source ), Words( "ba" ), utf, 0 );
				Assert.Equal( disabled ? "N" : "M", native.Kind );
				Assert.Equal( disabled ? "" : "1:1,1:1", native.Captures );
				Assert.Equal( disabled ? 0x10000u : 0u, native.Options & 0x10000u );
				if ( dispatch.Length > 0 ) { Assert.Equal( (nuint)0, native.JitSize ); } else { Assert.True( native.JitSize > 0 ); }
				var compiled = PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), new() { Utf16 = utf } );
				Assert.True( compiled.IsSuccess, compiled.Diagnostic?.ToString() );
				Assert.Equal( native.Captures, Spans( compiled.Pattern!.Match( "ba".AsMemory() ).Match ) );
			}
		}
	}

	[Theory]
	[InlineData( "(*NO_START_OPT)(*UTF16)" )]
	[InlineData( "(*UTF)(*NO_START_OPT)(*UCP)" )]
	[InlineData( "(*NOTEMPTY)(*NO_START_OPT)(*UTF16)" )]
	[InlineData( "(*NO_JIT)(*UTF16)(*NO_START_OPT)" )]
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
			var source = String.Concat( "(*UTF16)(*NO_START_OPT)", body );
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
		var strict = Compile( "(*NO_START_OPT)(*UTF16)(.)", new() );
		Assert.Equal( PcreWordDiagnosticCode.InvalidStartOffset, strict.Match( "😀".AsMemory(), 1 ).Diagnostic?.Code );
		Assert.Equal( PcreWordDiagnosticCode.InvalidStartOffset, strict.Match( "a".AsMemory(), -1 ).Diagnostic?.Code );
		Assert.Equal( PcreWordDiagnosticCode.InvalidStartOffset, strict.Match( "a".AsMemory(), 2 ).Diagnostic?.Code );
		Assert.Equal( "0:2,0:2", Spans( strict.Match( "\ud800😀\udfff".AsMemory( 1, 2 ) ).Match ) );
	}

	[Fact]
	public void PrefixPlacementLiteralEntryRawUnitsAndBoundsStayExplicit() {
		foreach ( var source in new[] { "a(*NO_START_OPT)", "(?i)(*NO_START_OPT)a", "(?#note)(*NO_START_OPT)a", "(?x) (*NO_START_OPT)a" } ) {
			var result = PcreWordSequenceCompiler.CompileSequence( source.AsMemory() );
			Assert.Equal( PcreWordDiagnosticCode.UnsupportedSyntax, result.Diagnostic?.Code );
			Assert.Equal( source.IndexOf( "(*NO_START_OPT)", StringComparison.Ordinal ), result.Diagnostic?.CodeUnitOffset );
		}
		foreach ( var utf in new[] { false, true } ) {
			var literal = PcreWordLiteralCompiler.CompileLiteral( "(*NO_START_OPT)a".AsMemory(), new() { Utf16 = utf } );
			Assert.True( literal.IsSuccess ); Assert.Equal( "0:16", Spans( literal.Pattern!.Match( "(*NO_START_OPT)a".AsMemory() ).Match ) );
			CompareNative( @"\Q(*NO_START_OPT)\E", "(*NO_START_OPT)", utf, requireNoJit: false );
			CompareNative( "(?#(*NO_START_OPT)a", "a", utf, requireNoJit: false );
			CompareNative( "[(*NO_START_OPT)]", "A", utf, requireNoJit: false );
		}
		CompareNative( "(*NO_START_OPT)(\ud800)", "\ud800", false );
		var exact = String.Concat( "(*NO_START_OPT)", new string( 'a', 4081 ) );
		Assert.True( PcreWordSequenceCompiler.CompileSequence( exact.AsMemory() ).IsSuccess );
		Assert.Equal( PcreWordDiagnosticCode.PatternLengthLimitExceeded,
			PcreWordSequenceCompiler.CompileSequence( String.Concat( exact, "a" ).AsMemory() ).Diagnostic?.Code );
	}

	private static PcreCompiledWordPattern Compile( string source, PcreWordOptions options ) {
		var result = PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), options );
		Assert.True( result.IsSuccess, String.Concat( source, ": ", result.Diagnostic ) ); return result.Pattern!;
	}


	[Theory]
	[InlineData( "(*NO_START_OPT)(*COMMIT)(a)", "ba" )]
	[InlineData( "(*NO_START_OPT)a+(*PRUNE)b|(a)", "aa" )]
	[InlineData( "(*NO_START_OPT)(*NO_JIT)(a)(*SKIP:missing)X|(ab)", "ab" )]
	public void DisabledSearchSharesExactWorkCancellationAndReuse( string source, string subject ) {
		foreach ( var utf in new[] { false, true } ) {
			var work = 0; var trace = new List<int>();
			var options = new PcreWordOptions { Utf16 = utf, WorkObserver = step => { work = step; trace.Add( step ); } };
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

	[Fact]
	public async Task OwnedDisableFlagNamesAndSignedViewsSurviveConcurrentReuse() {
		const string pattern = @"(*UTF16)(*NO_START_OPT)(*NO_AUTO_POSSESS)(*MARK:N)(?=(?<x>😀\K))😀?";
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
	[InlineData( @"(*NO_START_OPT)(*NO_AUTO_POSSESS)(*UTF)(?=(é\K))é?", "é" )]
	[InlineData( @"(*NO_START_OPT)(*NO_AUTO_POSSESS)(*UTF)(?=(😀\K))😀{0,1}", "😀" )]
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
	[InlineData( false )]
	[InlineData( true )]
	public void NativePruneAndCrLfWitnessesSeparateSearchStudy( bool utf ) {
		foreach ( var disabled in new[] { false, true } ) {
			var prefix = disabled ? "(*NO_START_OPT)" : "";
			foreach ( var (body, subject, captures) in new[] {
				("a+(*PRUNE)b|(a)", "aa", "1:1,1:1"),
				(@"(*CRLF)([\t-\f])", "\r\n", "1:1,1:1")
			} ) {
				var source = String.Concat( prefix, body );
				var native = PcreNative16Oracle.ExecuteSequence( Words( source ), Words( subject ), utf, 0 );
				Assert.True( native.Kind == ( disabled ? "N" : "M" ), String.Concat( source, ": ", native ) ); Assert.Equal( disabled ? "" : captures, native.Captures );
				Assert.Equal( native.Captures, Spans( Compile( source, new() { Utf16 = utf } ).Match( subject.AsMemory() ).Match ) );
			}
			var explicitLf = Compile( String.Concat( prefix, @"(*CRLF)(\n)" ), new() { Utf16 = utf } ).Match( "\r\n".AsMemory() );
			Assert.True( explicitLf.IsSuccess ); Assert.Equal( "1:1,1:1", Spans( explicitLf.Match ) );
		}
	}

	[Fact]
	public void SearchPolicyKeepsPossessionAndIndependentAdmissionGates() {
		foreach ( var noAuto in new[] { false, true } ) {
			var source = String.Concat( "(*NO_START_OPT)", noAuto ? "(*NO_AUTO_POSSESS)" : "", @"(?=(A\K))A?" );
			var native = PcreNative16Oracle.ExecuteSequencePolicies( Words( source ), Words( "A" ), true, 0, allowLookaroundBackslashK: true )[4];
			Assert.Equal( noAuto ? "M" : "N", native.Kind );
			var actual = Compile( source, new() { Utf16 = true, AllowLookaroundBackslashK = true } ).Match( "A".AsMemory(), new PcreMatchPolicy { NotEmpty = true } );
			Assert.True( actual.IsSuccess ); Assert.Equal( native.Captures, Spans( actual.Match ) );
		}
		foreach ( var source in new[] { "(*NO_START_OPT)(*COMMIT:N)(?=a).", "(*NO_START_OPT)(*NO_DOTSTAR_ANCHOR)(*LIMIT_MATCH=1000000)a",
			"(*NO_START_OPT)(*TURKISH_CASING)a", @"(*NO_START_OPT)(*UTF8)a", @"(*NO_START_OPT)(*UTF16)\C",
			@"(*NO_START_OPT)\A(?(DEFINE)(?<x>(a)(*ACCEPT:N)b))(?&x(2))\2", "(*NO_START_OPT)(*ACCEPT)(?:a){65}" } ) {
			Assert.Equal( PcreWordDiagnosticCode.UnsupportedSyntax, PcreWordSequenceCompiler.CompileSequence( source.AsMemory() ).Diagnostic?.Code );
		}
	}

	[Theory]
	[InlineData( "(*CRLF)(*UTF)(*NO_JIT)(*NO_START_OPT)a|^b" )]
	[InlineData( "(*ANY)(*UTF)(*NO_JIT)(*NO_START_OPT)(?(R)a|b)" )]
	[InlineData( "(*NO_JIT)(*NO_START_OPT)a" )]
	[InlineData( "(*NO_START_OPT)a" )]
	[InlineData( "(*UTF)(*NO_JIT)(*NO_START_OPT)\\X" )]
	[InlineData( "(*UTF)(*NO_JIT)(*NO_START_OPT)a" )]
	[InlineData( "(*UCP)(*NOTEMPTY)(*NO_JIT)(*NO_START_OPT)a" )]
	[InlineData( "(*CRLF)(*UTF)(*NO_JIT)(*NO_START_OPT)^a$" )]
	[InlineData( "(*ANYCRLF)(*UTF)(*NO_JIT)(*NO_START_OPT)^a$" )]
	[InlineData( "(*ANY)(*UTF)(*NO_JIT)(*NO_START_OPT)^a$" )]
	[InlineData( "(*CR)(*UTF)(*NO_JIT)(*NO_START_OPT)a" )]
	[InlineData( "(*UTF)(*CR)(*NO_JIT)(*NO_START_OPT)a" )]
	[InlineData( "(*NUL)(*UCP)(*NO_JIT)(*NO_START_OPT)a" )]
	[InlineData( "(*BSR_ANYCRLF)(*NOTEMPTY)(*NO_JIT)(*NO_START_OPT)a" )]
	[InlineData( "(*LF)(*NO_START_OPT)a" )]
	[InlineData( "(*BSR_UNICODE)(*CASELESS_RESTRICT)(*NO_JIT)(*NO_START_OPT)a" )]
	[InlineData( "(*ANYCRLF)(*UTF)(*NO_JIT)(*NO_START_OPT)\\R" )]
	[InlineData( "(*ANY)(*UTF)(*NO_JIT)(*NO_START_OPT)\\R" )]
	[InlineData( "(*NO_AUTO_POSSESS)(*NO_START_OPT)a" )]
	[InlineData( "(*NO_AUTO_POSSESS)(*NO_JIT)(*NO_START_OPT)a" )]
	[InlineData( "(*NO_JIT)(*NO_AUTO_POSSESS)(*NO_START_OPT)a" )]
	[InlineData( "(*ANY)(*UTF)(*NO_JIT)(*NO_START_OPT)(?(DEFINE)(?<g>.))(?&g)" )]
	public void FormerDeferredPrefixCompositionsNowHaveNativeResults( string source ) {
		CompareNative( source, "a", false, allowLookaroundBackslashK: true );
		CompareNative( source, "\r\na", true, allowLookaroundBackslashK: true );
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
