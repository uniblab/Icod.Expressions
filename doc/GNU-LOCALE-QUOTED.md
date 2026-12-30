# GNU quoted letters under case folding

## Decision

Apply [A10](POSIX-GNU-CONFORMANCE-MATRIX.md) to the GNU locale provider
for `en_US.UTF-8`, `de_DE.UTF-8`, `tr_TR.UTF-8` and `cs_CZ.UTF-8`.
[GNU C.UTF-8](GNU-C-UTF8.md) uses the same policy. Its observations
are counted separately from the four-language tables below.
The syntax and original spelling determine whether a backslash introduces
an operator. Once the parser has recognized a literal, the matcher applies
the same locale-specific comparison as for an unquoted letter.

This preserves two useful properties. Quoting an ordinary letter cannot
make it unmatchable, and enabling case folding cannot turn a literal into
a character class. The existing [parser](../src/Internal/Parsing/Parser.cs)
and [GNU case comparison](../src/Internal/Gnu/LanguageCharacterClasses.cs)
implement this rule for all four [matching profiles](LOCALE-PROFILES.md).

## What the two native builds do

The examples use a single captured letter anchored at both ends, with
`RE_ICASE` enabled. Both pinned builds gave the same results.

| Pattern token | Configuration | Subject | Managed | glibc and included Gnulib |
| --- | --- | --- | --- | --- |
| `\q` | All | `q` or `Q` | Match | Miss |
| `\Q` | All | `q` or `Q` | Match | Match |
| `\w` | Awk and PosixAwk | `W` | Match as a literal | Miss |
| `\w` | Other eleven syntaxes | `_` | Match as a word character | Match as a word character |
| `\i` | Turkish | `i` or `İ` | Match | Match |
| `\i` | Other three locales | `i`, `I` or `ı` | Match | Miss |
| `\é` | All | `É` | Match | Match |
| `\ſ` (U+017F, long s) | GNU operators enabled | `!` or `_` | Miss | Match as `\S` |
| `\ſ` | GNU operators disabled | `!` or `_` | Miss | Miss |

The pinned [tokenizer](https://github.com/coreutils/gnulib/blob/fb7312fa8d3df29f0ca0678f669b9a5b88a078ec/lib/regcomp.c#L1770-L1850)
consults the [case-aware byte reader](https://github.com/coreutils/gnulib/blob/fb7312fa8d3df29f0ca0678f669b9a5b88a078ec/lib/regex_internal.c#L818-L846)
after a backslash. For an ASCII lowercase letter that stays one byte,
the parser can retain its original lowercase byte while the subject
contains the uppercase projection. Turkish `i` instead projects to the
two-byte `İ`. In the other direction, long s projects to the single byte
`S`, which the native parser can interpret as the nonspace operator.
The tests distinguish both width changes from ordinary multibyte pairs.

## Counts and boundaries

The [alphabet](../tools/GnuLocaleQuoted/letters.tsv) contains 69 letters,
including all 52 ASCII letters. Each row pairs every listed spelling with
every subject in the row. The `b`, `s` and `w` rows also include underscore,
exclamation mark and space as subjects. Plain and quoted spellings run
with case folding off and on. This yields 704 cases across 13 syntaxes
and four locales, or 36,608 requests per build and capture mode.

| Outcome per build and capture mode | Requests |
| --- | ---: |
| Both match with the same source spans | 19,623 |
| Both miss | 14,436 |
| Only managed matches an ordinary quoted lowercase letter | 2,405 |
| Only managed matches a disabled lowercase operator as a literal | 56 |
| Only native matches through the long s interpretation | 88 |
| **Total** | **36,608** |

The 88 additional native matches come from two subjects, eleven enabled
syntaxes and four locales. Every difference requires a backslash and
case folding. Suppression removes the register while preserving the
whole span. The two builds and two capture modes give **146,432 native
observations**. The earlier [C word domain](GNU-WORD-BOUNDARIES.md) and
[execution searches](GNU-LOCALE-EXECUTION.md) retain their own counts.

The [managed tests](../tests/Locales/GnuLocaleQuotedTests.cs) use explicit
uppercase pairs and operator rules independent of the engine tables.
They verify UTF-16 and UTF-8 spans and original values, prepared input,
and raw bytes for byte-sized subjects. Additional managed probes exercise
prefix retries, exact starts and references after a supplementary prefix,
with and without a finite work limit. Awk and PosixMinimalExtended keep
their literal-digit interpretation. Strict BRE and ERE reject the quoted
letters at the original backslash and accept the unquoted controls.
These directed probes do not add native observations.

## Reproduction

Follow the [pinned native build procedure](GNU-LOCALE-BRACKETS.md#reproduce-the-observations).
The wrapper runs [the selection oracle](../tools/GnuLocaleSelection/oracle.c)
in both builds. Its [replay script](../tools/GnuLocaleSelection/observe.sh)
accepts `--quoted` and retains the expanded cases, requests and eight
raw transcripts in the output directory. The [expander](../tools/GnuLocaleQuoted/expand.awk)
uses one-based letter and subject indices within each row. The final two
digits of each [result ID](../tools/GnuLocaleQuoted/results.tsv) indicate
quoting and folding, respectively. The four result columns record each
build with registers and with `RE_NO_SUB`.

```sh
dotnet test tests/Icod.Expressions.Tests.csproj -c Staging -f net10.0 \
  --filter FullyQualifiedName~GnuLocaleQuotedTests
```

The [test contract](../packaging/test-results.json) counts one inventory
check, 65 letter comparisons, 65 retry and reference checks, and eight
strict grammar controls. These 139 outcomes cover the listed alphabet
and contexts. New locales require their own comparison.
