using System.Buffers;
using System.Text;
using Icod.Expressions.Pcre;
using Icod.Expressions.PackageSmoke;
using Xunit;

namespace Icod.Expressions.Tests.Pcre;

public sealed class PcreRegexPartialTests {
	private static readonly (string Source, string Subject)[] Fixtures = [
		("abc", "ab"), ("abc", "abc"), ("abc", "ax"), ("abc", ""), ("", ""), ("", "ab"),
		("(abc)|(ab)", "ab"), ("(ab)|(abc)", "ab"), ("abc|b", "ab"), ("abx|bcd", "ab"),
		("(a(b)c)|(ab)", "ab"), ("a(bc|b)c", "abc"), ("a(bc|b)c", "abcc"),
		("(a|ab)c", "ab"), ("(a|ab)c", "abc"), ("((a)b)c|((a)b)", "ab"),
		("()abc|()ab", "ab"), ("(abc)|()", "ab"), ("()abc", ""), ("a(|b)c", "ab"),
		("a(b|)c", "a"), ("(?<x>abc)|(?<y>ab)", "ab"), ("(?|(abc)|(ab))", "ab"),
		("(?J)(?<x>abc)|(?<x>ab)", "ab"), ("a(?:bc|b)c", "abc"),
		("(?i:KΣX)|(?-i:Kς)", "Kς"), ("(𐐀X)|(𐐨)", "𐐨"), ("(😀X)|(😀)", "z😀"),
		(@"(\Qa+b\EX)|(\Qa+b\E)", "a+b"), ("(\0X)|(\0)", "\0"),
		("abc|b", "\nab"), ("abc|b", "\nabc"), ("\nX|\n", "\r\n"),
		("(*NO_JIT)(abc)|(ab)", "\nab"), ("(*NO_START_OPT)(abc)|(ab)", "\nab"),
		("(*NO_JIT)(*NO_START_OPT)(abc)|(ab)", "\nab"),
		("(*UTF)(*UCP)(KΣX)|(Kς)", "Kς"), ("(?x)(a b c)|(a b)", "ab"),
		("a(?i:b)c|aB", "aB"), ("abx|a", "zab"), ("abc|", "ab"), ("|abc", "ab"), ("abc|b", "\naxb"), ("abc|b", "a\nab"), ("(abc)|()", ""),
		("abc|", ""), ("|abc", ""), ("abc|", "\nab"), ("(*NOTEMPTY)(abc)|()", ""), ("(*NOTEMPTY_ATSTART)(abc)|()", "ab"), ("(éX)|(éY)", "ê\né"), ("(😀X)|(😀Y)", "😁\n😀"),
		("éX|b", "ê\né"), ("😀X|b", "😁\n😀"), ("éX|ê", "ë\né"), ("KX|x", "k\nK"), ("abX|a", "x\nab"), ("éX|b", "ê\nb"), ("éX|b", "\nêé"), ("😀X|b", "\n😁😀"),
		("éX|b", "\nêb"), ("éX|ê", "\nëé")
	];
	[Theory]
	[InlineData( 0, 1 )]
	[InlineData( 0, 2 )]
	[InlineData( 1, 1 )]
	[InlineData( 1, 2 )]
	[InlineData( 2, 1 )]
	[InlineData( 2, 2 )]
	[InlineData( 3, 1 )]
	[InlineData( 3, 2 )]
	public void OrderedAlternativesDistinguishSoftCompletionFromHardPartial( int profile, int mode ) {
		Assert.Equal( mode == 1 ? "M" : "P", Compare( "(abc)|(ab)", "ab", profile, mode ).Kind );
		Assert.Equal( mode == 1 ? "M" : "P", Compare( "abc|b", "ab", profile, mode ).Kind );
		Assert.Equal( "0:2", Compare( "abx|bcd", "ab", profile, mode ).Range );
	}
	public static IEnumerable<object[]> NativeCases() {
		foreach ( var fixture in Enumerable.Range( 0, Fixtures.Length ) ) {
			foreach ( var profile in Enumerable.Range( 0, 4 ) ) {
				foreach ( var mode in new[] { 1, 2 } ) {
					foreach ( var flags in Enumerable.Range( 0, 16 ) ) {
						foreach ( var context in new[] { false, true } ) { yield return new object[] { fixture, profile, mode, flags, context }; }
					}
				}
			}
		}
	}
	[Theory]
	[MemberData( nameof( NativeCases ) )]
	public void FiniteRegexPathsKeepNativeFrontiersCapturesAndSettings( int fixture, int profile, int mode, int flags, bool context ) {
		var item = Fixtures[fixture]; Compare( item.Source, item.Subject, profile, mode, flags, context );
	}
	public static IEnumerable<object[]> PolicyCases() {
		foreach ( var fixture in new[] { 6, 8, 10, 17, 19, 21, 27, 32 } ) {
			foreach ( var profile in Enumerable.Range( 0, 4 ) ) {
				foreach ( var mode in new[] { 1, 2 } ) {
					foreach ( var defaults in new[] { 0, 1, 2, 4, 8, 16, 32, 63 } ) { yield return new object[] { fixture, profile, mode, defaults }; }
				}
			}
		}
	}
	[Theory]
	[MemberData( nameof( PolicyCases ) )]
	public void CompiledDefaultsAndAllCallMasksKeepCandidateAndEmptyPriority( int fixture, int profile, int mode, int defaults ) {
		var item = Fixtures[fixture]; var units = Units( item.Subject, profile );
		for ( var start = 0; start <= units.Length; start++ ) {
			if ( ( profile & 1 ) != 0 && start < units.Length && ( profile < 2 ? ( units[start] & 0xC0 ) == 0x80 : Char.IsLowSurrogate( (char)units[start] ) ) ) { continue; }
			for ( var mask = 0; mask < 64; mask++ ) { Compare( item.Source, item.Subject, profile, mode, 1, true, defaults, mask, start ); }
		}
	}
	private static PcreMatchPolicy Policy( int mask ) => new() { Anchored = ( mask & 1 ) != 0, EndAnchored = ( mask & 2 ) != 0, NotEmpty = ( mask & 4 ) != 0, NotEmptyAtStart = ( mask & 8 ) != 0, NotBol = ( mask & 16 ) != 0, NotEol = ( mask & 32 ) != 0 };
	private static PcreByteOptions ByteOptions( int profile, int flags, bool context, int defaults = 0 ) => new() {
		Utf8 = ( profile & 1 ) != 0, Caseless = ( flags & 1 ) != 0, CaselessRestricted = ( flags & 2 ) != 0, FirstLine = ( flags & 4 ) != 0, NoStartOptimize = ( flags & 8 ) != 0,
		AnyCrLfNewline = context, BsrAnyCrLf = context, Anchored = ( defaults & 1 ) != 0, EndAnchored = ( defaults & 2 ) != 0, NotEmpty = ( defaults & 4 ) != 0,
		NotEmptyAtStart = ( defaults & 8 ) != 0, NotBol = ( defaults & 16 ) != 0, NotEol = ( defaults & 32 ) != 0
	};
	private static PcreWordOptions WordOptions( int profile, int flags, bool context, int defaults = 0 ) => new() {
		Utf16 = ( profile & 1 ) != 0, Caseless = ( flags & 1 ) != 0, CaselessRestricted = ( flags & 2 ) != 0, FirstLine = ( flags & 4 ) != 0, NoStartOptimize = ( flags & 8 ) != 0,
		AnyCrLfNewline = context, BsrAnyCrLf = context, Policy = Policy( defaults )
	};
	private static ushort[] Units( string text, int profile ) => profile < 2
		? Encoding.UTF8.GetBytes( text ).Select( value => (ushort)value ).ToArray() : text.Select( value => (ushort)value ).ToArray();
	private static string Range( PcreByteCapture? value ) => value is { } r ? FormattableString.Invariant( $"{r.ByteIndex}:{r.ByteLength}" ) : "";
	private static string Range( PcreWordCapture? value ) => value is { } r ? FormattableString.Invariant( $"{r.CodeUnitIndex}:{r.CodeUnitLength}" ) : "";
	private static string Kind( PcrePartialMatchKind kind ) => kind switch { PcrePartialMatchKind.Complete => "M", PcrePartialMatchKind.Partial => "P", PcrePartialMatchKind.NoMatch => "N", _ => "X" };
	private static PcreNativePartialProtocol Compare( string source, string subject, int profile, int mode, int flags = 0, bool context = false, int defaults = 0, int mask = 0, int start = 0 ) {
		var native = PcreNative16Oracle.ExecutePartial( Units( source, profile ), Units( subject, profile ), profile, mode, (uint)start, defaults: defaults, mask: mask,
			flags: ( ( flags & 1 ) != 0 ? 8u : 0u ) | ( ( flags & 4 ) != 0 ? 0x100u : 0u ) | ( ( flags & 8 ) != 0 ? 0x10000u : 0u ),
			extras: ( flags & 2 ) != 0 ? 0x80u : 0u, anyCrLfNewline: context, bsrAnyCrLf: context );
		var deferredFirstLine = mode != 0 && ( flags & 4 ) != 0 && ( flags & 8 ) == 0 && ( ( defaults | mask ) & 1 ) == 0
			&& !source.Contains( "(*NO_START_OPT)", StringComparison.Ordinal ) && !source.Contains( "(*NO_JIT)", StringComparison.Ordinal );
		if ( profile < 2 ) {
			var compile = PcreByteCompiler.Compile( Encoding.UTF8.GetBytes( source ), ByteOptions( profile, flags, context, defaults ) ); Assert.True( compile.IsSuccess, compile.Diagnostic?.ToString() );
			var result = mode == 0 ? Complete( compile.Pattern!.Match( Encoding.UTF8.GetBytes( subject ), Policy( mask ), start ) ) : compile.Pattern!.MatchPartial( Encoding.UTF8.GetBytes( subject ), (PcrePartialMode)mode, Policy( mask ), start );
			if ( native.Kind == "X" ) { Assert.Equal( -34, native.Code ); Assert.Equal( PcreByteDiagnosticCode.InvalidMatchOptions, result.Diagnostic?.Code ); Assert.Null( result.PartialRange ); Assert.Null( result.Match ); return native; }
			if ( deferredFirstLine ) { Assert.Equal( PcreByteDiagnosticCode.UnsupportedMatchMode, result.Diagnostic?.Code ); Assert.Null( result.PartialRange ); Assert.Null( result.Match ); return native; }
			Assert.True( result.IsSuccess, result.Diagnostic?.ToString() ); Assert.Equal( native.CaptureCount, (uint)compile.Pattern.CaptureInfo.CaptureCount );
			Assert.Equal( (native.Kind, native.Range, native.Captures), (Kind( result.Kind ), Range( result.PartialRange ?? result.Match?.Captures[0] ), result.Match is { } match ? String.Join( ",", match.Captures.Select( value => value is null ? "-" : Range( value ) ) ) : "") );
			if ( result.Match is { } completed ) { Assert.Null( result.PartialRange ); Assert.Same( compile.Pattern.CaptureInfo, completed.CaptureInfo ); }
			if ( result.PartialRange is not null ) { Assert.Null( result.Match ); }
		} else {
			var compile = PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), WordOptions( profile, flags, context, defaults ) ); Assert.True( compile.IsSuccess, compile.Diagnostic?.ToString() );
			var result = mode == 0 ? Complete( compile.Pattern!.Match( subject.AsMemory(), Policy( mask ), start ) ) : compile.Pattern!.MatchPartial( subject.AsMemory(), (PcrePartialMode)mode, Policy( mask ), start );
			if ( native.Kind == "X" ) { Assert.Equal( -34, native.Code ); Assert.Equal( PcreWordDiagnosticCode.InvalidMatchOptions, result.Diagnostic?.Code ); Assert.Null( result.PartialRange ); Assert.Null( result.Match ); return native; }
			if ( deferredFirstLine ) { Assert.Equal( PcreWordDiagnosticCode.UnsupportedMatchMode, result.Diagnostic?.Code ); Assert.Null( result.PartialRange ); Assert.Null( result.Match ); return native; }
			Assert.True( result.IsSuccess, result.Diagnostic?.ToString() ); Assert.Equal( native.CaptureCount, (uint)compile.Pattern.CaptureInfo.CaptureCount );
			Assert.Equal( (native.Kind, native.Range, native.Captures), (Kind( result.Kind ), Range( result.PartialRange ?? result.Match?.Captures[0] ), result.Match is { } match ? String.Join( ",", match.Captures.Select( value => value is null ? "-" : Range( value ) ) ) : "") );
			if ( result.Match is { } completed ) { Assert.Null( result.PartialRange ); Assert.Same( compile.Pattern.CaptureInfo, completed.CaptureInfo ); }
			if ( result.PartialRange is not null ) { Assert.Null( result.Match ); }
		}
		return native;
	}
	[Theory]
	[InlineData( 0 )]
	[InlineData( 1 )]
	[InlineData( 2 )]
	[InlineData( 3 )]
	public void RecordedSoftFrontiersDoNotEscapeWorkErrorsAndCancellation( int profile ) {
		foreach ( var source in new[] { "(ab)c|a", "(ab)c|bcd" } ) {
			foreach ( var mode in new[] { PcrePartialMode.Soft, PcrePartialMode.Hard } ) {
				var trace = new List<int>();
				if ( profile < 2 ) {
					var options = ByteOptions( profile, 0, false ) with { WorkObserver = trace.Add }; var p = PcreByteCompiler.Compile( Encoding.UTF8.GetBytes( source ), options ).Pattern!;
					var expected = p.MatchPartial( "ab"u8.ToArray(), mode ); Assert.True( expected.IsSuccess ); var work = trace.Count; Assert.Equal( Enumerable.Range( 1, work ), trace );
					var exact = PcreByteCompiler.Compile( Encoding.UTF8.GetBytes( source ), options with { MatchWorkLimit = work, WorkObserver = null } ).Pattern!.MatchPartial( "ab"u8.ToArray(), mode ); Assert.Equal( expected.Kind, exact.Kind ); Assert.Equal( expected.PartialRange, exact.PartialRange );
					var error = PcreByteCompiler.Compile( Encoding.UTF8.GetBytes( source ), options with { MatchWorkLimit = work - 1, WorkObserver = null } ).Pattern!.MatchPartial( "ab"u8.ToArray(), mode ); Assert.Equal( PcreByteDiagnosticCode.MatchWorkLimitExceeded, error.Diagnostic?.Code ); Assert.Null( error.Match ); Assert.Null( error.PartialRange );
					for ( var stop = 1; stop <= work; stop++ ) { using var cancel = new CancellationTokenSource(); var step = stop; var reusable = PcreByteCompiler.Compile( Encoding.UTF8.GetBytes( source ), options with { WorkObserver = n => { if ( n == step ) { cancel.Cancel(); } } } ).Pattern!; Assert.Throws<OperationCanceledException>( () => reusable.MatchPartial( "ab"u8.ToArray(), mode, cancellationToken: cancel.Token ) ); Assert.Equal( expected.Kind, reusable.MatchPartial( "ab"u8.ToArray(), mode ).Kind ); Assert.NotNull( reusable.Match( "abc"u8.ToArray() ).Match ); }
				} else {
					var options = WordOptions( profile, 0, false ) with { WorkObserver = trace.Add }; var p = PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), options ).Pattern!;
					var expected = p.MatchPartial( "ab".AsMemory(), mode ); Assert.True( expected.IsSuccess ); var work = trace.Count; Assert.Equal( Enumerable.Range( 1, work ), trace );
					var exact = PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), options with { MatchWorkLimit = work, WorkObserver = null } ).Pattern!.MatchPartial( "ab".AsMemory(), mode ); Assert.Equal( expected.Kind, exact.Kind ); Assert.Equal( expected.PartialRange, exact.PartialRange );
					var error = PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), options with { MatchWorkLimit = work - 1, WorkObserver = null } ).Pattern!.MatchPartial( "ab".AsMemory(), mode ); Assert.Equal( PcreWordDiagnosticCode.MatchWorkLimitExceeded, error.Diagnostic?.Code ); Assert.Null( error.Match ); Assert.Null( error.PartialRange );
					for ( var stop = 1; stop <= work; stop++ ) { using var cancel = new CancellationTokenSource(); var step = stop; var reusable = PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), options with { WorkObserver = n => { if ( n == step ) { cancel.Cancel(); } } } ).Pattern!; Assert.Throws<OperationCanceledException>( () => reusable.MatchPartial( "ab".AsMemory(), mode, cancellationToken: cancel.Token ) ); Assert.Equal( expected.Kind, reusable.MatchPartial( "ab".AsMemory(), mode ).Kind ); Assert.NotNull( reusable.Match( "abc".AsMemory() ).Match ); }
				}
			}
		}
	}
	[Theory]
	[InlineData( 0 )]
	[InlineData( 1 )]
	[InlineData( 2 )]
	[InlineData( 3 )]
	public void DeferredNodesAndInvalidOperationsAreRejectedBeforeSubjectAccess( int profile ) {
		foreach ( var source in new[] { "a+", "a{1}", ".", "[a]", @"\w", "(?=a)a", "(?<=a)b", "(?>a)", "(?<x>a)(?&x)", @"(a)\1", "(a)(?(1)b|c)", "a(*PRUNE)|a", @"a\Kb", "^a", "a$", @"\G", "(a|a+)" } ) {
			if ( profile < 2 ) { using var memory = new Unreadable<byte>(); var c = PcreByteCompiler.Compile( Encoding.UTF8.GetBytes( source ), ByteOptions( profile, 0, false ) ); Assert.True( c.IsSuccess, source ); Assert.Equal( PcreByteDiagnosticCode.UnsupportedMatchMode, c.Pattern!.MatchPartial( memory.View, PcrePartialMode.Soft ).Diagnostic?.Code ); }
			else { using var memory = new Unreadable<char>(); var c = PcreWordSequenceCompiler.CompileSequence( source.AsMemory(), WordOptions( profile, 0, false ) ); Assert.True( c.IsSuccess, source ); Assert.Equal( PcreWordDiagnosticCode.UnsupportedMatchMode, c.Pattern!.MatchPartial( memory.View, PcrePartialMode.Hard ).Diagnostic?.Code ); }
		}
		if ( profile < 2 ) { using var memory = new Unreadable<byte>(); var p = PcreByteCompiler.Compile( "(abc)|ab"u8.ToArray(), ByteOptions( profile, 0, false ) ).Pattern!; Assert.Equal( PcreByteDiagnosticCode.InvalidMatchOptions, p.MatchPartial( memory.View, 0 ).Diagnostic?.Code ); Assert.Equal( PcreByteDiagnosticCode.InvalidMatchOptions, p.MatchPartial( memory.View, PcrePartialMode.Soft, new() { EndAnchored = true }, -1 ).Diagnostic?.Code ); using var cancel = new CancellationTokenSource(); cancel.Cancel(); Assert.Throws<OperationCanceledException>( () => p.MatchPartial( memory.View, 0, cancellationToken: cancel.Token ) ); }
		else { using var memory = new Unreadable<char>(); var p = PcreWordSequenceCompiler.CompileSequence( "(abc)|ab".AsMemory(), WordOptions( profile, 0, false ) ).Pattern!; Assert.Equal( PcreWordDiagnosticCode.InvalidMatchOptions, p.MatchPartial( memory.View, 0 ).Diagnostic?.Code ); Assert.Equal( PcreWordDiagnosticCode.InvalidMatchOptions, p.MatchPartial( memory.View, PcrePartialMode.Soft, new() { EndAnchored = true }, -1 ).Diagnostic?.Code ); using var cancel = new CancellationTokenSource(); cancel.Cancel(); Assert.Throws<OperationCanceledException>( () => p.MatchPartial( memory.View, 0, cancellationToken: cancel.Token ) ); }
	}
	private sealed class Unreadable<T> : MemoryManager<T> {
		internal ReadOnlyMemory<T> View => CreateMemory( 1 );
		public override Span<T> GetSpan() => throw new InvalidOperationException( "Unexpected subject access." );
		public override MemoryHandle Pin( int elementIndex = 0 ) => throw new InvalidOperationException();
		public override void Unpin() { }
		protected override void Dispose( bool disposing ) { }
	}
	private static PcreBytePartialMatchResult Complete( PcreByteMatchResult result ) => new( result.Match, null, result.Diagnostic );
	private static PcreWordPartialMatchResult Complete( PcreWordMatchResult result ) => new( result.Match, null, result.Diagnostic );
	public static IEnumerable<object[]> PackageCases() => PcreRegexPartialSmoke.All.Select( item => new object[] { item.Id } );
	[Theory]
	[MemberData( nameof( PackageCases ) )]
	public void PackageProtocolsKeepNativeVectorsAndOwnedResults( int id ) {
		var item = PcreRegexPartialSmoke.All.Single( item => item.Id == id ); Assert.Equal( item.Expected, PcreRegexPartialSmoke.Run( item ) );
		if ( item.Pattern != "a+" ) { Compare( item.Pattern, item.Subject, item.Profile, item.Mode, item.Flags, defaults: item.EndAnchored ? 2 : 0, start: item.Start ); }
	}
	[Theory]
	[InlineData( 0 )]
	[InlineData( 1 )]
	[InlineData( 2 )]
	[InlineData( 3 )]
	public void PackageCancellationAndReuseKeepAllOperationsAvailable( int profile ) => PcreRegexPartialSmoke.VerifyCancellationAndReuse( profile );
	[Theory]
	[InlineData( 0 )]
	[InlineData( 1 )]
	[InlineData( 2 )]
	[InlineData( 3 )]
	public void CompleteMatchControlsRetainTheirNativePriority( int profile ) {
		foreach ( var item in Fixtures ) { foreach ( var flags in Enumerable.Range( 0, 16 ) ) { Compare( item.Source, item.Subject, profile, 0, flags, true ); } }
	}
	[Theory]
	[InlineData( 0 )]
	[InlineData( 1 )]
	[InlineData( 2 )]
	[InlineData( 3 )]
	public async Task SoftHardAndCompleteCallsKeepOwnedCapturesAndCallLocalFrontiers( int profile ) {
		if ( profile < 2 ) {
			var data = Encoding.UTF8.GetBytes( "_(😀X)|(😀)_" ); var p = PcreByteCompiler.Compile( data.AsMemory( 1, data.Length - 2 ), ByteOptions( profile, 0, false ) ).Pattern!; Array.Fill( data, (byte)'x' );
			var subject = Encoding.UTF8.GetBytes( "_z😀_" ); var saved = p.MatchPartial( subject.AsMemory( 1, subject.Length - 2 ), PcrePartialMode.Soft ); Array.Fill( subject, (byte)'x' );
			var rows = await Task.WhenAll( Enumerable.Range( 0, 32 ).Select( i => Task.Run( () => p.MatchPartial( "z😀"u8.ToArray(), i % 2 == 0 ? PcrePartialMode.Soft : PcrePartialMode.Hard ) ) ) );
			for ( var i = 0; i < rows.Length; i++ ) { Assert.Equal( i % 2 == 0 ? PcrePartialMatchKind.Complete : PcrePartialMatchKind.Partial, rows[i].Kind ); }
			Assert.Equal( new PcreByteCapture( 1, 4 ), saved.Match!.Captures[0] ); Assert.Null( saved.Match.Captures[1] ); Assert.Equal( new PcreByteCapture( 1, 4 ), saved.Match.Captures[2] ); Assert.Same( p.CaptureInfo, saved.Match.CaptureInfo ); Assert.NotNull( p.Match( "z😀"u8.ToArray() ).Match );
		} else {
			var data = "_(😀X)|(😀)_".ToCharArray(); var p = PcreWordSequenceCompiler.CompileSequence( data.AsMemory( 1, data.Length - 2 ), WordOptions( profile, 0, false ) ).Pattern!; Array.Fill( data, 'x' );
			var subject = "_z😀_".ToCharArray(); var saved = p.MatchPartial( subject.AsMemory( 1, subject.Length - 2 ), PcrePartialMode.Soft ); Array.Fill( subject, 'x' );
			var rows = await Task.WhenAll( Enumerable.Range( 0, 32 ).Select( i => Task.Run( () => p.MatchPartial( "z😀".AsMemory(), i % 2 == 0 ? PcrePartialMode.Soft : PcrePartialMode.Hard ) ) ) );
			for ( var i = 0; i < rows.Length; i++ ) { Assert.Equal( i % 2 == 0 ? PcrePartialMatchKind.Complete : PcrePartialMatchKind.Partial, rows[i].Kind ); }
			Assert.Equal( new PcreWordCapture( 1, 2 ), saved.Match!.Captures[0] ); Assert.Null( saved.Match.Captures[1] ); Assert.Equal( new PcreWordCapture( 1, 2 ), saved.Match.Captures[2] ); Assert.Same( p.CaptureInfo, saved.Match.CaptureInfo ); Assert.NotNull( p.Match( "z😀".AsMemory() ).Match );
		}
	}
	[Fact]
	public void StrictRegexUtfDiagnosticsRemainAuthoritativeBeforeAFrontier() {
		var b = PcreByteCompiler.Compile( "(abc)|ab"u8.ToArray(), new() { Utf8 = true } ).Pattern!;
		Assert.Equal( PcreByteDiagnosticCode.InvalidUtf8Subject, b.MatchPartial( new byte[] { 97, 98, 255 }, PcrePartialMode.Soft ).Diagnostic?.Code ); Assert.Equal( 2, b.MatchPartial( new byte[] { 97, 98, 255 }, PcrePartialMode.Hard ).Diagnostic?.ByteOffset );
		Assert.Equal( PcreByteDiagnosticCode.InvalidStartOffset, b.MatchPartial( "é"u8.ToArray(), PcrePartialMode.Soft, startOffset: 1 ).Diagnostic?.Code );
		var w = PcreWordSequenceCompiler.CompileSequence( "(abc)|ab".AsMemory(), new() { Utf16 = true } ).Pattern!;
		Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidUtf16Subject, 2 ), w.MatchPartial( "ab\udfff".AsMemory(), PcrePartialMode.Soft ).Diagnostic ); Assert.Equal( PcreWordDiagnosticCode.InvalidStartOffset, w.MatchPartial( "😀".AsMemory(), PcrePartialMode.Hard, startOffset: 1 ).Diagnostic?.Code );
		Compare( @"(\x{D800}X)|(\x{D800})", "\ud800", 2, 1 ); Compare( @"(\x{D800}X)|(\x{D800})", "\ud800", 2, 2 );
	}

	[Theory]
	[InlineData( 0 )]
	[InlineData( 1 )]
	[InlineData( 2 )]
	[InlineData( 3 )]
	public void FirstLineGateUsesEffectiveSourceControlsAndBothAnchorPolicies( int profile ) {
		foreach ( var mode in new[] { 1, 2 } ) {
			Compare( "abc|b", "\nab", profile, mode, 4, defaults: 1, start: 1 );
			Compare( "abc|b", "\nab", profile, mode, 4, mask: 1, start: 1 );
			Compare( "(*NO_START_OPT)abc|b", "\nab", profile, mode, 4 );
			Compare( "(*NO_JIT)abc|b", "\nab", profile, mode, 4 );
		}
		if ( profile < 2 ) { using var memory = new Unreadable<byte>(); var p = PcreByteCompiler.Compile( "abc|b"u8.ToArray(), ByteOptions( profile, 4, false ) ).Pattern!; Assert.Equal( PcreByteDiagnosticCode.UnsupportedMatchMode, p.MatchPartial( memory.View, PcrePartialMode.Soft ).Diagnostic?.Code ); Assert.Equal( PcreByteDiagnosticCode.InvalidMatchOptions, p.MatchPartial( memory.View, PcrePartialMode.Hard, new() { EndAnchored = true } ).Diagnostic?.Code ); }
		else { using var memory = new Unreadable<char>(); var p = PcreWordSequenceCompiler.CompileSequence( "abc|b".AsMemory(), WordOptions( profile, 4, false ) ).Pattern!; Assert.Equal( PcreWordDiagnosticCode.UnsupportedMatchMode, p.MatchPartial( memory.View, PcrePartialMode.Hard ).Diagnostic?.Code ); Assert.Equal( PcreWordDiagnosticCode.InvalidMatchOptions, p.MatchPartial( memory.View, PcrePartialMode.Soft, new() { EndAnchored = true } ).Diagnostic?.Code ); }
	}
}
