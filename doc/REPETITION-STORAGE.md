# Memory use of repeated matches

On .NET 10, matching `^(a{1,2}?){2,13}b$` against 19 copies of `a` followed by
`b` produced the same whole match and final `aa` capture as
[#501](https://github.com/uniblab/Icod.Expressions/pull/501). For prepared
UTF-8 input, the median sampled increase in live managed memory fell from
6.58 MiB to 21.4 KiB. Cumulative allocation fell from 28.24 MiB to 17.01 MiB.
The matcher still explores all 2,683 successful partitions. It can now
release most of their histories as the search proceeds.

## Which histories must survive?

The [shared matcher](../src/Internal/Matching/Nodes.cs) follows three rules.

- Consuming an input unit moves beyond every earlier position on the path.
  Required empty iterations can repeat until they satisfy the lower bound.
  After that, the existing empty-tail rule stops further empty iterations.
  Only the first empty iteration of a zero-minimum repetition needs a cycle
  comparison with the initial state. That comparison still considers
  captures and GNU registers and ignores POSIX trace identity.
- A single-successor noncapturing atom has one path. A child that appends
  a fresh POSIX trace gives every exit a distinct identity. Neither needs
  a set of previously emitted repetition states. Ambiguous GNU exits retain
  duplicate checks and variable-interval register handling.
- A traced sequence follows each prefix through the suffix with an explicit
  stack of iterators. Each child appends a unique trace, so this produces the
  same final order as collecting all intermediate states at each step.
  Disposing the iterator also disposes the active path. GNU interval
  backreferences still see all prefix exits together.

Each POSIX trace link now stores its own rank and reuses the boundary of
its [child history](CAPTURE-HISTORY.md) as the preceding link. Comparison
and traversal stacks belong to one selection. Compiled expressions and
prepared input retain no search state.

## One shortest operator

The [selector](../src/Internal/Posix/CaptureSelection.cs) counts shortest
operators in the compiled syntax after applying `Minimal`. A single
operator can run many times. A path that uses it N times participates
in exactly the first N [chronological comparisons](POSIX-SHORTEST.md).
It cannot skip one occurrence and then rejoin at the next.

For each depth the selector keeps the earliest start and shortest length
among paths tied at all earlier depths. It keeps one whole-match winner for
paths ending at that depth, including depth zero. Improving occurrence K
invalidates only winners that used K. Paths ending earlier remain eligible.
Longest whole span and POSIX capture order resolve ties and choose among the
surviving depths. With several shortest operators a path may skip one operator
and still use another. The full ordered elimination algorithm remains in use
for those expressions.

Work accounting preserves the original two passes. Let N be the number of
completed candidates, K the largest observed occurrence count, and L the
longest surviving prefix. Each of K keys originally inspected all N
candidates. Only the first L keys had a surviving minimum and inspected
all N candidates again. The selector charges `N × (K + L)` units in addition
to the original trace visits. For example, `^(a+?.){1,3}` on `aabaaaa`
admits three occurrences, but the earliest shortest choice consumes
`aa` and stops before `b`. The search succeeds at 212 states and reports
`MatchResourceLimitExceeded` at 211.

## Results

The [96 case medians](REPETITION-STORAGE.csv) compare the merge of #501
(`d041a20`) with this implementation. These rows use .NET 10.0.16, 19
ASCII units followed by `b` and prepared UTF-8 input.

| Repetition order | Before (ms) | After (ms) | Allocated bytes before | Allocated bytes after | Sampled peak increase before (bytes) | After (bytes) |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Greedy | 38.28 | 14.53 | 26,800,392 | 17,839,280 | 6,898,952 | 24,760 |
| Inner shortest | 41.77 | 15.14 | 29,614,864 | 17,840,080 | 6,896,120 | 21,928 |
| Outer shortest | 40.78 | 16.73 | 28,368,792 | 17,839,632 | 6,800,240 | 25,000 |

All 96 medians decreased for elapsed time, cumulative allocation and sampled
peak increase. The harness sampled the managed heap after forced collections
during separate calls. It can miss transient peaks. Native allocations and
stack space are outside that measurement. Elapsed time and cancellation
latency depend on scheduling on this shared host.

Each build recorded 864 cancellation latencies, with requests near 25% and
75% of reference allocation progress. The nearest-rank 95th percentile
changed from 0.511 ms to 0.504 ms. The maximum increased from 11.72 ms to
14.69 ms. One updated search finished before cancellation took effect and
required a second attempt. All other recorded cancellations took one attempt.

The [36 regression cases](../tests/History/RepetitionStorageTests.cs)
check 11 warmed allocation bounds and 25 exact state budgets with matching
and capture expectations. All 11 allocation checks exceeded their limits
on #501. These tests impose no timing thresholds. Ambiguous expressions
can still require exponential work. Keep [work limits](POSIX-WORK-LIMITS.md)
and cancellation in place for expensive workloads.

## Reproduce

Use separate worktrees for the two builds. The unchanged
[benchmark](../tools/PosixRepetitionBench) ran on Debian 13.7 x64 with
SDK 10.0.405, runtimes 8.0.34, 9.0.23 and 10.0.16, nonconcurrent workstation
GC and tiered compilation disabled.

```sh
export DOTNET_PROCESSOR_COUNT=3
dotnet build tools/PosixRepetitionBench -c Release -m:1
for tfm in net10.0 net8.0 net9.0
do
    dotnet "tools/PosixRepetitionBench/bin/Release/$tfm/PosixRepetitionBench.dll" > "$tfm.csv"
done
dotnet tools/PosixRepetitionBench/bin/Release/net10.0/PosixRepetitionBench.dll --named-locales > named-net10.0.csv
```

Group trials by runtime, order, unit, input length and preparation mode.
Take the median of each column separately, computing
`peak_live_bytes - baseline_live_bytes` within each trial first.
The [C.UTF-8 workloads](POSIX-REPETITION-COSTS.md) use five recorded
trials per case on all three runtimes. The [Czech and English workloads](LOCALE-QUALIFICATION.md#nested-repetition-observations)
use three trials per case on .NET 10. Each completed search checks the
whole match, the final capture and their original byte values.
