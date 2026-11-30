using System.Buffers;
using System.Globalization;
using System.Text;
using Icod.Expressions.Pcre;
using Icod.Expressions.PackageSmoke;
using Xunit;

namespace Icod.Expressions.Tests.Pcre;

public sealed class PcreLiteralPartialTests {
	[Theory]
	[InlineData( 0, 1 )]
	[InlineData( 0, 2 )]
	[InlineData( 1, 1 )]
	[InlineData( 1, 2 )]
	[InlineData( 2, 1 )]
	[InlineData( 2, 2 )]
	[InlineData( 3, 1 )]
	[InlineData( 3, 2 )]
	public void LiteralPrefixReturnsAnOwnedPartialRangeWithoutCompletedCaptures( int profile, int mode ) {
		var utf = ( profile & 1 ) != 0;
		if ( profile < 2 ) {
			var c = PcreByteCompiler.Compile( "abc"u8.ToArray(), new() { Literal = true, Utf8 = utf } ); Assert.True( c.IsSuccess );
			var n = c.Pattern!.Match( "ab"u8.ToArray() ); Assert.True( n.IsSuccess ); Assert.Null( n.Match );
			var p = c.Pattern.MatchPartial( "ab"u8.ToArray(), (PcrePartialMode)mode ); Assert.True( p.IsSuccess ); Assert.Equal( PcrePartialMatchKind.Partial, p.Kind ); Assert.Equal( new PcreByteCapture( 0, 2 ), p.PartialRange ); Assert.Null( p.Match );
		} else {
			var c = PcreWordLiteralCompiler.CompileLiteral( "abc".AsMemory(), new() { Utf16 = utf } ); Assert.True( c.IsSuccess );
			var n = c.Pattern!.Match( "ab".AsMemory() ); Assert.True( n.IsSuccess ); Assert.Null( n.Match );
			var p = c.Pattern.MatchPartial( "ab".AsMemory(), (PcrePartialMode)mode ); Assert.True( p.IsSuccess ); Assert.Equal( PcrePartialMatchKind.Partial, p.Kind ); Assert.Equal( new PcreWordCapture( 0, 2 ), p.PartialRange ); Assert.Null( p.Match );
		}
	}
	private static readonly (string Pattern, string Subject, int Start8, int Start16)[] Fixtures = [
		("", "", 0, 0), ("", "ab", 0, 0), ("a", "", 0, 0), ("abc", "ab", 0, 0),
		("abc", "xab", 1, 1), ("abc", "zabc", 0, 0), ("abc", "ax", 0, 0),
		("a+b", "za+", 0, 0), ("(*UTF)X", "(*UTF)", 0, 0), (@"a\Kb", @"a\K", 0, 0),
		("\nX", "\r\n", 0, 0), ("KΣX", "Kς", 0, 0), ("𐐀X", "𐐨", 0, 0), ("\0X", "\0", 0, 0),
		("abc", "\nab", 0, 0), ("abc", "\nab", 1, 1), ("abc", "ab", 2, 2), ("a", "a", 0, 0), ("abc", "\nabc", 0, 0), ("a", "z\na", 0, 0)
	];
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
	public void NativeLiteralModesPreserveOriginalRangesCasingTextAndSearchSettings( int fixture, int profile, int mode, int flags, bool context ) {
		var item = Fixtures[fixture]; Compare( item.Pattern, item.Subject, profile, mode, flags, context, 0, 0, profile < 2 ? item.Start8 : item.Start16 );
	}
	public static IEnumerable<object[]> PolicyCases() {
		foreach ( var fixture in new[] { 1, 4, 10, 11 } ) {
			foreach ( var profile in Enumerable.Range( 0, 4 ) ) {
				foreach ( var mode in new[] { 1, 2 } ) {
					foreach ( var defaults in new[] { 0, 1, 2, 4, 8, 16, 32, 63 } ) { yield return new object[] { fixture, profile, mode, defaults }; }
				}
			}
		}
	}
	[Theory]
	[MemberData( nameof( PolicyCases ) )]
	public void CompiledDefaultsAndAllCallPoliciesAgreeAtEveryValidStart( int fixture, int profile, int mode, int defaults ) {
		var item = Fixtures[fixture]; var units = Units( item.Subject, profile );
		for ( var start = 0; start <= units.Length; start++ ) {
			if ( ( profile & 1 ) != 0 && start < units.Length && ( profile < 2 ? ( units[start] & 0xC0 ) == 0x80 : Char.IsLowSurrogate( (char)units[start] ) ) ) { continue; }
			for ( var mask = 0; mask < 64; mask++ ) { Compare( item.Pattern, item.Subject, profile, mode, 1, true, defaults, mask, start ); }
		}
	}

