# Word caller optimization controls

## Contract

The internal word options expose default-false NoAutoPossess, NoStartOptimize
and NoDotStarAnchor in raw16 and strict UTF16. They initialize the existing
shared start settings. Source NO_AUTO_POSSESS, NO_START_OPT and NO_DOTSTAR_ANCHOR
accumulate by OR with their callers; repetition, prefix order, source UTF/UCP
resolution and inline reset retain those global choices.

NoAutoPossess disables the qualified terminal-repeat automatic commits.
NoStartOptimize disables the existing COMMIT, PRUNE, CRLF, caret and ordinary-dot
candidate studies and lazy-literal retries, and permits the qualified
unfiltered FirstLine/SKIP entry. NoDotStarAnchor disables inferred DotAll/ALLANY
anchoring and ordinary-dot line-start search. The flags are independent;
explicit anchoring and possessive repeats retain their semantics.

Literal entry accepts NoStartOptimize, FirstLine and Caseless. NoAutoPossess
and NoDotStarAnchor join the ten previously qualified conflicts, reporting
InvalidSyntax at original offset 0 (native LITERAL error 192), before length
or UTF validation. Cancellation and invalid managed work retain their priority.
Other literal option distinctions remain independently scheduled.

The production change adds three word option members, maps them to existing
grammar settings and extends literal admission. Parser, matcher, source proofs,
instruction/frame/history layouts, diagnostics, public APIs, dependencies and
structural/resource limits retain their existing implementations.

## Qualification

`PcreWordCallerOptimizationTests` adds **2,961 cases**. Six initial controls
produced three expected failures before binding the flags, then all six passed.
Direct native compile bits 0x4000, 0x10000 and 0x8000 qualify all eight caller
combinations. Appended optional helper arguments preserve earlier positional
meanings. Per-start, per-policy and all-start batches agree; native ABI structs
and implementation are unchanged.

The grids compare native status, complete capture vectors, canonical names and
successful marks at every valid original start under eight compiled defaults
and all 64 call masks. Independently compiled source-option equivalents retain
the same results. Caller/source combinations include repeated/interleaved
directives, UTF16/UCP mode selection and inline reset.

Terminal optional/bounded/lazy/possessive repeats, signed assertion resets,
COMMIT/PRUNE, DotAll/ALLANY anchoring, CRLF candidates/caret, bare/named/unresolved
SKIP, captures, references, calls/recursion, assertions, graphemes, script runs
and class algebra retain their qualified native behavior. Separate FirstLine
grids exercise forced targets, failed targets, later retry, newline windows,
reported resets and later offsets. Each earlier caller flag and their union
compose with all optimization combinations. Literal grids cover accepted
NoStartOptimize with casing, FirstLine, source-looking text and all policies.

All 4,095 nonempty combinations of twelve literal conflicts are checked against
native error 192 with both FirstLine and NoStartOptimize values. Exact and
exhausted managed work, cancellation at every charged step, reuse, observed
subject changes, owned source/metadata and concurrent matching retain their
contracts. Strict validation includes ignored/erased source, malformed units
after a FirstLine boundary, sliced windows and nonzero starts. Independent
byte/word coordinate mapping retains original signed reset ranges.

Selected-return ACCEPT, asserted-only COMMIT, compiled-EndAnchored ordinary-dot
star/ACCEPT native host differences, UTF code units, native counters and Turkish
casing keep their independent gates. The new controls do not broaden those
admission decisions. General malformed-input, start-search, cross-width and
release qualification remain open.

## Package and next increment

Twelve new package cases bring the required word gate to **205 protocols: 175
native match/no-match results and 30 diagnostics**, plus two observed views,
six cancellation and two reuse controls. Native consumer comparisons forward
the actual three flags. All 38 package records remain required on six hosts;
the four-mode inventory retains 152 source representatives and 55 caller rows.

Next, qualify caller AltBsux and ExtraAltBsux through native escape parsing,
classes, raw/UTF units, diagnostics, literal entry, resources and package
delivery. Other lexical flags and newline/BSR contexts follow separately.
See the [roadmap](PCRE-ROADMAP-STATUS.md). Grep remains last.
