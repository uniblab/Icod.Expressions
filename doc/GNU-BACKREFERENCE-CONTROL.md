# GNU numeric-backreference control

`RegularExpressionOptions.DisableBackReferences` corresponds to GNU
`RE_NO_BK_REFS`. When enabled, escapes from `\1` through `\9` match literal
digits instead of captured text. It defaults to false for Basic, Extended and
Emacs providers and all existing compatibility presets.

```csharp
var expression = GnuExtendedRegularExpressionProvider.Default.Compile(@"(a)\1", new() {
    DisableBackReferences = true
}).Expression!;
var result = expression.Match("a1"); // whole match "a1", capture "a"
```

Undefined, forward and self-references become valid literal digits with this
option. Capturing parentheses still create captures and retain their normal
numbering, selection and source values. There is no requirement to have a
participating capture before matching a disabled numeric escape. Star, plus,
question mark and intervals can repeat these literal digits.

GNU numeric references are single-digit tokens: `\10` is normally reference
one followed by literal zero, and becomes literal `10` when disabled. A tenth
capture does not change that tokenization. `\0` remains literal zero in both
modes; this option does not introduce octal escapes. An escaped backslash
followed by a digit remains literal text. Digits inside brackets retain their
existing bracket meanings, independently of `BackslashEscapeInBrackets`.

The option composes with LF alternation, context-independent anchors, limited
operators, case comparison, custom input separators and execution boundary
flags. GNU character classes and word/subject assertions retain their meanings.
Strict BRE keeps its standard backreferences and strict ERE keeps rejecting
numeric references. Their public options do not expose this GNU control.

## Implementation and preservation

The parser gates numeric-reference recognition on the new GNU option. Disabled
escapes use the existing repeatable literal-scalar path. Capture parsing and
the matcher are unchanged. Ordinary and prepared prefix analyzers already stop
at numeric escapes, retaining only a mandatory prefix, so both optimization
paths remain conservative. A fixture exercises retries after a first prefix
candidate fails the new literal digit.

The public API snapshot gains one property. The parser and options record
update two existing reviewed hashes: ten reviewed source corrections and 25
original blobs unchanged. The 35-source manifest, historical API snapshot,
214 frozen tests, exact 44-case extraction fixture and frozen native runner
remain pinned. Fresh package consumers exercise the option and capture output
through string and prepared-byte public APIs.

## Evidence and bounds

The [corpus](../tests/Gnu/backreference-control.jsonl) contains 216 manually
specified ASCII C-locale observations: thirty-six scenarios through all three
GNU providers, with the option off and on. It covers every digit, undefined,
forward/open references, nested groups, ninth/tenth captures, single-digit
tokenization, zero, literal backslashes, quantified digits, bracket quoting,
alternatives, independent syntax controls, absent/repeated captures and prefix
retries. Fifty-one default-mode rows require compile errors; their disabled
counterparts compile. `expected: null` denotes a compile error with a diagnostic
and original pattern offset; an empty array denotes successful no-match.
Successful matches carry half-open whole/capture spans.
Fixture IDs remain short enough to stay distinct in xUnit/TRX output; the
existing result validator rejects duplicate displayed case identities.

The 260 new outcomes include three regressions that fail before implementing
the parser gate, default/copy checks, supplementary-scalar and UTF-8 source
coordinates, original capture values, trailing-escape/bracket diagnostics,
cancellation, finite work limits, concurrent reuse, strict-provider controls
and twenty malformed-fixture checks. Independent enumeration tests each of
the nine escaped digits over all 127 binary subjects through length six at
every search offset, both with and without `RequireMatchAtStart`. The full
suite requires 9,536 passing outcomes per runtime.

The existing [native harness](../tools/GnuNewlineConformance/oracle.c) accepts
an optional backreference-disable switch after its limited-operator switch.
All earlier argument forms retain their meanings. The
[runner](../tools/GnuNewlineConformance/Program.cs) checks the new corpus through
`--references-oracle`. The [wrapper](../tools/GnuNewlineConformance/run-pinned.sh)
reuses the single included Gnulib build for all five GNU corpora: 144 newline,
192 bracket, 180 anchor, 216 limited-operator and 216 backreference-control
observations. It verifies the source revision and linked included-regex symbol,
retaining the frozen runner unchanged. Local qualification uses glibc; CI uses
included Gnulib at `fb7312fa8d3df29f0ca0678f669b9a5b88a078ec`.

This qualifies an independent control under the documented syntax compositions.
It does not establish full named-profile parity, broader locale/Unicode behavior
or every malformed-expression case. The native newline-mode bounds in the
[anchor guide](GNU-CONTEXT-INDEPENDENT-ANCHORS.md) still apply. Expectations are
independent of the implementation; changed observations fail for review.

Primary sources: pinned [syntax definition](https://github.com/coreutils/gnulib/blob/fb7312fa8d3df29f0ca0678f669b9a5b88a078ec/lib/regex.h)
and [numeric-escape tokenizer](https://github.com/coreutils/gnulib/blob/fb7312fa8d3df29f0ca0678f669b9a5b88a078ec/lib/regcomp.c).

## Planning

This closes the fifth of the original seven missing required controls in the
[A02 ledger](https://github.com/uniblab/Icod.CommandFramework/blob/456f543f40a75503af250e0eb4efbdd845e62c56/doc/Icod.Expressions-A02-GNU-Syntax-Bit-Matrix.md),
following LF alternation, bracket quoting, context-independent anchors and
limited operators. The [GNU operator control](GNU-OPERATOR-CONTROL.md) closes
a sixth, and [capture-result suppression](GNU-CAPTURE-RESULTS.md) closes the
last of the original seven. The [canonical profiles](GNU-PREDEFINED-PROFILES.md) now have exact composition and bounded native qualification. First-success selection remains
deferred. Broader locale, Unicode case-folding and mixed shortest/greedy
qualification remain separate work.