	private static PcreMatchPolicy Policy( int mask ) => new() { Anchored = ( mask & 1 ) != 0, EndAnchored = ( mask & 2 ) != 0, NotEmpty = ( mask & 4 ) != 0, NotEmptyAtStart = ( mask & 8 ) != 0, NotBol = ( mask & 16 ) != 0, NotEol = ( mask & 32 ) != 0 };
	private static PcreWordOptions WordOptions( int profile, int flags, bool context, int defaults = 0 ) => new() {
		Utf16 = ( profile & 1 ) != 0, Caseless = ( flags & 1 ) != 0, CaselessRestricted = ( flags & 2 ) != 0,
		FirstLine = ( flags & 4 ) != 0, NoStartOptimize = ( flags & 8 ) != 0, AnyCrLfNewline = context, BsrAnyCrLf = context, Policy = Policy( defaults )
	};
	private static PcreByteOptions ByteOptions( int profile, int flags, bool context, int defaults = 0 ) => new() {
		Literal = true, Utf8 = ( profile & 1 ) != 0, Caseless = ( flags & 1 ) != 0, CaselessRestricted = ( flags & 2 ) != 0,
		FirstLine = ( flags & 4 ) != 0, NoStartOptimize = ( flags & 8 ) != 0, AnyCrLfNewline = context, BsrAnyCrLf = context,
		Anchored = ( defaults & 1 ) != 0, EndAnchored = ( defaults & 2 ) != 0, NotEmpty = ( defaults & 4 ) != 0, NotEmptyAtStart = ( defaults & 8 ) != 0, NotBol = ( defaults & 16 ) != 0, NotEol = ( defaults & 32 ) != 0
	};
	private static void Compare( string pattern, string subject, int profile, int mode, int flags, bool context, int defaults, int mask, int start ) {
		var native = PcreNative16Oracle.ExecutePartial( Units( pattern, profile ), Units( subject, profile ), profile, mode, (uint)start,
			defaults: defaults, mask: mask, flags: 0x02000000u | ( ( flags & 1 ) != 0 ? 8u : 0u ) | ( ( flags & 4 ) != 0 ? 0x100u : 0u ) | ( ( flags & 8 ) != 0 ? 0x10000u : 0u ),
			extras: ( flags & 2 ) != 0 ? 0x80u : 0u, anyCrLfNewline: context, bsrAnyCrLf: context );
		if ( profile < 2 ) {
			var c = PcreByteCompiler.Compile( Encoding.UTF8.GetBytes( pattern ), ByteOptions( profile, flags, context, defaults ) ); Assert.True( c.IsSuccess, c.Diagnostic?.ToString() );
			var m = c.Pattern!.MatchPartial( Encoding.UTF8.GetBytes( subject ), (PcrePartialMode)mode, Policy( mask ), start );
			if ( native.Kind == "X" ) { Assert.Equal( -34, native.Code ); Assert.Equal( PcrePartialMatchKind.Error, m.Kind ); Assert.Equal( PcreByteDiagnosticCode.InvalidMatchOptions, m.Diagnostic?.Code ); Assert.Null( m.Match ); Assert.Null( m.PartialRange ); return; }
			Assert.True( m.IsSuccess, m.Diagnostic?.ToString() ); var range = m.PartialRange ?? m.Match?.Captures[0];
			Assert.Equal( (native.Kind, native.Range), (Kind( m.Kind ), range is { } r ? FormattableString.Invariant( $"{r.ByteIndex}:{r.ByteLength}" ) : "") );
			if ( m.Match is { } match ) { Assert.Null( m.PartialRange ); Assert.Same( c.Pattern.CaptureInfo, match.CaptureInfo ); Assert.Single( match.Captures ); }
			if ( m.Kind == PcrePartialMatchKind.Partial ) { Assert.Null( m.Match ); }
		} else {
			var c = PcreWordLiteralCompiler.CompileLiteral( pattern.AsMemory(), WordOptions( profile, flags, context, defaults ) ); Assert.True( c.IsSuccess, c.Diagnostic?.ToString() );
			var m = c.Pattern!.MatchPartial( subject.AsMemory(), (PcrePartialMode)mode, Policy( mask ), start );
			if ( native.Kind == "X" ) { Assert.Equal( -34, native.Code ); Assert.Equal( PcrePartialMatchKind.Error, m.Kind ); Assert.Equal( PcreWordDiagnosticCode.InvalidMatchOptions, m.Diagnostic?.Code ); Assert.Null( m.Match ); Assert.Null( m.PartialRange ); return; }
			Assert.True( m.IsSuccess, m.Diagnostic?.ToString() ); var range = m.PartialRange ?? m.Match?.Captures[0];
			Assert.Equal( (native.Kind, native.Range), (Kind( m.Kind ), range is { } r ? FormattableString.Invariant( $"{r.CodeUnitIndex}:{r.CodeUnitLength}" ) : "") );
			if ( m.Match is { } match ) { Assert.Null( m.PartialRange ); Assert.Same( c.Pattern.CaptureInfo, match.CaptureInfo ); Assert.Single( match.Captures ); }
			if ( m.Kind == PcrePartialMatchKind.Partial ) { Assert.Null( m.Match ); }
		}
	}
	private static string Kind( PcrePartialMatchKind kind ) => kind switch { PcrePartialMatchKind.Complete => "M", PcrePartialMatchKind.Partial => "P", PcrePartialMatchKind.NoMatch => "N", _ => "X" };
	private static ushort[] Units( string text, int profile ) => profile < 2 ? Encoding.UTF8.GetBytes( text ).Select( unit => (ushort)unit ).ToArray() : text.Select( unit => (ushort)unit ).ToArray();

