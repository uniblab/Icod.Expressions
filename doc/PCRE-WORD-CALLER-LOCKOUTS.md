# Word caller compile lockouts

## Contract

The internal word options expose default-false NeverUtf, NeverUcp and
NeverBackslashC in raw16 and strict UTF16. Both mode lockouts use the effective
caller/source mode resolved by the existing prefix reader. NeverUtf rejects
UTF before whole-source validation. NeverUcp rejects UCP after strict UTF16
source validation. Their InvalidSyntax diagnostics retain the original prefix
body offset, including preceding accepted directives. Cancellation, invalid
work and original pattern-length budgets retain their earlier priority.

The NeverBackslashC binding uses the shared lexical escape reader. It rejects
an actual code-unit escape at its original backslash, while quoted text,
comments, escaped control syntax and raw verb names keep their meanings.
Ordinary, UTS and Perl classes retain their own rejection boundaries. Global
prohibitions survive inline reset; new pattern directive spellings are not
introduced.

With BadEscapeIsLiteral, a caller-disabled code-unit escape can recover to
literal C, including in strict UTF16. With the code-unit escape enabled, the
existing UTF code-unit execution gate remains UnsupportedSyntax. Alternate
verb names still require literal escapes and do not acquire general recovery.
Source ownership, captures, labels, authoritative subject windows and shared
resource accounting retain the existing contracts.

All three flags conflict with literal entry, including NeverBackslashC even
when the literal source contains no escape. Return InvalidSyntax at original
offset 0, matching native LITERAL error 192, before length/UTF errors and after
cancellation/invalid work. Twenty caller conflicts are now qualified. The
broader native literal-option profile remains a separate gate.

Production changes are limited to the word option/compiler bindings and the
two effective-mode guards. The shared parser, byte compiler, matcher,
instructions, frame/history layout, public APIs, dependencies and limits are
unchanged.

## Native and regression evidence

[PcreWordCallerLockoutTests](../tests/Pcre/PcreWordCallerLockoutTests.cs)
contains **2,493 focused cases**. Direct native bits are 0x00001000
(NEVER_UTF), 0x00000800 (NEVER_UCP) and 0x00100000 (NEVER_BACKSLASH_C).
Seven native helper entry points append optional arguments, preserving earlier
positional meanings and the native ABI. Successful native metadata also pins
the requested lockout bits.

- Nine initial controls: seven failures before binding, then nine passed.
- All eight lockout combinations, four caller UTF/UCP modes, source UTF/UTF16
  and UCP selection, prefix order, reset, wrong-width/unknown directives and
  original malformed units compare native outcomes under both dispatch modes.
- Eight compiled defaults, all 64 call masks and every valid original start
  compare status, complete captures, canonical names and successful labels.
  Actual native UTF metadata determines valid supplementary starts.
- Lexical cases cover recovery, local casing, quotes, comments, raw names,
  control escapes, class boundaries, captures, assertions, calls and SKIP.
  Four alternate-escape profiles compose with malformed recovery, UTS operands,
  alternate names and lookaround backslash-K context.
- Earlier flags are exercised individually and together. All new literal
  conflict combinations compose with the seventeen previous conflicts
  individually and in union; earlier exhaustive conflict tests remain intact.
- Forty-three explicit diagnostic rows independently pin native error codes
  and offsets and the managed diagnostic/owning original offset. Source units
  are stored as hex so isolated surrogates survive the fixture representation.
- Managed UTF lockout precedes each of the 65,536 possible original units;
  native representative controls pin unconditional error 174. UCP rejection
  retains strict source-validation priority.
- Exact/exhausted work, cancellation at every charged step, precancel, reuse,
  source/metadata ownership, authoritative slices, concurrent calls, strict
  validation windows, structural gates and independent width coordinates pass.

## Package delivery and next work

Sixteen package cases cover accepted raw/strict modes, recovery, quotes,
comments, raw labels, effective source modes, lockout/validation priority and
all three literal conflicts. The word gate requires **267 protocols: 218
native match/no-match results and 49 diagnostics**, plus two views, six
cancellation and two reuse controls. All 38 distinct result records remain
required.

Next: caller PythonOctal and NoBackslashZero, followed by remaining escape
policies and newline/BSR contexts. Tolerant UTF16, surrogate-escape policy,
UTF code-unit execution, executable callouts, native counters, selected-return
ACCEPT, asserted COMMIT, broader lowering and #102 optimizations retain their
independent gates. Cross-width/public release qualification remains open;
Grep remains the last migration.
