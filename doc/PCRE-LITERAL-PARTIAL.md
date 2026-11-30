# Bounded literal partial execution

The [finite-regex extension](PCRE-REGEX-PARTIAL.md) now widens MatchPartial admission
to literal sequences, groups and alternatives. The literal-only contract below
retains its original result and ownership meanings; see the extension for nullable
EOF frontiers and the separate optimized-FirstLine regex deferral.

## Internal operation

Byte Literal compilations and word CompileLiteral compilations now expose
internal MatchPartial methods for Soft and Hard modes. They operate on the
original visible byte/char memory and return separate width-native partial
results. Existing Match overloads retain complete-only behavior.

| Result kind | Defined data |
|---|---|
| Complete | Match with the ordinary owned capture vector/metadata; PartialRange is null. |
| Partial | Owned original-unit PartialRange; Match is null, so no completed captures are exposed. |
| NoMatch | Both Match and PartialRange are null. |
| Error | Diagnostic is present; both result payloads are null. |

IsSuccess means the operation finished without a diagnostic; Kind distinguishes
complete, partial and no-match. Source is explicitly literal, including
punctuation, directives, option/reset text and escapes. UTF8/UTF16 use the
existing strict scalar readers and casing; raw modes retain their original
unit identities. CaselessRestricted, FirstLine, NoStartOptimize and newline/BSR
contexts keep their qualified meanings. Literal compilation still rejects its
incompatible caller flags before matching is possible.

The operation requires literal compilation provenance. Regex compilation,
including regex source that merely looks literal, returns UnsupportedMatchMode.
Byte implicit word/line wrappers, tolerant UTF8 and Turkish casing remain
independently gated. Source options/caller inventory decisions are unchanged.
Soft and Hard are exclusive named modes; unknown values, including zero and a
combined value, return InvalidMatchOptions. The native both-bits contract
remains reference evidence rather than a flags API.

Compiled or per-call EndAnchored is incompatible with partial mode and returns
InvalidMatchOptions at offset zero, corresponding to native BADOPTION -34.
The entry guard order is cancellation, mode validity, supported compilation,
EndAnchored compatibility, then the existing start/UTF/resource execution.
Guard diagnostics do not access subject spans. New diagnostic enum values are
appended; existing numeric values remain fixed. Compile and strict input
validation retain their existing owning offsets and priority.

## Shared execution

The byte VM and word executor retain their existing literal consumption,
comparison, search, validation, capture completion and work/cancellation paths.
A call-local frontier carries only start/length integers. When a required
literal reaches the physical subject end after consuming a nonempty prefix,
the executor returns that frontier. A finite literal has one path; later
candidates have fewer remaining scalars, so Soft and Hard share this result.
Empty source can complete without reading another character; a nonempty
literal against empty input does not manufacture a partial result.

Partial calls bypass byte leading/required-suffix completion shortcuts that
could erase an EOF frontier. Complete calls retain those optimizations and
their existing work traces. No new regex parser, opcode, capture journal,
backtracking frame or resource ceiling is introduced. The word source cap and
byte instruction capacity retain their previous behavior.

### FirstLine and dispatch

Reduced independent PCRE2 C fixtures establish a partial-JIT distinction:
with start optimization enabled, FIRSTLINE does not constrain partial-JIT
candidate search, including a later complete result. For abc against LF-ab,
partial JIT reports 1:2; complete-only JIT fallback/interpreter reports no match.
Against LF-abc, partial JIT completes at 1:3. NO_START_OPT restores the constrained
window. The managed partial path follows the qualified partial-JIT profile;
NoStartOptimize and interpreter entry preserve the constrained behavior.
Complete Match retains its prior FirstLine contract.

The qualification covers these paths, actual LF/CRLF input, literal newline
source, nonzero offsets and caller anchoring. The
[native contract](PCRE-NATIVE-PARTIAL-CONTRACT.md) continues to distinguish
requested complete-only JIT from compiled partial JIT.

## Ownership, resources and qualification

Compilation owns retained literal source/settings. Matching reads only the
visible subject view; padded invalid UTF outside a slice is not input.
Partial ranges contain no borrowed subject memory. Full results retain their
ordinary metadata identity. Call-local frontiers support concurrent Soft,
Hard and complete calls on the same immutable pattern.

Existing deterministic work limits apply to validation, candidates, comparisons
and EOF attempts. Exact budgets succeed; one fewer charged step returns
MatchWorkLimitExceeded without a partial payload. Cancellation at each charged
step propagates OperationCanceledException, and the compiled pattern remains
usable for subsequent partial and complete calls.

[PcreLiteralPartialTests](../tests/Pcre/PcreLiteralPartialTests.cs) compares
raw8/UTF8/raw16/UTF16 results with the pinned native LITERAL flag and actual
caller flags/contexts. It covers casing/restriction, supplementary and NUL
units, literal syntax text, empty inputs, all valid starts in the policy
representatives, eight compiled defaults and all 64 call masks. Dedicated
checks exercise guard/no-read priority, strict diagnostics, resources,
concurrency, sliced/owned input and existing compile capacities. The earlier
19,808 native protocols remain frozen and required.

The internal declaration snapshot now selects 25 types, adding the shared mode
and kind enums plus two width-specific result types and MatchPartial methods.
The original complete signatures/defaults and enum values are retained. The
v1 158-source/55-caller manifest remains the complete-match baseline; the new
operation is a reviewed internal extension.

## Package delivery and next work

A fresh candidate-only package consumer adds 136 partial protocols, four
visible-view controls, eight cancellation controls and four reuse controls.
The literal checkpoint brought the required PCRE package records to 39; the existing 347 word protocols
remain fixed. PR build/test uses only net8.0/Linux x64 on Ubuntu 24.04;
main/release retain their broader matrix. Both PCRE surfaces remain internal.

Finite regex sequences, groups and alternatives are now qualified by the
[extension](PCRE-REGEX-PARTIAL.md). Ordinary atoms and repeats are also covered by the
[new extension](PCRE-ATOM-REPEAT-PARTIAL.md). Next: atomic/possessive and
newline/grapheme partial execution before assertions, calls, conditions,
anchors/reset and cuts. Keep iteration, substitution, public
API publication and independent admission decisions on their existing paths.