	[Theory]
	[InlineData( 0 )]
	[InlineData( 1 )]
	[InlineData( 2 )]
	[InlineData( 3 )]
	public void ExactWorkExhaustionCancellationAndReusePreserveThePartialFrontier( int profile ) {
		foreach ( var mode in new[] { PcrePartialMode.Soft, PcrePartialMode.Hard } ) {
			var trace = new List<int>();
			if ( profile < 2 ) {
				var options = ByteOptions( profile, 1, false ) with { WorkObserver = trace.Add }; var p = PcreByteCompiler.Compile( "KΣX"u8.ToArray(), options ).Pattern!; var data = Encoding.UTF8.GetBytes( "zKΣ" );
				var observed = p.MatchPartial( data, mode ); Assert.Equal( PcrePartialMatchKind.Partial, observed.Kind ); var work = trace.Count; Assert.Equal( Enumerable.Range( 1, work ), trace );
				var exact = PcreByteCompiler.Compile( "KΣX"u8.ToArray(), options with { WorkObserver = null, MatchWorkLimit = work } ).Pattern!.MatchPartial( data, mode ); Assert.Equal( observed.PartialRange, exact.PartialRange );
				var exhausted = PcreByteCompiler.Compile( "KΣX"u8.ToArray(), options with { WorkObserver = null, MatchWorkLimit = work - 1 } ).Pattern!.MatchPartial( data, mode ); Assert.Equal( PcrePartialMatchKind.Error, exhausted.Kind ); Assert.Equal( PcreByteDiagnosticCode.MatchWorkLimitExceeded, exhausted.Diagnostic?.Code ); Assert.Null( exhausted.PartialRange );
				for ( var stop = 1; stop <= work; stop++ ) { using var cancel = new CancellationTokenSource(); var step = stop; var reusable = PcreByteCompiler.Compile( "KΣX"u8.ToArray(), options with { WorkObserver = n => { if ( n == step ) { cancel.Cancel(); } } } ).Pattern!; Assert.Throws<OperationCanceledException>( () => reusable.MatchPartial( data, mode, cancellationToken: cancel.Token ) ); Assert.Equal( observed.PartialRange, reusable.MatchPartial( data, mode ).PartialRange ); Assert.Null( reusable.Match( data ).Match ); Assert.NotNull( reusable.Match( "KΣX"u8.ToArray() ).Match ); }
			} else {
				var options = WordOptions( profile, 1, false ) with { WorkObserver = trace.Add }; var p = PcreWordLiteralCompiler.CompileLiteral( "KΣX".AsMemory(), options ).Pattern!;
				var observed = p.MatchPartial( "zKΣ".AsMemory(), mode ); Assert.Equal( PcrePartialMatchKind.Partial, observed.Kind ); var work = trace.Count; Assert.Equal( Enumerable.Range( 1, work ), trace );
				var exact = PcreWordLiteralCompiler.CompileLiteral( "KΣX".AsMemory(), options with { WorkObserver = null, MatchWorkLimit = work } ).Pattern!.MatchPartial( "zKΣ".AsMemory(), mode ); Assert.Equal( observed.PartialRange, exact.PartialRange );
				var exhausted = PcreWordLiteralCompiler.CompileLiteral( "KΣX".AsMemory(), options with { WorkObserver = null, MatchWorkLimit = work - 1 } ).Pattern!.MatchPartial( "zKΣ".AsMemory(), mode ); Assert.Equal( PcrePartialMatchKind.Error, exhausted.Kind ); Assert.Equal( PcreWordDiagnosticCode.MatchWorkLimitExceeded, exhausted.Diagnostic?.Code ); Assert.Null( exhausted.PartialRange );
				for ( var stop = 1; stop <= work; stop++ ) { using var cancel = new CancellationTokenSource(); var step = stop; var reusable = PcreWordLiteralCompiler.CompileLiteral( "KΣX".AsMemory(), options with { WorkObserver = n => { if ( n == step ) { cancel.Cancel(); } } } ).Pattern!; Assert.Throws<OperationCanceledException>( () => reusable.MatchPartial( "zKΣ".AsMemory(), mode, cancellationToken: cancel.Token ) ); Assert.Equal( observed.PartialRange, reusable.MatchPartial( "zKΣ".AsMemory(), mode ).PartialRange ); Assert.Null( reusable.Match( "zKΣ".AsMemory() ).Match ); Assert.NotNull( reusable.Match( "KΣX".AsMemory() ).Match ); }
			}
		}
	}

