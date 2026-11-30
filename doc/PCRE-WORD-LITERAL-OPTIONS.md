# Word literal-option conflicts

## Contract

The internal word literal compiler rejects eight already exposed caller
options, matching native PCRE2-16 LITERAL error 192 at original offset zero:

| Word option | Native setting |
|---|---|
| Ucp | compile flag 0x00020000 |
| AltExtendedClass | compile flag 0x08000000 |
| AllowLookaroundBackslashK | extra context 0x00000040 |
| AsciiBsD | extra context 0x00000100 |
| AsciiBsS | extra context 0x00000200 |
| AsciiBsW | extra context 0x00000400 |
| AsciiPosix | extra context 0x00000800 |
| AsciiDigit | extra context 0x00001000 |

The managed diagnostic is InvalidSyntax at code-unit offset 0. The check
shares the previous literal-conflict guard. Cancellation and invalid managed
work limits precede it; it precedes literal length and UTF validation. It
applies to empty or malformed text and to text spelling source directives.
There is no compiled pattern on failure. Thirty-one exposed word literal
conflicts are now qualified, including the previous twenty-three.

Allowed casing, UTF16, FirstLine, NoStartOptimize and independent newline/BSR
settings retain their qualified behavior. Literal brackets, operators,
escapes and source directives remain text when no conflicting caller flag is
set. CRLF-tail LF entry, original-unit captures, strict validation, resources
and ownership retain their existing contracts. The eight flags retain their
existing regex semantics through the shared grammar.

Production changes are limited to the word literal conflict guard. No new
options, shared parser, byte compiler, matcher, public API, dependencies,
limits or native ABI changes are introduced. Six older PCRE test files
replace superseded AltExtendedClass-inert expectations; the algebra suite
retains a plain literal-text control. Frozen extraction files are untouched.

## Qualification

[PcreWordLiteralOptionTests](../tests/Pcre/PcreWordLiteralOptionTests.cs)
contains **1,211 focused cases**. Seven native helper entry points append
optional arguments while preserving earlier positional meanings, defaults,
ABI layout and bounds. ASCII settings are passed as their actual native
extra-context bits; UCP, algebra and lookaround reset use their existing
native compile settings.

- Initial controls: eight failures and one accepted control before the guard
  change, then all nine passed.
- All 256 combinations run in raw16 and strict UTF16 under all four
  newline/BSR contexts and eight compiled defaults. Literal rejections pin
  native error 192/offset 0 throughout the start/policy protocol. Each new
  flag and their union compose with each earlier conflict and its union.
- Allowed literals compare every valid original start and all 64 call masks
  under eight defaults. Text/casing, FirstLine, NoStartOptimize, supplementary
  units, source/escape spelling and explicit CRLF-tail LF entry retain native
  status, captures and metadata.
- Individual flags and all 256 combinations retain native regex behavior.
  Both JIT and interpreter controls cover UCP, ordinary/extended classes,
  lookaround reset, ASCII digits/space/word/POSIX/hex classes and successful
  labels. Full capture vectors, names and original-unit offsets agree.
- Seven-helper consistency preserves single, row, every-start and combined
  start/policy protocols. Native UTF diagnostics separately pin truncated
  high surrogate (-24), bad high-surrogate continuation (-25) and isolated
  low surrogate (-26), including original positions. Cleared flags retain
  those errors or raw surrogate literal matching.
- Conflict priority covers empty text, literal directives, malformed UTF,
  caller/hard length limits, invalid work and precancellation. Rejected
  compilation charges no match work and leaves later allowed compilation,
  exact/exhausted work, cancellation at each charged step and reuse intact.
  Owned source, authoritative slices, concurrent calls and independent
  byte/word coordinates retain their contracts.

## Package delivery and next work

Eight literal compile errors are paired with eight accepted regex controls.
The required word gate is **331 protocols: 260 native match/no-match results
and 71 diagnostics**, plus two views, six cancellation and two reuse controls.
All 38 distinct package records remain required. The 55-row inventory records
literal behavior and owning evidence for the eight flags and literal entry.

Next: qualify direct caller CaselessRestricted, its source/reset combinations
and accepted literal behavior, then finish the bounded caller/source audit.
Freeze supported release profiles and public delivery criteria after that
audit. Existing admission limits, selected-return ACCEPT, asserted COMMIT,
compiled-EndAnchored dot-star/ACCEPT differences, surrogate escapes, Turkish
casing, tolerant UTF16, UTF code-unit execution, executable callouts and
native counters retain independent gates. Partial results, iteration,
substitution, strict BRE/ERE and public APIs remain release work; Grep remains
the last migration.
