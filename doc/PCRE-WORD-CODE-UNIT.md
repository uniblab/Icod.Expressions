# Raw 16-bit code-unit escape

## Contract

The bounded raw16 executor admits `\C` as one arbitrary original word unit.
NUL, newline units, high units and isolated surrogates all match; a surrogate
pair is two units and can be captured separately. Every original-unit caller
start remains valid in raw mode, including the low half of a pair. EOF does
not match. UCP, casing, ASCII restrictions and DotAll do not change membership.
Newline conventions still govern anchors and native candidate entry.

The shared parser lowers non-UTF byte and word `\C` to the existing arbitrary
unit atom. Word matching, retries, capture journals, references, assertions and
calls continue to read original memory. No new opcode, VM, API, caller option,
conversion or native production fallback is introduced.

UTF code-unit execution remains UnsupportedSyntax for caller UTF16 and source
UTF/UTF16 modes. The native interpreter can consume half a supplementary
scalar with `\C`, cannot JIT this UTF shape, and treats a supplied split-scalar
start separately. A pinned native witness records this behavior; it is not
implemented as ordinary scalar matching. UTF behind behavior, restart and
validation need their own contract before admission.

Bracket `\C` remains InvalidSyntax at its original escape position. Quoting,
escaped backslashes, comments, explicit literal entry and lowercase control
escapes retain their lexical meaning. Strict whole-source validation precedes
the deferred code-unit diagnostic, including invalid units in comments,
quotes, erased bodies, uncalled definitions and accepted tails.

## Native qualification

`PcreWordCodeUnitTests` adds 444 focused cases. Native16 comparisons cover
every original caller start, eight compiled defaults and all 64 call masks.
They include six newline conventions, caller UCP, source casing and restriction
flags, interpreter/default dispatch, NO_START_OPT, NO_DOTSTAR_ANCHOR and
NO_AUTO_POSSESS. Fixtures exercise finite/unbounded/lazy/possessive repetition,
groups, recursion/calls, conditions, atomic and non-atomic assertions, fixed
and bounded variable behind, references, cuts, marks, ACCEPT and signed reset
captures. Runtime data preserves isolated surrogates without attribute encoding.

An anchored native batch corpus checks all **65,536 raw word values**, with UCP
off and on, using sixteen original 4,096-unit blocks per profile. Each unit
must produce the exact one-unit capture at its supplied start; EOF must fail.
The four initial admission cases failed at the old word-source parser gate
before the production change.

Additional controls qualify original syntax/UTF offsets, error precedence,
source and expansion bounds, supplied start bounds, sliced and observed memory,
owned source/names/marks/captures and concurrent reuse. Exact/exhausted managed
work, complete work traces, cancellation at every charged step and reuse after
interruption retain the arbitrary-unit path. DotAll controls require identical
work traces. An independent coordinate mapper compares compatible original
byte and word inputs; raw surrogate halves retain width-specific expectations.

The source limit stays 4,096 units. Existing group/branch/repeat/expanded-node
and shared 1,024-frame limits remain independent. Managed work units are not
native LIMIT counters. UTF code units, Turkish casing, native resource
directives, selected-return ACCEPT and asserted-only COMMIT retain explicit
gates. The ordinary-dot/ACCEPT cross-host inference gate is unchanged.

## Package, inventory and next increment

Eight raw code-unit cases bring the required word gate to **139 protocols:
122 native match/no-match results and 17 diagnostics**, plus two view, six
cancellation and two reuse controls. They pin isolated surrogates, split pair
captures, UCP/casing, CRLF entry, references, inferred and explicitly disabled
ALLANY anchoring and signed reset retries. The earlier UTF code-unit diagnostic
and every previous package result remain required after fresh isolated restore.

Only the raw16 code-unit representative changes in the four-mode inventory:
raw16 now has 132 supported, 12 deferred and 8 rejected source rows. Raw8,
UTF8, UTF16, the 152 source representatives and 55 caller-option rows retain
their earlier counts. This is bounded admission evidence, not general PCRE
delivery parity. The reference remains PCRE.NET 1.6.0 / PCRE2 10.48; see
[provenance](../tests/Pcre/Native/README.md).

Next, expose caller DotAll and Multiline through the existing word grammar
with native raw/UTF, lexical override, newline/anchor, policy, resource and
package fixtures. Specify literal-entry option behavior before widening the
caller surface. Other flags, newline/BSR contexts and UTF code-unit execution
remain separate increments. See the [roadmap](PCRE-ROADMAP-STATUS.md).
