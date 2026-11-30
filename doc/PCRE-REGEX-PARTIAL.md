# Bounded regex partial propagation

The [atom/repeat extension](PCRE-ATOM-REPEAT-PARTIAL.md) now widens the operation
beyond this finite-regex checkpoint while preserving the same internal API.

## Admitted operation

The existing internal MatchPartial methods now admit finite regex trees made
only of literals, capturing/noncapturing groups and ordered alternatives in
raw8, UTF8, raw16 and UTF16. Empty branches/groups, named/duplicate captures,
branch reset, literal escapes, lexical casing and effective source policies
retain their existing parser and executor meanings. Admission examines the
whole owned shared tree, including unselected alternatives, before VM lowering.
It never reparses or rewrites the source for partial matching.

Repetition, consuming classes/dot, anchors/boundaries, assertions, references,
calls, conditions, atomic groups, cuts, marks and match-start reset remain
UnsupportedMatchMode. Byte word/line wrappers, tolerant UTF, surrogate-escape
and Turkish-casing extensions keep separate admission decisions. Explicit
literal compilation retains its prior qualified subset.

The existing 25-type internal declaration snapshot is unchanged. Mode/result
shapes, guard order, EndAnchored rejection and original-input ownership remain
as defined by the [literal partial contract](PCRE-LITERAL-PARTIAL.md). The v1
158-source/55-caller complete-match manifest and 19,808 native protocols remain
fixed. Ordinary Match remains complete-only.

## Search and captures

| Situation | Soft | Hard |
|---|---|---|
| `(abc)\|(ab)` on `ab` | Complete second branch; first capture unset. | Partial `0:2`; no completed captures. |
| `abc\|b` on `ab` | Complete at later candidate `1:1`. | Partial at first candidate `0:2`. |
| `abx\|bcd` on `ab` | Retain first frontier `0:2` after later attempts fail. | Stop at `0:2`. |
| `(abc)\|()` on empty input | Complete empty branch. | Partial `0:0`. |
| Same nullable expression with NotEmpty | Partial `0:0`. | Partial `0:0`. |
| Nonnullable `abc` on empty input | No match. | No match. |

A failed required literal at physical EOF records the first call-local range.
Soft then follows the existing failure and retry edges: the byte capture journal
and word frame/continuation machinery restore captures before trying another
branch or candidate. A later complete result discards the remembered frontier.
Hard stops immediately. A final diagnostic also discards the frontier; no
partial payload escapes work/depth errors. Partial results never expose a
half-completed capture vector or borrowed subject memory.

A nullable whole regex permits a zero-length EOF frontier even when that
particular alternative needs another character. Purely empty source/groups do
not manufacture a frontier because they attempt no consuming literal. These
rules preserve empty-match restriction and alternative priority.

## FirstLine admission boundary

The new regex path rejects optimized, unanchored FirstLine partial calls with
UnsupportedMatchMode before reading subject memory. Use caller/source
NoStartOptimize, source NO_JIT, or compiled/per-call anchoring. These paths
retain their direct native qualification. EndAnchored remains invalid and is
rejected before this additional search-policy gate. Explicit literal
compilation keeps its earlier qualified behavior.

Reduced direct-C fixtures show why a generic first-scalar scan cannot implement
the optimized boundary. On the pinned Linux x64 native JIT, FirstLine and Soft
produce these outcomes in all four modes (Hard agrees for these cases):

| Source / subject | Native result |
|---|---|
| `abc\|b` / LF-`ab` | Partial `1:2`; Soft does not retry the later `b`. |
| `éX\|b` / LF-`êé` | No match. |
| `😀X\|b` / LF-`😁😀` | No match. |
| `éX\|ê` / LF-`ëé` | No match. |

Native first-code-unit and bitmap studies take different paths. A scalar-only
search would incorrectly admit a later frontier in the Unicode examples.
The pinned JIT compiler also selects SIMD implementations. Establish a
cross-host start-study contract before admitting the optimized regex policy;
keep this decision separate from nullable/alternative propagation.

The [existing direct oracle](../tests/Pcre/Native/partial-contract.md) accepts
this raw8 query (FirstLine=256, JIT=7, Soft=1):

```text
firstline|0|7|0|0|1|6162637C62|0A6162|0|1000000|1024|65536|256|0
```

It returns `firstline|0|7|0|0|1|P|-2|0|1:2|||0`. Changing the flags to 65792
adds NoStartOptimize and returns no match. The independently built PCRE2 10.48
executable also reproduces the Unicode and nullable boundaries in both widths.
The managed tests compare admitted policies and assert the deferred policy's
no-read guard separately. Word source NO_START_OPT now feeds the effective
partial operation policy as well as the existing lowering studies.

## Qualification and package delivery

The new [regex suite](../tests/Pcre/PcreRegexPartialTests.cs) has 16,609 checks;
combined with the 5,546 existing literal checks, focused qualification totals
22,155. Sixty-two representatives cross all four modes, Soft/Hard, sixteen search/
casing combinations and two newline/BSR contexts. Policy representatives cross
eight compiled defaults, all 64 call masks and every valid original start.
Comparisons include every completed capture, unset/empty distinction, metadata
identity and partial ranges. Complete-only controls use the same native flags.

Deterministic exact/exhausted budgets, cancellation at each charged step,
reuse after interruption, strict UTF/start diagnostics, unreadable-memory
guards, raw-surrogate controls, authoritative slices, mutated caller buffers
and concurrent Soft/Hard/complete calls cover the operation boundary.

A fresh candidate-only package consumer adds 192 protocols, four view controls,
eight cancellation controls and four reuse controls. All 40 PCRE records remain
required, including the existing 136 literal partial and 347 word protocols.
Optimized unanchored regex FirstLine remains independently deferred.
PR validation remains .NET 8/Linux x64 on Ubuntu 24.04; main/release keep their
broader matrix. Both PCRE surfaces remain internal.

Ordinary consuming atoms and repeats are now qualified by the
[extension](PCRE-ATOM-REPEAT-PARTIAL.md). Next: atomic/possessive and newline/grapheme
partial execution before assertions, calls, conditions, anchors/reset and cuts. Iteration, substitution, public API and consumer
migration retain their independent delivery gates; Grep remains last.
