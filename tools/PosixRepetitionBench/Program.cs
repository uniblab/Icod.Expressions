using System.Diagnostics;
using System.Globalization;
using System.Runtime;
using System.Runtime.InteropServices;
using PosixRepetitionBench;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
Console.Error.WriteLine( $"{RuntimeInformation.FrameworkDescription}, {RuntimeInformation.OSDescription}, " +
	$"{RuntimeInformation.ProcessArchitecture}, {Environment.ProcessorCount} logical processors, " +
	$"server GC {GCSettings.IsServerGC}, stopwatch {Stopwatch.Frequency} Hz" );
Console.WriteLine( "runtime,order,scalar,repeated_units,input,trial,elapsed_us,allocated_bytes," +
	"baseline_live_bytes,peak_live_bytes,in_search_gcs," +
	"early_request_us,early_observed_bytes,early_latency_us,early_attempts," +
	"late_request_us,late_observed_bytes,late_latency_us,late_attempts" );

foreach ( var length in new[] { 15, 19 } ) {
	foreach ( var order in Enum.GetValues<Repetitions>() ) {
		foreach ( var unit in new[] { "a", "𐐨" } ) {
			foreach ( var prepare in new[] { false, true } ) {
				Measure( length, order, unit, prepare );
			}
		}
	}
}

static void Measure( int length, Repetitions order, string unit, bool prepare ) {
	var scalar = unit == "a" ? "ASCII" : "U+10428";
	var input = prepare ? "prepared" : "ordinary";
	var workload = new Workload( order, unit, length, prepare );
	Console.Error.WriteLine( $"{order}, {length} × {scalar}, {input}" );
	workload.Verify( workload.Match( CancellationToken.None ) );
	for ( var trial = 0; trial <= 5; trial++ ) {
		var time = Measurements.Elapsed( workload );
		var heap = Measurements.PeakLive( workload, time.AllocatedBytes );
		var early = Measurements.Cancel( workload, time.AllocatedBytes / 4 );
		var late = Measurements.Cancel( workload, time.AllocatedBytes * 3 / 4 );
		if ( trial == 0 ) { continue; } // Warm each measurement path before recording.
		Console.WriteLine( String.Join( ",", Environment.Version, order, scalar, length, input, trial,
			time.Microseconds, time.AllocatedBytes, heap.BaselineBytes, heap.PeakBytes, heap.Samples,
			early.RequestMicroseconds, early.ObservedBytes, early.LatencyMicroseconds, early.Attempts,
			late.RequestMicroseconds, late.ObservedBytes, late.LatencyMicroseconds, late.Attempts ) );
	}
}
