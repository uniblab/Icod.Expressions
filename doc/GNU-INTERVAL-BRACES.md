# Independent GNU interval-brace spelling

`RegularExpressionOptions.BareIntervalBraces` exposes GNU's `RE_NO_BK_BRACES`
control for Basic, Extended and Emacs. Null preserves the selected provider's
defaults: Basic and Emacs use escaped `\{`/`\}` interval delimiters, while
Extended uses bare `{`/`}` delimiters. True selects bare braces and false
selects escaped braces. Existing compatibility presets keep null.

```csharp
var expression = GnuBasicRegularExpressionProvider.Default.Compile("a{2}", new() {
    BareIntervalBraces = true
}).Expression!;
var result = expression.Match("aaa"); // Whole value is "aa".
```

The corresponding operator pattern with false is `@"a\{2\}"`. The inactive
spelling remains literal, so `a{2}` with false and `@"a\{2\}"` with true both
match the text `a{2}`. `RecognizeIntervals = false` disables interval operators
in both spellings, regardless of the nullable spelling choice. Other syntax
still applies: a following `*` repeats a literal closing brace. Disabled
interval text does not consume repetition nesting depth or validate numeric
bounds. Bracket membership and bracket backslash quoting remain independent.

Grouping, alternation, plus/question-mark spelling, classes, references and
capture suppression retain their own controls. Strict POSIX providers keep
required interval recognition and spelling: BRE uses escaped delimiters and
ERE uses bare delimiters. They do not expose this GNU override.

## Profile contexts and bounds

The option selects delimiters. Independent [repetition-context controls](GNU-REPETITION-CONTEXTS.md)
now override their corresponding profile policies; null retains the following behavior. Basic and Extended reject a leading active interval by
default; Emacs treats it as literal text. With
`AllowInvalidRepetitionOperators`, Basic retains literal braces and Extended
skips the opening delimiter token. For example, its existing permissive
`{2}a` behavior matches `2}a`; selecting escaped braces gives the corresponding
`@"\{2\}a"` behavior. The skip consumes the full selected opening token.

The independent [invalid-interval policy](GNU-INVALID-INTERVALS.md) now
selects malformed-field fallback. With its default null value,
Extended retains literal fallback for nonnumeric, unclosed and mismatched-close
forms, while Basic and Emacs diagnose those forms. Empty bounds, reversed
bounds and bounds above 32,767 retain diagnostics. These managed fallback
observations are tested separately from the native corpus; they do not claim
GNU parity for malformed intervals or complete independent error policies.
Original pattern text and UTF-16 diagnostic positions remain available.

## Evidence and preservation

The [corpus](../tests/Gnu/interval-braces.jsonl) specifies 324 ASCII C-locale
observations: eighteen scenarios through three providers, with inherited,
escaped and bare policies, each with interval recognition off/on. It covers
exact, optional, bounded and open intervals, inactive literal text, optional
prefixes, repeated captures, references, bracket members, leading intervals,
reversed-bound errors and LF alternation. Fifteen rows are classified compile
errors. `expected: null` denotes an error, `expected: []` successful no-match,
and other rows carry half-open whole/capture spans. Successful compilations
also check original pattern text and capture count.

The 380 additional outcomes include three regressions that fail with the new
option ignored. Independent searches enumerate all 127 a/b subjects through
length six, four interval bounds and both brace spellings, at every start
offset and both required-start modes. Further checks cover all facade surfaces,
inactive closing-brace repetition binding, disabled-recognition precedence,
syntax/capture composition, original UTF-16/UTF-8 source values and coordinates,
leading contexts, malformed fallback, cancellation and concurrent copies.
Equivalent spellings are compared at every work budget from 1 through 64,
requiring both failures and successes. Twenty malformed-fixture mutations are
rejected. The complete suite requires 10,120 passing outcomes per runtime,
with fresh isolated-feed package consumers on all three runtimes.

The [native harness](../tools/GnuNewlineConformance/oracle.c) accepts an optional
`-`/`0`/`1` brace argument after plus/question-mark spelling. It preserves,
clears or sets `RE_NO_BK_BRACES`. Earlier argument forms retain their meanings,
including interval recognition and actual capture suppression. The
[runner](../tools/GnuNewlineConformance/Program.cs) adds `--interval-braces-oracle`.
The [pinned wrapper](../tools/GnuNewlineConformance/run-pinned.sh) reuses one
included Gnulib build for all nineteen GNU corpora, totaling 6,474 observations.
Local qualification uses glibc; CI checks included Gnulib at
`fb7312fa8d3df29f0ca0678f669b9a5b88a078ec`, including source revision and
link-symbol verification. Changed native observations fail for review.

Only the common options record and shared parser change in production.
Opening/closing token detection, bound offsets and delimiter consumption share
the effective brace policy. The current API snapshot adds one nullable property;
the same two reviewed source-correction entries receive hashes and reasons.
The ledger remains ten entries with 25 original blobs unchanged. Historical
35-source/API records, 214 frozen tests, exact 44-case parity and the frozen
native runner stay pinned. Prefix analysis already conservatively rejects
both brace spellings, so it needs no change. Matching, capture selection and
state charging are unchanged.

This closes `RE_NO_BK_BRACES`, the sixth of thirteen originally partial controls
in the [A02 ledger](https://github.com/uniblab/Icod.CommandFramework/blob/456f543f40a75503af250e0eb4efbdd845e62c56/doc/Icod.Expressions-A02-GNU-Syntax-Bit-Matrix.md).
The [canonical profiles](GNU-PREDEFINED-PROFILES.md) now supply and qualify all thirteen names. Evidence
is bounded to ASCII C-locale cases; Unicode coordinate checks are managed
policy. Broader repetition-context/error policies, locale support, Unicode
case folding, mixed shortest/greedy nesting and first-success selection remain
separate work.

Primary sources: pinned [syntax definitions](https://github.com/coreutils/gnulib/blob/fb7312fa8d3df29f0ca0678f669b9a5b88a078ec/lib/regex.h)
and [interval tokenization](https://github.com/coreutils/gnulib/blob/fb7312fa8d3df29f0ca0678f669b9a5b88a078ec/lib/regcomp.c).
