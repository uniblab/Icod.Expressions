# C-locale BRE and ERE qualification

The strict `Bre.Provider` and `Ere.Provider` default to invariant C.
The [C.UTF-8 profile](POSIX-C-UTF8.md) has its own qualification.
This qualification covers ASCII with that policy. The
[nine fixture corpora](../tests/Conformance) retain their 1,011 classified
rows and separate GNU and native observations. The 36 additional
[managed tests](../tests/Conformance/PosixCLocaleTests.cs) generate cases
from the rules below. A provider must agree with the expected set or span
even when the other provider makes the same choice.

## Reproduce the checks

The ordinary suite runs the compact checks on every target. To repeat just
the new subset after building the solution, run

```sh
dotnet test tests/Icod.Expressions.Tests.csproj -c Release -f net10.0 \
  --filter FullyQualifiedName~PosixCLocaleTests
```

The release workflow's package job runs the larger enumeration on each target
before packing. To reproduce it locally, run the following from the repository
root. It requires the .NET toolchain and exits unsuccessfully on any mismatch
or unexpected case count.

```sh
for framework in net8.0 net9.0 net10.0; do
  dotnet run --project tools/PosixCLocale -c Release -f "$framework" || exit 1
done
```

Both runs share the [ASCII checks](../tests/Conformance/CLocaleChecks.cs)
and [partition search](../tests/Conformance/CLocaleChecks.Partitions.cs).
Counts below are per runtime, across both dialects and both case settings.
The release column includes the compact examples. These comparisons are
inside test methods or the runner and do not count as separate xUnit tests.

| Check | Compact CI | Release enumeration |
|---|---:|---:|
| Named classes, their complements and dot | 128,000 | 128,000 |
| Literals, collating symbols and equivalence classes | 161,280 | 975,360 |
| Ordered endpoint pairs including singletons | 924 | 32,512 |
| Reversed endpoint pairs | 840 | 32,004 |
| Range and complement membership | 236,544 | 8,323,072 |
| Two-group searches including both capture values and spans | 20,736 | 248,832 |

### Character sets and case

The class checks use the twelve POSIX definitions, ASCII predicates and
explicit numeric bounds. Each of 128 input values is tested as text, raw
bytes and UTF-8, with direct and prepared input for both byte modes. Both
newline settings apply to dot and classes. With `NewLineSensitive`, LF cannot
match dot or a negated list. Positive lists retain LF where it belongs.

CI uses 21 endpoint characters including controls, punctuation and both edges
of each ASCII letter block. The release run uses all 127 non-NUL characters.
Collating symbols let even `]` and `-` appear at either range endpoint.
For each ordered pair, compare the input and, when folding, its ASCII
counterpart against the original inclusive interval. Check the range and
its complement against all 128 prepared raw byte inputs. The library inverts
membership after case closure for negated lists. Reversals must report the
library's `InvalidRange` at the outer opening bracket.

NUL as an input unit is a managed extension. It belongs to `cntrl` and
cannot match dot. There are no NUL pattern endpoints. The
[high-byte observations](POSIX-CASE-FOLDING.md#supported-locale-boundary)
and [UTF-8 decoding rules](INPUT-DECODING.md) have separate coverage.

### Selection and dialect-specific checks

Each pattern has two adjacent capturing groups. Each group chooses one atom
and one of four repetition forms (one, star, zero to one, one to two). Both
outer anchors are present or both are absent. CI uses three atoms and nine
subjects. The release runner uses six atoms (`a`, `b`, `.`, `[ab]`, `[^b]`,
`[[:alpha:]]`) and 27 subjects including empty strings, mixed case and LF.
This gives 1,152 BRE/ERE pattern pairs under four case and newline settings.
The reference search tries the earliest start, longest whole match and
longest first group in that order. Both providers must return the original
text of both groups, including participating empty strings, or agree that
no match exists.

The ordinary CI subset also checks every ordered non-NUL ASCII pair against
`^\(.\)\1$`. There are 127 exact matches and 179 with case folding. It checks
all 64 ordered pairs of eight ERE alternatives on all 40 strings through
length three over `a`, `b` and LF with both newline settings. Each alternative
has its own anchor conditions. The longest match at the earliest start wins
independently of branch order.

## Grammar and diagnostic boundaries

The [grammar tests](../tests/Conformance/PosixCLocaleTests.Grammar.cs) and
[bracket tests](../tests/Conformance/PosixCLocaleTests.Brackets.cs) supplement
the [classified diagnostic matrix](POSIX-DIAGNOSTICS.md).
[XBD 9.1](https://pubs.opengroup.org/onlinepubs/9799919799/basedefs/V1_chap09.html)
requires rejection for explicitly invalid constructs. The exact diagnostic
code and original pattern offset are library commitments in every error case.

| Family | Status and authority | Check |
|---|---|---|
| Quoting after an atom for all 127 non-NUL ASCII characters | Required quoted characters in XBD 9.5.1, implementation-defined BRE choices in 9.3.2, undefined ordinary escapes in 9.3.2 and 9.4.2 | Accept the quoted characters, including `\]` and ERE `\}`. BRE `\+`, `\?` and the escaped vertical bar are literals. Reject undefined ordinary escapes, including ERE numeric references. |
| BRE references 1–9 with zero through ten preceding groups | Required when closed, standard-invalid when missing, forward or still open under 9.3.6 | Check opening order, a following literal zero and a still-open parent with a closed child. |
| Nonempty `[.ch.]` inside a list | Standard-invalid in C under 9.3.5, 9.4.5 and 7.3.2.6 | Reject at the inner opener with either polarity, beside a literal and at either range endpoint. |
| Initial BRE star and adjacent duplications | Required literal star in 9.3.3, undefined adjacent duplications in 9.3.6 | Check top level and group starts with and without a caret. Reject leading intervals and all 16 adjacent pairs. |
| ERE repetitions | Required modifier in 9.4.6, undefined leading and adjacent operators in 9.4.3 and 9.4.6 | Test six forms in five invalid positions, each legal modifier and each further duplication with both `Minimal` settings. |
| Interval fields | Valid forms in 9.3.6 and 9.4.6, undefined malformed syntax, managed upper bound | Cross ten lower and ten upper fields per dialect. Nine combinations are valid. Reject malformed bounds and separately test overflow past 32,767. |
| List delimiters and edges | Required placement in 9.3.5, undefined incomplete syntax | Check leading `]`, trailing `-`, `[%--]` and `[--@]`. Truncate each inner construct one character at a time and check which opener owns the error. |
| Range endpoints | Undefined chained ranges and class endpoints, unspecified equivalence endpoints and empty ranges under 9.3.5 | Reject each with `InvalidRange`. The code and offset distinguish this policy from an absent collating symbol. |
| Single-bracket `[.a.]`, `[=a=]` and `[:digit:]` | Unspecified under 9.3.5 item 8 | Treat each as a list of literal members. Check both positive and negated lists. |

Further authorities are [XBD 4.1 on case](https://pubs.opengroup.org/onlinepubs/9799919799/basedefs/V1_chap04.html),
[XBD 7.3 on the POSIX locale](https://pubs.opengroup.org/onlinepubs/9799919799/basedefs/V1_chap07.html)
and [the compilation and execution flags](https://pubs.opengroup.org/onlinepubs/9799919799/functions/regcomp.html).
The [native comparisons](POSIX-CONFORMANCE.md) remain independent.
This is bounded evidence for the listed grammar and input sets. Arbitrary
patterns, other locales, general Unicode case folding and multi-character
collation remain outside this qualification.
