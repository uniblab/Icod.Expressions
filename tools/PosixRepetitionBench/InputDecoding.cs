using System.Diagnostics;
using System.Text;
using Icod.CommandFramework.RegularExpressions;
using Icod.CommandFramework.Text;
using Icod.Expressions.Ere;

namespace PosixRepetitionBench;

internal static class InputDecoding {
	internal static void Run() {
		var first = Provider.Default.Compile( "x" ).Expression!;
		var missing = Provider.Default.Compile( "ERROR" ).Expression!;
		var raw = new RegularExpressionInputOptions { DecodingMode = TextDecodingMode.Bytes };
		var replace = new RegularExpressionInputOptions { InvalidEncodingPolicy = InvalidEncodingPolicy.Replace };
		Console.WriteLine( "runtime,operation,input,source_length,trial,elapsed_us,allocated_bytes" );
		foreach ( var length in new[] { 128, 8192 } ) {
			var text = new string( 'x', length );
			var bytes = Encoding.ASCII.GetBytes( text );
			var prepared = RegularExpressionPreparedStringInput.Prepare( text );
			var preparedBytes = RegularExpressionPreparedByteInput.Prepare( bytes );
			var bmp = String.Concat( "x", new string( '界', length - 1 ) );
			var mixed = String.Concat( text.AsSpan( 2 ), "😀" );
			var wide = String.Concat( Enumerable.Repeat( "😀", length / 2 ) );
			var utf8 = Encoding.UTF8.GetBytes( wide );
			var malformed = Enumerable.Repeat( (byte)0xff, length ).ToArray();
			Measure( "first", "string", length, () => first.Match( text ).Match is { Index: 0, Length: 1 } );
			Measure( "first", "bmp", length, () => first.Match( bmp ).Match is { Index: 0, Length: 1 } );
			Measure( "first", "late-pair", length, () => first.Match( mixed ).Match is { Index: 0, Length: 1 } );
			Measure( "first", "utf8", length, () => first.Match( bytes ).Match is { ByteIndex: 0, ByteLength: 1 } );
			Measure( "first", "raw", length, () => first.Match( bytes, raw ).Match is { ByteIndex: 0, ByteLength: 1 } );
			Measure( "prepare", "string", length, () => RegularExpressionPreparedStringInput.Prepare( text ).Length == length );
			Measure( "prepare", "utf8", length, () => RegularExpressionPreparedByteInput.Prepare( bytes ).Length == length );
			Measure( "prepare", "supplementary", length, () => RegularExpressionPreparedStringInput.Prepare( wide ).Length == length );
			Measure( "prepare", "four-byte", utf8.Length, () => RegularExpressionPreparedByteInput.Prepare( utf8 ).Length == utf8.Length );
			Measure( "prepare", "preserve", length, () => RegularExpressionPreparedByteInput.Prepare( malformed ).Length == length );
			Measure( "prepare", "replace", length, () => RegularExpressionPreparedByteInput.Prepare( malformed, replace ).Length == length );
			Measure( "miss", "prepared-string", length, () => missing.Match( prepared ) is { IsSuccess: true, IsMatch: false } );
			Measure( "miss", "prepared-utf8", length, () => missing.Match( preparedBytes ) is { IsSuccess: true, IsMatch: false } );
		}
	}

	private static void Measure( string operation, string input, int length, Func<bool> run ) {
		var calls = length <= 256 ? 256 : 16;
		for ( var trial = 0; trial <= 5; trial++ ) {
			var before = GC.GetAllocatedBytesForCurrentThread();
			var start = Stopwatch.GetTimestamp();
			for ( var i = 0; i < calls; i++ ) {
				if ( !run() ) { throw new InvalidOperationException( $"Unexpected {operation} result for {input}." ); }
			}
			var elapsed = Stopwatch.GetElapsedTime( start );
			var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
			if ( trial > 0 ) {
				Console.WriteLine( String.Join( ",", Environment.Version, operation, input, length, trial,
					Math.Round( elapsed.TotalMicroseconds / calls, 2 ), allocated / calls ) );
			}
		}
	}
}
