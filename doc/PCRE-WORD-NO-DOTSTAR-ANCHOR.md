# Native 16-bit NO_DOTSTAR_ANCHOR

## Contract

The bounded raw16/UTF16 compiler admits `(*NO_DOTSTAR_ANCHOR)` in the owned,
uninterrupted global prefix. Order and repetition compose with the existing
mode, newline/BSR, casing, empty-match, NO_START_OPT, NO_AUTO_POSSESS and NO_JIT
policies. Literal entry and quoted/class/comment spelling remain independent.
No word caller option or public PCRE surface is added.

Default word compilation now reuses the bounded source analysis for leading
DotAll/ALLANY stars. Every root/group alternative must qualify. Mandatory
capturing/noncapturing groups and mandatory repeated groups participate;
explicit start anchors may qualify another alternative. An inferred anchor
restricts matching to the requested candidate without changing dispatch.
NO_DOTSTAR_ANCHOR restores ordinary candidate retries.

The original AST also supplies native reference/cut exclusions: overlapping
backreferences to enclosing captures, native's shared bitmap bit for capture
numbers 32+, global PRUNE/SKIP (including erased and uncalled bodies), and calls.
Explicit atomic-group and nullable-group boundaries decline the proof.
Raw16 adds the complete 0..FFFF range-union proof. Shared ALLANY provenance
covers qualified ordinary scalar sets; bounded range/Any/ASCII expression
partitions and literal-complement identities cover constant class algebra.
Other property-bearing expression provenance is not inferred merely because
its set is semantically universal. Analysis remains bounded and cancellable;
existing source, expansion and runtime admission limits remain in force.

Ordinary non-DotAll stars also qualify JIT line-start candidate filtering.
This shortcut is suppressed by NO_DOTSTAR_ANCHOR, NO_START_OPT, interpreter
dispatch (including match-time anchors), and the ANY newline convention.
The requested candidate is always admitted. Later candidates must follow a
complete native newline, with CRLF tails excluded. Explicit source/caller
anchors keep their own behavior. NO_AUTO_POSSESS remains independent.

## Native witnesses

The following `EndAnchored` setting is a compiled default unless stated
otherwise. Each native result uses original 16-bit units.

| Source and subject | Default result | With NO_DOTSTAR_ANCHOR |
|---|---|---|
| `(?s).*?(*ACCEPT)` on `ba` | No match | Match `2:0` |
| `.*?(*ACCEPT)` on `b` + LF + `a` | Explicitly deferred (native host variance) | Match `3:0` |
| `(*UTF16)(?s)(?<x>.*?)(*ACCEPT:N)` on an emoji | No match | Match `2:0,2:0`, mark N |

The DotAll result remains anchored under NO_START_OPT and NO_JIT. Native
option-bit and JIT-size checks pin this distinction. Ordinary-dot NO_START_OPT
and NO_JIT restore the `3:0` result; a match-time EndAnchored call also selects
the interpreter path. ANY newline has its own counter-oracle. These cases
prevent either prefix admission or a no-op flag from passing qualification.

## Qualification

`PcreWordNoDotStarAnchorTests` adds 2,189 focused cases. Native comparisons
cover four caller UTF/UCP profiles, eight prefix compositions, every valid
original-unit start, eight compiled defaults and all 64 call masks. Fixtures
include greedy/lazy/possessive/count spelling, mandatory/nullable/atomic groups,
alternatives with explicit anchors, references, erased cuts, calls, class
provenance, all newline conventions, scoped ACCEPT, marks and signed resets.

Controls pin complete source validation, malformed comments/quotes/erased and
uncalled bodies, original diagnostics, raw surrogates, strict subject windows,
start boundaries, the source-length limit and retained independent gates.
They qualify observed/unobserved exact/exhausted work, complete traces,
cancellation at each charged transition, reuse after interruption, owned source
and signed captures, sliced views, named results and concurrent matching.
Independent byte/word coordinate comparisons retain supplementary endpoints.
Managed work units are separate from native resource counters.

One cross-host combination is explicitly deferred: compiled EndAnchored with
an inferred ordinary-dot start-line search and lexical ACCEPT, without explicit
anchoring or interpreter dispatch. Windows x64 native JIT differs for CRLF;
Windows ARM64 differs for LF, CR, NUL and ANYCRLF as well. On CRLF plus `a`,
Windows returns `3:0` while Linux/macOS return no match. Managed compilation
uniformly reports UnsupportedSyntax at offset 0. NO_DOTSTAR_ANCHOR, NO_START_OPT
or NO_JIT provide stable native/managed results. Test-only platform witnesses
pin the discrepancy; production has no OS-dependent matching branch.

Former prefix rejection shapes now have native-result fixtures. Their earlier
rejection suites retain LIMIT_MATCH as a separate deferred policy. The
four-mode inventory moves only the source NO_DOTSTAR_ANCHOR representative;
word caller exposure remains separate.

Nine package cases bring the required word gate to **123 protocols: 106 native
match/no-match results and 17 managed diagnostics**, plus two view, six
cancellation and two reuse controls. All earlier package gates remain required
through isolated restore. The pinned reference is PCRE.NET 1.6.0 / PCRE2 10.48;
see [provenance](../tests/Pcre/Native/README.md).

## Remaining boundaries

Ordinary Any/Xuc properties are next, followed by raw16 code-unit execution and
caller coverage. Broader optimizer provenance and automatic possession,
asserted-only COMMIT, selected-return ACCEPT, tolerant UTF16, native resource
directives, callbacks and public delivery retain their own qualification gates.
Byte #102 remains open. See the [inventory](PCRE-FOUR-MODE-ADMISSION.md) and
[roadmap](PCRE-ROADMAP-STATUS.md).
