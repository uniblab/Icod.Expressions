# Native 16-bit global casing and empty-match policies

Word regex compilation accepts an initial `(*CASELESS_RESTRICT)`,
`(*NOTEMPTY)` or `(*NOTEMPTY_ATSTART)`. They compose with UTF/UTF16, UCP,
newline and BSR directives in an uninterrupted prefix. Repetition is idempotent.

| Directive | Effective behavior |
|---|---|
| CASELESS_RESTRICT | Initializes the parser's restricted casing state. It does not enable caseless matching, UTF or UCP. Local `(?-r)` and `(?^)` resets retain their native behavior. |
| NOTEMPTY | Rejects an empty reported match and permits the existing qualified retry behavior. |
| NOTEMPTY_ATSTART | Rejects an empty reported match at the caller's original start position. Later search positions may return an empty match. |

Source empty-result policies accumulate with compiled defaults and per-call
policies. They cannot disable a caller flag. Casing restriction stays in lexical
nodes rather than becoming an unconditional runtime override; literals, classes,
references, assertions and calls keep their existing local comparison state.

## Resolution and execution

The shared width-aware resolver consumes these three directives for both byte
and word compilation. The byte directive set and effective behavior are retained.
The word compiler supplies caller empty-result defaults to resolution and copies
the effective flags into a new immutable options value when needed. Every other
policy member is preserved. The caller's options remain unchanged.

The existing typed word executor enforces the resolved flags. No subject
conversion or new matcher instruction is needed. Match-start reset endpoints,
capture rollback, scoped ACCEPT, mark history, atomic groups and non-atomic
assertion retries continue through the existing acceptance paths. Original raw
units remain legal without UTF; supplementary UTF-16 captures use original
two-unit spans. Source-selected UTF validates the entire owned pattern before
syntax, including comments, erased repeats and uncalled definitions.

Cancellation, invalid work limits and original source-length bounds retain their
priority. Prefix consumption preserves all diagnostic indices. Literal entry,
quotes, ordinary classes and comments treat directive-like spelling as data;
directives after ordinary syntax remain rejected.

## Qualification

`PcreWordGlobalPolicyTests` compares native PCRE2-16 outcomes, every capture and
successful mark at every valid caller start. Casing cases cover four caller
UTF/UCP profiles, prefix order and repetition, local resets, ordinary and
extended classes, references, calls, assertions and supplementary folding.
Empty-policy cases cover lazy/greedy repeats, alternatives, reset endpoints,
root/assertion/call ACCEPT, atomic groups, conditions and named-SKIP replay.
Each main fixture runs eight compiled defaults and all 64 per-call masks.
Three formerly rejected source shapes now have explicit native outcomes; their
old rejection tests retain the independently deferred NO_JIT directive.

Controls check caller casing, complete-source validation and diagnostic priority,
source bounds, isolated raw surrogates, immutable flags, owned names/results,
subject views and concurrent reuse. Exact and one-less work limits and
cancellation at every observed transition qualify resource behavior and reuse.
Shared valid source fixtures compare independently mapped byte and word capture
coordinates. Existing byte prefix tests and the four-mode inventory qualify the
shared resolver; the inventory moves only these three source rows to supported.

The initial three source-policy fixtures failed with UnsupportedSyntax against
the merged baseline, then passed after integration. Eight package cases bring
the required word result to **90 protocols: 75 native-result cases and 15 managed
diagnostics**, plus the existing two view, six cancellation and two reuse
controls. PR/main require the complete result on all six native hosts after an
isolated candidate-package restore. The native reference remains PCRE.NET 1.6.0
with PCRE2 10.48; see [provenance](../tests/Pcre/Native/README.md).

## Remaining boundaries

The subsequent [NO_JIT increment](PCRE-WORD-NO-JIT.md) adds source-selected
interpreter dispatch. Optimizer policies follow separately. Turkish casing, missing
caller flags, ordinary Any/Xuc predicates, raw16 code-unit execution, tolerant
UTF16, native resource directives and callbacks remain separately scoped.
Selected-return ACCEPT and asserted-only COMMIT retain explicit admission gates.
Word source/expansion limits, shared frames and public delivery gates remain
unchanged. See the [inventory](PCRE-FOUR-MODE-ADMISSION.md) and
[roadmap](PCRE-ROADMAP-STATUS.md).
