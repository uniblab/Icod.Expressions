# Locale support beyond C and C.UTF-8

This is the intended design and delivery contract for the next locale phase.
The original design record adds no implementation by itself. The linked
inventory and scalar/profile work record the completed development checkpoints.
The [completed C/C.UTF-8 milestone](POSIX-GNU-CONFORMANCE-MATRIX.md) remains
the shipped boundary. The initial goal is a small, explicit catalog of
reproducible UTF-8 locale profiles for strict BRE/ERE and the GNU provider,
including language-specific collation and multi-scalar collating elements.

## Decisions and compatibility

| Decision | Intended contract |
| --- | --- |
| Runtime dependencies | Embed generated, immutable data for the initial catalog. Matching requires no native library, installed locale, ICU, network access or additional runtime package. |
| Selection | Select a named, versioned profile explicitly at compilation. Compiled expressions retain that profile and can be shared across threads. `CurrentCulture`, `LANG`, `LC_ALL`, `LOCPATH` and process locale changes never select or mutate it. |
| Categories | Each initial profile binds `LC_CTYPE` and `LC_COLLATE` from the same named reference locale and data revision. Mixing categories from different locales is outside the first catalog. Other `LC_*` categories are outside the regex API. |
| Existing strict callers | Preserve `Locale.C = 0`, `Locale.CUtf8 = 1`, default C behavior and the existing options/provider names. Neither existing profile acquires language-specific collation. |
| Existing GNU callers | Preserve default C, the thirteen syntax profiles, legacy providers and explicit custom character-provider construction. A locale changes character/collation policy, not syntax-bit composition or register selection. |
| Portability | A profile ID denotes identical data and managed rules on all supported .NET versions, operating systems and architectures. It does not mean the host's similarly named locale or .NET culture. |
| Unsupported names | Resolve only catalog IDs and explicitly listed aliases. Unknown names, versions and codesets fail configuration; there is no parent-language, host-culture or C fallback. |

