# Word caller escaped-CR policy

## Contract

The internal word options expose default-false EscapedCrIsLf in raw16 and
strict UTF16. It initializes the existing shared escape reader. Only the
backslash-r escape remaps from CR (000D) to LF (000A); actual CR, escaped actual
CR, control-M, octal/hexadecimal/braced forms and quoted text retain their
original values. Caller/source UTF and UCP selection and inline reset retain
their existing semantics.

The decoded value participates in ordinary/UTS/Perl classes, range validation,
captures, assertions, calls and source newline handling. For example,
backslash-r through backslash-n becomes a valid LF singleton range when
remapped, while hexadecimal CR through backslash-r becomes reversed. Error
positions remain owned by their original class or escape/source construct.

Alternate verb names use decoded CR/LF identity with the existing exact,
visible-NUL-prefix and named-SKIP rules. Raw names and quoted name tokens retain
their original units. Remapping composes with alternate escapes, numeric
policies, malformed recovery, lookaround backslash-K and earlier caller flags;
it does not replace the selected newline or BSR convention.

Literal entry rejects the flag with InvalidSyntax at original offset 0,
matching native LITERAL error 192. Twenty-three caller conflicts are
qualified. Cancellation/invalid work precede the conflict, which precedes
literal length and UTF errors. Validation, caller lockouts, structural limits
and runtime resources keep their earlier priorities.

Production changes are limited to word options, grammar bindings and literal
conflict detection. Shared parser, byte compiler, matcher, instructions,
frame/history layout, public APIs, dependencies and limits are unchanged.

## Native and regression evidence

[PcreWordCallerEscapedCrTests](../tests/Pcre/PcreWordCallerEscapedCrTests.cs)
contains **1,681 focused cases**. Native EXTRA_ESCAPED_CR_IS_LF uses extra-context
bit 0x00000010. Seven native helpers append an optional argument, preserving
earlier positional meanings and the native ABI.

- Nine initial controls: six failures before binding, then nine passed.
- Both caller values, raw/UTF and UCP modes, source/reset choices and both
  dispatch modes compare native status, every capture, canonical names and
  successful labels. Eight compiled defaults, all 64 call masks and every
  valid original start retain their contracts.
- Every one of the 65,536 raw units is compared with native under both caller
  values, proving exactly CR or LF membership on original subject units.
- LF, CR, NUL, CRLF, ANYCRLF and ANY source conventions qualify captures,
  anchors, assertions, conditions, calls, references, SKIP and ACCEPT.
- Ordinary/UTS/Perl classes qualify ranges and original error ownership.
  Alternate/raw names, quoted forms, decoded CR/LF identity, visible NUL
  prefixes and named-SKIP history retain native behavior.
- Earlier flags, all alternate-escape and numeric profiles, malformed recovery
  and lookaround reset contexts compose. The new literal conflict is tested
  with previous conflicts individually and in union; earlier exhaustive tests
  remain intact.
- Twenty-two explicit native diagnostic rows separately pin native codes and
  offsets and managed diagnostics/original owning positions. Hex fixtures
  preserve malformed original units through validation-priority checks.
- Remapped and canonical LF patterns have identical deterministic work traces.
  Exact/exhausted limits, cancellation at every charged step, reuse, precancel,
  ownership, authoritative sliced subjects, concurrent calls, strict validation
  windows, admission gates and independent width coordinates pass.

## Package delivery and next work

Sixteen package cases cover remapping and unchanged CR forms, quoting, ranges,
assertions, decoded/raw labels, named SKIP, source newlines, extra contexts and
retained syntax/literal/UTF diagnostics. The required word gate is **299
protocols: 240 native match/no-match results and 59 diagnostics**, plus two
views, six cancellation and two reuse controls. All 38 distinct package result
records remain required.

Next: caller AnyCrLfNewline and BsrAnyCrLf, qualifying native compile contexts,
source overrides, literal entry, candidates/validation and original offsets.
Surrogate-escape policy, tolerant UTF16, UTF code-unit execution, executable
callouts, native counters, selected-return ACCEPT, asserted COMMIT, broader
lowering and #102 optimizations retain separate gates. Cross-width/public
release qualification remains open; Grep remains the last migration.
