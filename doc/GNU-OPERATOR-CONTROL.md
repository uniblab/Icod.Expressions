# GNU-specific operator control

`RegularExpressionOptions.DisableGnuOperators` corresponds to GNU
`RE_NO_GNU_OPS`. When enabled, ten GNU character-class and boundary escapes
match their escaped characters literally. It defaults to false for Basic,
Extended and Emacs providers and all existing compatibility presets.

```csharp
var expression = GnuExtendedRegularExpressionProvider.Default.Compile(@"(\w\b)", new() {
    DisableGnuOperators = true
}).Expression!;
var result = expression.Match("awb"); // whole match and capture "wb" at offset one
```

The four class aliases `\w`, `\W`, `\s`, and `\S` become literal `w`, `W`,
`s`, and `S`. The four word assertions `\<`, `\>`, `\b`, and `\B` become
literal `<`, `>`, `b`, and `B`. The subject-begin and subject-end escapes
become literal backtick and apostrophe. These are ordinary repeatable atoms:
for example, `\b*` repeats literal `b` rather than asserting word boundaries.

Numeric backreferences remain governed by `DisableBackReferences`. Parentheses,
capture numbering/selection, star, intervals, plus/question-mark operators,
vertical-bar alternation, named bracket classes, and ordinary caret/dollar
anchors retain their meanings under their existing controls. Unknown escapes
keep their GNU literal meaning; this option does not select strict POSIX escape
rejection. Escaped backslashes and bracket contents retain their own parsing,
including independent `BackslashEscapeInBrackets` behavior.

The option composes with LF alternation, context-independent anchors, limited
operators, numeric-reference disabling, case comparison, custom separators
and execution boundary flags. Strict BRE/ERE keep rejecting GNU-only escapes
and accepting their standard named bracket classes. Their public options do
not expose this GNU control.

## Implementation and preservation

The parser recognizes the ten disabled GNU escapes before dispatching their
operator cases and creates repeatable literal-scalar nodes. The strict grammar
continues to validate escapes first. The matcher and capture logic need no
changes. Ordinary/prepared prefix analyzers already stop at these escapes,
retaining only a mandatory prefix. A fixture verifies selection after a first
prefix candidate fails the new literal character.

The public API snapshot gains one property. The parser and options record
update two existing reviewed hashes. The 35-source manifest, historical
API, 214 frozen cases, exact 44-case extraction fixture and frozen native runner
stay pinned. A fresh package consumer exercises the option and capture output
through string and prepared-byte public APIs.

## Evidence and bounds

The [full word/boundary matrix](GNU-WORD-BOUNDARIES.md) checks all 256 raw
bytes across every canonical profile, then separately checks UTF-8 source
coordinates and search boundaries. It records the pinned quoted-lowercase
`RE_ICASE` behavior independently of the established managed literal policy.

The [corpus](../tests/Gnu/gnu-operator-control.jsonl) contains 216 manually
specified ASCII C-locale observations: thirty-six scenarios through all three
GNU providers with the option off and on. It covers all ten escapes, literal
backslashes, unknown escapes, bracket membership/quoting, captures, numeric
references and their independent disabling, alternatives, limited operators,
anchors, star/interval repetition, earliest starts and prefix retries.
Eighteen rows retain existing compile errors: trailing escapes, unterminated
brackets and undefined references. `expected: null` denotes a compile error
with its managed diagnostic and original pattern offset; an empty array denotes
successful no-match. Successful results carry half-open whole/capture spans.
Short IDs remain distinct in xUnit/TRX output; the existing result validator
rejects duplicate displayed identities.

The 260 new outcomes include three regressions that fail before implementing
the parser gate, defaults/copies, supplementary-scalar and UTF-8 source offsets,
original capture values, literal assertion repetition, malformed diagnostics,
cancellation, finite work limits, concurrent reuse, strict-provider controls
and twenty invalid fixture mutations. Independent enumeration checks each of
the ten escaped characters over all 127 binary subjects through length six at
every search offset, both with and without `RequireMatchAtStart`.
See the [current test requirements](../tests/README.md#current-test-requirements).

The [native harness](../tools/GnuNewlineConformance/oracle.c) accepts an optional
GNU-operator-disable switch after its numeric-reference switch. Earlier argument
forms retain their meanings. The [runner](../tools/GnuNewlineConformance/Program.cs)
uses `--operators-oracle` for the new corpus. The
[wrapper](../tools/GnuNewlineConformance/run-pinned.sh) reuses a single pinned
included Gnulib build for all six GNU corpora: 144 newline, 192 bracket,
180 anchor, 216 limited-operator, 216 backreference-control and 216 GNU-operator
observations. It verifies the source revision and linked included-regex symbol
and retains the frozen runner unchanged. Local qualification uses glibc; CI
uses included Gnulib at `fb7312fa8d3df29f0ca0678f669b9a5b88a078ec`.

This qualifies an independent control under the documented syntax compositions.
It does not establish full named-profile parity, broader locale/Unicode behavior
or every malformed-expression/repetition-context case. Native newline-mode bounds
in the [anchor guide](GNU-CONTEXT-INDEPENDENT-ANCHORS.md) still apply. Expectations
are independent of the implementation; changed observations fail for review.

Primary sources: pinned [syntax definition](https://github.com/coreutils/gnulib/blob/fb7312fa8d3df29f0ca0678f669b9a5b88a078ec/lib/regex.h)
and [escape tokenizer](https://github.com/coreutils/gnulib/blob/fb7312fa8d3df29f0ca0678f669b9a5b88a078ec/lib/regcomp.c).

## Planning

This closes the sixth of the original seven missing required controls in the
[A02 ledger](https://github.com/uniblab/Icod.CommandFramework/blob/456f543f40a75503af250e0eb4efbdd845e62c56/doc/Icod.Expressions-A02-GNU-Syntax-Bit-Matrix.md),
following LF alternation, bracket quoting, context-independent anchors, limited
operators and numeric-reference disabling. The later
[capture-result policy](GNU-CAPTURE-RESULTS.md) closes the last of the original
seven missing controls.
The [canonical profiles](GNU-PREDEFINED-PROFILES.md) now supply all thirteen names with bounded native qualification. First-success selection remains deferred.
Broader locale and Unicode case folding remain separate work.
