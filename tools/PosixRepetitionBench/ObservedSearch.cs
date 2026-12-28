using System.Diagnostics;
using System.Runtime.ExceptionServices;
using Icod.CommandFramework.RegularExpressions;

namespace PosixRepetitionBench;

// The observer can take an idle heap baseline after the worker is ready. Matching
// starts only when Start opens the gate. Join and verification are outside the timestamps.
internal sealed class ObservedSearch : IDisposable {
	private readonly ManualResetEventSlim ready = new();
	private readonly ManualResetEventSlim gate = new();
	private readonly Thread worker;
	private long allocatedAtStart;
	private long start;
	private long end;
	private RegularExpressionByteMatchResult? result;
	private Exception? failure;

	internal ObservedSearch( Workload workload, CancellationToken token ) {
		worker = new Thread( () => {
			ready.Set();
			gate.Wait();
			allocatedAtStart = GC.GetTotalAllocatedBytes( precise: true );
			Volatile.Write( ref start, Stopwatch.GetTimestamp() );
			try {
				result = workload.Match( token );
			} catch ( Exception error ) {
				failure = error;
			} finally {
				Volatile.Write( ref end, Stopwatch.GetTimestamp() );
			}
		} );
		worker.Start();
		ready.Wait();
	}

	internal long StartTicks => Volatile.Read( ref start );
	internal long EndTicks => Volatile.Read( ref end );

	internal void Start() {
		gate.Set();
		while ( StartTicks == 0 ) { Thread.Yield(); }
	}

	// The inexpensive process counter gates the precise reading. Only the match
	// worker is doing application work while the observer waits.
	internal bool WaitForProgress( long targetBytes, out long observedBytes ) {
		while ( EndTicks == 0 ) {
			if ( GC.GetTotalAllocatedBytes() - allocatedAtStart >= targetBytes ) {
				observedBytes = GC.GetTotalAllocatedBytes( precise: true ) - allocatedAtStart;
				if ( observedBytes >= targetBytes ) { return EndTicks == 0; }
			}
			Thread.Yield();
		}
		observedBytes = 0;
		return false;
	}

	internal bool Finish( Workload workload, CancellationToken token ) {
		worker.Join();
		if ( failure is OperationCanceledException cancelled && token.IsCancellationRequested &&
			cancelled.CancellationToken == token ) {
			return true;
		}
		if ( failure is not null ) { ExceptionDispatchInfo.Throw( failure ); }
		workload.Verify( result! );
		return false;
	}

	public void Dispose() {
		gate.Set();
		worker.Join();
		gate.Dispose();
		ready.Dispose();
	}
}
