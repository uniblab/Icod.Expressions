# Word caller DuplicateNames and MatchUnsetBackreference

## Contract

The internal word options expose DuplicateNames and MatchUnsetBackreference
for raw16 and strict UTF16 regex compilation. Both initialize the existing
shared grammar directly. DuplicateNames permits a name to identify multiple
numbered slots. Source J scopes can enable/disable new duplicate declarations;
`(?^)` retains J. MatchUnsetBackreference makes an existing but nonparticipating
reference succeed empty. It does not create missing groups or mark a capture
as participating, and has no source-inline equivalent.

Lookup retains native registration order, including branch-reset aliases in
2,1 order. The first participating slot wins, including an empty capture. A
comparison failure does not fall back to another duplicate slot. Canonical
number metadata stays sorted independently. Conditions and subsequent matches
observe actual capture participation.

The established metadata API exposes unique names in UTF-16 ordinal order.
The pinned native compiler orders name keys by storage bytes, using `memcmp`
over code units. That order depends on width and endianness and differs from
the metadata API on the six qualified little-endian hosts. Native comparison
canonicalizes name keys only, with a
stable sort that preserves every per-name registration order. A separate raw
native table witness distinguishes storage-byte order from ordinal/scalar
order using A, U+00E9, U+0100, U+10400 and U+F900. It pins the existing managed
contract independently. Matching and metadata APIs are unchanged.
See the pinned [native name-table insertion](https://github.com/PCRE2Project/pcre2/blob/7978954dbd2efc6f2196869290553cf1871b4ce6/src/pcre2_compile_cgroup.c).

Literal compilation rejects either flag, including combinations with the six
earlier qualified incompatible caller flags, with InvalidSyntax at original
offset 0. Native16 reports compile error 192 at 0. The conflict precedes source
length and malformed UTF checks; cancellation and invalid managed work limits
retain their priority. Other literal-option decisions remain separately scoped.

## Qualification

`PcreWordCallerDuplicateUnsetTests` adds **2,648 focused cases**. Native bits
0x40 and 0x200 pass directly through the test-only width-16 ABI. Controls assert
the bits and compare the all-start policy batch with the existing per-start
protocol, including earlier flags and class opt-in. Appended optional helper
parameters preserve all earlier positional meanings.

Fixtures compare raw/UTF and UCP profiles, six newline conventions, all four
new flag combinations, eight compiled defaults and all 64 call masks at every
valid original start. They cover declaration/reference spellings, J scopes
and reset, branch-reset aliases, empty and unset captures, forward references,
repeat progress, conditions, assertions/behind, calls/recursion, atomic groups,
cuts, marks, ACCEPT and signed reset ranges. Unicode names and source UTF16
retain original-unit capture coordinates. All 256 combinations of the eight
qualified caller flags run under raw/UTF and default/interpreter dispatch.

Whole-source validation includes malformed units in ignored, erased and
unreachable text, even before duplicate-name resolution. Disabled J, missing
references and unset-matching lookbehind-reference rejection retain original
managed syntax positions. Native rejection and managed diagnostic positions
are qualified separately. Existing name/capture/expansion limits remain fixed;
256 duplicate declarations have a native witness and a 257th stays rejected.

Exact/exhausted work, complete traces, cancellation at every charged step and
subsequent reuse include name lookup, empty references, cuts and signed ranges.
Caller J and inline J controls have equal work traces; unset matching stays a
global caller option in both controls. Owned source, metadata, saved captures,
labels, observed subject views and concurrent reuse retain their contracts.
Strict validation precedes even an otherwise successful empty reference.
Independent byte/word coordinates cover valid UTF captures and signed ranges.

The initial seven tests produced six expected failures before wiring caller
fields and literal conflicts; the source J control already passed. Expanded
Unicode-name tests exposed the native/canonical name-key ordering distinction
above. The shared parser, lowering and matcher require no changes. The new
comparison helper formats detailed mismatch diagnostics only on failure.

Selected-return ACCEPT, asserted-only COMMIT, compiled-EndAnchored ordinary-dot
star/ACCEPT host differences, native resource counters, Turkish casing and UTF
code-unit execution retain their independent gates. Public PCRE delivery,
broader malformed-input and cross-width release qualification remain open.

## Package and next increment

Eight package cases bring the required word gate to **173 protocols: 148 native
match/no-match results and 25 diagnostics**, plus two view, six cancellation
and two reuse controls. They qualify J reset, lookup without comparison
fallback, unset empty references, capture participation, branch-reset aliases,
source-selected UTF16, earlier caller flags and both literal conflicts.
Native consumer comparisons forward the actual flags; all 38 package result
records remain required.

The four-mode inventory retains 152 source representatives and 55 caller rows,
now binding both options and recording eight literal conflicts. Next, qualify
caller DollarEndOnly and AltCircumflex: final-newline anchor behavior,
multiline/source overrides, six newline conventions, policies, validation,
resources, literal conflicts and package delivery. See the
[roadmap](PCRE-ROADMAP-STATUS.md).
