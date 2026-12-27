# Independent GNU repetition contexts

Three nullable properties on `RegularExpressionOptions` expose the remaining
GNU repetition-context controls for Basic, Extended and Emacs:

| Managed option | Pinned GNU bit | Explicit behavior |
|---|---|---|
| `ContextIndependentOperators` | `RE_CONTEXT_INDEP_OPS` | True skips otherwise-unattached repetition tokens; false treats them as ordinary literals, subject to rejection policies. |
| `RejectLeadingOperators` | `RE_CONTEXT_INVALID_OPS` | True rejects otherwise-unattached `*`, active plus/question mark and active interval openers. |
| `RejectInvalidDuplicate` | `RE_CONTEXT_INVALID_DUP` | True rejects an unattached interval opener and an active star or interval opener following another repetition. False permits those duplicate contexts. |

Rejection precedes literal/skip selection. Setting `RejectLeadingOperators`
false does not override a true `RejectInvalidDuplicate` for a leading interval.
Setting `RejectInvalidDuplicate` false does not override leading rejection.
An explicit duplicate policy permits plus and question-mark suffixes under
both values: GNU `a*+` is accepted even when invalid duplicates are rejected,
while `a**` is rejected under true. These suffixes are nested GNU repetitions,
not PCRE possessive or shortest modifiers. Strict POSIX retains its own grammar.

```csharp
var options = new RegularExpressionOptions {
    ContextIndependentOperators = true,
    RejectLeadingOperators = false,
    RejectInvalidDuplicate = true
};
var expression = GnuBasicRegularExpressionProvider.Default.Compile("*a", options).Expression!;
var result = expression.Match("*a"); // Index 1, value "a".
```

## Null compatibility and precedence

All three properties default to null, including existing compatibility presets.
With all null, the complete existing parser policy remains in force, including
Basic literal leading stars, Extended rejection or permissive skipping, Emacs
literal leading tokens and the profile-specific adjacent-repetition checks.
`AllowInvalidRepetitionOperators` remains the legacy bundled switch.

With a leading-context override, an omitted `ContextIndependentOperators`
uses skipping in Extended and literal handling in Basic/Emacs. An omitted
`RejectLeadingOperators` retains Extended rejection unless the legacy
permissive switch is enabled; Basic and Emacs do not supply that rejection.
An omitted duplicate policy retains the existing leading-interval rejection
unless the effective legacy switch is permissive. Emacs keeps its existing
provider-level permissive preset, but explicit overrides take precedence.
An omitted `RejectInvalidDuplicate` always retains the legacy adjacent checks,
including Extended's old plus/question-mark restrictions. Setting it explicitly
selects the narrower GNU duplicate rule in the table.

Operator recognition happens before context policy. `LimitedOperators` makes
plus/question mark and bars ordinary; `RecognizeIntervals = false` disables
interval contexts. Independent operator spellings select the active tokens.
Inactive spellings and bracket members retain ordinary grammar. The
[invalid-interval policy](GNU-INVALID-INTERVALS.md) remains separate: null keeps
the existing Extended malformed-brace heuristic, while explicit true/false
selects GNU numeric-field handling. A recognized interval after a repetition
is rejected before field parsing when `RejectInvalidDuplicate` is true, even
if malformed-field fallback would otherwise be enabled.

## Binding and original source

An unattached token includes one at a pattern, branch or group start, or after
an assertion that cannot be repeated. Skipping consumes the selected token,
not an entire interval-looking fragment. Thus a skipped opening brace in
`{2}a` leaves ordinary `2}a`. Literal handling makes the opening brace an
ordinary repeatable atom. Skipped tokens do not restore branch-start anchor
context; independently selected anchor semantics still apply.

Parsing skips iteratively without recursive calls or artificial match nodes.
Skipped tokens consume no repetition nesting depth or matching work units.
Real nested repetitions continue to consume depth and matching work. Patterns
remain unchanged, and diagnostics retain original UTF-16 token positions.
Captures, references, whole/capture source values, byte offsets, prefix retries,
prepared input, cancellation and concurrent option copies retain their contracts.

