# Word caller alternate verb names

## Contract

The internal word options expose default-false AltVerbNames in raw16 and
strict UTF16. With the flag disabled, names retain their existing raw-source
behavior. With it enabled, a word-native reader decodes literal escapes,
backslash-Q/E quoting and extended-mode trivia from owned original source.
Inline reset and source UTF/UCP resolution retain their existing semantics.

The reader preserves raw units, including isolated surrogates in raw16, and
encodes supplementary escaped scalars as two UTF16 units. It reuses the shared
literal escape grammar, including AltBsux/ExtraAltBsux, and rejects nonliteral
name escapes. Unicode codepoint backslash-N escapes retain the native UTF
requirement. Quoting can include closing parentheses and preserve whitespace
or hash characters. Unquoted extended comments use the selected newline rules;
inline-comment syntax does not become a separate name token.

Decoded labels use exact original-unit identity, without case folding or
normalization. The visible identity ends at the first NUL. A nonempty raw
argument that decodes empty retains a NUL sentinel, so it remains named;
an empty raw SKIP argument remains bare. MARK history, named SKIP resolution,
interpreter replay, rollback and label isolation keep the existing executor.

The native word-name ceiling is 65,535 code units; the existing whole-pattern
budget of 4,096 units applies first. Names above the byte reader's 255-unit
boundary are qualified. The byte alternate-name reader remains unchanged.
Literal entry rejects AltVerbNames at InvalidSyntax/original offset 0 (native
LITERAL error 192), before source length/UTF checks. Cancellation and invalid
managed work retain priority. Fifteen literal caller conflicts are qualified.

## Qualification

`PcreWordCallerVerbNameTests` adds **2,273 cases**. Nine initial controls
produced six failures before binding and passed after word decoding. Expanded
fixtures qualify native raw-mode rejection of Unicode codepoint names and
require a newline to terminate an extended comment before a closing delimiter.

Direct native compile bit 0x00400000 covers both caller values, raw/UTF modes,
standard/extra escape policies and JIT/interpreter paths. Appended optional
helper arguments preserve earlier meanings; native ABI implementation and
struct layouts are unchanged. Per-start and all-start policy batches agree.

Grids compare native status, every capture, canonical capture names and
successful labels at every valid original start under eight compiled defaults
and all 64 call masks. Labels cover wide units/scalars, literal escapes,
quoted delimiters, trivia/reset, NUL suffixes and decoded-empty names.
Paired MARK/SKIP fixtures distinguish resolved names from ignored names and
verify case-sensitive, non-normalized identity. Construct grids cover all
supported named verbs, shorthand MARK, captures/references, assertions/behind,
conditions, calls/recursion, cuts, history and FirstLine/SKIP behavior.
Each earlier caller/optimizer flag and their union compose with all escape
policy combinations; caseless matching does not fold label identity.

Native cursor errors and managed opening/end diagnostics are pinned separately
in original source units. Strict validation includes ignored/erased source,
malformed subjects after FirstLine, sliced windows and nonzero starts.
All 32,767 nonempty combinations of fifteen literal conflicts preserve native
error 192 and managed priority. Exact/exhausted work, cancellation at every
charged match step, reuse, authoritative views, owned source/metadata and
concurrent calls retain their contracts. Independent byte/word capture mapping
qualifies original coordinates alongside decoded visible labels.

Production changes add a word reader, dispatch to it and initialize/admit the
caller flag in the word compilers. Matcher, lowering shapes, frames/history,
public APIs, dependencies and structural/resource limits are unchanged.
Selected-return ACCEPT, asserted-only COMMIT, compiled-EndAnchored ordinary-dot
star/ACCEPT host differences, UTF code units, native counters and Turkish casing
retain independent gates. General cross-width and release qualification remain
open.

## Package and next increment

Sixteen package cases bring the word gate to **235 protocols: 198 native
match/no-match results and 37 diagnostics**, plus two observed views, six
cancellation and two reuse controls. Native comparisons forward the actual
caller flag. All 38 package records remain required on six hosts; the inventory
retains 152 source representatives and 55 caller rows.

Next, qualify caller BadEscapeIsLiteral and AllowEmptyClass with direct native
flags/context, literalization versus retained rejections, empty-class lowering,
diagnostics, literal entry, resources and package delivery. Other lexical flags
and newline/BSR contexts follow separately. See the
[roadmap](PCRE-ROADMAP-STATUS.md). Grep remains last.
