# Icod.Expressions documentation

Start with the [quick start](../README.md#quick-start) to see a single
pattern search a string and a UTF-8 buffer. These guides cover
[Icod.Expressions 1.0.1](1.0.1-RELEASE.md). For changes since
[alpha.4](https://github.com/uniblab/Icod.Expressions/tree/v0.1.0-alpha.4),
see the [upgrade guide](COMPATIBILITY.md).

## Use the library

To build a log reader, start with [Search and edit records](HOWTO-RECORDS.md).
The examples show how to [handle partial lines](HOWTO-RECORDS.md#filter-complete-lines),
[reject a gap](HOWTO-RECORDS.md#stop-at-the-first-invalid-field) and
[replace captured bytes](HOWTO-RECORDS.md#replace-only-the-captured-bytes).

| Question | Guide | Try it |
| --- | --- | --- |
| Which spelling of groups, anchors and intervals should I use? | [Dialects and flags](DIALECTS.md) | [Repeated words](HOWTO-RECORDS.md#check-a-repeated-word) · [shortest repetitions](../samples/README.md#choose-the-end-of-a-field) |
| Which capture will I get? | [Selection rules](DIALECTS.md#3-predict-selection-and-capture-results) | [Strict and GNU captures](../samples/README.md#compare-capture-selection) · [suppression](../samples/README.md#use-a-backreference-without-returning-groups) |
| How do groups, offsets and execution flags work? | [Matching](MATCHING.md) | [Optional groups](../samples/README.md#inspect-optional-groups) · [successive matches](../samples/README.md#find-successive-matches) |
| How can I reuse decoded text? | [Prepared inputs](MATCHING.md#repeated-searches) · [allocation measurements](INPUT-DECODING.md#successive-string-searches) | [Scan a string](../samples/README.md#find-successive-matches) |
| How do I keep the original bytes? | [Decoding and ownership](MATCHING.md#2-choose-units-and-ownership) | [Prepared bytes](../samples/README.md#prepare-a-byte-buffer) · [malformed bytes](../samples/README.md#choose-a-decoding-policy) |
| Why did a search fail? | [Diagnostics](MATCHING.md#7-diagnose-a-failure) · [work accounting](POSIX-WORK-LIMITS.md) | [Bound a search](../samples/README.md#report-failures) · [cancel a search](../samples/README.md#cancel-one-search-and-reuse-the-expression) |
| Which locale implements a class or collation rule? | [Profiles and IDs](LOCALE-PROFILES.md) | [Turkish case rules](../samples/README.md#keep-a-locale-with-a-saved-rule) · [Czech collation](../README.md#select-a-locale) |
| What changes when upgrading? | [Compatibility](COMPATIBILITY.md) · [public declarations](Icod.Expressions-Public-API.txt) | [Package consumer](../samples/PackageSmoke/README.md) |

## Understand the contracts

Use the [conformance matrix](POSIX-GNU-CONFORMANCE-MATRIX.md) to compare
[BRE, ERE and GNU syntax](POSIX-GNU-CONFORMANCE-MATRIX.md#implemented-feature-matrix)
and [locale rules](POSIX-GNU-CONFORMANCE-MATRIX.md#locale-and-collation-rules).
If a native result differs, check the [accepted policies](POSIX-GNU-CONFORMANCE-MATRIX.md#accepted-policies-and-deviations)
and the [scope of the comparison](POSIX-GNU-CONFORMANCE-MATRIX.md#qualification-boundaries-and-inventory).

### Strict POSIX

- [Provider API](POSIX-PROVIDERS.md), [BRE](POSIX-BRE-CONTRACT.md) and
  [ERE](POSIX-ERE-CONTRACT.md) describe the public surface and language rules.
- [Grammar](POSIX-GRAMMAR.md), [diagnostics](POSIX-DIAGNOSTICS.md),
  [anchors](POSIX-CONFORMANCE.md), [execution flags](POSIX-EXECUTION.md)
  and [search starts](ANCHOR-SEARCH-QUALIFICATION.md) cover parsing and execution.
- [Captures](POSIX-CAPTURES.md), [suppression](POSIX-CAPTURE-RESULTS.md)
  and [shortest repetitions](POSIX-SHORTEST.md) explain competing matches.
- [Brackets](POSIX-BRACKETS.md), [case folding](POSIX-CASE-FOLDING.md),
  [C](POSIX-C-LOCALE.md) and [C.UTF-8](POSIX-C-UTF8.md) cover character behavior.

### GNU

- [Provider contract](GNU-REGEX-CONTRACT.md), [named profiles](GNU-PREDEFINED-PROFILES.md)
  and [syntax bits](GNU-SYNTAX-BIT-MATRIX.md) link each control to its native origin.
- [Groups](GNU-GROUP-PARENTHESES.md), [alternation](GNU-ALTERNATION-BARS.md),
  [unmatched parentheses](GNU-UNMATCHED-PARENTHESES.md), [plus and question mark](GNU-PLUS-QUESTION-MARK.md)
  and [limited operators](GNU-LIMITED-OPERATORS.md) describe spelling and recognition.
- [Intervals](GNU-INTERVAL-RECOGNITION.md), [braces](GNU-INTERVAL-BRACES.md),
  [invalid intervals](GNU-INVALID-INTERVALS.md) and [repetition contexts](GNU-REPETITION-CONTEXTS.md)
  cover duplication operators.
- [Backreferences](GNU-BACKREFERENCE-CONTROL.md), [profile captures](GNU-PROFILE-CAPTURES.md)
  and [returned spans](GNU-CAPTURE-RESULTS.md) cover validation and selection.
- [Assertions](GNU-OPERATOR-CONTROL.md), [word boundaries](GNU-WORD-BOUNDARIES.md),
  [anchors](GNU-CONTEXT-INDEPENDENT-ANCHORS.md), [dot](GNU-DOT-NEWLINE.md),
  [negated brackets](GNU-NEGATED-BRACKET-NEWLINE.md) and [pattern LF](GNU-NEWLINE-ALTERNATION.md)
  describe independent newline and operator controls.
- [Bracket quoting](GNU-BRACKET-QUOTING.md), [class recognition](GNU-CHARACTER-CLASS-RECOGNITION.md)
  and [GNU C.UTF-8](GNU-C-UTF8.md) cover locale-sensitive parsing and matching.

### Input and locale evidence

- [Input decoding](INPUT-DECODING.md), [raw byte coverage](BYTE-DOMAIN-QUALIFICATION.md),
  [bracket sets](BRACKET-DOMAIN-QUALIFICATION.md) and [collating names](COLLATING-NAME-QUALIFICATION.md)
  distinguish input representation from classification.
- [Catalog design](LOCALE-SUPPORT-PLAN.md), [source and native inventory](LOCALE-DATA-INVENTORY.md)
  and [collation](LOCALE-COLLATION.md) establish the reference data.
- [Strict matching](LOCALE-MATCHING.md) and [selection](LOCALE-QUALIFICATION.md)
  describe variable-width elements and competing partitions.
- [GNU brackets](GNU-LOCALE-BRACKETS.md), [captures](GNU-LOCALE-SELECTION.md),
  [boundaries](GNU-LOCALE-EXECUTION.md) and [quoted letters](GNU-LOCALE-QUOTED.md)
  record GNU-specific rules across the syntax profiles.
- [Malformed input](LOCALE-INPUT.md), [operations](LOCALE-OPERATIONS.md)
  and [package checks](LOCALE-PACKAGE.md) exercise the public provider paths.

## Maintain the engine

| Task | Entry points |
| --- | --- |
| Follow a pattern from compilation to returned spans | [Architecture](SHARED-ENGINE.md) · [capture histories](CAPTURE-HISTORY.md) |
| Understand search and storage tradeoffs | [Literal prefixes](PREFIX-OPTIMIZATION-FIX.md) · [required literals](REQUIRED-LITERAL-SEARCH.md) · [repetition costs](POSIX-REPETITION-COSTS.md) · [storage measurements](REPETITION-STORAGE.md) |
| Add a language or extend an existing policy | [Locale HOWTO](HOWTO-LOCALES.md) · [generator inputs](../tools/LocaleInventory/README.md) |
| Run tests and verify a package | [Build and test](BUILD-AND-TEST.md) · [test inventory](../tests/README.md) · [CI matrix](CI-VALIDATION.md) · [Package README](../README.md) |
| Prepare and verify a release | [1.0.1 publishing checklist](1.0.1-PUBLISH.md) · [1.0 review](BRE-ERE-1.0-AUDIT.md) · [source ledger](Icod.Expressions-Source-Corrections.json) · [test result checks](CI-TEST-RESULTS-DESIGN.md) |

## Historical records

The [extraction review](EXTRACTION-READINESS.md), [A05 candidate](Icod.Expressions-A05-Final-Candidate.md),
[parity comparison](E02-Final-Parity-Review.md) and [bridge design](E03-Compatibility-Bridge.md)
describe the origin of the shared types and frozen fixtures. Older test
counts in milestone records refer to those checkpoints. See the respective
release notes for [alpha.1](ALPHA-RELEASE.md), [alpha.2](ALPHA-2-RELEASE.md),
[alpha.3](ALPHA-3-RELEASE.md), [alpha.4](ALPHA-4-RELEASE.md) and
[1.0.0](1.0.0-RELEASE.md).