	[Fact]
	public void InvalidModesUnsupportedCompilationsAndEndAnchoredDoNotReadSubjectMemory() {
		using var bytes = new Unreadable<byte>(); using var words = new Unreadable<char>();
		var b = PcreByteCompiler.Compile( "a"u8.ToArray(), new() { Literal = true } ).Pattern!; var w = PcreWordLiteralCompiler.CompileLiteral( "a".AsMemory() ).Pattern!;
		foreach ( var mode in new[] { 0, 3, -1, Int32.MaxValue } ) { Assert.Equal( PcreByteDiagnosticCode.InvalidMatchOptions, b.MatchPartial( bytes.View, (PcrePartialMode)mode ).Diagnostic?.Code ); Assert.Equal( PcreWordDiagnosticCode.InvalidMatchOptions, w.MatchPartial( words.View, (PcrePartialMode)mode ).Diagnostic?.Code ); }
		Assert.Equal( PcreByteDiagnosticCode.InvalidMatchOptions, b.MatchPartial( bytes.View, PcrePartialMode.Soft, new() { EndAnchored = true }, -1 ).Diagnostic?.Code );
		Assert.Equal( PcreWordDiagnosticCode.InvalidMatchOptions, w.MatchPartial( words.View, PcrePartialMode.Hard, new() { EndAnchored = true }, -1 ).Diagnostic?.Code );
		Assert.Equal( PcreByteDiagnosticCode.UnsupportedMatchMode, PcreByteCompiler.Compile( "a(?=b)"u8.ToArray() ).Pattern!.MatchPartial( bytes.View, PcrePartialMode.Soft ).Diagnostic?.Code );
		Assert.Equal( PcreWordDiagnosticCode.UnsupportedMatchMode, PcreWordSequenceCompiler.CompileSequence( "a(?=b)".AsMemory() ).Pattern!.MatchPartial( words.View, PcrePartialMode.Hard ).Diagnostic?.Code );
		foreach ( var options in new[] { new PcreByteOptions { Literal = true, MatchWord = true }, new() { Literal = true, MatchLine = true }, new() { Literal = true, MatchInvalidUtf = true }, new() { Literal = true, Utf8 = true, TurkishCasing = true } } ) { var c = PcreByteCompiler.Compile( "a"u8.ToArray(), options ); Assert.True( c.IsSuccess ); Assert.Equal( PcreByteDiagnosticCode.UnsupportedMatchMode, c.Pattern!.MatchPartial( bytes.View, PcrePartialMode.Hard ).Diagnostic?.Code ); }
		using var cancel = new CancellationTokenSource(); cancel.Cancel(); Assert.Throws<OperationCanceledException>( () => b.MatchPartial( bytes.View, 0, cancellationToken: cancel.Token ) ); Assert.Throws<OperationCanceledException>( () => w.MatchPartial( words.View, 0, cancellationToken: cancel.Token ) );
	}
	private sealed class Unreadable<T> : MemoryManager<T> {
		internal ReadOnlyMemory<T> View => CreateMemory( 1 );
		public override Span<T> GetSpan() => throw new InvalidOperationException( "Unexpected input access." );
		public override MemoryHandle Pin( int elementIndex = 0 ) => throw new InvalidOperationException();
		public override void Unpin() { }
		protected override void Dispose( bool disposing ) { }
	}

