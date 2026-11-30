# Word caller numeric-escape policies

## Contract

The internal word options expose default-false PythonOctal and NoBackslashZero
in raw16 and strict UTF16. Both initialize the existing shared numeric reader;
source mode resolution, original units and offsets retain their contracts.
Inline reset leaves these caller policies active.

PythonOctal recognizes three leading octal digits independently of existing
capture numbers. Additional digits return to ordinary parsing. Its octal value
ceiling remains 255 in both word modes: default word backslash-777 can match
unit 01FF, while Python mode rejects that token with native error 202. Shorter
numeric forms retain reference rules. The ordinary word-width bounds remain
available to explicitly braced octal and hexadecimal forms.

NoBackslashZero rejects a bare backslash-zero escape (native error 198), while
multi-digit zero and braced forms remain valid. These rules apply inside
ordinary and extended classes with the original numeric escape's diagnostic
position. Quoted text, control-escape ownership, comments and raw verb names
retain their lexical boundaries.

BadEscapeIsLiteral can recover forbidden numeric escapes to the first escaped
digit and resume ordinary parsing of subsequent source. Native-valid missing
references and bounded reference limits remain errors. Perl class suppression
and literal-only alternate verb names retain their existing restrictions;
neither acquires general recovery through these flags. Capture rollback,
labels, SKIP history and original-coordinate matching use the same executor.

Literal entry rejects either flag at InvalidSyntax/original offset 0, matching
native LITERAL error 192. Twenty-two caller conflicts are qualified.
Cancellation and invalid work precede that rejection, which precedes literal
length and UTF errors. Source validation, caller lockouts, pattern bounds,
structural limits and runtime resources retain their earlier priorities.

Production changes are limited to word options, grammar bindings and literal
conflict detection. The shared parser, byte compiler, matcher, instructions,
frames/history, public APIs, dependencies and limits are unchanged.

## Native and regression evidence

[PcreWordCallerNumericEscapeTests](../tests/Pcre/PcreWordCallerNumericEscapeTests.cs)
contains **2,352 focused cases**. Direct native extra-context bits are
0x00002000 (PYTHON_OCTAL) and 0x00004000 (NO_BS0). Seven native helper entry
points append optional arguments without changing earlier meanings or ABI.

- Nine initial controls: six failures before binding, then nine passed.
- All four policy combinations, both recovery values, raw/UTF and UCP caller
  modes, effective source modes/reset and JIT/interpreter compare native
  outcomes under eight compiled defaults and all 64 call masks at every valid
  original start. Compare every capture, canonical names and successful labels.
- All 512 three-digit octal values run against native in raw/UTF with Python
  enabled/disabled and NoBackslashZero enabled, including the 255/256 boundary.
- Capture counts 12, 123 and 256 pin reference/octal selection, complete vectors
  and named metadata. Trailing digits, overflow, missing-reference bounds,
  successful/braced escapes and later post-recovery errors retain their stages.
- Ordinary, UTS and Perl classes qualify numeric error ownership and recovery
  suppression/restoration. Decoded and raw names, NUL identity and named SKIP
  preserve existing label semantics.
- Earlier flags, all alternate-escape profiles and composed extra contexts
  retain their behavior. All new literal conflict combinations compose with
  previous conflicts individually and in union; earlier exhaustive tests remain.
- Forty-three explicit diagnostic rows separately pin native codes/offsets and
  managed diagnostics/original owning offsets. Hex fixtures preserve malformed
  original units during source-validation and priority checks.
- Exact/exhausted work, cancellation at every charged step, precancel, reuse,
  owned source/metadata, authoritative sliced subjects, concurrent calls,
  validation/admission gates and independent byte/word coordinates pass.

## Package delivery and next work

Sixteen additional package cases cover word octal bounds, Python's byte
ceiling, bare/multi-digit zeros, braced forms, recovery/captures, classes,
decoded/raw names and literal/error boundaries. The word gate requires **283
protocols: 228 native match/no-match results and 55 diagnostics**, plus two
views, six cancellation and two reuse controls. All 38 distinct result records
remain required.

Next: caller EscapedCrIsLf, followed by newline/BSR caller contexts. Surrogate
escape policy, tolerant UTF16, UTF code-unit execution, executable callouts,
native counters, selected-return ACCEPT, asserted COMMIT, wider lowering and
#102 optimizations retain separate gates. Cross-width/public release
qualification remains open, and Grep remains the last migration.
