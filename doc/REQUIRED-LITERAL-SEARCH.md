# Failed searches with a required literal

An unanchored search for `.*ERROR` used to explore the remaining input
again at each possible start. Doubling an all-`x` string from 512 to 1,024
characters raised cumulative allocation from 58,393,664 to 229,211,216 bytes
on .NET 10. The matcher now scans the decoded input once for `ERROR`.
When that scan fails, the same two searches allocate 9,032 and 17,736
bytes respectively. Prepared UTF-8 input takes 64 bytes in both cases.

## When a miss is conclusive

The strict and GNU compilers analyze the parsed expression before any
POSIX capture decoration. [RequiredLiteral](../src/Internal/Matching/RequiredLiteral.cs)
leaves leading literals to the existing prefix optimization. After the first
nonliteral, it retains the longest consecutive run it can prove necessary.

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

## Measurements

The [per-runtime medians](REQUIRED-LITERAL-SEARCH.csv) compare the merge of
[#500](https://github.com/uniblab/Icod.Expressions/pull/500) with this change.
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

Use .NET SDK 10.0.405 with runtimes 8.0.34, 9.0.23 and 10.0.16. The reference
host ran Debian 13.7 x64 with three logical processors visible to .NET.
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
from the updated benchmark into its `tools/PosixRepetitionBench` directory
and run the same commands there.
