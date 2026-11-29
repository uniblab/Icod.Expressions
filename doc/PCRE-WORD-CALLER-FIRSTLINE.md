# Word caller FirstLine

## Contract

The internal word options expose FirstLine for both regex and literal entry,
in raw16 and strict UTF16. It limits unanchored candidate starts to the first
newline at or after the requested search offset. The newline position itself
is eligible. A match that starts in that window may consume beyond it, and
`\K` may report a start beyond it. Later explicit search offsets establish
later windows. The option does not limit anchored matching.

FirstLine is a global caller option, with no inline equivalent. Source m and
reset scopes do not change it. Source newline conventions, mode directives and
JIT/start-optimization controls retain their original-unit behavior. UTF
validation runs before candidate filtering, including malformed units after a
newline that would otherwise prevent a match. Raw mode retains isolated units.

Native LITERAL permits FirstLine and Caseless. Literal entry now initializes
its atoms with caller casing and restricted-casing state; the new direct
literal controls exposed that missing initialization. The ten earlier
incompatible caller flags still produce InvalidSyntax at original offset 0
(native LITERAL error 192), including compositions with FirstLine. Cancellation
and invalid work limits retain their priority.

## Candidate windows and SKIP

The matcher inspects intervening original units/scalars incrementally, charging
managed work and observing the authoritative subject view. Window state belongs
to the match call. It constrains the original candidate, rather than the
reported reset start or a match's end.

The native interpreter may start a new window after a forward SKIP. It first
checks the failed candidate's newline and anchoring constraints, then resets
the window at the qualified target. JIT enters a forward target directly, where
first-unit/prefix filters can still enforce the earlier window. A bounded
source proof identifies unfiltered root paths, and NO_START_OPT disables those
filters. The proof retains the byte engine's bounded approach and qualifies
width-16 groups, nullable paths, properties, marks, calls and assertion
conditions. An assertion condition stops the native JIT prefix filter.

A forced unfiltered JIT entry is one candidate; a later ordinary retry retains
the original window. Interpreter restarts instead establish a new one. Bare
and named SKIP, unresolved names, repeated MARK, capture rollback, signed reset
ranges and CRLF targets keep their existing semantics. The previous bounded
caret/CRLF studies and other independent candidate studies remain in place.
See pinned [interpreter search](https://github.com/PCRE2Project/pcre2/blob/7978954dbd2efc6f2196869290553cf1871b4ce6/src/pcre2_match.c)
and [JIT implementation](https://github.com/PCRE2Project/pcre2/blob/7978954dbd2efc6f2196869290553cf1871b4ce6/src/pcre2_jit_compile.c).

## Qualification

`PcreWordCallerFirstLineTests` adds **2,120 focused cases**. The six initial
controls produced three expected failures before FirstLine was bound; literal
entry, later starts, spanning matches and interpreted SKIP have distinct
controls. The expanded grid exposed assertion-condition filtering and literal
casing initialization, and now pins those outcomes directly.

Native bit 0x100 passes through appended optional test-helper arguments. The
helpers also forward the already-supported Caseless bit for direct literal
composition. A literal all-start batch reuses the existing native ABI; batch
controls compare every row with the per-start protocol and verify earlier
caller-bit meanings. Native ABI structs and implementation remain unchanged.

Regex and literal grids compare status, all captures, canonical names and
successful marks at every valid original start under eight compiled defaults
and all 64 call masks. Cases cover six newline conventions, raw/UTF and
source-selected UTF16, empty/terminal subjects, CRLF tails, source m/reset,
JIT/interpreter and disabled start studies. Both FirstLine values compose with
each of the ten earlier flags and their union. Existing exhaustive caller grids
remain intact.

Captures, references, lookarounds, conditions, calls/recursion, cuts, ACCEPT,
properties and graphemes retain their existing contracts. SKIP cases distinguish
filtered/unfiltered targets, failed targets, later ordinary retries, interpreter
window reset, capture/mark history, named replay and CRLF restarts. Literal
cases retain metacharacters and source-looking text as literal input, support
native casing, and keep the earlier conflict diagnostics.

Exact/exhausted work, consecutive traces, cancellation at every charged step
and reuse cover regex/literal search, no-match, later starts and SKIP dispatch.
Owned source, saved captures/marks, observed subject changes and concurrent reuse
retain their contracts. Whole-source and whole-window strict validation,
nonzero/sliced starts and independent byte/word reset coordinates keep original
offsets. Structural and expansion limits remain fixed.

Selected-return ACCEPT, asserted-only COMMIT, compiled-EndAnchored ordinary-dot
star/ACCEPT host differences, native counters, Turkish casing and UTF code-unit
execution retain their independent gates. General malformed-input, broader
start-search, cross-width and public release qualification remain open.

## Package and next increment

Eleven package cases bring the required word gate to **193 protocols: 165 native
match/no-match results and 28 diagnostics**, plus two observed views, six
cancellation and two reuse controls. They qualify relative windows, spanning
matches, accepted literal/caseless entry, JIT/interpreter/disabled-search SKIP,
assertion conditions, source-selected UTF16 with reported reset coordinates,
and retained literal conflicts. Consumer native comparisons forward the actual
flags; all 38 package records remain required.

The four-mode inventory retains 152 source representatives and 55 caller rows.
Next, qualify caller NoAutoPossess, NoStartOptimize and NoDotStarAnchor against
their source equivalents, including candidate studies, captures/cuts, policies,
literal entry, resources and package delivery. Newline/BSR contexts and other
lexical flags follow separately. See the [roadmap](PCRE-ROADMAP-STATUS.md).
