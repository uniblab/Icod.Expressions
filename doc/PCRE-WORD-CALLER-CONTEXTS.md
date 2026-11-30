# Word caller newline and BSR contexts

## Contract

Internal word options expose default-false AnyCrLfNewline and BsrAnyCrLf in
raw16 and strict UTF16. The first selects LF or ANYCRLF newlines; the second
selects Unicode or ANYCRLF backslash-R. These are independent compile-context
settings. They initialize the existing shared start-settings reader and word
executor without changing parser nodes, matching instructions or limits.

Uninterrupted source newline and BSR directives override their respective
caller defaults in order. LF, CR, NUL, CRLF, ANYCRLF and ANY retain their
existing definitions. Inline reset preserves the global contexts. Dot,
backslash-N, final and multiline anchors, extended comments and FirstLine use
the newline convention. Backslash-R uses BSR independently and retains atomic
CRLF consumption. Captures, names, labels and diagnostics use original units.

Literal entry accepts both context settings and treats source directives as
text. FirstLine uses the selected newline. Explicit CR/LF literals retain the
existing executor's explicit-newline entry proof, so a literal LF may match
the LF half of CRLF. The twenty-three previously qualified literal conflicts
retain their priority over length and UTF errors; cancellation and invalid
managed work limits retain their earlier priority. Other exposed literal
option conflicts remain a separate next increment.

Production edits are limited to word options, grammar binding and literal
construction. The shared parser, byte compiler, matcher, public APIs,
dependencies, native ABI layout and resource ceilings are unchanged.

## Native and regression evidence

[PcreWordCallerContextTests](../tests/Pcre/PcreWordCallerContextTests.cs)
contains **1,231 focused cases**. Seven native helpers append optional caller
context arguments, preserving earlier positional meanings and ABI. Their
compile input uses native LF=2/ANYCRLF=5 and Unicode-BSR=1/ANYCRLF-BSR=2.

- Nine initial controls: five failed before binding, then all nine passed.
  Broader literal controls exposed eight LF-tail failures before retaining
  the existing explicit-newline proof in literal construction.
- All four contexts run with raw/UTF and UCP caller/source modes, source/reset
  choices and JIT/interpreter dispatch. Eight compiled defaults, all 64 call
  masks and every valid original start compare status, full capture vectors,
  canonical names and successful labels. UTF start eligibility comes from
  native effective options.
- All six source newlines and both BSR directives qualify ordered overrides.
  Native cases cover ordinary/newline atoms, final/multiline anchors,
  FirstLine candidates and SKIP restarts, direct and later CRLF-tail entry,
  captures, references, assertions, conditions, calls and cuts.
- Extended comments, alternate name/escape contexts, escaped-CR remapping and
  inline reset retain independent semantics. Literal cases cover casing,
  FirstLine, NoStartOptimize, original CR/LF, supplementary text and literal
  directive/escape spelling.
- All seven native helpers agree on context-bearing protocols. Each of the
  twenty-three existing literal conflicts and their union retains native
  error 192 at offset zero under all four contexts. Six explicit diagnostic
  rows separately pin native codes/offsets and managed owning positions,
  including malformed original UTF units.
- Caller and equivalent source contexts have identical deterministic work
  traces. Exact/exhausted quotas, cancellation at every charged step, reuse,
  source ownership, authoritative subject slices, concurrent calls, strict
  validation windows, retained admission gates and independent byte/word
  coordinate mapping keep their earlier contracts.

## Package delivery and next work

Sixteen new package cases bring the word gate to **315 protocols: 252 native
match/no-match results and 63 diagnostics**, plus two views, six cancellation
and two reuse controls. All 38 distinct package records remain required. The
55-row caller inventory records both word settings and their owning tests.

Next: reconcile the eight remaining exposed literal-option conflicts: Ucp,
AltExtendedClass, AllowLookaroundBackslashK and AsciiBsD/AsciiBsS/AsciiBsW/
AsciiPosix/AsciiDigit. Qualify direct native LITERAL combinations and error
priority before closing that gate. Restricted casing and other lexical
combinations need their own audit. Surrogate escapes, Turkish casing,
tolerant UTF16, UTF code-unit execution, executable callouts, native counters,
selected-return ACCEPT, asserted COMMIT, broader lowering and #102 retain
independent gates. Cross-width/public release qualification remains open;
Grep remains the last migration.
