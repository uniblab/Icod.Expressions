# Atomic, possessive and newline/grapheme partial matching

## Operation and admission

The existing internal MatchPartial methods now admit atomic groups, possessive
atom/group repetition, newline sequences (`\R`) and graphemes (`\X`) in raw8,
UTF8, raw16 and UTF16. These forms compose with the previously qualified
sequences, alternatives, captures, classes and ordinary repetition. Existing
source, expansion and runtime limits remain authoritative.

Admission follows the entire owned source tree, including unused alternatives.
Atomic/repeat wrappers preserve nullable, ALLANY and expression facts. The raw
bounded greedy ALLANY and quantified-expression gates therefore also apply
inside atomic and possessive forms. Assertions, anchors/boundaries, references,
calls, conditions, cuts, marks, script runs and match-start reset remain deferred
for partial calls. Complete-only calls retain their previous behavior.

The 25-type internal declaration snapshot and public GNU API are unchanged.
Partial ranges own original byte/code-unit coordinates and contain no completed
capture vector. The v1 158-source/55-caller manifest and 19,808 native contract
protocols remain frozen. [Previous operation](PCRE-ATOM-REPEAT-PARTIAL.md)

## Priority and EOF boundaries

| Pattern / subject | Soft | Hard |
|---|---|---|
| `(?>a\|ab)c\|ab` / `ab` | Complete `0:2` through the outer alternative. | Complete `0:2`; the committed first atomic branch never reaches EOF. |
| `a*+a\|a` / `a` | Complete `0:1` through the outer alternative. | Partial `0:1` while the possessive iterator attempts another unit. |
| `\R` / CR | Complete `0:1`. | Partial `0:1`, because CR may become CRLF. |
| `\R` / CRLF | Complete `0:2`. | Complete `0:2`. |
| `\X` / LF or CRLF | Complete the whole cluster. | Partial at the cluster endpoint. |
| `\X` / `a` followed by a combining mark | Complete the whole cluster. | Partial at the cluster endpoint. |

The grapheme endpoint check follows the pinned native operation even for a
control or CRLF cluster. It does not attempt to predict whether a future scalar
would join the cluster. A failed first atom reports a zero-length frontier only
when the already qualified whole-pattern nullable rule permits it.

Soft retains its first frontier while seeking a complete path or candidate.
Hard stops at its first frontier. Atomic exits remove the same retry frames as
complete matching; Soft does not reopen a committed atomic branch. Existing
capture rollback determines the final completed vector. An error after a Soft
frontier returns the diagnostic and discards that frontier.

## Native dispatch details

The pinned optional greedy ANYNL interpreter loop exits after consuming a final
CR. Thus `\R*` against CR completes in interpreter Hard mode, whereas partial
JIT Hard reports `0:1`. Required copies and lazy growth retain their own EOF
checks. Source NO_JIT and call-time Anchored select this interpreter behavior;
compiled anchoring alone keeps JIT dispatch. The same distinction applies
inside possessive and atomic wrappers, and to optional bounded copies.

The byte compiler annotates only optional direct newline copies. The existing
CRLF lowering and atomic exit remain in place; partial interpreter execution
skips the synthetic LF frontier and leaves that iterator after a final CR.
The word executor applies the same rule to its existing newline consumer.
Complete calls ignore these annotations. No parser or executor is added.

The word partial lowering now preserves nested atomic and repeat wrappers after
complete-mode admission and expansion checks have succeeded. It retains direct
atom repeats and uses existing atomic/group-repeat frames for wrapped groups.
Its synthetic runtime wrappers do not introduce source admission capacity.

UTF interpreter grapheme context begins at the validated subject window. For
an admitted partial tree there is no lookbehind, so the UTF8 boundary is the
call's start offset; the word executor uses its existing validation window.
Partial JIT preserves its full-prefix regional-indicator context. Nonzero starts
inside an RI run therefore have separate native dispatch controls.

Existing FirstLine, raw bounded ALLANY, quantified-expression, EndAnchored and
byte-extension boundaries remain in force. Invalid modes, unsupported trees and
invalid EndAnchored combinations return before subject-span access; strict UTF
and start validation run before execution. [Admission details](PCRE-ATOM-REPEAT-PARTIAL.md)

## Qualification

The [atomic/cluster suite](../tests/Pcre/PcreAtomicClusterPartialTests.cs) adds
5,833 tests, including source/caller flags, newline/BSR contexts, all 64 call
masks under eight compiled defaults, valid starts, original-unit captures,
complete-only controls, exact work limits, cancellation at every charged step,
frame exhaustion, reuse, poisoned slices and concurrent calls. Combined with
the earlier partial suites, focused qualification is 50,290 tests.

The independent C oracle produces 144 additional protocols for atomic commit,
possessive capture rollback, newline iterator dispatch, grapheme endings and
regional starts. These supplement the frozen corpus without changing it.
Using the pinned build from the [native reproduction instructions](../tests/Pcre/Native/partial-contract.md):

```sh
./partial-oracle < tests/Pcre/Native/atomic-cluster-partial.queries > actual.txt
diff -u tests/Pcre/Native/atomic-cluster-partial.txt actual.txt
```

The native bridge independently reproduces every supplementary protocol.
The [package consumer](../samples/PackageSmoke/PcreAtomicClusterPartialSmoke.cs)
adds a required 256-protocol result with four view, eight cancellation and four
reuse controls. All 42 distinct PCRE package records must pass; the older
256 atom/repeat, 192 finite-regex, 136 literal and 347 word protocols remain.
PR validation compiles and tests only net8.0 on Linux x64. Main/release retain
the broader matrix. [CI policy](CI-PR-NET8-LINUX.md)

Next: qualify partial anchors, boundaries and match-start reset, then assertions,
references, calls, conditions and cuts. Iteration/empty-match retry and bounded
substitution follow wider partial coverage.
