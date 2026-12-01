# References and calls in partial matching

## Operation and admission

The internal Soft/Hard operation now admits numbered/named backreferences,
duplicate-name participation, forward and named subroutine calls, DEFINE
declarations, selected-capture returns and bounded recursive execution in raw8,
UTF8, raw16 and UTF16. These forms compose with the qualified assertion,
repetition, atomic, newline/grapheme, anchor and reset operations.

Every source containing a reference, call or DEFINE declaration requires both
caller/source NoStartOptimize and interpreter dispatch, selected by source
`(*NO_JIT)` or call-time Anchored. Compiled anchoring alone does not select the
interpreter. Whole-tree admission includes declaration bodies, even when they
are not called. Guards precede subject-span access. Existing source limits,
complete-mode admission and invalid-mode/EndAnchored priority are preserved.
[Previous operation](PCRE-WIDER-ASSERTION-PARTIAL.md)

The subsequent [condition operation](PCRE-CONDITION-PARTIAL.md) qualifies runtime
and static conditions. Cuts, marks, ACCEPT/FAIL, script runs and quantified
expressions remain deferred. DEFINE is a declaration and
does not execute its body at the declaration site. Existing byte-only extension
gates remain explicit. Unset-matching backreferences in lookbehind retain their
existing native compile-time rejection.

No public API or selected internal declaration changes. The 25-type snapshot,
v1 158-source/55-caller manifest and 19,808 frozen native protocols are unchanged.

## Reference EOF rules

The examples below use `(*NO_JIT)(*NO_START_OPT)` and original-unit
`start:length` coordinates:

| Pattern / subject | Soft | Hard |
|---|---|---|
| `(ab)\1` / `aba` | Partial `0:3`. | Partial `0:3`. |
| `(ab)\1` / `abx` | No match. | No match. |
| `(a)\1\|a` / `a` | Complete `0:1` through the fallback; capture 1 is unset. | Partial `0:1`. |
| `(a)?\1` / empty | Partial `0:0`. | Partial `0:0`. |
| `(a){0}\1*` / empty | Complete empty; capture 1 is unset. | Same complete result. |
| `(a){0}(?:\1)*` / empty | Complete empty. | Partial `0:0` from the grouped attempt. |
| `(a{0})\1{2}` / empty | Complete empty; capture 1 participates empty. | Same complete result. |

Partial comparisons inspect the available prefix before reporting truncation.
A mismatching unit or scalar fails normally. The byte complete-mode length
shortcut remains available; partial calls compare units in order. Caseless
UTF8 references compare scalars and preserve independent captured/candidate byte
widths. Word comparisons preserve original-unit endpoints.

An unset non-repeated reference can fail at EOF and still supply a frontier.
Native optional direct reference repeats instead skip an unset capture without
that EOF check. Partial graphs retain this distinction, including the separate
progress behavior of direct references and enclosing groups. Empty participating
captures and caller MatchUnsetBackreference retain their meanings. Duplicate
names commit to the first participating slot before comparison; a mismatch does
not select a later duplicate.

## Calls, captures and bounded recursion

Calls retain integer edges into owned source bodies. Partial admission does not
expand the call graph or recursively traverse call edges. References and calls
carry the native potentially-empty frontier metadata independently of a target's
known literal length. Thus `(?(DEFINE)(?<x>ab))(?&x)` can report `0:0` on empty
input in either partial mode. DEFINE contributes zero executed length.

The byte partial graph reuses existing call instructions and saved frames. Word
partial lowering builds a corresponding target table from the same lowered
source bodies, preserving optional EOF attempts inside a callee. Calls enter a
definition's body without closing its enclosing capture. Existing return
checkpoints restore temporary captures and retain only explicitly selected
returns. Caller retries restore returned captures when their path fails.

Hard can stop inside a comparison, callee or recursive frame. Soft retains its
first frontier while seeking a complete path. Partial results expose only that
range, starting at the original candidate; they do not expose unfinished capture
vectors or reset starts. Complete results retain capture participation, selected
returns, reset behavior and captures beyond group zero.

The shared 1,024-frame ceiling and deterministic work limit still bound recursive
execution. Native counters are independent. In the qualified interpreter,
unproductive recursion reports native RECURSELOOP; the product retains its
existing controlled MatchDepthLimitExceeded result. An earlier Soft frontier is
discarded if a later resource error occurs. Hard can return an earlier frontier
before that error. Cancellation and reuse remain call-local on every path.

Strict UTF8 validation and the strict-word requested-start/lookbehind window
retain their existing contracts through calls. Nonzero starts, supplementary
scalars, malformed input inside/outside the word window, caseless width changes
and called lookbehind have separate qualification.

## Qualification and delivery

The [new suite](../tests/Pcre/PcreReferenceCallPartialTests.cs) adds 16,450 tests.
Together with earlier partial suites, qualification covers 100,088 partial tests.
It includes eight compiled policy combinations, all 64 call masks, caller unset
matching and casing controls, complete-only controls, exact budgets, cancellation
at every charged step, shared frame exhaustion, productive/unproductive recursion,
owned source/results and concurrent reuse. Remaining operation guards use
unreadable memory.

The pinned independent C oracle adds 2,232 supplementary protocols for complete,
Soft and Hard calls, interpreter/JIT dispatch, original coordinates, defined
captures and resource errors. The native bridge reproduces their defined data
without changing the frozen corpus. Using the [native build instructions](../tests/Pcre/Native/partial-contract.md):

```sh
./partial-oracle < tests/Pcre/Native/reference-call-partial.queries > actual.txt
diff -u tests/Pcre/Native/reference-call-partial.txt actual.txt
```

The [package consumer](../samples/PackageSmoke/PcreReferenceCallPartialSmoke.cs)
adds a required 320-protocol record with four view, eight cancellation and four
reuse controls. All 46 distinct PCRE records remain required, including earlier
partial and 347-protocol word records. PR validation remains .NET 8 on Linux x64;
main/release retain their broader matrix. [CI policy](CI-PR-NET8-LINUX.md)

Next: partial conditions, then cuts/marks and terminal controls before empty-match
retry, iteration and substitution. Native start-study/JIT boundaries remain
separate qualification work.
