# Conditions in partial matching

## Admission and execution

The internal Soft/Hard operation admits capture-participation, recursion,
assertion and VERSION conditions in raw8, UTF8, raw16 and UTF16. Numbered,
named and duplicate-name capture tests include empty participating captures.
Recursion tests use the existing active-call stack. Positive/negative ahead
and bounded behind predicates use existing assertion guards, captures and
rollback. DEFINE retains its declaration-only meaning.

Every source containing a condition requires NoStartOptimize and interpreter
dispatch, selected by source `(*NO_JIT)` or call-time Anchored. Compiled
anchoring alone does not select the interpreter. Invalid-mode and EndAnchored
checks retain their priority; admission guards precede subject-span access.
Whole-tree admission checks both arms and assertion predicates, including
statically unreachable arms and unused definitions. Existing complete-mode
source, expansion, lookbehind and resource limits remain authoritative.
[Previous operation](PCRE-REFERENCE-CALL-PARTIAL.md)

Byte partial compilation retains conditional instructions in its separate
partial graph. Word partial lowering retains original arm boundaries and lowers
predicates and call targets into the same owned graph. A failed selected arm
cannot fall through into the opposite arm. Complete graphs retain their current
lowering and fast assertions. No parser, opcode, executor or public API is added.
The 25-type internal API snapshot, v1 158-source/55-caller profile and 19,808
frozen native protocols are unchanged.

The subsequent [cut/mark operation](PCRE-CUT-MARK-PARTIAL.md) qualifies cuts
and marks. ACCEPT/FAIL, script runs and quantified extended-class expressions
remain deferred in partial calls, including occurrences in unreachable arms or
predicates. Existing width-specific extension gates remain explicit.

## EOF and branch selection

Examples use `(*NO_JIT)(*NO_START_OPT)` and original-unit `start:length` ranges.

| Pattern / subject | Soft | Hard |
|---|---|---|
| `(a?)(?(1)b)` / empty | Partial `0:0`; capture 1 participates empty. | Same partial. |
| `(a){0}(?(1)b)` / empty | Complete `0:0`; capture 1 is unset, so the omitted false arm succeeds. | Same complete. |
| `(?(?=ab)ab\|a)` / `a` | Complete `0:1` through the false arm. | Partial `0:1` inside the predicate. |
| `(?(?!ab)a\|ab)` / `a` | Complete `0:1` through the true arm. | Partial `0:1` inside the predicate. |
| `(?(?<=a)b\|c)` / `a` | Partial `1:0` after the left-context test. | Same partial. |
| `(?(VERSION=10.48)ab)` / empty | Partial `0:0`. | Same partial. |

An omitted false arm contributes zero to native minimum-length metadata, even
for a true VERSION condition. Both explicit arms contribute to nullability;
constant branch selection does not discard source admission facts. Assertion
predicates consume no outer length. Their maximum lookbehind contributes to
the original-input UTF validation window without summing nested widths.

Hard stops at the first qualified EOF attempt, including one in a predicate
before an arm is selected. Soft remembers the first frontier while normal
condition execution continues. Successful predicates preserve native capture
participation; failed predicates restore their journal checkpoint. Interpreted
assertion resets restore the outer reported start before selecting an arm.
Partial ranges retain the original candidate and carry no capture vector.

## Ownership and bounded failures

Existing work accounting covers predicate entry, condition selection, arm
execution, recursive frames and retries. Exact work limits, cancellation at
every observed step, the shared frame ceiling and unproductive recursion retain
controlled failures. A resource error discards a remembered Soft frontier.
Subsequent complete and partial calls reuse the compiled pattern. Returned
captures own their source metadata; source/subject views and concurrent calls
retain independent state.

## Qualification

The condition suite compares both widths with pinned PCRE2 10.48 through
PCRE.NET 1.6.0. It covers both partial modes, qualified source and call-time
interpreter dispatch, all 64 caller masks under eight compiled defaults,
original-unit nonzero starts, casing, newline contexts, selected returns,
recursion and complete-mode controls. The independent C oracle has a separate
2,264-row [query stream](../tests/Pcre/Native/condition-partial.queries) and
[result stream](../tests/Pcre/Native/condition-partial.txt), including JIT
controls, errors and strict UTF16 lookbehind windows. These supplement the
frozen corpus.

The isolated candidate package requires a separate 320-protocol condition
record, four source/subject views, eight cancellation checks and four reuse
checks. There are 47 distinct required PCRE package records. PR validation
compiles and tests only .NET 8 on Linux x64; main/release retain their broader
matrix. [Package probe](../samples/PackageSmoke/README.md)
