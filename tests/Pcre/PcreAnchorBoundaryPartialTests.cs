using System.Buffers;
using System.Text;
using Icod.Expressions.Pcre;
using Icod.Expressions.PackageSmoke;
using Xunit;

namespace Icod.Expressions.Tests.Pcre;

public sealed class PcreAnchorBoundaryPartialTests {
	private static readonly (string Source, string Subject)[] Fixtures = BuildFixtures();
	private static (string Source, string Subject)[] BuildFixtures() {
		var fixtures = new List<(string, string)>();
		foreach ( var source in new[] {
			"\\A",
			"\\zX",
			"\\b\\zX",
			"(*CRLF)\\b$X",
			"(*CRLF)(?m:$)a",
			"^",
			"$",
			"\\z",
			"\\Z",
			"\\G",
			"\\b",
			"\\B",
			"\\K",
			"^a",
			"\\Aa",
			"a\\A",
			"\\Gabc",
			"a\\G",
			"a$",
			"a\\z",
			"a\\Z",
			"a\\b",
			"a\\B",
			"\\ba",
			"\\Ba",
			"ab\\Kcd|b",
			"a\\K",
			"(a)\\K(b)|a",
			"(?<x>a)\\K(?<y>b)|a",
			"(?:a\\K)*X|a",
			"(?>a\\K)b|a",
			"a*\\K",
			"a\\K\\b",
			"a\\K$",
			"a\\K\\z",
			"(?m:^)",
			"(?m:$)",
			"(?m:^a$)",
			"(*CRLF)a$",
			"(*CRLF)a\\Z",
			"(*CRLF)(?m:a$)",
			"(*ANYCRLF)(?m:^a$)",
			"(*ANY)(?m:^a$)",
			"(*CR)(?m:^a$)",
			"(*NUL)(?m:^a$)",
			"(?U)a*$",
			"(?U:a*?)$",
			"\\b.*",
			"(?s:.*)\\b",
			"(?s:.*)\\B",
			"a\\b|b",
			"a\\A|b"
		} ) {
			foreach ( var subject in new[] { "", "a", "aa", "ab", "abc", "\n", "a\n", "a\r", "a\r\n", "\r\na", "!a", "a!", "é", "😀", "á", "🇦🇧🇨", "a\u0085", "a\u2028", "a\u0000" } ) { fixtures.Add( (source, subject) ); }
		}
		return fixtures.ToArray();
	}
	[Theory][InlineData(0,1)][InlineData(0,2)][InlineData(1,1)][InlineData(1,2)][InlineData(2,1)][InlineData(2,2)][InlineData(3,1)][InlineData(3,2)]
	public void AnchorBoundaryAndResetSeedsMatchNative(int profile,int mode) { foreach(var item in Fixtures) { Compare(item.Source,item.Subject,profile,mode); } }
	public static IEnumerable<object[]> NativeCases() {
		for ( var fixture = 0; fixture < Fixtures.Length; fixture++ ) { foreach ( var profile in Enumerable.Range( 0, 4 ) ) { foreach ( var mode in new[] { 1, 2 } ) { yield return new object[] { fixture, profile, mode }; } } }
	}
	[Theory][MemberData( nameof( NativeCases ) )]
	public void NativeAnchorBoundaryResetMatrix( int fixture, int profile, int mode ) {
		var item = Fixtures[fixture];
		foreach ( var flags in new[] { 0, 1, 4, 8, 12, 16, 24, 32, 64, 128, 129, 256, 512, 1024, 1792, 384 } ) { foreach ( var context in new[] { false, true } ) { Compare( item.Source, item.Subject, profile, mode, flags, context ); } }
		Compare( "(*NO_JIT)" + item.Source, item.Subject, profile, mode ); Compare( "(*NO_JIT)(*NO_START_OPT)" + item.Source, item.Subject, profile, mode );
	}
	private static PcreMatchPolicy Policy( int mask ) => new() { Anchored = ( mask & 1 ) != 0, EndAnchored = ( mask & 2 ) != 0, NotEmpty = ( mask & 4 ) != 0, NotEmptyAtStart = ( mask & 8 ) != 0, NotBol = ( mask & 16 ) != 0, NotEol = ( mask & 32 ) != 0 };
	private static PcreByteOptions ByteOptions( int profile, int flags, bool context, int defaults = 0 ) => new() {
		Utf8 = ( profile & 1 ) != 0, Caseless = ( flags & 1 ) != 0, CaselessRestricted = ( flags & 2 ) != 0, FirstLine = ( flags & 4 ) != 0, NoStartOptimize = ( flags & 8 ) != 0,
		NoAutoPossess = ( flags & 16 ) != 0, NoDotStarAnchor = ( flags & 32 ) != 0, DotAll = ( flags & 64 ) != 0, Ucp = ( flags & 128 ) != 0, Multiline = ( flags & 256 ) != 0, DollarEndOnly = ( flags & 512 ) != 0, AltCircumflex = ( flags & 1024 ) != 0,
		AnyCrLfNewline = context, BsrAnyCrLf = context, Anchored = ( defaults & 1 ) != 0, EndAnchored = ( defaults & 2 ) != 0, NotEmpty = ( defaults & 4 ) != 0,
		NotEmptyAtStart = ( defaults & 8 ) != 0, NotBol = ( defaults & 16 ) != 0, NotEol = ( defaults & 32 ) != 0
	};
	private static PcreWordOptions WordOptions( int profile, int flags, bool context, int defaults = 0 ) => new() {
		Utf16 = ( profile & 1 ) != 0, Caseless = ( flags & 1 ) != 0, CaselessRestricted = ( flags & 2 ) != 0, FirstLine = ( flags & 4 ) != 0, NoStartOptimize = ( flags & 8 ) != 0,
		NoAutoPossess = ( flags & 16 ) != 0, NoDotStarAnchor = ( flags & 32 ) != 0, DotAll = ( flags & 64 ) != 0, Ucp = ( flags & 128 ) != 0, Multiline = ( flags & 256 ) != 0, DollarEndOnly = ( flags & 512 ) != 0, AltCircumflex = ( flags & 1024 ) != 0,
		AnyCrLfNewline = context, BsrAnyCrLf = context, Policy = Policy( defaults )
	};
	private static ushort[] Units( string text, int profile ) => profile < 2
		? Encoding.UTF8.GetBytes( text ).Select( value => (ushort)value ).ToArray() : text.Select( value => (ushort)value ).ToArray();
	private static string Range( PcreByteCapture? value ) => value is { } r ? FormattableString.Invariant( $"{r.ByteIndex}:{r.ByteLength}" ) : "";
	private static string Range( PcreWordCapture? value ) => value is { } r ? FormattableString.Invariant( $"{r.CodeUnitIndex}:{r.CodeUnitLength}" ) : "";
	private static string Kind( PcrePartialMatchKind kind ) => kind switch { PcrePartialMatchKind.Complete => "M", PcrePartialMatchKind.Partial => "P", PcrePartialMatchKind.NoMatch => "N", _ => "X" };
	private static PcreNativePartialProtocol Compare( string source, string subject, int profile, int mode, int flags = 0, bool context = false, int defaults = 0, int mask = 0, int start = 0 ) {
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
		var native = PcreNative16Oracle.ExecutePartial( Units( source, profile ), Units( subject, profile ), profile, mode, (uint)start, jit: deferredRawDotAll || deferredExpression ? 0u : 7u, defaults: defaults, mask: mask,
			flags: ( ( flags & 1 ) != 0 ? 8u : 0u ) | ( ( flags & 4 ) != 0 ? 0x100u : 0u ) | ( ( flags & 8 ) != 0 ? 0x10000u : 0u ) | ( ( flags & 16 ) != 0 ? 0x4000u : 0u ) | ( ( flags & 32 ) != 0 ? 0x8000u : 0u )
				| ( ( flags & 64 ) != 0 ? 0x20u : 0u ) | ( ( flags & 128 ) != 0 ? 0x20000u : 0u )
				| ( ( flags & 256 ) != 0 ? 0x400u : 0u ) | ( ( flags & 512 ) != 0 ? 0x10u : 0u ) | ( ( flags & 1024 ) != 0 ? 0x200000u : 0u ),
			extras: ( flags & 2 ) != 0 ? 0x80u : 0u, anyCrLfNewline: context, bsrAnyCrLf: context );
		var deferredFirstLine = mode != 0 && ( flags & 4 ) != 0 && ( flags & 8 ) == 0 && ( ( defaults | mask ) & 1 ) == 0
			&& !source.Contains( "(*NO_START_OPT)", StringComparison.Ordinal ) && !source.Contains( "(*NO_JIT)", StringComparison.Ordinal );
		if ( profile < 2 ) {
			var compile = PcreByteCompiler.Compile( Encoding.UTF8.GetBytes( source ), ByteOptions( profile, flags, context, defaults ) ); Assert.True( compile.IsSuccess, compile.Diagnostic?.ToString() );
			var result = mode == 0 ? Complete( compile.Pattern!.Match( Encoding.UTF8.GetBytes( subject ), Policy( mask ), start ) ) : compile.Pattern!.MatchPartial( Encoding.UTF8.GetBytes( subject ), (PcrePartialMode)mode, Policy( mask ), start );
			if ( deferredExpression ) { Assert.Equal( "UnsupportedMatchMode", result.Diagnostic?.Code.ToString() ); Assert.Null( result.Match ); Assert.Null( result.PartialRange ); return native; }
			if ( native.Kind == "X" ) { Assert.Equal( -34, native.Code ); Assert.Equal( PcreByteDiagnosticCode.InvalidMatchOptions, result.Diagnostic?.Code ); Assert.Null( result.PartialRange ); Assert.Null( result.Match ); return native; }
			if ( deferredFirstLine || deferredRawDotAll || deferredStartStudy || deferredLeadingEnd ) { Assert.Equal( PcreByteDiagnosticCode.UnsupportedMatchMode, result.Diagnostic?.Code ); Assert.Null( result.PartialRange ); Assert.Null( result.Match ); return native; }
			Assert.True( result.IsSuccess, result.Diagnostic?.ToString() ); Assert.Equal( native.CaptureCount, (uint)compile.Pattern.CaptureInfo.CaptureCount );
			Assert.True( (native.Kind, native.Range, native.Captures) == (Kind( result.Kind ), Range( result.PartialRange ?? result.Match?.Captures[0] ), result.Match is { } match ? String.Join( ",", match.Captures.Select( value => value is null ? "-" : Range( value ) ) ) : ""), $"{source} / {subject} / profile={profile} mode={mode} flags={flags} defaults={defaults} mask={mask} start={start}: native={native.Protocol} actual={result.Kind} {Range( result.PartialRange ?? result.Match?.Captures[0] )}" );
			if ( result.Match is { } completed ) { Assert.Null( result.PartialRange ); Assert.Same( compile.Pattern.CaptureInfo, completed.CaptureInfo ); }
			if ( result.PartialRange is not null ) { Assert.Null( result.Match ); }
		} else {
			var compile = PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), WordOptions( profile, flags, context, defaults ) ); Assert.True( compile.IsSuccess, compile.Diagnostic?.ToString() );
			var result = mode == 0 ? Complete( compile.Pattern!.Match( subject.AsMemory(), Policy( mask ), start ) ) : compile.Pattern!.MatchPartial( subject.AsMemory(), (PcrePartialMode)mode, Policy( mask ), start );
			if ( deferredExpression ) { Assert.Equal( "UnsupportedMatchMode", result.Diagnostic?.Code.ToString() ); Assert.Null( result.Match ); Assert.Null( result.PartialRange ); return native; }
			if ( native.Kind == "X" ) { Assert.Equal( -34, native.Code ); Assert.Equal( PcreWordDiagnosticCode.InvalidMatchOptions, result.Diagnostic?.Code ); Assert.Null( result.PartialRange ); Assert.Null( result.Match ); return native; }
			if ( deferredFirstLine || deferredRawDotAll || deferredStartStudy || deferredLeadingEnd ) { Assert.Equal( PcreWordDiagnosticCode.UnsupportedMatchMode, result.Diagnostic?.Code ); Assert.Null( result.PartialRange ); Assert.Null( result.Match ); return native; }
			Assert.True( result.IsSuccess, result.Diagnostic?.ToString() ); Assert.Equal( native.CaptureCount, (uint)compile.Pattern.CaptureInfo.CaptureCount );
			Assert.True( (native.Kind, native.Range, native.Captures) == (Kind( result.Kind ), Range( result.PartialRange ?? result.Match?.Captures[0] ), result.Match is { } match ? String.Join( ",", match.Captures.Select( value => value is null ? "-" : Range( value ) ) ) : ""), $"{source} / {subject} / profile={profile} mode={mode} flags={flags} defaults={defaults} mask={mask} start={start}: native={native.Protocol} actual={result.Kind} {Range( result.PartialRange ?? result.Match?.Captures[0] )}" );
			if ( result.Match is { } completed ) { Assert.Null( result.PartialRange ); Assert.Same( compile.Pattern.CaptureInfo, completed.CaptureInfo ); }
			if ( result.PartialRange is not null ) { Assert.Null( result.Match ); }
		}
		return native;
	}
	private static PcreBytePartialMatchResult Complete( PcreByteMatchResult result ) => new( result.Match, null, result.Diagnostic );
	private static PcreWordPartialMatchResult Complete( PcreWordMatchResult result ) => new( result.Match, null, result.Diagnostic );	[Theory]
	[InlineData( 0 )][InlineData( 1 )][InlineData( 2 )][InlineData( 3 )]
	public void WorkErrorsAndCancellationDiscardAnyRecordedRepeatFrontier( int profile ) {
		foreach ( var item in new (string Source, string Subject)[] { (Source: @"(a)\Kb|a", Subject: "a"), (@"a\b", "a"), (@"a\B", "a"), (@"a\Z", "a\n"), ("(*CRLF)a$", "a\r"), (@"(*NO_JIT)(*NO_START_OPT)\Aa", "") } ) {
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
			var source = retainFirst ? String.Concat( new string( 'a', 1500 ), "\\KX|(a|aa)*\\KX" ) : "(a|aa)*\\KX";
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
	[Theory]
	[InlineData( 0 )][InlineData( 1 )][InlineData( 2 )][InlineData( 3 )]
	public async Task OwnedViewsAndConcurrentCallsPreserveRepeatCaptures( int profile ) {
		if ( profile < 2 ) {
			var source = Encoding.UTF8.GetBytes( "_(😀)\\KX|(😀)_" ); var p = PcreByteCompiler.Compile( source.AsMemory( 1, source.Length - 2 ), ByteOptions( profile, 0, false ) ).Pattern!; Array.Fill( source, (byte)'x' );
			var data = Encoding.UTF8.GetBytes( "_z😀_" ); var saved = p.MatchPartial( data.AsMemory( 1, data.Length - 2 ), PcrePartialMode.Soft ); Array.Fill( data, (byte)'x' );
			var rows = await Task.WhenAll( Enumerable.Range( 0, 32 ).Select( i => Task.Run( () => p.MatchPartial( "z😀"u8.ToArray(), i % 2 == 0 ? PcrePartialMode.Soft : PcrePartialMode.Hard ) ) ) );
			for ( var i = 0; i < rows.Length; i++ ) { Assert.Equal( i % 2 == 0 ? PcrePartialMatchKind.Complete : PcrePartialMatchKind.Partial, rows[i].Kind ); }
			Assert.Equal( new PcreByteCapture( 1, 4 ), saved.Match!.Captures[0] ); Assert.Null( saved.Match.Captures[1] ); Assert.Equal( new PcreByteCapture( 1, 4 ), saved.Match.Captures[2] ); Assert.Same( p.CaptureInfo, saved.Match.CaptureInfo ); Assert.NotNull( p.Match( "z😀"u8.ToArray() ).Match );
		} else {
			var source = "_(😀)\\KX|(😀)_".ToCharArray(); var p = PcreWordSequenceCompiler.CompileSequence( source.AsMemory( 1, source.Length - 2 ), WordOptions( profile, 0, false ) ).Pattern!; Array.Fill( source, 'x' );
			var data = "_z😀_".ToCharArray(); var saved = p.MatchPartial( data.AsMemory( 1, data.Length - 2 ), PcrePartialMode.Soft ); Array.Fill( data, 'x' );
			var rows = await Task.WhenAll( Enumerable.Range( 0, 32 ).Select( i => Task.Run( () => p.MatchPartial( "z😀".AsMemory(), i % 2 == 0 ? PcrePartialMode.Soft : PcrePartialMode.Hard ) ) ) );
			for ( var i = 0; i < rows.Length; i++ ) { Assert.Equal( i % 2 == 0 ? PcrePartialMatchKind.Complete : PcrePartialMatchKind.Partial, rows[i].Kind ); }
			Assert.Equal( new PcreWordCapture( 1, 2 ), saved.Match!.Captures[0] ); Assert.Null( saved.Match.Captures[1] ); Assert.Equal( new PcreWordCapture( 1, 2 ), saved.Match.Captures[2] ); Assert.Same( p.CaptureInfo, saved.Match.CaptureInfo ); Assert.NotNull( p.Match( "z😀".AsMemory() ).Match );
		}
	}
	public static IEnumerable<object[]> PolicyCases() {
		foreach ( var item in new (string Source, string Subject)[] { ("^a$", "a"), (@"\Aa", ""), (@"\zX", ""), ("(*CRLF)(?m:$)a", "\r"), (@"\Gabc", "ab"), (@"a\b", "a"), (@"\B", "a"), (@"a\K", "a"), (@"(a)\K(b)|a", "a"), ("(*CRLF)a$", "a\r"), (@"a\Z", "a\n"), (@"(*NO_JIT)\b", ""), (@"😀\K\b", "z😀") } ) {
			foreach ( var profile in Enumerable.Range( 0, 4 ) ) { foreach ( var mode in new[] { 1, 2 } ) { foreach ( var defaults in new[] { 0, 1, 2, 4, 8, 16, 32, 63 } ) { yield return new object[] { item.Source, item.Subject, profile, mode, defaults }; } } }
		}
	}
	[Theory][MemberData( nameof( PolicyCases ) )]
	public void AllMasksAndStartsKeepAnchorAndReportedStartPolicies( string source, string subject, int profile, int mode, int defaults ) {
		var units = Units( subject, profile );
		for ( var start = 0; start <= units.Length; start++ ) {
			if ( ( profile & 1 ) != 0 && start < units.Length && ( profile < 2 ? ( units[start] & 0xC0 ) == 0x80 : Char.IsLowSurrogate( (char)units[start] ) ) ) { continue; }
			foreach ( var flags in new[] { 0, 8, 128, 136 } ) { for ( var mask = 0; mask < 64; mask++ ) { Compare( source, subject, profile, mode, flags, true, defaults, mask, start ); } }
		}
	}
	public static IEnumerable<object[]> PackageCases() => PcreAnchorBoundaryPartialSmoke.All.Select( item => new object[] { item.Id } );
	[Theory][MemberData( nameof( PackageCases ) )]
	public void PackageProtocolsKeepNativeAnchorAndResetRanges( int id ) {
		var item = PcreAnchorBoundaryPartialSmoke.All.Single( item => item.Id == id ); Assert.Equal( item.Expected, PcreAnchorBoundaryPartialSmoke.Run( item ) );
		if ( item.Pattern != "a(?=b)" ) { Compare( item.Pattern, item.Subject, item.Profile, item.Mode ); }
	}
	[Theory][InlineData( 0 )][InlineData( 1 )][InlineData( 2 )][InlineData( 3 )]
	public void PackageCancellationAndReusePreserveResetState( int profile ) => PcreAnchorBoundaryPartialSmoke.VerifyCancellationAndReuse( profile );
	[Theory][InlineData( 0 )][InlineData( 1 )][InlineData( 2 )][InlineData( 3 )]
	public void CompleteCallsRetainOriginalAnchorAndResetBehavior( int profile ) { foreach ( var item in Fixtures ) { foreach ( var flags in new[] { 0, 1, 128, 256, 512, 1024 } ) { Compare( item.Source, item.Subject, profile, 0, flags, true ); } } }
	[Fact]
	public void StartStudyAndDeferredTreeGuardsPrecedeSubjectSpans() {
		using var bytes = new Unreadable<byte>(); using var words = new Unreadable<char>();
		foreach ( var source in new[] { @"\b", @"\A", @"a\B" } ) {
			var b = PcreByteCompiler.Compile( Encoding.UTF8.GetBytes( source ) ).Pattern!; var w = PcreWordSequenceCompiler.CompileSequence( source.AsMemory() ).Pattern!;
			Assert.Equal( PcreByteDiagnosticCode.UnsupportedMatchMode, b.MatchPartial( bytes.View, PcrePartialMode.Soft, new() { Anchored = true } ).Diagnostic?.Code );
			Assert.Equal( PcreWordDiagnosticCode.UnsupportedMatchMode, w.MatchPartial( words.View, PcrePartialMode.Hard, new() { Anchored = true } ).Diagnostic?.Code );
			Assert.Equal( PcreByteDiagnosticCode.InvalidMatchOptions, b.MatchPartial( bytes.View, PcrePartialMode.Hard, new() { Anchored = true, EndAnchored = true } ).Diagnostic?.Code );
		}
		foreach ( var source in new[] { @"\zX", "(*CRLF)(?m:$)a", @"(?>\z)X", @"(a?|\Z)X", @"(*CRLF)\b$X" } ) {
			var b = PcreByteCompiler.Compile( Encoding.UTF8.GetBytes( source ) ).Pattern!; var w = PcreWordSequenceCompiler.CompileSequence( source.AsMemory() ).Pattern!;
			Assert.Equal( PcreByteDiagnosticCode.UnsupportedMatchMode, b.MatchPartial( bytes.View, PcrePartialMode.Soft ).Diagnostic?.Code ); Assert.Equal( PcreWordDiagnosticCode.UnsupportedMatchMode, w.MatchPartial( words.View, PcrePartialMode.Hard ).Diagnostic?.Code );
		}
		foreach ( var source in new[] { @"^a(?=b)", @"a\K(?<=a)b", @"(a)\K\1", @"\b(?<x>a)(?&x)", @"a\K(?(1)b|c)(a)", @"a$(*PRUNE)", @"(*NO_START_OPT)(*script_run:a)\K" } ) {
			var b = PcreByteCompiler.Compile( Encoding.UTF8.GetBytes( source ) ); var w = PcreWordSequenceCompiler.CompileSequence( source.AsMemory() ); Assert.True( b.IsSuccess, source ); Assert.True( w.IsSuccess, source );
			Assert.Equal( PcreByteDiagnosticCode.UnsupportedMatchMode, b.Pattern!.MatchPartial( bytes.View, PcrePartialMode.Soft ).Diagnostic?.Code ); Assert.Equal( PcreWordDiagnosticCode.UnsupportedMatchMode, w.Pattern!.MatchPartial( words.View, PcrePartialMode.Hard ).Diagnostic?.Code );
		}
	}
	[Theory][InlineData( 0 )][InlineData( 1 )][InlineData( 2 )][InlineData( 3 )]
	public void ScalarStartsAndEliminatedBoundaryContextRemainNative( int profile ) {
		foreach ( var subject in new[] { "a\u0301b", "z😀", "🇦🇧🇨", "\r\na", "\ud800" } ) {
			if ( subject == "\ud800" && profile != 2 ) { continue; }
			var units = Units( subject, profile );
			for ( var start = 0; start <= units.Length; start++ ) {
				if ( ( profile & 1 ) != 0 && start < units.Length && ( profile < 2 ? ( units[start] & 0xC0 ) == 0x80 : Char.IsLowSurrogate( (char)units[start] ) ) ) { continue; }
				foreach ( var source in new[] { @"\b\X", @"\B\X", @"(?:\b){0}\X", @"(?:\A){0}\X", @"\X\K\B", @"(\X)\KX|\X" } ) {
					foreach ( var mode in new[] { 1, 2 } ) { foreach ( var flags in new[] { 0, 8, 128, 136 } ) { Compare( source, subject, profile, mode, flags, start: start ); Compare( "(*NO_JIT)(*NO_START_OPT)" + source, subject, profile, mode, flags, mask: 1, start: start ); } }
				}
			}
		}
	}
	public static IEnumerable<object[]> ReducedNativeCases() {
		var assembly = typeof( PcreAnchorBoundaryPartialTests ).Assembly;
		using var queries = new StreamReader( assembly.GetManifestResourceStream( "Icod.Expressions.Tests.Pcre.AnchorBoundaryQueries" )! );
		using var protocols = new StreamReader( assembly.GetManifestResourceStream( "Icod.Expressions.Tests.Pcre.AnchorBoundaryProtocols" )! );
		while ( queries.ReadLine() is { } query ) { yield return new object[] { query, protocols.ReadLine()! }; }
		Assert.Null( protocols.ReadLine() );
	}
	[Theory][MemberData( nameof( ReducedNativeCases ) )]
	public void IndependentCProtocolsRetainDispatchAndOriginalEndpoints( string query, string expected ) {
		var fields = query.Split( '|' ); var profile = Int32.Parse( fields[1], System.Globalization.CultureInfo.InvariantCulture );
		var digits = profile < 2 ? 2 : 4;
		ushort[] ParseUnits( string hex ) => hex == "-" ? [] : Enumerable.Range( 0, hex.Length / digits ).Select( i => Convert.ToUInt16( hex.Substring( i * digits, digits ), 16 ) ).ToArray();
		var native = PcreNative16Oracle.ExecutePartial( ParseUnits( fields[6] ), ParseUnits( fields[7] ), profile, Int32.Parse( fields[5], System.Globalization.CultureInfo.InvariantCulture ), start: UInt32.Parse( fields[8], System.Globalization.CultureInfo.InvariantCulture ), mask: Int32.Parse( fields[4], System.Globalization.CultureInfo.InvariantCulture ), jit: UInt32.Parse( fields[2], System.Globalization.CultureInfo.InvariantCulture ) );
		Assert.Equal( String.Join( "|", expected.Split( '|' ).Skip( 6 ) ), native.Protocol );
	}
	private sealed class Unreadable<T> : MemoryManager<T> {
		internal ReadOnlyMemory<T> View => CreateMemory( 1 );
		public override Span<T> GetSpan() => throw new InvalidOperationException( "Unexpected subject access." );
		public override MemoryHandle Pin( int elementIndex = 0 ) => throw new InvalidOperationException();
		public override void Unpin() { }
		protected override void Dispose( bool disposing ) { }
	}
}
