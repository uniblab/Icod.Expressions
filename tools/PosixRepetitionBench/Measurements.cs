using System.Diagnostics;

namespace PosixRepetitionBench;

internal readonly record struct Timing( double Microseconds, long AllocatedBytes );
internal readonly record struct LiveHeap( long BaselineBytes, long PeakBytes, int Samples );
internal readonly record struct Cancellation( double RequestMicroseconds, long ObservedBytes, double LatencyMicroseconds, int Attempts );

internal static class Measurements {
	internal static Timing Elapsed( Workload workload ) {
		Collect();
		var before = GC.GetAllocatedBytesForCurrentThread();
		var start = Stopwatch.GetTimestamp();
		var result = workload.Match( CancellationToken.None );
		var end = Stopwatch.GetTimestamp();
		var bytes = GC.GetAllocatedBytesForCurrentThread() - before;
		workload.Verify( result );
		return new( Stopwatch.GetElapsedTime( start, end ).TotalMicroseconds, bytes );
	}

	internal static LiveHeap PeakLive( Workload workload, long allocatedBytes ) {
		using var run = new ObservedSearch( workload, CancellationToken.None );
		var baseline = CollectLiveBytes();
		var peak = 0L;
		var count = 0;
		var interval = Math.Max( 128 * 1024, allocatedBytes / 48 );
		var next = interval;
		run.Start();
		while ( run.WaitForProgress( next, out var observed ) ) {
			var live = CollectLiveBytes();
			if ( run.EndTicks != 0 ) { break; }
			peak = Math.Max( peak, live );
			count++;
			next = observed + interval;
		}
		run.Finish( workload, CancellationToken.None );
		if ( count == 0 ) { throw new InvalidOperationException( "No full GC sampled the active search." ); }
		return new( baseline, peak, count );
	}

	internal static Cancellation Cancel( Workload workload, long targetBytes ) {
		for ( var attempt = 1; attempt <= 3; attempt++ ) {
			using var source = new CancellationTokenSource();
			using var run = new ObservedSearch( workload, source.Token );
			Collect();
			run.Start();
			var requested = 0L;
			if ( run.WaitForProgress( targetBytes, out var observed ) ) {
				requested = Stopwatch.GetTimestamp();
				source.Cancel();
			}
			if ( run.Finish( workload, source.Token ) ) {
				if ( requested <= run.StartTicks || run.EndTicks < requested ) {
					throw new InvalidOperationException( "Cancellation occurred outside the measured search." );
				}
				return new( Stopwatch.GetElapsedTime( run.StartTicks, requested ).TotalMicroseconds, observed,
					Stopwatch.GetElapsedTime( requested, run.EndTicks ).TotalMicroseconds, attempt );
			}
			// A completed match can win the race with the observer. Count that attempt and retry.
		}
		throw new InvalidOperationException( "Three searches finished before cancellation could be observed." );
	}

	private static void Collect() =>
		GC.Collect( GC.MaxGeneration, GCCollectionMode.Forced, blocking: true, compacting: true );

	private static long CollectLiveBytes() {
		Collect();
		var info = GC.GetGCMemoryInfo( GCKind.FullBlocking );
		return info.HeapSizeBytes - info.FragmentedBytes;
	}
}
