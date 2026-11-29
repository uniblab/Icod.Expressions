# Word caller DollarEndOnly and AltCircumflex

## Contract

The internal word options expose DollarEndOnly and AltCircumflex for raw16
and strict UTF16 regex compilation. Both initialize the existing shared parser.
DollarEndOnly makes non-multiline `$` require the actual end of the subject.
Multiline `$` ignores that option and retains its ordinary newline boundaries.
AltCircumflex lets multiline `^` match after a newline that ends the subject.
It has no effect on non-multiline `^`.

Source m scopes enable or disable multiline anchor behavior. `(?^)` resets m
and retains both global caller options, so it can reactivate DollarEndOnly.
Neither option changes explicit `\A`, `\Z` or `\z`. NotBol/NotEol retain their
independent subject-boundary semantics, and all policies keep original-unit
start positions and capture coordinates.

Literal compilation rejects either flag, including compositions with all
eight earlier qualified incompatible flags, with InvalidSyntax at original
offset 0. Native16 reports LITERAL error 192 at 0. The conflict precedes source
length and malformed UTF checks; cancellation and invalid managed work limits
keep their priority. Other literal-option decisions remain separately scoped.

## CRLF candidate search

The new grid exposed an existing candidate-search difference for
`(*ANYCRLF)^\n` on CRLF under multiline mode. Default native JIT finds `1:1`.
With NO_JIT, or match-time EndAnchored dispatch, native search from 0 finds no
match. A direct start at 1 still finds `1:1`; `\r^\n` still finds `0:2` even
in the interpreter. NO_START_OPT restores the interpreter's later LF entry.
CR as a standalone newline convention retains its separate behavior.

This distinction comes from the native interpreter's start-line candidate
scan. It advances over a complete CRLF while searching for the next candidate.
The caret predicate itself still recognizes a preceding CR. See pinned
[start-line analysis](https://github.com/PCRE2Project/pcre2/blob/7978954dbd2efc6f2196869290553cf1871b4ce6/src/pcre2_compile.c)
and [interpreter search](https://github.com/PCRE2Project/pcre2/blob/7978954dbd2efc6f2196869290553cf1871b4ce6/src/pcre2_match.c).

A bounded word source proof now recognizes mandatory leading caret paths,
including capture/noncapture/atomic groups, alternatives and leading MARK.
The interpreter skips the CRLF middle only during later candidate admission.
Direct starts, anchors reached after consumption and ordinary predicates stay
unchanged. JIT normally retains LF entry; a single root MARK before caret
retains native CRLF start-line scanning under JIT as well. NO_START_OPT disables
both studies. Other source shapes retain their independent start-search
qualification.

## Qualification

`PcreWordCallerAnchorOptionTests` adds **2,172 focused cases**. Direct native
bits 0x10 and 0x200000 pass through appended optional helper parameters without
changing earlier positional meanings or the native ABI implementation. Batch
controls assert all ten caller bits and class opt-in, and compare every batch
row with the per-start protocol.

The grid compares complete capture vectors, canonical names and successful
marks at every valid original start, under eight compiled defaults and all
64 call masks. It covers six newline conventions, raw/UTF modes, both source
and caller multiline choices, source reset, terminal/empty subjects, CRLF
tails, explicit newline literals, JIT/interpreter and disabled start studies.
Scopes, captures, references, assertions, calls, conditions, cuts, ACCEPT and
signed reset ranges retain their existing semantics. Each earlier caller flag
and their union compose with all four new option combinations in raw/UTF and
default/interpreter profiles. The earlier exhaustive eight-flag grid remains.

An explicit native witness pins CRLF search, direct start, consumed CR and
disabled-search outcomes independently. The initial seven controls produced
six expected failures before the option binding. The expanded CRLF controls
failed before the bounded candidate-search correction.

Exact/exhausted work, consecutive traces, cancellation at every charged step
and reuse cover matches, no-match searches, signed ranges and CRLF dispatch.
Owned source/captures/marks, authoritative subject views and concurrent reuse
retain their contracts. Whole-source UTF validation includes malformed units
in comments, ignored/erased branches and unreachable text. Sliced subjects,
nonzero starts, empty matches and independent byte/word coordinate maps retain
original offsets. Structural and expansion limits remain fixed.

Selected-return ACCEPT, asserted-only COMMIT, compiled-EndAnchored ordinary-dot
star/ACCEPT host differences, native resource counters, Turkish casing and UTF
code-unit execution keep their separate gates. Public PCRE APIs, broader
malformed-input and cross-width release qualification remain open.

## Package and next increment

Nine package cases bring the required word gate to **182 protocols: 155 native
match/no-match results and 27 diagnostics**, plus two observed views, six
cancellation and two reuse controls. They cover strict end, final-newline
circumflex, interpreter and marked-JIT CRLF search, source reset, terminal CRLF, source-selected
UTF16 with all ten caller flags, and both literal conflicts. Consumer native
comparisons forward the actual flags; all 38 package records stay required.

The four-mode inventory retains 152 source representatives and 55 caller rows,
now binding both options and recording ten literal conflicts. Next, qualify
caller FirstLine, including newline-limited candidate search relative to the
search offset, source/dispatch and SKIP controls, policies, validation, resources
and package delivery. Native FirstLine permits literal entry; qualify that
behavior and compositions with incompatible flags. Caller
optimization flags and newline/BSR contexts follow as separate increments.
See the [roadmap](PCRE-ROADMAP-STATUS.md).
