# POSIX/GNU BRE/ERE conformance matrix

This matrix covers strict POSIX BRE and ERE and the thirteen canonical GNU
configurations. Each supports C, C.UTF-8 and four pinned language profiles.
The [1.0 review](BRE-ERE-1.0-AUDIT.md) connects these contracts to the
public API and the packaged assemblies. The evidence is bounded by the
specific syntax, inputs, locale policies and native revisions tested.

The original C/C.UTF-8 milestone used [PR #483](https://github.com/uniblab/Icod.Expressions/pull/483),
source [29ab10f](https://github.com/uniblab/Icod.Expressions/tree/29ab10fcc9e95bbc3ab72fe3bc580910dca4648e).
The named-locale section covers the additional profiles in [1.0.0](1.0.0-RELEASE.md).
Detailed contracts and fixtures remain the authority
for individual outcomes. Future semantic changes must update their evidence
and this record together.

## Status vocabulary

| Status | Meaning |
| --- | --- |
| Implemented | Available through the declared provider and covered by the linked qualification within its stated domain |
| Accepted policy/deviation | A deliberate managed choice, native compatibility boundary or preserved legacy behavior; not an unfinished fix |
| Unsupported | Outside the shipped language, locale or representation contract |
| Deferred | An identified feature deliberately left for a separate development decision |
| Qualification boundary | Limits on the evidence or guarantees, rather than a missing operator |

## Supported targets

| Target | Implemented contract | Authority and evidence |
| --- | --- | --- |
| `Bre.Provider`, `Locale.C` | Strict BRE; invariant ASCII classes/case; ordinal ranges with case closure; single-scalar names | [BRE](POSIX-BRE-CONTRACT.md), [C locale](POSIX-C-LOCALE.md) |
| `Ere.Provider`, `Locale.C` | Strict ERE, including Issue 8 shortest repetitions and `Minimal` | [ERE](POSIX-ERE-CONTRACT.md), [shortest repetitions](POSIX-SHORTEST.md) |
| Both strict providers, `Locale.CUtf8` | POSIX grammar with fixed glibc 2.41 character data, symmetric single-scalar case families and scalar-order collation | [C.UTF-8](POSIX-C-UTF8.md) |
| `GnuRegularExpressionProvider` and `GnuRegexProfiles` | All thirteen pinned names, including aliases, and all 23 required independent semantic controls | [GNU contract](GNU-REGEX-CONTRACT.md), [profile inventory](GNU-PREDEFINED-PROFILES.md), [syntax-bit disposition](GNU-SYNTAX-BIT-MATRIX.md) |
| `GnuRegularExpressionProvider.ForLocale(Profiles.CUtf8)` | All thirteen syntax profiles, directed uppercase matching, standard classes and single-byte collation for names and endpoints | [GNU C.UTF-8](GNU-C-UTF8.md) |
| Strict `LocaleProfile` and GNU `ForLocale` | en_US.UTF-8, de_DE.UTF-8, tr_TR.UTF-8 and cs_CZ.UTF-8 with pinned character and collation data | [Profile IDs](LOCALE-PROFILES.md), [strict qualification](LOCALE-QUALIFICATION.md), [GNU brackets](GNU-LOCALE-BRACKETS.md) |
| Original GNU providers and compatibility presets | Preserved historical defaults and extraction behavior; distinct from the canonical configurations and strict contracts | [GNU contract](GNU-REGEX-CONTRACT.md), [extraction record](EXTRACTION-READINESS.md) |

The strict language target is POSIX.1-2024 Issue 8. Required behavior, expressly
invalid constructs, undefined syntax, unspecified choices and managed policy
have separate fixture classifications. A native result never replaces a
strict expectation merely because that implementation returns it.

GNU composition and native observations use Gnulib revision
`fb7312fa8d3df29f0ca0678f669b9a5b88a078ec`. Profiles named PosixBasic or
PosixExtended are GNU configurations; they do not select the strict providers.
The original long strict-provider names remain supported as distinct
delegating types; [provider naming](POSIX-PROVIDERS.md#compatibility) records
the exact types and preserved members.

## Implemented feature matrix

Every row has status **Implemented** within the target-specific rules above.
The accepted policies and qualification boundaries below also apply.

| Feature | Strict POSIX BRE/ERE | GNU configurations | Contract and qualification |
| --- | --- | --- | --- |
| Grammar and operator spellings | Escaped BRE groups/intervals; bare ERE groups, alternation and duplication operators | Independent delimiter spellings, interval recognition and operator/context policies | [Grammar](POSIX-GRAMMAR.md), [syntax bits](GNU-SYNTAX-BIT-MATRIX.md) |
| Repetition bounds and invalid syntax | Interval upper bound 32,767; classified leading/adjacent repetition and malformed-interval policies | Profile-specific malformed intervals, literal fallbacks, leading operators and duplicate rejection | [Diagnostics](POSIX-DIAGNOSTICS.md), [GNU repetition contexts](GNU-REPETITION-CONTEXTS.md) |
| Numeric backreferences | BRE references 1–9, opening-order numbering, required closed-group validation; strict ERE rejects numeric references | References or literal digits according to the profile; branch-local availability and groups completed before a later reference | [Grammar](POSIX-GRAMMAR.md), [GNU references](GNU-BACKREFERENCE-CONTROL.md) |
| Whole and subexpression selection | Earliest start, longest eligible whole span, POSIX greedy history/subpattern priority and final-parent capture scope | Earliest start and longest whole span, then GNU capture/register-path ordering | [POSIX captures](POSIX-CAPTURES.md), [GNU profile captures](GNU-PROFILE-CAPTURES.md) |
| Shortest repetitions | ERE `*?`, `+?`, `??` and interval modifiers; ERE-only `Minimal` inversion; BRE ignores `Minimal` | Retains each GNU profile's operator meanings | [Shortest and mixed repetitions](POSIX-SHORTEST.md) |
| Brackets, classes and ranges | Lists, negation, standard classes and case closure. C and C.UTF-8 use ordinal ranges. Language profiles use pinned collation | Named-class recognition, bracket quoting, folded endpoint order and empty-range policy are configurable | [Brackets](POSIX-BRACKETS.md), [byte-domain sets](BRACKET-DOMAIN-QUALIFICATION.md), [locale data](LOCALE-COLLATION.md) |
| Collating symbols and equivalence classes | Single-scalar names in C and C.UTF-8. Language profiles include multi-scalar elements | All 127 non-NUL ASCII names in C. C.UTF-8 requires single-byte names after case projection. Language profiles use their own tables | [Collating names](COLLATING-NAME-QUALIFICATION.md), [strict matching](LOCALE-MATCHING.md), [GNU brackets](GNU-LOCALE-BRACKETS.md) |
| Case comparison and original values | ASCII in C and symmetric case families in the UTF-8 profiles. BRE references participate | Invariant C by default. The UTF-8 factory profiles use directed uppercase mappings | [Case folding](POSIX-CASE-FOLDING.md), [C.UTF-8](POSIX-C-UTF8.md), [GNU contract](GNU-REGEX-CONTRACT.md) |
| Line anchors and execution flags | BRE contextual anchors, ERE context-independent anchors, LF-sensitive mode, `NotBeginningOfLine` and `NotEndOfLine` | Context policy, newline anchors, dot and negated-list separator policies compose independently | [Execution](POSIX-EXECUTION.md), [anchor searches](ANCHOR-SEARCH-QUALIFICATION.md) |
| GNU assertions and classes | Rejected as extensions by strict providers | Word/space classes, word boundaries/edges, whole-subject assertions, or literal spellings when disabled | [GNU word and boundary qualification](GNU-WORD-BOUNDARIES.md) |
| Captures and suppression | Numbered captures, participating empty versus absent groups; suppression retains whole data and compiled group count | Same managed result-shape guarantees, with GNU selection and complete-span policy | [POSIX results](POSIX-CAPTURE-RESULTS.md), [GNU results](GNU-CAPTURE-RESULTS.md) |
| Input and coordinates | Strings, raw bytes and UTF-8; original UTF-16 or source-byte offsets and capture values | Same surfaces; embedded NUL patterns/subjects supported according to GNU policies | [Decoding](INPUT-DECODING.md), [full byte domain](BYTE-DOMAIN-QUALIFICATION.md) |
| Search positioning and preparation | Full-subject context at nonzero/exact starts; invalid scalar-interior offsets diagnosed; immutable prepared-byte snapshots | Same public input/search surfaces and ownership rules | [Execution](POSIX-EXECUTION.md), [shared engine](SHARED-ENGINE.md), [anchor searches](ANCHOR-SEARCH-QUALIFICATION.md) |
| Diagnostics and source validation | Classified compile errors with original UTF-16 positions; strict NUL/malformed UTF-16 patterns rejected | Profile-specific grammar diagnostics and original positions | [Diagnostic matrix](POSIX-DIAGNOSTICS.md), [canonical profiles](GNU-PREDEFINED-PROFILES.md) |
| Operational controls | Cancellation, finite matching-work limits, nesting limits, reusable providers and expressions, sync/async matching and compilation | Corresponding GNU limits and cancellation retain their existing accounting | [Strict work limits](POSIX-WORK-LIMITS.md), [GNU contract](GNU-REGEX-CONTRACT.md), [named language profiles](LOCALE-OPERATIONS.md) |

## Accepted policies and deviations

These entries identify intentional contracts and comparison targets. They
are not an aggregate list of failed tests. Native and managed expectations
are recorded separately wherever they differ.

| ID | Comparison or choice | Accepted behavior | Evidence |
| --- | --- | --- | --- |
| A1 | Strict grammar versus GNU extensions | Strict BRE gives escaped plus, question mark and alternation bar literal meanings; strict ERE rejects numeric references. GNU profiles retain their declared operators/references. | [BRE contract](POSIX-BRE-CONTRACT.md), [grammar](POSIX-GRAMMAR.md) |
| A2 | Required errors versus additional rejection | Empty expressions/alternatives, unsupported ordinary escapes, malformed lists/intervals, chained/class range endpoints and selected reversed/equivalence ranges have explicit rejection policies. Codes, precedence and UTF-16 offsets are managed commitments. | [Diagnostics](POSIX-DIAGNOSTICS.md), [bracket classifications](POSIX-BRACKETS.md) |
| A3 | BRE subexpression anchors | The strict provider enables the permitted recognition of anchors at group boundaries. | [BRE anchors](POSIX-BRE-CONTRACT.md#anchor-rules) |
| A4 | Legacy GNU Extended middle anchors versus strict ERE | Preserve the legacy literal contexts; strict ERE implements context-independent anchors. Canonical GNU profiles use their own explicit control. | [ERE anchors](POSIX-ERE-CONTRACT.md#context-independent-anchors), [GNU anchor control](GNU-CONTEXT-INDEPENDENT-ANCHORS.md) |
| A5 | POSIX selection and range case closure versus GNU/glibc observations | Strict expectations retain POSIX subpattern priority, final-parent scope and original C-locale interval closure. Separate GNU/glibc columns retain their observed capture and folded-range outcomes. | [Captures](POSIX-CAPTURES.md), [case folding](POSIX-CASE-FOLDING.md), [brackets](POSIX-BRACKETS.md) |
| A6 | Competing shortest/greedy nested interpretations | Preserve the documented syntax/chronological shortest-occurrence policy and modifier inversion. Managed-policy fixtures are separate from portable/native shortest cases. | [Mixed repetitions](POSIX-SHORTEST.md#mixed-repetitions) |
| A7 | Managed capture suppression versus native no-sub interfaces | Return whole-match data and group counts while omitting numbered results. Matching and references retain their internal state. Native `regexec` register suppression is a different interface. | [POSIX results](POSIX-CAPTURE-RESULTS.md), [GNU results](GNU-CAPTURE-RESULTS.md) |
| A8 | Pinned GNU `RE_NO_SUB` changes to match acceptance | Managed suppression preserves match acceptance/selection; the pinned repeated-empty-reference example has separate native suppression expectations. | [GNU result policy](GNU-CAPTURE-RESULTS.md#managed-and-native-contracts) |
| A9 | Pinned incomplete/reversed GNU register pairs | Return complete, valid source spans with independently specified capture participation. Preserve raw native registers in the oracle column rather than clamping or repairing them. | [Complete-span normalization](GNU-CAPTURE-RESULTS.md#complete-span-normalization) |
| A10 | GNU quoted letters under `RE_ICASE` | Recognize operators from the original spelling, then apply the selected case policy to literals. The C word-domain matrix records 2,108 differences. The five UTF-8 profiles keep folded lowercase literals matchable and preserve quoted long s as a literal. | [C word domain](GNU-WORD-BOUNDARIES.md#pinned-quoted-lowercase-case-folding-difference), [four language profiles](GNU-LOCALE-QUOTED.md), [GNU C.UTF-8](GNU-C-UTF8.md) |
| A11 | Strict POSIX C.UTF-8 versus host native regex | Keep fixed class data, symmetric/transitive simple case families, scalar-order ranges and single-scalar names. Native case-closure, uncased-letter, extra-class and multibyte-collation differences have their own expectations. | [C.UTF-8 evidence](POSIX-C-UTF8.md#evidence-and-reproduction) |
| A12 | Wider scalar/byte input and malformed encodings | Non-ASCII C-profile scalar behavior is managed policy beyond portable ASCII evidence. Raw bytes are individual U+0000–U+00FF units. UTF-8 preserve/replace/throw policies keep source provenance. An opaque byte cannot impersonate a real private-use scalar or separator. | [Locale boundary](POSIX-CASE-FOLDING.md#supported-locale-boundary), [decoding](INPUT-DECODING.md), [named-scalar checks](COLLATING-NAME-QUALIFICATION.md), [named language profiles](LOCALE-INPUT.md) |
| A13 | GNU custom separators | Logical separators, including NUL and supplementary scalars, are a managed extension. Pattern LF alternation and input line boundaries remain independent controls. | [GNU contract](GNU-REGEX-CONTRACT.md), [anchor searches](ANCHOR-SEARCH-QUALIFICATION.md) |
| A14 | Folded Turkish line searches under GNU profiles | Preserve the earliest eligible match and original source spans with and without captures. Both native builds can miss that position or return a later line. | [Leftmost selection](GNU-LOCALE-EXECUTION.md#turkish-leftmost-selection) |

The absence of a difference in a selected matrix does not remove an accepted
boundary elsewhere. In particular, passing the native suite means each raw
observation agrees with its assigned expectation; it does not mean every
native result equals a managed result.

## Named UTF-8 profiles after the C/C.UTF-8 milestone

Version 1.0.0 adds opt-in strict BRE, ERE and GNU matching for
`en_US.UTF-8`, `tr_TR.UTF-8`, `de_DE.UTF-8` and `cs_CZ.UTF-8`. The
[immutable profile subset](LOCALE-PROFILES.md) adds 44 outcomes for scalar
data and catalog selection. The [collation and parsing subset](LOCALE-COLLATION.md)
adds 30, the [strict matching subset](LOCALE-MATCHING.md) adds 30 and the
[selection and resource subset](LOCALE-QUALIFICATION.md) adds 25.
The [GNU bracket subset](GNU-LOCALE-BRACKETS.md) adds 76 outcomes
across the four locales, with separate glibc and included Gnulib observations.
[GNU C.UTF-8](GNU-C-UTF8.md) adds 32 dedicated outcomes for profile identity,
brackets, folded searches and diagnostics. Its 682,344 native observations
include 104 disagreements between builds on multibyte range endpoints.
Managed matching follows glibc for those endpoints.
The [GNU selection subset](GNU-LOCALE-SELECTION.md) covers all five UTF-8
profiles with 135 outcomes
for repeated captures, backreferences, raw registers and suppression.
The [GNU execution subset](GNU-LOCALE-EXECUTION.md) adds 266 outcomes
for search flags, line and word boundaries, managed separators and
leftmost selection. A14 records the Turkish decision.
The [managed input subset](LOCALE-INPUT.md) adds 486 outcomes for
malformed UTF-8 and UTF-16, byte ownership, collation and references
across the four language profiles and GNU C.UTF-8.
The [locale operations subset](LOCALE-OPERATIONS.md) adds 315 outcomes for
finite work and nesting limits, cancellation and concurrent reuse.
The [GNU quoted-letter subset](GNU-LOCALE-QUOTED.md) adds 139 outcomes.
The four-language comparison records 146,432 native observations for A10.
The C.UTF-8 inventory above includes 36,608 more for that comparison.
The [public provider subset](../tests/Locales/LocaleProviderTests.cs) adds 64
outcomes for four policy transitions and all 60 locale and syntax combinations.
The [required literal search subset](REQUIRED-LITERAL-SEARCH.md) adds 77
managed checks for failed searches and preservation of match semantics.
The [repetition storage subset](REPETITION-STORAGE.md) adds 36 checks for
allocation, capture selection and exact work limits across POSIX and GNU.
The [GNU repeated-group subsets](GNU-PROFILE-CAPTURES.md#repeated-group-searches)
add 40 whole-match and 32 register outcomes, with 192,841 pinned comparisons.
The [prepared string subset](../tests/InputDecoding/PreparedStringInputTests.cs)
adds 11 managed outcomes for repeated searches, source coordinates and
public API behavior. The current suite requires 17,807 outcomes over 62
subsets per runtime.
The [package checks](LOCALE-PACKAGE.md) run separately on each target.
The historical 15,969 inventory below remains the closed milestone's count.

The [pinned inventory](LOCALE-DATA-INVENTORY.md) defines the available
collating elements and the bounds of native evidence. In these four profiles,
[strict matching](LOCALE-MATCHING.md) and [GNU brackets](GNU-LOCALE-BRACKETS.md)
support multi-scalar elements, ranges and equivalence classes. Strict C and C.UTF-8
retain single-scalar names. GNU C.UTF-8 requires a non-NUL ASCII name
after case projection.

## Unsupported and deferred features

| Area | Status | Boundary and follow-up |
| --- | --- | --- |
| Locales outside the fixed catalog, arbitrary codesets or mixed categories | Unsupported | Use a [versioned profile](LOCALE-PROFILES.md). Earlier `scalar-v1` IDs permit only character queries. The previous `c-utf8-v1` ID remains strict-only. |
| Normalization, grapheme-based atoms and multi-character case expansion | Unsupported | Current units and case families preserve scalar/source boundaries; a case mapping never expands one unit into several. These are outside the shipped locale contract. |
| GNU `RE_NO_POSIX_BACKTRACKING` first-success selection | Deferred | No public option; none of the thirteen pinned canonical macros requires it. Implement and qualify separately if the scope is expanded. |
| Native `regex_t` ABI, global syntax state and helper/debug bits | Outside managed API scope | C structure layout, allocators/fastmaps, `RE_DEBUG` and `RE_CARET_ANCHORS_HERE` are native/internal mechanisms, not missing managed semantic flags. See [bit disposition](GNU-SYNTAX-BIT-MATRIX.md). |
| Whole utilities or PCRE syntax | Outside this phase | Application record processing, match iteration/advancement, replacement and command diagnostics belong to callers. PCRE development is in [Icod.Expressions.Pcre](https://github.com/uniblab/Icod.Expressions.Pcre). |

## Qualification boundaries and inventory

| Evidence | Original milestone extent | Interpretation and limits |
| --- | --- | --- |
| Managed suite | 15,969 outcomes per .NET 8/9/10 runtime across 45 required subsets | [Result contract](../packaging/test-results.json); generated combinations inside outcomes are not additional xUnit outcomes. [CI policy](CI-VALIDATION.md) configures Windows/Linux/macOS on x64/ARM64. This is an inventory, not live job status. |
| GNU configuration identity | Thirteen exact macro compositions; 23 required semantic controls | Includes aliases. Composition identity alone does not prove arbitrary expression equivalence. [Inventory](GNU-PREDEFINED-PROFILES.md), [bit matrix](GNU-SYNTAX-BIT-MATRIX.md). |
| GNU native observations | 9,743,050 observations over nineteen fixture corpora and supplemental matrices; thirteen macro checks counted separately | Included regex at the pinned revision, C locale, LF for native line boundaries, explicit byte lengths. Includes compile errors, no-match results and classified deviations. |
| Strict POSIX native comparisons | Classified C-locale corpora and host-versioned glibc observations; 57 selected shortest cases on supported macOS interfaces | Strict and native columns remain independent. Linux without `REG_MINIMAL` cannot supply that shortest oracle. [Native corpus guide](POSIX-CONFORMANCE.md), [shortest scope](POSIX-SHORTEST.md#corpus-and-scope). |
| C.UTF-8 data and examples | Fixed glibc 2.41 data with all-scalar table checks; 100 host whole-match and 26 capture observations plus generated managed checks | Supports the declared managed profile. General GNU/libc Unicode-locale equivalence is not established. [C.UTF-8](POSIX-C-UTF8.md). |
| Extraction and public surface | 214 frozen tests, 44 extraction cases, original 35-source manifest, reviewed source ledger and historical/current API gates | Preserve inherited identities and behavior separately from new standards qualification. [Extraction record](EXTRACTION-READINESS.md), [shared engine](SHARED-ENGINE.md). |
| Performance and resources | Measured decoding/history improvements and nested repetition costs; cancellation and finite work budgets | Exhaustive matching can take exponential time/memory. Work units are not a deadline or heap limit; decoding/preparation is outside the matching budget. [Work limits](POSIX-WORK-LIMITS.md), [measurements](POSIX-REPETITION-COSTS.md). |

The original GNU observation total reconciles as follows. These categories are disjoint
within the counted runner inventory; the frozen original oracle and other
POSIX host comparisons are separate evidence.

| GNU runner category | Observations | Source |
| --- | ---: | --- |
| Nineteen fixture corpora and original canonical-profile probes | 466,880 | [Runner](../tools/GnuNewlineConformance/Program.cs), [profiles](GNU-PREDEFINED-PROFILES.md) |
| Cross-profile capture cases and searches | 28,746 | [Profile captures](GNU-PROFILE-CAPTURES.md) |
| Raw-byte domain | 437,248 | [Byte domain](BYTE-DOMAIN-QUALIFICATION.md) |
| Word classes, boundaries and quoted literals | 665,600 | [Word domain](GNU-WORD-BOUNDARIES.md) |
| Anchor searches and execution flags | 605,696 | [Anchor searches](ANCHOR-SEARCH-QUALIFICATION.md) |
| Bracket quoting/ranges, including 192 compile errors | 776,384 | [Bracket domain](BRACKET-DOMAIN-QUALIFICATION.md) |
| ASCII collating/equivalence names | 6,762,496 | [Collating names](COLLATING-NAME-QUALIFICATION.md) |
| **Original observations** | **9,743,050** | Thirteen macro-composition checks are additional |
| Repeated-group supplement | 192,841 | [55 profile cases and 192,786 full-register searches](GNU-PROFILE-CAPTURES.md#repeated-group-searches) |
| **Current observations** | **9,935,891** | Thirteen macro-composition checks are additional |

The first category contains 6,474 fixture rows and 460,406 supplemental
canonical-profile observations. The cross-profile category is 498 explicit
observations plus 28,248 searches. Bracket-domain observations comprise
776,192 byte results plus 192 compile failures. A native column is an
observation of the named implementation/revision, not a replacement for a
POSIX standard expectation or an unrestricted GNU compatibility promise.

## Phase closure and continuing work

The declared features above form the completed implementation milestone.
Accepted policies remain part of the contract. The unsupported/deferred rows
identify scope expansions rather than silently pending fixes to that milestone.

Further work should be driven by a specific defect, uncovered requirement,
changed upstream reference or measured workload. Additional locales would
need pinned data and independent qualification. Regression maintenance,
source and API preservation and release validation continue under the
[CI and release gates](CI-VALIDATION.md).

For reproduction, the [managed result contract](../packaging/test-results.json)
is enforced by `packaging/Invoke-Tests.ps1`. Run
`sh tools/GnuNewlineConformance/run-pinned.sh` for the counted GNU corpus and
macro checks, and `sh tools/PosixConformance/run.sh` for the Linux host
comparisons. The macOS shortest runner and full release ASCII enumeration are
documented in [shortest repetitions](POSIX-SHORTEST.md) and
[C-locale qualification](POSIX-C-LOCALE.md). The detailed records specify
required toolchains, reference versions, platform constraints and exact bounds.
