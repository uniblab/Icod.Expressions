# Independent GNU alternation-bar spelling

`RegularExpressionOptions.BareAlternationBar` exposes GNU's `RE_NO_BK_VBAR`
control for Basic, Extended and Emacs. Null preserves each provider's defaults:
Basic and Emacs use escaped `\|`, while Extended uses bare `|`. True selects
bare bar alternation and false selects escaped bar alternation. Existing
compatibility presets keep null.

```csharp
var expression = GnuBasicRegularExpressionProvider.Default.Compile("a|bb", new() {
    BareAlternationBar = true
}).Expression!;
var result = expression.Match("bb"); // Whole value is "bb".
```

With false, the corresponding operator pattern is `@"a\|bb"`. The inactive
spelling is literal: `a|bb` with false and `@"a\|bb"` with true match the
text `a|bb`. It does not quote surrounding syntax: `a|b*` with an inactive
bar still repeats `b`, and a following `*` can repeat the inactive bar itself.
Bracket membership retains its existing rules.

`LimitedOperators = true` disables both bar spellings, regardless of the
nullable choice. `NewlineIsAlternation` remains independent and can still
create LF alternatives while limited operators are enabled. LF consumes one
pattern unit; active bars consume their complete selected spelling. Literal
LF text remains literal when LF alternation is disabled.

Active bars establish branch boundaries for context-dependent anchors and
nested groups. Existing leftmost-longest selection, GNU capture ordering,
empty-branch behavior, backreference scope and work limits remain unchanged.
Group-parenthesis, interval-brace and plus/question-mark spelling can be
selected independently. Strict POSIX providers retain their required grammar:
BRE keeps both bar spellings literal, while ERE uses bare alternation and
escaped literals. Strict providers do not expose the GNU override.

## Evidence and preservation

The [corpus](../tests/Gnu/alternation-bars.jsonl) specifies 324 ASCII C-locale
observations: eighteen scenarios through three providers with inherited,
escaped and bare policies, each with limited operators off/on. It covers
alternatives, inactive literal text, prefix retries, longest selection,
groups/captures, leading/trailing empty branches, branch anchors, bracket
members and independent LF alternation. Every fixture requires successful
compilation. `expected: []` means successful no-match; other rows carry
half-open whole/capture spans. Compiled expressions retain original pattern
text and capture metadata. Unexpected native compile errors fail qualification.

The 380 additional outcomes include three regressions that fail with the new
option ignored. An independent literal-branch search enumerates all 127 a/b
subjects through length six, three branch pairs and both bar spellings, at
every start offset and both required-start modes. Further checks cover every
facade surface, inactive-bar repetition binding, limited/LF precedence,
independently selected group/repetition spellings, capture suppression and
references, branch-anchor contexts, original UTF-16/UTF-8 values and coordinates,
empty branches, group nesting limits, cancellation and concurrent option copies.
Equivalent spellings are compared at every work budget from 1 through 64,
requiring both failures and successes. Twenty malformed-fixture mutations are
rejected. The complete suite requires 6,417 passing outcomes per runtime,
with fresh isolated-feed package consumers on all three runtimes.

The [native harness](../tools/GnuNewlineConformance/oracle.c) accepts an optional
final `-`/`0`/`1` bar argument after group-parenthesis spelling. It preserves,
clears or sets `RE_NO_BK_VBAR`. Earlier argument forms retain their meanings,
including actual capture suppression. The
[runner](../tools/GnuNewlineConformance/Program.cs) adds `--alternation-bars-oracle`.
The [pinned wrapper](../tools/GnuNewlineConformance/run-pinned.sh) reuses one
included Gnulib build for all fifteen GNU corpora, totaling 3,576 observations.
Local qualification uses glibc; CI checks included Gnulib at
`fb7312fa8d3df29f0ca0678f669b9a5b88a078ec`, including source revision and
link-symbol verification. Changed native observations fail for review.

Only the common options record and shared parser change in production.
Bar detection and token consumption share the effective spelling policy;
existing LF handling remains separate. The current API snapshot adds one
nullable property; the same two reviewed source-correction entries receive
hashes and reasons. The ledger remains ten entries with 25 original blobs
unchanged. Historical 35-source/API records, 214 frozen tests, exact 44-case
parity and the frozen native runner stay pinned. Prefix analysis already
conservatively rejects both bar spellings; matching, capture selection and
state charging are unchanged.

This closes `RE_NO_BK_VBAR`, the eighth of thirteen originally partial controls
in the [A02 ledger](https://github.com/uniblab/Icod.CommandFramework/blob/456f543f40a75503af250e0eb4efbdd845e62c56/doc/Icod.Expressions-A02-GNU-Syntax-Bit-Matrix.md).
Five partial controls and thirteen named macro compositions remain. Evidence
is bounded to ASCII C-locale cases; Unicode coordinate checks are managed
policy. Independent unmatched-parenthesis and repetition-context/error controls,
locale support, Unicode case folding, mixed shortest/greedy nesting and
first-success selection remain separate work.

Primary sources: pinned [syntax definitions](https://github.com/coreutils/gnulib/blob/fb7312fa8d3df29f0ca0678f669b9a5b88a078ec/lib/regex.h)
and [alternation tokenization](https://github.com/coreutils/gnulib/blob/fb7312fa8d3df29f0ca0678f669b9a5b88a078ec/lib/regcomp.c).
