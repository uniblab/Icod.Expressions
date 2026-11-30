using System.Globalization;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;

namespace Icod.Expressions.Tests.Pcre;

// Test-only native data. Partial Range is independent of completed Captures.
internal sealed record PcreNativePartialProtocol( string Kind, int Code, uint CompileOffset,
	string Range, string Captures, string Mark, uint CaptureCount, nuint JitSize ) {
	internal string Protocol => String.Join( "|", Kind, Code.ToString( CultureInfo.InvariantCulture ),
		CompileOffset.ToString( CultureInfo.InvariantCulture ), Range, Captures, Mark, CaptureCount.ToString( CultureInfo.InvariantCulture ) );
}

internal static partial class PcreNative16Oracle {
	internal static PcreNativePartialProtocol ExecutePartial( ushort[] pattern, ushort[] subject, int profile,
		int partial, uint start = 0, uint jit = 7, int defaults = 0, int mask = 0, uint flags = 0, uint extras = 0,
		uint limit = 1_000_000, uint depth = 1024, uint heap = 65536,
		CancellationToken cancellationToken = default, Action<int>? calloutObserver = null,
		bool anyCrLfNewline = false, bool bsrAnyCrLf = false ) {
		cancellationToken.ThrowIfCancellationRequested();
		ArgumentNullException.ThrowIfNull( pattern ); ArgumentNullException.ThrowIfNull( subject );
		if ( profile is < 0 or > 3 ) { throw new ArgumentOutOfRangeException( nameof( profile ) ); }
		if ( partial is < 0 or > 3 ) { throw new ArgumentOutOfRangeException( nameof( partial ) ); }
		if ( jit is not (0 or 1 or 7) ) { throw new ArgumentOutOfRangeException( nameof( jit ) ); }
		if ( defaults is < 0 or > 63 ) { throw new ArgumentOutOfRangeException( nameof( defaults ) ); }
		if ( mask is < 0 or > 63 ) { throw new ArgumentOutOfRangeException( nameof( mask ) ); }
		if ( pattern.Length > MaximumUnits ) { throw new ArgumentOutOfRangeException( nameof( pattern ) ); }
		if ( subject.Length > MaximumUnits ) { throw new ArgumentOutOfRangeException( nameof( subject ) ); }
		var word = profile >= 2;
		if ( !word && ( pattern.Any( unit => unit > 255 ) || subject.Any( unit => unit > 255 ) ) ) { throw new ArgumentOutOfRangeException( nameof( profile ) ); }
		if ( IntPtr.Size != 8 || !AbiLayout().SequenceEqual( new[] { 64, 40, 80, 16, 24, 56, 32, 32, 56, 64, 8 } ) ) {
			throw new PlatformNotSupportedException( "The pinned native reference requires the qualified 64-bit ABI." );
		}
		using var module = new NativeModule( word );
		using var patternMemory = PartialUnits( pattern, word ); using var subjectMemory = PartialUnits( subject, word );
		var observed = cancellationToken.CanBeCanceled || calloutObserver is not null;
		var input = new CompileInput {
			Pattern = patternMemory.Pointer, Length = (uint)pattern.Length,
			Flags = ( ( profile & 1 ) != 0 ? 0x80000u : 0u ) | ( ( defaults & 1 ) != 0 ? 0x80000000u : 0u )
				| ( ( defaults & 2 ) != 0 ? 0x20000000u : 0u ) | flags | ( observed ? 4u : 0u ),
			JitFlags = jit, Newline = anyCrLfNewline ? 5u : 2u, Bsr = bsrAnyCrLf ? 2u : 1u, NestLimit = 512, MaxPatternLength = MaximumUnits,
			ExtraOptions = extras, MaxLookbehind = 255, MaxCompiledLength = 1_048_576
		};
		var compiled = new CompileResult();
		try {
			module.Compile( ref input, ref compiled );
			cancellationToken.ThrowIfCancellationRequested();
			if ( compiled.Code == 0 ) { return new( "E", compiled.Error, compiled.ErrorOffset, "", "", "", 0, 0 ); }
			if ( compiled.Error != 0 || compiled.Captures > 256 ) { throw new InvalidOperationException( "Unexpected native compile metadata." ); }
			using var info = new NativeMemory( 8 ); CheckInfo( module, compiled.Code, 10, info.Pointer );
			var jitSize = checked( (nuint)unchecked( (ulong)Marshal.ReadInt64( info.Pointer ) ) );
			using var vector = new NativeMemory( checked( ( (int)compiled.Captures + 1 ) * 16 ) );
			var calls = 0; ExceptionDispatchInfo? callbackError = null;
			PartialCallout callback = ( block, data ) => {
				try { calloutObserver?.Invoke( ++calls ); return cancellationToken.IsCancellationRequested ? -37 : 0; }
				catch ( Exception error ) { callbackError = ExceptionDispatchInfo.Capture( error ); return -37; }
			};
			var query = new MatchInput {
				Code = compiled.Code, Subject = subjectMemory.Pointer, Length = (uint)subject.Length, Start = start,
				Options = (uint)PcreNativeMatchPolicy.Options( defaults, mask ) | ( ( partial & 1 ) != 0 ? 0x10u : 0u ) | ( ( partial & 2 ) != 0 ? 0x20u : 0u ),
				Settings = new MatchSettings { Limit = limit, Depth = depth, Heap = heap }, Vector = vector.Pointer,
				Callout = observed ? Marshal.GetFunctionPointerForDelegate( callback ) : 0
			};
			var result = new MatchResult(); module.Match( ref query, ref result ); GC.KeepAlive( callback );
			callbackError?.Throw(); cancellationToken.ThrowIfCancellationRequested();
			if ( result.Code == 0 ) { throw new InvalidOperationException( "Native capture vector is unexpectedly too small." ); }
			var kind = result.Code > 0 ? "M" : result.Code == -1 ? "N" : result.Code == -2 ? "P" : "X";
			var mark = kind is "M" or "N" or "P" ? PartialMark( result.Mark, pattern.Length, word ) : "";
			if ( kind is "N" or "X" ) { return new( kind, result.Code, 0, "", "", mark, compiled.Captures, jitSize ); }
			// PCRE2 defines only vector[0..1] on PARTIAL; never inspect the remaining slots.
			var range = PartialCapture( vector.Pointer, 0, subject.Length );
			var captures = kind == "M" ? String.Join( ",", Enumerable.Range( 0, checked( (int)compiled.Captures + 1 ) )
				.Select( group => PartialCapture( vector.Pointer, group, subject.Length ) ) ) : "";
			return new( kind, result.Code, 0, range, captures, mark, compiled.Captures, jitSize );
		} finally { if ( compiled.Code != 0 ) { module.FreeCode( compiled.Code ); } }
	}

