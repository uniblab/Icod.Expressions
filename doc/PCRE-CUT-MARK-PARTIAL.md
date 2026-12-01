# Cuts and marks in partial matching

## Admission

The internal Soft/Hard operation admits PRUNE, COMMIT, THEN, bare/named SKIP
and MARK in raw8, UTF8, raw16 and UTF16. Named cuts retain their successful
labels. These controls compose with qualified conditions, assertions,
backreferences, calls, bounded recursion, repetition and match-start resets.

Every source containing a cut or mark requires NoStartOptimize and interpreter
dispatch, selected by source `(*NO_JIT)` or call-time Anchored. Compiled
anchoring alone does not select the interpreter. Whole-tree admission includes
unreachable arms, assertion predicates and unused definitions. Invalid-mode,
EndAnchored and subject-access guard priority stays unchanged. Complete-mode
source admission and existing expansion, lookbehind, frame and work ceilings
remain authoritative. The existing word COMMIT rejection for a first-unit proof
supplied only by a positive assertion remains explicit.
[Previous operation](PCRE-CONDITION-PARTIAL.md)

The subsequent [terminal/script operation](PCRE-TERMINAL-SCRIPT-PARTIAL.md)
qualifies ACCEPT/FAIL and script runs. Quantified extended-class expressions
remain deferred in partial calls. No public API or supported-profile expansion is
introduced. The 25-type internal API snapshot, v1 158-source/55-caller profile
and 19,808 frozen native protocols are unchanged.

## Frontiers, retry ownership and labels

Examples use `(*NO_JIT)(*NO_START_OPT)` and original-unit `start:length` ranges.

| Pattern / subject | Soft | Hard |
|---|---|---|
| `a(*COMMIT)b\|a` / `a` | Partial `0:1`; committing the failed path retains its EOF frontier. | Partial `0:1`. |
| `a(*MARK:K)b\|a` / `a` | Complete `0:1` through the fallback, with no successful label. | Partial `0:1`. |
| `a(*PRUNE:P)b\|a` / `ab` | Complete `0:2` with label `P`. | Same complete result. |
| `(*PRUNE)` / empty | Complete `0:0`. | Same complete result. |

A cut changes retry ownership without erasing a previously remembered Soft
frontier. Hard terminates at the first qualified EOF attempt. A later complete
path wins in Soft mode. Resource errors discard remembered frontiers.

The byte partial graph reuses existing cut and label instructions. Word partial
lowering maps the same source controls to existing executor nodes and retains
the root group whenever THEN needs its source alternative owner. Nested groups
retain their source arm boundaries, and call targets retain integer edges into
the corresponding partial bodies. There is no second executor or call-graph
expansion. Complete graphs keep their existing lowering. A reduced complete-mode control
also fixes byte JIT-dispatch label rollback: successful guards retain ordinary
label journal entries until their enclosing candidate succeeds or fails.
Committed callee labels retain their separate ACCEPT semantics.

Named SKIP uses existing path-mark history and interpreter replay, including
suppression of earlier named visits and call-time anchoring. Assertion guards,
calls, atomic scopes and condition arms retain their existing cut boundaries.
Failed paths restore captures, match-start resets and successful labels.

Completed results expose the existing successful MarkName in original byte or
word form. NUL-prefix label identity retains the complete-mode contract. Partial
results expose only their range; native auxiliary MARK values on failed or
partial calls remain independent oracle evidence and do not add an API field.

## Ownership and resource qualification

Exact work budgets, cancellation at every observed step, the shared frame
ceiling and unproductive recursion keep controlled failures. Compiled patterns
remain reusable after cancellation, resource errors and named-SKIP replay.
Poisoned source/subject views, Unicode label ownership, capture metadata and
concurrent complete/partial calls retain call-local state.

Differential tests compare pinned PCRE2 10.48 through PCRE.NET 1.6.0 across
both widths, both partial modes, complete controls, source and call-time
interpreter dispatch, all 64 caller masks under eight compiled defaults,
nonzero original-unit starts, casing and newline contexts. Successful label
comparison supplements capture and range comparison. A separate 2,504-row
[query stream](../tests/Pcre/Native/cut-mark-partial.queries) and
[result stream](../tests/Pcre/Native/cut-mark-partial.txt) preserve independent
C oracle results, JIT controls, strict UTF16 windows and resource errors.

The isolated candidate package requires 320 cut/mark protocols, four input
views, eight cancellation checks and four reuse checks. Successful labels are
included in these protocols. All 48 distinct PCRE package records are required.
PR validation compiles and tests only .NET 8 on Linux x64; main/release retain
their broader matrix. [Package probe](../samples/PackageSmoke/README.md)
