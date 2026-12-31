# Malformed-pattern and diagnostic qualification

The [189-case matrix](../tests/Conformance/posix-diagnostics.jsonl) expands the
[grammar](POSIX-GRAMMAR.md) and [bracket](POSIX-BRACKETS.md) corpora without
changing the engine or public API. It qualifies the strict BRE/ERE providers
and separately records the inherited GNU Basic/Extended results.

## Classification and authority

[XBD 9.1](https://pubs.opengroup.org/onlinepubs/9799919799/basedefs/V1_chap09.html#tag_09_01_07)
requires an error for constructs explicitly described as invalid. Other syntax
violations have undefined results; implementations may reject them, accept an
extension or interpret them literally. The
[regcomp interface](https://pubs.opengroup.org/onlinepubs/9799919799/functions/regcomp.html)
permits `REG_BADPAT` or a more specific error when an invalid expression is
detected. Its list of error names does not turn every grammar violation into
a required error, or require a particular diagnostic precedence.

| Classification | Cases | Recorded contract |
|---|---:|---|
| `standard-invalid` | 18 | Four absent C-locale collating symbols and 14 missing, forward or still-open BRE references require rejection |
| `undefined` | 123 | Explicit library rejection policies for malformed syntax; no portable rejection or matching result is claimed |
| `unspecified` | 10 | The library rejects reversed ranges and equivalence-class range endpoints where POSIX leaves a choice |
| `managed-policy` | 6 | Intervals above the declared 32,767 bound are rejected |
| `standard-required` | 32 | Valid neighbors establish the acceptance boundary, including one Issue 8 shortest modifier |

Required-invalid rows have no policy. Every undefined, unspecified and
managed-policy row names its policy. Invalid BRE references use XBD 9.3.6;
absent collating symbols use 9.3.5 and the C-locale definition in 7.3.2.6.
The unknown and empty character-class cases remain undefined. Empty collating
names violate the symbol syntax and are separately recorded as undefined.
Class range endpoints and chained ranges are undefined; equivalence-class
endpoints and empty/reversed ranges are unspecified. These classifications
retain the corrected distinctions in the bracket contract.

## Diagnostic contract

| Family | Managed diagnostic | Position in the original pattern |
|---|---|---|
| Missing, forward or still-open BRE reference; unsupported ERE numeric reference | `InvalidBackReference` | Backslash of the reference |
| Missing outer or inner bracket delimiter | `UnterminatedBracketExpression` | Opening bracket of the unterminated construct |
| Unknown or empty named class | `InvalidCharacterClass` | Inner opening bracket |
| Absent C-locale collating symbol; empty symbol name | `UnsupportedCollatingElement` | Inner opening bracket |
| Invalid range endpoint, chained or reversed range | `InvalidRange` | Existing endpoint/parser position, or outer opening bracket for reversal; each row fixes the exact index |
| Missing group closer | `UnterminatedSubexpression` | Group opener |
| Unmatched active BRE closer | `UnmatchedClosingSubexpression` | Closing operator's backslash |
| Incomplete final escape | `TrailingEscape` | Final backslash |
| Malformed or oversized interval | `InvalidInterval` | Interval opener |
| Disallowed leading or adjacent repetition | `InvalidRepetitionOperator` | Rejected operator |
| Unsupported ordinary escape or empty expression/branch | `UnsupportedSyntax` | Escape or empty-branch position |

A compile failure has `IsSuccess == false`, a null expression, a nonempty
human-readable message, a diagnostic code and a zero-based UTF-16 pattern
index. Messages are not pinned to exact wording. Valid controls compile
successfully without diagnostics. `null` in an outcome column denotes compile
failure; `[]` denotes a successful compile with no match. Success spans are
half-open and retain numbered captures.

The matrix includes all reference digits 1–9, nested and forward reference
scopes, missing inner versus outer bracket terminators, class-name spelling,
range endpoint kinds, nested groups, incomplete escapes, empty branches,
interval field shapes and bound overflow, leading/adjacent repetition, and
ten prefixed cases. Valid closing brackets, edge hyphens, classes, symbols,
equivalence sets, groups, quoted metacharacters, intervals, literal BRE
parentheses and stars, literal unmatched ERE closers, and a shortest modifier
provide acceptance controls.

All 157 rejection cases run with each of the 16 combinations of `IgnoreCase`,
`NewLineSensitive`, `SuppressCaptures` and `Minimal`, through synchronous and
asynchronous compilation. These flags preserve the recorded strict diagnostic.
Forty additional pattern/prefix combinations per compile mode check BMP and
supplementary prefixes in both dialects. They establish managed UTF-16 offsets,
not non-ASCII POSIX language qualification.

Twelve multiple-error cases fix the managed parser's selected diagnostic:
errors encountered inside a group precede its missing closer; an invalid
named class precedes a missing outer bracket; an unmatched BRE closer precedes
a later unterminated bracket. Source validation runs before grammar parsing:
NUL or malformed UTF-16 is reported as `UnsupportedSyntax` at the first bad
source unit, even when an earlier bracket is also unterminated. POSIX does not
prescribe these diagnostic choices or the managed source-validation order.
Cancellation takes precedence over pattern analysis. Canceled and failed
compiles leave shared providers reusable, including concurrent requests.

### Competing errors

The managed tests combine seven malformed fragments in all 42 ordered pairs
of distinct fragments. These cover a bad class, an unsupported collating
element, a reversed range, an invalid reference, reversed interval bounds,
duplicate repetition and an unsupported escape. With valid source text the
first fragment supplies the code and offset. Each pair runs alone, after a
BMP and supplementary prefix, and inside an unclosed group. Running both
dialects and all 16 flag combinations through synchronous and asynchronous
compilation gives 8,064 checks.

Another 64 checks place a malformed endpoint inside two unclosed groups.
An invalid source unit wins before parsing. Otherwise a depth limit of one
rejects the second group opener. When the group is allowed the malformed
endpoint keeps its specific error and UTF-16 position. These checks record
managed diagnostic choices separately from the native error names.

## Independent observations and enforced evidence

The Linux oracle records the host glibc version and verifies all 189 native
observations, including **131 named compile errors**. The optional
`--diagnostic` argument adds a native error name to the existing oracle
protocol; older callers retain their original protocol. Names are observations
of the host implementation, not numeric values, localized messages, managed
error aliases or mandatory POSIX error choices.

There are 162 strict/native outcome agreements and 27 classified differences:
26 concern undefined syntax; the other is glibc's greedy interpretation of the
required Issue 8 shortest neighbor. The separate GNU column records 30 outcome
differences. GNU rejects `ab*??` at the first question mark while strict ERE
accepts that modifier and rejects the second; both original offsets are kept.
Neither GNU nor native observations define the strict expectation.

Every field is required. The shared reader binds each family to its
classification, policy, diagnostic and standards sections, validates spans and
indices, and rejects unknown fields, missing evidence, duplicate identities,
wrong locale/encoding and unclassified differences. Forty-four evidence
mutation tests guard these boundaries. Changes to native error names or
outcomes fail for explicit review rather than updating expectations.

The subset requires 447 outcomes per runtime, comprising 378 strict/GNU fixture
checks plus 69 flag, coordinate, source-validation, precedence, cancellation,
coverage and reader checks. Successful fixtures exercise string, prepared
string, raw byte, UTF-8 and prepared byte matching, including async APIs.
See the [current test requirements](../tests/README.md#current-test-requirements).

Run the native comparison with `sh tools/PosixConformance/run.sh`; it includes
the earlier corpora and capture-result checks. The original 35-source manifest,
214 frozen tests, 44 extraction cases, historical/current API snapshots and
reviewed source checks remain in place.

The [generated C-locale checks](POSIX-C-LOCALE.md#grammar-and-diagnostic-boundaries)
extend this matrix across ASCII escapes, group scopes, duplication pairs,
interval fields, list truncations and endpoint kinds. Collating symbols depend
on the [selected locale](LOCALE-PROFILES.md). For example, `[[.ch.]]` produces
`UnsupportedCollatingElement` in C and C.UTF-8, but matches the Czech
two-letter element in `cs_CZ.UTF-8`.
