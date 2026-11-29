# Word caller DotAll and Multiline

## Contract

The internal word options expose DotAll and Multiline for raw16 and strict
UTF16 regex compilation. They initialize the existing shared grammar directly.
DotAll changes ordinary-dot membership; Multiline changes line-anchor behavior.
Source newline directives, scoped settings, global lexical settings and `(?^)`
resets retain their existing native semantics. These flags do not convert input,
change code-unit offsets or broaden raw/UTF admission limits.

The matcher, capture journal and start studies continue to use the lowered
nodes and original subject memory. Source-selected UTF16/UCP settings preserve
the caller options while selecting the effective validation mode. No new engine,
opcode, native production dependency or public PCRE surface is introduced.

Explicit literal compilation rejects either flag, including their combination,
with InvalidSyntax at original offset 0. Native16 reports compile error 192 at
0 for these LITERAL combinations. The conflict precedes malformed UTF source
and caller length checks; pre-cancellation and invalid managed work limits keep
their existing priority. Other preexisting literal-option decisions are
unchanged, including inert AltExtendedClass; broader literal conflict parity
remains a separate qualification.

## Native qualification

`PcreWordCallerDotAllMultilineTests` adds 662 focused cases. Native compile
flags 0x20 and 0x400 are passed directly through the test-only width-16 ABI.
Source prefix substitution is not used to emulate caller flags. Controls
assert the resulting native option bits and compare the new batch protocol
against the existing per-start policy protocol.

The bounded batch compiles once for every source/default/profile fixture and
materializes all original starts and all 64 match masks. Each native query owns
its match state and captures; no cross-test session or native cache is shared.
The new grid caps subjects at 64 original units, while existing native helpers
retain their 4,096-unit bound. Invalid starts, compile errors and batch argument
bounds have separate controls.

Fixtures compare six newline conventions, raw/UTF and UCP profiles, all four
caller flag combinations, eight compiled defaults and every call mask.
Interpreter/default dispatch, NO_START_OPT, NO_DOTSTAR_ANCHOR and
NO_AUTO_POSSESS remain independent. Cases exercise scoped enable/disable,
global resets, source UTF16, alternatives, assertions/behind, references,
calls, optional/atomic groups, cuts, marks, ACCEPT and signed reset captures.
Raw surrogates use runtime data; strict supplementary captures retain their
original two-unit widths and supplied split-scalar starts remain invalid.

Whole-source validation and original syntax offsets, strict subject windows,
observed views, source ownership, saved names/marks/captures and concurrent
reuse retain their contracts. Exact/exhausted managed work, complete traces,
cancellation at each charged step and reuse are qualified. Caller and inline
forms require identical work traces. Independent byte/word coordinate mapping
compares valid UTF fixtures, including signed captures.

The ordinary-dot/ACCEPT host disagreement retains its uniform diagnostic even
when caller DotAll is disabled by a source scope. Native DotAll/ALLANY anchoring
and explicit disabling policies remain qualified. Selected-return ACCEPT,
asserted-only COMMIT, UTF code units, Turkish casing and native LIMIT counters
retain their independent gates. No source, frame, work or expansion limit rises.

The initial tests produced six expected failures before wiring the caller
fields and literal diagnostic: three caller outcomes and three literal
conflicts; the scoped-disable control already passed.

## Package, inventory and next increment

Eight package cases bring the required word gate to **147 protocols:
128 native match/no-match results and 19 diagnostics**, plus two view, six
cancellation and two reuse controls. They pin caller initialization, scoped
overrides, source-selected UTF16 capture widths, signed reset retries and the
two literal conflict diagnostics. The consumer's native comparison forwards
the actual caller flags. Every earlier package result remains required.

The four-mode source inventory retains all 152 source representatives and
their earlier counts. The 55 caller-option rows now map DotAll and Multiline
to the corresponding word members and record their literal diagnostics.
The remaining caller and literal-option gaps stay explicit.

Next, qualify caller NoAutoCapture and Ungreedy through direct native flags:
capture numbering/metadata, named groups and references, lexical overrides,
repeat priority, policies, resources, literal conflicts and package delivery.
See the [roadmap](PCRE-ROADMAP-STATUS.md).
