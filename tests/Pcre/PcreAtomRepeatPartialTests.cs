using System.Buffers;
using System.Text;
using Icod.Expressions.PackageSmoke;
using Icod.Expressions.Pcre;
using Xunit;

namespace Icod.Expressions.Tests.Pcre;

public sealed class PcreAtomRepeatPartialTests {
	private static readonly (string Source, string Subject)[] Fixtures = [
		("a.", "a"), ("a.", "ab"), ("a[bc]", "a"), ("a[bc]", "ac"), ("a[^bc]", "a"),
		(@"a\d", "a"), (@"a\p{L}", "a"), (@"[\p{L}]+X", "ΣΣ"), (@"a\h", "a"),
		("a(?[ [a-z] & [aeiou] ])", "a"), ("(?[ [a-z] & [aeiou] ])+X", "ae"),
		("a*", ""), ("a*", "a"), ("a+", ""), ("a+", "aa"), ("a+?", "aa"),
		("ab?", "a"), ("ab??", "a"), ("a{0,2}", "a"), ("a{1,2}", "a"), ("a{2}", "a"), ("a{0}", ""),
		("ab+|a", "ab"), ("a+?b|a", "aa"), ("[ab]+?b", "ab"), ("[ab]{1,3}X|ab", "ab"),
		("a{1,3}?X|a", "a"), ("(?:ab){1,3}X|ab", "ab"),
		("(a|ab)+c", "a"), ("(a|ab)+c", "aba"), ("(ab|a)+?c", "aba"),
		("(a?)*", ""), ("(a?)*", "a"), ("(a|)*", ""), ("(a|)*", "a"), ("(a|ab){0,2}c", "a"),
		("(a?){2,3}b", ""), ("(a?){2,3}b", "aa"), ("(?:a?b?)*X", "ab"), ("((a|ab)+)(c)", "aba"),
		("(?<x>a|ab){1,3}c|(?<y>ab)", "ab"), ("(?J)(?<x>a)+(?<x>b)?", "aab"),
		("a*?b", ""), ("a*?b", "a"), ("(a*?)*?b", "a"), ("(a*)*", "a"),
		("(*NO_START_OPT)(a+)+X", "aaaa"), ("(*NO_AUTO_POSSESS)a*?", "a"),
		(".*b|a", "a"), (".*b|a", "a\nb"), (".*?b", "a\nb"), (".*", ""), ("(?s:.*)b|a", "a"),
		("(*CRLF).", "\r"), ("(*CRLF)a.", "a\r"), ("(*CRLF)a.{1,2}", "a\r"), ("(*CRLF).*?X", "a\r"),
		("(*CRLF)(?s:.)", "\r"), ("(*ANYCRLF)a.", "a\r"), ("(*ANY)a.", "a\r"),
		("(*CR)a.", "a\r"), ("(*LF)a.", "a\r"), (@"[^\r\n]+X", "a"),
		("(?:😀|a)+X", "😀a"), (".{1,3}?X|😀", "😀"), ("(?i:[KΣ])+X|Kς", "Kς"),
		("(ab)+", "ab"), ("a{2,3}", "aaa"), ("(a|ab){2,3}?X|aa", "aa"), ("(a|ab){0}", ""),
		("a[^bc]*X", "ad"), (@"a\p{Any}*?X", "ab"), ("(a?b?){1,2}X|a", "a"), ("(a+?)+?X|a", "aa"),
		("[ab]*c|b", "ab"), ("[ab]*?c|b", "ab"), ("(ab){2,3}|ab", "ab"), ("(ab){2,3}?|ab", "ab"), ("(.*)", ""), ("(?:.)*", ""), ("(.)*", ""), ("(?:.*)*", ""), (".*|()", ""),
		(".{0,2}", "a"), ("(?s:.{0,2})", "a"), ("(*NO_AUTO_POSSESS)(?s:.{0,2})", "a"),
		("(*NO_JIT)(?s:.{0,2})", "a"), ("(?:.{0,2})", "a"), ("(.{0,2})", "a"), (@"\p{Any}*", ""), (@"[\s\S]*", ""), (@"[\d\D]*", ""), (@"[\p{Any}]*", ""),
		(@"[\x00-\xff]*", ""), ("a(?[ [a] & ![a] ])", "a"), ("(?[ [a] | ![a] ])*", "")
	];
	[Theory]
	[InlineData( 0, 1 )][InlineData( 0, 2 )][InlineData( 1, 1 )][InlineData( 1, 2 )]
	[InlineData( 2, 1 )][InlineData( 2, 2 )][InlineData( 3, 1 )][InlineData( 3, 2 )]
	public void ConsumingAtomsAndRepeatsUseNativeEofPriority( int profile, int mode ) {
		foreach ( var item in Fixtures ) { Compare( item.Source, item.Subject, profile, mode ); }
	}
	public static IEnumerable<object[]> NativeCases() {
		foreach ( var fixture in Enumerable.Range( 0, Fixtures.Length ) ) {
			foreach ( var profile in Enumerable.Range( 0, 4 ) ) {
				foreach ( var mode in new[] { 1, 2 } ) {
					foreach ( var flags in new[] { 0, 1, 2, 3, 4, 8, 12, 16, 24, 32, 64, 128, 129, 137 } ) {
						foreach ( var context in new[] { false, true } ) { yield return new object[] { fixture, profile, mode, flags, context }; }
					}
				}
			}
		}
	}
	[Theory]
	[MemberData( nameof( NativeCases ) )]
	public void AtomAndRepeatPathsPreserveNativePriorityCapturesAndSettings( int fixture, int profile, int mode, int flags, bool context ) {
		var item = Fixtures[fixture]; Compare( item.Source, item.Subject, profile, mode, flags, context );
	}
	private static PcreMatchPolicy Policy( int mask ) => new() { Anchored = ( mask & 1 ) != 0, EndAnchored = ( mask & 2 ) != 0, NotEmpty = ( mask & 4 ) != 0, NotEmptyAtStart = ( mask & 8 ) != 0, NotBol = ( mask & 16 ) != 0, NotEol = ( mask & 32 ) != 0 };
	private static PcreByteOptions ByteOptions( int profile, int flags, bool context, int defaults = 0 ) => new() {
		Utf8 = ( profile & 1 ) != 0, Caseless = ( flags & 1 ) != 0, CaselessRestricted = ( flags & 2 ) != 0, FirstLine = ( flags & 4 ) != 0, NoStartOptimize = ( flags & 8 ) != 0,
		NoAutoPossess = ( flags & 16 ) != 0, NoDotStarAnchor = ( flags & 32 ) != 0, DotAll = ( flags & 64 ) != 0, Ucp = ( flags & 128 ) != 0,
		AnyCrLfNewline = context, BsrAnyCrLf = context, Anchored = ( defaults & 1 ) != 0, EndAnchored = ( defaults & 2 ) != 0, NotEmpty = ( defaults & 4 ) != 0,
		NotEmptyAtStart = ( defaults & 8 ) != 0, NotBol = ( defaults & 16 ) != 0, NotEol = ( defaults & 32 ) != 0
	};
	private static PcreWordOptions WordOptions( int profile, int flags, bool context, int defaults = 0 ) => new() {
		Utf16 = ( profile & 1 ) != 0, Caseless = ( flags & 1 ) != 0, CaselessRestricted = ( flags & 2 ) != 0, FirstLine = ( flags & 4 ) != 0, NoStartOptimize = ( flags & 8 ) != 0,
		NoAutoPossess = ( flags & 16 ) != 0, NoDotStarAnchor = ( flags & 32 ) != 0, DotAll = ( flags & 64 ) != 0, Ucp = ( flags & 128 ) != 0,
		AnyCrLfNewline = context, BsrAnyCrLf = context, Policy = Policy( defaults )
	};
	private static ushort[] Units( string text, int profile ) => profile < 2
		? Encoding.UTF8.GetBytes( text ).Select( value => (ushort)value ).ToArray() : text.Select( value => (ushort)value ).ToArray();
	private static string Range( PcreByteCapture? value ) => value is { } r ? FormattableString.Invariant( $"{r.ByteIndex}:{r.ByteLength}" ) : "";
	private static string Range( PcreWordCapture? value ) => value is { } r ? FormattableString.Invariant( $"{r.CodeUnitIndex}:{r.CodeUnitLength}" ) : "";
	private static string Kind( PcrePartialMatchKind kind ) => kind switch { PcrePartialMatchKind.Complete => "M", PcrePartialMatchKind.Partial => "P", PcrePartialMatchKind.NoMatch => "N", _ => "X" };
	private static PcreNativePartialProtocol Compare( string source, string subject, int profile, int mode, int flags = 0, bool context = false, int defaults = 0, int mask = 0, int start = 0 ) {
		var deferredExpression = mode != 0 && ( source == "(?[ [a-z] & [aeiou] ])+X" || source == "(?[ [a] | ![a] ])*" );
		var rawBoundedSources = new[] { "(*CRLF)a.{1,2}", ".{0,2}", "(?s:.{0,2})", "(*NO_AUTO_POSSESS)(?s:.{0,2})", "(*NO_JIT)(?s:.{0,2})", "(?:.{0,2})", "(.{0,2})" };
		var deferredRawDotAll = mode != 0 && ( profile & 1 ) == 0 && ( mask & 1 ) == 0
			&& !source.Contains( "(*NO_JIT)", StringComparison.Ordinal ) && rawBoundedSources.Contains( source, StringComparer.Ordinal )
			&& ( ( flags & 64 ) != 0 || source.Contains( "(?s:", StringComparison.Ordinal ) );
		var native = PcreNative16Oracle.ExecutePartial( Units( source, profile ), Units( subject, profile ), profile, mode, (uint)start, jit: deferredRawDotAll || deferredExpression ? 0u : 7u, defaults: defaults, mask: mask,
			flags: ( ( flags & 1 ) != 0 ? 8u : 0u ) | ( ( flags & 4 ) != 0 ? 0x100u : 0u ) | ( ( flags & 8 ) != 0 ? 0x10000u : 0u ) | ( ( flags & 16 ) != 0 ? 0x4000u : 0u ) | ( ( flags & 32 ) != 0 ? 0x8000u : 0u )
				| ( ( flags & 64 ) != 0 ? 0x20u : 0u ) | ( ( flags & 128 ) != 0 ? 0x20000u : 0u ),
			extras: ( flags & 2 ) != 0 ? 0x80u : 0u, anyCrLfNewline: context, bsrAnyCrLf: context );
		var deferredFirstLine = mode != 0 && ( flags & 4 ) != 0 && ( flags & 8 ) == 0 && ( ( defaults | mask ) & 1 ) == 0
			&& !source.Contains( "(*NO_START_OPT)", StringComparison.Ordinal ) && !source.Contains( "(*NO_JIT)", StringComparison.Ordinal );
		if ( profile < 2 ) {
			var compile = PcreByteCompiler.Compile( Encoding.UTF8.GetBytes( source ), ByteOptions( profile, flags, context, defaults ) ); Assert.True( compile.IsSuccess, compile.Diagnostic?.ToString() );
			var result = mode == 0 ? Complete( compile.Pattern!.Match( Encoding.UTF8.GetBytes( subject ), Policy( mask ), start ) ) : compile.Pattern!.MatchPartial( Encoding.UTF8.GetBytes( subject ), (PcrePartialMode)mode, Policy( mask ), start );
			if ( deferredExpression ) { Assert.Equal( "UnsupportedMatchMode", result.Diagnostic?.Code.ToString() ); Assert.Null( result.Match ); Assert.Null( result.PartialRange ); return native; }
			if ( native.Kind == "X" ) { Assert.Equal( -34, native.Code ); Assert.Equal( PcreByteDiagnosticCode.InvalidMatchOptions, result.Diagnostic?.Code ); Assert.Null( result.PartialRange ); Assert.Null( result.Match ); return native; }
			if ( deferredFirstLine || deferredRawDotAll ) { Assert.Equal( PcreByteDiagnosticCode.UnsupportedMatchMode, result.Diagnostic?.Code ); Assert.Null( result.PartialRange ); Assert.Null( result.Match ); return native; }
			Assert.True( result.IsSuccess, result.Diagnostic?.ToString() ); Assert.Equal( native.CaptureCount, (uint)compile.Pattern.CaptureInfo.CaptureCount );
			Assert.Equal( (native.Kind, native.Range, native.Captures), (Kind( result.Kind ), Range( result.PartialRange ?? result.Match?.Captures[0] ), result.Match is { } match ? String.Join( ",", match.Captures.Select( value => value is null ? "-" : Range( value ) ) ) : "") );
			if ( result.Match is { } completed ) { Assert.Null( result.PartialRange ); Assert.Same( compile.Pattern.CaptureInfo, completed.CaptureInfo ); }
			if ( result.PartialRange is not null ) { Assert.Null( result.Match ); }
		} else {
			var compile = PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), WordOptions( profile, flags, context, defaults ) ); Assert.True( compile.IsSuccess, compile.Diagnostic?.ToString() );
			var result = mode == 0 ? Complete( compile.Pattern!.Match( subject.AsMemory(), Policy( mask ), start ) ) : compile.Pattern!.MatchPartial( subject.AsMemory(), (PcrePartialMode)mode, Policy( mask ), start );
			if ( deferredExpression ) { Assert.Equal( "UnsupportedMatchMode", result.Diagnostic?.Code.ToString() ); Assert.Null( result.Match ); Assert.Null( result.PartialRange ); return native; }
			if ( native.Kind == "X" ) { Assert.Equal( -34, native.Code ); Assert.Equal( PcreWordDiagnosticCode.InvalidMatchOptions, result.Diagnostic?.Code ); Assert.Null( result.PartialRange ); Assert.Null( result.Match ); return native; }
			if ( deferredFirstLine || deferredRawDotAll ) { Assert.Equal( PcreWordDiagnosticCode.UnsupportedMatchMode, result.Diagnostic?.Code ); Assert.Null( result.PartialRange ); Assert.Null( result.Match ); return native; }
			Assert.True( result.IsSuccess, result.Diagnostic?.ToString() ); Assert.Equal( native.CaptureCount, (uint)compile.Pattern.CaptureInfo.CaptureCount );
			Assert.Equal( (native.Kind, native.Range, native.Captures), (Kind( result.Kind ), Range( result.PartialRange ?? result.Match?.Captures[0] ), result.Match is { } match ? String.Join( ",", match.Captures.Select( value => value is null ? "-" : Range( value ) ) ) : "") );
			if ( result.Match is { } completed ) { Assert.Null( result.PartialRange ); Assert.Same( compile.Pattern.CaptureInfo, completed.CaptureInfo ); }
			if ( result.PartialRange is not null ) { Assert.Null( result.Match ); }
		}
		return native;
	}
	private static PcreBytePartialMatchResult Complete( PcreByteMatchResult result ) => new( result.Match, null, result.Diagnostic );
	private static PcreWordPartialMatchResult Complete( PcreWordMatchResult result ) => new( result.Match, null, result.Diagnostic );
	public static IEnumerable<object[]> PolicyCases() {
		foreach ( var source in new[] { "a*", "ab?", "a{1,2}", "(a?)*", "(?:ab){1,3}X|ab", "(*CRLF)a.", "[ab]+?b", "(?s:.{0,2})" } ) {
			var fixture = Array.FindIndex( Fixtures, item => item.Source == source );
			foreach ( var profile in Enumerable.Range( 0, 4 ) ) { foreach ( var mode in new[] { 1, 2 } ) { foreach ( var defaults in new[] { 0, 1, 2, 4, 8, 16, 32, 63 } ) { yield return new object[] { fixture, profile, mode, defaults }; } } }
		}
	}
	[Theory]
	[MemberData( nameof( PolicyCases ) )]
	public void EveryCallerMaskAndValidStartKeepsRepeatAndEmptyPriority( int fixture, int profile, int mode, int defaults ) {
		var item = Fixtures[fixture]; var units = Units( item.Subject, profile );
		for ( var start = 0; start <= units.Length; start++ ) {
			if ( ( profile & 1 ) != 0 && start < units.Length && ( profile < 2 ? ( units[start] & 0xC0 ) == 0x80 : Char.IsLowSurrogate( (char)units[start] ) ) ) { continue; }
			for ( var mask = 0; mask < 64; mask++ ) { Compare( item.Source, item.Subject, profile, mode, 1, true, defaults, mask, start ); }
		}
	}
	public static IEnumerable<object[]> PackageCases() => PcreAtomRepeatPartialSmoke.All.Select( item => new object[] { item.Id } );
	[Theory]
	[MemberData( nameof( PackageCases ) )]
	public void CandidatePackageProtocolsKeepNativeAtomsRepeatsAndCaptureVectors( int id ) {
		var item = PcreAtomRepeatPartialSmoke.All.Single( item => item.Id == id ); Assert.Equal( item.Expected, PcreAtomRepeatPartialSmoke.Run( item ) );
		if ( item.Pattern != "a(?=b)" ) { Compare( item.Pattern, item.Subject, item.Profile, item.Mode, item.Flags, defaults: item.EndAnchored ? 2 : 0, start: item.Start ); }
	}
	[Theory]
	[InlineData( 0 )][InlineData( 1 )][InlineData( 2 )][InlineData( 3 )]
	public void PackageCancellationAndReuseCoverRepeatedGroups( int profile ) => PcreAtomRepeatPartialSmoke.VerifyCancellationAndReuse( profile );
	[Theory]
	[InlineData( 0 )][InlineData( 1 )][InlineData( 2 )][InlineData( 3 )]
	public void CompleteMatchRetainsItsOriginalLoweringAndWorkPolicies( int profile ) {
		foreach ( var item in Fixtures ) { foreach ( var flags in new[] { 0, 1, 8, 16, 24, 32, 64, 128 } ) { Compare( item.Source, item.Subject, profile, 0, flags, true ); } }
	}
	[Theory]
	[InlineData( 0 )][InlineData( 1 )][InlineData( 2 )][InlineData( 3 )]
	public void WorkErrorsAndCancellationDiscardAnyRecordedRepeatFrontier( int profile ) {
		foreach ( var item in new (string Source, string Subject)[] { (Source: "(a?)*X|a", Subject: "a"), ("(ab){1,3}X|ab", "ab"), ("(*CRLF)a.", "a\r"), ("[ab]*?c|b", "ab") } ) {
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
			var source = retainFirst ? String.Concat( new string( 'a', 1500 ), "X|(a|aa)*X" ) : "(a|aa)*X";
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
			var source = Encoding.UTF8.GetBytes( "_(😀)+X|(😀)_" ); var p = PcreByteCompiler.Compile( source.AsMemory( 1, source.Length - 2 ), ByteOptions( profile, 0, false ) ).Pattern!; Array.Fill( source, (byte)'x' );
			var data = Encoding.UTF8.GetBytes( "_z😀_" ); var saved = p.MatchPartial( data.AsMemory( 1, data.Length - 2 ), PcrePartialMode.Soft ); Array.Fill( data, (byte)'x' );
			var rows = await Task.WhenAll( Enumerable.Range( 0, 32 ).Select( i => Task.Run( () => p.MatchPartial( "z😀"u8.ToArray(), i % 2 == 0 ? PcrePartialMode.Soft : PcrePartialMode.Hard ) ) ) );
			for ( var i = 0; i < rows.Length; i++ ) { Assert.Equal( i % 2 == 0 ? PcrePartialMatchKind.Complete : PcrePartialMatchKind.Partial, rows[i].Kind ); }
			Assert.Equal( new PcreByteCapture( 1, 4 ), saved.Match!.Captures[0] ); Assert.Null( saved.Match.Captures[1] ); Assert.Equal( new PcreByteCapture( 1, 4 ), saved.Match.Captures[2] ); Assert.Same( p.CaptureInfo, saved.Match.CaptureInfo ); Assert.NotNull( p.Match( "z😀"u8.ToArray() ).Match );
		} else {
			var source = "_(😀)+X|(😀)_".ToCharArray(); var p = PcreWordSequenceCompiler.CompileSequence( source.AsMemory( 1, source.Length - 2 ), WordOptions( profile, 0, false ) ).Pattern!; Array.Fill( source, 'x' );
			var data = "_z😀_".ToCharArray(); var saved = p.MatchPartial( data.AsMemory( 1, data.Length - 2 ), PcrePartialMode.Soft ); Array.Fill( data, 'x' );
			var rows = await Task.WhenAll( Enumerable.Range( 0, 32 ).Select( i => Task.Run( () => p.MatchPartial( "z😀".AsMemory(), i % 2 == 0 ? PcrePartialMode.Soft : PcrePartialMode.Hard ) ) ) );
			for ( var i = 0; i < rows.Length; i++ ) { Assert.Equal( i % 2 == 0 ? PcrePartialMatchKind.Complete : PcrePartialMatchKind.Partial, rows[i].Kind ); }
			Assert.Equal( new PcreWordCapture( 1, 2 ), saved.Match!.Captures[0] ); Assert.Null( saved.Match.Captures[1] ); Assert.Equal( new PcreWordCapture( 1, 2 ), saved.Match.Captures[2] ); Assert.Same( p.CaptureInfo, saved.Match.CaptureInfo ); Assert.NotNull( p.Match( "z😀".AsMemory() ).Match );
		}
	}
	[Fact]
	public void NewGuardsAndUtfDiagnosticsPrecedeSubjectAccessOrFrontiers() {
		using var bytes = new Unreadable<byte>(); using var words = new Unreadable<char>();
		foreach ( var source in new[] { "(?s:.{0,2})", "(?[ [a-z] & [aeiou] ])+X", @"\R(?=a)", @"\X(?=b)", "a++(?=b)", "(?>a*(?=b))", "a(?=b)" } ) {
			var b = PcreByteCompiler.Compile( Encoding.UTF8.GetBytes( source ) ).Pattern!; var w = PcreWordSequenceCompiler.CompileSequence( source.AsMemory() ).Pattern!;
			Assert.Equal( PcreByteDiagnosticCode.UnsupportedMatchMode, b.MatchPartial( bytes.View, PcrePartialMode.Soft ).Diagnostic?.Code ); Assert.Equal( PcreWordDiagnosticCode.UnsupportedMatchMode, w.MatchPartial( words.View, PcrePartialMode.Hard ).Diagnostic?.Code );
		}
		foreach ( var mode in new[] { 1, 2 } ) { foreach ( var profile in Enumerable.Range( 0, 4 ) ) { Compare( "(?s:.{0,2})", "a", profile, mode, mask: 1 ); Compare( "(*NO_JIT)(?s:.{0,2})", "a", profile, mode ); } }
		var bytePattern = PcreByteCompiler.Compile( "[ab]+X|a"u8.ToArray(), new() { Utf8 = true } ).Pattern!;
		Assert.Equal( PcreByteDiagnosticCode.InvalidUtf8Subject, bytePattern.MatchPartial( new byte[] { 97, 255 }, PcrePartialMode.Soft ).Diagnostic?.Code ); Assert.Equal( 1, bytePattern.MatchPartial( new byte[] { 97, 255 }, PcrePartialMode.Hard ).Diagnostic?.ByteOffset ); Assert.Equal( PcreByteDiagnosticCode.InvalidStartOffset, bytePattern.MatchPartial( "é"u8.ToArray(), PcrePartialMode.Hard, startOffset: 1 ).Diagnostic?.Code );
		var wordPattern = PcreWordSequenceCompiler.CompileSequence( "[ab]+X|a".AsMemory(), new() { Utf16 = true } ).Pattern!;
		Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidUtf16Subject, 1 ), wordPattern.MatchPartial( "a\udfff".AsMemory(), PcrePartialMode.Soft ).Diagnostic );
		Compare( @"(\x{D800})+X|(\x{D800})", "\ud800", 2, 1 ); Compare( @"(\x{D800})+X|(\x{D800})", "\ud800", 2, 2 );
	}
	[Fact]
	public void ExplicitEmptyClassesKeepNativeEofAndAllAnyRules() {
		foreach ( var profile in Enumerable.Range( 0, 4 ) ) { foreach ( var mode in new[] { 1, 2 } ) { foreach ( var item in new (string Source, string Subject)[] { (Source: "a[]", Subject: "a"), ("a[^]", "a"), ("[^]*", "") } ) {
			var n = PcreNative16Oracle.ExecutePartial( Units( item.Source, profile ), Units( item.Subject, profile ), profile, mode, flags: 1 );
			if ( profile < 2 ) { var p = PcreByteCompiler.Compile( Encoding.UTF8.GetBytes( item.Source ), ByteOptions( profile, 0, false ) with { AllowEmptyClass = true } ).Pattern!; var r = p.MatchPartial( Encoding.UTF8.GetBytes( item.Subject ), (PcrePartialMode)mode ); Assert.True( r.IsSuccess ); Assert.Equal( (n.Kind, n.Range), (Kind( r.Kind ), Range( r.PartialRange ?? r.Match?.Captures[0] )) ); }
			else { var p = PcreWordSequenceCompiler.CompileSequence( item.Source.AsMemory(), WordOptions( profile, 0, false ) with { AllowEmptyClass = true } ).Pattern!; var r = p.MatchPartial( item.Subject.AsMemory(), (PcrePartialMode)mode ); Assert.True( r.IsSuccess ); Assert.Equal( (n.Kind, n.Range), (Kind( r.Kind ), Range( r.PartialRange ?? r.Match?.Captures[0] )) ); }
		} } }
	}
	private sealed class Unreadable<T> : MemoryManager<T> {
		internal ReadOnlyMemory<T> View => CreateMemory( 1 );
		public override Span<T> GetSpan() => throw new InvalidOperationException( "Unexpected subject access." );
		public override MemoryHandle Pin( int elementIndex = 0 ) => throw new InvalidOperationException();
		public override void Unpin() { }
		protected override void Dispose( bool disposing ) { }
	}
}
