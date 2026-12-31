# Choosing a dialect

Start with the source of the expression. A configuration file that promises
POSIX ERE and a tool that promises GNU Egrep can accept similar patterns
but return different captures. Keep the **provider, options and locale**
together with a saved pattern. Set byte decoding on the search itself.

## 1. Select a provider

| Promise made to the caller | Provider | Compile options | Default character policy |
| --- | --- | --- | --- |
| POSIX.1-2024 basic | `Icod.Expressions.Bre.Provider` | `PosixRegularExpressionOptions` | C |
| POSIX.1-2024 extended | `Icod.Expressions.Ere.Provider` | `PosixRegularExpressionOptions` | C |
| Named GNU configuration or a combination of GNU controls | `Icod.Expressions.Gnu.GnuRegularExpressionProvider` | `GnuRegexOptions` | C |
| Extracted GNU Basic, Extended or Emacs compatibility | [Original GNU classes](COMPATIBILITY.md#existing-provider-names) | `RegularExpressionOptions` | Current .NET culture |

The strict and canonical providers have shared `Default` instances.
The original GNU providers capture the current culture when `Default` is
read. For strict matching, accept an `IPosixRegularExpressionProvider`
to choose the grammar once. All providers return `ICompiledRegularExpression`
and the same [result types](MATCHING.md).

## 2. Read the pattern as the engine sees it

Examples in this section are regex text. In C#, the verbatim literal
`@"\(ab\)\1"` and the regular literal `"\\(ab\\)\\1"` pass the same
eight characters to the BRE parser.

| Intent | Strict BRE | Strict ERE |
| --- | --- | --- |
| Capture `ab` | `\(ab\)` | `(ab)` |
| Zero or more | `a*` | `a*` |
| One or more | `aa*` or `a\{1,\}` | `a+` |
| Zero or one | `a\{0,1\}` | `a?` |
| Between two and four | `a\{2,4\}` | `a{2,4}` |
| Repeat the text of group 1 | `\(ab\)\1` | Numeric references are rejected |
| Alternatives | No alternation operator | `cat\|dog` |
| Shortest positive repetition | No shortest modifier | `a+?` |
| Decimal digit under C | `[[:digit:]]` | `[[:digit:]]` |

The [repeated word example](HOWTO-RECORDS.md#check-a-repeated-word) shows
how the same validation rule behaves in strict and GNU BRE and ERE.

Strict BRE assigns literal meanings to escaped plus, question mark and bar.
GNU Basic configurations can give those escapes operator meanings. A bare
plus matches a literal plus in strict BRE. Strict ERE accepts `a+` and uses
`a\+` for the literal plus.

Strict BRE recognizes anchors in their designated contexts, including
supported group edges. Strict ERE treats unescaped `^` and `$` outside
brackets as anchors throughout. Thus `a^b` can match the three literal
characters in BRE. In ERE the middle assertion cannot hold between those
ordinary letters. For a literal caret in that ERE, use `a\^b`.

Interval bounds run through 32,767. Validate with the chosen provider.
The [grammar](POSIX-GRAMMAR.md) and [diagnostic](POSIX-DIAGNOSTICS.md)
records distinguish required errors from managed decisions about
unspecified syntax. A successful compile in another dialect is a poor
substitute for validation.

## 3. Predict selection and capture results

The matcher tries eligible starts in order. At the first successful start,
the usual rule selects the longest eligible whole span. For example, the
first successful branch in `a|aa` on `aa` can consume one letter, yet
strict ERE returns both.

| Pattern on `aaa` | Strict ERE result | Reason |
| --- | --- | --- |
| `a+` | `aaa` | Longest positive repetition |
| `a+?` | `a` | Shortest eligible positive repetition |
| `a+?a$` | `aaa` | The remaining pattern must finish at the end |
| `a+` with `Minimal = true` | `a` | Plain repetitions default to shortest |
| `a+?` with `Minimal = true` | `aaa` | The modifier inverts that default |

`Minimal` affects only strict ERE. The GNU profile names containing
`Minimal` identify restricted syntax. They do not set the strict ERE
option. Try [extracting a delimited field](../samples/README.md#choose-the-end-of-a-field).
For nested cases, consult [mixed repetitions](POSIX-SHORTEST.md#mixed-repetitions).

Equal whole matches can have different group assignments. On `aaa`,
strict ERE `(a|aa)(a*)` captures `aa` and `a`. GNU `PosixExtended`
captures `a` and `aa`. Compare the [executable example](../samples/README.md#compare-capture-selection).
With repeated groups, a nested group can be absent in the final participating
parent even if it matched earlier. [Strict capture ordering](POSIX-CAPTURES.md)
and [GNU complete spans](GNU-CAPTURE-RESULTS.md#complete-span-normalization)
describe the selection rules.

## 4. Choose a GNU configuration

Pass an entry from `GnuRegexProfiles` to `Compile` or `CompileAsync`.
Omitting the options selects `PosixBasic`. The following table highlights
decisions that commonly affect a port. The [profile inventory](GNU-PREDEFINED-PROFILES.md)
and [bit matrix](GNU-SYNTAX-BIT-MATRIX.md) give the complete compositions.

| Profile names | Distinguishing behavior |
| --- | --- |
| `PosixBasic`, `Ed`, `Sed` | Escaped grouping, interval braces and plus/question operators. The last two names are aliases. |
| `PosixMinimalBasic` | Limited operators and a different repetition policy |
| `PosixExtended` | Bare groups, alternatives and intervals with GNU numeric references |
| `PosixMinimalExtended` | Numeric references disabled and different operator contexts |
| `Grep` | Basic spelling, pattern LF alternatives and dot matching NUL |
| `Egrep`, `PosixEgrep` | Extended spelling, pattern LF alternatives and ordinary fallback for malformed intervals. Both names select the same configuration. |
| `Awk` | Bare groups and alternatives, bracket quoting, intervals and numeric references disabled |
| `GnuAwk` | Bracket quoting, NUL matching and malformed-interval fallback |
| `PosixAwk` | Bracket quoting, GNU operators disabled and malformed-interval fallback |
| `Emacs` | Escaped grouping and intervals, dot excludes newline |

For a customized syntax, start with the closest profile and make the changes
visible with `with`. For example, `GnuRegexProfiles.PosixExtended with { DisableBackReferences = true }`
makes an escaped digit a literal digit. This changes validation as well as matching.
With references enabled, a group closed only in a sibling alternative cannot
supply a reference inside another branch. See [backreference scope](GNU-BACKREFERENCE-CONTROL.md#backreferences-across-alternatives).

## 5. Separate the pattern from its input lines

| Desired effect | Strict POSIX | Canonical GNU |
| --- | --- | --- |
| Use LF in the **pattern** to separate alternatives | No special LF alternation | `NewlineIsAlternation` |
| Recognize internal line boundaries for `^` and `$` | `NewLineSensitive` | `NewlineAnchors` |
| Keep dot from consuming a line separator | `NewLineSensitive` | `DotMatchesNewline = false` |
| Keep negated brackets from consuming a line separator | `NewLineSensitive` | `NegatedBracketExcludesNewline` |
| Change the input separator | Fixed LF | `LineSeparator` takes a `Rune` |

A search starting partway through a line retains the text before the
requested offset. Use the [execution flags](POSIX-EXECUTION.md) to suppress
outer boundaries. Record splitting, stripping CR from CRLF and advancing
after an empty match are application decisions. See [filter complete lines](HOWTO-RECORDS.md#filter-complete-lines)
for a buffer with an incomplete record at each end.

## 6. Select character behavior

`[[:alpha:]]` is a named class, `[[.ch.]]` names a collating element,
and `[[=a=]]` asks for an equivalence class. The inner delimiters occur
**inside** a bracket expression. `[ch]` instead accepts either letter.

C uses ASCII classes. Strict C.UTF-8 supplies wider classes with symmetric
case families and scalar ordering. [GNU C.UTF-8](GNU-C-UTF8.md) uses
directed uppercase comparison. A multibyte literal like `[é]` works, while
range endpoints must project to single ASCII bytes and names must also
exclude NUL. The four [language profiles](LOCALE-PROFILES.md) have their
own collation data, including multi-scalar elements. None of these choices
silently normalizes the subject.

For the supported boundary of each construct see the [conformance
matrix](POSIX-GNU-CONFORMANCE-MATRIX.md) and [topic index](README.md).
