# Consuming atoms and ordinary repeats in partial matching

## Admitted operation

The existing internal MatchPartial methods now admit dot, byte/scalar classes,
Unicode property/set atoms, and ordinary greedy/lazy repetition of supported
atoms and groups in raw8, UTF8, raw16 and UTF16. Exact, bounded, optional and
unbounded counts retain the existing compiler admission limits. Nested groups,
ordered alternatives, capture metadata and caller/source policies keep their
existing meanings. Standalone extended-class expressions are admitted;
quantified expressions remain a separate admission decision.

The operation still returns complete, partial, no-match or diagnostic results.
Partial ranges own original visible-unit coordinates and expose no completed
captures. The 25-type internal API snapshot, six-call-policy defaults, diagnostic
values, public GNU API, v1 158-source/55-caller manifest and 19,808 native
protocols are unchanged. [Finite-regex contract](PCRE-REGEX-PARTIAL.md)

## Execution and priority

| Source / subject | Soft | Hard |
|---|---|---|
| `a.` / `a` | Partial `0:1`. | Partial `0:1`. |
| `ab+` / `ab` | Complete `0:2`. | Partial `0:2` before ending the greedy repeat. |
| `ab+?` / `ab` | Complete `0:2`. | Complete `0:2` before trying another lazy iteration. |
| `a{1,2}` / `a` | Complete `0:1`. | Partial `0:1` on the optional second character. |
| `a{2}` / `a` | Partial `0:1`. | Partial `0:1`. |
| `(a?)*` / empty | Complete empty, with the participating empty capture. | Partial `0:0`. |
| `(*CRLF)a.` / `a`-CR | Complete `0:2`. | Partial `0:2`, because CR may become the CRLF newline. |

The byte VM records an EOF frontier after an admitted consuming opcode fails.
Its existing Split/Mark/Progress and capture-journal edges retain repeat and
alternative order. A trailing CR attempted by a non-DotAll dot under CRLF rules
has its own frontier before the next transition. Soft retains the first range
while seeking completion; Hard stops immediately. Completed results and
resource diagnostics discard any remembered frontier.

The word compiler first performs its existing complete-mode admission and
expansion checks. For partial calls on a repeated pattern, a bounded postorder
lowering preserves the original repeat boundaries in the existing word node,
frame and continuation executor. This keeps optional EOF attempts visible before
completion. Complete calls select their original lowered branches. Both paths
read original char units/scalars through the same consumers, capture rollback,
empty-loop progress and work/cancellation machinery. No parser or executor is
added. [Word partial lowering](../src/Pcre/PcreWordPartialLowering.cs)

## ALLANY and native dispatch boundaries

Pinned direct C fixtures qualify an additional JIT boundary: an empty greedy
unbounded ALLANY atom repeat may complete without reporting an empty partial.
The interpreter reports the partial. `(?s:.*)` on empty input therefore completes
in partial JIT Hard mode, while `(*NO_JIT)(?s:.*)` reports `0:0`. Ordinary `a*`
continues to report a Hard partial on empty input.

Compile-time ALLANY facts preserve the qualified dot/property/class forms.
They include the original width and source class kind. UCP complementary
property pairs retain native XCLASS EOF behavior; they do not inherit the
ALLANY shortcut. The byte instruction and word repeat paths select this rule
only for the qualified unbounded greedy iterator and JIT dispatch. No subject
membership scan or classification work is added to a match call.

Two new conservative boundaries remain explicit:

| Family | Current operation admission |
|---|---|
| Raw bounded greedy repeats containing ALLANY | Require source NO_JIT or per-call Anchored, which selects native interpreter dispatch. Compiled anchoring and NoStartOptimize do not satisfy this guard. UTF8/UTF16 retain their qualified execution. |
| Quantified extended-class expressions, including enclosing repeated groups | UnsupportedMatchMode until expression normalization and iterator behavior have their own native contract. Standalone expressions remain admitted. |

The raw boundary follows an observed out-of-view native JIT endpoint under
NO_AUTO_POSSESS. The existing independent C oracle rejects that endpoint with
exit status 3. This raw8 Soft query reproduces the rejected range on the pinned
Linux x64 build (DotAll plus NoAutoPossess = 16416):

```text
bounded-dotall|0|7|0|0|1|2E7B302C327D|61|0|1000000|1024|65536|16416|0
```

It compiles `.{0,2}` against one `a`. Managed execution never exposes a range
outside the visible subject. The gate applies to the conservative raw family;
interpreter controls verify the supported alternative. [Oracle reproduction](../tests/Pcre/Native/partial-contract.md)

Existing optimized unanchored regex FirstLine deferral remains. Its qualified
NoStartOptimize, source NO_JIT and anchored policies are unchanged. EndAnchored
is invalid for partial calls. Mode and compilation admission precede execution;
policy gates return before reading subject spans. Graphemes, newline sequences,
atomic/possessive forms, assertions, anchors/boundaries, references, calls,
conditions, cuts, marks and match-start reset retain their separate gates.

## Resources, ownership and qualification

The existing source/expansion limits and 1,024 runtime frame ceiling remain.
Exact work budgets succeed; one fewer charged step returns a diagnostic with
no partial payload. Cancellation at every charged step propagates, and the
pattern remains reusable. A Soft frontier followed by a depth error returns the
error; Hard returns its earlier frontier before visiting that failing branch.
All frontier state is call-local; no borrowed span or partial capture vector
survives. Caller-buffer mutation, poisoned padded slices and concurrent
Soft/Hard/complete calls preserve owned ranges, captures and metadata identity.

The [new suite](../tests/Pcre/PcreAtomRepeatPartialTests.cs) adds 22,302 checks,
including 96 representatives across all four modes, Soft/Hard, fourteen search,
casing/UCP/optimization settings and two newline/BSR contexts. Eight policy
representatives cross eight compiled defaults, every call mask and every valid
start. Native comparisons check complete capture vectors and partial ranges;
separate guards cover deferred requests. Complete-match controls use the same
native settings. Additional checks cover strict UTF/start diagnostics, empty
classes, raw surrogates, exact/exhausted budgets, frame errors, cancellation,
sliced/owned input and concurrent reuse. Combined focused qualification is
44,457 checks, retaining all 22,155 earlier literal/finite-regex checks.

A fresh package consumer adds 256 protocols, four view, eight cancellation and
four reuse controls. All 41 PCRE records remain required, including 136 literal
partial, 192 finite-regex partial and 347 word protocols. PR validation remains
.NET 8/Linux x64 on Ubuntu 24.04; main/release keep their broader matrix. Both
PCRE surfaces remain internal.

Next: bounded atomic groups, possessive repetition and newline/grapheme partial
execution. Qualify irreversible choices, CRLF ambiguity and cluster extension
before anchors/boundaries/reset, assertions, references, calls, conditions and
cuts. Keep native start-study/iterator deferrals and public-delivery decisions
separate. Iteration, substitution and consumer migration follow their existing
paths; Grep remains the last migration.
