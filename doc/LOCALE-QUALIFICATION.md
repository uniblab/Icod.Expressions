# Strict named-locale selection and resource qualification

The [strict matching policy](LOCALE-MATCHING.md) applies to all four
[language profiles](LOCALE-PROFILES.md). These tests exercise the public
BRE and ERE providers. They establish the managed selection policy.
GNU comparisons and unspecified POSIX cases have separate expectations.

## Independent selection matrix

The three-scalar Kannada sequence U+0CC6 U+0CC2 U+0CD5 and its two-scalar
prefix are declared by each of the four profiles. The tests use a bracket
with all three ordinary scalar members and both named sequences. An
independent finite language enumerates literal partitions (one to three
groups, with one or two bracket occurrences per group), without consulting
the parser, matcher, or generated locale data. It ranks the successful
partitions by the documented complete-span and chronological capture
policies, rather than atom count or order of bracket transitions.

The 124 subjects include every string of zero through four characters
from the three-scalar alphabet and three longer/disrupted inputs. For
each subject every start and both exact/unanchored searches are checked.
The five pattern families are:

- Strict ERE and BRE repeated greedy captures.
- Strict BRE repeated captures followed by a backreference to the final
  capture (literal equality, not weight equality).
- Inner-shortest/outer-greedy and inner-greedy/outer-shortest ERE nesting.

Three suffixes (empty, U+0CD5, and exclamation mark) exercise suffix growth
and failure, except for the reference family, whose suffix is the
backreference itself. With the four profiles this yields 58,968 independent
selection decisions, each checked across five execution paths: ordinary
text, prepared text, ordinary UTF-8, prepared UTF-8, and suppressed text
captures. Prepared paths substitute equal-endpoint ranges for named
symbols, reverse all shortest modifiers under Minimal where applicable,
and use a finite state budget. The oracle checks whole and group spans,
converting expected character offsets to original UTF-8 byte coordinates.
It is independent of engine candidate enumeration, but deliberately models
the specified **managed** repeated-capture and shortest policy.

Further cases check nested participating-empty and absent registers,
newline-sensitive interior anchors with execution flags, supplementary
prefixes, resource failures without a partial match, cancelled prepared
searches and reuse, and concurrent profiles sharing prepared UTF-8 input
with different case families. Raw-byte input is checked separately using
U+00B7. These add 25 xUnit outcomes (16,098 across 49 subsets).

## Compact scalar lookup

Previously every scalar in the collation dictionary retained a
CollatingElement, a scalar array and a name string, even though the matcher
only needed its order and primary class. The scalar index now retains
value-only order, primary-class and native-rule metadata in a frozen
dictionary. Scalar endpoint descriptors are projected only when parsing
or enumerating the data. Sequence spelling and tuple indexes retain
their existing immutable objects. Range/equivalence traversal reads
weights directly, including for scalars; there is no per-probe allocation,
global segmentation, change in case closure or change to resource charges.

The existing data digest checks still enumerate every entry, with its
original scalar/name, order, primary class and rule. Four new tests compare
the projected metadata to the hot-path weight lookup for every declared
element and verify zero current-thread allocations during a warmed
complete lookup traversal. A .NET 8 control that read the same elements
without looking up weights also recorded a nonzero counter change during
a garbage collection. The test repeats a nonzero measurement only when
the generation 0 collection count changed during the traversal. A nonzero
measurement without a collection fails immediately. Three consecutive
nonzero measurements always fail. Sequence descriptors retain identity; scalar
descriptors now have value semantics for their metadata, not object
identity. No change to the packaged Brotli artifacts was required.

## Initialization observations

The [raw initialization CSV](LOCALE-INITIALIZATION-COSTS.csv) records three
fresh processes per revision, alternating the merged #489 baseline
(commit 0af6093a900e27d79862b8c86ab6ea2aa80518ca) and this change, both using
the same Release benchmark code and .NET 10.0.16 Linux x64 runtime. Each
process accesses English, German (shared international data), Turkish and
Czech in that order. Current-thread allocation is measured around adapter
construction, and retained heap is the difference between forced-GC
managed heap readings. The first profile includes shared cold state and
JIT effects. These are process-level observations, not object-level
retention or peak memory bounds.

| Median of three whole-catalog sums | Prior lookup | Compact lookup |
| --- | ---: | ---: |
| Initialization allocated bytes | 57,027,992 | 29,338,912 |
| Retained managed heap delta (bytes) | 23,297,096 | 7,778,656 |
| Initialization elapsed (ms) | 891.10 | 666.17 |

