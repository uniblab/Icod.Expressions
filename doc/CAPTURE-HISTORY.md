# Share POSIX capture histories

Strict BRE and ERE capture histories now retain immutable views of existing
trace segments. Previously each completed repetition copied its entire child
history into a new list and array. A match of `(a*)` over N characters produced
child arrays for N, N-1 and every shorter candidate. This required quadratic
allocation even for this simple expression. ERE `a*?` also retained those
arrays while qualifying shortest candidates.

## Representation and selection

Each trace node records its depth. A history value stores the ending trace,
its ancestor boundary and the compile-time alternative-slot map. The difference
in depths gives the child count without traversing or copying the segment.
Each completed candidate gets its own immutable view, sharing earlier nodes
with other candidates from the same search. No history is cached on the
compiled expression or shared between independent calls.

A struct enumerator reads children in reverse chronology. The existing
selection stacks restore their original forward comparison order. Alternative
slots still include absent branches. Unequal child counts are aligned before
comparison, preserving the priority of earlier iterations and the distinction
between participating empty and absent captures. Register clearing for repeated
parents and the empty-cycle comparer are unchanged.

Compilation also records whether children can contain shortest repetitions.
The shortest-occurrence pass skips child traversal when none can contribute.
It still visits and charges every applicable occurrence in its original order.
The subsequent [repetition storage optimization](REPETITION-STORAGE.md)
combines each trace link and its value, streams traced sequences and reduces
buffering while preserving the shortest-selection policy.

## Allocation evidence

The [measurements](CAPTURE-HISTORY-ALLOCATIONS.csv) compare merged `9d0fed1`
with this optimization on Linux x64, Debian 13, Release and C# 13, using
.NET 8.0.34, 9.0.23 and 10.0.16. Compilation and subject construction occur
before the counter delta around a synchronous search. Each pattern and input
mode first searches 32 characters to warm the path. The subjects consist only
of ASCII `a` characters. The CSV records cumulative managed allocations at
1,024 and 2,048 characters. The [nested repetition benchmark](POSIX-REPETITION-COSTS.md)
measures elapsed time, sampled peak live managed memory and in-flight cancellation on
ambiguous ERE searches.

Representative .NET 10 ordinary string results for 2,048 characters follow.

| Expression | Before | After |
|---|---:|---:|
| BRE `\(a*\)` | 61.42 MiB | 2.02 MiB |
| ERE `(a*)` | 61.42 MiB | 2.02 MiB |
| ERE `a*?` | 61.77 MiB | 2.60 MiB |

Raw-byte and UTF-8 inputs show the same improvement. The measured allocation
growth is approximately proportional to subject length for these patterns.
General matching can still require exponential work on ambiguous expressions.
Expressions with several shortest operators still buffer candidates.
Nested shortest occurrences can require substantial work. Existing state limits and cancellation remain the
controls for those cases.

## Regression evidence

The 92 outcomes in `tests/History/CaptureHistoryTests.cs` add the following
checks to the existing standards and GNU compatibility corpora.

- Eighteen allocation-growth checks cover the three expressions above, string,
  raw-byte and UTF-8 input, and ordinary and prepared paths. All eighteen fail
  against merged `9d0fed1`. They warm each path, take the minimum of three
  allocation samples, and require doubling a 512-character subject to allocate
  at most 2.75 times as much plus 128 KiB of runtime allowance.
- Thirty-four selection fingerprints preserve the baseline results for greedy,
  shortest and mixed repetitions, alternative ordering, empty iterations,
  repeated-parent scope and BRE backreferences. Each covers all 127 binary
  subjects through length six, start zero and start one where available, and
  both outer-boundary flags disabled or enabled together. The 506 observations
  per expression yield 17,204 baseline observations in total. Current ordinary
  strings, prepared strings, raw bytes, UTF-8 and prepared bytes must agree.
- Thirty-four exact work-budget checks record the smallest finite budget that
  completed a baseline search over `aaaaaa`. That budget must still complete
  with the same result, and one fewer unit must produce the resource-limit
  diagnostic. The budget values and selection digests were generated from the
  merged implementation before this optimization. These are regression evidence
  for the recorded implementation, including managed mixed-nesting policy.
- Six additional cases cover nonzero UTF-16 and source-byte coordinates,
  cancellation followed by reuse, and concurrent calls.

The [test inventory](../tests/README.md) tracks current runtime totals. The public API snapshots,
original 35-source manifest, 214 frozen GNU tests and 44-case extraction
fixture remain pinned. [Capture selection](../src/Internal/Posix/CaptureSelection.cs)
uses parse histories for strict POSIX matching. GNU providers keep their
original ordering without constructing POSIX histories.
