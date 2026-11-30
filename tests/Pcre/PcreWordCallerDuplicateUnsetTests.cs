using System.Globalization;
using System.Text;
using Icod.Expressions.PackageSmoke;
using Icod.Expressions.Pcre;
using Xunit;

namespace Icod.Expressions.Tests.Pcre;

public sealed class PcreWordCallerDuplicateUnsetTests {
	[Theory]
	[InlineData( "(?<x>a)|(?<x>b)", "b", 1 )]
	[InlineData( "(a)?\\1", "", 2 )]
	[InlineData( "(?<x>a)?(?<x>b)?\\k<x>", "", 3 )]
	[InlineData( "(?J)(?<x>a)|(?<x>b)", "b", 1 )]
	public void CallerNameAndUnsetDefaultsAgreeWithNative( string source, string subject, int flags ) =>
		CompareNative( source, subject, Options( flags ) );

	[Theory]
	[InlineData( 1 )]
	[InlineData( 2 )]
	[InlineData( 3 )]
	public void LiteralEntryRejectsNativeNameAndUnsetFlags( int flags ) {
		foreach ( var utf in new[] { false, true } ) {
			var options = Options( flags ) with { Utf16 = utf };
			var native = PcreNative16Oracle.ExecuteLiteral( Words( "a" ), [], utf, 0,
				duplicateNames: options.DuplicateNames, matchUnsetBackreference: options.MatchUnsetBackreference );
			Assert.Equal( "E", native.Kind ); Assert.Equal( 192, native.ErrorCode ); Assert.Equal( 0u, native.ErrorOffset );
			Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidSyntax, 0 ), PcreWordLiteralCompiler.CompileLiteral( "a".AsMemory(), options ).Diagnostic );
		}
	}

	public static IEnumerable<object[]> BoundaryCases() {
		foreach ( var newline in new[] { "(*LF)", "(*CR)", "(*NUL)", "(*CRLF)", "(*ANYCRLF)", "(*ANY)" } ) {
			foreach ( var utf in new[] { false, true } ) {
				foreach ( var ucp in new[] { false, true } ) {
					foreach ( var flags in Enumerable.Range( 0, 4 ) ) {
						foreach ( var prefix in new[] { "", "(*NO_JIT)" } ) {
							var body = ( flags & 1 ) != 0 ? @"(?<x>.)?(?<x>.)?\k<x>" : @"(?<x>.)?(?<y>.)?\k<x>";
							yield return new object[] { String.Concat( newline, prefix, body ), String.Concat( "\0a\r\n\n\u0085\u2028\u2029😀z", utf ? "" : "\ud800_\udfff" ), utf, ucp, flags, prefix.Length > 0 };
						}
					}
				}
			}
		}
	}

	[Theory]
	[MemberData( nameof( BoundaryCases ) )]
	public void NameAndUnsetDefaultsPreserveNativeWidthAndNewlineBoundaries( string source, string subject, bool utf, bool ucp, int flags, bool noJit ) =>
		CompareNative( source, subject, Options( flags ) with { Utf16 = utf, Ucp = ucp }, noJit: noJit );

	public static IEnumerable<object[]> DuplicateCases() {
		var bodies = new (string Source, string Subject)[] {
			(@"(?<x>a)|(?<x>b)", "ab"), (@"(?<x>a)(?<x>b)\k<x>", "abaabb"),
			(@"(?<x>)(?<x>b)\k<x>", "b"), (@"(?<x>a)?(?<x>b)?\k<x>", "bb"),
			(@"(?:(?<x>a)|(?<x>b))+\k<x>", "abaabb"), (@"(?:(?<x>a)c|a(?<x>b))\k<x>", "abb"),
			(@"(?:(?>(?<x>a))c|a(?<x>b))\k<x>", "abb"), (@"(?=(?<x>a))(?<x>a)\k<x>", "aa"),
			(@"(?!(?<x>a)c)(?<x>a)\k<x>", "aa"), (@"(?*(?<x>a+))(?<x>a+)\k<x>", "aaaa"),
			(@"(?<=(?<x>a))(?<x>b)\k<x>", "aba"), (@"(?|(?<x>a)|(?<x>b))\k<x>", "bb"),
			(@"(?|(a)(?<x>b)|(?<x>c)(d))\k<x>", "cddcdc"), (@"(?<x>a)?(?<x>b)?(?(x)c|d)", "acbcdd"),
			(@"(?^)(?<x>a)|(?<x>b)", "ab"), (@"(?-J:(?<x>a))(?<x>b)\k<x>", "aba"),
			(@"(?J:(?<x>a)|(?<x>b))\k<x>", "bb"), (@"(?J)(?<x>a)(?-J)\k<x>", "aa"),
			(@"(?<x>a)(?<X>b)\k<x>\k<X>", "abab"), (@"(?<x>k)(?<x>a)(?i:\k<x>)", "kaK"),
			(@"(?(DEFINE)(?<part>(?<x>a)|(?<x>b)))(?&part)\k<x>", "aba"),
			(@"(?<x>a)(*MARK:N)(?<x>b)\k<x>", "aba"),
			(@"(?:(?<x>a)(*PRUNE)X|(?<x>b))\k<x>", "abb"),
			(@"(?<x>a)(?<x>b)(*ACCEPT:N)", "ab"),
			(@"(*UTF16)(?<x>😀)|(?<x>a)", "😀a"),
			(@"(*NO_AUTO_POSSESS)(?=(?<x>.\K))(?<x>.)?", "😀")
		};
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var unset in new[] { false, true } ) {
				foreach ( var prefix in new[] { "", "(*NO_JIT)", "(*NO_START_OPT)", "(*NO_DOTSTAR_ANCHOR)" } ) {
					foreach ( var body in bodies ) { yield return new object[] { String.Concat( prefix, body.Source ), body.Subject, utf, unset,
						utf || body.Source.Contains( "(*UTF16)", StringComparison.Ordinal ), prefix == "(*NO_JIT)" }; }
				}
			}
		}
	}

	[Theory]
	[MemberData( nameof( DuplicateCases ) )]
	public void DuplicateNamesRetainNativeScopesMetadataAndCaptureTransactions( string source, string subject, bool utf, bool unset, bool strict, bool noJit ) =>
		CompareNative( source, subject, new() { Utf16 = utf, DuplicateNames = true, MatchUnsetBackreference = unset, AllowLookaroundBackslashK = true }, strict, noJit );

	public static IEnumerable<object[]> UnsetCases() {
		var bodies = new (string Source, string Subject)[] {
			(@"(a)?\1", "baab"), (@"(a)*\1", "aa"), (@"(a)?\1?", "ab"), (@"(a)?\1*", "ab"),
			(@"(a)?\1+", "ab"), (@"(a)?\1{1,2}", "aab"), (@"(a)?\1+?", "ab"), (@"(a)?\1++", "aab"),
			(@"\1(a)", "a"), (@"(?<x>a)?\k<x>", "aa"), (@"(?<x>.)?\k<x>", "😀a"),
			(@"(?<x>a)?\k<x>(?(x)b|c)", "caab"), (@"(?<x>a)?\k<x>(*MARK:N)b", "bab"),
			(@"(?=(a)?)\1", "ab"), (@"(?!(a)b)\1c", "ac"), (@"(?*(a)?)\1", "ab"),
			(@"(?<=(a)?)\1b", "bab"), (@"(?>(a)?)\1", "aa"),
			(@"(?(DEFINE)(?<part>(?<x>a)?\k<x>))(?&part)", "aa"),
			(@"(?(DEFINE)(?<part>(a)?\2))(?&part){1,2}", "aa"),
			(@"(?<x>a(?&x)?b)\k<x>", "abab"),
			(@"(?<x>a)?\k<x>(*PRUNE)b", "bab"), (@"(?<x>a)?\k<x>(*COMMIT)c", "abac"),
			(@"(?<x>a)?\k<x>(*ACCEPT:N)", "ba"),
			(@"(*UTF16)(?<x>😀)?\k<x>", "😀😀"),
			(@"(*NO_AUTO_POSSESS)(?=(?<x>.\K))\k<x>?", "😀")
		};
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var flags in Enumerable.Range( 0, 4 ) ) {
				foreach ( var prefix in new[] { "", "(*NO_JIT)", "(*NO_START_OPT)", "(*NO_AUTO_POSSESS)" } ) {
					foreach ( var body in bodies ) { yield return new object[] { String.Concat( prefix, body.Source ), body.Subject, utf, flags,
						utf || body.Source.Contains( "(*UTF16)", StringComparison.Ordinal ), prefix == "(*NO_JIT)" }; }
				}
			}
		}
	}

	[Theory]
	[MemberData( nameof( UnsetCases ) )]
	public void UnsetReferencesPreserveParticipationAndNativeRetryRules( string source, string subject, bool utf, int flags, bool strict, bool noJit ) =>
		CompareNative( source, subject, Options( flags ) with { Utf16 = utf, AllowLookaroundBackslashK = true }, strict, noJit );

	public static IEnumerable<object[]> NameSpellingCases() {
		foreach ( var declaration in new[] { "(?<x>{0})", "(?'x'{0})", "(?P<x>{0})" } ) {
			foreach ( var reference in new[] { @"\k<x>", @"\k'x'", @"\k{x}", @"\g{x}", "(?P=x)" } ) {
				foreach ( var utf in new[] { false, true } ) {
					foreach ( var unset in new[] { false, true } ) {
						foreach ( var prefix in new[] { "", "(*NO_JIT)" } ) {
							yield return new object[] { String.Concat( prefix, "^(?:", String.Format( CultureInfo.InvariantCulture, declaration, "a" ), "|",
								String.Format( CultureInfo.InvariantCulture, declaration, "b" ), ")", reference, "$" ), utf, unset, prefix.Length > 0 };
						}
					}
				}
			}
		}
	}

	[Theory]
	[MemberData( nameof( NameSpellingCases ) )]
	public void EveryNameAndReferenceSpellingUsesTheParticipatingSlot( string source, bool utf, bool unset, bool noJit ) =>
		CompareNative( source, "bb", new() { Utf16 = utf, DuplicateNames = true, MatchUnsetBackreference = unset }, noJit: noJit );

	public static IEnumerable<object[]> CombinedCases() {
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var flags in Enumerable.Range( 0, 256 ) ) {
				foreach ( var noJit in new[] { false, true } ) { yield return new object[] { utf, flags, noJit }; }
			}
		}
	}

	[Theory]
	[MemberData( nameof( CombinedCases ) )]
	public void AllEightCallerFlagsComposeWithoutChangingTheirRoles( bool utf, int flags, bool noJit ) =>
		CompareNative( String.Concat( noJit ? "(*NO_JIT)" : "", @"(?<x> ^ [ a \t] $ ) | ( . + ? ) | \k<x>" ), " \na\n😀", Options( flags ) with {
			Utf16 = utf, DotAll = ( flags & 4 ) != 0, Multiline = ( flags & 8 ) != 0, NoAutoCapture = ( flags & 16 ) != 0,
			Ungreedy = ( flags & 32 ) != 0, Extended = ( flags & 64 ) != 0, ExtendedMore = ( flags & 128 ) != 0
		}, noJit: noJit );

	public static IEnumerable<object[]> UnicodeNameCases() {
		foreach ( var (source, subject) in new[] {
			("(*UTF16)(?<字>é)|(?<字>😀)", "é😀"), ("(*UTF16)(?<𐐀>a)|(?<𐐀>b)", "ab"),
			("(*UTF16)(?<𐐀>a)(?<\uf900>b)(?<𐐀>c)(?<\uf900>d)", "abcd"),
			(@"(*UTF16)(?<字>😀)?(?<字>a)?\k<字>", "😀😀a")
		} ) {
			foreach ( var utf in new[] { false, true } ) {
				foreach ( var unset in new[] { false, true } ) {
					foreach ( var prefix in new[] { "", "(*NO_JIT)" } ) { yield return new object[] { String.Concat( prefix, source ), subject, utf, unset, prefix.Length > 0 }; }
				}
			}
		}
	}

	[Theory]
	[MemberData( nameof( UnicodeNameCases ) )]
	public void SourceSelectedUtfKeepsUnicodeNamesAndNativeTableOrder( string source, string subject, bool utf, bool unset, bool noJit ) =>
		CompareNative( source, subject, new() { Utf16 = utf, DuplicateNames = true, MatchUnsetBackreference = unset }, true, noJit );

	[Fact]
	public void MetadataLookupPreservesDeclarationOrderAndEmptyParticipation() {
		const string source = @"(?|(a)(?<x>b)|(?<x>c)(d))\k<x>";
		var pattern = Compile( source, new() { DuplicateNames = true, MatchUnsetBackreference = true } );
		Assert.Equal( 2, pattern.CaptureInfo.CaptureCount ); Assert.Equal( new[] { "x" }, pattern.CaptureInfo.Names );
		Assert.Equal( new[] { 1, 2 }, pattern.CaptureInfo.GetGroupNumbers( "x" ) ); Assert.Equal( new[] { 2, 1 }, pattern.CaptureInfo.GetLookupGroupNumbers( "x" ) );
		var native = PcreNative16Oracle.ExecuteSequence( Words( source ), Words( "cdd" ), false, 0, duplicateNames: true, matchUnsetBackreference: true );
		Assert.Equal( NativeNames( pattern.CaptureInfo ), native.Names );
		var match = pattern.Match( "cdd".AsMemory() ).Match; Assert.NotNull( match ); Assert.Equal( native.Captures, Spans( match ) );
		Assert.Equal( new PcreWordCapture( 1, 1 ), match.GetCapture( "x" ) );
		var empty = Compile( @"(?<x>)(?<x>b)\k<x>", new() { DuplicateNames = true, MatchUnsetBackreference = true } ).Match( "b".AsMemory() ).Match;
		Assert.NotNull( empty ); Assert.Equal( new PcreWordCapture( 0, 0 ), empty.GetCapture( "x" ) );
		var unset = Compile( @"(?<x>a)?\k<x>(?(x)b|c)", new() { MatchUnsetBackreference = true } ).Match( "c".AsMemory() ).Match;
		Assert.NotNull( unset ); Assert.Null( unset.GetCapture( "x" ) ); Assert.Equal( "0:1,-", Spans( unset ) );
	}

	[Fact]
	public void ManagedOrdinalNamesRemainSeparateFromNativeStorageByteOrder() {
		Assert.True( BitConverter.IsLittleEndian ); // The six qualified native hosts use this ABI.
		const string source = "(*UTF16)(?<𐐀>a)(?<\uf900>b)(?<𐐀>c)(?<\uf900>d)";
		var pattern = Compile( source, new() { DuplicateNames = true, MatchUnsetBackreference = true } );
		Assert.Equal( new[] { "𐐀", "\uf900" }, pattern.CaptureInfo.Names );
		var native = PcreNative16Oracle.ExecuteSequence( Words( source ), Words( "abcd" ), false, 0, duplicateNames: true, matchUnsetBackreference: true );
		Assert.Equal( "F900=2;F900=4;D801DC00=1;D801DC00=3", native.Names );
		Assert.Equal( NativeNames( pattern.CaptureInfo ), CanonicalNativeNames( native.Names ) );
		Assert.Equal( native.Captures, Spans( pattern.Match( "abcd".AsMemory() ).Match ) );
		const string storageSource = "(*UTF16)(?<A>a)(?<Ā>b)(?<é>c)(?<𐐀>d)(?<\uf900>e)";
		var storagePattern = Compile( storageSource, new() { DuplicateNames = true, MatchUnsetBackreference = true } );
		Assert.Equal( new[] { "A", "é", "Ā", "𐐀", "\uf900" }, storagePattern.CaptureInfo.Names );
		var storageNative = PcreNative16Oracle.ExecuteSequence( Words( storageSource ), Words( "abcde" ), false, 0, duplicateNames: true, matchUnsetBackreference: true );
		Assert.Equal( "0100=2;F900=5;D801DC00=4;0041=1;00E9=3", storageNative.Names );
		Assert.Equal( NativeNames( storagePattern.CaptureInfo ), CanonicalNativeNames( storageNative.Names ) );
		Assert.Equal( storageNative.Captures, Spans( storagePattern.Match( "abcde".AsMemory() ).Match ) );
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public void DisabledDuplicateNamesKeepOriginalSyntaxDiagnostics( bool unset ) {
		foreach ( var source in new[] { "(?<x>a)(?<x>b)", "😀(?<x>a)(?<x>b)" } ) {
			var native = PcreNative16Oracle.ExecuteSequence( Words( source ), [], true, 0, matchUnsetBackreference: unset ); Assert.Equal( "E", native.Kind );
			Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidSyntax, source.LastIndexOf( "(?<x>", StringComparison.Ordinal ) ),
				PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), new() { Utf16 = true, MatchUnsetBackreference = unset } ).Diagnostic );
			Assert.True( PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), new() { Utf16 = true, DuplicateNames = true, MatchUnsetBackreference = unset } ).IsSuccess );
		}
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public void SourceJDisableStillRejectsNewDuplicateDeclarations( bool unset ) {
		foreach ( var source in new[] { "(?-J)(?<x>a)(?<x>b)", "😀(?<x>a)(?-J:(?<x>b))" } ) {
			var native = PcreNative16Oracle.ExecuteSequence( Words( source ), [], true, 0, duplicateNames: true, matchUnsetBackreference: unset ); Assert.Equal( "E", native.Kind );
			Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidSyntax, source.LastIndexOf( "(?<x>", StringComparison.Ordinal ) ),
				PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), new() { Utf16 = true, DuplicateNames = true, MatchUnsetBackreference = unset } ).Diagnostic );
		}
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public void UnsetMatchingRetainsNativeLookbehindReferenceRejection( bool duplicates ) {
		foreach ( var source in new[] { @"(a)(?<=\1)b", @"(?<x>a)(?<=\k<x>)b" } ) {
			var native = PcreNative16Oracle.ExecuteSequence( Words( source ), [], true, 0, duplicateNames: duplicates, matchUnsetBackreference: true ); Assert.Equal( "E", native.Kind );
			Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidSyntax, source.IndexOf( "(?<=", StringComparison.Ordinal ) ),
				PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), new() { Utf16 = true, DuplicateNames = duplicates, MatchUnsetBackreference = true } ).Diagnostic );
		}
	}

	[Theory]
	[InlineData( 1 )]
	[InlineData( 2 )]
	[InlineData( 3 )]
	public void WholeSourceValidationPrecedesNamesAndReferenceResolution( int flags ) {
		var options = Options( flags ) with { ExtendedMore = true };
		const string header = "(*UTF16)(?<x>a)(?<x>b)";
		foreach ( var suffix in new[] { "\ud800(", "(?#\udfff)", "#\ud800", "\\Q\udfff\\E", "[\ud800]", "(?:\ud800){0}", "(?(DEFINE)(?<y>\udfff))", "(*ACCEPT)\ud800" } ) {
			var source = String.Concat( header, suffix ); var offset = source.IndexOfAny( ['\ud800', '\udfff'] );
			var native = PcreNative16Oracle.ExecuteSequence( Words( source ), [], false, 0, extendedMore: true,
				duplicateNames: options.DuplicateNames, matchUnsetBackreference: options.MatchUnsetBackreference );
			Assert.Equal( "E", native.Kind ); Assert.Equal( (uint)offset, native.ErrorOffset );
			Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidUtf16Pattern, offset ), PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), options ).Diagnostic );
		}
		var invalid = String.Concat( header, "\ud800" ).AsMemory();
		Assert.Equal( PcreWordDiagnosticCode.InvalidWorkLimit, PcreWordSequenceCompiler.CompileSequence( invalid, options with { MatchWorkLimit = 0, MaxPatternLength = 0 } ).Diagnostic?.Code );
		Assert.Equal( PcreWordDiagnosticCode.PatternLengthLimitExceeded, PcreWordSequenceCompiler.CompileSequence( invalid, options with { MaxPatternLength = 0 } ).Diagnostic?.Code );
		using var cancellation = new CancellationTokenSource(); cancellation.Cancel();
		Assert.Throws<OperationCanceledException>( () => PcreWordSequenceCompiler.CompileSequence( invalid, options, cancellation.Token ) );
	}

	[Fact]
	public void LiteralConflictsComposeAndRetainValidationPriority() {
		foreach ( var flags in new[] { 1, 2, 3 } ) {
			foreach ( var earlier in Enumerable.Range( 0, 64 ) ) {
				var options = Options( flags ) with { Utf16 = true, DotAll = ( earlier & 1 ) != 0, Multiline = ( earlier & 2 ) != 0, NoAutoCapture = ( earlier & 4 ) != 0,
					Ungreedy = ( earlier & 8 ) != 0, Extended = ( earlier & 16 ) != 0, ExtendedMore = ( earlier & 32 ) != 0 };
				var native = PcreNative16Oracle.ExecuteLiteral( [0xd800], [], true, 0, dotAll: options.DotAll, multiline: options.Multiline,
					noAutoCapture: options.NoAutoCapture, ungreedy: options.Ungreedy, extended: options.Extended, extendedMore: options.ExtendedMore,
					duplicateNames: options.DuplicateNames, matchUnsetBackreference: options.MatchUnsetBackreference );
				Assert.Equal( "E", native.Kind ); Assert.Equal( 192, native.ErrorCode ); Assert.Equal( 0u, native.ErrorOffset );
				Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidSyntax, 0 ), PcreWordLiteralCompiler.CompileLiteral( "\ud800".AsMemory(), options with { MaxPatternLength = 0 } ).Diagnostic );
				Assert.Equal( PcreWordDiagnosticCode.InvalidWorkLimit, PcreWordLiteralCompiler.CompileLiteral( "\ud800".AsMemory(), options with { MatchWorkLimit = 0 } ).Diagnostic?.Code );
				using var cancellation = new CancellationTokenSource(); cancellation.Cancel();
				Assert.Throws<OperationCanceledException>( () => PcreWordLiteralCompiler.CompileLiteral( "\ud800".AsMemory(), options, cancellation.Token ) );
			}
		}
		Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidSyntax, 0 ), PcreWordLiteralCompiler.CompileLiteral( "a".AsMemory(), new() { AltExtendedClass = true } ).Diagnostic );
	}

	[Fact]
	public void NativeBatchesReceiveDirectFlagsWithoutChangingEarlierProtocols() {
		foreach ( var utf in new[] { false, true } ) {
			foreach ( var flags in Enumerable.Range( 0, 4 ) ) {
				foreach ( var earlier in new[] { false, true } ) {
					foreach ( var algebra in new[] { false, true } ) {
						foreach ( var defaults in new[] { 0, 1, 2, 63 } ) {
							const string source = "((?<x>[ a \t]+))"; const string subject = " a\n"; var options = Options( flags );
							var batch = PcreNative16Oracle.ExecuteSequenceStartPolicies( Words( source ), Words( subject ), utf, defaults,
								dotAll: earlier, multiline: earlier, noAutoCapture: earlier, ungreedy: earlier, extended: earlier, extendedMore: earlier,
								altExtendedClass: algebra, duplicateNames: options.DuplicateNames, matchUnsetBackreference: options.MatchUnsetBackreference );
							for ( var start = 0; start <= subject.Length; start++ ) {
								var existing = PcreNative16Oracle.ExecuteSequencePolicies( Words( source ), Words( subject ), utf, (uint)start, defaults,
									altExtendedClass: algebra, dotAll: earlier, multiline: earlier, noAutoCapture: earlier, ungreedy: earlier, extended: earlier, extendedMore: earlier,
									duplicateNames: options.DuplicateNames, matchUnsetBackreference: options.MatchUnsetBackreference );
								for ( var mask = 0; mask < 64; mask++ ) {
									var expected = existing[mask]; var actual = batch[start * 64 + mask];
									Assert.Equal( (expected.Kind, expected.ErrorCode, expected.ErrorOffset, expected.Captures, expected.Mark, expected.Names, expected.Options),
										(actual.Kind, actual.ErrorCode, actual.ErrorOffset, actual.Captures, actual.Mark, actual.Names, actual.Options) );
									Assert.Equal( options.DuplicateNames, ( actual.Options & 0x40 ) != 0 ); Assert.Equal( options.MatchUnsetBackreference, ( actual.Options & 0x200 ) != 0 );
									foreach ( var bit in new[] { 0x20u, 0x400u, 0x2000u, 0x40000u, 0x80u, 0x01000000u } ) { Assert.Equal( earlier, ( actual.Options & bit ) != 0 ); }
									Assert.Equal( algebra, ( actual.Options & 0x08000000 ) != 0 );
								}
							}
						}
					}
				}
			}
		}
	}

	[Theory]
	[InlineData( "(?<x>a)|(?<x>b)", "b", 1, false, false, false )]
	[InlineData( "(?<x>a)?\\k<x>", "", 2, false, false, false )]
	[InlineData( "(?<x>a)?(?<x>b)?\\k<x>", "bb", 3, true, false, false )]
	[InlineData( @"(*NO_AUTO_POSSESS)(?=(?<x>.\K))(?<x>.)?", "😀", 3, true, true, false )]
	[InlineData( @"(?<x>a)?\k<x>(*PRUNE)b", "bab", 2, false, false, true )]
	public void NameAndUnsetDefaultsHaveExactWorkCancellationAndReuse( string source, string subject, int flags, bool utf, bool notEmpty, bool endAnchored ) {
		var trace = new List<int>(); var options = Options( flags ) with { Utf16 = utf, AllowLookaroundBackslashK = true,
			Policy = new() { NotEmpty = notEmpty, EndAnchored = endAnchored }, WorkObserver = trace.Add };
		var observed = Compile( source, options ).Match( subject.AsMemory() ); Assert.True( observed.IsSuccess ); Assert.Equal( Enumerable.Range( 1, trace.Count ), trace );
		if ( options.DuplicateNames ) {
			var inlineTrace = new List<int>(); const string directive = "(*NO_AUTO_POSSESS)";
			var inlineSource = source.StartsWith( directive, StringComparison.Ordinal ) ? source.Insert( directive.Length, "(?J)" ) : String.Concat( "(?J)", source );
			var inline = Compile( inlineSource, options with { DuplicateNames = false, WorkObserver = inlineTrace.Add } ).Match( subject.AsMemory() );
			Assert.True( inline.IsSuccess ); Assert.Equal( Spans( observed.Match ), Spans( inline.Match ) ); Assert.Equal( trace, inlineTrace );
		}
		foreach ( var observer in new Action<int>?[] { null, _ => { } } ) {
			var exact = Compile( source, options with { WorkObserver = observer, MatchWorkLimit = trace.Count } ).Match( subject.AsMemory() );
			Assert.True( exact.IsSuccess ); Assert.Equal( Spans( observed.Match ), Spans( exact.Match ) );
			Assert.Equal( PcreWordDiagnosticCode.MatchWorkLimitExceeded,
				Compile( source, options with { WorkObserver = observer, MatchWorkLimit = trace.Count - 1 } ).Match( subject.AsMemory() ).Diagnostic?.Code );
		}
		for ( var stop = 1; stop <= trace.Count; stop++ ) {
			using var cancellation = new CancellationTokenSource(); var cancelAt = stop;
			var pattern = Compile( source, options with { WorkObserver = step => { if ( step == cancelAt ) { cancellation.Cancel(); } } } );
			Assert.Throws<OperationCanceledException>( () => pattern.Match( subject.AsMemory(), cancellationToken: cancellation.Token ) );
			var reused = pattern.Match( subject.AsMemory() ); Assert.True( reused.IsSuccess ); Assert.Equal( Spans( observed.Match ), Spans( reused.Match ) );
		}
	}

	[Fact]
	public async Task EffectiveUtfRetainsOwnedNamesParticipationAndConcurrentResults() {
		const string source = @"(*UTF16)(*MARK:N)(?<x>.)?(?<x>.)?\k<x>";
		var buffer = String.Concat( "\ud800", source, "\udfff" ).ToCharArray();
		var options = new PcreWordOptions { DuplicateNames = true, MatchUnsetBackreference = true, NoAutoCapture = true, DotAll = true, Multiline = true, ExtendedMore = true };
		var result = PcreWordSequenceCompiler.CompileSequence( buffer.AsMemory( 1, source.Length ), options ); Assert.True( result.IsSuccess ); Array.Fill( buffer, 'z' );
		var pattern = result.Pattern!; Assert.Equal( 2, pattern.CaptureInfo.CaptureCount ); Assert.Equal( new[] { 1, 2 }, pattern.CaptureInfo.GetLookupGroupNumbers( "x" ) );
		var subject = "\ud800😀😀\udfff".ToCharArray(); var saved = pattern.Match( subject.AsMemory( 1, 4 ) ).Match; Assert.NotNull( saved ); Array.Fill( subject, 'z' );
		var matches = await Task.WhenAll( Enumerable.Range( 0, 32 ).Select( n => Task.Run( () => pattern.Match( ( n % 2 == 0 ? "😀😀" : "aa" ).AsMemory() ) ) ) );
		for ( var n = 0; n < matches.Length; n++ ) {
			Assert.True( matches[n].IsSuccess ); var match = matches[n].Match; Assert.NotNull( match );
			Assert.Equal( new PcreWordCapture( 0, n % 2 == 0 ? 2 : 1 ), match.GetCapture( "x" ) ); Assert.Null( match.Captures[2] ); Assert.Equal( "N", match.MarkName );
		}
		Assert.Equal( "0:4,0:2,-", Spans( saved ) ); Assert.Equal( "N", saved.MarkName ); Assert.Equal( new[] { "x" }, saved.CaptureInfo.Names ); Assert.False( options.Utf16 );
	}

	[Fact]
	public void DuplicateLookupReadsTheObservedSubjectView() {
		foreach ( var utf in new[] { false, true } ) {
			var subject = "_aX_".ToCharArray(); var pattern = Compile( @"(?<x>a)?(?<x>z)\k<x>?", new() {
				Utf16 = utf, DuplicateNames = true, MatchUnsetBackreference = true, WorkObserver = step => { if ( step == 1 ) { subject[2] = 'z'; } } } );
			var match = pattern.Match( subject.AsMemory( 1, 2 ) ).Match; Assert.NotNull( match ); Assert.Equal( "0:2,0:1,1:1", Spans( match ) );
			Assert.Equal( new PcreWordCapture( 0, 1 ), match.GetCapture( "x" ) );
		}
	}

	[Theory]
	[InlineData( @"(?<x>.)?(?<x>.)?\k<x>", "éé", false )]
	[InlineData( @"(*NO_AUTO_POSSESS)(?=(?<x>.\K))(?<x>.)?", "😀", true )]
	public void NameAndUnsetDefaultsKeepIndependentWidthCoordinates( string source, string subject, bool notEmpty ) {
		var bytes = Encoding.UTF8.GetBytes( subject ); var policy = new PcreMatchPolicy { NotEmpty = notEmpty };
		var byteResult = PcreByteCompiler.Compile( Encoding.UTF8.GetBytes( source ), new() {
			Utf8 = true, DuplicateNames = true, MatchUnsetBackreference = true, AllowLookaroundBackslashK = true
		} ); Assert.True( byteResult.IsSuccess );
		var byteMatch = byteResult.Pattern!.Match( bytes, policy );
		var wordMatch = Compile( source, new() { Utf16 = true, DuplicateNames = true, MatchUnsetBackreference = true, AllowLookaroundBackslashK = true } ).Match( subject.AsMemory(), policy );
		Assert.True( byteMatch.IsSuccess ); Assert.True( wordMatch.IsSuccess ); Assert.NotNull( byteMatch.Match ); Assert.NotNull( wordMatch.Match );
		var spans = String.Join( ",", byteMatch.Match.Captures.Select( c => c is { } value ? FormattableString.Invariant( $"{value.ByteIndex}:{value.ByteLength}" ) : "-" ) );
		var coordinates = new PcreDualWidthCoordinates( bytes, subject ); Assert.Equal( coordinates.ByteCaptures( spans ), coordinates.WordCaptures( Spans( wordMatch.Match ) ) );
	}

	[Fact]
	public void CallerFlagsDoNotRaiseCaptureExpansionOrSyntaxLimits() {
		var source = String.Concat( Enumerable.Repeat( "(?<x>a)", 256 ) ); var options = new PcreWordOptions { DuplicateNames = true, MatchUnsetBackreference = true };
		var pattern = Compile( source, options ); Assert.Equal( 256, pattern.CaptureInfo.CaptureCount );
		Assert.Equal( Enumerable.Range( 1, 256 ), pattern.CaptureInfo.GetLookupGroupNumbers( "x" ) );
		var subject = new string( 'a', 256 );
		var native = PcreNative16Oracle.ExecuteSequence( Words( source ), Words( subject ), false, 0, duplicateNames: true, matchUnsetBackreference: true );
		Assert.Equal( "M", native.Kind ); Assert.Equal( native.Names, NativeNames( pattern.CaptureInfo ) ); Assert.Equal( native.Captures, Spans( pattern.Match( subject.AsMemory() ).Match ) );
		Assert.Equal( PcreWordDiagnosticCode.InvalidSyntax, PcreWordSequenceCompiler.CompileSequence( String.Concat( source, "(?<x>a)" ).AsMemory(), options ).Diagnostic?.Code );
		Assert.Equal( PcreWordDiagnosticCode.UnsupportedSyntax, PcreWordSequenceCompiler.CompileSequence( "(a){65}".AsMemory(), options ).Diagnostic?.Code );
		foreach ( var invalid in new[] { @"\k<missing>", @"\1" } ) {
			Assert.Equal( "E", PcreNative16Oracle.ExecuteSequence( Words( invalid ), [], false, 0, duplicateNames: true, matchUnsetBackreference: true ).Kind );
			Assert.Equal( PcreWordDiagnosticCode.InvalidSyntax, PcreWordSequenceCompiler.CompileSequence( invalid.AsMemory(), options ).Diagnostic?.Code );
		}
	}

	[Fact]
	public void StrictValidationPrecedesEvenASuccessfulEmptyReference() {
		var options = new PcreWordOptions { Utf16 = true, DuplicateNames = true, MatchUnsetBackreference = true };
		var pattern = Compile( @"(?<x>.)?\k<x>(?<y>.)", options );
		Assert.Equal( "0:2,-,0:2", Spans( pattern.Match( "\ud800😀\udfff".AsMemory( 1, 2 ) ).Match ) );
		Assert.Equal( "1:1,-,1:1", Spans( pattern.Match( "\ud800a".AsMemory(), 1 ).Match ) );
		foreach ( var offset in new[] { -1, 1, 3 } ) { Assert.Equal( PcreWordDiagnosticCode.InvalidStartOffset, pattern.Match( "😀".AsMemory(), offset ).Diagnostic?.Code ); }
		var empty = Compile( @"(?<x>a)?\k<x>", options );
		Assert.Equal( "0:0,-", Spans( empty.Match( "".AsMemory() ).Match ) );
		Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidUtf16Subject, 0 ), empty.Match( "\udfff".AsMemory() ).Diagnostic );
		Assert.Equal( "X", PcreNative16Oracle.ExecuteSequence( Words( @"(?<x>a)?\k<x>" ), [0xdfff], true, 0, duplicateNames: true, matchUnsetBackreference: true ).Kind );
		using var cancellation = new CancellationTokenSource(); cancellation.Cancel();
		Assert.Throws<OperationCanceledException>( () => pattern.Match( "😀".AsMemory(), -1, cancellationToken: cancellation.Token ) );
	}

	[Fact]
	public void CallerDefaultsPreserveIndependentExecutionGates() {
		foreach ( var source in new[] { @"(*UTF16)\C", "(*LIMIT_MATCH=1000000)a", "(*LIMIT_DEPTH=1000)a", "(*LIMIT_HEAP=1000)a", "(*TURKISH_CASING)a",
			"(*COMMIT:N)(?=a).", @"\A(?(DEFINE)(?<x>(a)(*ACCEPT:N)b))(?&x(2))\2" } ) {
			Assert.Equal( PcreWordDiagnosticCode.UnsupportedSyntax, PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), new() { DuplicateNames = true, MatchUnsetBackreference = true } ).Diagnostic?.Code );
		}
		Assert.Equal( PcreWordDiagnosticCode.UnsupportedSyntax, PcreWordSequenceCompiler.CompileSequence( ".*?(*ACCEPT)".AsMemory(),
			new() { DuplicateNames = true, MatchUnsetBackreference = true, Policy = new() { EndAnchored = true } } ).Diagnostic?.Code );
	}

	private static PcreWordOptions Options( int flags ) => new() { DuplicateNames = ( flags & 1 ) != 0, MatchUnsetBackreference = ( flags & 2 ) != 0 };
	private static PcreCompiledWordPattern Compile( string source, PcreWordOptions options ) {
		var result = PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), options );
		Assert.True( result.IsSuccess, String.Concat( source, ": ", result.Diagnostic ) ); return result.Pattern!;
	}

	private static void CompareNative( string source, string subject, PcreWordOptions options, bool? effectiveUtf = null, bool noJit = false ) {
		foreach ( var defaults in new[] { 0, 1, 2, 4, 8, 16, 32, 63 } ) {
			var pattern = Compile( source, options with { Policy = PcreMatchPolicyConsumer.Policy( defaults ) } );
			var native = PcreNative16Oracle.ExecuteSequenceStartPolicies( Words( source ), Words( subject ), options.Utf16, defaults, options.Ucp,
				options.AllowLookaroundBackslashK, options.DotAll, options.Multiline, options.NoAutoCapture, options.Ungreedy,
				options.Extended, options.ExtendedMore, options.AltExtendedClass, options.DuplicateNames, options.MatchUnsetBackreference );
			Assert.Equal( NativeNames( pattern.CaptureInfo ), CanonicalNativeNames( native[0].Names ) );
			for ( var start = 0; start <= subject.Length; start++ ) {
				if ( ( effectiveUtf ?? options.Utf16 ) && start < subject.Length && Char.IsLowSurrogate( subject[start] ) ) { continue; }
				for ( var mask = 0; mask < 64; mask++ ) {
					var expected = native[start * 64 + mask];
					if ( expected.Kind is not ( "M" or "N" ) ) { Assert.Fail( $"{source}: {expected}" ); }
					if ( noJit ) { Assert.Equal( (nuint)0, expected.JitSize ); }
					var actual = pattern.Match( subject.AsMemory(), PcreMatchPolicyConsumer.Policy( mask ), start );
					Assert.True( actual.IsSuccess, actual.Diagnostic?.ToString() );
					var spans = Spans( actual.Match ); var mark = actual.Match is null ? "" : Hex( actual.Match.MarkName );
					if ( expected.Captures != spans || expected.Mark != mark || ( expected.Kind == "M" ) != ( actual.Match is not null ) ) {
						Assert.Fail( $"{source}/{options} [{String.Join( " ", Words( subject ).Select( u => u.ToString( "X4", CultureInfo.InvariantCulture ) ) )}] {start}/{defaults}/{mask}: {expected.Kind} {expected.Captures}|{expected.Mark} vs {spans}|{mark}" );
					}
					if ( actual.Match is { } match ) { Assert.Equal( pattern.CaptureInfo.CaptureCount + 1, match.Captures.Count ); Assert.Same( pattern.CaptureInfo, match.CaptureInfo ); }
				}
			}
		}
	}

	private static string NativeNames( PcreCaptureInfo info ) => String.Join( ";", info.Names.SelectMany( name =>
		info.GetLookupGroupNumbers( name ).Select( number => String.Concat( Hex( name ), "=", number.ToString( CultureInfo.InvariantCulture ) ) ) ) );
	// UTF-16 hex keys have the metadata API's ordinal order. OrderBy is stable:
	// sort only name keys, retaining native registration order within each name.
	private static string CanonicalNativeNames( string table ) => String.Join( ";", table.Split( ';', StringSplitOptions.RemoveEmptyEntries )
		.OrderBy( entry => entry[..entry.IndexOf( '=', StringComparison.Ordinal )], StringComparer.Ordinal ) );
	private static string Hex( string value ) => String.Concat( value.Select( c => FormattableString.Invariant( $"{(int)c:X4}" ) ) );
	private static ushort[] Words( string source ) => source.Select( c => (ushort)c ).ToArray();
	private static string Spans( PcreWordMatch? match ) => match is null ? "" : String.Join( ",", match.Captures.Select( c => c is { } value
		? FormattableString.Invariant( $"{value.CodeUnitIndex}:{value.CodeUnitLength}" ) : "-" ) );
}
