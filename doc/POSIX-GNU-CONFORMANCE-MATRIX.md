# POSIX/GNU BRE/ERE conformance matrix

[1.0.1](1.0.1-RELEASE.md) preserves the [1.0.0](1.0.0-RELEASE.md) contract
for strict POSIX basic and extended regular expressions and the canonical
GNU configurations. It covers six built-in locale profiles on .NET 8, 9
and 10. The current
[test contract](../packaging/test-results.json) requires at least
**17,967 outcomes per runtime across 65 required subsets**.

Start with the [feature matrix](#implemented-feature-matrix) to choose a
grammar. Check the [locale rules](#locale-and-collation-rules) before
porting brackets or case-insensitive patterns. The [accepted differences](#accepted-policies-and-deviations)
explain results that vary between implementations. The [evidence inventory](#qualification-boundaries-and-inventory)
separates managed tests, native comparisons and package checks.

## Status vocabulary

| Status | Meaning |
| --- | --- |
| Implemented | The named provider supports the behavior within the stated domain. |
| Accepted policy or deviation | The library follows an explicit rule where a standard permits a choice or native results differ. |
| Unsupported | Outside the shipped language, locale or input contract. |
| Deferred | Deliberately left for a future decision. |
| Qualification boundary | The linked evidence covers specific patterns, inputs, revisions and platforms. |

## Supported targets

| Entry point | Language and defaults | Reference |
| --- | --- | --- |
| `Icod.Expressions.Bre.Provider.Default` | Strict POSIX.1-2024 Issue 8 BRE, C locale | [BRE contract](POSIX-BRE-CONTRACT.md) |
| `Icod.Expressions.Ere.Provider.Default` | Strict Issue 8 ERE, C locale, longest repetitions by default | [ERE contract](POSIX-ERE-CONTRACT.md) |
| `Icod.Expressions.Gnu.GnuRegularExpressionProvider.Default` | GNU syntax, `GnuRegexProfiles.PosixBasic` and C by default | [GNU contract](GNU-REGEX-CONTRACT.md) |
| Original GNU Basic, Extended and Emacs providers | Compatibility defaults, including the .NET culture captured when reading `Default` | [Original providers](COMPATIBILITY.md#existing-provider-names) |

The original [long strict provider names](POSIX-PROVIDERS.md#compatibility)
delegate to the same strict implementations. Strict fixtures distinguish
required results, invalid constructs, undefined syntax, unspecified choices
and managed policies. The POSIX expectation stands independently of any
host observation.

GNU composition is pinned to Gnulib `fb7312fa8d3df29f0ca0678f669b9a5b88a078ec`.
The [13 names](../tests/Gnu/canonical-profiles.json) represent **10 distinct
syntax masks**. `Ed` and `Sed` alias `PosixBasic`, and `PosixEgrep` aliases
`Egrep`. Each name is checked separately. `PosixBasic` and `PosixExtended`
select GNU rules. The [bit matrix](GNU-SYNTAX-BIT-MATRIX.md) maps all 23
required semantic controls to `GnuRegexOptions`.

## Implemented feature matrix

Read the GNU column with the [selected profile](GNU-PREDEFINED-PROFILES.md).
Examples show pattern text as received by the parser. The [dialect guide](DIALECTS.md)
also covers C# string escaping.

| Feature | Strict BRE | Strict ERE | Canonical GNU |
| --- | --- | --- | --- |
| [Groups and alternatives](POSIX-GRAMMAR.md) | `\(ab\)` captures. No alternation operator. | `(ab)` captures. A bare vertical bar separates alternatives. | [Group delimiters](GNU-GROUP-PARENTHESES.md) and [alternative separators](GNU-ALTERNATION-BARS.md) depend on the profile. |
| [Duplication and intervals](POSIX-DIAGNOSTICS.md) | `a*` and `a\{2,4\}`. Escaped plus and question mark are literal. | `a*`, `a+`, `a?` and `a{2,4}`. | [Controls](GNU-REPETITION-CONTEXTS.md) govern spelling, disabled operators, malformed intervals and leading or adjacent repetitions. |
| [Shortest repetitions](POSIX-SHORTEST.md) | No shortest modifier. `Minimal` has no effect. | `*?`, `+?`, `??` and an interval followed by `?` invert the default. `Minimal` reverses that default. | Names containing `Minimal` select restricted syntax. [Strict ERE modifiers](../samples/README.md#choose-the-end-of-a-field) do not apply. |
| [Numeric backreferences](HOWTO-RECORDS.md#check-a-repeated-word) | `\1` through `\9` refer to closed groups numbered by opening order. | Rejects numeric references with `InvalidBackReference`. | Eleven names enable [references](GNU-BACKREFERENCE-CONTROL.md) with branch and scope checks. `Awk` and `PosixMinimalExtended` treat the escaped digit literally. |
| [Whole match and captures](POSIX-CAPTURES.md) | Earliest start, longest eligible whole match, then strict subexpression priority and final-parent scope. | Same priority subject to the [shortest repetition rules](POSIX-SHORTEST.md#mixed-repetitions). | Earliest start and longest whole span, then [GNU capture selection](GNU-PROFILE-CAPTURES.md). A repeated group's final value can differ from the span used by a reference. |
| [Anchors and lines](POSIX-EXECUTION.md) | Contextual `^` and `$`, including supported group edges. `NewLineSensitive` enables LF boundaries and excludes LF from dot and negated lists. | Unescaped anchors outside lists apply throughout. Same LF policy as BRE. | [Anchor contexts](GNU-CONTEXT-INDEPENDENT-ANCHORS.md), pattern LF alternatives, newline anchors, dot and negated-list behavior have independent controls. |
| [GNU escapes](GNU-WORD-BOUNDARIES.md) | GNU word, space and whole-subject operators are unavailable. | Same as strict BRE. | Word and space classes, word edges and whole-subject assertions, with [literal behavior when disabled](GNU-OPERATOR-CONTROL.md). |
| [Bracket expressions](POSIX-BRACKETS.md) | Lists, negation, classes, ranges, collating symbols and equivalence classes. | Shares the strict BRE bracket rules. | [Class recognition](GNU-CHARACTER-CLASS-RECOGNITION.md), [quoting](GNU-BRACKET-QUOTING.md) and empty-range policy are configurable. |

The interval limit is 32,767. For a concrete capture difference, `(a|aa)(a*)`
on `aaa` consumes all three letters under both strict ERE and GNU
`PosixExtended`. Strict ERE returns `aa` and `a`. GNU returns `a` and `aa`.
[Run the comparison](../samples/README.md#compare-capture-selection).

## Locale and collation rules

Choose the locale when compiling. Strict options accept `Locale.C` and
`Locale.CUtf8`, or an explicit `LocaleProfile`. For GNU use
`GnuRegularExpressionProvider.ForLocale(profile)`. The same six current
profiles are available to both strict providers and every named GNU
configuration. Choose byte decoding separately at search or preparation time.

| Profile | Strict BRE and ERE | GNU |
| --- | --- | --- |
| [C](POSIX-C-LOCALE.md) | ASCII classes and case pairs, ordinal ranges with case closure, single-scalar names. | Invariant C. [All 127 non-NUL ASCII names](COLLATING-NAME-QUALIFICATION.md) are checked as symbols and equivalence classes against every raw byte. |
| [C.UTF-8](POSIX-C-UTF8.md) | Symmetric simple-case families, scalar-order ranges and single-scalar names. `[[:combining:]]` is valid. | [Directed uppercase comparison](GNU-C-UTF8.md) and the twelve standard classes. Multibyte literals work. Names must project to non-NUL ASCII and range endpoints to ASCII bytes, including NUL. |
| `en_US.UTF-8`, `de_DE.UTF-8`, `tr_TR.UTF-8`, `cs_CZ.UTF-8` | [Pinned language tables](LOCALE-MATCHING.md), symmetric case families, original interval then case closure. Positive lists can offer one, two or three scalars. Negated lists consume one unit. | [GNU bracket rules](GNU-LOCALE-BRACKETS.md) use directed uppercase mappings and separate single-byte and complex matches. Equivalence includes both primary weights and rule index. |

For example, in C.UTF-8 a folded `k` matches `K` under strict matching and
misses under GNU. In Czech, `[[.ch.]]` can consume both letters. On `ch`,
`^[^c]$` fails under strict matching and succeeds under GNU. Turkish
`i` pairs with `İ`. See [saved case rules](../samples/README.md#keep-a-locale-with-a-saved-rule)
and [declared elements](LOCALE-COLLATION.md). The tables ship with the
library. Their [profile IDs](LOCALE-PROFILES.md#catalog-and-identity)
identify the data and policy revisions.

## Shared input and result contracts

| Area | Behavior and limits |
| --- | --- |
| [Strings and bytes](MATCHING.md#2-choose-units-and-ownership) | Strings report UTF-16 indices. Raw mode consumes individual bytes. UTF-8 reports original byte spans. Ordinary byte results slice caller memory. [Malformed UTF-8](LOCALE-INPUT.md) defaults to `PreserveBytes`. `Replace` and `Throw` are explicit alternatives. |
| [Prepared inputs](MATCHING.md#repeated-searches) | `RegularExpressionPreparedStringInput` retains the immutable string. `RegularExpressionPreparedByteInput` owns a snapshot. Built-in expressions reuse decoded units and original offsets across searches. |
| [Search starts](ANCHOR-SEARCH-QUALIFICATION.md) | `StartIndex` and `StartByteOffset` preserve full-subject context. `RequireMatchAtStart` rules out later starts. An offset inside a decoded scalar produces a diagnostic. `NotBeginningOfLine` and `NotEndOfLine` suppress only the outer boundaries. |
| [Captures](MATCHING.md#5-distinguish-a-missing-group-from-an-empty-one) | The whole match is separate from group 1 at `Captures[0]`. A participating empty group has a valid offset. An absent group has offset −1. [Suppression](../samples/README.md#use-a-backreference-without-returning-groups) keeps the whole match, compiled group count and internal reference state. |
| [Diagnostics](MATCHING.md#7-diagnose-a-failure) | Compile diagnostics use UTF-16 pattern positions. Strict patterns reject NUL and malformed UTF-16. GNU permits embedded NUL under its [byte-domain policy](BYTE-DOMAIN-QUALIFICATION.md). A completed miss has `IsSuccess` true and `IsMatch` false. A work-limit failure has `IsSuccess` false. |
| [Work and cancellation](LOCALE-OPERATIONS.md) | A finite budget spans all retries in one search. [Strict matching](POSIX-WORK-LIMITS.md) charges each attempted start. GNU has no separate start charge for a failed literal. Both support nesting limits, cancellation and reusable compiled expressions. Async calls can run inline. |

## Accepted policies and deviations

Each ID identifies a deliberate choice. Where two outcomes differ, the
tests check the managed result and the original native observation
independently. A passing comparison can therefore include a known difference.

| ID | Question | Managed behavior and evidence |
| --- | --- | --- |
| A1 | Strict or GNU spelling? | Strict BRE gives escaped plus, question mark and vertical bar literal meanings. Strict ERE rejects numeric references. GNU follows the [selected profile](DIALECTS.md#4-choose-a-gnu-configuration). |
| A2 | Which invalid or unspecified constructs fail? | Strict providers reject empty expressions and alternatives, unsupported ordinary escapes, malformed lists or intervals, chained and class range endpoints, and selected reversed or equivalence ranges. [Diagnostics](POSIX-DIAGNOSTICS.md) and [bracket classifications](POSIX-BRACKETS.md) specify precedence, codes and offsets. |
| A3 | Can anchors apply inside BRE groups? | Strict BRE permits anchors at [subexpression boundaries](POSIX-BRE-CONTRACT.md#anchor-rules). |
| A4 | Does a middle caret assert a boundary? | [Strict ERE](POSIX-ERE-CONTRACT.md#context-independent-anchors) treats it as an anchor outside lists. The legacy GNU Extended provider retains literal contexts. Canonical GNU uses its [anchor setting](GNU-CONTEXT-INDEPENDENT-ANCHORS.md). |
| A5 | When does strict matching differ from glibc? | Strict matching keeps [subpattern priority and final-parent scope](POSIX-CAPTURES.md). C-locale ranges use [case closure](POSIX-CASE-FOLDING.md) on the original interval. |
| A6 | How do nested shortest and greedy repetitions compete? | Strict ERE applies the [mixed repetition policy](POSIX-SHORTEST.md#mixed-repetitions), including chronological occurrence order and modifier inversion. Managed policy cases are separate from native shortest fixtures. |
| A7 | What does capture suppression hide? | [POSIX](POSIX-CAPTURE-RESULTS.md) and [GNU](GNU-CAPTURE-RESULTS.md) suppress numbered results while retaining whole-match data and internal state. Native `REG_NOSUB` leaves the caller's registers untouched in the portable probes. |
| A8 | Can `RE_NO_SUB` change acceptance? | Managed suppression preserves acceptance and whole-match selection. For GNU `PosixExtended` with `(a*){2}\1` on `aaa`, managed matching misses in both modes. The [native suppressed search](GNU-PROFILE-CAPTURES.md#independent-result-contracts) returns an empty match. |
| A9 | What happens to incomplete or reversed registers? | Managed captures use [complete source spans](GNU-CAPTURE-RESULTS.md#complete-span-normalization). In the [repeated-group searches](#gnu-c-locale-comparisons), 542 raw arrays need separate expectations. A missing endpoint is never filled in by clamping. |
| A10 | Does folding change a quoted letter into an operator? | Parse the original spelling, then fold literals. The [C word domain](GNU-WORD-BOUNDARIES.md#pinned-quoted-lowercase-case-folding-difference) records 2,108 differences. The [four languages](GNU-LOCALE-QUOTED.md) and [C.UTF-8](GNU-C-UTF8.md) preserve quoted long s as a literal. |
| A11 | Which strict C.UTF-8 case and collation rules apply? | Use fixed glibc 2.41 data, symmetric and transitive simple-case families, scalar order and single-scalar names. [Host observations](POSIX-C-UTF8.md#evidence-and-reproduction) separately classify case, class, selection and collation differences. |
| A12 | How are high bytes and malformed encodings treated? | C-profile scalars beyond the portable ASCII domain follow [managed policy](POSIX-CASE-FOLDING.md#supported-locale-boundary). Raw bytes represent U+0000 through U+00FF. A [preserved malformed byte](INPUT-DECODING.md#preserved-bytes-and-line-separators) cannot impersonate a valid private-use scalar or line separator. |
| A13 | Can a GNU line separator differ from LF? | [Custom separators](GNU-LOCALE-EXECUTION.md#managed-separators-and-coordinates), including NUL and supplementary scalars, are a managed extension. Pattern LF alternation is independent of input line boundaries. |
| A14 | Which Turkish line wins after folding? | Take the earliest eligible match even if a native forward search misses it or returns a later line. [The four-language execution matrix](GNU-LOCALE-EXECUTION.md#turkish-leftmost-selection) records 400 misses and 208 later-line choices in ordinary Turkish searches. |
| A15 | Which native build defines GNU locale collation? | Follow the glibc 2.41 GNU API for [language-profile brackets](GNU-LOCALE-BRACKETS.md#which-implementation-defines-the-result) and [C.UTF-8 endpoints](GNU-C-UTF8.md#native-evidence). For instance, `[À-ÿ]` in C.UTF-8 is rejected even though included Gnulib matches `é`. The fixtures keep both columns. |

## Unsupported and deferred features

| Area | Status | Boundary |
| --- | --- | --- |
| Locales outside the fixed catalog, arbitrary codesets and mixed categories | Unsupported | Use a [versioned profile](LOCALE-PROFILES.md). The previous `c-utf8-v1` remains strict-only. The four earlier `scalar-v1` IDs support character queries only. |
| Normalization, grapheme-based atoms and multi-character case expansion | Unsupported | A simple case mapping never expands one unit into several. Only declared collating elements can give a bracket a multi-scalar span. |
| GNU `RE_NO_POSIX_BACKTRACKING` first-success selection | Deferred | None of the thirteen canonical names requires it. There is no public switch. |
| Native `regex_t` ABI, global syntax state and internal bits | Outside the managed API | C layout, allocators, fastmaps, `RE_DEBUG` and `RE_CARET_ANCHORS_HERE` are [native mechanisms](GNU-SYNTAX-BIT-MATRIX.md). |
| Whole utilities and PCRE | Outside the BRE/ERE scope | Callers own [record splitting, iteration and replacement](HOWTO-RECORDS.md). PCRE development lives in [Icod.Expressions.Pcre](https://github.com/uniblab/Icod.Expressions.Pcre). |

## Qualification boundaries and inventory

A managed outcome is one reported test result on one runtime. A native
observation is one result from the indicated comparison, including a
compilation error or miss. Counts include aliases and repeated requests
where the runner exercises them. A generated comparison inside a test,
a package check and a runnable example each have a separate scope.

### Managed tests

The [current contract](../packaging/test-results.json) divides the tests
into the following disjoint sets. The [test inventory](../tests/README.md#current-test-requirements)
describes the individual suites.

| Test area | Subsets | Outcomes per runtime | What the counts include |
| --- | ---: | ---: | --- |
| [Frozen extraction](EXTRACTION-READINESS.md) | 1 | 214 | Original GNU and consumer expectations |
| [Strict POSIX](POSIX-PROVIDERS.md) | 14 | 2,590 | The `posix-` subsets, including C and strict C.UTF-8 |
| [GNU syntax and selection](GNU-REGEX-CONTRACT.md) | 22 | 8,157 | The `gnu-` subsets apart from the locale rows below, including [repeated captures](GNU-PROFILE-CAPTURES.md) |
| [Locale profiles](LOCALE-PROFILES.md) | 12 | 1,642 | `locale-`, `gnu-locale-` and `gnu-c-utf8`, including [input](LOCALE-INPUT.md), [operations](LOCALE-OPERATIONS.md) and [provider combinations](../tests/Locales/LocaleProviderTests.cs) |
| Generated input and syntax comparisons | 5 | 4,835 | [Bytes](BYTE-DOMAIN-QUALIFICATION.md), [words](GNU-WORD-BOUNDARIES.md), [anchors](ANCHOR-SEARCH-QUALIFICATION.md), [brackets](BRACKET-DOMAIN-QUALIFICATION.md) and [collating names](COLLATING-NAME-QUALIFICATION.md) |
| Shared engine and regressions | 11 | 529 | Prefixes, [required literals and anchors](REQUIRED-LITERAL-SEARCH.md), [leading brackets](LEADING-BRACKET-SEARCH.md), [decoding](INPUT-DECODING.md), [prepared strings](../tests/InputDecoding/PreparedStringInputTests.cs), decoded units, capture history, complete spans and [repetition storage](REPETITION-STORAGE.md) |

The [original C/C.UTF-8 milestone](https://github.com/uniblab/Icod.Expressions/blob/29ab10fcc9e95bbc3ab72fe3bc580910dca4648e/packaging/test-results.json)
had 15,969 outcomes in 45 subsets. The 17 additions through [#511](https://github.com/uniblab/Icod.Expressions/blob/fbc2e29669153ec336b59a155f905dd4ac23827f/packaging/test-results.json) account
for 1,838 outcomes. They cover the twelve locale subsets above, two
search and storage improvements, two GNU repeated-group subsets and
prepared strings. The subsequent [anchored search regressions](../tests/Regression/AnchoredSearchTests.cs)
add 60 outcomes in one shared-engine subset. They check [fixed start and
suffix conditions](REQUIRED-LITERAL-SEARCH.md#anchored-searches) against
captures, execution flags, source offsets and work limits. A further 64
[leading bracket cases](../tests/Regression/LeadingBracketSearchTests.cs)
check skipped starts, alternative and optional paths, repeated groups,
opaque bytes and locale-specific membership. The 36
[compact decoding cases](../tests/InputDecoding/CompactDecodingTests.cs)
cover source offsets, first wide units, capture spans and allocation bounds.

### Strict POSIX comparisons

The [nine classified corpora](../tests/Conformance) contain 1,011 rows.
The native paths differ by host and feature.

| Scope | Evidence | Boundary |
| --- | --- | --- |
| Linux C locale | [Seven corpora](POSIX-CONFORMANCE.md) with 766 rows | 40 anchors, 49 captures, 135 brackets, 127 grammar cases, 189 diagnostics, 128 execution cases and 98 case-folding cases |
| C capture results | [104 rows](POSIX-CAPTURE-RESULTS.md) on Linux and both macOS architectures | 52 pairs check ordinary and `REG_NOSUB` calls. Ordinary mirrors supply whole spans. |
| Issue 8 shortest | [141 rows](POSIX-SHORTEST.md#corpus-and-scope), including 57 selected native comparisons on both macOS architectures | The native subset excludes managed-policy rows. The managed suite runs on all platforms. |
| C high bytes | [9,728 glibc observations](POSIX-CASE-FOLDING.md#supported-locale-boundary) | Separate from the nine corpora and the portable ASCII checks |
| Strict C.UTF-8 | [100 whole-match and 26 capture observations](POSIX-C-UTF8.md#evidence-and-reproduction) | The two comparisons retain 28 and 6 classified differences respectively. |
| Four language profiles | [58,968 managed selection decisions](LOCALE-QUALIFICATION.md#independent-selection-matrix) | An independent enumeration checks ambiguous widths, references, captures and shortest choices across five execution paths. |

The [C-locale generator](POSIX-C-LOCALE.md#reproduce-the-checks) also
checks ASCII sets and two-group partitions. Normal CI runs a compact
selection. The release package job checks all non-NUL ASCII range
endpoints, including 8,323,072 range membership comparisons and 248,832
two-group searches per runtime. These are generated checks.

### GNU C-locale comparisons

The [pinned runner](../tools/GnuNewlineConformance/run-pinned.sh) uses
Gnulib's included regex implementation, explicit byte lengths and LF
for native line boundaries. Thirteen profile composition checks and the
[frozen extraction oracle](../tools/GnulibRegexOracle/run.sh) are separate.

| Runner category | Native observations | Derivation or evidence |
| --- | ---: | --- |
| [Nineteen fixture corpora](../tests/Gnu) | 6,474 | Includes 702 canonical profile cases |
| [Supplemental profile probes](GNU-PREDEFINED-PROFILES.md) | 460,406 | Repeated captures, complete spans, interval and backreference searches |
| [Cross-profile captures](GNU-PROFILE-CAPTURES.md) | 28,746 | 498 explicit observations and 28,248 searches |
| [Raw bytes](BYTE-DOMAIN-QUALIFICATION.md) | 437,248 | Includes all 256 byte values |
| [Words and quoted literals](GNU-WORD-BOUNDARIES.md) | 665,600 | Includes the 2,108 differences in A10 |
| [Anchors and flags](ANCHOR-SEARCH-QUALIFICATION.md) | 605,696 | Forward and exact starts |
| [Bracket domain](BRACKET-DOMAIN-QUALIFICATION.md) | 776,384 | 776,192 byte results and 192 compile diagnostics |
| [Collating and equivalence names](COLLATING-NAME-QUALIFICATION.md) | 6,762,496 | All 127 non-NUL ASCII names |
| [Repeated-group supplement](GNU-PROFILE-CAPTURES.md#repeated-group-searches) | 192,841 | 55 profile cases and 192,786 generated searches |
| **Current total** | **9,935,891** | Original 9,743,050 plus the repeated-group supplement |

All 192,786 generated `PosixExtended` searches agree on acceptance and
both whole-match boundaries. Of those, 192,244 also agree directly on all
numbered registers. For the other 542, the comparison runner checks the
[raw incomplete register arrays](../tests/Gnu/GnuIncompleteRegisterCases.cs)
and the independently specified managed spans under A9. These cases are
already in the search count.

### GNU UTF-8 comparisons

The [reference procedure](GNU-LOCALE-BRACKETS.md#reproduce-the-observations)
calls the GNU API on both glibc 2.41 and the pinned included Gnulib build.
Each cell below counts both builds. The language column combines English,
German, Turkish and Czech. These recorded observations are separate from
the C-locale runner.

| Comparison | C.UTF-8 | Four language profiles | Counting rule |
| --- | ---: | ---: | --- |
| [Brackets and declared elements](GNU-LOCALE-BRACKETS.md#evidence-and-counts) | 5,408 | 35,000 | 2,704 requests per build for C.UTF-8. The four languages use 7,072 bracket requests and 10,428 element probes per build. |
| [Capture selection](GNU-LOCALE-SELECTION.md) | 260,104 | 1,040,416 | 65,026 requests per locale, build and capture mode |
| [Execution and boundaries](GNU-LOCALE-EXECUTION.md) | 380,224 | 1,520,896 | 95,056 requests per locale, build and capture mode |
| [Quoted letters](GNU-LOCALE-QUOTED.md) | 36,608 | 146,432 | 9,152 requests per locale, build and capture mode |
| **Recorded observations** | **682,344** | **2,742,744** | Brackets use ordinary registers. The other rows include both ordinary and suppressed searches. |

The [C.UTF-8 fixtures](GNU-C-UTF8.md#native-evidence) retain 104 differences
between builds on multibyte range endpoints. In the four-language bracket
matrix the builds differ on 2,276 of 7,072 requests. Included Gnulib also
rejects the 10,428 explicit element probes that glibc accepts. A15 explains
the chosen target. The [native data inventory](LOCALE-DATA-INVENTORY.md)
includes earlier probes repeated here. Adding those again would double-count
observations.

## Reproduction and release checks

| Check | How to reproduce | When it runs |
| --- | --- | --- |
| Managed outcomes and extraction | [Build and test](BUILD-AND-TEST.md), [test contract](../packaging/test-results.json), [44-case baseline](Icod.Expressions-A04-Parity-Baseline.jsonl) | .NET 8, 9 and 10 on Linux, Windows and macOS, x64 and ARM64 |
| POSIX host comparisons | `sh tools/PosixConformance/run.sh` and [shortest runner](../tools/PosixConformance/run-shortest.sh) | Linux x64 for glibc, both macOS jobs for shortest cases. All three check capture results. |
| GNU C locale | `sh tools/GnuNewlineConformance/run-pinned.sh` | [Dedicated Ubuntu 24.04 job](CI-GNULIB-ORACLE-HOST.md) |
| GNU UTF-8 | [Regenerate both columns](GNU-LOCALE-BRACKETS.md#reproduce-the-observations) using the pinned sources and locale identities | Maintainer comparison. Normal CI checks the committed expectations. |
| Package and API | [Package verification](LOCALE-PACKAGE.md), [public declarations](Icod.Expressions-Public-API.txt) and [restored consumer](../samples/PackageSmoke/README.md) | Each host restores the candidate on all three runtimes. Linux x64 also checks API and XML documentation against each assembly and runs the [examples](../samples/README.md). |

Ambiguous repetitions and backreferences can still require exponential
work. [Storage improvements](REPETITION-STORAGE.md) and [search shortcuts](REQUIRED-LITERAL-SEARCH.md)
apply to specific paths. A finite work limit gives neither a deadline
nor a heap bound. Decoding and preparation occur outside that budget.

For the reviewed package surface see the [1.0 audit](BRE-ERE-1.0-AUDIT.md).
Use the [CI policy](CI-VALIDATION.md) and [publication checklist](1.0.1-PUBLISH.md)
to verify a specific commit. This inventory describes the coverage and
its limits independently of any particular run's status.
