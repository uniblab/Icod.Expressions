using System.Globalization;
using System.Text;
using Icod.Expressions.PackageSmoke;
using Icod.Expressions.Pcre;
using Xunit;

namespace Icod.Expressions.Tests.Pcre;

public sealed class PcreWordAnyXucTests {
	[Theory]
	[InlineData( @"(\p{Any})", "😀" )]
	[InlineData( @"(\P{Any})", "a" )]
	[InlineData( @"(\p{Xuc})", "a@😀" )]
	[InlineData( @"(\P{Xuc})", "$Az" )]
	[InlineData( @"([\p{Any}a])", "😀" )]
	[InlineData( @"([^\p{Xuc}a])", "@b" )]
	public void OrdinaryPropertiesAgreeWithNative( string source, string subject ) {
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var ucp in new[] { false, true } ) { CompareNative( source, subject, utf, ucp ); }
		}
	}

	public static IEnumerable<object[]> BoundaryCases() {
		var forms = new[] { @"\p{Any}", @"\P{Any}", @"\p{^Any}", @"\P{^Any}",
			@"[\p{Any}]", @"[^\P{Any}]", @"[^\p{Any}]", @"[\P{Any}a]",
			@"\p{Xuc}", @"\P{Xuc}", @"\p{^Xuc}", @"\P{^Xuc}",
			@"[\p{Xuc}]", @"[^\P{Xuc}]", @"[^\p{Xuc}]", @"[\P{Xuc}a]", @"\p{XUC}", @"[\p{XUC}]" };
		const string subject = "\0\u001f #$%?@A_\u0060az\u007f\u0080\u009f\u00a0é\ud7ff😀\ue000\uffff";
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var ucp in new[] { false, true } ) {
				foreach ( var dispatch in new[] { "", "(*NO_JIT)" } ) {
					foreach ( var atom in forms ) { yield return new object[] { String.Concat( dispatch, "(", atom, ")" ), subject, utf, ucp }; }
				}
			}
		}
	}

	[Theory]
	[MemberData( nameof( BoundaryCases ) )]
	public void PropertyBoundariesAndOrdinaryClassesAgreeWithNative( string source, string subject, bool utf, bool ucp ) =>
		CompareNative( source, subject, utf, ucp, requireNoJit: source.StartsWith( "(*NO_JIT)", StringComparison.Ordinal ) );

	public static IEnumerable<object[]> FlowCases() {
		var bodies = new (string Source, string Subject)[] {
			(@"(\p{Any}*)", "😀a"), (@"(\p{Xuc}+)", "A@😀"), (@"(\P{Any}*)", "ab"), (@"(\P{Xuc}*?)@", "Ab@"),
			(@"(\p{Any}{0,2}?)a", "😀a"), (@"(\p{Xuc}{0,2})x", "@😀x"), (@"(\p{Any}*+)a", "ba"),
			(@"(\P{Any}{0})a", "a"), (@"(\p{Any})\1", "aa"), (@"(?<x>\p{Xuc})\k<x>", "éé"),
			(@"(?<=\p{Any})(\p{Xuc})", "😀@"), (@"(?=(\p{Any}))\p{Any}", "😀"),
			(@"(?=(\p{Any}\K))\p{Xuc}?", "😀"), (@"(?(DEFINE)(?<x>\p{Any}))(?&x)(\p{Xuc})", "a@"),
			(@"\p{Any}*?(*ACCEPT)", "ba"), (@"[\p{Any}a]*?(*ACCEPT)", "ba"), (@"[^\P{Any}]*?(*ACCEPT)", "ba"),
			(@"(\p{Any}*?)(*ACCEPT:N)", "ba"), (@"\p{Any}*?(*PRUNE)(*ACCEPT)", "ba"),
			(@"\p{Xuc}*?(*ACCEPT)", "@a"), (@"\P{Any}*?(*ACCEPT)", "ba"),
			(@"(*CRLF)(\p{Any})", "\r\n"), (@"(*ANYCRLF)(\P{Xuc})", "\r\na"),
			(@"(?i)(\p{Xuc})", "KK"), (@"(*CASELESS_RESTRICT)(?i)([^\p{Xuc}])", "KK"),
			(@"(?[[\p{Any}] - [a]])", "ab"), (@"(?[\p{Xuc} & ![a]])", "a@"),
			(@"a\p{Any}?(*SKIP:missing)X|(?<x>\p{Xuc})", "a@"), (@"(*MARK:N)\p{Xuc}\K", "@"),
			(@"(*COMMIT)(\p{Xuc})", "a@")
		};
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var ucp in new[] { false, true } ) {
				foreach ( var prefix in new[] { "", "(*NO_JIT)", "(*NO_START_OPT)", "(*NO_DOTSTAR_ANCHOR)", "(*UTF16)(*NO_AUTO_POSSESS)" } ) {
					foreach ( var body in bodies ) { yield return new object[] { String.Concat( prefix, body.Source ), body.Subject, utf, ucp,
						utf || prefix.Contains( "(*UTF16)", StringComparison.Ordinal ), prefix.Contains( "(*NO_JIT)", StringComparison.Ordinal ) }; }
				}
			}
		}
	}

	[Theory]
	[MemberData( nameof( FlowCases ) )]
	public void PropertiesInControlFlowAgreeWithNative( string source, string subject, bool utf, bool ucp, bool strict, bool noJit ) =>
		CompareNative( source, subject, utf, ucp, effectiveUtf: strict, requireNoJit: noJit, allowLookaroundBackslashK: true );

	[Theory]
	[InlineData( "Any", false )]
	[InlineData( "Any", true )]
	[InlineData( "Xuc", false )]
	[InlineData( "Xuc", true )]
	public void EveryRawCodeUnitHasNativePositiveAndNegativeMembership( string property, bool ucp ) {
		foreach ( var negated in new[] { false, true } ) {
			var atom = String.Concat( @"\", negated ? "P{" : "p{", property, "}" );
			foreach ( var form in new[] { atom, String.Concat( "(?[", atom, "])" ) } ) {
				var source = String.Concat( @"\G(", form, ")" );
				var result = PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), new() { Ucp = ucp, Policy = new() { Anchored = true } } );
				Assert.True( result.IsSuccess );
				for ( var first = 0; first <= 0xffff; first += 4096 ) {
					var subject = Enumerable.Range( first, 4096 ).Select( unit => (char)unit ).ToArray();
					var native = PcreNative16Oracle.ExecuteSequenceStarts( Words( source ), subject.Select( unit => (ushort)unit ).ToArray(), false, defaults: 1, ucp: ucp );
					for ( var start = 0; start <= subject.Length; start++ ) {
						var expected = native[start]; Assert.True( expected.Kind is "M" or "N", expected.ToString() );
						var actual = result.Pattern!.Match( subject.AsMemory(), start ); Assert.True( actual.IsSuccess );
						Assert.True( expected.Captures == Spans( actual.Match ) && ( expected.Kind == "M" ) == ( actual.Match is not null ),
							FormattableString.Invariant( $"{property}/{negated}/{ucp}/{first + start:X4}: {expected.Captures} vs {Spans( actual.Match )}" ) );
					}
				}
			}
		}
	}

	[Fact]
	public void BatchedNativeStartsRetainTheExistingSingleCallProtocol() {
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var defaults in new[] { 0, 1, 2, 4 } ) {
				foreach ( var mask in new[] { 0, 1, 2, 8 } ) {
					const string source = @"\G(\p{Any})"; const string subject = "😀@\0";
					var batch = PcreNative16Oracle.ExecuteSequenceStarts( Words( source ), Words( subject ), utf, defaults, mask );
					for ( var start = 0; start <= subject.Length; start++ ) {
						var single = PcreNative16Oracle.ExecuteSequence( Words( source ), Words( subject ), utf, (uint)start, defaults, mask );
						var actual = batch[start];
						Assert.Equal( (single.Kind, single.ErrorCode, single.ErrorOffset, single.Captures, single.Mark, single.Names, single.Options),
							(actual.Kind, actual.ErrorCode, actual.ErrorOffset, actual.Captures, actual.Mark, actual.Names, actual.Options) );
					}
				}
			}
		}
	}

	[Theory]
	[InlineData( @"\p{Any}" )]
	[InlineData( @"\p{Xuc}" )]
	public void FullSourceValidationAndAdmissionPriorityRetainOriginalOffsets( string property ) {
		var header = String.Concat( "(*UTF16)", property );
		foreach ( var suffix in new[] { "\ud800(", "(?#\udfff)", "\\Q\ud800\\E", "(?:\ud800){0}", "(?(DEFINE)(?<x>\udfff))", "(*ACCEPT)\ud800" } ) {
			var source = String.Concat( header, suffix ); var offset = source.IndexOfAny( ['\ud800', '\udfff'] );
			var native = PcreNative16Oracle.ExecuteSequence( Words( source ), [], false, 0 );
			Assert.Equal( "E", native.Kind ); Assert.Equal( offset, (int)native.ErrorOffset );
			var actual = PcreWordSequenceCompiler.CompileSequence( source.AsMemory() );
			Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidUtf16Pattern, offset ), actual.Diagnostic );
		}
		var invalid = String.Concat( header, "\ud800" ).AsMemory();
		Assert.Equal( PcreWordDiagnosticCode.InvalidWorkLimit,
			PcreWordSequenceCompiler.CompileSequence( invalid, new() { MatchWorkLimit = 0, MaxPatternLength = 0 } ).Diagnostic?.Code );
		Assert.Equal( PcreWordDiagnosticCode.PatternLengthLimitExceeded,
			PcreWordSequenceCompiler.CompileSequence( invalid, new() { MaxPatternLength = 0 } ).Diagnostic?.Code );
		using var cancellation = new CancellationTokenSource(); cancellation.Cancel();
		Assert.Throws<OperationCanceledException>( () => PcreWordSequenceCompiler.CompileSequence( invalid, cancellationToken: cancellation.Token ) );
		var syntax = PcreWordSequenceCompiler.CompileSequence( String.Concat( header, "😀\\" ).AsMemory() );
		Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidSyntax, header.Length + 2 ), syntax.Diagnostic );
	}

	[Fact]
	public void StrictSubjectWindowsAndCallerBoundariesStayNative() {
		foreach ( var (body, subject, start, invalid) in new[] {
			(@"(\p{Any})", "\ud800a", 1, -1), (@"\b(\p{Xuc})", "\ud800@", 1, 0),
			(@"(?<=\p{Any})\p{Xuc}", "\ud800@", 1, 0), (@"(?<=\p{Any})\p{Xuc}", "\ud800a@", 2, -1),
			(@"(\P{Xuc})", "a\udfff", 0, 1)
		} ) {
			var source = String.Concat( "(*UTF16)", body );
			var expected = PcreNative16Oracle.ExecuteSequence( Words( source ), Words( subject ), false, (uint)start );
			var actual = Compile( source, new() ).Match( subject.AsMemory(), start );
			if ( invalid >= 0 ) {
				Assert.Equal( "X", expected.Kind ); Assert.InRange( expected.ErrorCode, -26, -24 );
				Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidUtf16Subject, invalid ), actual.Diagnostic );
			} else { Assert.True( expected.Kind is "M" or "N" ); Assert.True( actual.IsSuccess ); Assert.Equal( expected.Captures, Spans( actual.Match ) ); }
		}
		var strict = Compile( @"(*UTF16)(\p{Any})", new() );
		foreach ( var offset in new[] { -1, 1, 3 } ) { Assert.Equal( PcreWordDiagnosticCode.InvalidStartOffset, strict.Match( "😀".AsMemory(), offset ).Diagnostic?.Code ); }
		Assert.Equal( "0:2,0:2", Spans( strict.Match( "\ud800😀\udfff".AsMemory( 1, 2 ) ).Match ) );
	}

	[Theory]
	[InlineData( @"(\p{Any}+?)\p{Xuc}", "a@" )]
	[InlineData( @"(*NO_AUTO_POSSESS)(?=(\p{Any}\K))\p{Xuc}?", "😀" )]
	[InlineData( @"\p{Any}*?z", "abz" )]
	public void PropertyRetriesHaveExactWorkCancellationAndReuse( string source, string subject ) {
		foreach ( var utf in new[] { false, true } ) {
			var work = 0; var trace = new List<int>(); var policy = new PcreMatchPolicy { NotEmpty = true };
			var options = new PcreWordOptions { Utf16 = utf, AllowLookaroundBackslashK = true,
				WorkObserver = step => { work = step; trace.Add( step ); } };
			var observed = Compile( source, options ).Match( subject.AsMemory(), policy ); Assert.True( observed.IsSuccess );
			Assert.NotNull( observed.Match ); Assert.Equal( Enumerable.Range( 1, work ), trace );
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
				var reused = compiled.Match( subject.AsMemory(), policy ); Assert.True( reused.IsSuccess );
				Assert.Equal( Spans( observed.Match ), Spans( reused.Match ) );
			}
		}
	}

	[Fact]
	public async Task OwnedPropertiesNamesAndSignedRangesSurviveConcurrentReuse() {
		const string pattern = @"(*UTF16)(*NO_AUTO_POSSESS)(*MARK:N)(?=(?<x>\p{Any}\K))\p{Xuc}?";
		var source = String.Concat( "\ud800", pattern, "\udfff" ).ToCharArray();
		var options = new PcreWordOptions { AllowLookaroundBackslashK = true, Policy = new() { NotEmpty = true } };
		var compiledResult = PcreWordSequenceCompiler.CompileSequence( source.AsMemory( 1, pattern.Length ), options );
		Assert.True( compiledResult.IsSuccess ); var compiled = compiledResult.Pattern!; Array.Fill( source, 'z' );
		var subject = "\ud800😀\udfff".ToCharArray(); var saved = compiled.Match( subject.AsMemory( 1, 2 ) ).Match;
		Assert.NotNull( saved ); Array.Fill( subject, 'z' );
		var results = await Task.WhenAll( Enumerable.Range( 0, 32 ).Select( index => Task.Run( () => compiled.Match( ( index % 2 == 0 ? "😀" : "@" ).AsMemory() ) ) ) );
		for ( var index = 0; index < results.Length; index++ ) {
			Assert.True( results[index].IsSuccess ); var match = results[index].Match; Assert.NotNull( match );
			var width = index % 2 == 0 ? 2 : 1;
			Assert.Equal( FormattableString.Invariant( $"{width}:{-width},0:{width}" ), Spans( match ) ); Assert.Equal( "N", match.MarkName );
		}
		Assert.Equal( "2:-2,0:2", Spans( saved ) ); Assert.Equal( "N", saved.MarkName );
		Assert.Equal( new PcreWordCapture( 0, 2 ), saved.GetCapture( "x" ) ); Assert.False( options.Utf16 );
	}

	[Theory]
	[InlineData( @"(*UTF)(\p{Any})\K(?<x>\p{Xuc})", "é😀", false )]
	[InlineData( @"(*UTF)(*NO_AUTO_POSSESS)(?=(\p{Any}\K))\p{Xuc}?", "😀", true )]
	public void PropertyCapturesHaveIndependentByteAndWordCoordinates( string source, string subject, bool notEmpty ) {
		var bytes = Encoding.UTF8.GetBytes( subject ); var policy = new PcreMatchPolicy { NotEmpty = notEmpty };
		var bytePattern = PcreByteCompiler.Compile( Encoding.UTF8.GetBytes( source ), new() { AllowLookaroundBackslashK = true } );
		Assert.True( bytePattern.IsSuccess ); var byteMatch = bytePattern.Pattern!.Match( bytes, policy );
		var wordMatch = Compile( source, new() { AllowLookaroundBackslashK = true } ).Match( subject.AsMemory(), policy );
		Assert.True( byteMatch.IsSuccess ); Assert.True( wordMatch.IsSuccess ); Assert.NotNull( byteMatch.Match ); Assert.NotNull( wordMatch.Match );
		var byteSpans = String.Join( ",", byteMatch.Match.Captures.Select( capture => capture is { } value
			? FormattableString.Invariant( $"{value.ByteIndex}:{value.ByteLength}" ) : "-" ) );
		var coordinates = new PcreDualWidthCoordinates( bytes, subject );
		Assert.Equal( coordinates.ByteCaptures( byteSpans ), coordinates.WordCaptures( Spans( wordMatch.Match ) ) );
	}

	[Fact]
	public void PropertyAdmissionRetainsSourceClassAndExecutionBounds() {
		Assert.True( CompileResult( String.Concat( "[\\p{Any}", new string( 'a', 63 ), "]" ) ).IsSuccess );
		Assert.Equal( PcreWordDiagnosticCode.UnsupportedSyntax,
			CompileResult( String.Concat( "[\\p{Any}", new string( 'a', 64 ), "]" ) ).Diagnostic?.Code );
		foreach ( var source in new[] { @"\p{Any}{65}", @"\p{Xuc}{65}", @"(*LIMIT_MATCH=1000000)\C", @"(*UTF)\C", "(*TURKISH_CASING)a",
			@"(*LIMIT_DEPTH=1000)\p{Any}", @"(*LIMIT_HEAP=1000)\p{Xuc}", @"(*COMMIT:N)(?=a).",
			@"\A(?(DEFINE)(?<x>(a)(*ACCEPT:N)b))(?&x(2))\2" } ) {
			Assert.Equal( PcreWordDiagnosticCode.UnsupportedSyntax, CompileResult( source ).Diagnostic?.Code );
		}
		var exact = String.Concat( @"\p{Any}", new string( 'a', 4089 ) );
		Assert.True( CompileResult( exact ).IsSuccess ); Assert.Equal( PcreWordDiagnosticCode.PatternLengthLimitExceeded, CompileResult( String.Concat( exact, "a" ) ).Diagnostic?.Code );
		var literal = PcreWordLiteralCompiler.CompileLiteral( @"\p{Any}".AsMemory() ); Assert.True( literal.IsSuccess );
		Assert.Equal( "0:7", Spans( literal.Pattern!.Match( @"\p{Any}".AsMemory() ).Match ) );
	}

	private static PcreWordCompileResult CompileResult( string source ) => PcreWordSequenceCompiler.CompileSequence( source.AsMemory() );
	private static PcreCompiledWordPattern Compile( string source, PcreWordOptions options ) {
		var result = PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), options );
		Assert.True( result.IsSuccess, String.Concat( source, ": ", result.Diagnostic ) ); return result.Pattern!;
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