	[Theory]
	[InlineData( 0 )]
	[InlineData( 1 )]
	[InlineData( 2 )]
	[InlineData( 3 )]
	public void StrictValidationAndStartDiagnosticsRetainTheirOwningOffsets( int profile ) {
		if ( profile < 2 ) {
			var p = PcreByteCompiler.Compile( "a"u8.ToArray(), new() { Literal = true, Utf8 = true } ).Pattern!;
			Assert.Equal( new PcreByteDiagnostic( PcreByteDiagnosticCode.InvalidUtf8Subject, 1, "subject contains invalid UTF-8" ), p.MatchPartial( new byte[] { 97, 255 }, PcrePartialMode.Soft ).Diagnostic );
			Assert.Equal( PcreByteDiagnosticCode.InvalidStartOffset, p.MatchPartial( "é"u8.ToArray(), PcrePartialMode.Soft, startOffset: 1 ).Diagnostic?.Code );
			Assert.Equal( PcreByteDiagnosticCode.InvalidStartOffset, p.MatchPartial( Array.Empty<byte>(), PcrePartialMode.Hard, startOffset: -1 ).Diagnostic?.Code );
			Assert.Equal( PcreByteDiagnosticCode.InvalidUtf8Pattern, PcreByteCompiler.Compile( new byte[] { 97, 255 }, new() { Literal = true, Utf8 = true } ).Diagnostic?.Code );
		} else {
			var p = PcreWordLiteralCompiler.CompileLiteral( "a".AsMemory(), new() { Utf16 = true } ).Pattern!;
			Assert.Equal( new PcreWordDiagnostic( PcreWordDiagnosticCode.InvalidUtf16Subject, 1 ), p.MatchPartial( "a\udfff".AsMemory(), PcrePartialMode.Hard ).Diagnostic );
			Assert.Equal( PcreWordDiagnosticCode.InvalidStartOffset, p.MatchPartial( "😀".AsMemory(), PcrePartialMode.Soft, startOffset: 1 ).Diagnostic?.Code );
			Assert.Equal( PcreWordDiagnosticCode.InvalidStartOffset, p.MatchPartial( ReadOnlyMemory<char>.Empty, PcrePartialMode.Soft, startOffset: -1 ).Diagnostic?.Code );
			Assert.Equal( PcreWordDiagnosticCode.InvalidUtf16Pattern, PcreWordLiteralCompiler.CompileLiteral( "a\udfff".AsMemory(), new() { Utf16 = true } ).Diagnostic?.Code );
		}
	}