The GNU C Library distinguishes
[character classification from collation](https://sourceware.org/glibc/manual/latest/html_node/Locale-Categories.html).
The engine must keep these responsibilities separate too. A language name
does not imply an alphabet restricted to that language; membership comes
from the pinned `LC_CTYPE` data for the whole scalar domain.

### Public API direction

The [implemented foundation](LOCALE-PROFILES.md) uses `Locales.Profile` and
`Locales.Profiles` for immutable descriptors and explicit catalog lookup,
shared by strict and GNU selection. The descriptor identifies the canonical
name, data revision, managed policy revision and qualified capabilities.
The foundation documents the current API and its data-only capability gates.

Strict options provide an optional typed profile selector. When absent,
the existing `Locale` enum selects C or C.UTF-8 exactly as today. When present,
the descriptor is the authoritative selector; the legacy enum remains
validated but is a fallback only. This precedence must be documented and
tested, including a nondefault enum value with an explicit profile. Do not
grow the enum for every language, infer a profile from a string culture name,
or silently change what an existing enum value means.

GNU construction provides the distinct `ForLocale` factory. It must not accept
both a catalog profile and an unrelated custom character provider in the same
configuration. Prefer a named factory over an overload that would make an
existing constructor call with `null` ambiguous. The existing
[`IRegularExpressionCharacterClassProvider`](../src/RegularExpressions/IRegularExpressionCharacterClassProvider.cs)
remains source-compatible; adding sequence methods to that interface would
break its implementers. Keep its existing scalar adapter and custom-provider
semantics. In particular,
[`UnicodeRegularExpressionCharacterClassProvider`](../src/RegularExpressions/UnicodeRegularExpressionCharacterClassProvider.cs)
continues to supply .NET culture-based managed behavior; it is not a catalog
locale, a portable data snapshot or evidence of native GNU locale parity.

## Initial catalog and data authority

The first four targets are deliberately finite. **Scalar data is now available
through immutable profiles; matching remains unsupported for all four.** Existing C and C.UTF-8 remain supported on their own
contracts. A character-only development checkpoint is not a supported
language locale: the corresponding collation work must also pass its gates.

| Planned canonical name | Purpose of qualification | Pinned locale source |
| --- | --- | --- |
| `en_US.UTF-8` | Shared international character data and baseline language collation | [en_US](https://github.com/bminor/glibc/blob/74f59e9271cbb4071671e5a474e7d4f1622b186f/localedata/locales/en_US) |
| `tr_TR.UTF-8` | Locale-specific dotted/dotless I case relationships and tailored ordering | [tr_TR](https://github.com/bminor/glibc/blob/74f59e9271cbb4071671e5a474e7d4f1622b186f/localedata/locales/tr_TR) |
| `de_DE.UTF-8` | Non-ordinal ranges, equivalence weights and distinctions between collation and case expansion | [de_DE](https://github.com/bminor/glibc/blob/74f59e9271cbb4071671e5a474e7d4f1622b186f/localedata/locales/de_DE) |
| `cs_CZ.UTF-8` | Tailored ordering and the declared `ch`, `cH`, `Ch` and `CH` collating elements | [cs_CZ](https://github.com/bminor/glibc/blob/74f59e9271cbb4071671e5a474e7d4f1622b186f/localedata/locales/cs_CZ) |

The initial reference is upstream glibc **2.41**, commit
`74f59e9271cbb4071671e5a474e7d4f1622b186f`. This is a new catalog-data baseline,
not a regeneration of the existing
[Debian-generated C.UTF-8 snapshot](POSIX-C-UTF8.md#reproducing-the-data).
Record Unicode and collation-data versions separately from the glibc version;
for example, this revision's
[shared character source](https://github.com/bminor/glibc/blob/74f59e9271cbb4071671e5a474e7d4f1622b186f/localedata/locales/i18n_ctype)
has stale Unicode 14.0.0 identification fields, while its actual character
data and generator inputs identify Unicode 16.0.0. The
[pinned inventory](LOCALE-DATA-INVENTORY.md#source-and-version-inventory)
records the discrepancy and the independent collation provenance. Do not substitute the current .NET Unicode tables,
CLDR/ICU data or a newer distribution's locale archive under the same ID.

Each generated profile needs a checked-in provenance manifest: source commit,
all transitive locale/charmap inputs and their checksums, reference libc build
and `localedef` options, generator revision, Unicode/collation revisions,
canonical name and aliases, data and policy IDs, table checksum, maximum
element length, and applicable licenses/notices. The generator must fail on
unhandled source directives, duplicate/conflicting names, invalid scalar
sequences or incomplete data. Review redistribution terms for every included
input before embedding it; maintenance tooling is not a production dependency.

The catalog starts with UTF-8 codesets and no locale modifiers. The public
canonical spelling uses `.UTF-8`; any accepted spelling aliases must be
enumerated in the manifest and tested. Host alias files are never consulted.
Keep old published profile identities immutable. A data or policy change
requires a new identity, evidence and release notes; an unversioned lookup,
if offered, must have a documented package-version binding rather than fetch
the host's latest locale.

## Character and input semantics

| Concern | Intended rule |
| --- | --- |
| Classes | Generate all twelve standard classes over valid scalars from the profile's `LC_CTYPE`. Additional class names are supported only when enumerated and qualified for that profile. Do not assume .NET category membership, Unicode decimal digits or C.UTF-8's two extra names. |
| Strict case comparison | Preserve the current managed principle: symmetric, transitive families of the selected locale's simple upper/lower mappings. Apply consistently to literals, brackets, named classes, prefix optimization and BRE backreferences. |
| Turkish I | The pinned Turkish mappings distinguish the `I`/`ı` family from `i`/`İ`. Never reuse the C.UTF-8 four-member I family for this locale. Test both pattern/subject directions. |
| GNU Turkish line searches | Keep the [earliest eligible match](GNU-LOCALE-EXECUTION.md#turkish-leftmost-selection) in the complete subject, including when native folded forward search skips an exact success. Preserve source widths and selection when suppressing captures. |
| GNU case comparison | Qualify named-profile behavior against the separate native GNU targets below. Strict case closure is not automatically GNU parity. Any required GNU-specific comparison adapter must remain separate from strict policy; inherited managed deviations require explicit review before being extended to a new locale. |
| GNU quoted letters | [A10 applies to these four profiles](GNU-LOCALE-QUOTED.md). Recognize operators from the original spelling and syntax, then compare literal letters using the selected GNU case policy. |
| Literal equality | Locale sorting or primary-weight equivalence does not make ordinary literals accent-insensitive. Simple case matching does not expand sharp S to `ss` or normalize composed/decomposed text. |
| GNU words | Use the selected profile's alphanumeric membership plus underscore for word characters. Assertions still examine adjacent decoded scalars, not collating-element segments or graphemes. |
| Decoding | Preserve the independently selected string/raw-byte/UTF-8 input policy. A locale name never changes byte decoding or transcodes the pattern or subject. |
| Source values | Return original UTF-16 offsets for strings and original byte offsets/values for byte input, including prepared inputs and captures. A multi-scalar element must not create synthetic capture text. |

Raw bytes still represent scalar values 0–255, rather than bytes in a new
locale-specific code page. Native UTF-8 comparisons cover valid UTF-8, not
that raw-byte interpretation. Malformed UTF-8 retains the existing
[preserve/replace/throw contract](INPUT-DECODING.md) under all four
[internally tested language profiles](LOCALE-INPUT.md). Preserved opaque units
cannot participate in named classes, case families or collation sequences;
valid private-use characters remain distinct from them. Replacement is an
ordinary U+FFFD scalar with the original source width. Keep existing handling
of malformed string input, strict pattern validation, embedded NUL and newline
flags. Legacy codesets, normalization, grapheme atoms and full multi-character
case folding are outside this phase.

## Collation and variable-width brackets

Full locale support requires a distinct internal collating-element model:
nonempty scalar sequence, accepted bracket name(s), range-order position,
equivalence membership and case counterparts. Store the reference data needed
to reproduce regex collation; a general-purpose string sort key or
`CompareInfo.IgnoreNonSpace` is not a substitute. A sequence can have several
collation weights without creating extra input characters or a case expansion.
Accepted symbol spellings must be verified independently of the locale
source's internal identifiers and element sequences.

[Issue 8 XBD 9.3.5 and 9.4.5](https://pubs.opengroup.org/onlinepubs/9799919799/basedefs/V1_chap09.html#tag_09_03_05)
leave non-POSIX-locale ranges and selected multi-character list behavior
unspecified. The following strict rules are explicit managed choices, to be
recorded with those classifications rather than claimed as portable POSIX
requirements. GNU observations need their own expectations.

| Construct | Intended strict named-profile behavior |
| --- | --- |
| Ordinary literals and list members | Match the scalar itself, with locale simple-case closure when enabled. `[ch]` remains a choice of `c` or `h`; defining a `ch` element does not combine those two list members. |
| Dot and named character classes | Consume one decoded unit; classes accept only valid scalars. Defining a contraction does not turn dot or `[[:alpha:]]` into a multi-scalar atom. |
| Collating symbols | Resolve a declared element and consume its complete sequence. A missing element is a compile diagnostic at the original pattern position, never a literal fallback. |
| Equivalence expressions | Match the profile's declared primary-weight equivalence set, including declared multi-scalar elements where applicable; use explicit data, not blanket accent removal. |
| Ranges | Use the profile's regex collation-sequence positions, not code-point order, folded endpoints or whole-string lexical comparison. Include qualifying scalar and declared multi-scalar elements between the original endpoints; reject reversed endpoints before case closure. Retain the existing rejection policies for class/equivalence endpoints. |
| Case closure and negation | Expand positive membership through locale simple-case counterparts after constructing the original set. Negated lists consume one decoded unit only, applying the inverse scalar membership and existing opaque-unit policy; they never consume a multi-scalar contraction. Preserve LF exclusion under `NewLineSensitive`. |

For positive lists, retain every eligible consumption length at a position.
An explicit element and a single scalar can share a prefix. A local
longest-element rule must not discard the shorter path that allows the rest
of the expression to match. Do not globally segment the subject into maximal
collating elements. Negated lists' one-unit choice above is a deliberate
boundary where Issue 8 permits multi-character behavior to vary; native GNU
handling must be measured and, if different, represented separately.

For a multi-scalar element, strict case counterparts are component-wise simple
case families, preserving the scalar count. A case counterpart need not be a
separately declared collating symbol. Evaluate those possibilities through
bounded traversal rather than materializing every combination in advance.

One bracket occurrence counts as one repetition even when it consumes several
scalars. Captures and backreferences retain the original full sequence.
Selection still uses the existing whole-match, subexpression, repeated-history
and [shortest/greedy policies](POSIX-SHORTEST.md), comparing complete candidate
spans rather than the number of collation weights. GNU register selection and
[complete-span normalization](GNU-CAPTURE-RESULTS.md#complete-span-normalization) remain GNU
policies. Empty elements are forbidden; element matching cannot cross an
opaque unit, source boundary or invalid starting position.

### Required engine work

Before step 3, the scalar [parser](../src/Internal/Parsing/Parser.cs) represented
a range endpoint as a `Rune` and rejected names containing more than one scalar. The
[bracket matcher](../src/Internal/Matching/Nodes.cs) tests scalar membership
and advances one unit. Extending the current provider's `Compare(Rune, Rune)`
cannot implement the design above.

Step 3 adds internal element lookup and generalized strict range endpoints.
Step 4 adds bounded sequence traversal and bracket transitions, carrying
alternative consumed widths through the shared matcher and selectors. It keeps
current C/C.UTF-8 and custom scalar
providers on compatible paths. Broader qualification must continue auditing literal-prefix/first-set optimizations,
exact/nonzero search starts, backreferences and capture histories for invalid
one-unit assumptions. Prepared text owns decoding/source maps independently
of the compiled locale; do not cache locale segmentation into shared input.

Charge candidate traversal, case/equivalence enumeration, new transitions and
history work to matching limits, and check cancellation within bounded loops.
Record data size, initialization cost, allocation and cancellation latency.
Do not add an uncharged expansion step or imply linear matching or a hard heap
bound. Compile/data-generation work needs its own bounded validation; the
existing match budget is not a limit on all preparation work.

## Independent qualification and release gates

Keep three authorities separate. Strict fixtures derive required behavior
from Issue 8 and label every managed choice, undefined construct and
unspecified result. Data tests derive class/case/collation expectations from
the pinned reference locale. Native observations record an exact executable,
build, data identity and returned source spans; native output never overwrites
the strict column.

The reference target for new GNU named-locale collation is glibc 2.41 using
the pinned GNU syntax compositions. Included Gnulib remains a separate
build-specific compatibility target; a missing collation capability in that
build does not define the strict locale's language or become a false parity
claim for the richer glibc implementation.

The existing included-Gnulib runner pins
`fb7312fa8d3df29f0ca0678f669b9a5b88a078ec` and
[forces C](../tools/GnuNewlineConformance/profile-oracle.c). Retain it for
syntax identity and regression evidence. Locale qualification must additionally
distinguish that standalone build from the glibc 2.41 implementation: the
[glibc collation implementation](https://github.com/bminor/glibc/blob/74f59e9271cbb4071671e5a474e7d4f1622b186f/posix/regcomp.c)
has libc-specific range, symbol and equivalence paths. Do not assume an
included-Gnulib build exercises those paths or relabel libc observations as
Gnulib parity. Use separately identified native runners for both builds,
with the pinned syntax compositions where system macros differ. Unsupported
native capabilities must be reported, not silently skipped as agreements.

Reference tools must load the exact compiled locale data and fail if it is
unavailable or different. Isolate native locale state in separate processes
or explicit locale objects, selecting it consistently for compilation and
execution. Do not mutate process locale concurrently. The managed engine
never invokes these tools at runtime.

| Gate | Required evidence before a profile is called supported |
| --- | --- |
| Data identity and regeneration | Complete provenance/license manifest; reproducible table checksum; independent exhaustive scalar class/simple-case comparison; declared element, range-order and equivalence inventory. |
| Case and classification | Both grammars, case on/off, all classes and complements; Turkish pairs, uncased letters, supplementary scalars and ASCII-looking locale differences; literals, optimizations and BRE references agree on the selected policy. |
| Collation | Every declared element/name; positive/negative lists; scalar and multi-scalar endpoints; reversed/equal endpoints; equivalence sets, contraction prefixes and ambiguous widths. Include independent expectations beyond a round trip through generated tables. |
| Selection and coordinates | Whole and all group spans for nested/repeated/empty captures, shortest/greedy ERE, BRE references, GNU references/registers, suppression, all search starts and execution flags across string, UTF-8, raw and prepared input. |
| Composition and operations | All thirteen canonical GNU configurations where syntax permits each construct; independent strict/native columns; no unclassified differences. Concurrent different profiles, sync/async cancellation, finite work limits, malformed bytes, LF/custom GNU separators and package-only use retain their contracts. |
| Regressions and platform scope | Existing C/C.UTF-8, original API/source and frozen qualification gates pass. New tests and native observations have separate counted subsets and capability boundaries, exercised on the supported .NET/OS/architecture matrix. |

The [package checks](LOCALE-PACKAGE.md) verify the six catalog entries,
the embedded tables and the public provider restrictions on each target.
Enabling matching requires a versioned policy and positive public-provider
checks for each newly supported profile and grammar.

The original 15,969 managed outcomes and 9,743,050 GNU native observations
remain the [closed milestone's inventory](POSIX-GNU-CONFORMANCE-MATRIX.md#qualification-boundaries-and-inventory).
They are not evidence that language-profile matching works. The original
design PR changed no totals or package claims; the scalar foundation has its
own additive evidence and package manifests. Native GNU parity for a
new locale requires fixing or explicitly accepting each difference, including
any inherited strict/managed case, capture or collation policy; C-locale
agreement alone is insufficient.

## Delivery order

| Step | Deliverable and exit condition |
| --- | --- |
| 1. Reference inventory and provenance | [Recorded inventory](LOCALE-DATA-INVENTORY.md): four pinned-source UTF-8 locales, exact inputs/notices, scalar snapshots, declared/accepted element names and separate native capability observations. Strict/native classification rules remain independent. No public locale-support claim. |
| 2. Profile selection and scalar data | [Implemented foundation](LOCALE-PROFILES.md): immutable versioned descriptors, capability gates, existing C/C.UTF-8 selection and pinned scalar tables. Language profiles expose data queries and reject compilation. Strict closure and raw native mappings remain separate. |
| 3. Collation representation and parsing | The [collation foundation](LOCALE-COLLATION.md) supplies pinned order, equivalence and element data, internal strict BRE/ERE endpoints, an independent element inventory and original-coordinate diagnostics. |
| 4. Matching and selection | [Internal strict matching foundation](LOCALE-MATCHING.md): variable-width bracket paths, case/equivalence membership, backreferences, capture selection, coordinate checks and bounded traversal. [Expanded selection and resource qualification](LOCALE-QUALIFICATION.md) covers independent partitions, compact scalar weights and measured nested searches. Public enablement remains gated. |
| 5. GNU composition and release qualification | [Internal GNU brackets](GNU-LOCALE-BRACKETS.md), [capture selection](GNU-LOCALE-SELECTION.md), [execution flags and boundaries](GNU-LOCALE-EXECUTION.md) and [quoted letters](GNU-LOCALE-QUOTED.md) cover all 13 syntax compositions against glibc with separate included Gnulib evidence. [Managed input tests](LOCALE-INPUT.md) and [operation tests](LOCALE-OPERATIONS.md) cover malformed subjects, work limits, cancellation and concurrent reuse across strict and GNU grammars. [Package checks](LOCALE-PACKAGE.md) enforce the current capability boundary. |

Steps may be split into reviewable PRs. A later catalog expansion requires
the same gates for each additional profile; it is not enabled by finding a
locale installed on a developer's machine. Arbitrary locale-file loading,
mixed-category profiles, non-UTF-8 codesets, normalization/grapheme/full-fold
matching and native ABI/global-locale emulation remain separate design work.
