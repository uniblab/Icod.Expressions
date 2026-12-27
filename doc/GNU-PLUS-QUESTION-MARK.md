# Independent GNU plus/question-mark spelling

`RegularExpressionOptions.BackslashPlusQuestionMark` exposes GNU's
`RE_BK_PLUS_QM` control for Basic, Extended and Emacs. It is nullable: null
preserves the selected provider's defaults, true selects escaped `\+`/`\?`
operators, and false selects bare `+`/`?` operators. Basic defaults to escaped
operators; Extended and Emacs default to bare operators. Existing compatibility
presets keep null. Strict POSIX providers retain their required grammar.

```csharp
var expression = GnuBasicRegularExpressionProvider.Default.Compile("a+", new() {
    BackslashPlusQuestionMark = false
}).Expression!;
var result = expression.Match("aaa"); // Whole value is "aaa".
```

With true, the corresponding operator pattern is `@"a\+"`. The other spelling
is literal: `a+` with true, or `@"a\+"` with false, matches the text `a+`.
Question mark follows the same choice. The option leaves grouping, alternation,
interval braces, character classes, bracket members and backreferences under
their existing controls. `LimitedOperators = true` takes precedence and makes
both spellings of plus and question mark literal. LF alternation remains
independent. Capture suppression preserves internal capture/reference state.

The option changes token spelling, not the profile's repetition contexts.
Leading active plus/question-mark tokens remain literals in Basic and Emacs.
Extended rejects them with `InvalidRepetitionOperator` at the original token's
UTF-16 offset, unless `AllowInvalidRepetitionOperators` is enabled. That
permissive mode skips the entire active token, including an escaped spelling.
Other permissive interval/repetition behavior is unchanged. Strict BRE keeps
both plus/question-mark spellings literal; strict ERE uses bare operators and
escaped literals. Strict providers do not expose this GNU override.

## Evidence and preservation

The [corpus](../tests/Gnu/plus-question-mark.jsonl) has 288 ASCII C-locale
observations: sixteen scenarios through three providers, each with inherited,
bare and escaped policies, and limited operators off/on. It covers greedy
plus, optional prefixes, inactive literals, repeated groups and captures,
bracket members, LF alternatives and leading operators. Six rows are
classified compile errors. `expected: null` means compile error, while
`expected: []` means successful no-match. Other rows carry half-open whole and
capture spans; compiled expressions also retain pattern text and capture count.

The 341 additional outcomes include three regressions that fail with the new
option ignored. An independent search enumerates all 127 a/b subjects through
length six for each operator/spelling pair, at every start offset and both
required-start modes. Other checks cover all facade surfaces, limited-operator
precedence, group/reference/class/interval composition, original UTF-16/UTF-8
values and coordinates, leading-context diagnostics and permissive skipping,
cancellation and concurrent option copies. Equivalent spellings are compared
at every work budget from 1 through 64, requiring both failures and successes.
Twenty malformed-fixture mutations are rejected. The full suite requires
10,120 passing outcomes per runtime, with fresh package consumers on all three.

The [native harness](../tools/GnuNewlineConformance/oracle.c) accepts an optional
`-`/`0`/`1` argument after interval recognition. It preserves, clears or
sets `RE_BK_PLUS_QM` respectively. Every earlier argument form retains its
meaning, including actual capture suppression. The
[runner](../tools/GnuNewlineConformance/Program.cs) adds `--plus-question-oracle`.
The [pinned wrapper](../tools/GnuNewlineConformance/run-pinned.sh) reuses one
included Gnulib build for all nineteen GNU corpora, totaling 6,474 observations.
Local qualification uses glibc; CI checks included Gnulib at
`fb7312fa8d3df29f0ca0678f669b9a5b88a078ec`, including revision and link-symbol
verification. Changed native observations fail for review.

Only the common options record and shared parser change in production.
Operator detection and token consumption share the effective spelling policy;
Extended's permissive leading-token skip consumes its complete spelling.
The current API snapshot adds one nullable property, and the same two
source-correction entries receive reviewed hashes and reasons. The ledger
remains ten entries with 25 original blobs unchanged. Historical 35-source/API
records, 214 frozen tests, exact 44-case parity and the frozen native runner
stay pinned. Prefix analysis already conservatively rejects both spellings,
so it needs no change. Matching, capture selection and state charging remain
unchanged.

This closes `RE_BK_PLUS_QM`, the fifth of thirteen originally partial controls
in the [A02 ledger](https://github.com/uniblab/Icod.CommandFramework/blob/456f543f40a75503af250e0eb4efbdd845e62c56/doc/Icod.Expressions-A02-GNU-Syntax-Bit-Matrix.md).
The [canonical profiles](GNU-PREDEFINED-PROFILES.md) now supply and qualify all thirteen names. Evidence
is bounded to ASCII C-locale cases; Unicode coordinate checks are managed
policy, not native locale parity. Broader repetition-context/error differences,
locale support, Unicode case folding, mixed shortest/greedy nesting and
first-success selection remain separate work.

Primary sources: pinned [syntax definitions](https://github.com/coreutils/gnulib/blob/fb7312fa8d3df29f0ca0678f669b9a5b88a078ec/lib/regex.h)
and [operator tokenization](https://github.com/coreutils/gnulib/blob/fb7312fa8d3df29f0ca0678f669b9a5b88a078ec/lib/regcomp.c).