	[Fact]
	public async Task OwnedPatternsSlicedSubjectsAndConcurrentPartialCallsKeepOriginalCoordinates() {
		var original = "_😀X_".ToCharArray(); var p = PcreWordLiteralCompiler.CompileLiteral( original.AsMemory( 1, 3 ), new() { Utf16 = true } ).Pattern!; Array.Fill( original, 'z' );
		var source = "_z😀_".ToCharArray(); var saved = p.MatchPartial( source.AsMemory( 1, 3 ), PcrePartialMode.Soft ); Array.Fill( source, 'z' );
		var rows = await Task.WhenAll( Enumerable.Range( 0, 32 ).Select( index => Task.Run( () => p.MatchPartial( "_z😀_".AsMemory( 1, 3 ), index % 2 == 0 ? PcrePartialMode.Soft : PcrePartialMode.Hard ) ) ) );
		Assert.All( rows, row => { Assert.Equal( PcrePartialMatchKind.Partial, row.Kind ); Assert.Equal( new PcreWordCapture( 1, 2 ), row.PartialRange ); Assert.Null( row.Match ); } ); Assert.Equal( new PcreWordCapture( 1, 2 ), saved.PartialRange );
		var bytes = Encoding.UTF8.GetBytes( "_😀X_" ); var b = PcreByteCompiler.Compile( bytes.AsMemory( 1, 5 ), new() { Literal = true, Utf8 = true } ).Pattern!; Array.Fill( bytes, (byte)'z' );
		var view = Encoding.UTF8.GetBytes( "_z😀_" ); var result = b.MatchPartial( view.AsMemory( 1, 5 ), PcrePartialMode.Hard ); Array.Fill( view, (byte)'z' ); Assert.Equal( new PcreByteCapture( 1, 4 ), result.PartialRange );
		var map = new PcreDualWidthCoordinates( Encoding.UTF8.GetBytes( "z😀" ), "z😀" ); Assert.Equal( map.ByteCaptures( "1:4" ), map.WordCaptures( "1:2" ) );
	}
	public static IEnumerable<object[]> PackageCases() => PcreLiteralPartialSmoke.All.Select( item => new object[] { item.Id } );
	[Theory]
	[MemberData( nameof( PackageCases ) )]
	public void CandidatePackageProtocolsHaveNativeLiteralOutcomes( int id ) {
		var item = PcreLiteralPartialSmoke.All.Single( item => item.Id == id );
		Assert.Equal( item.Expected, PcreLiteralPartialSmoke.Run( item ) );
		if ( !item.Regex ) {
			var n = PcreNative16Oracle.ExecutePartial( Units( item.Pattern, item.Profile ), Units( item.Subject, item.Profile ), item.Profile, item.Mode, (uint)item.Start,
				defaults: item.EndAnchored ? 2 : 0, flags: 0x02000000u | ( item.Caseless ? 8u : 0u ) | ( item.FirstLine ? 0x100u : 0u ) | ( item.NoStartOptimize ? 0x10000u : 0u ), extras: item.Restricted ? 0x80u : 0u );
			Assert.Equal( item.Expected.Split( '|' )[0], n.Kind ); if ( n.Kind != "X" ) { Assert.Equal( item.Expected.Split( '|' )[1], n.Range ); } else { Assert.Equal( -34, n.Code ); }
		}
	}
	[Theory]
	[InlineData( 0 )]
	[InlineData( 1 )]
	[InlineData( 2 )]
	[InlineData( 3 )]
	public void PackagePartialCancellationAndCompleteReuseRemainAvailable( int profile ) => PcreLiteralPartialSmoke.VerifyCancellationAndReuse( profile );