	private static NativeMemory PartialUnits( ushort[] units, bool word ) {
		if ( word ) { return NativeMemory.ForUnits( units ); }
		var memory = new NativeMemory( checked( units.Length + 1 ) );
		try { for ( var i = 0; i < units.Length; i++ ) { Marshal.WriteByte( memory.Pointer, i, (byte)units[i] ); } Marshal.WriteByte( memory.Pointer, units.Length, 0 ); return memory; }
		catch { memory.Dispose(); throw; }
	}
	private static string PartialCapture( nint vector, int group, int length ) {
		var start = unchecked( (ulong)Marshal.ReadInt64( vector, checked( group * 16 ) ) );
		if ( start == UInt64.MaxValue ) { return "-"; }
		var end = unchecked( (ulong)Marshal.ReadInt64( vector, checked( group * 16 + 8 ) ) );
		if ( start > (ulong)length || end > (ulong)length ) { throw new InvalidOperationException( "Native endpoint exceeds the original subject." ); }
		return FormattableString.Invariant( $"{start}:{(long)end - (long)start}" );
	}
	private static string PartialMark( nint pointer, int maximum, bool word ) {
		if ( pointer == 0 ) { return ""; }
		var length = word ? unchecked( (ushort)Marshal.ReadInt16( pointer, -2 ) ) : Marshal.ReadByte( pointer, -1 );
		if ( length > maximum ) { throw new InvalidOperationException( "Native mark exceeds its source bound." ); }
		return String.Concat( Enumerable.Range( 0, length ).Select( index => word
			? unchecked( (ushort)Marshal.ReadInt16( pointer, checked( index * 2 ) ) ).ToString( "X4", CultureInfo.InvariantCulture )
			: Marshal.ReadByte( pointer, index ).ToString( "X2", CultureInfo.InvariantCulture ) ) );
	}
	[UnmanagedFunctionPointer( CallingConvention.Cdecl )]
	private delegate int PartialCallout( nint block, nint data );
}
