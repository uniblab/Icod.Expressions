# Independent GNU dot/newline matching

`RegularExpressionOptions.DotMatchesNewline` makes dot's treatment of the
configured line separator independently selectable for Basic, Extended and
Emacs. It corresponds to Gnulib's `RE_DOT_NEWLINE` when the separator is LF.
Custom separators retain the library's existing managed scalar policy.

| Value | Dot behavior at `LineSeparator` |
|---|---|
| `null` (default) | Preserve inherited syntax and `NewLineSensitive` behavior |
| `true` | Include the separator, subject to the independent NUL rule |
| `false` | Exclude the separator |

With no override, Basic/Extended exclude the separator when `NewLineSensitive`
is true and include it otherwise. Emacs excludes the configured separator
regardless of that flag. All existing compatibility presets leave the option
unset. Record copies can explicitly select either policy or restore `null`.

```csharp
var expression = GnuExtendedRegularExpressionProvider.Default.Compile("a.b", new() {
    NewLineSensitive = true,
    DotMatchesNewline = true
}).Expression!;
var result = expression.Match("a\nb"); // Whole value is "a\nb".
```

The override changes only dot. `NewLineSensitive` still governs line anchors
and supplies the default for negated brackets. The independent
[`NegatedBracketExcludesNewline`](GNU-NEGATED-BRACKET-NEWLINE.md) can override
that bracket default; per-search boundary flags still apply. Positive brackets,
escaped dots and literal separator characters keep their meanings. Pattern LF
alternation is controlled separately by `NewlineIsAlternation`. Strict POSIX
providers retain their `REG_NEWLINE` coupling and do not expose this override.

Basic/Extended dot excludes NUL unless `DotMatchesNull` is true, even when the
dot/newline override is true. If NUL is the configured separator, both policies
must permit it. Emacs retains its existing NUL behavior, with the separator
policy applied independently. Choosing a custom separator does not give LF
special dot treatment merely because the property's name includes newline.

## Evidence and preservation

The [corpus](../tests/Gnu/dot-newline.jsonl) specifies 216 independent ASCII
C-locale observations: twelve scenarios across three providers, two line modes
and all three policy values. It covers LF inclusion/exclusion, ordinary units,
search offsets, longest repetition, captures, prefix retries, positive/negated
brackets, literal LF, escaped dot, pattern LF alternation and suppression.
Compiled group metadata and ordinary/prepared string and byte results are
checked, including synchronous and asynchronous entry points.

The 264 additional outcomes include three regressions that fail with the
override ignored. Independent search enumeration checks `a.*a` against all
127 subjects over `a`/LF through length six, at every search offset and both
required-start modes. Other checks cover custom ASCII, NUL and supplementary
separators; original UTF-16/UTF-8 values and coordinates; unchanged anchor and
bracket boundaries; other syntax/capture controls; cancellation; concurrency;
diagnostics; and eighteen malformed-fixture mutations. Equivalent inherited
and explicit policies are compared at every finite work budget from 1 through
64, requiring both failure and success. The full suite requires 10,120 passes
per runtime. Fresh package consumers exercise the option on all three runtimes.

The [native harness](../tools/GnuNewlineConformance/oracle.c) accepts an optional
final `-`, `0` or `1` argument after suppression, meaning inherited, clear or
set `RE_DOT_NEWLINE`. Older argument forms keep their meanings. The
[runner](../tools/GnuNewlineConformance/Program.cs) adds `--dot-oracle`; the
[pinned wrapper](../tools/GnuNewlineConformance/run-pinned.sh) uses one included
Gnulib build for all nineteen GNU corpora, totaling 6,474 observations. Local
qualification uses glibc. CI verifies included Gnulib at
`fb7312fa8d3df29f0ca0678f669b9a5b88a078ec`, with revision and link-symbol checks.
Existing suppression checks remain active when the new argument is present.

Only the common options record and dot node change in production. The current
API snapshot adds one nullable property and the two existing source-correction
entries receive reviewed hashes and reasons. The ten-entry correction ledger,
25 unchanged original blobs, historical 35-source manifest/API snapshot,
214 frozen tests, 44-case parity fixture and frozen native runner stay pinned.
Search order, prefix analysis, capture selection and state charging are unchanged.

This is bounded ASCII C-locale qualification. Native fixtures avoid meaningful
internal LF anchor constraints in disabled line mode, as explained in the
[anchor guide](GNU-CONTEXT-INDEPENDENT-ANCHORS.md). Custom separators, NUL
composition and Unicode source coordinates are managed-policy checks, not
native parity claims. Changed native observations fail for review.

Primary sources: pinned [syntax definitions](https://github.com/coreutils/gnulib/blob/fb7312fa8d3df29f0ca0678f669b9a5b88a078ec/lib/regex.h)
and [dot compilation](https://github.com/coreutils/gnulib/blob/fb7312fa8d3df29f0ca0678f669b9a5b88a078ec/lib/regcomp.c).

## Planning

This closes `RE_DOT_NEWLINE`, the first of the thirteen originally partial
controls in the [A02 ledger](https://github.com/uniblab/Icod.CommandFramework/blob/456f543f40a75503af250e0eb4efbdd845e62c56/doc/Icod.Expressions-A02-GNU-Syntax-Bit-Matrix.md).
The [canonical profiles](GNU-PREDEFINED-PROFILES.md) now supply and qualify all thirteen names.
The independent [negated-bracket newline control](GNU-NEGATED-BRACKET-NEWLINE.md)
closes a second originally partial control. The seven originally missing required
controls are available. First-success selection remains deferred; broader
locale, Unicode case folding and mixed shortest/greedy qualification remain
separate work. This does not establish complete named-profile conformance.
