# Supported PCRE profiles: complete-single-match-v1

## Reviewed scope

This revision freezes the internal complete-match profile after
[#403](https://github.com/uniblab/Icod.Expressions/pull/403), merge
`ae0afd52692015dacfe810a5b02183c31ef91580`.
The machine-readable [profile manifest](PCRE-SUPPORTED-PROFILES.json) pins 158
source representatives and the 55-row caller inventory. The
[four-mode inventory](PCRE-FOUR-MODE-ADMISSION.md) supplies each supported,
native-valid deferred, or native-invalid rejected decision and its original
managed diagnostic offset. Feature suites qualify the wider combinations
named in their records. Admission remains bounded by source shape and mode.

The reference is PCRE.NET 1.6.0 / PCRE2 10.48, with pinned Unicode 17.0 data.
Both native widths participate. The byte engine's JIT/interpreter studies and
the word engine's admission gates retain their documented differences and
limits. The shared grammar and original-input executors remain the engine;
matching uses no runtime regex fallback.

## Four initial modes

| Profile | Original pattern/subject units | Initial UTF policy | Supported / deferred / rejected representatives |
|---|---|---|---|
| raw8 | Bytes; every value 00–FF remains a byte | Raw | 144 / 5 / 9 |
| utf8 | Original UTF8 bytes | Strict UTF8 | 146 / 6 / 6 |
| raw16 | Original UTF16 units; isolated surrogates may be raw data | Raw | 138 / 12 / 8 |
| utf16 | Original UTF16 units; supplementary scalars consume two units | Strict UTF16 | 138 / 14 / 6 |

These are caller initializations. Supported source UTF/UTF8/UTF16 and UCP
prefixes resolve the effective mode before source validation. UCP and UTF are
independent settings. Raw8 and raw16 do not assign identical character
identities to the same encoded text. Cross-width Unicode equivalence uses
valid common scalars and an independent coordinate map.

## Supported complete-match contract

| Area | Frozen behavior and evidence |
|---|---|
| Selection | First successful alternative/path under the qualified PCRE policies. Complete single search returns either a match or completed no-match; diagnostic failure is a separate result. [Admission fixtures](../tests/Pcre/PcreFourModeAdmissionTests.cs) |
| Coordinates | Starts, lengths and diagnostic positions count original visible bytes or UTF16 units. Slices are authoritative; offsets are relative to the slice. An offset at the visible end is valid. UTF starts must respect the qualified scalar-boundary rules. [Coordinate fixtures](../tests/Pcre/PcreDualWidthCoordinateTests.cs) |
| Captures | Group zero, every numbered capture, null unset groups, zero-length groups and signed backslash-K endpoints retain native coordinates. Explicitly allowed assertion resets may reverse group-zero endpoints. CaptureCount excludes group zero. Canonical names are ordinal; duplicate-name lookup preserves native registration/participation order. [Metadata contract](PCRE-INTERNAL-CONTRACT.md) |
| Syntax | The source catalog covers atoms, anchors, escapes, ordinary/extended classes, groups, repetition, references, calls, assertions, conditions, script runs, scoped options, directives and verbs. S qualifies the named representative and feature-specific combinations. [Full inventory](PCRE-FOUR-MODE-ADMISSION.md) |
| Options | All 55 byte caller members have explicit word bindings or width-specific deferrals. The word literal factory supplies literal mode. Its 31 incompatible caller settings reject with InvalidSyntax at unit zero; accepted casing, UTF, FirstLine, NoStartOptimize and newline/BSR contexts keep their qualified meanings. [Literal evidence](PCRE-WORD-LITERAL-OPTIONS.md) · [Casing evidence](PCRE-WORD-CALLER-CASING.md) |
| ASCII policies | The six ASCII representatives use actual classes under caller UCP and distinguish the non-ASCII scalar from its ASCII follower. Five Unicode controls and an option-reset retention control pin the converse behavior. Native (?^) retains the ASCII restriction in the reviewed reset fixture. [Exact original-unit expectations](../tests/Pcre/PcreSupportedProfileTests.cs) |
| UTF validation | Effective strict mode validates the whole pattern. Strict UTF8 validates the whole visible subject; strict UTF16 validates the suffix from the requested start, extended left by compiled lookbehind/boundary requirements. Word interpreter reverse reads respect that validation window. Existing width-specific malformed-input and start-search fixtures remain authoritative. [Word starts](../src/Pcre/PcreCompiledWordPattern.cs) · [Byte validation](../src/Pcre/PcreByteMatcher.cs) |
| Resources | Deterministic managed work defaults to 1,000,000 and must be positive. Exact budgets, exhaustion, cancellation, interruption and reuse retain their tests. Cancellation propagates OperationCanceledException. Native match/depth/heap counters are separate contracts. [Resource record](PCRE-RESOURCE-ERROR-CONTRACT.md) |
| Ownership | Compilation owns retained source/settings metadata. Matching reads the original visible subject. Results retain owned capture/name/mark metadata through later calls. Immutable compiled patterns support concurrent calls with stable caller input and appropriate observer synchronization. [Package controls](../samples/PackageSmoke/README.md) |

The shared parser retains its reviewed 256 nesting/capture/repeat-mark bounds.
The byte caller's pattern-length limit defaults to null and variable-lookbehind
limit to 255. Word source has a hard/default 4,096-unit limit and fixed
255-character variable-lookbehind ceiling. Word lowering retains its reviewed
64-count/branch/depth/path bounds and 4,096-node/scalar-expression expansion
bounds. Both executors retain the shared 1,024 runtime frame ceiling.
These bounds are managed admission/resource decisions; native-valid larger
shapes have explicit deferred representatives.

## Retained decisions

| Area | v1 decision | Requirement for expansion |
|---|---|---|
| Byte-only extensions | Existing qualified Turkish casing, tolerant UTF8 and surrogate-escape options retain their byte contracts and caller inventory evidence. | Preserve their width-specific malformed-input, folding and source/option behavior. |
| Word extensions | Turkish casing, tolerant UTF16, surrogate escapes, implicit word/line wrappers and executable callouts remain independently deferred. | Reduce native fixtures and specify validation, coordinates and ownership before admission. |
| UTF backslash-C | Code-unit execution remains deferred in both UTF modes; raw8/raw16 controls remain supported. | Define split-scalar validation, captures, backtracking and start behavior. |
| Word selected-return ACCEPT | Explicit rejection remains. | Resolve the native interpreter error versus JIT result with a reviewed cross-dispatch contract. |
| Asserted-only COMMIT | Explicit word rejection remains. | Qualify first-unit, required-unit and start-bitmap interactions. |
| Compiled EndAnchored dot-star/ACCEPT | Cross-host inference remains gated; qualified explicit disabling/interpreter policies remain available. | Preserve reduced Windows native JIT disagreements and establish cross-host behavior. |
| Native limits / callbacks | LIMIT_MATCH/DEPTH/HEAP, NO_UTF_CHECK and callback execution remain separate decisions. | Native counters and callback effects need their own API, resource and cancellation contracts. |
| Wider lowering / optimizer parity | Existing admission bounds and #100/#102 qualifications remain. | Reduced native failures, original-coordinate fixtures and controlled-host evidence. |
| Partial / iteration / substitution | v1 operations contain only complete-single-match. | Native partial contracts plus internal literal/finite-regex/ordinary-repeat execution are qualified; wider regex propagation, empty-match retry/progress and bounded replacement output remain. |

## Enforcement and revision

The manifest records explicit reviewed decisions, independently of current
compilation success. The existing admission suite compares every source row
in all four modes to its native width on supplied, empty and prefixed subjects.
The profile suite pins metadata/counts, original-unit ASCII outcomes and
SHA256 fingerprints of both catalogs. Existing reflection checks prevent a
caller member from escaping the inventory. Existing CI compares the compiled
[internal API snapshot](PCRE-INTERNAL-API.txt), now extended to 25 types for literal partial execution and including both widths,
option defaults, diagnostics, nullable declarations, marks and word callable
methods. Previous byte/shared declarations and defaults are retained.

Canonical fingerprints use catalog order, fields separated by |, rows by LF,
and one final LF, then SHA256 over UTF8. Source fields are Id, Family, Pattern,
Subject, Expected, NativeModes, Ucp, Alt and AllowReset. Pattern/Subject encode
each original UTF16 unit as four uppercase hex digits; booleans use 0/1.
Caller fields are ByteMember, WordMember, Evidence and Note. Updating the
profile requires explicit revision review, updated fixtures/evidence and
reviewed fingerprints/counts. CI never regenerates accepted expectations.

PR validation builds/tests only net8.0 on Linux x64 with pinned Ubuntu 24.04.
The full result contract, frozen extraction subset, all 41 package records
and 347 word protocols remain required. Main/release retain the broader
matrix; post-merge compatibility validates frozen/old-client behavior.

## Public delivery exit criteria

The profile is internal. Public PCRE delivery must satisfy these gates:

| Gate | Required result | Current state |
|---|---|---|
| Profile and declarations | Reviewed supported/deferred/rejected decisions and stable original-input/diagnostic/resource contracts for both widths. | v1 complete-match baseline frozen here. |
| Remaining operations | Soft/hard partial outcomes and offsets, deterministic iteration including empty retries, and numbered/named substitution with bounded output. Complete-only behavior stays covered. | Literal, finite-regex and ordinary atom/repeat partial execution qualified internally; wider partial propagation and remaining P13–P16 work are open. |
| Public API | Reviewed byte and string/word factories, options, result/diagnostic types, names and ownership; no public dependency on parser/VM internals or test-only work observers. Snapshot public signatures and cancellation semantics. | Open P18; internal snapshots are evidence for this design. |
| Ordinary package clients | Compile and run byte and string clients using only published candidate APIs, without InternalsVisibleTo. Preserve authoritative slices, owned results, limits and all four modes. | Existing friend-assembly probes remain internal evidence. |
| Foundation / compatibility | Strict BRE/ERE and composable GNU profiles have independent standards/Gnulib fixtures. Preserve inherited namespaces, A05 outcomes and old-client type identities. | Open N00–N05 and E03/E04. |
| Hardening / performance | Bounded differential/reducer corpus; malformed-input and hostile resource checks; reproducible allocations/timings on controlled hosts; complete broader main/release matrix and candidate pack verification. | Existing probes are a baseline; release qualification remains open. |
| Consumer migration | Validate ProcPs and DiffUtils, then CoreUtils and LineEditor. Migrate Grep last after command-level -P, performance and six-RID archives pass. Retire CommandFramework's production copy after known migrations pass. | Separate implementation/review milestones. |

The [native partial contract](PCRE-NATIVE-PARTIAL-CONTRACT.md) and
[literal partial extension](PCRE-LITERAL-PARTIAL.md) now supply reference and
bounded runtime evidence, now extended by [finite-regex propagation](PCRE-REGEX-PARTIAL.md). The v1 complete-match manifest remains fixed;
original declarations/defaults are retained within the reviewed 25-type
internal snapshot. The [atom/repeat extension](PCRE-ATOM-REPEAT-PARTIAL.md) now qualifies that next layer. Next: atomic/possessive and newline/grapheme partial execution before the remaining operation/API gates.
