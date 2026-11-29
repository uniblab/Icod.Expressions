using System.Globalization;
using System.Text;
using Icod.Expressions.PackageSmoke;
using Icod.Expressions.Pcre;
using Xunit;

namespace Icod.Expressions.Tests.Pcre;

public sealed class PcreWordNoJitTests {
	public static IEnumerable<object[]> Cases() {
		var prefixes = new (string Source, bool Utf)[] {
			("(*NO_JIT)", false), ("(*NO_JIT)(*NO_JIT)", false), ("(*UTF)(*NO_JIT)", true),
			("(*UCP)(*NO_JIT)(*UTF16)(*CASELESS_RESTRICT)(*NOTEMPTY_ATSTART)", true)
		};
		var bodies = new (string Source, string Subject)[] {
			("(?<x>a+?)b", "aaab"), (@"(?i)(k)\1", "kK"), ("(?i)(?-r)(k)", "K"),
			(@"\G(\w+)", "é𐐀"), (@"\G((?[[\pL]|[0-9]]))", "é😀"), ("(.)", "😀a"),
			("\\A(a(*ACCEPT:N)b)c", "a"), ("(*MARK:before)(?(?=(?<seen>a)(*ACCEPT:inside))a|b)", "a"),
			("(*ACCEPT)X|a", "a"), (@"(a)\K(*ACCEPT:N)", "a"), (@"(a+?)\K|ab", "ab"),
			("(*MARK:M)\\A(?&x)c|abc(?(DEFINE)(?<x>a(*ACCEPT:N)|ab))", "abc"),
			("(?(DEFINE)(?<x>a(*ACCEPT:N)))(?&x)b", "ab"),
			("(?(DEFINE)(?<x>(a)))(?&x(2))\\2", "aa"), ("(?(DEFINE)(?<x>a(?&x)?b))(?&x)", "aabb"),
			("(?>a|ab)c", "abc"), ("(?:a(*THEN)X|(ab))", "ab"), ("(?:a(*PRUNE)b|ac)", "ac"),
			("a(*COMMIT)b|ac", "ac"), ("a(*SKIP)X|(b)", "ab"),
			("(a)(*SKIP:missing)X|(ab)", "ab"), ("a(*MARK:K)(*SKIP:K)X|a(*SKIP:missing)X|(ab)", "ab"),
			("(?(DEFINE)(?<x>a(*MARK:K)))(?&x)(*SKIP:K)X|(ab)", "ab"),
			("(*MARK:K)(?=a(*MARK:J)(*SKIP:K)X|a)a", "a"),
			("(*MARK:K)(?!a(*SKIP:K)X)a", "a"), ("(*MARK:K)(?(?=a(*SKIP:K)X)X|a)", "a"),
			("(?<=(a(*MARK:K)(*SKIP:K)b|ab))c|c", "abc"),
			(@"(\X*)\X\z", "🇦🇧🇨🇩"), (@"\G(\X{1,3})\X\z", "🇦🇧🇨🇩🇪"),
			(@"(?*(\X+))\1a", "b\u0308b\u0308a"), (@"(\X+?)\X\z", "👩🏽‍💻a\u0301b"),
			(@"(?<=(a{1,3}))b\1", "aaabaa"), ("a(?<=a(?=b))b", "ab"), (@"\b(a)", "éa"),
			("(?<=(a{1,2})(?=(b)))b", "aab"), ("(*CRLF)(?s)(.{2})X", "\r\nbX"),
			("(*ANYCRLF)a(*SKIP)X|(b)", "a\r\nb"), (@"(*ANY)(\R)(.)", "\r\n😀"),
			("(*CRLF)(?m)^(.)$", "x\r\n😀\r\n"), (@"(*BSR_ANYCRLF)(\R)", "\u2028\r\n"),
			(@"(*ANYCRLF)[\x09-\x0c]X", "\r\nX"), (@"(*UTF)(*UCP)\A(*sr:(.*))β\z", "aβ"),
			(@"(*UTF)(*UCP)\A(*asr:(.*))β\z", "aβ"), ("()", "a"), ("(a*?)", "aa"),
			(@"a?\K", "a"), ("(?=(a))a", "a"), (@"(?*()|a)\1a", "a"),
			("(*MARK:M)(?:(a)X|(ab))", "ab"), (@"\G(\p{L}+)\z", "éΣ")
		};
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var ucp in new[] { false, true } ) {
				foreach ( var prefix in prefixes ) {
					foreach ( var body in bodies ) {
						yield return new object[] { String.Concat( prefix.Source, body.Source ), body.Subject, utf, ucp,
							utf || prefix.Utf || body.Source.Contains( "(*UTF)", StringComparison.Ordinal ) };
					}
				}
			}
		}
	}

	[Theory]
	[MemberData( nameof( Cases ) )]
	public void InterpreterScopesCapturesMarksAndRestartsAgreeWithNative( string source, string subject, bool utf, bool ucp, bool strict ) =>
		CompareNative( source, subject, utf, ucp, effectiveUtf: strict );

	[Theory]
	[InlineData( "(*NO_JIT)(a)", "a" )]
	[InlineData( "(*NO_JIT)(*MARK:before)(?(?=(?<seen>a)(*ACCEPT:inside))a|b)", "a" )]
	[InlineData( "(*NO_JIT)(*UTF16)(.)", "😀" )]
	public void SourceNoJitSelectsInterpreterExecution( string source, string subject ) => CompareNative( source, subject, false, effectiveUtf: source.Contains( "(*UTF16)", StringComparison.Ordinal ) );

	[Theory]
	[InlineData( "(*MARK:M)(?(?=a(*ACCEPT:N))a|b)", "a", false, "0:1", "N", "0:1", "M" )]
	[InlineData( @"(\X*)\X\z", "🇦🇧🇨🇩", false, "0:8,0:4", "", "4:4,4:0", "" )]
	[InlineData( @"(?=a\K(*ACCEPT))a", "a", true, "1:0", "", "0:1", "" )]
	public void NoJitHasObservableNativeDispatchWitnesses( string body, string subject, bool allowReset,
		string jitSpans, string jitMark, string interpreterSpans, string interpreterMark ) {
		var normal = PcreNative16Oracle.ExecuteSequencePolicies( Words( body ), Words( subject ), true, 0,
			allowLookaroundBackslashK: allowReset )[0];
		var source = String.Concat( "(*NO_JIT)", body );
		var interpreted = PcreNative16Oracle.ExecuteSequencePolicies( Words( source ), Words( subject ), true, 0,
			allowLookaroundBackslashK: allowReset )[0];
		Assert.True( normal.JitSize > 0 ); Assert.Equal( (nuint)0, interpreted.JitSize );
		Assert.Equal( jitSpans, normal.Captures ); Assert.Equal( Hex( jitMark ), normal.Mark );
		Assert.Equal( interpreterSpans, interpreted.Captures ); Assert.Equal( Hex( interpreterMark ), interpreted.Mark );
		Assert.NotEqual( String.Concat( normal.Kind, normal.Captures, normal.Mark ), String.Concat( interpreted.Kind, interpreted.Captures, interpreted.Mark ) );
		foreach ( var prefix in new[] { "", "(*NO_JIT)" } ) {
			var actual = Compile( String.Concat( prefix, body ), new() { Utf16 = true, AllowLookaroundBackslashK = allowReset } ).Match( subject.AsMemory() );
			var expected = prefix.Length == 0 ? normal : interpreted;
			Assert.True( actual.IsSuccess ); Assert.Equal( expected.Kind == "M", actual.Match is not null );
			Assert.Equal( expected.Captures, Spans( actual.Match ) ); Assert.Equal( expected.Mark, Hex( actual.Match?.MarkName ?? "" ) );
		}
	}

	[Theory]
	[InlineData( @"(*NO_JIT)(?=a\K(*ACCEPT))a", "a" )]
	[InlineData( @"(*NO_JIT)(*MARK:M)(?(?=a\K(*ACCEPT:N))a|b)", "a" )]
	[InlineData( @"(*UTF16)(*NO_JIT)(?=(😀)\K(*ACCEPT:é))😀", "😀" )]
	[InlineData( @"(*NO_JIT)(?<=\Ka)b", "ab" )]
	public void InterpreterResetInsideAssertionsKeepsOriginalEndpoints( string source, string subject ) {
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var ucp in new[] { false, true } ) {
				CompareNative( source, subject, utf, ucp, effectiveUtf: utf || source.Contains( "(*UTF16)", StringComparison.Ordinal ),
					allowLookaroundBackslashK: true );
			}
		}
	}

	public static IEnumerable<object[]> FormerAdmissions() {
		var rows = new (string Source, string Subject)[] {
			("(*CRLF)(*UTF)(*NO_JIT)a|^b", "a"), ("(*UTF)(*NO_JIT)a", "a"),
			("(*UCP)(*NOTEMPTY)(*NO_JIT)a", "a"), ("(*ANY)(*UTF)(*NO_JIT)(?(DEFINE)(?<g>.))(?&g)", "a"),
			(@"(*ANYCRLF)(*UTF)(*NO_JIT)\R", "\r\n"), (@"(*ANY)(*UTF)(*NO_JIT)\R", "\r\n"),
			("(*CRLF)(*UTF)(*NO_JIT)^a$", "a"), ("(*ANYCRLF)(*UTF)(*NO_JIT)^a$", "a"),
			("(*ANY)(*UTF)(*NO_JIT)^a$", "a"), ("(*CR)(*UTF)(*NO_JIT)a", "a"),
			("(*UTF)(*CR)(*NO_JIT)a", "a"), ("(*NUL)(*UCP)(*NO_JIT)a", "a"),
			("(*BSR_ANYCRLF)(*NOTEMPTY)(*NO_JIT)a", "a"), ("(*BSR_UNICODE)(*CASELESS_RESTRICT)(*NO_JIT)a", "a"),
			(@"(*UTF)(*NO_JIT)\X", "a"), ("(*ANY)(*UTF)(*NO_JIT)(?(R)a|b)", "b"), ("(*NO_JIT)a", "a")
		};
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var ucp in new[] { false, true } ) {
				foreach ( var row in rows ) { yield return new object[] { row.Source, row.Subject, utf, ucp }; }
			}
		}
	}

	[Theory]
	[MemberData( nameof( FormerAdmissions ) )]
	public void FormerDeferredShapesNowHaveNativeOutcomes( string source, string subject, bool utf, bool ucp ) =>
		CompareNative( source, subject, utf, ucp, effectiveUtf: utf || source.Contains( "(*UTF)", StringComparison.Ordinal ) );

	private static PcreCompiledWordPattern Compile( string source, PcreWordOptions options ) {
		var result = PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), options );
		Assert.True( result.IsSuccess, String.Concat( source, ": ", result.Diagnostic ) ); return result.Pattern!;
	}

	private static string Hex( string value ) => String.Concat( value.Select( unit => FormattableString.Invariant( $"{(int)unit:X4}" ) ) );

	[Theory]
	[InlineData( "(*NO_JIT)(*UTF16)" )]
	[InlineData( "(*UTF)(*NO_JIT)(*UCP)" )]
	[InlineData( "(*NOTEMPTY)(*NO_JIT)(*UTF16)" )]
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
			var source = String.Concat( "(*UTF16)(*NO_JIT)", body );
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
		var strict = Compile( "(*NO_JIT)(*UTF16)(.)", new() );
		Assert.Equal( PcreWordDiagnosticCode.InvalidStartOffset, strict.Match( "😀".AsMemory(), 1 ).Diagnostic?.Code );
		Assert.Equal( PcreWordDiagnosticCode.InvalidStartOffset, strict.Match( "a".AsMemory(), -1 ).Diagnostic?.Code );
		Assert.Equal( PcreWordDiagnosticCode.InvalidStartOffset, strict.Match( "a".AsMemory(), 2 ).Diagnostic?.Code );
		Assert.Equal( "0:2,0:2", Spans( strict.Match( "\ud800😀\udfff".AsMemory( 1, 2 ) ).Match ) );
	}

	[Fact]
	public void PrefixPlacementLiteralEntryRawUnitsAndBoundsStayExplicit() {
		foreach ( var source in new[] { "a(*NO_JIT)", "(?i)(*NO_JIT)a", "(?#note)(*NO_JIT)a", "(?x) (*NO_JIT)a" } ) {
			var result = PcreWordSequenceCompiler.CompileSequence( source.AsMemory() );
			Assert.Equal( PcreWordDiagnosticCode.UnsupportedSyntax, result.Diagnostic?.Code );
			Assert.Equal( source.IndexOf( "(*NO_JIT)", StringComparison.Ordinal ), result.Diagnostic?.CodeUnitOffset );
		}
		foreach ( var utf in new[] { false, true } ) {
			var literal = PcreWordLiteralCompiler.CompileLiteral( "(*NO_JIT)a".AsMemory(), new() { Utf16 = utf } );
			Assert.True( literal.IsSuccess ); Assert.Equal( "0:10", Spans( literal.Pattern!.Match( "(*NO_JIT)a".AsMemory() ).Match ) );
			CompareNative( @"\Q(*NO_JIT)\E", "(*NO_JIT)", utf, requireNoJit: false );
			CompareNative( "(?#(*NO_JIT)a", "a", utf, requireNoJit: false );
			CompareNative( "[(*NO_JIT)]", "J", utf, requireNoJit: false );
		}
		CompareNative( "(*NO_JIT)(\ud800)", "\ud800", false );
		var exact = String.Concat( "(*NO_JIT)", new string( 'a', 4087 ) );
		Assert.True( PcreWordSequenceCompiler.CompileSequence( exact.AsMemory() ).IsSuccess );
		Assert.Equal( PcreWordDiagnosticCode.PatternLengthLimitExceeded,
			PcreWordSequenceCompiler.CompileSequence( String.Concat( exact, "a" ).AsMemory() ).Diagnostic?.Code );
	}

	[Fact]
	public void DispatchRetainsIndependentAdmissionGates() {
		const string selected = @"(*NO_JIT)\A(?(DEFINE)(?<x>(a)(*ACCEPT:N)b))(?&x(2))\2";
		var native = PcreNative16Oracle.ExecuteSequence( Words( selected ), Words( "aa" ), true, 0 );
		Assert.Equal( "X", native.Kind ); Assert.Equal( -44, native.ErrorCode ); Assert.Equal( (nuint)0, native.JitSize );
		foreach ( var source in new[] { selected, "(*NO_JIT)(*COMMIT:N)(?=a).", "(*NO_JIT)(*ACCEPT)(?:a){65}",
			"(*NO_JIT)(*NO_START_OPT)(*NO_DOTSTAR_ANCHOR)(*LIMIT_MATCH=1000000)a", "(*NO_JIT)(*NO_AUTO_POSSESS)(*NO_START_OPT)(*NO_DOTSTAR_ANCHOR)(*LIMIT_MATCH=1000000)a", "(*NO_JIT)(*NO_DOTSTAR_ANCHOR)(*LIMIT_MATCH=1000000)a",
			"(*NO_JIT)(*TURKISH_CASING)a", "(*NO_JIT)(*UTF16)\\C", "(*NO_JIT)(*UTF8)a" } ) {
			Assert.Equal( PcreWordDiagnosticCode.UnsupportedSyntax,
				PcreWordSequenceCompiler.CompileSequence( source.AsMemory() ).Diagnostic?.Code );
		}
	}

	[Theory]
	[InlineData( "(*NO_JIT)(*MARK:before)(?(?=(?<x>a)(*ACCEPT:inside))a|b)", "a" )]
	[InlineData( "(*NO_JIT)(a)(*SKIP:missing)X|(ab)", "ab" )]
	[InlineData( @"(*NO_JIT)\G(\X+)\X\z", "a\u0301b\u0308c" )]
	public void InterpreterRetriesShareExactWorkCancellationAndReuse( string source, string subject ) {
		foreach ( var utf in new[] { false, true } ) {
			var work = 0;
			var options = new PcreWordOptions { Utf16 = utf, WorkObserver = step => work = step };
			var observed = Compile( source, options ).Match( subject.AsMemory() );
			Assert.True( observed.IsSuccess ); Assert.NotNull( observed.Match );
			foreach ( var observer in new Action<int>?[] { null, _ => { } } ) {
				var exact = Compile( source, options with { WorkObserver = observer, MatchWorkLimit = work } ).Match( subject.AsMemory() );
				Assert.True( exact.IsSuccess ); Assert.Equal( Spans( observed.Match ), Spans( exact.Match ) );
				Assert.Equal( observed.Match.MarkName, exact.Match!.MarkName );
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
	public async Task OwnedDispatchNamesAndMarksSurviveViewsAndConcurrentReuse() {
		const string pattern = "(*UTF16)(*NO_JIT)(*MARK:before)(?(?=(?<x>a)(*ACCEPT:inside))a|b)";
		var source = String.Concat( "\ud800", pattern, "\udfff" ).ToCharArray();
		var options = new PcreWordOptions { Policy = new() { NotEmpty = true } };
		var result = PcreWordSequenceCompiler.CompileSequence( source.AsMemory( 1, pattern.Length ), options );
		Assert.True( result.IsSuccess ); var compiled = result.Pattern!; Array.Fill( source, 'z' );
		var subject = "\ud800_a_\udfff".ToCharArray();
		var saved = compiled.Match( subject.AsMemory( 2, 1 ) ).Match; Assert.NotNull( saved );
		Array.Fill( subject, 'z' );
		var results = await Task.WhenAll( Enumerable.Range( 0, 32 ).Select( index => Task.Run( () =>
			compiled.Match( ( index % 2 == 0 ? "a" : "b" ).AsMemory() ) ) ) );
		for ( var index = 0; index < results.Length; index++ ) {
			Assert.True( results[index].IsSuccess ); Assert.NotNull( results[index].Match );
			Assert.Equal( "before", results[index].Match!.MarkName );
			Assert.Equal( index % 2 == 0 ? "0:1,0:1" : "0:1,-", Spans( results[index].Match ) );
		}
		Assert.Equal( new PcreWordCapture( 0, 1 ), saved.GetCapture( "x" ) ); Assert.Equal( "before", saved.MarkName );
		Assert.False( options.Utf16 ); Assert.True( options.Policy.NotEmpty );
	}

	[Theory]
	[InlineData( @"(*NO_JIT)(*UTF)(*UCP)\G(?<x>\w+)\z", "é𐐀" )]
	[InlineData( @"(*NO_JIT)(*UTF)\G(\X+?)\X\z", "👩🏽‍💻a\u0301b" )]
	[InlineData( @"(*NO_JIT)(*UTF)(a)\K(*ACCEPT:N)", "a" )]
	public void BothWidthsKeepIndependentCaptureCoordinates( string source, string subject ) {
		var bytes = Encoding.UTF8.GetBytes( subject );
		var bytePattern = PcreByteCompiler.Compile( Encoding.UTF8.GetBytes( source ) ); Assert.True( bytePattern.IsSuccess );
		var byteMatch = bytePattern.Pattern!.Match( bytes );
		var wordMatch = Compile( source, new() ).Match( subject.AsMemory() );
		Assert.True( byteMatch.IsSuccess ); Assert.True( wordMatch.IsSuccess );
		Assert.NotNull( byteMatch.Match ); Assert.NotNull( wordMatch.Match );
		var byteSpans = String.Join( ",", byteMatch.Match.Captures.Select( capture => capture is { } value
			? FormattableString.Invariant( $"{value.ByteIndex}:{value.ByteLength}" ) : "-" ) );
		var positions = new PcreDualWidthCoordinates( bytes, subject );
		Assert.Equal( positions.ByteCaptures( byteSpans ), positions.WordCaptures( Spans( wordMatch.Match ) ) );
	}

	private static void CompareNative( string source, string subject, bool utf, bool ucp = false, bool allDefaults = true,
		bool? effectiveUtf = null, bool requireNoJit = true, bool allowLookaroundBackslashK = false ) {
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
