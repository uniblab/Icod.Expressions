# Wider assertions in partial matching

## Operation and admission

The internal Soft/Hard operation now admits bounded non-atomic positive
lookahead/lookbehind, nested lookbehind, and match-start reset inside assertions
in raw8, UTF8, raw16 and UTF16. Reset inside an assertion still requires the
existing caller AllowLookaroundBackslashK opt-in. Complete-mode source admission,
limits and defaults retain their contracts.

All assertion partial calls still require caller/source NoStartOptimize and
interpreter dispatch, selected by source `(*NO_JIT)` or call-time Anchored.
Compiled anchoring alone does not select the interpreter. Whole-tree analysis
continues to reject references, calls, conditions, cuts, marks and script runs.
Quantified expressions and the earlier partial gates remain explicit. Guards
precede subject-span access. [Ordinary assertion operation](PCRE-ASSERTION-PARTIAL.md)

No public API or selected internal declaration changes. The 25-type snapshot,
v1 158-source/55-caller manifest and 19,808 frozen native protocols are unchanged.

## Assertion choices, reset and EOF

Non-atomic assertion bodies retain their existing choices after a successful
return. A failing suffix or empty-match restriction can re-enter the body;
capture and reset mutations roll back through the existing journal. The word
partial lowering now preserves the source NonAtomic flag instead of converting
every assertion to its ordinary atomic form. The byte VM already retains that
flag and the corresponding assertion frames.

With `(*NO_JIT)(*NO_START_OPT)` and the reset opt-in, ranges use original-unit
`start:length` coordinates:

| Pattern / subject | Soft | Hard |
|---|---|---|
| `(?=a\K)` / `a` | Complete `1:-1`. | Complete `1:-1`. |
| `(?=ab\K)a` / `ab` | Complete `2:-1`. | Complete `2:-1`. |
| `(?=a\Kb)a` / `a` | Partial `0:1`. | Partial `0:1`. |
| `(?!a\Kb)a` / `a` | Complete `0:1`. | Partial `0:1`. |
| `(*NOTEMPTY)(?*(a\K\|ab))a` / `ab` | Complete `0:1`; the second body alternative supplies capture 1. | Same complete result. |

A completed assertion reset can place the reported start after the reported
end. The existing capture types retain that signed length. Assertion captures
can also extend beyond group zero. Partial results retain only the original
candidate's EOF frontier; they expose neither an unfinished capture vector nor
a reset reported start. Negative assertions and enclosing retries restore
failed-path resets. Soft can retain a frontier and later complete through a
different assertion path; Hard stops at its first qualified frontier.

## Nested lookbehind and UTF context

Nested assertions use the same reverse instructions and frames. The existing
native maximum-width validation window remains authoritative at a nonzero
requested start. It is not widened by summing nested widths or reading all
preceding input. Byte strict UTF8 still validates the whole visible subject;
word strict UTF16 validates its qualified requested-start window.

For example, the qualified interpreter pattern `(?<=(?<=z)a)b` on `zab`,
requested at offset 2, completes at `2:1` in raw8/raw16. UTF8/UTF16 return no
match because the nested reverse read falls outside the retained window.
Searching from offset 0 retains the necessary context. Supplementary scalars,
boundaries, ranged branches, forward assertions inside lookbehind and reset
inside nested assertions retain separate native qualification.

The strict-word controls also distinguish malformed input before the retained
window from malformed input inside it. The former remains excluded; the latter
returns InvalidUtf16Subject before matching. Window inspection and reverse work
remain charged and cancellable. Complete graphs and validation rules are unchanged.

## Qualification and delivery

The [new suite](../tests/Pcre/PcreWiderAssertionPartialTests.cs) adds 10,830 tests.
Together with the earlier partial suites, focused qualification is 83,638 tests.
It covers assertion alternatives and repeats, nested signs and widths, reset
rollback, reversed complete endpoints, captures beyond group zero, casing,
newline/UCP settings, eight compiled policy combinations and all 64 call masks.
Exact budgets, cancellation at every charged step, frame exhaustion, nonzero
context, invalid UTF16, owned buffers and concurrent reuse are included.
Retained admission and reset opt-in checks run against unreadable memory.

The independent pinned C oracle adds 1,688 supplementary protocols. They retain
complete/Soft/Hard and JIT/interpreter dispatch evidence, original endpoints,
defined captures, reset and nested-context controls. The native bridge reproduces
them without changing the frozen corpus. Using the [native build instructions](../tests/Pcre/Native/partial-contract.md):

```sh
./partial-oracle < tests/Pcre/Native/wider-assertion-partial.queries > actual.txt
diff -u tests/Pcre/Native/wider-assertion-partial.txt actual.txt
```

The [package consumer](../samples/PackageSmoke/PcreWiderAssertionPartialSmoke.cs)
adds a required 256-protocol record with four view, eight cancellation and four
reuse controls. The common package runner takes an explicit reset opt-in for
these cases; earlier callers retain their default. All 45 distinct PCRE records
remain required, including the earlier partial and 347-protocol word records.
PR validation remains .NET 8 on Linux x64; main/release retain their broader
matrix. [CI policy](CI-PR-NET8-LINUX.md)

Next: qualify partial references, calls, conditions and cuts before iteration
and substitution. Native start-study/JIT boundaries remain separate work.
