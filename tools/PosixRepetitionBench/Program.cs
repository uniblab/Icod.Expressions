using System.Diagnostics;
using System.Globalization;
using System.Runtime;
using System.Runtime.InteropServices;
using Icod.Expressions.Internal.Locales.Collation;
using Icod.Expressions.Locales;
using PosixRepetitionBench;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
Console.Error.WriteLine( $"{RuntimeInformation.FrameworkDescription}, {RuntimeInformation.OSDescription}, " +
	$"{RuntimeInformation.ProcessArchitecture}, {Environment.ProcessorCount} logical processors, " +
	$"server GC {GCSettings.IsServerGC}, stopwatch {Stopwatch.Frequency} Hz" );
if ( args is ["--required-literal"] ) {
	RequiredLiteralSearch.Run();
	return;
}
if ( args is ["--anchored-search"] ) {
	RequiredLiteralSearch.RunAnchored();
	return;
}
if ( args is ["--leading-bracket"] ) {
	RequiredLiteralSearch.RunLeadingBracket();
	return;
}
if ( args is ["--input-decoding"] ) {
	InputDecoding.Run();
	return;
}
if ( args is ["--successive-matches"] ) {
	SuccessiveMatches.Run();
	return;
}
if ( args is ["--locale-initialization"] ) {
	Console.WriteLine( "runtime,profile,elapsed_us,allocated_bytes,retained_delta_bytes" );
	foreach ( var profile in new[] { Profiles.EnUsUtf8, Profiles.DeDeUtf8, Profiles.TrTrUtf8, Profiles.CsCzUtf8 } ) {
		var before = GC.GetTotalMemory( true );
		var allocated = GC.GetAllocatedBytesForCurrentThread();
		var start = Stopwatch.GetTimestamp();
		var classes = new LanguageCharacterClasses( profile );
		var elapsed = Stopwatch.GetElapsedTime( start ).TotalMicroseconds;
		var bytes = GC.GetAllocatedBytesForCurrentThread() - allocated;
		var retained = GC.GetTotalMemory( true ) - before;
		GC.KeepAlive( classes );
		Console.WriteLine( String.Join( ",", Environment.Version, profile.Name, elapsed, bytes, retained ) );
	}
	return;
}
var namedLocales = args is ["--named-locales"];
if ( args.Length != 0 && !namedLocales ) { throw new ArgumentException( "Unknown benchmark mode." ); }
Console.WriteLine( "runtime,order,scalar,repeated_units,input,trial,elapsed_us,allocated_bytes," +
	"baseline_live_bytes,peak_live_bytes,in_search_gcs," +
	"early_request_us,early_observed_bytes,early_latency_us,early_attempts," +
	"late_request_us,late_observed_bytes,late_latency_us,late_attempts" );

foreach ( var length in namedLocales ? new[] { 6, 7 } : new[] { 15, 19 } ) {
	foreach ( var order in Enum.GetValues<Repetitions>() ) {
		foreach ( var unit in namedLocales ? new[] { "ch", "L·" } : new[] { "a", "𐐨" } ) {
			foreach ( var prepare in new[] { false, true } ) {
				Measure( length, order, unit, prepare, namedLocales );
			}
		}
	}
}

static void Measure( int length, Repetitions order, string unit, bool prepare, bool namedLocales ) {
	var scalar = namedLocales ? (unit == "ch" ? "cs_CZ:ch" : "en_US:L-middle-dot") : (unit == "a" ? "ASCII" : "U+10428");
	var input = prepare ? "prepared" : "ordinary";
	var workload = namedLocales
		? new Workload( order, unit == "ch" ? Profiles.CsCzUtf8 : Profiles.EnUsUtf8, unit, length, prepare )
		: new Workload( order, unit, length, prepare );
	Console.Error.WriteLine( $"{order}, {length} × {scalar}, {input}" );
	workload.Verify( workload.Match( CancellationToken.None ) );
	for ( var trial = 0; trial <= (namedLocales ? 3 : 5); trial++ ) {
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
