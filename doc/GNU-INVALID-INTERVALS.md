# Independent GNU invalid-interval policy

`RegularExpressionOptions.InvalidIntervalIsOrdinary` exposes GNU's
`RE_INVALID_INTERVAL_ORD` control for Basic, Extended and Emacs. Null preserves
the existing managed profile rules, including Extended's heuristic literal
fallback. True rolls malformed interval fields back to ordinary pattern
parsing; false reports `InvalidInterval` at the original opening token.
Existing compatibility presets keep null. Explicit policies use GNU's numeric
field token rules; null retains the existing parser behavior.

```csharp
var expression = GnuBasicRegularExpressionProvider.Default.Compile(@"a\{x\}", new() {
    InvalidIntervalIsOrdinary = true
}).Expression!;
var result = expression.Match("a{x}"); // Whole value is "a{x}".
```

This control applies to the active interval spelling selected by
`BareIntervalBraces`, when `RecognizeIntervals` is enabled. Inactive spellings
and disabled intervals retain ordinary parsing. A malformed field includes
nonnumeric text and an absent closing delimiter, including a numeric field
that reaches end of pattern. Empty `{}`, reversed bounds and well-formed
bounds above 32,767 remain errors under either explicit policy. `{,}` denotes
zero or more. Invalid text after oversized digits permits fallback; an
otherwise complete oversized number remains an error. A second comma after
an empty upper bound remains an error.

Numeric fields are tokenized: quoted zero is a digit, quoted comma is a
separator, and quoted 1 through 9 are numeric backreferences unless
`DisableBackReferences` is enabled. With references disabled they can supply
field digits. Arbitrarily many leading zeros are accepted without integer
overflow. These rules are qualified for both brace spellings.

Rollback makes only the opening brace an ordinary atom and resumes parsing
from the original pattern. Operators inside the field remain active. For
example, `a{*x}` can match `ax}` because `*` repeats the literal opening brace.
Groups, brackets, references and alternatives keep their usual scopes. No
replacement pattern is created; original pattern text, diagnostic positions,
source coordinates, prefix analysis and matching work charges stay intact.

Leading and adjacent repetition contexts remain separate policies. In the
existing default Basic and Extended contexts a leading active interval still
reports `InvalidRepetitionOperator`, even with literal fallback enabled;
Emacs treats the leading token as ordinary. Basic's existing adjacent-interval
check precedes field parsing. Extended and Emacs can roll malformed fields
back after another repetition when permitted by their contexts. The independent
[repetition-context policies](GNU-REPETITION-CONTEXTS.md) now select these bits;
null preserves the existing contexts described above. Strict POSIX
providers retain their own required interval grammar and expose no GNU override.

Null deliberately preserves managed compatibility rather than claiming GNU
default-profile parity. In particular, the inherited Extended heuristic can
accept malformed leading brace text and rejects some numeric malformed fields
that an explicit true policy rolls back. These inherited observations are
covered separately from the explicit-policy native corpus.

## Evidence and preservation

The [corpus](../tests/Gnu/invalid-intervals.jsonl) has 336 ASCII C-locale
observations: twenty-eight scenarios through three providers, both explicit
policies and both interval spellings. It covers valid, omitted and open bounds,
malformed and missing fields, extra commas, permanent bound errors, malformed
overflow, quoted numeric tokens, long leading zeros, fallback operator binding,
groups, suppression, references, brackets, inactive spellings and leading
contexts. There are 142 classified compile errors. `expected: null` denotes
an error, `expected: []` successful no-match, and other rows carry half-open
whole/capture spans. Each successful compilation retains original text and
capture metadata.

The 392 additional outcomes include three regressions that fail with the
option ignored. Independent searches enumerate all 127 subjects made from
`a{x}` and `x` blocks through six blocks, every start offset and both
required-start modes. Further checks cover inherited and disabled policies,
all facade surfaces, groups/references and other syntax controls, quoted bounds,
1,000 leading zeros, nesting limits, leading/adjacent contexts, original
UTF-16/UTF-8 values and coordinates, cancellation and concurrent copies.
Equivalent literal patterns are compared at every work budget from 1 through
64, requiring failures and successes. Twenty malformed-fixture mutations
are rejected. The complete suite requires 10,129 passing outcomes per runtime,
with fresh isolated-feed package consumers on all three runtimes.

The [native harness](../tools/GnuNewlineConformance/oracle.c) accepts an optional
final `-`/`0`/`1` argument after unmatched-parenthesis policy. It preserves,
clears or sets `RE_INVALID_INTERVAL_ORD`. Earlier argument forms retain their
meanings, including capture suppression. The
[runner](../tools/GnuNewlineConformance/Program.cs) adds `--invalid-intervals-oracle`.
The [pinned wrapper](../tools/GnuNewlineConformance/run-pinned.sh) reuses one
included Gnulib build for all nineteen GNU corpora, totaling 6,474 observations.
Local qualification uses glibc; CI checks included Gnulib at
`fb7312fa8d3df29f0ca0678f669b9a5b88a078ec`, including source revision and
link-symbol verification. Changed native observations fail for review.

Only the options record and shared parser change in production. Parsing uses
a local cursor and commits it only after a valid interval; malformed-field
fallback records the original opening token for ordinary atom parsing. The
API snapshot adds one nullable property. The same two reviewed source-correction
entries receive hashes and reasons; the ledger remains ten entries, with 25
original blobs unchanged. Historical 35-source/API records, 214 frozen tests,
exact 44-case parity and the frozen native runner stay pinned.

This closes `RE_INVALID_INTERVAL_ORD`, the tenth of thirteen originally partial
controls in the [A02 ledger](https://github.com/uniblab/Icod.CommandFramework/blob/456f543f40a75503af250e0eb4efbdd845e62c56/doc/Icod.Expressions-A02-GNU-Syntax-Bit-Matrix.md).
The [repetition-context controls](GNU-REPETITION-CONTEXTS.md) now close the
remaining partial-control cohort. The [canonical profiles](GNU-PREDEFINED-PROFILES.md) now supply and qualify all thirteen names.
Evidence is bounded to ASCII C-locale cases; Unicode coordinate checks
are managed policy. Broader locale support, Unicode case folding, mixed
shortest/greedy nesting and first-success selection remain separate work.

Primary sources: pinned [syntax definitions](https://github.com/coreutils/gnulib/blob/fb7312fa8d3df29f0ca0678f669b9a5b88a078ec/lib/regex.h)
and [interval parsing and numeric token handling](https://github.com/coreutils/gnulib/blob/fb7312fa8d3df29f0ca0678f669b9a5b88a078ec/lib/regcomp.c).
