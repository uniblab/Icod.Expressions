# Independent GNU unmatched-parenthesis policy

`RegularExpressionOptions.UnmatchedRightParenIsLiteral` exposes GNU's
`RE_UNMATCHED_RIGHT_PAREN_ORD` control for Basic, Extended and Emacs. Null
preserves each provider's defaults: Basic and Emacs reject an unmatched active
closing delimiter, while Extended treats it as literal. True permits the
unmatched delimiter as literal `)`; false reports
`UnmatchedClosingSubexpression` at its original UTF-16 token position.
Existing compatibility presets keep null.

```csharp
var expression = GnuBasicRegularExpressionProvider.Default.Compile(@"\)", new() {
    UnmatchedRightParenIsLiteral = true
}).Expression!;
var result = expression.Match(")"); // Whole value is ")"; capture count is zero.
```

The policy applies to the active group-closing spelling selected by
`BareGroupParentheses`. The inactive spelling remains literal under every
policy. Matched closers always close the innermost group: enabling literal
unmatched closers does not swallow group boundaries, change capture numbering
or relax the requirement to close an open group. A literal unmatched closer
allocates no capture number and remains an ordinary repeatable atom.
Parentheses inside brackets retain their existing membership rules.

Group spellings and this policy can be selected independently. Alternation,
LF alternatives, anchors, repetition spellings, captures and backreferences
retain their existing controls. In particular, dollar before a matched group
closer can anchor, while an unmatched literal closer does not create a group
boundary. Repetition permissiveness does not override the selected policy.
Strict POSIX providers retain their required behavior: BRE rejects an unmatched
escaped active closer and ERE permits a bare unmatched closer as literal.
Strict providers do not expose the GNU override.

## Evidence and preservation

The [corpus](../tests/Gnu/unmatched-parentheses.jsonl) has 324 ASCII C-locale
observations: twelve scenarios through three providers, each with inherited,
rejecting and literal policies and inherited, escaped and bare group spellings.
It covers both closing spellings, literal suffixes, repetition, optional-prefix
retries, matched groups, extra closers after a matched group, capture suppression
and bracket members. Ninety rows are classified compile errors.
`expected: null` denotes an error, `expected: []` successful no-match, and
other rows carry half-open whole/capture spans. Successful compilations retain
original pattern text and capture metadata, including suppressed results.

The 380 additional outcomes include three regressions that fail with the new
option ignored. Independent searches enumerate all 127 closing-parenthesis/b
subjects through length six, both group spellings, every start offset and both
required-start modes. Further checks cover all facade surfaces, inactive tokens,
matched/nested group and reference scopes, independently selected syntax controls,
anchor contexts, original UTF-16/UTF-8 values and coordinates, diagnostic positions,
nesting limits, cancellation and concurrent option copies. Literal spellings are
compared at every work budget from 1 through 64, requiring failures and successes.
Twenty malformed-fixture mutations are rejected. The complete suite requires
10,129 passing outcomes per runtime, with fresh isolated-feed package consumers
on all three runtimes.

The [native harness](../tools/GnuNewlineConformance/oracle.c) accepts an optional
final `-`/`0`/`1` policy argument after alternation-bar spelling. It preserves,
clears or sets `RE_UNMATCHED_RIGHT_PAREN_ORD`. Earlier argument forms retain
their meanings, including actual capture suppression. The
[runner](../tools/GnuNewlineConformance/Program.cs) adds `--unmatched-parentheses-oracle`.
The [pinned wrapper](../tools/GnuNewlineConformance/run-pinned.sh) reuses one
included Gnulib build for all nineteen GNU corpora, totaling 6,474 observations.
Local qualification uses glibc; CI checks included Gnulib at
`fb7312fa8d3df29f0ca0678f669b9a5b88a078ec`, including source revision and
link-symbol verification. Changed native observations fail for review.

Only the common options record and shared parser change in production.
Matched delimiters are consumed by group parsing; only an otherwise-unmatched
active closer reaches the policy check. Literal acceptance consumes the full
selected token and creates the ordinary literal node. The current API snapshot
adds one nullable property; the same two reviewed source-correction entries
receive hashes and reasons. The ledger remains ten entries with 25 original
blobs unchanged. Historical 35-source/API records, 214 frozen tests, exact
44-case parity and the frozen native runner stay pinned. Existing conservative
prefix analysis, matching, capture selection and state charging are unchanged.

This closes `RE_UNMATCHED_RIGHT_PAREN_ORD`, the ninth of thirteen originally
partial controls in the [A02 ledger](https://github.com/uniblab/Icod.CommandFramework/blob/456f543f40a75503af250e0eb4efbdd845e62c56/doc/Icod.Expressions-A02-GNU-Syntax-Bit-Matrix.md).
The [canonical profiles](GNU-PREDEFINED-PROFILES.md) now supply and qualify all thirteen names. Evidence
is bounded to ASCII C-locale cases; Unicode coordinate checks are managed
policy. Independent repetition-context/error controls, locale support, Unicode
case folding, mixed shortest/greedy nesting and first-success selection remain
separate work.

Primary sources: pinned [syntax definitions](https://github.com/coreutils/gnulib/blob/fb7312fa8d3df29f0ca0678f669b9a5b88a078ec/lib/regex.h)
and [unmatched-close parsing](https://github.com/coreutils/gnulib/blob/fb7312fa8d3df29f0ca0678f669b9a5b88a078ec/lib/regcomp.c).
