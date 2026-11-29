# Word caller alternate escapes

## Contract

The internal word options expose default-false AltBsux and ExtraAltBsux in
raw16 and strict UTF16. ExtraAltBsux implies the standard alternate grammar.
These global choices survive inline reset and source UTF/UCP resolution.
They initialize the existing shared parser without rewriting original source.

Standard alternate escapes recognize exactly four hexadecimal digits after
backslash-u and two after backslash-x. Uppercase backslash-U remains literal U.
Incomplete or nonhex tokens leave their following units to ordinary parsing.
ExtraAltBsux additionally recognizes complete braced backslash-u values.
Malformed braced forms retain the existing literal-brace ownership: a following
repeat belongs to the brace, rather than the preceding u. Classes, quoted text,
extended trivia, captures and source scopes keep their qualified behavior.

The shared parser now uses its existing maximumCharacterValue for both alternate
escape range checks. Raw8 remains limited to FF, raw16 permits units through
FFFF, and strict UTF retains the 10FFFF ceiling and surrogate rejection.
Raw16 may match isolated surrogate escapes; strict UTF16 requires scalar values
and does not combine adjacent escaped surrogate halves. Supplementary braced
values consume a scalar and report original UTF16 code-unit coordinates.

Literal entry rejects either flag at InvalidSyntax/original offset 0 (native
LITERAL error 192), before length or UTF validation. Cancellation and invalid
managed work retain priority. Fourteen caller conflicts are now qualified;
NoStartOptimize, FirstLine and Caseless remain accepted. Other literal
option distinctions remain independent work.

## Qualification

`PcreWordCallerEscapeTests` adds **2,339 cases**. Nine initial controls produced
six failures before binding; two remained after binding and exposed the raw16
range checks. All nine passed after using the existing width limit.

Direct native compile bit 0x2 and extra context bit 0x20 exercise standard,
extra-only and combined profiles. The extra bit composes with the existing
allow-assertion-reset context bit. Appended optional helper arguments retain
earlier positional meanings. Native ABI structs and implementation are
unchanged; existing CompileInput.ExtraOptions carries the new context bit.

Grids compare native status, complete capture vectors, canonical names and
successful marks at every valid original start under eight compiled defaults
and all 64 call masks. Token, class, brace and source-mode grids cover raw/UTF,
JIT/interpreter, disabled start studies, inline reset and UCP. Construct grids
include captures/references, assertions/behind, calls/recursion, cuts/labels,
ACCEPT, FirstLine/SKIP, graphemes and script runs. Both escape flags compose
with each earlier caller flag, their union and all eight optimizer combinations.

Native error 173 qualifies strict surrogate rejection and error 177 qualifies
escaped values outside the effective width. Native cursor offsets and managed
escape-opening diagnostics are pinned separately in original source units,
including supplementary prefixes and comments. Strict validation also covers
ignored/erased source, malformed subject units after FirstLine, sliced windows
and nonzero starts. All 16,383 nonempty combinations of fourteen literal
conflicts retain native error 192 and managed diagnostic priority.

Exact/exhausted work, cancellation at every charged step, reuse, authoritative
subject changes, owned source/metadata and concurrent matching retain their
contracts. Independent byte/word capture mapping preserves reset coordinates.
Byte raw-range rejection remains qualified alongside newly accepted raw16
values; the full existing byte reference corpus remains required.

Only the two word compiler files and the shared alternate-escape range checks
change in production. Matcher, lowering shapes, instruction/frame/history
layouts, public APIs, dependencies and structural/resource limits are unchanged.
Selected-return ACCEPT, asserted-only COMMIT, compiled-EndAnchored ordinary-dot
star/ACCEPT host differences, UTF code units, native counters and Turkish casing
keep their independent gates. General cross-width and release qualification
remain open.

## Package and next increment

Fourteen new package cases bring the word gate to **219 protocols: 185 native
match/no-match results and 34 diagnostics**, plus two observed views, six
cancellation and two reuse controls. Native consumer comparisons forward both
actual flags. All 38 package records remain required on six hosts; the
four-mode inventory retains 152 source representatives and 55 caller rows.

Next, qualify caller AltVerbNames through escaped MARK/SKIP labels, original
word names, native name identity, source/reset interactions, literal entry,
resources and package delivery. Other lexical flags and newline/BSR contexts
follow separately. See the [roadmap](PCRE-ROADMAP-STATUS.md). Grep remains last.
