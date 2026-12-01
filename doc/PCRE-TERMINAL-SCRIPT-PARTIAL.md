# Terminal controls and script runs in partial matching

## Admission and dispatch

The internal Soft/Hard operation admits ACCEPT, FAIL, named terminals,
quantified ACCEPT, and ordinary/atomic script runs in raw8, UTF8, raw16 and
UTF16. They compose with the qualified assertions, conditions, cuts, marks,
references, bounded calls/recursion, repetition and match-start resets.
[Previous operation](PCRE-CUT-MARK-PARTIAL.md)

Every source containing a terminal or script run requires NoStartOptimize and
interpreter dispatch, selected by source `(*NO_JIT)` or call-time Anchored.
Compiled anchoring alone does not select the interpreter. Whole-tree admission
includes unused definitions, zero-count bodies and unreachable arms. Existing
invalid-mode, EndAnchored and subject-access guard priority stays unchanged.
Complete-mode source admission and all expansion, lookbehind, work and shared
frame ceilings remain authoritative.

ACCEPT combined anywhere with a selected-capture subroutine return remains
deferred for byte partial calls. Word compilation retains its existing whole-
source UnsupportedSyntax rejection. The pinned interpreter can return INTERNAL
(-44) when an accepted callee has selected returns, while JIT behavior differs.
This operation does not invent a managed success contract for that native error.
Ordinary calls with ACCEPT and selected returns without ACCEPT remain admitted.
[Existing ACCEPT contract](PCRE-WORD-ACCEPT.md)

Quantified extended-class expressions remain independently deferred, including
under script runs or unreachable arms. No public API or supported-profile
expansion is introduced. The 25-type internal API snapshot, v1 158-source/55-
caller profile and 19,808 frozen native protocols are unchanged.

## Terminal scope and EOF metadata

ACCEPT exits its existing match, assertion or call scope. FAIL retries through
the existing failure path. Captures, match-start resets and successful labels
retain their journal and scope rules. Soft remembers a qualified EOF frontier
but permits a later complete result; Hard stops at the first qualified attempt.
Resource errors discard remembered frontiers. Partial results expose only their
range; auxiliary native failure/partial MARK values do not add a result field.

Native minimum-length metadata stops at a direct ACCEPT in a branch. FAIL is
zero width but retains the following suffix in that study. A nested ACCEPT
does not remove its caller's suffix from the study. The admission analysis
still visits every source node after either terminal.

Examples use `(*NO_JIT)(*NO_START_OPT)` and original-unit `start:length` ranges.

| Pattern / subject | Soft | Hard |
|---|---|---|
| `a(*ACCEPT)b` / `a` | Complete `0:1` | Complete `0:1` |
| `ab\|(*ACCEPT)X` / empty | Complete `0:0` | Partial `0:0` |
| `ab\|(?:(*ACCEPT))X` / empty | Complete `0:0` | Complete `0:0` |
| `a*(*FAIL)` / empty | Partial `0:0` | Partial `0:0` |
| `ab\|a?(*FAIL)X` / empty | NoMatch | NoMatch |

## Script spans and ownership

Script runs validate the original consumed span using the existing pinned
Unicode classification. Ordinary runs retain body retries; atomic runs commit
their existing body choice. Script starts remain independent of `\K`'s reported
match start. An ACCEPT that exits a script scope keeps complete-mode semantics.
Word partial lowering maps script bodies and terminals to existing executor
nodes. Byte lowering reuses its existing instructions. There is no second
executor, call-graph expansion or raised source/execution limit.

Tests exercise mixed scripts, combining characters, supplementary scalars,
graphemes, digit sets, original-unit starts, capture/label rollback, owned source
and subject views, concurrent calls, exact work budgets, cancellation and reuse.
The shared frame ceiling also applies inside recursive script runs.

## Reproducing the qualification

Managed differential tests compare the pinned PCRE2 10.48 reference through
PCRE.NET 1.6.0 in all four profiles and both partial modes. They cover source
and call-time interpreter dispatch, all 64 caller masks under eight compiled
defaults, casing/newline contexts, successful labels and complete controls.

The independent 2,600-row [query stream](../tests/Pcre/Native/terminal-script-partial.queries)
and [result stream](../tests/Pcre/Native/terminal-script-partial.txt) use the
unchanged [C oracle and pins](../tests/Pcre/Native/partial-contract.md).
They include complete/partial/invalid-mode dispatch, nonzero starts, policies
and controlled native resource errors. These supplement the frozen corpus.

The isolated candidate package requires 320 terminal/script protocols, four
input views, eight cancellation checks and four reuse checks. Successful labels
are included. All 49 distinct PCRE package records are required. PR validation
compiles and tests only .NET 8 on Linux x64; main/release retain their broader
matrix. [Package probe](../samples/PackageSmoke/README.md)
