# Word caller malformed-syntax policies

## Contract

The internal word options expose default-false BadEscapeIsLiteral and
AllowEmptyClass in raw16 and strict UTF16. They initialize the shared parser
without converting original source or subjects. Source UTF/UTF16 selection and
strict whole-source validation still precede parsing. Inline reset does not
clear either caller policy.

BadEscapeIsLiteral uses the existing transactional escape recovery. Eligible
failures rewind to the escaped letter, discard temporary reference state and
resume ordinary parsing of the following source. Successful escapes retain
their meaning. Recovery can therefore expose a later quantifier or syntax
error; it does not turn the complete escape-looking text into a literal.
Native-valid reference targets above the managed ceiling remain errors.
Unknown properties can recover outside an ordinary class, but retain their
class errors. Perl extended classes suppress recovery and restore the caller
policy afterward. Alternate control-verb names still require literal escapes:
backslash-q remains native error 103 at offset 9 and managed InvalidSyntax at
the original backslash offset 7 in `(*MARK:\q)a`, even with recovery enabled.

AllowEmptyClass recognizes ordinary empty classes before the word, byte or
UTS class readers. `[]` becomes an empty word scalar set with explicit ordinary
class source metadata. `[^]` uses the existing ALLANY atom, consuming one raw
unit or one strict UTF16 scalar, including newline characters. An empty source
class remains invalid in lookbehind, even under a zero quantifier. Preserve
native extended spacing/negation and the distinct UTS/Perl class boundaries.
Nested UTS empty operands use the existing set-expression evaluator.

Literal entry rejects either flag with InvalidSyntax at original offset 0,
matching native LITERAL error 192. Seventeen caller conflicts are qualified.
Cancellation and invalid work limits retain priority; literal conflicts precede
length and UTF errors. No matcher, instruction, frame, history, public API,
dependency or limit changes are required. Byte escape recovery is unchanged.

## Native and regression evidence

[PcreWordCallerMalformedInputTests](../tests/Pcre/PcreWordCallerMalformedInputTests.cs)
contains 2,014 focused cases and qualifies both caller values and all four
policy combinations against the
pinned native 16-bit reference. Native ALLOW_EMPTY_CLASS uses compile bit
0x00000001; EXTRA_BAD_ESCAPE_IS_LITERAL uses extra context bit 0x00000002.
The latter composes with ExtraAltBsux (32) and lookaround backslash-K (64).
Seven helper entry points append optional arguments without changing earlier
positional meanings or the native ABI.

- Initial nine controls: seven failures before binding and nine passes after
  word recovery/empty-class admission.
- Raw16 and strict UTF16, JIT and interpreter, eight compiled defaults, all 64
  call masks and every valid original start compare status, complete capture
  vectors, canonical capture names and successful labels.
- Recovery covers letters, trailing backslashes, malformed numeric/property
  escapes, reference rollback, source reset, successful escapes and retained
  nonrecoverable errors. All four alternate-escape profiles compose with both
  policies and alternate name parsing under both dispatch modes.
- Empty classes cover repetition, zero counts, captures, assertions, calls,
  conditions, cuts, SKIP, ACCEPT, extended trivia and nested algebra. Every one
  of the 65,536 raw units is compared with native membership for both `[]` and
  `[^]`, including isolated surrogate units. Strict fixtures cover supplementary
  widths and original-unit captures.
- Earlier caller flags are exercised individually and together. New literal
  conflicts compose with earlier flags and all alternate-escape profiles;
  existing exhaustive fifteen-flag conflict coverage remains intact.
- Sixty-six explicit native diagnostic rows separately pin native error codes
  and offsets and the managed diagnostic/original owning offset. Recovery
  retains bounded repeat/reference admission instead of masking its limits.
- Exact/exhausted work, cancellation at every charged step, reuse, precancel,
  authoritative sliced subjects, owned source/metadata, concurrent calls,
  strict validation windows and independent byte/word coordinates are covered.

## Package delivery and next work

Sixteen additional package cases cover recovery, failed-reference rollback,
empty and negated classes, raw surrogates, supplementary widths, source trivia,
UTS operands, composed context flags and four retained diagnostics. The fresh
word gate requires **251 protocols: 210 native match/no-match results and
41 diagnostics**, plus two views, six cancellation and two reuse controls.
All 38 distinct package result records remain required.

Next: caller compile lockouts NeverUtf, NeverUcp and NeverBackslashC, followed
by remaining numeric/escape policies and caller newline/BSR contexts. Broader
malformed-input admission, #102 optimizations, tolerant UTF16, UTF code-unit
execution, selected-return ACCEPT, asserted COMMIT, native resource directives,
public/cross-width release qualification and Grep migration retain independent
gates. Grep remains last.