Retained heap fell by about 66.6%, and allocated bytes by about 48.6%.
Time readings are exploratory; builds and qualification ran concurrently
on this shared host. These data do not establish a startup SLA. The
compressed collation resource set remains 61,108 bytes.

## Nested repetition observations

The [repetition storage comparison](REPETITION-STORAGE.md) repeats these
workloads on .NET 10 after the capture-history changes. The measurements
below describe the original qualification run.

The [raw search CSV](LOCALE-REPETITION-COSTS.csv) contains 72 recorded
trials. Two profiles/subjects, two lengths, three repetition orders and
ordinary/prepared UTF-8 make 24 cases, each with one warm-up round
discarded and three recorded rounds. All searches are anchored and use a
20,000,000-state budget. For a pair P (Czech ch or English L followed by
U+00B7), B is a list containing both ordinary scalars and the equivalence
of the pair: for example, the Czech list is `[ch[=ch=]]`. The subject
contains six or seven copies of P followed by b.

| Order | Pattern with B substituted |
| --- | --- |
| Greedy | `^(B{1,2}){2,7}b$` |
| InnerShortest | `^(B{1,2}?){2,7}b$` |
| OuterShortest | `^(B{1,2}){2,7}?b$` |

Whole-span verification and independent finite width enumeration check
the final capture's original byte index, length and value on every
completed call. Unlike a literal-only repeated workload, each subject
admits both scalar and contraction paths. The same
[measurement method](POSIX-REPETITION-COSTS.md#measurement-method)
records synchronous elapsed time, allocation, sampled peak live managed
heap above the pre-search baseline, and early/late cancellation latency
at 25%/75% allocation progress. Compilation, data loading and prepared
input creation do not count toward the search measurements.

The table gives the range of the three-trial medians across both profiles
and both input modes for each length/order.

| Pairs | Repetition order | Elapsed (ms) | Peak live increase (MiB) |
| ---: | --- | ---: | ---: |
| 6 | Greedy | 29.33–36.42 | 3.08–3.11 |
| 6 | InnerShortest | 29.70–39.59 | 3.38–3.66 |
| 6 | OuterShortest | 43.29–69.56 | 3.39–3.41 |
| 7 | Greedy | 153.47–1370.71 | 6.86–7.43 |
| 7 | InnerShortest | 157.48–305.56 | 7.33–7.39 |
| 7 | OuterShortest | 100.55–148.26 | 7.20–7.38 |

Each live-heap trial sampled 11–47 full collections during active
matching. All 144 cancellation requests were observed on their first
attempt; the median latency was 0.600 ms, the nearest-rank 95th percentile
7.419 ms, and the maximum 25.692 ms. No latency or elapsed-time observation
was discarded. The shared execution host was running builds and tests
during measurement, which limits timing comparisons and likely
contributed to the 7-pair greedy timing outlier. These are preliminary
single-host workload measurements, not portable thresholds or hard heap
bounds. No release gate is inferred solely from these timings.

### Reproduce

The host was Linux x64 Debian 13, Intel Xeon Platinum 8573C, .NET SDK
10.0.405/.NET runtime 10.0.16, two .NET logical processors and workstation
GC. The benchmark disables concurrent GC and tiered compilation. The
original C.UTF-8 benchmark mode and CSV remain unchanged. The recorded
language measurements used the original internal compiler. Replays now
compile through `Ere.Provider`. The initialization probe still measures
the underlying tables directly.

```sh
export DOTNET_PROCESSOR_COUNT=2
dotnet build tools/PosixRepetitionBench/PosixRepetitionBench.csproj -c Release -f net10.0
dotnet tools/PosixRepetitionBench/bin/Release/net10.0/PosixRepetitionBench.dll --locale-initialization
dotnet tools/PosixRepetitionBench/bin/Release/net10.0/PosixRepetitionBench.dll --named-locales
```

To reproduce the baseline initialization comparison, use a detached worktree
of the specified baseline, copy this revision's benchmark Program.cs and
Workload.cs into its benchmark project, and add the same benchmark
InternalsVisibleTo attribute to its AssemblyInfo.cs. Build and run it
with the same options. Advance the trial column for each fresh process,
and label its revision base or compact.

## Remaining boundaries

The strict managed matrix is substantially broader; it is not exhaustive
over all grammar/locale interactions, all source forms, or OS/runtime
resource performance. The subsequent [GNU bracket qualification](GNU-LOCALE-BRACKETS.md)
records glibc and included Gnulib results separately across all canonical
syntax profiles. See [native execution](GNU-LOCALE-EXECUTION.md) and
[package checks](LOCALE-PACKAGE.md) for additional evidence.
