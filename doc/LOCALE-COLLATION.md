# Pinned language collation and bracket parsing

This is step 3 of the [locale support plan](LOCALE-SUPPORT-PLAN.md#delivery-order).
It adds internal collation data and a strict BRE/ERE syntax representation,
**not public language-profile regex execution**. The four language profiles retain
their existing `scalar-v1` identities and public data-only capabilities.
Public compilation still rejects them; the existing C, C.UTF-8 and custom
scalar-provider paths are unchanged.

## Data authority and representation

The maintenance generator consumes the private `LC_COLLATE` files produced
by glibc 2.41 `localedef` from upstream commit
`74f59e9271cbb4071671e5a474e7d4f1622b186f`. The independent
[reference inventory](LOCALE-DATA-INVENTORY.md) pins the transitive source
closure and both compiled category hashes. The generator verifies the exact
compiled `LC_CTYPE` and `LC_COLLATE` hashes before interpreting the latter.
It does not read the invoking user's locale archive and does not interpret
arbitrary locale definitions. The pinned localedef interprets the source
directives; unsupported binary layouts, missing weights, conflicting
identities, invalid sequences and inventory disagreement fail extraction.

| Profile | Scalars with declared order | Multi-scalar elements | First-level equivalence groups |
| --- | ---: | ---: | ---: |
| en_US.UTF-8 | 50,711 | 868 | 37,428 |
| de_DE.UTF-8 | 50,711 | 868 | 37,428 |
| tr_TR.UTF-8 | 50,711 | 868 | 37,434 |
| cs_CZ.UTF-8 | 50,711 | 872 | 37,433 |

English and German use one identical table; Turkish and Czech have distinct
tables. Each includes all explicitly ordered valid scalars and all declared
contractions, verified against the independent source inventory. An element
contains its exact scalar sequence (one to three scalars), exact bracket
spelling, original wide-character regex collation-sequence position, full
first-level weight-vector equality identity, and the source weight rule index.
IDs are local to a single table. A first-level group represents equality of
the **entire** first-level weight vector (including an empty vector where
declared), not equality of the first weight alone. The separately retained
rule index is needed for later native GNU qualification. The extractor does
not claim the wide-character representation establishes multibyte GNU
equivalence parity. NUL has an order but no ordinary weight in the reference;
it receives a separate singleton group and remains forbidden in strict
patterns. Undeclared/unordered scalars do not acquire an invented order or
a shared equivalence group through the native undefined-weight fallback.

The source's internal identifiers are **not** aliases for regex names:
the four Czech sequences are `ch`, `cH`, `Ch`, `CH`, not `c-h` and its
variants. The common contractions include non-Latin and decomposed sequences.
There is no Unicode normalization, string sorting or accent stripping.
Case counterparts will be derived from the existing pinned simple-case
families component by component; this PR does not enumerate their cross
product or implement membership evaluation.

The [provenance manifest](../src/Internal/Locales/Collation/collation-data.json)
records compiled hashes, inventory inputs, reference and generator identities,
semantic and encoded table checksums and maximum length. Character data is
Unicode 16.0.0, while the common collation template identifies
`unidata-9.0.0.txt` with the pinned tailorings. Neither version stands for
the other.

### Storage

The three embedded Brotli resources total **61,108 bytes**. The uncompressed
format has a little-endian schema/count header, scalar-delta records followed
by sequence records in ordinal spelling order. Each record stores its
original order delta, primary-group delta (both zigzag-encoded), and rule byte;
all integer deltas use seven-bit encoding. The semantic digest instead hashes
length, each scalar, order, group and rule as little-endian 32-bit integers.
It checks the decoded model independently of the delta encoding.

Data loads lazily into private, frozen dictionaries, with bounded scalar
and sequence counts, order uniqueness, class counts, lengths, valid scalars
and end-of-stream validation. No locale is loaded on the old scalar-provider
path. Records expose read-only sequences. The source byte stream is not a
production glibc ABI dependency: the binary interpreter is maintenance-only.
The package includes the generated resources in its managed assemblies, the
manifest, the existing source manifest, the [locale-data notice](../licenses/Locale-Data.txt)
and the [Unicode notice](../licenses/Unicode-3.0.txt); no upstream executable,
binary locale archive, generator or additional runtime package is required.
The one-time managed allocation/initialization and cancellation cost must
still be measured when matching is enabled.

## Internal strict syntax rules

The existing shared parser has a deliberately internal named-profile path
for both BRE and ERE. It preserves ordinary members, character class terms,
named symbols, equivalence representatives and original range endpoints as
distinct syntax nodes. There is no implicit longest-element segmentation.
A locale bracket is not the existing one-unit executable bracket node.
At this checkpoint its execution was disabled rather than falling back to
scalar matching. The subsequent [matching foundation](LOCALE-MATCHING.md)
provides its internal execution path.

| Construct | Parsed representation |
| --- | --- |
| `[ch]` | Two ordinary members, `c` and `h`. |
| `[[.ch.]]` in Czech | One declared two-scalar symbol. |
| `[[=ch=]]` in Czech | One equivalence representative, not an endpoint. |
| `[[.é.]]` | Declared scalar symbol under the managed strict choice. |
| `[d-f]` | Original ordered scalar endpoints. |
| `[[.ch.]-h]` | Original sequence and scalar endpoints in the pinned Czech regex order. |
| `[^ch[.ch.]]` | Negation retained on the list; the two ordinary members and named element stay distinct. |

Strict ranges compare declared positions before considering case closure.
Equal endpoints are legal; reversed or unordered endpoints and class/equivalence
endpoints are rejected. Ordinary unordered scalars can still be literal list
members. Missing names, including internal source identifiers, produce
`UnsupportedCollatingElement` at the inner opener. Invalid range endpoints
and reversed ranges use the offending endpoint or outer bracket position.
All positions are in the original UTF-16 pattern; supplementary prefixes
are not counted as single UTF-16 units. The internal entry also checks
strict malformed UTF-16, embedded NUL and cancellation. No new public byte
pattern interface or source-coordinate policy is introduced here.

Strict named scalar symbols and the choice of primary-weight equality and
non-C range order are explicit managed policies, not universal POSIX
requirements. They are not the GNU parser policy.

## Independent reference checks

The native inventory already observes all 3,476 declared sequence occurrences
on both native implementations, including the rejected source identifiers.
The new [native probes](../tools/LocaleCollationData/native-probes.tsv) add
128 glibc BRE/ERE observations of the actual regex interfaces using the same
private locales. These are native results, not successful managed matches.

| Probe | Observed pinned glibc behavior / interpretation |
| --- | --- |
| `^[d-f]$` on é | Matches all four locales; order is not ordinal. |
| `^[[=e=]]$` on é and E | Matches all four; equivalence differs from literal equality. |
| `^[[=I=]]$` on ı and i | Turkish distinguishes the two primary groups, unlike the other three locales. |
| `^[[.ch.]-h]$` on ch in Czech | Matches; the reverse endpoint order gives `REG_ERANGE`. Preserve regex collation positions instead of assuming the result of general string sorting. |
| `^[[=ch=]]$` on CH in Czech | No match; no universal case-expanded equivalence claim. |
| `^[[.é.]]$` on é | `REG_ECOLLATE` for all four; the strict scalar-symbol choice is not GNU parity. |

Native comparisons for new language-specific matching and the thirteen
canonical GNU profiles remain separate later work. In particular, included
Gnulib's lack of collation support is not silently treated as agreement.
Thirty managed outcomes check every declared spelling and representative in both
grammars, reject source identifiers, validate semantic/resource digests,
and exercise order, primary groups, missing names, mixed endpoints,
negative lists and diagnostics. They do not claim runtime conformance
for the new profiles. This checkpoint required 16,043 outcomes across 47 subsets.

## Reproduction

On the same reference build as the [locale inventory](LOCALE-DATA-INVENTORY.md#reference-identities),
with the pinned clean source checkout and .NET 10:

```sh
sh tools/LocaleCollationData/run.sh /path/to/glibc-2.41 /path/to/generated-collation
```

Compare all four outputs with `src/Internal/Locales/Collation`. The wrapper
revalidates the source/element inventory, compiles private locale categories,
checks the native probe transcript for both grammars and rejects a corrupt
compiled collation file. The C# generator's low-level input is the exact
pinned localedef layout; it is neither a generalized locale-file loader nor
a substitute for the wrapper. The existing source and character tables,
profile IDs, public capabilities and package version are unchanged.

The subsequent [internal matching foundation](LOCALE-MATCHING.md) implements
bounded variable-width bracket traversal and matching,
including all alternative widths, case/equivalence membership, selection,
backreferences and resource accounting. No language matching capability
should be enabled until those gates and the separate native qualification
are satisfied.