	[Theory]
	[InlineData( 0 )]
	[InlineData( 1 )]
	[InlineData( 2 )]
	[InlineData( 3 )]
	public void FirstLinePartialJitAndFallbackHaveSeparateNativeBoundaries( int profile ) {
		foreach ( var mode in new[] { 1, 2 } ) {
			foreach ( var subject in new[] { "\nab", "\nabc" } ) {
				var source = Units( "abc", profile ); var data = Units( subject, profile );
				foreach ( var jit in new uint[] { 0, 1 } ) { Assert.Equal( "N", PcreNative16Oracle.ExecutePartial( source, data, profile, mode, jit: jit, flags: 0x02000100 ).Kind ); }
				Assert.Equal( subject.EndsWith( "c", StringComparison.Ordinal ) ? "M" : "P", PcreNative16Oracle.ExecutePartial( source, data, profile, mode, jit: 7, flags: 0x02000100 ).Kind );
				Assert.Equal( "N", PcreNative16Oracle.ExecutePartial( source, data, profile, mode, jit: 7, flags: 0x02010100 ).Kind );
				Compare( "abc", subject, profile, mode, 4, false, 0, 0, 0 ); Compare( "abc", subject, profile, mode, 12, false, 0, 0, 0 );
				Compare( "abc", subject, profile, mode, 4, false, 1, 0, 0 ); Compare( "abc", subject, profile, mode, 4, false, 0, 1, 0 );
			}
		}
	}
	[Theory]
	[InlineData( 0 )]
	[InlineData( 1 )]
	[InlineData( 2 )]
	[InlineData( 3 )]
	public void LiteralPartialExecutionRetainsExistingCompileCapacities( int profile ) {
		var count = profile < 2 ? 4095 : 4096; var source = String.Concat( new string( 'a', count - 1 ), "X" ); var subject = new string( 'a', count - 1 );
		Compare( source, subject, profile, 1, 0, false, 1, 0, 0 ); Compare( source, subject, profile, 2, 0, false, 1, 0, 0 );
	}
	[Theory]
	[InlineData( 0 )]
	[InlineData( 1 )]
	[InlineData( 2 )]
	[InlineData( 3 )]
	public async Task PartialFrontiersAreCallLocalAcrossBothWidthsAndModes( int profile ) {
		if ( profile < 2 ) {
			var p = PcreByteCompiler.Compile( "abc"u8.ToArray(), ByteOptions( profile, 0, false ) ).Pattern!;
			var rows = await Task.WhenAll( Enumerable.Range( 0, 32 ).Select( i => Task.Run( () => p.MatchPartial( "ab"u8.ToArray(), i % 2 == 0 ? PcrePartialMode.Soft : PcrePartialMode.Hard ) ) ) );
			Assert.All( rows, r => { Assert.Equal( PcrePartialMatchKind.Partial, r.Kind ); Assert.Equal( new PcreByteCapture( 0, 2 ), r.PartialRange ); Assert.Null( r.Match ); } ); Assert.NotNull( p.Match( "abc"u8.ToArray() ).Match );
		} else {
			var p = PcreWordLiteralCompiler.CompileLiteral( "abc".AsMemory(), WordOptions( profile, 0, false ) ).Pattern!;
			var rows = await Task.WhenAll( Enumerable.Range( 0, 32 ).Select( i => Task.Run( () => p.MatchPartial( "ab".AsMemory(), i % 2 == 0 ? PcrePartialMode.Soft : PcrePartialMode.Hard ) ) ) );
			Assert.All( rows, r => { Assert.Equal( PcrePartialMatchKind.Partial, r.Kind ); Assert.Equal( new PcreWordCapture( 0, 2 ), r.PartialRange ); Assert.Null( r.Match ); } ); Assert.NotNull( p.Match( "abc".AsMemory() ).Match );
		}
	}
}
