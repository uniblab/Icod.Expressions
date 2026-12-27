# Independent GNU interval recognition

`RegularExpressionOptions.RecognizeIntervals` exposes Gnulib's `RE_INTERVALS`
control for Basic, Extended and Emacs. It defaults to true in ordinary options
and every existing compatibility preset. Disabled intervals use ordinary
literal braces while preserving each provider's brace spelling and other
operator rules. Strict POSIX providers retain required interval recognition.

```csharp
var expression = GnuExtendedRegularExpressionProvider.Default.Compile("a{2}", new() {
    RecognizeIntervals = false
}).Expression!;
var result = expression.Match("a{2}"); // Whole value is "a{2}".
```

With recognition enabled, that pattern matches two `a` units. Basic and Emacs
use escaped interval braces, so their corresponding pattern is `@"a\{2\}"`.
The option does not switch escaped/unescaped brace conventions; the other
brace spelling remains literal. Braces inside brackets remain bracket members.

Disabling intervals removes interval parsing and its numeric validation,
including the 32,767 bound. Digits, commas and malformed interval-like text
then follow ordinary grammar. It does not quote the whole fragment: other
operators still apply. For example, the final `*` in `a{2}*` repeats the literal
closing `}` when intervals are disabled. Grouping, captures and references retain
their normal scopes. Disabled braces do not consume repetition nesting depth.

Enabled intervals keep existing bounds, diagnostics, leading-operator policy
and repetition contexts, including Emacs permissiveness. The independent
`AllowInvalidRepetitionOperators` retains its legacy bundle. Independent
[repetition-context controls](GNU-REPETITION-CONTEXTS.md) override their
corresponding policies. The independent
[invalid-interval policy](GNU-INVALID-INTERVALS.md) selects malformed-field
fallback; null preserves these existing rules. Class recognition, other repetitions, LF alternation, dot/bracket
policies and capture suppression compose independently. Pattern text and UTF-16
diagnostic positions are preserved.

## Evidence and preservation

The [corpus](../tests/Gnu/interval-recognition.jsonl) specifies 216 independent
ASCII C-locale observations: thirty-six scenarios through three providers with
recognition off/on. It covers exact/zero/bounded/open intervals, omitted lower
bounds, leading zeros, literal brace text, captures, groups, prefix retries,
references, suppression, bracket members, other operators, brace spelling,
bound errors and original diagnostic offsets. Seventeen rows are classified
compile errors. `expected: null` denotes those errors; `expected: []` denotes
successful no-match. Other rows carry half-open whole/capture spans and
successful compilations check original pattern text and capture metadata.

The 269 additional outcomes include three regressions that fail with the new
option ignored. Independent searches enumerate all 127 subjects assembled
from `a{2}`/`x` blocks through six blocks, at every character offset and both
required-start modes. Other checks cover closing-brace quantifier binding,
other operators, every class/interval recognition combination, syntax/capture
composition, original UTF-16/UTF-8 source values and coordinates, nesting limits,
diagnostics, cancellation, concurrent copies and strict-provider controls.
Equivalent literal patterns are compared at every finite work budget from
1 through 64, requiring failures and successes. Twenty malformed-fixture
mutations are rejected. The complete suite requires 10,120 passing outcomes per
runtime, with fresh package consumers on all three runtimes.

The [native harness](../tools/GnuNewlineConformance/oracle.c) adds an optional
`0`/`1` interval argument after class recognition, clearing/setting
`RE_INTERVALS`. Earlier argument forms retain their meanings, including class,
dot/bracket and actual suppression controls. The
[runner](../tools/GnuNewlineConformance/Program.cs) adds `--intervals-oracle`.
The [pinned wrapper](../tools/GnuNewlineConformance/run-pinned.sh) reuses one
included Gnulib build for all nineteen GNU corpora, totaling 6,474 observations.
Local qualification uses glibc; CI verifies included Gnulib at
`fb7312fa8d3df29f0ca0678f669b9a5b88a078ec` with revision and link-symbol checks.

Only the common options record and two interval-recognition checks in the
parser change in production. The current API snapshot adds one default-true
property; the same two source-correction entries receive reviewed hashes and
reasons. The ledger remains ten entries with 25 original blobs unchanged.
Historical 35-source/API records, 214 frozen tests, exact 44-case parity and
the frozen native runner stay pinned. Prefix analysis remains conservative
at braces; matching, capture selection and state charging are unchanged.

Qualification remains bounded ASCII C-locale evidence. Unicode coordinate
checks are managed policy, not native locale parity. Existing differences in
malformed-interval fallback is qualified in its [own corpus](GNU-INVALID-INTERVALS.md),
while independent repetition contexts remain outside this corpus;
the [native anchor-mode bounds](GNU-CONTEXT-INDEPENDENT-ANCHORS.md) still apply.
Changed native observations fail for review. This closes `RE_INTERVALS`, the
fourth of thirteen originally partial controls in the
[A02 ledger](https://github.com/uniblab/Icod.CommandFramework/blob/456f543f40a75503af250e0eb4efbdd845e62c56/doc/Icod.Expressions-A02-GNU-Syntax-Bit-Matrix.md).
The [canonical profiles](GNU-PREDEFINED-PROFILES.md) now supply and qualify all thirteen names. First-success
selection stays deferred; broader locale, Unicode case folding, mixed
shortest/greedy nesting and further error qualification remain separate work.

Primary sources: pinned [syntax definitions](https://github.com/coreutils/gnulib/blob/fb7312fa8d3df29f0ca0678f669b9a5b88a078ec/lib/regex.h)
and [brace tokenization](https://github.com/coreutils/gnulib/blob/fb7312fa8d3df29f0ca0678f669b9a5b88a078ec/lib/regcomp.c).
