# Searches with a required leading bracket

Strict ERE `[[:digit:]]+` and strict BRE `[[:digit:]][[:digit:]]*` both
find `123` at index 4 in `ref=123`. The first four characters cannot begin a
match. The search tests them against the bracket without creating a match
state, capture array or repetition history. At the first digit, the ordinary
matcher determines the full span.

A successful bracket test only identifies a possible start. For example,
`([ab])([0-9])` fails at both `a` characters in `xaab2`. The next candidate
at index 3 yields `b2` with captures `b` and `2`.

## Where the check applies

The [compiler](../src/Internal/Matching/RequiredLiteral.cs) follows the
first child of a sequence, enters mandatory groups and examines the first
iteration of a repetition with a positive minimum. Both strict POSIX and
GNU use the parsed tree, including their own grouping and interval syntax.

| Strict ERE | First-position check | Reason |
| --- | --- | --- |
| `([0-9]+){2,3}` | `[0-9]` | Every path begins with a digit. |
| `[^x]a` | `[^x]` | The complement respects the line-separator policy. |
| `[0-9]*x` | None | The repetition may consume nothing. |
| `([a]?)+b` | None | Even a required iteration can be empty. |
| `[a]x\|b` | None | The second alternative can succeed without the bracket. |

The [search](../src/Internal/Matching/CompiledExpression.cs) and matcher
use the same [single-unit membership test](../src/Internal/Matching/Nodes.cs). It applies case folding, ranges, named classes,
equivalence and negation to decoded input. An opaque byte fails positive
membership and can satisfy a negated bracket. A genuine scalar with the same
internal value retains its own meaning. [Decoding and offset validation](INPUT-DECODING.md)
still take place before the scan.

The search bypasses this check for exact starts, finite work limits, custom
character providers and the [locale nodes](LOCALE-MATCHING.md) that can
consume more than one scalar. A GNU newline alternative can bypass a
bracket just as an explicit alternative can. See the
[64 regression cases](../tests/Regression/LeadingBracketSearchTests.cs)
for both strict grammars and all 13 named GNU profiles.

## Measurements

The [per-runtime medians](LEADING-BRACKET-SEARCH.csv) compare the
[merge of #513](https://github.com/uniblab/Icod.Expressions/commit/948a27a4ffb5a543b4457fa59050a2297a54800e)
with [#514](https://github.com/uniblab/Icod.Expressions/pull/514) on Linux x64. The table shows cumulative managed bytes
per search for strict ERE `[[:digit:]]+`. The counts agreed on .NET 8.0.34,
9.0.23 and 10.0.0.

| Subject | Input | Before | After |
| --- | --- | ---: | ---: |
| 8,192 letters | String | 4,334,432 | 139,656 |
| 8,192 letters | Prepared string or UTF-8 | 4,194,904 | 128 |
| 8,192 letters followed by `123` | String | 4,335,160 | 140,736 |
| 8,192 letters followed by `123` | Prepared string | 4,195,576 | 1,152 |
| `123` followed by 8,192 letters | Prepared string | 1,312 | 1,152 |
| 8,192 digits | String | 2,040,936 | 1,713,256 |

The prepared miss also allocated 128 bytes at 512 letters. Ordinary
inputs still pay for decoding. Iterating over the bracket terms by index
also avoids an enumerator allocation on successful transitions. A possible
start tests membership again during matching. Elapsed times improved for
misses and late hits in these runs. Immediate and all-digit matches varied
across runtimes. No test depends on a timing threshold.

With the subsequent [compact decoder](INPUT-DECODING.md#compact-decoding-measurements),
the 8,192-letter string miss allocates 32,984 bytes. The two prepared
misses still allocate 128 bytes each.

## Reproduce

Use SDK 10.0.100 and the three runtimes above. Copy `Program.cs` and
`RequiredLiteralSearch.cs` from the [#514 benchmark](https://github.com/uniblab/Icod.Expressions/tree/ad9eafaed889a969c6976f53153aeb76242713d4/tools/PosixRepetitionBench)
into the same directory in the #513 checkout. Run at both revisions.

```sh
export DOTNET_PROCESSOR_COUNT=2
dotnet build tools/PosixRepetitionBench -c Release -m:1
for tfm in net8.0 net9.0 net10.0
do
    dotnet "tools/PosixRepetitionBench/bin/Release/$tfm/PosixRepetitionBench.dll" --leading-bracket
done
```

The benchmark checks each result and uses strings of `x` or `7`, adding
`123` for the early and late hits. It excludes compilation, input construction,
preparation and one warm-up trial per workload. Each trial averages eight
searches, or 1,024 for the immediate hit. The CSV reports the median of
20 trials per build and workload. Four runs of five trials used the baseline
first in runs one and four and the updated build first in runs two and three.
Wall-clock times include host load during local verification.
