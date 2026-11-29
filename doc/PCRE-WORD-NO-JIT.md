# Native 16-bit NO_JIT dispatch

Word regex compilation accepts the initial `(*NO_JIT)` directive. It composes
with UTF/UTF16, UCP, newline, BSR, restricted casing and empty-match directives.
Repeated selections are idempotent. The compiled pattern retains an immutable
dispatch choice; caller options remain unchanged.

The word executor implements the pinned native interpreter behavior already
used for call-time anchoring and lexical non-atomic ACCEPT. NO_JIT selects those
paths independently of anchoring. Compiled anchor defaults remain distinct from
call-time dispatch inputs. This is a semantic choice against the native
reference; the managed executor continues reading the original word subject.

## Observable dispatch differences

The native tests require positive JIT size for each ordinary control and zero
JIT size for its NO_JIT counterpart. They compare full capture vectors and
successful marks before checking managed execution. These three witnesses
prevent treating the directive as a prefix-only admission change.

| Witness | Ordinary native JIT | Source NO_JIT |
|---|---|---|
| Conditional assertion ACCEPT after MARK M, with ACCEPT label N | Successful mark N | Restored mark M |
| Opted-in assertion reset in `(?=a\K(*ACCEPT))a`, subject a | Reported range `1:0` | Restored range `0:1` |
| `(\X*)\X\z`, four supplementary regional indicators | Capture vector `0:8,0:4` | Capture vector `4:4,4:0` |

Ranges are original UTF-16 `index:length` pairs. In the grapheme witness,
interpreter greedy retry fails at the first attempt, then ordinary search finds
a later result. Call-time anchoring prevents that later search. NO_JIT itself
does not anchor the expression.

## Integration and retained contracts

The shared prefix resolver recognizes NO_JIT at both widths and preserves the
original body offset. The word compiler passes the resolved selection into the
immutable compiled pattern. One dispatch decision then selects the existing
interpreter branches for assertion/call capture and mark restoration, reverse
validation windows, variable lookbehind, grapheme retries, cuts, named-SKIP
history lookup, ordered replay and original-unit search restarts.

Mode resolution and complete owned-source UTF validation still precede syntax.
Comments, quoted text, erased repeats, uncalled definitions and accepted tails
cannot hide invalid source units. Cancellation, positive work limits and
original source-length bounds retain their existing priority and diagnostics.
Literal entry and directive-like spelling in quotes, classes and comments
remain data. Misplaced directives and width-inappropriate UTF aliases remain
rejected. Raw word mode continues to admit isolated surrogate units.

Strict subject validation uses the retained lookbehind window and rejects a
start inside a surrogate pair. Reverse interpreter reads stop at that window.
No subject conversion or additional matcher instruction is introduced. The
existing 4,096-unit source bound, bounded lowering and shared 1,024-frame limit
remain in force.

## Qualification

`PcreWordNoJitTests` adds 891 focused cases. The main native corpus exercises
four caller UTF/UCP profiles, prefix composition/repetition, every valid caller
start, eight compiled defaults and all 64 call masks. Cases cover captures,
references, recursion and selected returns without ACCEPT, atomic groups,
assertions, conditions, all qualified cuts, named-SKIP replay, graphemes,
script runs, Unicode classes, line modes, casing and empty-match policies.
Separate controls qualify assertion resets with explicit opt-in.

Seventeen former deferred source shapes have native-result cases in all four
caller profiles. Their earlier rejection fixtures retain NO_START_OPT as the
independent deferred policy. The four-mode inventory moves only the NO_JIT row
to supported; caller-option decisions are unchanged.

Additional checks cover whole-source/error priority, original syntax offsets,
subject validation windows, views, owned dispatch/names/results, concurrent
reuse, exact and one-less work limits, cancellation at every observed transition
and reuse after interruption. Shared valid inputs compare byte and word capture
coordinates with the independent mapper. Malformed subjects are constructed at
runtime so attribute metadata cannot replace isolated surrogate units.

The initial three source-directive tests failed with UnsupportedSyntax against
merged #381, then passed after integration. Eight new package cases bring the
required word gate to **98 protocols: 83 native-result cases and 15 managed
diagnostics**, plus two view, six cancellation and two reuse controls. The new
cases include all three dispatch witnesses. Every earlier package record remains
required after an isolated candidate-package restore on all six native hosts.
The reference remains PCRE.NET 1.6.0 / PCRE2 10.48; see
[provenance](../tests/Pcre/Native/README.md).

## Remaining work

The subsequent [NO_AUTO_POSSESS increment](PCRE-WORD-NO-AUTO-POSSESS.md)
adds disabled repeat retry and bounded default terminal commits. NO_START_OPT
and NO_DOTSTAR_ANCHOR qualification follow independently. Turkish casing and other caller/primitive gaps
remain separately scoped. Selected-return ACCEPT still rejects the native
interpreter INTERNAL (-44) shape, including unused definitions. Asserted-only
COMMIT retains its qualification gate. Tolerant UTF16, UTF code-unit execution,
native resource counters, callbacks and public delivery remain scheduled work.
See the [inventory](PCRE-FOUR-MODE-ADMISSION.md) and
[roadmap](PCRE-ROADMAP-STATUS.md).
