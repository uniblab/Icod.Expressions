# Ordinary assertions in partial matching

## Operation and admission

The internal Soft/Hard operation now admits bounded ordinary positive and
negative lookahead and lookbehind in raw8, UTF8, raw16 and UTF16. Assertions
compose with admitted groups, alternatives, atomic/possessive wrappers,
repetition, anchors, boundaries and match-start reset outside assertions.
The existing complete-mode compiler must first accept the source.

Every assertion partial call requires both caller/source **NoStartOptimize**
and **interpreter dispatch**, selected by source `(*NO_JIT)` or call-time
Anchored. Compiled anchoring alone does not select interpreter dispatch. These
whole-tree guards run before subject-span access. The bounded operation does
not approximate native JIT or first-unit/bitmap study.

Non-atomic assertions, a lookbehind containing another lookbehind (including
through lookahead), and `\K` inside any assertion remain deferred. References,
calls, conditions, cuts, marks and script runs remain deferred. Earlier
quantified-expression, FirstLine, raw bounded ALLANY and byte-extension gates
remain in force. Invalid mode and EndAnchored retain their existing priority.
[Previous operation](PCRE-ANCHOR-BOUNDARY-PARTIAL.md)

No public API or selected internal declaration changes. The 25-type snapshot,
v1 158-source/55-caller manifest and 19,808 frozen native protocols are unchanged.

## EOF, captures and left context

The following examples use `(*NO_JIT)(*NO_START_OPT)` and report original-unit
`start:length` ranges:

| Pattern / subject | Soft | Hard |
|---|---|---|
| `(?=ab)` / empty | Partial `0:0`. | Partial `0:0`. |
| `(?=ab)` / `a` | Partial `0:1`. | Partial `0:1`. |
| `(?!ab)` / `a` | Complete `0:0`. | Partial `0:1`. |
| `a(?!bc)` / `ab` | Complete `0:1`. | Partial `0:2`. |
| `(?=a*)` / empty | Complete `0:0`. | Partial `0:0`. |
| `(?!a*)` / empty | Partial `0:0`. | Partial `0:0`. |
| `(?<=a)b` / `a` | Partial `1:0`. | Partial `1:0`. |
| `(?<=a\|bc)d` / `bc` | Partial `2:0`. | Partial `2:0`. |
| `(?<=(?=ab)a)b` / `a` | Partial `1:0`. | Partial `1:0`. |
| `(?=(?<x>ab))a` / `ab` | Complete group zero `0:1`, x `0:2`. | Same complete captures. |

An assertion contributes zero outer length even when its body requires input.
Its body still executes consuming EOF checks through existing assertion frames.
Soft can remember a frontier, fail a positive assertion or succeed a negative
assertion, and later return a complete path. Hard stops immediately at the
first qualified frontier. A nullable negative body can record a frontier and
then fail, leaving Soft with that frontier if no complete path exists.

Complete assertion captures retain original coordinates and can extend beyond
group zero. Negative and failed paths restore captures through the existing
journal. Partial results contain only the original-candidate frontier range;
they do not expose unfinished captures. Reset outside assertions changes a
complete reported start while preserving the partial candidate start.

Admission records maximum lookbehind width independently of zero outer length.
The byte partial interpreter rewinds that many UTF scalars from the requested
start for bounded reverse/context reads; full strict UTF8 validation is unchanged.
Raw bytes retain direct unit access. Word execution retains its existing
requested-start/lookbehind validation window and original-unit coordinates.
Nonzero starts, supplementary scalars, ranged branches and forward assertions
inside lookbehind have separate qualification. Reverse-window work is charged
and cancellable.

## Existing executors and bounds

Complete matching keeps its existing byte graph, including fast literal
assertions. An admitted byte partial program expands those literal assertions
to ordinary assertion frames and consuming instructions, retaining casing and
scalar widths. This is another graph for the existing VM. Expansion retains
the 4,096-instruction cap: if it cannot fit, complete compilation and matching
remain available and partial calls return UnsupportedMatchMode before input
access. Source limits and complete-mode admission do not widen.

The existing iterative word partial lowering now preserves assertion bodies,
reverse prefixes, original branch order and ranged-behind endpoint checks.
Direct assertion repeats retain zero-width progress behavior; enclosing group
repeats keep their existing final-required-progress check. Complete branches
and admission budgets remain unchanged. Both executors retain the shared
1,024-frame ceiling, work limits, cancellation and call-local state.

## Qualification and delivery

The [assertion suite](../tests/Pcre/PcreAssertionPartialTests.cs) adds 12,565
tests. Together with earlier partial suites, focused qualification is 72,808
tests. Coverage includes positive/negative assertions, nested forward assertions,
fixed/ranged lookbehind, alternatives, capture rollback, assertion/group
repetition, casing, newline/UCP controls, eight compiled policy combinations
and all 64 call masks. Complete controls, exact work budgets, cancellation at
every charged step, shared frame exhaustion, nonzero validation windows, owned
source/results, concurrent reuse and unreadable-memory guard priority are covered.

The pinned independent C oracle adds 1,600 supplementary protocols. They retain
interpreter/JIT and anchored dispatch evidence, complete/Soft/Hard outcomes,
original endpoints and captures, nullable/repeated assertions, Unicode and
nonzero starts. The native bridge reproduces every defined protocol without
changing the frozen corpus. Using the [native build instructions](../tests/Pcre/Native/partial-contract.md):

```sh
./partial-oracle < tests/Pcre/Native/assertion-partial.queries > actual.txt
diff -u tests/Pcre/Native/assertion-partial.txt actual.txt
```

The [package consumer](../samples/PackageSmoke/PcreAssertionPartialSmoke.cs)
adds a required 256-protocol record with four view, eight cancellation and four
reuse controls. All 44 distinct PCRE records remain required, including the
earlier 256 anchor/boundary, 256 atomic/cluster, 256 atom/repeat, 192 finite-regex,
136 literal and 347 word protocols. PR validation remains .NET 8 on Linux x64;
main/release retain their broader matrix. [CI policy](CI-PR-NET8-LINUX.md)

Next: qualify the remaining non-atomic/nested-behind/assertion-reset shapes,
then references, calls, conditions and cuts before iteration and substitution.
