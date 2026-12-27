# Independent GNU negated-bracket newline exclusion

`RegularExpressionOptions.NegatedBracketExcludesNewline` makes implicit
line-separator exclusion independently selectable for negated brackets in
Basic, Extended and Emacs. It corresponds to Gnulib's
`RE_HAT_LISTS_NOT_NEWLINE` with the default LF separator. Custom separators
retain the library's existing managed scalar policy.

| Value | Negated bracket behavior at `LineSeparator` |
|---|---|
| `null` (default) | Preserve the existing `NewLineSensitive` policy |
| `true` | Exclude the separator |
| `false` | Apply ordinary bracket membership without implicit separator exclusion |

All existing compatibility presets leave the option unset. Record copies can
select either policy or restore `null`. The override removes only the implicit
exclusion: an LF explicitly listed in the bracket, or contained in a class such
as `[:space:]` when named classes are enabled, remains excluded by ordinary
negated-bracket membership. The independent
[class-recognition option](GNU-CHARACTER-CLASS-RECOGNITION.md) can disable
named-class syntax without changing the implicit separator rule.

```csharp
var expression = GnuExtendedRegularExpressionProvider.Default.Compile("a[^x]b", new() {
    NewLineSensitive = true,
    NegatedBracketExcludesNewline = false
}).Expression!;
var result = expression.Match("a\nb"); // Whole value is "a\nb".
```

The override affects only negated `[...]` expressions. Line anchors still use
`NewLineSensitive` and per-search boundary flags. Dot has its independent
[`DotMatchesNewline`](GNU-DOT-NEWLINE.md) policy. Positive brackets, literal
separator characters and GNU `\W`/`\S` class complements keep their meanings.
Pattern LF alternation, bracket quoting, case folding, references and capture
suppression remain independent. Strict POSIX providers retain `REG_NEWLINE`
coupling and do not expose this override.

`DotMatchesNull` governs dot only. Negated brackets can match NUL regardless of
that option when their membership permits it. If NUL is the selected separator,
the bracket override supplies its own exclusion rule. A custom separator does
not give LF special bracket treatment merely because the property names newline.

## Evidence and preservation

The [corpus](../tests/Gnu/negated-bracket-newline.jsonl) specifies 288 independent
ASCII C-locale observations: sixteen scenarios across three providers, two
line modes and inherited/explicit policies. It covers membership, scanning,
longest repetition, captures, prefix retries, positive brackets, explicit LF
membership, space classes, GNU word complements, dot inheritance and both dot
overrides, suppression and pattern LF alternation. Compiled group counts and
ordinary/prepared string and byte results are checked through sync/async APIs.

The 339 additional outcomes include three regressions that fail with the option
ignored. Independent search enumeration checks `a[^x]*a` against all 127
subjects over `a`/LF through length six at every search offset and both
required-start modes. Separate checks enumerate all 128 ASCII units for GNU
word/space complements, preserve explicit membership and positive brackets,
and exercise all dot override states with independent bracket policies and
anchor boundaries. Other checks cover ASCII/NUL/supplementary separators,
NUL independence from dot, original UTF-16/UTF-8 values and coordinates,
other syntax/capture controls, cancellation, concurrency and diagnostics.
Equivalent inherited/explicit policies are compared at every finite work
budget from 1 through 64, requiring both failures and successes. Eighteen
malformed-fixture mutations are rejected. The full suite requires 10,129 passes
per runtime, with fresh package consumers on all three runtimes.

The [native harness](../tools/GnuNewlineConformance/oracle.c) appends an optional
`-`, `0` or `1` argument after the dot override, meaning inherited, clear or
set `RE_HAT_LISTS_NOT_NEWLINE`. Every earlier argument form keeps its meaning;
dot overrides and actual capture-suppression checks remain active with the
new argument. The [runner](../tools/GnuNewlineConformance/Program.cs) adds
`--negated-newline-oracle`. The [pinned wrapper](../tools/GnuNewlineConformance/run-pinned.sh)
uses one included Gnulib build for all nineteen GNU corpora, totaling 6,474
observations. Local qualification uses glibc; CI verifies included Gnulib at
`fb7312fa8d3df29f0ca0678f669b9a5b88a078ec`, with revision and link-symbol checks.

Only the common options record and the negated-bracket separator condition
change in production. The current API snapshot adds one nullable property;
the same two source-correction entries receive reviewed hashes and reasons.
The ledger remains ten entries with 25 original blobs unchanged. Historical
35-source/API records, 214 frozen tests, 44-case parity fixture and frozen
native runner stay pinned. Parsing, prefix analysis, capture selection and
state charging are unchanged.

This is bounded ASCII C-locale qualification. Custom separators, NUL and
Unicode source coordinates are managed-policy checks, not native parity claims.
The native anchor-mode bounds in the [anchor guide](GNU-CONTEXT-INDEPENDENT-ANCHORS.md)
still apply. Changed native observations fail for review.

Primary sources: pinned [syntax definitions](https://github.com/coreutils/gnulib/blob/fb7312fa8d3df29f0ca0678f669b9a5b88a078ec/lib/regex.h)
and [bracket compilation](https://github.com/coreutils/gnulib/blob/fb7312fa8d3df29f0ca0678f669b9a5b88a078ec/lib/regcomp.c).

## Planning

This closes `RE_HAT_LISTS_NOT_NEWLINE`, the second of the thirteen originally
partial controls in the [A02 ledger](https://github.com/uniblab/Icod.CommandFramework/blob/456f543f40a75503af250e0eb4efbdd845e62c56/doc/Icod.Expressions-A02-GNU-Syntax-Bit-Matrix.md),
after dot/newline matching. The [canonical profiles](GNU-PREDEFINED-PROFILES.md) now supply and qualify all thirteen names. The seven originally missing required controls are
available. First-success selection remains deferred. Broader locale, Unicode
case folding, mixed shortest/greedy nesting and further error qualification
remain separate work; this does not establish full named-profile conformance.
