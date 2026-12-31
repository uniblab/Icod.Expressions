using System.Diagnostics;
using System.Text;
using Icod.CommandFramework.RegularExpressions;
using Icod.CommandFramework.Text;
using Icod.Expressions.Ere;

namespace PosixRepetitionBench;

internal static class RequiredLiteralSearch {
	internal static void Run() {
		var expression = Provider.Default.Compile( ".*ERROR" ).Expression!;
		var raw = new RegularExpressionInputOptions { DecodingMode = TextDecodingMode.Bytes };
		Console.WriteLine( "runtime,subject,units,input,trial,elapsed_us,allocated_bytes" );
		foreach ( var length in new[] { 256, 512, 1024 } ) {
			var absent = new string( 'x', length );
			var bytes = Encoding.ASCII.GetBytes( absent );
			var prepared = RegularExpressionPreparedByteInput.Prepare( bytes );
			var partial = String.Concat( Enumerable.Repeat( "ERROX", (length + 4) / 5 ) )[..length];
			var present = String.Concat( absent.AsSpan( 5 ), "ERROR" );
			Measure( "absent", length, "string", () => expression.Match( absent ) is { IsSuccess: true, IsMatch: false } );
			Measure( "absent", length, "utf8", () => expression.Match( bytes ) is { IsSuccess: true, IsMatch: false } );
			Measure( "absent", length, "raw", () => expression.Match( bytes, raw ) is { IsSuccess: true, IsMatch: false } );
			Measure( "absent", length, "prepared", () => expression.Match( prepared ) is { IsSuccess: true, IsMatch: false } );
			Measure( "partial", length, "string", () => expression.Match( partial ) is { IsSuccess: true, IsMatch: false } );
			// Batch the positive control so that the timing includes routine collections
			// on both builds, independent of how much garbage earlier misses produced.
			Measure( "present", length, "string", () => expression.Match( present ).Match is { Index: 0 } hit && hit.Length == length,
				searchesPerTrial: 64 );
		}
	}

	private static void Measure( string subject, int length, string input, Func<bool> search, int searchesPerTrial = 1 ) {
		// Compile, construct inputs, prepare bytes and warm up outside the recorded calls.
		for ( var trial = 0; trial <= 5; trial++ ) {
			var before = GC.GetAllocatedBytesForCurrentThread();
			var start = Stopwatch.GetTimestamp();
			var correct = true;
			for ( var i = 0; i < searchesPerTrial; i++ ) { correct &= search(); }
			var elapsed = Stopwatch.GetElapsedTime( start );
			var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
			if ( !correct ) { throw new InvalidOperationException( $"Unexpected {subject} result on {input}." ); }
			if ( trial > 0 ) {
				Console.WriteLine( String.Join( ",", Environment.Version, subject, length, input, trial,
					Math.Round( elapsed.TotalMicroseconds / searchesPerTrial, 1 ), allocated / searchesPerTrial ) );
			}
		}
	}
}
