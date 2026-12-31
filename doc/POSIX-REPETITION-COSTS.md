# Resource costs of nested ERE repetitions

This record predates streaming of POSIX capture histories. The
[updated comparison](REPETITION-STORAGE.md) runs the same workloads
against the merge of #501 and the streaming implementation.

At 15 repeated characters, the inner-shortest cases used 1.84–1.87 MiB of
additional live managed memory at their median sampled peaks. The outer-shortest
cases used 1.49–1.51 MiB. At 19 characters, all three repetition orders had
median sampled peaks between 6.48 and 6.63 MiB, including the all-greedy
control. The largest individual sampled increase for a mixed order was
6,969,232 bytes (6.65 MiB).

## Results

Each range spans 12 case medians across .NET 8, 9 and 10, two literal widths,
and ordinary and prepared UTF-8 input. Each median is taken over five trials
of the same case. Memory is the increase above that trial's pre-search baseline.
Early and late latency measure the time from a cancellation request to its
observation by the caller.

| Repeated characters | Repetition order | Elapsed (ms) | Sampled peak live increase (MiB) | Early latency (µs) | Late latency (µs) |
|---:|---|---:|---:|---:|---:|
| 15 | Greedy | 5.77–7.94 | 1.46–1.50 | 87.0–191.2 | 62.0–187.0 |
| 15 | InnerShortest | 6.91–10.81 | 1.84–1.87 | 66.9–149.2 | 68.2–151.8 |
| 15 | OuterShortest | 5.80–8.37 | 1.49–1.51 | 72.7–167.3 | 57.7–153.2 |
| 19 | Greedy | 26.44–36.43 | 6.48–6.63 | 84.5–179.5 | 88.3–173.5 |
| 19 | InnerShortest | 33.32–49.37 | 6.48–6.57 | 74.0–209.1 | 82.8–197.2 |
| 19 | OuterShortest | 25.50–41.51 | 6.48–6.63 | 93.2–232.9 | 81.2–192.4 |

For example, on .NET 10.0.16 with 19 ASCII characters and ordinary byte input,
the inner-shortest search took 36.15 ms with a 6.51 MiB live increase. The
outer-shortest search took 33.12 ms with a 6.50 MiB increase. The all-greedy
control took 35.52 ms with a 6.62 MiB increase. These are medians for that
case. Both subject sizes exercise candidate buffering in the mixed orders.
Attributing the shared footprint to individual objects would require an
object-level profile.

Across the 480 recorded mixed-order cancellations, the median was 0.110 ms,
the nearest-rank 95th percentile was 0.318 ms, and the maximum was 2.322 ms.
Six observations exceeded 1 ms. The largest latency across all 720 requests
was 7.678 ms in the all-greedy control. Every recorded request cancelled on its
first attempt. The 360 heap trials captured 11–47 in-search full collections
each. The [raw CSV](POSIX-REPETITION-COSTS.csv) includes every recorded trial.

## Workloads

All three searches use strict `Ere.Provider`, `Locale.CUtf8`, one permitted
starting position and a budget of 4,000,000 match states. In the table, `u`
stands for a literal ASCII `a` or a literal U+10428 (`𐐨`, four UTF-8 bytes).

| Order in the CSV | ERE | Final captured units |
|---|---|---:|
| Greedy | `^(u{1,2}){2,13}b$` | 1 |
| InnerShortest | `^(u{1,2}?){2,13}b$` | 2 |
| OuterShortest | `^(u{1,2}){2,13}?b$` | 1 |

Each subject ends in `b`. The preceding 15 or 19 units can be partitioned into
972 or 2,683 eligible sequences of one- and two-unit groups, respectively.
Anchoring fixes the whole span. The inner-shortest rule leaves the longer
groups at the end. The greedy child takes pairs from the beginning. The
harness checks the whole match and final capture against their expected
source bytes and offsets after every completed search. This extends the
[bounded mixed-repetition examples](POSIX-SHORTEST.md#mixed-repetitions).

Both ordinary and prepared input use the byte API in UTF-8 mode. The ordinary
call decodes its input during the search. The prepared case reuses a snapshot
created before measurement. Compilation and subject construction take place
once per case.

## Measurement method

Each framework runs in its own process. Each of its 24 cases gets one warm-up
match, one unrecorded round through all measurement paths, and five recorded
rounds. Each round uses separate calls for elapsed time, live heap, early
cancellation and late cancellation.

- **Elapsed time.** A blocking full collection precedes the trial. A stopwatch
  surrounds only the synchronous public match call. The calling thread's
  allocated-byte delta provides the reference for the other passes.
  Result verification and CSV output follow timing.
- **Live memory.** A dedicated match thread waits while the observer takes a
  compacting generation-2 baseline with the expression and input resident.
  During the search the observer requests further compacting collections at
  allocation intervals of at least 128 KiB or one forty-eighth of the reference
  allocation, whichever is larger. At each collection it reads
  `HeapSizeBytes - FragmentedBytes` for that full GC. It accepts the reading
  only while the match is still active. The CSV retains the baseline, the
  largest accepted process-wide live managed heap and the number of samples.
  The tables subtract the baseline. Short-lived peaks between collections can
  be higher. Native stacks and other unmanaged memory are outside this metric.
  [Heap size](https://learn.microsoft.com/dotnet/api/system.gcmemoryinfo.heapsizebytes)
  and [fragmentation](https://learn.microsoft.com/dotnet/api/system.gcmemoryinfo.fragmentedbytes).
- **Cancellation latency.** Two fresh calls receive a request after observed
  process-wide allocations reach 25% or 75% of that round's reference. The
  observer confirms progress with the precise allocation counter. These
  percentages describe allocation progress within the call. The stopwatch
  interval begins immediately before `Cancel()` and ends on the worker as the
  public call exits with its own token's `OperationCanceledException`. It
  includes scheduling and exception propagation. The CSV also records time
  from entry to request and observed bytes at the trigger. A search that
  finishes before cancellation is observed must pass normal result checks.
  The harness counts that attempt and can try up to three times. All observed
  latencies are retained. [Allocation counter](https://learn.microsoft.com/dotnet/api/system.gc.gettotalallocatedbytes).

## Reproduce

The reference run used Linux x64 on Debian 13.7, an AMD EPYC 9V74, .NET SDK
10.0.405, and runtimes 8.0.34, 9.0.23 and 10.0.16. The benchmark project
uses workstation GC with concurrent GC and tiered compilation disabled.
The run exposed two logical processors to .NET and used a 1 GHz stopwatch.
Run the frameworks serially on an otherwise idle host with the command below.

```sh
DOTNET_PROCESSOR_COUNT=2 sh tools/PosixRepetitionBench/run.sh repetitions.csv
```

For a single runtime, build `tools/PosixRepetitionBench` in Release, then run
`dotnet tools/PosixRepetitionBench/bin/Release/net10.0/PosixRepetitionBench.dll`
with the desired framework path. Standard output contains the CSV. Standard
error identifies the runtime and active case. The measurements characterize the
listed patterns and environment. The [work-limit contract](POSIX-WORK-LIMITS.md)
defines the library's matching guarantees.