The native parser has a specific closing-group interaction: after a skipped
operator, a following closer is processed as otherwise unmatched. For example,
`(*)` with skipping and no leading rejection still fails to compile. Permitting
literal unmatched closers can consume that closer as a literal and require a
later closer for the group. The corpus records both provider-specific error
forms; managed checks also exercise a subsequent matched closer. Ordinary
matched group boundaries without preceding skipped operators are unchanged.

## Evidence and preservation

The [corpus](../tests/Gnu/repetition-contexts.jsonl) contains 1,536 ASCII
C-locale observations: thirty-two scenarios through three providers, all eight
bit combinations and both bare/escaped operator spellings. It covers unattached
tokens, assertions, groups, bar/LF branches, adjacent operators, interval
combinations, zero repetitions, malformed fallback, quoted/inactive tokens,
brackets and captures/references. There are 564 classified compile errors.
`expected: null` denotes an error, `expected: []` successful no-match, and
other rows carry half-open whole/capture spans. Successful compilations preserve
original pattern text and capture counts. Native evidence qualifies match spans
and compile success/error; named diagnostics and offsets are managed contracts.

The 1,605 new outcomes include nine regressions for the three controls through
all providers. Additional tests cover null defaults and legacy results, partial
overrides, independent searches over all 127 subjects through six `*a`/`a`
blocks, and independent language checks over all 127 binary subjects through
length six. All sixteen spelling combinations compose with disabled operators.
Further checks cover suppression, references, case comparison, fallback,
UTF-16/UTF-8 coordinates, cancellation, concurrency, 10,000 skipped tokens and
controlled duplicate depth. Equivalent literal/ignored patterns are compared
at every work budget from 1 through 64, requiring failures and successes.
Twenty-four malformed-fixture mutations are rejected. The complete suite
requires 10,120 passes per runtime, with isolated-feed package consumers on
.NET 8, 9 and 10.

The [native harness](../tools/GnuNewlineConformance/oracle.c) adds three optional
`-`/`0`/`1` arguments after invalid-interval policy: independent operators,
leading rejection and invalid duplicates. Each preserves, clears or sets the
corresponding bit; all earlier forms retain their meanings. The
[runner](../tools/GnuNewlineConformance/Program.cs) adds `--repetition-contexts-oracle`.
The [pinned wrapper](../tools/GnuNewlineConformance/run-pinned.sh) reuses one
included Gnulib build for all nineteen GNU corpora, totaling 6,474 observations.
Local qualification uses glibc. CI checks included Gnulib at
`fb7312fa8d3df29f0ca0678f669b9a5b88a078ec`, including source revision and
link-symbol verification. Changed native observations fail for review.

Only the options record and shared parser change in production. The public API
snapshot adds three nullable properties. The same two reviewed source-correction
entries receive hashes and reasons; the ledger remains ten entries, with 25
original blobs unchanged. Historical 35-source/API records, 214 frozen tests,
exact 44-case parity and the frozen native runner stay pinned.

This closes the final three of thirteen originally partial controls in the
[A02 ledger](https://github.com/uniblab/Icod.CommandFramework/blob/456f543f40a75503af250e0eb4efbdd845e62c56/doc/Icod.Expressions-A02-GNU-Syntax-Bit-Matrix.md).
All seven originally missing required controls and all thirteen originally
partial controls now have independent managed policies. The [canonical profiles](GNU-PREDEFINED-PROFILES.md) now supply all thirteen
names with exact composition and bounded native qualification. This does not
establish complete profile, locale or Unicode parity. Broader error matrices,
mixed shortest/greedy nesting and resource qualification remain separate work.
`RE_NO_POSIX_BACKTRACKING` remains deliberately deferred.

Primary sources: pinned [syntax definitions](https://github.com/coreutils/gnulib/blob/fb7312fa8d3df29f0ca0678f669b9a5b88a078ec/lib/regex.h)
and [expression/duplication parsing](https://github.com/coreutils/gnulib/blob/fb7312fa8d3df29f0ca0678f669b9a5b88a078ec/lib/regcomp.c).
