# Word caller NoAutoCapture and Ungreedy

## Contract

The internal word options expose NoAutoCapture and Ungreedy for raw16 and
strict UTF16 regex compilation. They initialize the existing shared parser
directly. Anonymous capture suppression changes numbering and references;
named groups remain captures. Ungreedy reverses ordinary quantifier priority,
including the question suffix; explicit possession remains greedy. Source
global/scoped n/U flags override the defaults. The native `(?^)` reset clears
n while retaining U. Original code-unit coordinates and structural limits
remain unchanged.

Literal compilation rejects either flag, alone or together with the qualified
DotAll/Multiline flags, with InvalidSyntax at original offset 0. Native16
reports compile error 192 at 0. This precedes source length and malformed UTF
checks; pre-cancellation and invalid managed work limits keep their priority.
Other literal-option decisions remain separately qualified.

## Bounded native JIT retry behavior

The new corpus exposed existing source-inline differences under compiled
EndAnchored. With a leading lazy literal plus, native JIT retains the iterator's
initial endpoint and resumes ordinary candidate search one character beyond
it. PRUNE can discard the remaining lazy choices; ACCEPT can reach the
compiled end check before those choices grow. Interpreter dispatch and
NO_START_OPT do not use this shortcut. NO_DOTSTAR_ANCHOR and NO_AUTO_POSSESS
do not disable it.

The word start study recognizes only two linear source shapes: a case-sensitive
lazy literal `+` followed by PRUNE and the same literal, or followed by an
optional occurrence of the same literal and ACCEPT. Up to four mandatory
capturing/noncapturing group levels preserve lexical order and capture closes.
Alternatives, assertions, atomic/repeated groups and call targets do not enter
this proof. Compiled anchoring and NO_START_OPT disable the study; NO_JIT and
match-time anchoring retain interpreter behavior. Runtime state belongs to the
individual match and reads original units/scalars, with charged work and
cancellation for candidate restarts.

Reduced witnesses on `aaa` with caller Ungreedy and compiled EndAnchored:

| Source and supplied start | Native JIT | NO_JIT or NO_START_OPT |
|---|---|---|
| `a+(*PRUNE)a`, start 0 | No match | Match at 1, length 2 |
| `a+a?(*ACCEPT)`, start 1 | No match | Match at 2, length 1 |

Explicit lazy quantifiers and source `(?U)` agree with the caller setting.
The source reference is pinned PCRE2 10.48, especially
[`detect_early_fail` and iterator code](https://github.com/PCRE2Project/pcre2/blob/7978954dbd2efc6f2196869290553cf1871b4ce6/src/pcre2_jit_compile.c).
This is a bounded compatibility rule, not a general native optimizer port.

## Qualification

`PcreWordCallerCaptureGreedTests` adds 1,296 cases. Direct native compile bits
0x2000 and 0x40000 pass through the test-only width-16 ABI alongside DotAll
and Multiline; source prefixes do not emulate caller flags. Controls assert
native option bits, name tables and agreement between the batched all-start
protocol and the existing per-start protocol.

Fixtures compare raw/UTF and UCP profiles, six newline conventions, capture
suppression, repeat priority, eight compiled defaults and all 64 call masks
at every valid original start. They cover source resets/scopes, names and
renumbered references, branch reset, assertions/behind, conditions, calls,
atomic/possessive groups, cuts, marks, ACCEPT and signed reset ranges.
Reduced lazy-retry cases include separated runs, nonzero starts, supplementary
scalars and the independent dispatch/optimization controls.

Whole-source UTF validation includes malformed comments, quotes, erased
repeats, definitions and unreachable ACCEPT tails. Native syntax offsets for
suppressed references remain original code-unit positions. Strict subject
windows, split-scalar starts, source ownership, observed subject views,
saved metadata and concurrent reuse retain their contracts. Exact/exhausted
work, full traces, cancellation at every charged step and subsequent reuse
include both reduced retry shapes. Caller and inline forms have equal work
traces. An independent byte/word coordinate map checks valid UTF captures,
including signed ranges.

The initial seven tests produced six expected failures before wiring caller
defaults and literal conflicts; the source override control already passed.
Expanded tests then exposed sixteen native retry mismatches, reduced above,
before the bounded start study was added. Selected-return ACCEPT, asserted-only
COMMIT, compiled-EndAnchored ordinary-dot star/ACCEPT, native resource counters,
Turkish casing and UTF code-unit execution retain their independent gates.

## Package and next increment

Ten package cases bring the required word gate to **157 protocols: 136 native
match/no-match results and 21 diagnostics**, plus two view, six cancellation
and two reuse controls. They qualify capture suppression, renumbered references,
repeat priority, source overrides, supplementary captures, literal conflicts
and both reduced JIT retry outcomes. Native consumer comparison forwards the
actual caller flags. All earlier byte/package records remain required.

The four-mode inventory retains its 152 source representatives and 55 caller
rows, now binding both new word members and recording their literal diagnostics.
Next, qualify caller Extended and ExtendedMore with direct native flags, whole
source validation, lexical overrides, original offsets, literal conflicts,
policies, resources and package delivery. See the [roadmap](PCRE-ROADMAP-STATUS.md).
