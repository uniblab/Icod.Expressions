# Failed searches with a required literal

An unanchored search for `.*ERROR` used to explore the remaining input
again at each possible start. Doubling an all-`x` string from 512 to 1,024
characters raised cumulative allocation from 58,393,664 to 229,211,216 bytes
on .NET 10. The matcher now scans the decoded input once for `ERROR`.
With [compact decoding](INPUT-DECODING.md#compact-decoding-measurements),
the same two misses allocate 2,200 and 4,248 bytes respectively on
.NET 10.0.0. Prepared UTF-8 input takes 64 bytes in both cases.

## When a miss is conclusive

The strict and GNU compilers analyze the parsed expression before any
POSIX capture decoration. The [analysis](../src/Internal/Matching/RequiredLiteral.cs)
usually leaves leading literals to the prefix optimization. After the first
nonliteral, it tracks the longest consecutive run it can prove necessary.
An [anchor](#anchored-searches) can also fix where a run must occur.

| Strict ERE | Required run | Reason |
| --- | --- | --- |
| `.*(ER)(ROR)` | `ERROR` | Mandatory groups preserve adjacency. |
| `.*(ERROR){1,2}` | `ERROR` | At least one iteration must consume the body. Each repetition boundary ends a run. |
| `.*ERROR?` | `ERRO` | The last `R` is optional. |
| `.*(ERROR\|WARN)!` | `!` | The suffix is required whichever branch succeeds. |
| `.*ERROR\|OK` | None | A branch can bypass `ERROR`. |
| `.*(ERROR)?` | None | The entire group can be empty. |

Assertions, brackets, references and other unrecognized nodes interrupt
a run. The analysis skips alternatives and zero-minimum repetitions.
It uses the parser's interpretation of escaping, grouping and GNU newline
alternation.

The compiled Knuth–Morris–Pratt table preserves overlapping candidates.
Both table construction and the scan use the matcher's scalar equality,
including the selected locale's case policy. The table takes linear space
in the run length. The scan takes linear comparisons in the remaining
decoded units and keeps only a local cursor. Cancellation is checked
during analysis, scanning and fallback.

[Decoding and offset validation](INPUT-DECODING.md) precede the scan.
Preserved opaque bytes interrupt a run. Raw bytes and replacement scalars
keep their usual literal semantics. A hit leaves the original search start,
capture selection, shortest repetitions and GNU backreferences intact.
It can add a scan before normal matching. Searches can still be expensive
when the literal occurs or no run can be proved necessary.

Exact-start requests skip the scan. Finite [match budgets](POSIX-WORK-LIMITS.md)
retain every charge. Custom character providers keep their comparison order
and need no transitivity guarantee. The [77 regression cases](../tests/Regression/RequiredLiteralSearchTests.cs)
cover strict BRE, strict ERE and all 13 named GNU profiles. They check
allocations and results without wall-clock thresholds.

## Anchored searches

By default, `.*ERROR$` requires `ERROR` in the final five decoded units.
On `ERRORx` an earlier occurrence used to trigger a full search from
every position. Comparing the last five units with `ERROR` now rules
out the entire search. On `xERROR`, the comparison succeeds and the
matcher still returns the entire string.

| Pattern | What the matcher can prove |
| --- | --- |
| `^[[:digit:]]+$` | Only position zero can start a match. A later search offset cannot create a new beginning. |
| `(ERROR)$` | The entire body is literal. Only the start five units before the end can work. The matcher still records group 1. |
| `.*(ER)(ROR)$` | The groups are mandatory and adjacent. A suffix hit leaves the original start and both captures to the matcher. |
| `.*MISSING.*R$` | A final `R` is necessary. A separate scan can still reject the subject if `MISSING` is absent. |
| `.*(ERROR)?$` | The group can be skipped. No fixed literal suffix follows from this pattern. |
| `^a\|ok$` | Each branch can bypass the other branch's anchor. Neither boundary applies to the whole pattern. |

The compiler follows the first and last children of sequences and
mandatory groups. It stops at alternatives and repetitions. It uses
parsed assertions, so escaped literals and context-dependent BRE anchors
retain their grammar's meaning. A fixed suffix uses the same scalar
comparison as a literal prefix, including locale-specific case folding
and the distinction between opaque bytes and private-use characters.

With strict `NewLineSensitive` or GNU `NewlineAnchors`, an internal line
boundary may satisfy `^` or `$`. These assertions then stay on the ordinary
path. GNU whole-input assertions still refer to the subject boundaries.
The [execution flags](POSIX-EXECUTION.md) can suppress outer line
boundaries without suppressing GNU whole-input assertions.

The [60 anchored search cases](../tests/Regression/AnchoredSearchTests.cs)
exercise both strict grammars and all 13 GNU profiles. They include
exact starts, finite budgets, malformed input and captures. An end test
cannot rule out expensive backtracking when a suffix is present.

## Anchored search measurements

The [recorded medians](ANCHORED-SEARCH.csv) compare [main after #512](https://github.com/uniblab/Icod.Expressions/commit/9e9c9fb555ab88747158a9a1f31ac04f67300d89)
with [#513](https://github.com/uniblab/Icod.Expressions/pull/513).
These are cumulative managed bytes per strict ERE search. The allocation counts below were identical on .NET 8.0.34,
9.0.23 and 10.0.0.

| Subject | Units | Input | Before | After |
| --- | ---: | --- | ---: | ---: |
| Misplaced `ERROR` | 256 | String | 11,037,760 | 4,680 |
| Misplaced `ERROR` | 512 | String | 43,216,240 | 9,032 |
| Misplaced `ERROR` | 512 | Prepared UTF-8 | 43,207,272 | 64 |
| Final `ERROR` | 512 | String | 194,320 | 194,320 |
| Letters against the digit pattern | 8,192 | String | 3,876,376 | 140,824 |
| Letters against the digit pattern | 8,192 | Prepared string | 3,736,848 | 1,296 |
| Digits against the digit pattern | 8,192 | String | 3,085,560 | 3,085,560 |

The [benchmark](../tools/PosixRepetitionBench/RequiredLiteralSearch.cs)
uses `.*ERROR$` with `ERROR` at the beginning or end of an otherwise
all-`x` subject, and `^[[:digit:]]+$` with all `x` or all `7`. It checks
each result and excludes compilation, input construction, preparation
and a warm-up trial. Each median covers five trials. A trial measures
one miss, 64 suffix hits or 16 digit hits and reports the per-call cost.
Successful searches kept the same allocation. Their elapsed times
varied in both directions across runtimes.

To reproduce on Debian 13 x64 with SDK 10.0.100, run the following at
both revisions. Copy `Program.cs` and `RequiredLiteralSearch.cs` from
the [#513 benchmark](https://github.com/uniblab/Icod.Expressions/tree/948a27a4ffb5a543b4457fa59050a2297a54800e/tools/PosixRepetitionBench)
into the same directory in the #512 checkout.

```sh
export DOTNET_PROCESSOR_COUNT=2
dotnet build tools/PosixRepetitionBench -c Release -m:1
for tfm in net8.0 net9.0 net10.0
do
    dotnet "tools/PosixRepetitionBench/bin/Release/$tfm/PosixRepetitionBench.dll" --anchored-search
done
```

## Measurements

The [per-runtime medians](REQUIRED-LITERAL-SEARCH.csv) compare the merge of
[#500](https://github.com/uniblab/Icod.Expressions/pull/500) with
[#501](https://github.com/uniblab/Icod.Expressions/pull/501).
These rows show strict ERE `.*ERROR` on 1,024 ASCII characters under .NET 10.0.16.

| Subject and input | Before (µs) | After (µs) | Before (bytes) | After (bytes) |
| --- | ---: | ---: | ---: | ---: |
| All x, string | 186,715.2 | 9.2 | 229,211,216 | 17,736 |
| All x, UTF-8 bytes | 192,674 | 12.2 | 229,212,808 | 18,840 |
| All x, raw bytes | 235,698 | 8.1 | 229,203,392 | 9,424 |
| All x, prepared UTF-8 | 189,822.2 | 6.7 | 229,193,544 | 64 |
| Repeated ERROX, string | 344,186 | 10.6 | 309,021,104 | 17,736 |
| Final ERROR, string | 398.5 | 429.7 | 535,144 | 535,144 |

The successful control kept the same allocation on all three runtimes.
At 1,024 characters its median time increased on .NET 8 and 10 and
decreased on .NET 9. The scan only saves matcher work on a miss.

The [benchmark](../tools/PosixRepetitionBench/RequiredLiteralSearch.cs) uses
`x` for misses, repeated `ERROX` truncated to length for partial matches,
and a final `ERROR` for the successful control. It checks the result of
every call. Compilation, input creation, byte preparation and one warm-up
trial are excluded. Each cell is the median of five trials. A trial measures
one miss or the per-call average of 64 successful searches.
Allocated bytes are cumulative on the calling thread. Peak live memory
is a separate [measurement](POSIX-REPETITION-COSTS.md). Timings depend on the host.

## Reproduce

Run these commands at #501 using SDK 10.0.405 with runtimes 8.0.34,
9.0.23 and 10.0.16. The reference host ran Debian 13.7 x64 with three
logical processors visible to .NET.
The project disables tiered compilation and uses nonconcurrent workstation GC.

```sh
export DOTNET_PROCESSOR_COUNT=3
dotnet build tools/PosixRepetitionBench -c Release -m:1
for tfm in net8.0 net9.0 net10.0
do
    dotnet "tools/PosixRepetitionBench/bin/Release/$tfm/PosixRepetitionBench.dll" --required-literal
done
```

For the baseline, check out `160170c2f1559cc0517ca3b6b045f1fd30397e69`
in a separate worktree. Copy only `Program.cs` and `RequiredLiteralSearch.cs`
from the [#501 benchmark](https://github.com/uniblab/Icod.Expressions/tree/d041a20f63bce0039cd7dc0a5aec8f47f9632e24/tools/PosixRepetitionBench)
into the same directory in that worktree and run the commands there.
