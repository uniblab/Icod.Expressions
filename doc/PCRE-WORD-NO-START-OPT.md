# Native 16-bit NO_START_OPT

## Contract

The bounded raw16 and UTF16 sequence compiler admits `(*NO_START_OPT)` in
the uninterrupted global prefix. Prefix order and repetition compose with
UTF/UTF16, UCP, newline/BSR conventions, casing and empty-match policies,
NO_JIT and NO_AUTO_POSSESS. The source remains owned and every diagnostic
and capture retains its original code-unit coordinate. No caller option or
public PCRE API is added by this increment.

The directive disables three qualified source studies: the consuming-first-unit
proof used before COMMIT, the JIT literal-plus scan cache used after PRUNE,
and CRLF LF-start-class/fixed-prefix candidate proofs. It does not select
interpreter dispatch or disable automatic possession. Explicit source anchors,
caller anchoring, literal CR/LF syntax and forward/named-SKIP execution keep
their existing contracts. Asserted-only COMMIT admission is still checked
independently, including when start study is disabled.

## Native witnesses

| Source and subject | Optimized result | With NO_START_OPT |
|---|---|---|
| `(*COMMIT)(a)` on `ba` | Match `1:1,1:1` | No match: COMMIT executes at the initial candidate |
| `a+(*PRUNE)b|(a)` on `aa` | JIT match `1:1,1:1` | No match: retry executes the literal-plus scan again |
| `(*CRLF)([\t-\f])` on CRLF | Match `1:1,1:1` | No match: ordinary bumpalong skips the CRLF tail |
| `(*CRLF)(\n)` on CRLF | Match `1:1,1:1` | Match `1:1,1:1`: explicit newline entry remains enabled |

The COMMIT witness also runs under NO_JIT. Native JIT-size checks distinguish
dispatch from search study, and the native option bit pins prefix recognition.
A signed assertion-reset witness separately verifies that NO_START_OPT leaves
automatic terminal possession in force unless NO_AUTO_POSSESS is also supplied.

## Qualification

`PcreWordNoStartOptTests` adds 1,159 focused cases and compares optimized and disabled searches under four
caller UTF/UCP profiles, seven prefix compositions, every valid original-unit
start, eight compiled defaults and all 64 call masks. The corpus includes
COMMIT, PRUNE, explicit and implicit CRLF entry, fixed prefixes, anchors,
forward/named SKIP, calls, references, conditions, assertion reset, scoped
ACCEPT, scalar classes, casing, graphemes and script runs. Comparisons check
native status, the complete capture vector and successful marks.

Controls preserve complete-source validation before syntax, original offsets,
malformed source in comments/quotes/erased repeats/uncalled definitions and
accepted tails, strict subject validation windows, raw surrogate units and
caller start boundaries. They check directive placement, literal/quoted/class
entry, the 4,096-unit source limit, sliced ownership, concurrent reuse and
independent byte/word coordinates including signed supplementary endpoints.
Deterministic work checks cover exact and exhausted budgets with and without
an observer, full work traces, cancellation at every charged transition and
reuse after interruption. Managed resource units remain separate from native
counters.

Former rejection fixtures retain NO_DOTSTAR_ANCHOR as an independent deferred
policy. Their original NO_START_OPT source compositions now have native-result
fixtures. The four-mode inventory moves only the NO_START_OPT source row to
supported; other source and caller gates retain their separate decisions.

Eight new package cases bring the required word gate to **114 protocols:
99 native-result cases and 15 managed diagnostics**, plus two view, six
cancellation and two reuse controls. Paired COMMIT, PRUNE and CRLF witnesses
prevent a no-op implementation from passing the package gate. Explicit LF and
UTF16/NO_JIT/NO_AUTO_POSSESS composition complete the new cases. Every earlier
package record remains required after isolated candidate-package restore.
The pinned reference is PCRE.NET 1.6.0 / PCRE2 10.48; see
[provenance](../tests/Pcre/Native/README.md).

## Remaining boundaries

NO_DOTSTAR_ANCHOR is next. Broader automatic possession, selected-return ACCEPT,
asserted-only COMMIT, tolerant UTF16, UTF code-unit execution, native resource
directives, callbacks and public delivery remain separate qualifications.
Existing byte #102 work is unchanged. See the
[inventory](PCRE-FOUR-MODE-ADMISSION.md) and [roadmap](PCRE-ROADMAP-STATUS.md).
