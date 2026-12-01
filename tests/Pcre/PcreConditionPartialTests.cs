using System.Buffers;
using System.Text;
using Icod.Expressions.Pcre;
using Icod.Expressions.PackageSmoke;
using Xunit;

namespace Icod.Expressions.Tests.Pcre;

public sealed class PcreConditionPartialTests {
	private static readonly (string Source, string Subject)[] Fixtures = BuildFixtures();
	private static (string Source, string Subject)[] BuildFixtures() {
		var result = new List<(string, string)>();
		foreach ( var source in new[] {
			"(a)?(?(1)bc|de)",
			"(a?)(?(1)bc|de)",
			"(a){0}(?(1)bc|de)",
			"(a)?(?(1)b)",
			"(a?)(?(1)b)",
			"(a){0}(?(1)b)",
			"(?<x>a)?(?(<x>)bc|de)",
			"(?J)(?:(?<x>a)|(?<x>b))?(?(x)c|d)",
			"(a)?(?(1)b|c)d",
			"(a)?(?(1)b|c)|a",
			"(a)?(?(1)b?|c*)d",
			"(?:(a)?(?(1)b|c)){2}",
			"(?:(a)?(?(1)b|c))*d",
			"(?>(a)?(?(1)b|c))d",
			"(?(?=ab)ab|a)",
			"(?(?!ab)a|ab)",
			"(?(?=(a))\\1b|c)",
			"(?(?!(a))b|\\1c)",
			"(?(?=(ab|a))\\1c|d)",
			"(?(?=ab)ab)",
			"(?(?!ab)a)",
			"(?(?<=a)b|c)",
			"(?(?<!a)b|c)",
			"(?(?<=a{1,2})b|c)",
			"(?(?<!a{1,2})b|c)",
			"(?(?<=😀)a|b)",
			"(?(?=a\\K)b|a)",
			"(?(?!a\\K)b|a)",
			"a\\K(?(?=bc)bc|b)",
			"(?(?=(?=ab)a)ab|a)",
			"(?(?=a$)a|b)",
			"(?(?=a\\zX)a|b)",
			"(?(?=\\b)ab|c)",
			"(?(?=\\R)\\R|a)",
			"(?(?=\\X)\\X|a)",
			"(?(?=(a)?(?(1)b|c))ab|c)",
			"(?<x>a(?(R)b|c))(?&x)?",
			"(?(DEFINE)(?<x>a(?(R)b|c)))(?&x)",
			"(?(DEFINE)(?<x>a(?(R&x)b|c)))(?&x)",
			"(?(DEFINE)(?<x>a(?(R1)b|c)))(?&x)",
			"(?(R)a|b)",
			"(?(DEFINE)(?<x>a(?(R&x)(?&y)|c))(?<y>b(?(R&x)c|d)))(?&x)",
			"(?(DEFINE)(?<x>a(?&x)?(?(R)b|c)))(?&x)",
			"(?(DEFINE)(?<x>(?<v>a)))(?&x(2))(?(v)b|c)",
			"(?(VERSION>=10.48)ab|cd)",
			"(?(VERSION>=99.0)ab|cd)",
			"(?(VERSION=10.48)ab)",
			"(?(VERSION>=99.0)ab)",
			"(?(VERSION>=10.48)a*|b)c",
			"(?(VERSION>=99.0)a|b*)c",
			"(?i:(a)?(?(1)bc|de))",
			"(?i:(?(?=Ⱥa)Ⱥa|ⱥ))",
			"(a)?(?(1)\\1+|b)",
			"(a){0}(?(1)a|\\1*)",
			"(a){0}(?(1)\\1*|b)",
			"(?(?=(a?))\\1*b|c)",
			"(?(?<=((a)\\2))b|c)",
			"(?(?=a)(?>a|ab)c|d)"
		} ) { foreach ( var subject in new[] { "", "a", "ab", "aba", "abc", "abbc", "b", "bc", "aab", "aaab", "aaac", "zabc", "\n", "a\r", "a\r\n", "éa", "😀a", "á", "Kςa", "aabb", "aaabbb", "acdb", "(())", "(()", "Ⱥⱥ", "Ⱥaⱥ", "KΣKς", "ABAB" } ) { result.Add( (source, subject) ); } }
		return result.ToArray();
	}
	[Theory][InlineData(0,1)][InlineData(0,2)][InlineData(1,1)][InlineData(1,2)][InlineData(2,1)][InlineData(2,2)][InlineData(3,1)][InlineData(3,2)]
	public void AssertionSeedsMatchNative(int profile,int mode) { foreach(var item in Fixtures) { Compare("(*NO_JIT)(*NO_START_OPT)"+item.Source,item.Subject,profile,mode); } }
	public static IEnumerable<object[]> NativeCases() { for ( var fixture = 0; fixture < Fixtures.Length; fixture++ ) { foreach ( var profile in Enumerable.Range( 0, 4 ) ) { foreach ( var mode in new[] { 1, 2 } ) { yield return new object[] { fixture, profile, mode }; } } } }
	[Theory][MemberData( nameof( NativeCases ) )]
	public void AssertionPathsRetainNativeEofAndCapturePriority( int fixture, int profile, int mode ) {
		var item = Fixtures[fixture];
		foreach ( var flags in new[] { 0, 1, 3, 4, 12, 16, 24, 32, 64, 128, 129, 131, 256, 512, 1024, 1792, 2048, 2057 } ) { foreach ( var context in new[] { false, true } ) { Compare( "(*NO_JIT)(*NO_START_OPT)" + item.Source, item.Subject, profile, mode, flags, context ); Compare( "(*NO_START_OPT)" + item.Source, item.Subject, profile, mode, flags, context, mask: 1 ); } }
		Compare( item.Source, item.Subject, profile, mode ); Compare( "(*NO_START_OPT)" + item.Source, item.Subject, profile, mode );
	}
	private static PcreMatchPolicy Policy( int mask ) => new() { Anchored = ( mask & 1 ) != 0, EndAnchored = ( mask & 2 ) != 0, NotEmpty = ( mask & 4 ) != 0, NotEmptyAtStart = ( mask & 8 ) != 0, NotBol = ( mask & 16 ) != 0, NotEol = ( mask & 32 ) != 0 };
	private static PcreByteOptions ByteOptions( int profile, int flags, bool context, int defaults = 0 ) => new() {
		MatchUnsetBackreference = ( flags & 2048 ) != 0, AllowLookaroundBackslashK = true, Utf8 = ( profile & 1 ) != 0, Caseless = ( flags & 1 ) != 0, CaselessRestricted = ( flags & 2 ) != 0, FirstLine = ( flags & 4 ) != 0, NoStartOptimize = ( flags & 8 ) != 0,
		NoAutoPossess = ( flags & 16 ) != 0, NoDotStarAnchor = ( flags & 32 ) != 0, DotAll = ( flags & 64 ) != 0, Ucp = ( flags & 128 ) != 0, Multiline = ( flags & 256 ) != 0, DollarEndOnly = ( flags & 512 ) != 0, AltCircumflex = ( flags & 1024 ) != 0,
		AnyCrLfNewline = context, BsrAnyCrLf = context, Anchored = ( defaults & 1 ) != 0, EndAnchored = ( defaults & 2 ) != 0, NotEmpty = ( defaults & 4 ) != 0,
		NotEmptyAtStart = ( defaults & 8 ) != 0, NotBol = ( defaults & 16 ) != 0, NotEol = ( defaults & 32 ) != 0
	};
	private static PcreWordOptions WordOptions( int profile, int flags, bool context, int defaults = 0 ) => new() {
		MatchUnsetBackreference = ( flags & 2048 ) != 0, AllowLookaroundBackslashK = true, Utf16 = ( profile & 1 ) != 0, Caseless = ( flags & 1 ) != 0, CaselessRestricted = ( flags & 2 ) != 0, FirstLine = ( flags & 4 ) != 0, NoStartOptimize = ( flags & 8 ) != 0,
		NoAutoPossess = ( flags & 16 ) != 0, NoDotStarAnchor = ( flags & 32 ) != 0, DotAll = ( flags & 64 ) != 0, Ucp = ( flags & 128 ) != 0, Multiline = ( flags & 256 ) != 0, DollarEndOnly = ( flags & 512 ) != 0, AltCircumflex = ( flags & 1024 ) != 0,
		AnyCrLfNewline = context, BsrAnyCrLf = context, Policy = Policy( defaults )
	};
	private static ushort[] Units( string text, int profile ) => profile < 2
		? Encoding.UTF8.GetBytes( text ).Select( value => (ushort)value ).ToArray() : text.Select( value => (ushort)value ).ToArray();
	private static string Range( PcreByteCapture? value ) => value is { } r ? FormattableString.Invariant( $"{r.ByteIndex}:{r.ByteLength}" ) : "";
	private static string Range( PcreWordCapture? value ) => value is { } r ? FormattableString.Invariant( $"{r.CodeUnitIndex}:{r.CodeUnitLength}" ) : "";
	private static string Kind( PcrePartialMatchKind kind ) => kind switch { PcrePartialMatchKind.Complete => "M", PcrePartialMatchKind.Partial => "P", PcrePartialMatchKind.NoMatch => "N", _ => "X" };
	private static PcreNativePartialProtocol Compare( string source, string subject, int profile, int mode, int flags = 0, bool context = false, int defaults = 0, int mask = 0, int start = 0 ) {
		var deferredAssertion = mode != 0 && ( ( flags & 8 ) == 0 && !source.Contains( "(*NO_START_OPT)", StringComparison.Ordinal ) || !source.Contains( "(*NO_JIT)", StringComparison.Ordinal ) && ( mask & 1 ) == 0 );
		var deferredLeadingEnd = mode != 0 && ( source.Contains( @"\zX", StringComparison.Ordinal ) || source.Contains( "(?m:$)a", StringComparison.Ordinal ) || source.Contains( @"\b$X", StringComparison.Ordinal ) )
			&& ( ( flags & 8 ) == 0 && !source.Contains( "(*NO_START_OPT)", StringComparison.Ordinal )
				|| ( mask & 1 ) == 0 && !source.Contains( "(*NO_JIT)", StringComparison.Ordinal ) );
		var deferredStartStudy = mode != 0 && ( source.Contains( @"\b", StringComparison.Ordinal ) || source.Contains( @"\B", StringComparison.Ordinal ) || source.Contains( @"\A", StringComparison.Ordinal ) )
			&& ( flags & 8 ) == 0 && !source.Contains( "(*NO_START_OPT)", StringComparison.Ordinal )
			&& ( ( mask & 1 ) != 0 || source.Contains( "(*NO_JIT)", StringComparison.Ordinal ) && ( ( defaults & 1 ) != 0 || source.Contains( @"\A", StringComparison.Ordinal ) || source.Contains( "^", StringComparison.Ordinal ) || source.Contains( @"\G", StringComparison.Ordinal ) ) );
		var deferredExpression = mode != 0 && ( source == "(?[ [a-z] & [aeiou] ])+X" || source == "(?[ [a] | ![a] ])*" );
		var rawBoundedSources = new[] { "(*CRLF)a.{1,2}", ".{0,2}", "(?s:.{0,2})", "(*NO_AUTO_POSSESS)(?s:.{0,2})", "(*NO_JIT)(?s:.{0,2})", "(?:.{0,2})", "(.{0,2})" };
		var deferredRawDotAll = mode != 0 && ( profile & 1 ) == 0 && ( mask & 1 ) == 0
			&& !source.Contains( "(*NO_JIT)", StringComparison.Ordinal ) && rawBoundedSources.Contains( source, StringComparer.Ordinal )
			&& ( ( flags & 64 ) != 0 || source.Contains( "(?s:", StringComparison.Ordinal ) );
		var native = PcreNative16Oracle.ExecutePartial( Units( source, profile ), Units( subject, profile ), profile, mode, (uint)start, jit: mode == 0 ? 7u : 0u, defaults: defaults, mask: mask,
			flags: ( ( flags & 1 ) != 0 ? 8u : 0u ) | ( ( flags & 4 ) != 0 ? 0x100u : 0u ) | ( ( flags & 8 ) != 0 ? 0x10000u : 0u ) | ( ( flags & 16 ) != 0 ? 0x4000u : 0u ) | ( ( flags & 32 ) != 0 ? 0x8000u : 0u )
				| ( ( flags & 64 ) != 0 ? 0x20u : 0u ) | ( ( flags & 128 ) != 0 ? 0x20000u : 0u )
				| ( ( flags & 256 ) != 0 ? 0x400u : 0u ) | ( ( flags & 512 ) != 0 ? 0x10u : 0u ) | ( ( flags & 1024 ) != 0 ? 0x200000u : 0u ) | ( ( flags & 2048 ) != 0 ? 0x200u : 0u ),
			extras: 64u | ( ( flags & 2 ) != 0 ? 0x80u : 0u ), anyCrLfNewline: context, bsrAnyCrLf: context );
		var deferredFirstLine = mode != 0 && ( flags & 4 ) != 0 && ( flags & 8 ) == 0 && ( ( defaults | mask ) & 1 ) == 0
			&& !source.Contains( "(*NO_START_OPT)", StringComparison.Ordinal ) && !source.Contains( "(*NO_JIT)", StringComparison.Ordinal );
		if ( profile < 2 ) {
			var compile = PcreByteCompiler.Compile( Encoding.UTF8.GetBytes( source ), ByteOptions( profile, flags, context, defaults ) ); if ( native.Kind == "E" ) { Assert.False( compile.IsSuccess ); Assert.Equal( PcreByteDiagnosticCode.InvalidSyntax, compile.Diagnostic?.Code ); return native; } Assert.True( compile.IsSuccess, compile.Diagnostic?.ToString() );
			var result = mode == 0 ? Complete( compile.Pattern!.Match( Encoding.UTF8.GetBytes( subject ), Policy( mask ), start ) ) : compile.Pattern!.MatchPartial( Encoding.UTF8.GetBytes( subject ), (PcrePartialMode)mode, Policy( mask ), start );
			if ( deferredExpression ) { Assert.Equal( "UnsupportedMatchMode", result.Diagnostic?.Code.ToString() ); Assert.Null( result.Match ); Assert.Null( result.PartialRange ); return native; }
			if ( native.Kind == "X" ) { Assert.Equal( -34, native.Code ); Assert.Equal( PcreByteDiagnosticCode.InvalidMatchOptions, result.Diagnostic?.Code ); Assert.Null( result.PartialRange ); Assert.Null( result.Match ); return native; }
			if ( deferredFirstLine || deferredRawDotAll || deferredStartStudy || deferredLeadingEnd || deferredAssertion ) { Assert.Equal( PcreByteDiagnosticCode.UnsupportedMatchMode, result.Diagnostic?.Code ); Assert.Null( result.PartialRange ); Assert.Null( result.Match ); return native; }
			Assert.True( result.IsSuccess, result.Diagnostic?.ToString() ); Assert.Equal( native.CaptureCount, (uint)compile.Pattern.CaptureInfo.CaptureCount );
			Assert.True( (native.Kind, native.Range, native.Captures) == (Kind( result.Kind ), Range( result.PartialRange ?? result.Match?.Captures[0] ), result.Match is { } match ? String.Join( ",", match.Captures.Select( value => value is null ? "-" : Range( value ) ) ) : ""), $"{source} / {subject} / profile={profile} mode={mode} flags={flags} defaults={defaults} mask={mask} start={start}: native={native.Protocol} actual={result.Kind} {Range( result.PartialRange ?? result.Match?.Captures[0] )}" );
			if ( result.Match is { } completed ) { Assert.Null( result.PartialRange ); Assert.Same( compile.Pattern.CaptureInfo, completed.CaptureInfo ); }
			if ( result.PartialRange is not null ) { Assert.Null( result.Match ); }
		} else {
			var compile = PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), WordOptions( profile, flags, context, defaults ) ); if ( native.Kind == "E" ) { Assert.False( compile.IsSuccess ); Assert.Equal( PcreWordDiagnosticCode.InvalidSyntax, compile.Diagnostic?.Code ); return native; } Assert.True( compile.IsSuccess, compile.Diagnostic?.ToString() );
			var result = mode == 0 ? Complete( compile.Pattern!.Match( subject.AsMemory(), Policy( mask ), start ) ) : compile.Pattern!.MatchPartial( subject.AsMemory(), (PcrePartialMode)mode, Policy( mask ), start );
			if ( deferredExpression ) { Assert.Equal( "UnsupportedMatchMode", result.Diagnostic?.Code.ToString() ); Assert.Null( result.Match ); Assert.Null( result.PartialRange ); return native; }
			if ( native.Kind == "X" ) { Assert.Equal( -34, native.Code ); Assert.Equal( PcreWordDiagnosticCode.InvalidMatchOptions, result.Diagnostic?.Code ); Assert.Null( result.PartialRange ); Assert.Null( result.Match ); return native; }
			if ( deferredFirstLine || deferredRawDotAll || deferredStartStudy || deferredLeadingEnd || deferredAssertion ) { Assert.Equal( PcreWordDiagnosticCode.UnsupportedMatchMode, result.Diagnostic?.Code ); Assert.Null( result.PartialRange ); Assert.Null( result.Match ); return native; }
			Assert.True( result.IsSuccess, result.Diagnostic?.ToString() ); Assert.Equal( native.CaptureCount, (uint)compile.Pattern.CaptureInfo.CaptureCount );
			Assert.True( (native.Kind, native.Range, native.Captures) == (Kind( result.Kind ), Range( result.PartialRange ?? result.Match?.Captures[0] ), result.Match is { } match ? String.Join( ",", match.Captures.Select( value => value is null ? "-" : Range( value ) ) ) : ""), $"{source} / {subject} / profile={profile} mode={mode} flags={flags} defaults={defaults} mask={mask} start={start}: native={native.Protocol} actual={result.Kind} {Range( result.PartialRange ?? result.Match?.Captures[0] )}" );
			if ( result.Match is { } completed ) { Assert.Null( result.PartialRange ); Assert.Same( compile.Pattern.CaptureInfo, completed.CaptureInfo ); }
			if ( result.PartialRange is not null ) { Assert.Null( result.Match ); }
		}
		return native;
	}
	private static PcreBytePartialMatchResult Complete( PcreByteMatchResult result ) => new( result.Match, null, result.Diagnostic );
	private static PcreWordPartialMatchResult Complete( PcreWordMatchResult result ) => new( result.Match, null, result.Diagnostic );





	[Theory]
	[InlineData( 0 )][InlineData( 1 )][InlineData( 2 )][InlineData( 3 )]
	public void WorkErrorsAndCancellationDiscardAnyRecordedRepeatFrontier( int profile ) {
		foreach ( var item in new (string Source, string Subject)[] { ("(*NO_JIT)(*NO_START_OPT)(?(?=abc)abc|ab)", "ab"), ("(*NO_JIT)(*NO_START_OPT)(a)?(?(1)bc|de)|a", "ab"), ("(*NO_JIT)(*NO_START_OPT)(?(?!(a))b|\\1c)", "a"), ("(*NO_JIT)(*NO_START_OPT)(?(DEFINE)(?<x>a(?&x)?(?(R)b|c)))(?&x)", "aab"), ("(*NO_JIT)(*NO_START_OPT)(?(VERSION=10.48)ab)", "a") } ) {
			foreach ( var mode in new[] { PcrePartialMode.Soft, PcrePartialMode.Hard } ) {
				var trace = new List<int>();
				if ( profile < 2 ) {
					var data = Encoding.UTF8.GetBytes( item.Subject ); var source = Encoding.UTF8.GetBytes( item.Source ); var options = ByteOptions( profile, 0, false ) with { WorkObserver = trace.Add }; var p = PcreByteCompiler.Compile( source, options ).Pattern!;
					var expected = p.MatchPartial( data, mode ); Assert.True( expected.IsSuccess ); var work = trace.Count; Assert.Equal( Enumerable.Range( 1, work ), trace );
					var exact = PcreByteCompiler.Compile( source, options with { MatchWorkLimit = work, WorkObserver = null } ).Pattern!.MatchPartial( data, mode ); Assert.Equal( expected.Kind, exact.Kind ); Assert.Equal( expected.PartialRange, exact.PartialRange );
					var error = PcreByteCompiler.Compile( source, options with { MatchWorkLimit = work - 1, WorkObserver = null } ).Pattern!.MatchPartial( data, mode ); Assert.Equal( PcreByteDiagnosticCode.MatchWorkLimitExceeded, error.Diagnostic?.Code ); Assert.Null( error.Match ); Assert.Null( error.PartialRange );
					for ( var stop = 1; stop <= work; stop++ ) { using var cancel = new CancellationTokenSource(); var step = stop; var reusable = PcreByteCompiler.Compile( source, options with { WorkObserver = n => { if ( n == step ) { cancel.Cancel(); } } } ).Pattern!; Assert.Throws<OperationCanceledException>( () => reusable.MatchPartial( data, mode, cancellationToken: cancel.Token ) ); Assert.Equal( expected.Kind, reusable.MatchPartial( data, mode ).Kind ); Assert.True( reusable.Match( data ).IsSuccess ); }
				} else {
					var options = WordOptions( profile, 0, false ) with { WorkObserver = trace.Add }; var p = PcreWordSequenceCompiler.CompileSequence( item.Source.AsMemory(), options ).Pattern!;
					var expected = p.MatchPartial( item.Subject.AsMemory(), mode ); Assert.True( expected.IsSuccess ); var work = trace.Count; Assert.Equal( Enumerable.Range( 1, work ), trace );
					var exact = PcreWordSequenceCompiler.CompileSequence( item.Source.AsMemory(), options with { MatchWorkLimit = work, WorkObserver = null } ).Pattern!.MatchPartial( item.Subject.AsMemory(), mode ); Assert.Equal( expected.Kind, exact.Kind ); Assert.Equal( expected.PartialRange, exact.PartialRange );
					var error = PcreWordSequenceCompiler.CompileSequence( item.Source.AsMemory(), options with { MatchWorkLimit = work - 1, WorkObserver = null } ).Pattern!.MatchPartial( item.Subject.AsMemory(), mode ); Assert.Equal( PcreWordDiagnosticCode.MatchWorkLimitExceeded, error.Diagnostic?.Code ); Assert.Null( error.Match ); Assert.Null( error.PartialRange );
					for ( var stop = 1; stop <= work; stop++ ) { using var cancel = new CancellationTokenSource(); var step = stop; var reusable = PcreWordSequenceCompiler.CompileSequence( item.Source.AsMemory(), options with { WorkObserver = n => { if ( n == step ) { cancel.Cancel(); } } } ).Pattern!; Assert.Throws<OperationCanceledException>( () => reusable.MatchPartial( item.Subject.AsMemory(), mode, cancellationToken: cancel.Token ) ); Assert.Equal( expected.Kind, reusable.MatchPartial( item.Subject.AsMemory(), mode ).Kind ); Assert.True( reusable.Match( item.Subject.AsMemory() ).IsSuccess ); }
				}
			}
		}
	}
	[Theory]
	[InlineData( 0 )][InlineData( 1 )][InlineData( 2 )][InlineData( 3 )]
	public void SharedFrameCeilingRemainsAuthoritativeAndPatternsCanBeReused( int profile ) {
		foreach ( var retainFirst in new[] { false, true } ) {
			var source = "(*NO_JIT)(*NO_START_OPT)" + ( retainFirst ? String.Concat( "(?=", new string( 'a', 1500 ), "X)|" ) : "" ) + "(?&x)(?(DEFINE)(?<x>a(?&x)?(?(R)b|c)))";
			foreach ( var mode in new[] { PcrePartialMode.Soft, PcrePartialMode.Hard } ) {
				if ( profile < 2 ) {
					var p = PcreByteCompiler.Compile( Encoding.UTF8.GetBytes( source ), ByteOptions( profile, 8, false ) ).Pattern!;
					var result = p.MatchPartial( Encoding.UTF8.GetBytes( new string( 'a', 1500 ) ), mode );
					if ( retainFirst && mode == PcrePartialMode.Hard ) { Assert.Equal( new PcreByteCapture( 0, 1500 ), result.PartialRange ); Assert.Null( result.Diagnostic ); }
					else { Assert.Equal( PcreByteDiagnosticCode.MatchDepthLimitExceeded, result.Diagnostic?.Code ); Assert.Null( result.PartialRange ); }
					Assert.Null( result.Match ); Assert.Equal( PcrePartialMatchKind.Partial, p.MatchPartial( "a"u8.ToArray(), mode ).Kind );
				} else {
					var p = PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), WordOptions( profile, 8, false ) ).Pattern!;
					var result = p.MatchPartial( new string( 'a', 1500 ).AsMemory(), mode );
					if ( retainFirst && mode == PcrePartialMode.Hard ) { Assert.Equal( new PcreWordCapture( 0, 1500 ), result.PartialRange ); Assert.Null( result.Diagnostic ); }
					else { Assert.Equal( PcreWordDiagnosticCode.MatchDepthLimitExceeded, result.Diagnostic?.Code ); Assert.Null( result.PartialRange ); }
					Assert.Null( result.Match ); Assert.Equal( PcrePartialMatchKind.Partial, p.MatchPartial( "a".AsMemory(), mode ).Kind );
				}
			}
		}
	}
	public static IEnumerable<object[]> PolicyCases() {
		foreach ( var item in new (string Source, string Subject)[] { ("(a)?(?(1)b|c)|a", "a"), ("(a?)(?(1)b)", ""), ("(?(?=ab)ab|a)", "a"), ("(?(?!ab)a|ab)", "a"), ("(?(?=(a))\\1b|c)", "ab"), ("(?(?<=😀)a|b)", "z😀a"), ("(?(?=a\\K)b|a)", "a"), ("(?(DEFINE)(?<x>a(?&x)?(?(R)b|c)))(?&x)", "aab"), ("(?(VERSION=10.48)ab)", ""), ("(?(VERSION>=99.0)ab|cd)", "c") } ) {
			foreach ( var profile in Enumerable.Range( 0, 4 ) ) { foreach ( var mode in new[] { 1, 2 } ) { foreach ( var defaults in new[] { 0, 1, 2, 4, 8, 16, 32, 63 } ) { yield return new object[] { item.Source, item.Subject, profile, mode, defaults }; } } }
		}
	}
	[Theory][MemberData( nameof( PolicyCases ) )]
	public void AllMasksAndStartsRetainNativeAssertionPolicies( string source, string subject, int profile, int mode, int defaults ) {
		var units = Units( subject, profile );
		for ( var start = 0; start <= units.Length; start++ ) {
			if ( ( profile & 1 ) != 0 && start < units.Length && ( profile < 2 ? ( units[start] & 0xC0 ) == 0x80 : Char.IsLowSurrogate( (char)units[start] ) ) ) { continue; }
			foreach ( var flags in new[] { 0, 128, 2048 } ) { for ( var mask = 0; mask < 64; mask++ ) { Compare( "(*NO_JIT)(*NO_START_OPT)" + source, subject, profile, mode, flags, true, defaults, mask, start ); Compare( "(*NO_START_OPT)" + source, subject, profile, mode, flags, true, defaults, mask, start ); } }
		}
	}
	public static IEnumerable<object[]> PackageCases() => PcreConditionPartialSmoke.All.Select( item => new object[] { item.Id } );
	[Theory][MemberData( nameof( PackageCases ) )]
	public void PackageProtocolsKeepNativeAssertionCapturesAndRanges( int id ) { var item = PcreConditionPartialSmoke.All.Single( item => item.Id == id ); Assert.Equal( item.Expected, PcreConditionPartialSmoke.Run( item ) ); Compare( item.Pattern, item.Subject, item.Profile, item.Mode, item.Flags ); }
	[Theory][InlineData( 0 )][InlineData( 1 )][InlineData( 2 )][InlineData( 3 )]
	public void PackageCancellationAndReuseKeepAssertionStateLocal( int profile ) => PcreConditionPartialSmoke.VerifyCancellationAndReuse( profile );
	[Theory][InlineData( 0 )][InlineData( 1 )][InlineData( 2 )][InlineData( 3 )]
	public void CompleteConditionsKeepFastAssertionsAndOriginalGraphs( int profile ) { foreach ( var item in Fixtures ) { foreach ( var flags in new[] { 0, 1, 3, 8, 16, 128, 256, 512, 1024, 2048 } ) { Compare( item.Source, item.Subject, profile, 0, flags, true ); } } }
	[Fact]
	public void ConditionGuardsAndRemainingFamiliesPrecedeSubjectAccess() {
		using var bytes = new Unreadable<byte>(); using var words = new Unreadable<char>();
		foreach ( var shape in new[] { "(a)?(?(1)b|c)", "(?(R)a|b)", "(?(VERSION>=10.48)a|b)", "(?(?=ab)ab|a)" } ) { foreach ( var prefix in new[] { "", "(*NO_JIT)", "(*NO_START_OPT)" } ) {
			var source = prefix + shape; var bp = PcreByteCompiler.Compile( Encoding.UTF8.GetBytes( source ) ).Pattern!; var wp = PcreWordSequenceCompiler.CompileSequence( source.AsMemory() ).Pattern!;
			Assert.Equal( PcreByteDiagnosticCode.UnsupportedMatchMode, bp.MatchPartial( bytes.View, PcrePartialMode.Soft ).Diagnostic?.Code ); Assert.Equal( PcreWordDiagnosticCode.UnsupportedMatchMode, wp.MatchPartial( words.View, PcrePartialMode.Hard ).Diagnostic?.Code );
			Assert.Equal( PcreByteDiagnosticCode.InvalidMatchOptions, bp.MatchPartial( bytes.View, 0 ).Diagnostic?.Code ); Assert.Equal( PcreWordDiagnosticCode.InvalidMatchOptions, wp.MatchPartial( words.View, PcrePartialMode.Hard, new() { EndAnchored = true } ).Diagnostic?.Code );
		} }
		foreach ( var shape in new[] { "a(*PRUNE)b", "(*MARK:x)a", "(a)(?1)(*ACCEPT)", "(?(VERSION>=99.0)a(*PRUNE)|b)", "(?(?=a(*MARK:x))a|b)", "(?(?=a)(?[ [a] | [b] ])+|c)", "(?(VERSION>=99.0)(?[ [a] | [b] ])+|c)", "(?(?=(*script_run:a))a|b)" } ) {
			var source = "(*NO_JIT)(*NO_START_OPT)" + shape; var bp = PcreByteCompiler.Compile( Encoding.UTF8.GetBytes( source ) ); var wp = PcreWordSequenceCompiler.CompileSequence( source.AsMemory() ); Assert.True( bp.IsSuccess ); Assert.True( wp.IsSuccess );
			Assert.Equal( PcreByteDiagnosticCode.UnsupportedMatchMode, bp.Pattern!.MatchPartial( bytes.View, PcrePartialMode.Soft ).Diagnostic?.Code ); Assert.Equal( PcreWordDiagnosticCode.UnsupportedMatchMode, wp.Pattern!.MatchPartial( words.View, PcrePartialMode.Hard ).Diagnostic?.Code );
		}
	}
	[Theory][InlineData( 0 )][InlineData( 1 )][InlineData( 2 )][InlineData( 3 )]
	public void OriginalScalarStartsRetainBoundedLookbehindContext( int profile ) {
		foreach ( var subject in new[] { "z😀a", "éab", "a\u0301b", "aaab", "🇦🇧🇨a", "\ud800a" } ) {
			if ( subject == "\ud800a" && profile != 2 ) { continue; }
			var units = Units( subject, profile );
			for ( var start = 0; start <= units.Length; start++ ) {
				if ( ( profile & 1 ) != 0 && start < units.Length && ( profile < 2 ? ( units[start] & 0xC0 ) == 0x80 : Char.IsLowSurrogate( (char)units[start] ) ) ) { continue; }
				foreach ( var source in new[] { "(?(?<=😀)a|b)", "(?(?<=a{1,2})b|c)", "(?(?=\\X)\\X|a)", "(?(?=a\\K)b|a)", "(?(?=(?<v>😀))\\k<v>a|b)", "(?(DEFINE)(?<x>a(?&x)?(?(R)b|c)))(?&x)" } ) { foreach ( var mode in new[] { 1, 2 } ) { foreach ( var flags in new[] { 0, 129 } ) { Compare( "(*NO_JIT)(*NO_START_OPT)" + source, subject, profile, mode, flags, start: start ); Compare( "(*NO_START_OPT)" + source, subject, profile, mode, flags, mask: 1, start: start ); } } }
			}
		}
	}
	[Theory][InlineData( 0 )][InlineData( 1 )][InlineData( 2 )][InlineData( 3 )]
	public void NonzeroValidationWindowWorkIsCancellableAndReusable( int profile ) {
		const string source = "(*NO_JIT)(*NO_START_OPT)(?(?<=za)b|c)"; const string subject = "zab";
		foreach ( var mode in new[] { PcrePartialMode.Soft, PcrePartialMode.Hard } ) {
			var trace = new List<int>();
			if ( profile < 2 ) {
				var options = ByteOptions( profile, 0, false ) with { WorkObserver = trace.Add }; var p = PcreByteCompiler.Compile( Encoding.UTF8.GetBytes( source ), options ).Pattern!;
				var expected = p.MatchPartial( Encoding.UTF8.GetBytes( subject ), mode, startOffset: 2 ); Assert.True( expected.IsSuccess ); var work = trace.Count; Assert.Equal( Enumerable.Range( 1, work ), trace );
				var exact = PcreByteCompiler.Compile( Encoding.UTF8.GetBytes( source ), options with { MatchWorkLimit = work, WorkObserver = null } ).Pattern!.MatchPartial( Encoding.UTF8.GetBytes( subject ), mode, startOffset: 2 ); Assert.Equal( expected.Kind, exact.Kind );
				for ( var stop = 1; stop <= work; stop++ ) { using var cancel = new CancellationTokenSource(); var step = stop; var reusable = PcreByteCompiler.Compile( Encoding.UTF8.GetBytes( source ), options with { WorkObserver = n => { if ( n == step ) { cancel.Cancel(); } } } ).Pattern!; Assert.Throws<OperationCanceledException>( () => reusable.MatchPartial( Encoding.UTF8.GetBytes( subject ), mode, startOffset: 2, cancellationToken: cancel.Token ) ); Assert.Equal( expected.Kind, reusable.MatchPartial( Encoding.UTF8.GetBytes( subject ), mode, startOffset: 2 ).Kind ); }
			} else {
				var options = WordOptions( profile, 0, false ) with { WorkObserver = trace.Add }; var p = PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), options ).Pattern!;
				var expected = p.MatchPartial( subject.AsMemory(), mode, startOffset: 2 ); Assert.True( expected.IsSuccess ); var work = trace.Count; Assert.Equal( Enumerable.Range( 1, work ), trace );
				var exact = PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), options with { MatchWorkLimit = work, WorkObserver = null } ).Pattern!.MatchPartial( subject.AsMemory(), mode, startOffset: 2 ); Assert.Equal( expected.Kind, exact.Kind );
				for ( var stop = 1; stop <= work; stop++ ) { using var cancel = new CancellationTokenSource(); var step = stop; var reusable = PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), options with { WorkObserver = n => { if ( n == step ) { cancel.Cancel(); } } } ).Pattern!; Assert.Throws<OperationCanceledException>( () => reusable.MatchPartial( subject.AsMemory(), mode, startOffset: 2, cancellationToken: cancel.Token ) ); Assert.Equal( expected.Kind, reusable.MatchPartial( subject.AsMemory(), mode, startOffset: 2 ).Kind ); }
			}
		}
	}
	[Theory][InlineData( 0 )][InlineData( 1 )][InlineData( 2 )][InlineData( 3 )]
	public async Task ReturnedCapturesAndConditionResultsOwnSourceAndConcurrentState( int profile ) {
		const string source = "_(*NO_JIT)(*NO_START_OPT)(?(DEFINE)(?<x>(?<v>😀)))(?(?=(?&x(2)))\\2\\2a|b)|(?<fallback>😀)_";
		if ( profile < 2 ) {
			var input = Encoding.UTF8.GetBytes( source ); var p = PcreByteCompiler.Compile( input.AsMemory( 1, input.Length - 2 ), ByteOptions( profile, 0, false ) ).Pattern!; Array.Fill( input, (byte)'x' );
			input = Encoding.UTF8.GetBytes( "_z😀_" ); var saved = p.MatchPartial( input.AsMemory( 1, input.Length - 2 ), PcrePartialMode.Soft ); Array.Fill( input, (byte)'x' );
			var results = await Task.WhenAll( Enumerable.Range( 0, 32 ).Select( i => Task.Run( () => p.MatchPartial( "z😀"u8.ToArray(), i % 2 == 0 ? PcrePartialMode.Soft : PcrePartialMode.Hard ) ) ) );
			for ( var i = 0; i < results.Length; i++ ) { Assert.Equal( i % 2 == 0 ? PcrePartialMatchKind.Complete : PcrePartialMatchKind.Partial, results[i].Kind ); }
			Assert.Equal( new PcreByteCapture( 1, 4 ), saved.Match!.Captures[0] ); Assert.Null( saved.Match.Captures[1] ); Assert.Null( saved.Match.Captures[2] ); Assert.Equal( new PcreByteCapture( 1, 4 ), saved.Match.Captures[3] ); Assert.Same( p.CaptureInfo, saved.Match.CaptureInfo );
			var completed = p.MatchPartial( "z😀😀a"u8.ToArray(), PcrePartialMode.Hard ); Assert.Equal( new PcreByteCapture( 1, 9 ), completed.Match!.Captures[0] ); Assert.Null( completed.Match.Captures[1] ); Assert.Equal( new PcreByteCapture( 1, 4 ), completed.Match.Captures[2] ); Assert.Null( completed.Match.Captures[3] ); Assert.NotNull( p.Match( "z😀😀a"u8.ToArray() ).Match );
		} else {
			var input = source.ToCharArray(); var p = PcreWordSequenceCompiler.CompileSequence( input.AsMemory( 1, input.Length - 2 ), WordOptions( profile, 0, false ) ).Pattern!; Array.Fill( input, 'x' );
			input = "_z😀_".ToCharArray(); var saved = p.MatchPartial( input.AsMemory( 1, input.Length - 2 ), PcrePartialMode.Soft ); Array.Fill( input, 'x' );
			var results = await Task.WhenAll( Enumerable.Range( 0, 32 ).Select( i => Task.Run( () => p.MatchPartial( "z😀".AsMemory(), i % 2 == 0 ? PcrePartialMode.Soft : PcrePartialMode.Hard ) ) ) );
			for ( var i = 0; i < results.Length; i++ ) { Assert.Equal( i % 2 == 0 ? PcrePartialMatchKind.Complete : PcrePartialMatchKind.Partial, results[i].Kind ); }
			Assert.Equal( new PcreWordCapture( 1, 2 ), saved.Match!.Captures[0] ); Assert.Null( saved.Match.Captures[1] ); Assert.Null( saved.Match.Captures[2] ); Assert.Equal( new PcreWordCapture( 1, 2 ), saved.Match.Captures[3] ); Assert.Same( p.CaptureInfo, saved.Match.CaptureInfo );
			var completed = p.MatchPartial( "z😀😀a".AsMemory(), PcrePartialMode.Hard ); Assert.Equal( new PcreWordCapture( 1, 5 ), completed.Match!.Captures[0] ); Assert.Null( completed.Match.Captures[1] ); Assert.Equal( new PcreWordCapture( 1, 2 ), completed.Match.Captures[2] ); Assert.Null( completed.Match.Captures[3] ); Assert.NotNull( p.Match( "z😀😀a".AsMemory() ).Match );
		}
	}
	[Theory][InlineData( 0 )][InlineData( 1 )][InlineData( 2 )][InlineData( 3 )]
	public void UnproductiveCallsKeepControlledResourceErrorsAndReusablePatterns( int profile ) {
		foreach ( var body in new[] { "(?(VERSION>=10.48)(?R)|a)", "(?(DEFINE)(?<x>(?(R)(?&x)|a)))(?&x)", "(?(?=a)(?R)|b)" } ) { foreach ( var mode in new[] { PcrePartialMode.Soft, PcrePartialMode.Hard } ) {
			var source = "(*NO_JIT)(*NO_START_OPT)z|" + body; var native = PcreNative16Oracle.ExecutePartial( Units( source, profile ), Units( "a", profile ), profile, (int)mode, jit: 0 ); Assert.Equal( "X", native.Kind ); Assert.Equal( -52, native.Code );
			if ( profile < 2 ) {
				var p = PcreByteCompiler.Compile( Encoding.UTF8.GetBytes( source ), ByteOptions( profile, 0, false ) ).Pattern!; var result = p.MatchPartial( "a"u8.ToArray(), mode ); Assert.Equal( PcreByteDiagnosticCode.MatchDepthLimitExceeded, result.Diagnostic?.Code ); Assert.Null( result.Match ); Assert.Null( result.PartialRange ); Assert.NotNull( p.MatchPartial( "z"u8.ToArray(), mode ).Match );
				Assert.Equal( PcreByteDiagnosticCode.MatchWorkLimitExceeded, PcreByteCompiler.Compile( Encoding.UTF8.GetBytes( source ), ByteOptions( profile, 0, false ) with { MatchWorkLimit = 40 } ).Pattern!.MatchPartial( "a"u8.ToArray(), mode ).Diagnostic?.Code );
			} else {
				var p = PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), WordOptions( profile, 0, false ) ).Pattern!; var result = p.MatchPartial( "a".AsMemory(), mode ); Assert.Equal( PcreWordDiagnosticCode.MatchDepthLimitExceeded, result.Diagnostic?.Code ); Assert.Null( result.Match ); Assert.Null( result.PartialRange ); Assert.NotNull( p.MatchPartial( "z".AsMemory(), mode ).Match );
				Assert.Equal( PcreWordDiagnosticCode.MatchWorkLimitExceeded, PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), WordOptions( profile, 0, false ) with { MatchWorkLimit = 40 } ).Pattern!.MatchPartial( "a".AsMemory(), mode ).Diagnostic?.Code );
			}
		} }
	}
	public static IEnumerable<object[]> ReducedNativeCases() {
		var assembly = typeof( PcreConditionPartialTests ).Assembly;
		using var queries = new StreamReader( assembly.GetManifestResourceStream( "Icod.Expressions.Tests.Pcre.ConditionQueries" )! );
		using var protocols = new StreamReader( assembly.GetManifestResourceStream( "Icod.Expressions.Tests.Pcre.ConditionProtocols" )! );
		while ( queries.ReadLine() is { } query ) { yield return new object[] { query, protocols.ReadLine()! }; }
		Assert.Null( protocols.ReadLine() );
	}
	[Theory][MemberData( nameof( ReducedNativeCases ) )]
	public void IndependentCProtocolsRetainDispatchAndOriginalEndpoints( string query, string expected ) {
		var fields = query.Split( '|' ); var profile = Int32.Parse( fields[1], System.Globalization.CultureInfo.InvariantCulture );
		var digits = profile < 2 ? 2 : 4;
		ushort[] ParseUnits( string hex ) => hex == "-" ? [] : Enumerable.Range( 0, hex.Length / digits ).Select( i => Convert.ToUInt16( hex.Substring( i * digits, digits ), 16 ) ).ToArray();
		var native = PcreNative16Oracle.ExecutePartial( ParseUnits( fields[6] ), ParseUnits( fields[7] ), profile, Int32.Parse( fields[5], System.Globalization.CultureInfo.InvariantCulture ), start: UInt32.Parse( fields[8], System.Globalization.CultureInfo.InvariantCulture ), mask: Int32.Parse( fields[4], System.Globalization.CultureInfo.InvariantCulture ), defaults: Int32.Parse( fields[3], System.Globalization.CultureInfo.InvariantCulture ), jit: UInt32.Parse( fields[2], System.Globalization.CultureInfo.InvariantCulture ), extras: UInt32.Parse( fields[13], System.Globalization.CultureInfo.InvariantCulture ), flags: UInt32.Parse( fields[12], System.Globalization.CultureInfo.InvariantCulture ), limit: UInt32.Parse( fields[9], System.Globalization.CultureInfo.InvariantCulture ), depth: UInt32.Parse( fields[10], System.Globalization.CultureInfo.InvariantCulture ), heap: UInt32.Parse( fields[11], System.Globalization.CultureInfo.InvariantCulture ) );
		Assert.Equal( String.Join( "|", expected.Split( '|' ).Skip( 6 ) ), native.Protocol );
	}
	[Fact]
	public void ConditionLookbehindKeepsStrictWordValidationWindow() {
		foreach ( var mode in new[] { 1, 2 } ) { foreach ( var anchored in new[] { false, true } ) {
			var source = ( anchored ? "(*NO_START_OPT)" : "(*NO_JIT)(*NO_START_OPT)" ) + "(?(?<=a)b|c)";
			var p = PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), new() { Utf16 = true } ).Pattern!;
			foreach ( var item in new[] { (Subject: "\ud800ab", Invalid: false), (Subject: "z\ud800b", Invalid: true) } ) {
				var native = PcreNative16Oracle.ExecutePartial( Units( source, 3 ), Units( item.Subject, 3 ), 3, mode, start: 2, jit: 0, mask: anchored ? 1 : 0 ); var result = p.MatchPartial( item.Subject.AsMemory(), (PcrePartialMode)mode, new() { Anchored = anchored }, 2 );
				if ( item.Invalid ) { Assert.Equal( "X", native.Kind ); Assert.Equal( PcreWordDiagnosticCode.InvalidUtf16Subject, result.Diagnostic?.Code ); Assert.Equal( 1, result.Diagnostic?.CodeUnitOffset ); Assert.Null( result.Match ); Assert.Null( result.PartialRange ); }
				else { Assert.True( result.IsSuccess ); Assert.Equal( native.Kind, Kind( result.Kind ) ); Assert.Equal( native.Range, Range( result.PartialRange ?? result.Match?.Captures[0] ) ); }
			}
		} }
	}
	private sealed class Unreadable<T> : MemoryManager<T> {
		internal ReadOnlyMemory<T> View => CreateMemory( 1 );
		public override Span<T> GetSpan() => throw new InvalidOperationException( "Unexpected subject access." );
		public override MemoryHandle Pin( int elementIndex = 0 ) => throw new InvalidOperationException();
		public override void Unpin() { }
		protected override void Dispose( bool disposing ) { }
	}
}
