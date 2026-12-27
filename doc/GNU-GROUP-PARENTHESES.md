# Independent GNU group-parenthesis spelling

`RegularExpressionOptions.BareGroupParentheses` exposes GNU's `RE_NO_BK_PARENS`
control for Basic, Extended and Emacs. Null preserves the provider's defaults:
Basic and Emacs use escaped `\(`/`\)` group delimiters, while Extended uses
bare `(`/`)` delimiters. True selects bare parentheses and false selects
escaped parentheses. Existing compatibility presets keep null.

```csharp
var expression = GnuBasicRegularExpressionProvider.Default.Compile("(ab)", new() {
    BareGroupParentheses = true
}).Expression!;
var result = expression.Match("ab"); // Whole value and capture 1 are "ab".
```

With false, the operator pattern is `@"\(ab\)"`. The inactive spelling uses
literal parentheses without allocating capture numbers. It does not quote the
contents: an inactive `(a*)` spelling still repeats `a`, and a following `*`
repeats the inactive closing parenthesis. Active groups can contain inactive
parentheses without ending the group or adding nesting depth. Parentheses
inside brackets retain ordinary bracket membership.

Group opening/closing tokens, capture numbering, closing-delimiter anchor
contexts and nesting depth all use the selected spelling. Nested and repeated
captures, empty groups and numbered backreferences retain existing semantics.
A group must be closed before its number can be referenced. Capture-result
suppression keeps internal captures and references available. Group spelling
is independent of alternation, LF alternatives, plus/question-mark spelling,
interval-brace spelling, classes and limited-operator mode.

By default, Basic and Emacs reject an active unmatched closing delimiter;
Extended treats it as literal. An independent [unmatched-parenthesis policy](GNU-UNMATCHED-PARENTHESES.md)
can override these defaults. All providers diagnose an unclosed active group. Repetition
permissiveness does not alter that policy. Diagnostics keep the original
UTF-16 token positions. Strict POSIX providers retain required grouping:
BRE uses escaped delimiters and ERE uses bare delimiters, with no GNU override.

## Evidence and preservation

The [corpus](../tests/Gnu/group-parentheses.jsonl) has 324 ASCII C-locale
observations: eighteen scenarios through three providers with inherited,
escaped and bare policies, each with capture-result suppression off/on.
It covers active/inactive groups, literal text, repetition, nested capture
numbering, backreferences, empty groups, unclosed groups, unmatched closing
parentheses, bracket members and anchors before the selected group closer.
Forty-eight rows are classified compile errors. `expected: null` denotes an
error, `expected: []` successful no-match, and other rows carry half-open
whole/capture spans. Successful compilations check original pattern text and
capture metadata, including when returned captures are suppressed.

The 380 additional outcomes include three regressions that fail with the new
option ignored. Independent searches enumerate all 127 a/b subjects through
length six, both group spellings, every start offset and both required-start
modes, checking whole spans and captured runs. Further checks cover every
facade surface, mixed literal/active parentheses, binding of surrounding
operators, independently selected repetition spellings, all nine reference
numbers, nested reference scopes, original UTF-16/UTF-8 values and coordinates,
unmatched policies, nesting limits, cancellation and concurrent option copies.
Equivalent spellings are compared at every work budget from 1 through 64,
requiring failures and successes. Twenty malformed-fixture mutations are
rejected. The complete suite requires 10,120 passing outcomes per runtime,
with fresh isolated-feed package consumers on all three runtimes.

The [native harness](../tools/GnuNewlineConformance/oracle.c) accepts an optional
`-`/`0`/`1` group argument after interval-brace spelling. It preserves,
clears or sets `RE_NO_BK_PARENS`. Earlier argument forms retain their meanings,
including actual capture suppression. The
[runner](../tools/GnuNewlineConformance/Program.cs) adds `--group-parentheses-oracle`.
The [pinned wrapper](../tools/GnuNewlineConformance/run-pinned.sh) reuses one
included Gnulib build for all nineteen GNU corpora, totaling 6,474 observations.
Local qualification uses glibc; CI checks included Gnulib at
`fb7312fa8d3df29f0ca0678f669b9a5b88a078ec`, including source revision and
link-symbol verification. Changed native observations fail for review.

Only the common options record and shared parser change in production.
The parser handles active unmatched closers before escaped-literal parsing,
so the inactive spelling remains literal in every profile. The current API
snapshot adds one nullable property; the same two reviewed source-correction
entries receive hashes and reasons. The ledger remains ten entries with
25 original blobs unchanged. Historical 35-source/API records, 214 frozen
tests, exact 44-case parity and the frozen native runner stay pinned. Existing
prefix analysis remains conservative at both group spellings; matching,
capture selection and state charging are unchanged.

This closes `RE_NO_BK_PARENS`, the seventh of thirteen originally partial
controls in the [A02 ledger](https://github.com/uniblab/Icod.CommandFramework/blob/456f543f40a75503af250e0eb4efbdd845e62c56/doc/Icod.Expressions-A02-GNU-Syntax-Bit-Matrix.md).
The [canonical profiles](GNU-PREDEFINED-PROFILES.md) now supply and qualify all thirteen names. Evidence
is bounded to ASCII C-locale cases; Unicode coordinate checks are managed
policy. Independent repetition-context/error controls,
locale support, Unicode case folding, mixed shortest/greedy nesting and
first-success selection remain separate work.

Primary sources: pinned [syntax definitions](https://github.com/coreutils/gnulib/blob/fb7312fa8d3df29f0ca0678f669b9a5b88a078ec/lib/regex.h)
and [group tokenization](https://github.com/coreutils/gnulib/blob/fb7312fa8d3df29f0ca0678f669b9a5b88a078ec/lib/regcomp.c).
