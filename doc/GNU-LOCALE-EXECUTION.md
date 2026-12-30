# GNU execution flags and boundaries in named UTF-8 locales

The [execution tests](../tests/Locales/GnuLocaleExecutionTests.cs) exercise
the internal GNU compiler on `en_US.UTF-8`, `de_DE.UTF-8`, `tr_TR.UTF-8`
and `cs_CZ.UTF-8`. All thirteen [canonical syntax profiles](../tests/Gnu/canonical-profiles.json)
run against each locale, including aliases. This checkpoint leaves the
engine and public locale capabilities unchanged.

## Native comparisons

The [54 cases](../tools/GnuLocaleExecution/cases.tsv) have 378 scalar
boundaries in total, including the end of each subject. At each boundary
we run both forward and exact searches, with newline anchoring off and on
and all four combinations of `not_bol` and `not_eol`. Each search keeps
the complete subject. A start inside a line or word retains the preceding
character as context.

Each build receives 378 × 2 × 2 × 4 × 13 × 4 = **314,496 requests** in
each capture mode. Ordinary registers and `RE_NO_SUB` on both glibc 2.41
and included Gnulib give **1,257,984 observations**. This count includes
repeated compilation failures and is separate from the [bracket](GNU-LOCALE-BRACKETS.md)
and [selection](GNU-LOCALE-SELECTION.md) inventories.

| Ordinary glibc outcome | Matches | Misses | Rejected |
| --- | ---: | ---: | ---: |
| en_US.UTF-8 | 31,771 | 43,525 | 3,328 |
| de_DE.UTF-8 | 31,771 | 43,525 | 3,328 |
| tr_TR.UTF-8 | 31,486 | 43,810 | 3,328 |
| cs_CZ.UTF-8 | 32,194 | 46,430 | 0 |
| Total | 127,222 | 177,290 | 9,984 |

The probes cover empty subjects, leading, adjacent and trailing LF,
CRLF, embedded NUL, pattern LF, physical subject assertions, word and
space classes and their complements. Word transitions include combining
marks, underscore, supplementary letters and punctuation. Anchors also
surround captures, references, Turkish pairs and the collating elements
`L·` and Czech `ch`. Both native builds reject the Czech symbol outside
Czech. The managed path agrees with the glibc compilation outcomes.

## Where managed and native searches differ

The tests keep ordinary glibc registers, suppressed glibc results and the
two included Gnulib columns independent. All spans below are half-open
UTF-8 byte offsets. In the examples, `\n` denotes an actual LF.

| Difference from ordinary glibc | Requests | Managed expectation |
| --- | ---: | --- |
| Folded `\w` and `\b` under Awk and PosixAwk | 1,344 | Disabled GNU operators match either case of their literal letters. Both native builds miss. |
| Turkish forward search skips an earlier matching line | 104 | Return the first successful exact position. |
| Turkish forward search misses a line ending in a literal digit | 36 | Return the successful exact position on that line. |

The first row follows the existing [quoted-literal policy](GNU-WORD-BOUNDARIES.md#pinned-quoted-lowercase-case-folding-difference).
The two Turkish rows occur with case folding and newline anchoring enabled.
They account for every discrepancy between a native forward search with
registers and the first successful exact search in the glibc column.

- For `^(i)$` on `I\ni\nİ\nı`, a forward search from byte 0 or 1 returns
  [4, 6) in both native builds. An exact search at byte 2 succeeds at
  [2, 3). With `RE_NO_SUB` the forward result also becomes [2, 3).
  Managed matching returns [2, 3) in both modes. All thirteen masks and
  all four outer line flag combinations exhibit the difference.
- For `^(i)\1$` on `ii\niİ\niI\ni1`, Awk and PosixMinimalExtended treat
  the digit as a literal. With the outer end enabled, both native builds
  miss from every valid start before byte 10 in either capture mode.
  An exact search at byte 10 succeeds. Managed forward search returns
  [10, 12) with group 1 at [10, 11). The reference-enabled profiles
  retain their own expectations.

The tests check each native exception and its count. Managed suppression
keeps the ordinary match and omits the groups. The 104 Turkish searches
in the first example are the only native whole-match changes under
`RE_NO_SUB` here. The remaining differences from suppressed glibc number
1,380. Review these policies before enabling public matching. These
observations do not establish a general rule for all folded searches.

### Included Gnulib capabilities

In each mode, included Gnulib differs from glibc on 17,706 requests.
It rejects 16,640 additional symbol requests with `REG_ECOLLATE`.
For `^([^c])$` on `ch\nL·\né`, it misses 650 glibc matches and selects
the later `é` on 416 searches. The [variable-width bracket comparison](GNU-LOCALE-BRACKETS.md#how-a-bracket-consumes-input)
explains the different input widths. The GNU locale target remains glibc.

## Managed separators and coordinates

The managed replay checks ordinary byte and prepared string matches
with captures, plus asynchronous prepared byte and ordinary string
matches with captures suppressed. It translates source byte boundaries
to UTF-16 using strict UTF-8 decoding. Separate tests use the independent
[anchor model](../tests/Conformance/AnchorSearchCases.cs) and
[word assertion rules](../tests/Conformance/WordDomainCases.cs).

- Custom separators are NUL, U+2028, U+1F600 and `é`. The tests distinguish
  an exact separator from its case partner, preserve the word status of
  `é` and the space status of U+2028, and keep dot and negated lists
  independent of newline anchoring. The syntax mask still controls LF
  alternation in the pattern.
- A preserved `FF` byte cannot impersonate U+F00FF. The tests compare the
  actual private-use scalar, U+FFFD replacement and raw U+00FF with
  [opaque input](INPUT-DECODING.md#preserved-bytes-and-line-separators).
  These and the custom separators have managed expectations only.

## Reproduction

Use the [pinned build procedure](GNU-LOCALE-BRACKETS.md#reproduce-the-observations).
The wrapper checks all three sets of fixtures. The [replay script](../tools/GnuLocaleSelection/observe.sh)
checks the private locale categories, native symbols, syntax definitions
and runtime. The [request generator](../tools/GnuLocaleExecution/requests.awk)
encodes both fields as hex so the [runner](../tools/GnuLocaleSelection/oracle.c)
can pass explicit lengths. The output directory's `execution` subdirectory
retains the requests, raw transcripts and binary hashes.

In the [result table](../tools/GnuLocaleExecution/results.tsv), each digit
after the case ID represents one combination of flags. Bit 0 suppresses
the outer beginning, bit 1 suppresses the outer end and bit 2 enables
LF boundaries. The [collector](../tools/GnuLocaleExecution/collect.awk)
retains a forward result followed by an exact result for every boundary
in ascending order, separated by `|`. Each `M:` lists the whole span
followed by registers, `N` denotes a miss and `E:` records a diagnostic.
The [grouping step](../tools/GnuLocaleSelection/group.awk) combines identical
columns across languages and syntaxes. `*` means all and `!` excludes
the listed names.

```sh
dotnet test tests/Icod.Expressions.Tests.csproj -c Staging -f net10.0 \
  --filter FullyQualifiedName~GnuLocaleExecutionTests
```

The [test contract](../packaging/test-results.json) adds 161 outcomes
for a total of 16,444 per runtime across 52 subsets. Broader malformed
input, resource limits, cancellation and concurrent use remain in the
[release gates](LOCALE-SUPPORT-PLAN.md#independent-qualification-and-release-gates)
along with platform and package validation.
