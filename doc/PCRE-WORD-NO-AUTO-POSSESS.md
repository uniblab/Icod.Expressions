# Native 16-bit NO_AUTO_POSSESS

Word regex compilation accepts the initial `(*NO_AUTO_POSSESS)` directive.
It composes with UTF/UTF16, UCP, newline, BSR, restricted casing, empty-match
policies and NO_JIT. Repeated selections are idempotent. The compiled pattern
owns the resolved policy; caller options remain unchanged.

Disabling automatic possession retains greedy repeat retries. It does not
disable explicit possessive quantifiers or atomic groups. Local option resets
preserve the global selection. Assertion `\K` still needs explicit opt-in.

## Native behavior and default commits

Automatic possession can affect capture results when an acceptance policy
rejects a completed path. The native counter-oracle cases use NOTEMPTY and an
opted-in assertion reset. A retained retry can return an end before the reported
start; those signed ranges must remain in the original input's coordinates.

| Expression and input | Default automatic behavior | With NO_AUTO_POSSESS |
|---|---|---|
| `(?=(A\K))A?` on A | No match under NOTEMPTY | Capture vector `1:-1,0:1` |
| `(?=(A\K))A*` on A | No match under NOTEMPTY | Capture vector `1:-1,0:1` |
| `(?=(A\K))(A?)` on A | No match under NOTEMPTY | Capture vector `1:-1,0:1,0:0` |
| `(?=(😀\K))😀?` on 😀 in UTF-16 | No match under NOTEMPTY | Capture vector `2:-2,0:2` |
| The same supplementary expression in raw16 | No match under NOTEMPTY | Capture vector `2:-1,0:2` |

The last raw-mode question quantifies one original surrogate unit. UTF mode
quantifies the supplementary scalar. The tests pin both outcomes independently.
The native cases also require the source-selected NO_AUTO_POSSESS option bit;
NO_JIT composition separately requires zero native JIT size.

The word default now commits greedy variable scalar repeats at the source end,
including paths through ordinary trailing capture/noncapturing groups. A
reference-identity analysis marks eligible source repeats before bounded
lowering. The proof excludes patterns with subroutine targets and stops at
calls, assertions, group repetition, script validation, atomic control and
other suffixes. Source branches retain their own alternative ownership.

A typed automatic-repeat node uses the existing scalar-repeat execution path
and suppresses its retry edge. The source directive disables that lowering.
Existing finite alternatives then retain their retries, while terminal runtime
repeats retain a retry frame and the appropriate JIT/interpreter grapheme rewind.
Explicit possessive/atomic syntax keeps its existing guards.

## Admission and resource behavior

Compact default lowering preserves the original finite-choice admission cost,
maximum expanded-node weight and unbounded-repeat count. It cannot admit a
source merely by removing execution alternatives. Controls pin the 64-choice,
64-copy, 64-unbounded-repeat and 4,096-expanded-node boundaries in both modes.
The original source-length and shared 1,024-frame limits remain in force.

For `a?a?` on a, the committed default path has exact work cost 6 in raw mode
and 7 in UTF-16. The existing explicit retry test retains costs 7 and 8 under
NO_AUTO_POSSESS. Both check exact/exhausted budgets and complete work traces.
Further controls qualify observed/unobserved budgets, every cancellation
transition and reuse after interruption for finite, unbounded and grapheme retries.
Managed work/frame counts remain distinct from native resource counters.

Complete owned-source UTF validation and original error positions retain their
priority. Malformed comments, quotes, erased repeats, uncalled definitions and
accepted tails remain checked. Literal entry and directive-like spelling in
quotes, classes and comments remain data; misplaced directives remain rejected.
Raw surrogates, strict validation windows, caller starts and sliced views retain
their existing contracts. Matching reads original units throughout.

## Qualification

`PcreWordNoAutoPossessTests` adds 1,178 focused cases. The corpus exercises
four caller UTF/UCP profiles, prefix order/repetition, NO_JIT composition,
every valid caller start, eight compiled defaults and all 64 call masks. It
compares native status, every capture and successful marks for literal and
class queries, bounded/unbounded repeats, ordinary groups, alternatives,
references/calls, graphemes, script runs, casing and empty-match policies.
Default counter-oracle comparisons stay within the terminal proof; disabled
policy cases also exercise the other qualified continuation contexts.

Additional controls pin source/subject validation, error priority, original
offsets, literal entry, ownership, concurrent reuse and independent byte/word
coordinates, including signed supplementary reset endpoints. The earlier
NO_JIT rejection fixture retains NO_START_OPT as its separate deferred policy.
The four-mode inventory moves only the NO_AUTO_POSSESS source row to supported;
word caller-option exposure remains separate.

The initial three tests failed against merged #382: two missing-prefix
admissions and the default terminal-query capture mismatch. Native results
preceded integration. The broad regression run found only the old two work-cost
expectations; their original retry contract is retained under the explicit
directive and the default path has separate exact-budget checks.

Eight new package cases bring the required word result to **106 protocols:
91 native-result cases and 15 managed diagnostics**, plus two view, six
cancellation and two reuse controls. They include a default counter-oracle,
signed BMP/supplementary retries, runtime/group/property cases, NO_JIT composition
and retained explicit possession. All earlier package records remain required
after isolated candidate-package restore on every native host. The reference
remains PCRE.NET 1.6.0 / PCRE2 10.48; see [provenance](../tests/Pcre/Native/README.md).

## Remaining boundaries

NO_START_OPT is next, then NO_DOTSTAR_ANCHOR. Broader default automatic
possession across following atoms, calls, assertion boundaries and other
control flow needs separate qualification; the terminal proof does not claim
general optimizer parity. Existing byte #102 work remains separate. Selected
return ACCEPT, asserted-only COMMIT, tolerant UTF16, UTF code-unit execution,
native resource directives, callbacks and public delivery retain their gates.
See the [inventory](PCRE-FOUR-MODE-ADMISSION.md) and
[roadmap](PCRE-ROADMAP-STATUS.md).
