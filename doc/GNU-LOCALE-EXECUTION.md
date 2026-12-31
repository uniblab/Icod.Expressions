# GNU execution flags and boundaries in named UTF-8 locales

The [execution tests](../tests/Locales/GnuLocaleExecutionTests.cs) exercise
`GnuRegularExpressionProvider.ForLocale` on `en_US.UTF-8`, `de_DE.UTF-8`,
`tr_TR.UTF-8` and `cs_CZ.UTF-8`. All thirteen [canonical syntax profiles](../tests/Gnu/canonical-profiles.json)
run against each locale, including aliases. This inventory covers the four
language profiles. [GNU C.UTF-8](GNU-C-UTF8.md) reuses the requests with
its own raw observations and expectations.

## Turkish leftmost selection

For case-insensitive literal line searches in `tr_TR.UTF-8`, managed GNU
matching keeps the earliest eligible source position at or after the
requested start. The complete subject supplies the line context.
`RequireMatchAtStart` tests only the requested position. Suppressing
captures leaves the selected span unchanged. This is an intentional
[compatibility deviation](POSIX-GNU-CONFORMANCE-MATRIX.md#accepted-policies-and-deviations).

The smallest example here uses `^i$` on the three bytes `0A 69 0A` with
`IgnoreCase` and `NewlineAnchors` enabled. It needs no group or reference.

| Search | Managed | glibc and included Gnulib, either capture mode |
| --- | --- | --- |
| Forward from byte 0 | [1, 2) | Miss |
| Exact at byte 0 | Miss | Miss |
| Exact at byte 1 | [1, 2) | [1, 2) |
| Forward from byte 1 | [1, 2) | [1, 2) |

The first LF supplies the beginning and the second supplies the end.
Starting one byte earlier still makes the same line eligible. The
managed rule preserves that fact even when Turkish uppercase projection
changes `i` from one byte to the two-byte `İ`. The returned source is
the original `i`. The builds agree with managed search on this subject
with folding off and in the three other locales.

The [independent line model](../tests/Locales/GnuLocaleLinePattern.cs)
scans the original scalars for ten literal pattern shapes. It applies
explicit uppercase mappings for `i`, `İ`, `ı` and `I`, treats the digit
as literal under Awk and PosixMinimalExtended, and checks the line
flags at the original boundaries. The model supplies managed expectations
for 21 cases with 107 boundaries and 89,024 requests per mode. The tests
separately compare the model to the first native exact success and
retain each native forward result, including misses.

These cases establish a policy for folded literal lines. They leave the
[initial empty-reference rule](GNU-BACKREFERENCE-CONTROL.md#unanchored-search-starts)
and strict POSIX capture selection unchanged. They do not identify the
cause of every native search difference.

## Native comparisons

The [72 cases](../tools/GnuLocaleExecution/cases.tsv) have 457 scalar
boundaries in total, including the end of each subject. At each boundary
we run both forward and exact searches, with newline anchoring off and on
and all four combinations of `not_bol` and `not_eol`. Each search keeps
the complete subject. A start inside a line or word retains the preceding
character as context.

Each build receives 457 × 2 × 2 × 4 × 13 × 4 = **380,224 requests** in
each capture mode. Ordinary registers and `RE_NO_SUB` on both glibc 2.41
and included Gnulib give **1,520,896 observations**. The original 54
cases contribute 1,257,984 and the 18 additional leftmost-search probes
contribute 262,912. This count includes
repeated compilation failures and is separate from the [bracket](GNU-LOCALE-BRACKETS.md)
and [selection](GNU-LOCALE-SELECTION.md) inventories.

| Ordinary glibc outcome | Matches | Misses | Rejected |
| --- | ---: | ---: | ---: |
| en_US.UTF-8 | 34,319 | 57,409 | 3,328 |
| de_DE.UTF-8 | 34,319 | 57,409 | 3,328 |
| tr_TR.UTF-8 | 34,164 | 57,564 | 3,328 |
| cs_CZ.UTF-8 | 34,742 | 60,314 | 0 |
| Total | 137,544 | 232,696 | 9,984 |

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
| Turkish forward search selects a later matching line | 208 | Return the earlier matching line. |
| Turkish forward search reports a miss despite an exact success | 400 | Return the first eligible match, retaining its original width. |

The first row follows the [quoted-literal policy](GNU-LOCALE-QUOTED.md)
for the four named profiles. The dedicated letter matrix counts its
own requests separately from these searches.
The two Turkish rows occur with case folding and newline anchoring enabled.
They account for every discrepancy between a native forward search with
registers and the first successful exact search in the glibc column.
Both builds show the same 608 skips, including 140 from the original
matrix. Counts include syntax aliases and repeated flag combinations.

- For `^(i)$` on `I\ni\nİ\nı`, a forward search from byte 0 or 1 returns
  [4, 6) in both native builds. An exact search at byte 2 succeeds at
  [2, 3). With `RE_NO_SUB` the forward result also becomes [2, 3).
  Managed matching returns [2, 3) in both modes. All thirteen names and
  all four outer line flag combinations exhibit the difference. Replacing
  the initial `I` with `😀` moves the first match to [5, 6) and the later
  one to [7, 9). The two subjects account for 104 later matches each.
- For `^(i)\1$` on `ii\niİ\niI\ni1`, Awk and PosixMinimalExtended treat
  the digit as a literal. With the outer end enabled, both native builds
  miss from every valid start before byte 10 in either capture mode.
  An exact search at byte 10 succeeds. Managed forward search returns
  [10, 12) with group 1 at [10, 11). This accounts for 36 misses.
- The other 364 misses occur on short subjects. Four probes covering
  `^i$`, `^(i)$`, `^İ$` and `^i` contribute 52 each. Adjacent LF adds
  104. The remaining 52 come from `^(i)\1$` on `\nii\n` with references
  enabled (44) and on `\ni1\n` with literal digits (8).

The tests check each native exception and its count. Managed suppression
keeps the ordinary match and omits the groups. Under `RE_NO_SUB` both
native builds return the earlier match for the 208 later selections.
The 400 misses persist. Together with the 1,344 quoted-literal cases,
that leaves 1,744 differences from suppressed glibc.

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
- Directed LF and NUL searches verify original whole and group values
  with a supplementary prefix, a nonzero start and unequal-width case
  partners. The ASCII example also runs in raw byte mode.
- A preserved `FF` byte cannot impersonate U+F00FF. The tests compare the
  actual private-use scalar, U+FFFD replacement and raw U+00FF with
  [opaque input](INPUT-DECODING.md#preserved-bytes-and-line-separators).
  These and the custom separators have managed expectations only.

## Reproduction

Use the [pinned build procedure](GNU-LOCALE-BRACKETS.md#reproduce-the-observations).
The wrapper checks the bracket, selection, execution and quoted-letter
fixtures. The [replay script](../tools/GnuLocaleSelection/observe.sh)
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

The [test contract](../packaging/test-results.json) requires 266 execution
outcomes, including 65 leftmost-search tests across all five UTF-8 profiles. The separate
[managed input tests](LOCALE-INPUT.md) check malformed bytes at word
and line boundaries. The [operation tests](LOCALE-OPERATIONS.md) cover
resource limits, cancellation and concurrent reuse across the same
profiles. Platform and package validation remain
[release gates](LOCALE-SUPPORT-PLAN.md#independent-qualification-and-release-gates).
