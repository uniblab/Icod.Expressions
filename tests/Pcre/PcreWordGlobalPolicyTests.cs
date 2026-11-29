using System.Globalization;
using System.Text;
using Icod.Expressions.PackageSmoke;
using Icod.Expressions.Pcre;
using Xunit;

namespace Icod.Expressions.Tests.Pcre;

public sealed class PcreWordGlobalPolicyTests {
	public static IEnumerable<object[]> CasingCases() {
		var prefixes = new (string Source, bool Utf)[] {
			("(*CASELESS_RESTRICT)", false), ("(*UTF)(*CASELESS_RESTRICT)", true),
			("(*CASELESS_RESTRICT)(*UCP)", false), ("(*UCP)(*CASELESS_RESTRICT)(*UTF16)", true),
			("(*CASELESS_RESTRICT)(*CASELESS_RESTRICT)", false),
			("(*ANYCRLF)(*BSR_ANYCRLF)(*CASELESS_RESTRICT)(*UTF16)", true)
		};
		var bodies = new (string Source, string Subject)[] {
			("(k)", "K"), ("(?i)(k)", "K"), ("(?i)(k)", "K"), ("(?i)(s)", "ſ"),
			("(?i)(é)", "É"), ("(?i)(Σ)", "ς"), ("(?i)(𐐀)", "𐐨"),
			("(?i)(?-r)(k)", "K"), ("(?i)(?^i)(k)", "K"),
			("(?i)(?r:(k))(?-r:(k))", "kK"), ("(?i)([k])", "K"),
			("(?i)([a-z])", "ſ"), ("(?i)([^k])", "K"), ("(?i)((?[[k]|[s]]))", "K"),
			(@"(?i)(k)\1", "kK"), (@"(?i)(k)(?-r:\1)", "kK"),
			(@"(?i)(?(DEFINE)(?<x>(?-r:k)))(?&x)", "K"),
			("(?i)(?<=(k))(K)(*MARK:done)", "kK")
		};
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var ucp in new[] { false, true } ) {
				foreach ( var prefix in prefixes ) {
					foreach ( var body in bodies ) {
						yield return new object[] { String.Concat( prefix.Source, body.Source ), body.Subject, utf, ucp, utf || prefix.Utf };
					}
				}
			}
		}
	}

	[Theory]
	[MemberData( nameof( CasingCases ) )]
	public void RestrictedCasingKeepsLexicalResetsClassesReferencesAndCalls( string source, string subject, bool utf, bool ucp, bool strict ) =>
		CompareNative( source, subject, utf, ucp, effectiveUtf: strict );

	public static IEnumerable<object[]> EmptyCases() {
		var prefixes = new (string Source, bool Utf)[] {
			("(*NOTEMPTY)", false), ("(*NOTEMPTY_ATSTART)", false),
			("(*NOTEMPTY)(*NOTEMPTY_ATSTART)", false), ("(*NOTEMPTY_ATSTART)(*NOTEMPTY)", false),
			("(*NOTEMPTY)(*NOTEMPTY)", false), ("(*NOTEMPTY_ATSTART)(*NOTEMPTY_ATSTART)", false),
			("(*UTF)(*NOTEMPTY)", true), ("(*UCP)(*NOTEMPTY_ATSTART)(*UTF16)(*BSR_ANYCRLF)", true)
		};
		var bodies = new (string Source, string Subject)[] {
			("", ""), ("()", "a"), ("(a*?)", "aa"), ("(a?)", "a"), ("(a?)|(b)", "b"),
			(@"a\K", "a"), (@"(a)\K|(a)", "a"), (@"a?\K", "a"), (@"a??\K", "a"),
			(@"(?:(a)\KX|(a))", "a"), ("(*ACCEPT)X|a", "a"), ("(a?)(*ACCEPT)|a", "a"),
			("(?=(*ACCEPT))a", "a"), ("(?(DEFINE)(?<x>(*ACCEPT)))(?&x)a", "a"),
			(@"(?*()|a)\1a", "a"), ("(?>|a)", "a"), ("(?:|a)", "a"),
			("()(?=a)a", "a"), ("(?<=())a", "a"), ("(?<=a)", "a"), (@"\G", "a"),
			("(?(?=a)()|a)", "a"), ("(*MARK:M)(a*?)", "aa"), (@"(a+?)\K|ab", "ab"),
			("(a)(*SKIP:missing)X|(ab)", "ab")
		};
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var prefix in prefixes ) {
				foreach ( var body in bodies ) {
					yield return new object[] { String.Concat( prefix.Source, body.Source ), body.Subject, utf, utf || prefix.Utf };
				}
			}
		}
	}

	[Theory]
	[MemberData( nameof( EmptyCases ) )]
	public void SourceAndCallerEmptyPoliciesAccumulateAtOriginalStarts( string source, string subject, bool utf, bool strict ) =>
		CompareNative( source, subject, utf, effectiveUtf: strict );

	[Theory]
	[InlineData( "(*CASELESS_RESTRICT)(?i)(k)", "K" )]
	[InlineData( "(*NOTEMPTY)(a*?)", "aa" )]
	[InlineData( "(*NOTEMPTY_ATSTART)()", "a" )]
	public void GlobalPoliciesUseExistingTypedExecution( string source, string subject ) => CompareNative( source, subject, true );

	[Theory]
	[InlineData( "(*BSR_ANYCRLF)(*NOTEMPTY)a", "a" )]
	[InlineData( "(*BSR_UNICODE)(*CASELESS_RESTRICT)a", "a" )]
	[InlineData( "(*UCP)(*NOTEMPTY)a", "a" )]
	public void FormerRejectionsHaveNativeOutcomes( string source, string subject ) {
		foreach ( var utf in new[] { false, true } ) { CompareNative( source, subject, utf ); }
	}

	[Theory]
	[InlineData( "(*CASELESS_RESTRICT)" )]
	[InlineData( "(*NOTEMPTY)" )]
	[InlineData( "(*NOTEMPTY_ATSTART)" )]
	public void EffectiveUtfStillValidatesWholeSourceAndOriginalOffsets( string prefix ) {
		var header = String.Concat( prefix, "(*UTF16)" );
		foreach ( var suffix in new[] { "\ud800(", "(?#\udfff)", "(?:\ud800){0}", "(?(DEFINE)(?<x>\ud800))a", "(*ACCEPT)\udfff" } ) {
			var source = String.Concat( header, suffix );
			var offset = source.IndexOfAny( ['\ud800', '\udfff'] );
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

	[Theory]
	[InlineData( "(*CASELESS_RESTRICT)" )]
	[InlineData( "(*NOTEMPTY)" )]
	[InlineData( "(*NOTEMPTY_ATSTART)" )]
	public void PrefixPlacementLiteralEntryAndLengthBoundsRemainExplicit( string prefix ) {
		foreach ( var before in new[] { "a", "(?i)", "(?#note)", "(?x) " } ) {
			var result = PcreWordSequenceCompiler.CompileSequence( String.Concat( before, prefix, "a" ).AsMemory() );
			Assert.Equal( PcreWordDiagnosticCode.UnsupportedSyntax, result.Diagnostic?.Code );
			Assert.Equal( before.Length, result.Diagnostic?.CodeUnitOffset );
		}
		var literal = PcreWordLiteralCompiler.CompileLiteral( prefix.AsMemory() );
		Assert.True( literal.IsSuccess ); Assert.NotNull( literal.Pattern!.Match( prefix.AsMemory() ).Match );
		CompareNative( String.Concat( "\\Q", prefix, "\\E" ), prefix, false );
		CompareNative( String.Concat( "(?#", prefix, "a" ), "a", false );
		CompareNative( String.Concat( "[", prefix, "]" ), "N", false );
		var exact = String.Concat( prefix, new string( 'a', 4096 - prefix.Length ) );
		Assert.True( PcreWordSequenceCompiler.CompileSequence( exact.AsMemory() ).IsSuccess );
		Assert.Equal( PcreWordDiagnosticCode.PatternLengthLimitExceeded,
			PcreWordSequenceCompiler.CompileSequence( String.Concat( exact, "a" ).AsMemory() ).Diagnostic?.Code );
	}

	[Theory]
	[InlineData( "(*CASELESS_RESTRICT)" )]
	[InlineData( "(*NOTEMPTY)" )]
	[InlineData( "(*NOTEMPTY_ATSTART)" )]
	public void RawUnitsAndIndependentAdmissionGatesRemainUnchanged( string prefix ) {
		CompareNative( String.Concat( prefix, "(\ud800)" ), "\ud800", false );
		CompareNative( String.Concat( prefix, "(.)" ), "😀", false );
		foreach ( var body in new[] { "(*NO_JIT)(*NO_START_OPT)(*NO_DOTSTAR_ANCHOR)(*LIMIT_MATCH=1000000)a", "(*NO_START_OPT)(*NO_DOTSTAR_ANCHOR)(*LIMIT_MATCH=1000000)a", "(*TURKISH_CASING)a",
			@"\A(?(DEFINE)(?<x>(a)(*ACCEPT:N)b))(?&x(2))\2", "(*COMMIT:N)(?=a).", "(*ACCEPT)(?:a){65}" } ) {
			Assert.Equal( PcreWordDiagnosticCode.UnsupportedSyntax,
				PcreWordSequenceCompiler.CompileSequence( String.Concat( prefix, body ).AsMemory() ).Diagnostic?.Code );
		}
	}

	[Fact]
	public void CallerCasingAndSourceRestrictionUseTheSameLexicalState() {
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var ucp in new[] { false, true } ) {
				foreach ( var restricted in new[] { false, true } ) {
					foreach ( var local in new[] { "", "(?-r)", "(?^i)", "(?-i)" } ) {
						var source = String.Concat( "(*CASELESS_RESTRICT)", local, "(k)" );
						var reference = String.Concat( "(*CASELESS_RESTRICT)(?i)", restricted ? "(?r)" : "", local, "(k)" );
						var options = new PcreWordOptions { Utf16 = utf, Ucp = ucp, Caseless = true, CaselessRestricted = restricted };
						var compiled = Compile( source, options );
						foreach ( var subject in new[] { "K", "K" } ) {
							var expected = PcreNative16Oracle.ExecuteSequence( Words( reference ), Words( subject ), utf, 0, ucp: ucp );
							Assert.True( expected.Kind is "M" or "N" );
							Assert.Equal( expected.Captures, Spans( compiled.Match( subject.AsMemory() ).Match ) );
						}
						Assert.Equal( restricted, options.CaselessRestricted );
					}
				}
			}
		}
	}

	[Theory]
	[InlineData( @"(*CASELESS_RESTRICT)(*UTF16)(?i)\G(?-r:(k))\z", "K" )]
	[InlineData( @"(*NOTEMPTY)(*UTF16)\G(?:(a)\KX|(ab))\z", "ab" )]
	[InlineData( @"(*NOTEMPTY_ATSTART)(a*?)", "aa" )]
	public void PrefixPoliciesKeepExactWorkCancellationAndReuse( string source, string subject ) {
		var work = 0;
		var options = new PcreWordOptions { WorkObserver = step => work = step };
		var observed = Compile( source, options ).Match( subject.AsMemory() );
		Assert.True( observed.IsSuccess ); Assert.NotNull( observed.Match );
		var exact = Compile( source, options with { WorkObserver = null, MatchWorkLimit = work } ).Match( subject.AsMemory() );
		Assert.True( exact.IsSuccess ); Assert.Equal( Spans( observed.Match ), Spans( exact.Match ) );
		Assert.Equal( PcreWordDiagnosticCode.MatchWorkLimitExceeded,
			Compile( source, options with { WorkObserver = null, MatchWorkLimit = work - 1 } ).Match( subject.AsMemory() ).Diagnostic?.Code );
		for ( var stop = 1; stop <= work; stop++ ) {
			using var cancellation = new CancellationTokenSource(); var cancelAt = stop;
			var compiled = Compile( source, options with { WorkObserver = step => { if ( step == cancelAt ) { cancellation.Cancel(); } } } );
			Assert.Throws<OperationCanceledException>( () => compiled.Match( subject.AsMemory(), cancellationToken: cancellation.Token ) );
			Assert.Equal( Spans( observed.Match ), Spans( compiled.Match( subject.AsMemory() ).Match ) );
		}
	}

	[Fact]
	public async Task OwnedPolicyNamesMarksAndViewsSurviveConcurrentReuse() {
		const string pattern = @"(*CASELESS_RESTRICT)(*NOTEMPTY)(*UTF16)\G(?i)(?<x>k*?)\z(*MARK:done)";
		var source = String.Concat( "\ud800", pattern, "\udfff" ).ToCharArray();
		var options = new PcreWordOptions { Policy = new() { NotEmptyAtStart = true } };
		var result = PcreWordSequenceCompiler.CompileSequence( source.AsMemory( 1, pattern.Length ), options );
		Assert.True( result.IsSuccess ); var compiled = result.Pattern!;
		Array.Fill( source, 'z' );
		var subject = "\ud800_KK_\udfff".ToCharArray();
		var saved = compiled.Match( subject.AsMemory( 2, 2 ) ).Match;
		Assert.NotNull( saved ); Assert.Equal( "0:2,0:2", Spans( saved ) ); Assert.Equal( "done", saved.MarkName );
		Array.Fill( subject, 'z' );
		var results = await Task.WhenAll( Enumerable.Range( 0, 32 ).Select( index => Task.Run( () =>
			compiled.Match( ( index % 2 == 0 ? "kK" : index % 4 == 1 ? "K" : "" ).AsMemory() ) ) ) );
		for ( var index = 0; index < results.Length; index++ ) {
			Assert.True( results[index].IsSuccess ); Assert.Equal( index % 2 == 0, results[index].Match is not null );
		}
		Assert.Equal( new PcreWordCapture( 0, 2 ), saved.GetCapture( "x" ) ); Assert.Equal( "done", saved.MarkName );
		Assert.False( options.Utf16 ); Assert.False( options.CaselessRestricted ); Assert.False( options.Policy.NotEmpty );
		Assert.True( options.Policy.NotEmptyAtStart );
	}

	[Theory]
	[InlineData( @"(*UTF)(*CASELESS_RESTRICT)(?i)\G(?-r:(k))\z", "K" )]
	[InlineData( @"(*NOTEMPTY)(*UTF)\G(.*?)\z", "😀é" )]
	[InlineData( @"(*UTF)(*NOTEMPTY_ATSTART)\G(?:(a)\KX|(a😀))\z", "a😀" )]
	public void SharedPrefixesKeepIndependentCaptureCoordinates( string source, string subject ) {
		var bytes = Encoding.UTF8.GetBytes( subject );
		var bytePattern = PcreByteCompiler.Compile( Encoding.UTF8.GetBytes( source ) );
		Assert.True( bytePattern.IsSuccess );
		var byteMatch = bytePattern.Pattern!.Match( bytes );
		var wordMatch = Compile( source, new() ).Match( subject.AsMemory() );
		Assert.True( byteMatch.IsSuccess ); Assert.True( wordMatch.IsSuccess );
		Assert.NotNull( byteMatch.Match ); Assert.NotNull( wordMatch.Match );
		var byteSpans = String.Join( ",", byteMatch.Match.Captures.Select( capture => capture is { } value
			? FormattableString.Invariant( $"{value.ByteIndex}:{value.ByteLength}" ) : "-" ) );
		var positions = new PcreDualWidthCoordinates( bytes, subject );
		Assert.Equal( positions.ByteCaptures( byteSpans ), positions.WordCaptures( Spans( wordMatch.Match ) ) );
	}

	private static PcreCompiledWordPattern Compile( string source, PcreWordOptions options ) {
		var result = PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), options );
		Assert.True( result.IsSuccess, String.Concat( source, ": ", result.Diagnostic ) ); return result.Pattern!;
	}

	private static void CompareNative( string source, string subject, bool utf, bool ucp = false, bool allDefaults = true, bool? effectiveUtf = null ) {
		foreach ( var defaults in allDefaults ? new[] { 0, 1, 2, 4, 8, 16, 32, 63 } : new[] { 0 } ) {
			var compiled = PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), new() {
				Utf16 = utf, Ucp = ucp, Policy = PcreMatchPolicyConsumer.Policy( defaults )
			} );
			Assert.True( compiled.IsSuccess, String.Concat( source, ": ", compiled.Diagnostic ) );
			for ( var start = 0; start <= subject.Length; start++ ) {
				if ( ( effectiveUtf ?? utf ) && start < subject.Length && Char.IsLowSurrogate( subject[start] ) ) { continue; }
				var native = PcreNative16Oracle.ExecuteSequencePolicies( Words( source ), Words( subject ), utf, (uint)start, defaults, ucp );
				for ( var mask = 0; mask < native.Length; mask++ ) {
					var expected = native[mask];
					Assert.True( expected.Kind is "M" or "N", $"Native {source} {start}/{defaults}/{mask}: {expected}" );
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
