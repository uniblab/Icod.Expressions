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

## Backreferences across alternatives

Each alternative starts with the groups already closed on entry to the
alternation. Within a branch, closing a group makes it available to later
references in that branch. Capture numbers continue in opening order across
all branches. The following examples use the GNU PosixExtended profile.

| Pattern | Result |
| --- | --- |
| `(a)\|b\1` | Compilation fails with `InvalidBackReference` at UTF-16 index 5. Only the first branch defines group 1. |
| `(a)(b\|\1)` | Both branches can use group 1. The second matches the second `a` in `aa`. |
| `(a)\|(b)\2` | The second branch defines group 2 and matches `bb`. |
| `((a)\|b)\2` | After the alternation, group 2 is available. The pattern matches `aa` and fails on `bb` because group 2 did not participate. |

The same rule applies to an active escaped bar or pattern LF. Literal bars
and literal newlines leave the current scope intact. Suppressing the returned
captures preserves validation. Disabling references makes the digits literal.

## Implementation and preservation

The parser follows [Gnulib's alternation handling](https://github.com/coreutils/gnulib/blob/fb7312fa8d3df29f0ca0678f669b9a5b88a078ec/lib/regcomp.c#L2125-L2145).
It saves the closed groups at entry, restores them before each sibling and
combines all branches' closed groups on exit. Only group numbers 1 through 9
need bits in this mask. The matcher still checks actual participation.
Disabled escapes use the existing repeatable literal-scalar path.

The correction updates the reviewed parser hash. The 35-source manifest,
API snapshots, 214 frozen tests, exact 44-case extraction fixture and frozen
native runner remain pinned. Fresh package consumers check rejection across
branches and successful matching after an alternation.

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

The original 260 outcomes include three regressions that fail before implementing
the parser gate, default/copy checks, supplementary-scalar and UTF-8 source
coordinates, original capture values, trailing-escape/bracket diagnostics,
cancellation, finite work limits, concurrent reuse, strict-provider controls
and twenty malformed-fixture checks. Independent enumeration tests each of
the nine escaped digits over all 127 binary subjects through length six at
every search offset, both with and without `RequireMatchAtStart`.

Eleven further cases bring this suite to 271 outcomes. They cover inherited
providers, custom operator spellings, nested scopes, the ninth reference,
large capture numbers, UTF-16 offsets and strict POSIX controls. Separately,
the [canonical profiles](GNU-PREDEFINED-PROFILES.md) include 130 native
cases for alternative scope. The previous parser accepted 43 of these that
pinned Gnulib rejects. The full suite requires 10,129 passes per runtime.

The existing [native harness](../tools/GnuNewlineConformance/oracle.c) accepts
an optional backreference-disable switch after its limited-operator switch.
All earlier argument forms retain their meanings. The
[runner](../tools/GnuNewlineConformance/Program.cs) checks this corpus through
`--references-oracle` and the named profiles through `--profiles-oracle`.
The [wrapper](../tools/GnuNewlineConformance/run-pinned.sh) reuses a single
included Gnulib build for all nineteen GNU corpora. It verifies the source
revision `fb7312fa8d3df29f0ca0678f669b9a5b88a078ec` and linked included-regex
symbol.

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
