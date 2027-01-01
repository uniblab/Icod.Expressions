# Tests and qualification

## Current test requirements

The [test contract](../packaging/test-results.json) requires at least
**17,967 outcomes per runtime across 65 required subsets**. Each of .NET 8,
9 and 10 must pass with no skipped tests. The [build checks](Build/TestResults.Tests.ps1)
compare this line with the contract. Native observations, package checks
and combinations exercised inside one test are counted separately.

The [consolidated conformance matrix](../doc/POSIX-GNU-CONFORMANCE-MATRIX.md)
summarizes the current language targets, accepted deviations and qualification
inventory. The original extraction record and the additive suites below keep
their separate evidence scopes.

The [locale-support plan](../doc/LOCALE-SUPPORT-PLAN.md#independent-qualification-and-release-gates)
defines data, strict-policy and native GNU gates beyond C/C.UTF-8.
The separate [locale data/capability inventory](../doc/LOCALE-DATA-INVENTORY.md)
records reference-only observations and their own reproduction procedure.

## Locale and release qualification

The [immutable profile subset](../doc/LOCALE-PROFILES.md) adds 44 outcomes for
pinned scalar data, case closure, manifest/identity binding, provider selection
and fail-closed capability boundaries. The
[collation and parsing subset](../doc/LOCALE-COLLATION.md) adds 30 outcomes
for the pinned order/equivalence data and internal BRE/ERE representation.
The [strict matching subset](../doc/LOCALE-MATCHING.md) adds 30 outcomes
for variable-width matching and strict capture/backreference behavior. The
[selection and resource subset](../doc/LOCALE-QUALIFICATION.md) adds 25 outcomes.
The [GNU language bracket subset](../doc/GNU-LOCALE-BRACKETS.md) adds 76
outcomes covering the pinned GNU API results, separate included Gnulib
observations, endpoint orders, declared sequences and managed execution checks.
The [GNU C.UTF-8 subset](../doc/GNU-C-UTF8.md) adds 32 dedicated outcomes.
The following shared GNU selection, execution, input and quoted-letter
checks include C.UTF-8 across all 13 canonical syntaxes.
The [GNU selection subset](../doc/GNU-LOCALE-SELECTION.md) adds
135 outcomes for repeated and nested captures, references, raw register
observations, complete managed spans and suppression.
The [GNU execution subset](../doc/GNU-LOCALE-EXECUTION.md) adds
266 outcomes for flags, line and word boundaries, custom separators and
the distinction between exact and forward searches on complete subjects.
The [literal line model](Locales/GnuLocaleLinePattern.cs) checks folded
Turkish selection independently of the engine and native results.
The [locale input subset](../doc/LOCALE-INPUT.md) adds 486
outcomes covering malformed UTF-8 and UTF-16, raw bytes, collation,
references, source values and diagnostics under strict and GNU syntax.
The [locale operations subset](../doc/LOCALE-OPERATIONS.md) adds 315
outcomes for search budgets, nesting limits, cancellation and concurrent
reuse of compiled expressions and prepared input.
The [GNU quoted-letter subset](../doc/GNU-LOCALE-QUOTED.md) adds 139
outcomes for case folding, operator recognition, retries, references
and strict grammar controls. Its 146,432 four-language and 36,608 C.UTF-8 native observations are separate
from the C word-domain and named-locale execution inventories.
The [public provider subset](Locales/LocaleProviderTests.cs) adds 64
outcomes for four pairs of policy IDs and 60 combinations of locale
and syntax. The [GNU repeated-group subset](Gnu/GnuRepeatedSpanTests.cs)
adds 40 outcomes for acceptance, whole spans, reference profiles and input
surfaces. The [repeated-register subset](Gnu/GnuRepeatedRegisterTests.cs)
adds 32 outcomes covering optional iterations, references and the 542
separate native and managed capture expectations. The
[prepared string subset](InputDecoding/PreparedStringInputTests.cs) adds
11 outcomes for UTF-16 coordinates, invalid starts, unpaired surrogates,
concurrent reuse, cancellation, external implementations and allocation
growth.

## Frozen extraction tests

The eleven C# files in `RegularExpressions/` are byte-identical to the
focused corpus frozen by `Icod.CommandFramework` A05. The adjacent historical
README is copied unchanged as provenance. The original namespace and using
directives are also unchanged; these are inherited behavior assertions, not
strict POSIX conformance claims.

E01 has copied the engine and the two external Text enums, and this project
is now in `Icod.Expressions.sln`. Its 193 runtime cases passed locally on
.NET 10 Staging without changing a test expectation. The test project also
targets .NET 8 and 9 for CI parity checks. The copied source
temporarily retains its legacy namespaces for exact API and behavioral
parity. See
`../doc/EXTRACTION-READINESS.md` and `../tools/verify-frozen-corpus.sh`.

The directory also includes two separately identified additive files:
five consumer-shaped cases and 16 A02 syntax-option cases. Local and CI builds run all 214 cases
on each of .NET 8, 9 and 10. The original 193-case corpus is unchanged. The PCRE tests now live in
[Icod.Expressions.Pcre](https://github.com/uniblab/Icod.Expressions.Pcre).

## Regression and conformance suites

The counts below describe each qualification milestone. For the combined
suite, use the [current test requirements](#current-test-requirements).

The `Regression/` directory contains 32 prefix-search cases, 77
[required literal cases](Regression/RequiredLiteralSearchTests.cs), 60
[anchored search cases](Regression/AnchoredSearchTests.cs) and 64
[leading bracket cases](Regression/LeadingBracketSearchTests.cs). They check
allocation bounds, capture selection, optional paths, case folding, input
boundaries and execution limits. The [anchored search](../doc/REQUIRED-LITERAL-SEARCH.md#anchored-search-measurements)
and [leading bracket](../doc/LEADING-BRACKET-SEARCH.md#measurements) benchmarks
include both hits and misses. Timing is separate from the test suite.
CI requires these identities as well as the original 214 cases on each runtime.

The [search allocation checks](Regression/SearchAssertions.cs) warm each
search once and compare the median of three current-thread allocation
measurements with the case's byte limit. Two readings over the limit fail
the check. The warmup and every measured call must return the expected
result. The assertions run outside the measurements.

The separate `Conformance/` directory holds 40 POSIX anchor fixtures checked against both providers, plus
49 provider grammar and operational cases. The separate 49-fixture capture
corpus supplies 98 strict and GNU outcomes, with 16 additional operational,
bounded exhaustive and evidence-validation cases. See the
[corpus guide](../doc/POSIX-CONFORMANCE.md) and [capture guide](../doc/POSIX-CAPTURES.md).
The Issue 8 shortest corpus supplies 141 classified fixtures and 168 test
outcomes. Sixteen additional mixed repetition tests check independent
partitions, modifier reversal, execution limits and source coordinates.
See the [shortest guide](../doc/POSIX-SHORTEST.md) for the native macOS comparison
and mixed-nesting policy. Capture and shortest suites share assertion helpers.
The 135-fixture [bracket and quoting corpus](../doc/POSIX-BRACKETS.md) adds 327
outcomes, with native observations and explicit policy classifications.
The 127-fixture [grammar and error corpus](../doc/POSIX-GRAMMAR.md) adds 273
outcomes, including independent bounded interval and doubled-string checks.
The [work-limit suite](../doc/POSIX-WORK-LIMITS.md) adds 34 managed-policy
outcomes, including twelve regressions that fail against merged #426.
The [execution suite](../doc/POSIX-EXECUTION.md) adds 285 outcomes for the
128-fixture boundary-flag corpus and managed operational controls.
The [input-decoding suite](../doc/INPUT-DECODING.md) adds 77 outcomes for prefix
retry allocation growth, source coordinates, boundary flags, custom separators, malformed input,
cancellation, concurrency, finite budgets and byte-result ownership.
The 36 [compact decoding cases](InputDecoding/CompactDecodingTests.cs)
check allocation limits for ordinary and prepared input, invalid offsets,
mixed-width boundaries and captures across both strict grammars and the
13 GNU profiles. See the [decoding measurements](../doc/INPUT-DECODING.md#compact-decoding-measurements).
The [capture-history suite](../doc/CAPTURE-HISTORY.md) adds 92 outcomes covering
allocation growth, selection fingerprints, exact work budgets, coordinates,
cancellation and concurrent reuse of immutable history views.
The [repetition storage suite](History/RepetitionStorageTests.cs) adds 11
allocation checks and 25 exact work-budget cases. See the
[before-and-after measurements](../doc/REPETITION-STORAGE.md) for the nested
ERE workloads.
The [case-folding suite](../doc/POSIX-CASE-FOLDING.md) adds 279 outcomes over
98 paired fixtures and additional tests, including case-insensitive BRE
references, original source values and the managed locale boundary.
The separate `Gnu/` suite adds 184 outcomes for the independent
[pattern-newline option](../doc/GNU-NEWLINE-ALTERNATION.md), including 144
classified GNU fixtures and six prefix regressions.
The [GNU bracket suite](../doc/GNU-BRACKET-QUOTING.md) adds 236 outcomes,
including 192 classified fixtures, independent ASCII membership and native
Gnulib observations.
The [GNU anchor suite](../doc/GNU-CONTEXT-INDEPENDENT-ANCHORS.md) adds 216 outcomes,
including 180 classified fixtures and independent enumeration of line boundaries.
The [GNU limited-operator suite](../doc/GNU-LIMITED-OPERATORS.md) adds 260 outcomes,
including 216 classified success/error fixtures and independent literal searches.
The [GNU backreference-control suite](../doc/GNU-BACKREFERENCE-CONTROL.md) adds 271 outcomes,
including 216 classified fixtures, alternative scope checks and independent searches for all nine escaped digits.
The [GNU operator-control suite](../doc/GNU-OPERATOR-CONTROL.md) adds 260 outcomes,
including 216 classified fixtures and independent searches for all ten disabled operators.
The [GNU capture-result suite](../doc/GNU-CAPTURE-RESULTS.md) adds 262 outcomes,
including 216 fixtures, capture metadata, exact work budgets and allocation regressions
for all four result paths.
The [strict POSIX capture-result suite](../doc/POSIX-CAPTURE-RESULTS.md) adds
326 outcomes covering 104 paired fixtures, every existing capture/shortest fixture,
BRE reference enumeration, exact budgets, source values, boundary flags,
cancellation, concurrency and eighteen malformed-fixture checks. Two macOS
case-insensitive BRE reference observations retain separate native classifications.
The [GNU dot/newline suite](../doc/GNU-DOT-NEWLINE.md) adds 264 outcomes,
including 216 classified fixtures, inherited/explicit policies, independent
search enumeration, custom separators and NUL precedence, source values,
exact budgets, boundary and syntax composition, concurrency and cancellation.
The [GNU negated-bracket newline suite](../doc/GNU-NEGATED-BRACKET-NEWLINE.md)
adds 339 outcomes, including 288 classified fixtures, independent search
enumeration, all ASCII word/space complements, explicit membership, dot/anchor
separation, custom/NUL separators, coordinates, exact budgets and concurrency.
The [GNU named-class recognition suite](../doc/GNU-CHARACTER-CLASS-RECOGNITION.md)
adds 269 outcomes, including 216 success/error fixtures, independent membership
for all twelve classes, literalized searches, syntax/capture composition,
provider-query checks, source coordinates, exact budgets and concurrency.
The [GNU interval recognition suite](../doc/GNU-INTERVAL-RECOGNITION.md) adds
269 outcomes, including 216 success/error fixtures, independent literal searches,
closing-brace binding, class/interval combinations, nesting limits, source
coordinates, exact budgets, cancellation and concurrent option copies.
The [GNU plus/question-mark spelling suite](../doc/GNU-PLUS-QUESTION-MARK.md)
adds 341 outcomes, including 288 success/error fixtures, independent search
enumeration, limited-operator precedence, capture/reference composition, leading
contexts, source coordinates, exact budgets, cancellation and concurrent copies.
The [GNU interval-brace spelling suite](../doc/GNU-INTERVAL-BRACES.md) adds
380 outcomes, including 324 success/error fixtures, independent interval searches,
recognition precedence, capture/reference composition, leading contexts,
malformed fallback, source coordinates, exact budgets and concurrent copies.
The [GNU group-parenthesis spelling suite](../doc/GNU-GROUP-PARENTHESES.md) adds
380 outcomes, including 324 success/error fixtures, independent whole/capture
searches, reference scopes and numbering, mixed literal groups, nesting limits,
unmatched policies, source coordinates, exact budgets and concurrent copies.
The [GNU alternation-bar spelling suite](../doc/GNU-ALTERNATION-BARS.md) adds
380 outcomes, including 324 fixtures, independent literal-branch searches,
limited/LF precedence, independent syntax spellings, branch-anchor contexts,
source coordinates, empty branches, exact budgets and concurrent copies.
The [GNU unmatched-parenthesis suite](../doc/GNU-UNMATCHED-PARENTHESES.md) adds
380 outcomes, including 324 success/error fixtures, independent literal searches,
matched group/reference scopes, syntax composition, anchor contexts, source
coordinates, original diagnostics, nesting limits and concurrent copies.
The [GNU invalid-interval suite](../doc/GNU-INVALID-INTERVALS.md) adds 392
outcomes, including 336 success/error fixtures, independent fallback searches,
quoted numeric fields, permanent bound errors, leading/adjacent contexts,
operator binding, source coordinates, exact budgets and concurrent copies.
The [GNU repetition-context suite](../doc/GNU-REPETITION-CONTEXTS.md) adds
1,605 outcomes: 1,536 fixtures covering all eight policy combinations through
three providers and both spellings, plus independent search/language checks,
partial overrides, syntax composition, captures, source coordinates, exact
budgets, cancellation, concurrency and 24 fixture-validator mutations.
The [canonical GNU profile suite](../doc/GNU-PREDEFINED-PROFILES.md) adds 1,125
outcomes, including 702 native fixtures across all thirteen names, exact
composition checks, aliases, independent languages/searches, source values,
caller overrides, operational controls and 42 malformed-evidence mutations.
It includes 43 repeated-capture, 129 unanchored search and 57 composed interval
cases in both capture-result modes, plus twenty-four tests of strict BRE, multibyte
positions and operational behavior. The pinned GNU workflow compares 1,764
anchored interval/backreference cases, 8,988 forward and exact-start searches,
and 20,544 searches with composed patterns, including every numbered capture.
Longer inputs add 5,760 offset-zero controls. At all search offsets, the
runner checks 35,584 results for two consecutive references and 40,320 for
a single reference.
Ten variable suffixes add 6,420 comparisons through length five. The `b*`
and `b*$` suffixes add 80,640 comparisons at lengths six through ten.
Eight suffixes containing later backreferences add 5,136 comparisons through
length five. The `a*\1` and `a*\1$` suffixes add 80,640 comparisons at
lengths six through ten.
Seven alternating-group bodies add 8,988 comparisons through length five.
The `a*\|b*` body adds 80,640 comparisons at lengths six through ten.
Six suffixes with a later captured group add 3,852 comparisons through length
five. The target with and without a final `$` adds 80,640 at lengths six
through ten.
The [complete-span suite](Conformance/CompleteSpanCaptureTests.cs) adds 34
outcomes with separate literal expectations for strict BRE and managed GNU.
Sixteen fixtures cover enclosing groups, later-group participation, references,
empty and absent captures, suppression, case folding and search offsets through
all matching surfaces. Two tests check original UTF-16/UTF-8 coordinates and
values. The native profile runner independently verifies 32 raw observations,
including incomplete and reversed native register bounds.
The [POSIX diagnostic suite](../doc/POSIX-DIAGNOSTICS.md) adds 447 outcomes.
The [shared text tests](Text/DecodedInputTests.cs) add 10 grammar-independent
checks of source boundaries, byte ownership, malformed input and ASCII rules.
The [C-locale checks](../doc/POSIX-C-LOCALE.md) add 36 outcomes for ASCII
membership, capture selection, references, alternatives and grammar boundaries.
The [C.UTF-8 subset](../doc/POSIX-C-UTF8.md) has 156 outcomes. It checks the
pinned character data for every Unicode scalar, independence from the caller's
culture, 100 whole-match observations and 26 sets of capture results. Bounded
BRE and ERE checks exercise backreferences and capture selection across UTF-8 widths.
The [cross-profile capture suite](../doc/GNU-PROFILE-CAPTURES.md) adds 272
outcomes across all thirteen named GNU profiles, including source values,
suppression, literal-syntax controls and operational checks. Its native runner
adds 498 explicit observations and 28,248 searches across eleven profiles.
The [byte-domain suite](../doc/BYTE-DOMAIN-QUALIFICATION.md) adds 879 outcomes
for all 256 raw bytes across GNU profiles and strict BRE/ERE source-coordinate,
reference and malformed UTF-8 policy checks. Its pinned native extension adds
437,248 C-locale observations.
The [word-domain suite](../doc/GNU-WORD-BOUNDARIES.md) adds 1,453 outcomes
for byte/UTF-8 word classes, boundary offsets, strict grammar separation and
operational behavior. Its native matrix checks 665,600 observations, including
2,108 separately classified quoted-lowercase case-folding results.
The [anchor-search suite](../doc/ANCHOR-SEARCH-QUALIFICATION.md) adds 469
outcomes for all boundary flags and subject starts across GNU profiles, strict
BRE/ERE and source encodings. Its pinned native matrix adds 605,696 observations.
The [bracket-domain suite](../doc/BRACKET-DOMAIN-QUALIFICATION.md) adds 1,877
outcomes for profile quoting, ranges, strict case closure and captured source
values. Its pinned matrix adds 776,192 byte observations and 192 compile errors.
The [collating-name suite](../doc/COLLATING-NAME-QUALIFICATION.md) adds 157
outcomes for named bracket terms, source widths, delimiters and malformed bytes.
Its native extension checks all 127 non-NUL ASCII names in 6,762,496 observations.
