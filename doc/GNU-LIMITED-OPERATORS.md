# GNU limited operators

`RegularExpressionOptions.LimitedOperators` corresponds to GNU
`RE_LIMITED_OPS`. When enabled, plus, question mark and vertical bar are
literals instead of repetition or alternation operators. It defaults to false
for Basic, Extended and Emacs providers and all existing compatibility presets.

```csharp
var expression = GnuExtendedRegularExpressionProvider.Default.Compile("a+?|", new() {
    LimitedOperators = true
}).Expression!;
var result = expression.Match("xa+?|"); // offset one, length four
```

Basic syntax normally uses escaped plus and question mark; Extended and Emacs
use their unescaped forms. Basic and Emacs use escaped vertical-bar alternation;
Extended uses an unescaped bar. With limited operators enabled, both spellings
of each punctuation character are literal, with a quoting backslash consumed
as before. Leading Extended plus and question mark therefore become valid
literals. They are repeatable atoms: `+*` repeats literal plus, and `+{2}`
matches two plus signs in Extended syntax. Star, intervals, grouping, captures,
numeric references and GNU character/assertion operators retain their meanings.

`NewlineIsAlternation` remains independent. An unescaped LF outside brackets
still separates alternatives when enabled, even though vertical bar is literal.
Quoted LF and bracket LF remain literal. Bracket backslash quoting, case
comparison, custom input separators and execution boundary flags also compose
independently. With context-dependent anchors, a now-literal bar no longer
introduces a branch boundary for caret and dollar. `ContextIndependentAnchors`
continues to select assertions in those positions when enabled.

## Implementation and preservation

The parser gates its existing plus/question-mark and vertical-bar recognition
on the new GNU option. Its LF-alternation recognition remains independent.
Literal punctuation flows through the existing atom and repetition paths.
Strict POSIX grammar continues to select its own operators and does not expose
this GNU control. The ordinary/prepared prefix analyzers already conservatively
stop at these punctuation characters, so the matcher and optimizations need
no changes.

The public API snapshot gains one property. The parser and options record
update two existing reviewed hashes. The source ledger still has ten reviewed
corrections and 25 original blobs unchanged. The 35-source manifest, historical
API snapshot, 214 frozen tests, exact 44-case extraction fixture and frozen
native oracle script stay pinned. A fresh package consumer exercises string
and prepared-byte matching through the new public property.

## Evidence and bounds

The [corpus](../tests/Gnu/limited-operators.jsonl) contains 216 manually specified
ASCII C-locale observations: thirty-six scenarios through all three providers,
with the control off and on. It covers both spellings, leading punctuation,
literal repetition, star/interval preservation, quoting, bracket members,
capture values, references, context-dependent and independent anchors,
LF alternatives, GNU word classes, earliest starts and wildcard suffixes.
Five Extended/default rows require compile errors; their enabled counterparts
compile and match literal punctuation. `expected: null` means a compile error
with a diagnostic and original UTF-16 position; `expected: []` means successful
no-match. Successful rows carry half-open whole/capture spans.

The 260 new outcomes include three regressions that fail before implementing
the parser gate, default/copy checks, supplementary-scalar and UTF-8 source
coordinates, original capture values, cancellation, finite limits, concurrent
reuse, strict-provider controls and twenty invalid fixture mutations. Independent
enumeration checks all 127 binary subjects through length six for each of plus,
question mark and bar at every search offset, both with and without
`RequireMatchAtStart`. The full suite requires 10,120 passes per target runtime.

The [native harness](../tools/GnuNewlineConformance/oracle.c) accepts an optional
limited-operator switch after its bracket and anchor switches. All previous
argument forms retain their meanings. The [runner](../tools/GnuNewlineConformance/Program.cs)
checks success and error observations through `--limited-oracle`. The
[wrapper](../tools/GnuNewlineConformance/run-pinned.sh) reuses the single pinned
included Gnulib build for the 144 newline, 192 bracket, 180 anchor and 216
limited-operator observations. It verifies the source revision and linked
included-regex symbol, retaining the frozen runner unchanged. Local qualification
uses glibc; CI uses included Gnulib at
`fb7312fa8d3df29f0ca0678f669b9a5b88a078ec`.

The corpus qualifies this independent control under the documented syntax
compositions. It does not establish complete named-profile parity, broader
locale/Unicode behavior or every malformed-expression/repetition-context case.
The native newline-mode qualification in the [anchor guide](GNU-CONTEXT-INDEPENDENT-ANCHORS.md)
still applies. Expectations are specified independently; changed observations
fail for review.

Primary sources: pinned [syntax definition](https://github.com/coreutils/gnulib/blob/fb7312fa8d3df29f0ca0678f669b9a5b88a078ec/lib/regex.h)
and [tokenizer](https://github.com/coreutils/gnulib/blob/fb7312fa8d3df29f0ca0678f669b9a5b88a078ec/lib/regcomp.c).

## Planning

This closes the fourth of the original seven missing required controls in the
[A02 ledger](https://github.com/uniblab/Icod.CommandFramework/blob/456f543f40a75503af250e0eb4efbdd845e62c56/doc/Icod.Expressions-A02-GNU-Syntax-Bit-Matrix.md),
following LF alternation, bracket quoting and context-independent anchors.
The later [backreference control](GNU-BACKREFERENCE-CONTROL.md) closes a fifth.
The [GNU operator control](GNU-OPERATOR-CONTROL.md) closes a sixth, and
[capture-result suppression](GNU-CAPTURE-RESULTS.md) closes the last of the
original seven missing controls.
The [canonical profiles](GNU-PREDEFINED-PROFILES.md) now supply all thirteen names with bounded native qualification. First-success
selection remains deferred. Broader locale, Unicode case-folding and mixed
shortest/greedy qualification remain separate work.
