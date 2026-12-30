# Pinned locale data and native capabilities

This completes the reference-inventory step of the
[locale-support plan](LOCALE-SUPPORT-PLAN.md#delivery-order). It records inputs
and native observations for the four planned UTF-8 profiles. It does not add
a selectable locale, runtime table or managed conformance claim. The shipped
[C/C.UTF-8 milestone](POSIX-GNU-CONFORMANCE-MATRIX.md) retains its scope and counts.

The subsequent [immutable profile foundation](LOCALE-PROFILES.md) packages
pinned scalar data and its Unicode notice. This reference inventory remains
unchanged evidence for that work; it does not qualify language-profile matching.

## Reference identities

| Component | Recorded reference |
| --- | --- |
| Locale source | Upstream glibc 2.41, commit `74f59e9271cbb4071671e5a474e7d4f1622b186f` |
| Locale compiler and libc runtime | Debian glibc `2.41-12+deb13u6`, Linux x64 |
| C compiler | Debian GCC `14.2.0-19`, version 14.2.0 |
| Included regex implementation | Gnulib `fb7312fa8d3df29f0ca0678f669b9a5b88a078ec`, configured with `--with-included-regex` |
| GNU syntax selection | All thirteen masks from the [pinned inventory](../tests/Gnu/canonical-profiles.json), passed explicitly to each implementation |
| Locale compilation | Private files from `localedef --no-archive --no-warnings=ascii`, explicit pinned UTF-8 charmap and locale input, with `I18NPATH` pointing at that checkout |

The **locale inputs** are pinned to the upstream commit. The **executables**
are the distribution builds identified above; this is not a build of an
unmodified upstream libc. These identities must not be conflated. Native
processes use the private `LOCPATH`, select the named `LC_CTYPE` and
`LC_COLLATE` before compilation and execution, and keep other categories in C.
Host locale archives, current .NET culture and localized diagnostic messages
do not supply the reference data. A missing locale or non-UTF-8 codeset fails
the runner.

Compiled reference names are `icod_<source-commit>_<canonical-name>`, for
example `icod_74f59e9271cbb4071671e5a474e7d4f1622b186f_en_US.UTF-8`.
These private names prevent fallback to an installed `en_US` locale when a
reference file is missing. Both required category files must exist before
observation. They are maintenance identities, not new public catalog aliases.

## Source and version inventory

The checked-in [source manifest](../tools/LocaleInventory/reference/source-inventory.json)
records **32 files**, with byte lengths, pinned Git blob identities and SHA-256
checksums. It includes each `copy`/`include` edge and its source line.

| Input group | Distinct files | Interpretation |
| --- | ---: | --- |
| Locale definitions and transitive imports | 19 | Each profile has a 16-file closure; their union has 19 files. Includes shared classification, collation and transliteration inputs. |
| UTF-8 charmap | 1 | Explicit source input, including its historic `mb_cur_max` declaration; this does not change managed UTF-8 decoding. |
| Unicode derivation inputs, generator sources and notice | 9 | Audit/provenance only. No upstream Python generator is executed. |
| `COPYING`, `COPYING.LIB`, `LICENSES` | 3 | Upstream licensing context, not a blanket license assignment to every input. |

The closure is deliberately conservative: it follows whole files, including
categories and transliterations that regex does not use. It is not a
category-aware locale parser, collation-weight interpreter or complete
inventory of glibc's build system. `localedef` interprets the pinned inputs.
Unknown/missing input paths, changed tracked inputs and untracked substitutes
are rejected before locale compilation. A future managed table generator must
add its own directive/weight validation rather than reuse this scanner as a
locale interpreter.

The character data is **Unicode 16.0.0**. The pinned
[Unicode-generation Makefile](https://github.com/bminor/glibc/blob/74f59e9271cbb4071671e5a474e7d4f1622b186f/localedata/unicode-gen/Makefile)
sets that version, and `DerivedCoreProperties.txt` and the table-body comments
agree. The `i18n_ctype` identification fields and an older generated-file
comment still say **14.0.0**. Treat those as stale metadata, not the data
version. The native inventory also observes the Unicode 16 character U+1C89
and its lowercase U+1C8A.

Collation has a separate history: `iso14651_t1_common` identifies its common
template as generated from `unidata-9.0.0.txt`, with the pinned locale
tailorings layered on top. That marker does not make all locale categories
Unicode 9, nor does character data at Unicode 16 imply a Unicode 16 collation
table. Preserve both provenance records and the actual file hashes.

### Declared elements

The [element inventory](../tools/LocaleInventory/reference/elements.tsv)
contains each source identifier, UTF-8 sequence, scalar count and declaration
location. These are source declarations; accepted regex spellings are measured
separately below.

| Planned profile | Declared multi-scalar elements | Maximum scalars | Additional tailoring |
| --- | ---: | ---: | --- |
| `en_US.UTF-8` | 868 | 3 | Shared common-template elements |
| `tr_TR.UTF-8` | 868 | 3 | Turkish case mappings and ordering |
| `de_DE.UTF-8` | 868 | 3 | Shared common-template collation |
| `cs_CZ.UTF-8` | 872 | 3 | Adds the four case variants of `ch` |

The shared elements include decomposed sequences from several scripts. Full
locale support therefore needs the general variable-width design, even for
the English and German targets; a special case for Czech `ch` is insufficient.

## Character data and notices

The native maintenance oracle visits every valid scalar, including U+0000,
and excludes surrogates. It records fourteen class descriptors, raw simple
uppercase/lowercase mappings, class counts and mapping-edge counts. For each
profile it hashes a 13,344,768-byte stream: ascending scalars, with a
little-endian 32-bit class mask, uppercase value and lowercase value per
scalar. Bit order is the `classes` array in the
[oracle](../tools/LocaleInventory/oracle.c). These are raw mappings, not the
managed transitive case closure.

The twelve standard class memberships agree across these four data snapshots.
The shared English/German/Czech streams have the same digest; the Turkish
stream differs in its I mappings. Both additional `wctype` names exist, while
native regex compilation rejects the sampled `[[:combining:]]` construct.
Data availability alone is not regex syntax support. The data stream comes
from the glibc character interface used as the shared locale reference, not
from a second independent Gnulib character-data generator.

| Material | Observed notice and handling |
| --- | --- |
| The 19 locale/import files | Each carries glibc's notice that FSF claims no copyright interest in the locale data, together with its qualification concerning other applicable licensing. Record that notice; do not replace it with an unsupported public-domain claim. |
| Unicode source data and derived material | The pinned `unicode-license.txt` supplies Unicode License V3. Its [full notice](../tools/LocaleInventory/UNICODE-LICENSE.txt) accompanies this inventory. Retain the required notice with future generated distributions. |
| Upstream generators/library context | The manifest identifies the sources and glibc's `COPYING`, `COPYING.LIB` and `LICENSES`. Hashing those files does not import their code or turn every source into one license. |
| Native build tools and Gnulib tests | Upstream code stays in temporary reference checkouts/builds. No Gnulib test source, locale binary or native library is added to the managed package. |

Before generated profile data is packaged, its PR must carry the reviewed
notice bundle into the package and preserve the manifest's derivation inputs.
This inventory does not authorize dropping upstream notices or remove the
library's existing license.

## Native capability observations

The [native report](../tools/LocaleInventory/reference/native-capabilities.json)
contains **16,544 observations**, separately identified by locale and engine:

- **2,640 feature observations:** 22 probes through two POSIX interfaces and
  thirteen GNU syntax masks, on four locales and two implementations.
- **13,904 collating-symbol observations:** every declared element tested with
  its source identifier and actual sequence, through GNU PosixBasic on both
  builds. Four locales contribute 3,476 element occurrences per spelling/build.

The feature results include raw whole/group byte spans and compile diagnostics.
The element report records result/width counts, unexpected widths and a SHA-256
digest of every individual transcript. Reproduction writes the complete
transcripts outside the repository. Do not count these as additional managed
xUnit outcomes or add them to the closed C-locale GNU qualification total.

| Selected probe | glibc regex | Included Gnulib regex |
| --- | --- | --- |
| Shared element sequences as collating symbols | All 868 match their complete source sequence | All 868 report `REG_ECOLLATE` |
| Czech `[[.ch.]]` on `ch` | Matches bytes `[0,2)` | `REG_ECOLLATE` |
| Czech `[[.c-h.]]` on `ch` | `REG_ECOLLATE` | `REG_ECOLLATE` |
| `[[=e=]]` on `é`, GNU PosixBasic | Matches `[0,2)` in all four locales | No match |
| Ordinary `e` on `é` | No match | No match |
| Folded `I` on `i`, Turkish | No match | No match |
| Folded `I` on `ı`, Turkish | Matches `[0,2)` | Matches `[0,2)` |
| Folded `k` on Kelvin sign, GNU PosixBasic | No match | No match |
| Folded sharp S on capital sharp S, GNU PosixBasic | No match | No match |

All 868 shared source identifiers are rejected as regex collating-symbol
spellings. glibc accepts their actual sequences and returns full widths of
three, four, six, eight or nine bytes. Czech adds four accepted two-byte
sequences. No successful element observation has a partial width. In the
selected Czech capture probe on `xch`, glibc returns `[1,3)` for both the whole
match and group 1; included Gnulib rejects the symbol.

Both oracle builds lack `REG_MINIMAL`; they do not establish Issue 8 shortest
matching. The descriptor also records native offset width and the Emacs
header macro. System glibc's Emacs macro differs from the pinned Gnulib
composition, so the runner passes the canonical mask explicitly. A compile
error, a successful no-match and a matching result remain different outcomes.
There is no claim of universal glibc/Gnulib parity or utility emulation.

## Reproduction and next work

Use Linux with the recorded glibc/localedef reference, a C compiler, Git,
autotools/make and .NET 10. The wrapper builds two distinct oracles and checks
that the Gnulib executable actually defines the included regex symbol. It
verifies the source commit and frozen test-source blob, then builds the
`regex` module with its required dependencies. Both oracle descriptors must identify the
expected build and compatible syntax-bit layout; supplying the libc oracle
as the Gnulib oracle fails.

The wrapper's negative checks also require rejection of a wrong source
revision, modified tracked input, missing private categories/locales and an
altered inventory record. These are tool checks, separate from the managed
library's xUnit inventory.

The larger upstream `regex-tests` helper build on this reference host fails
on an unavailable `S_TYPEISTMO` macro in `same-inode.h`. The inventory runner
therefore imports `regex` directly; it does not patch upstream test sources
or claim to rerun that complete upstream suite. The existing frozen runner,
managed tests and CI workflows retain their own validation scopes.

From the repository root, with a clean upstream checkout at the recorded
glibc commit and an output directory outside the repository:

```sh
sh tools/LocaleInventory/run.sh /path/to/glibc-2.41 /path/to/locale-inventory
dotnet tools/LocaleInventory/bin/Release/net10.0/LocaleInventory.dll \
  verify tools/LocaleInventory/reference /path/to/locale-inventory
```

`sources SOURCE OUTPUT` can reproduce the source/element inventory without
native compilation. `observe SOURCE OUTPUT LOCALE_ROOT LIBC_ORACLE GNULIB_ORACLE`
is the lower-level interface for already prepared reference tools. It is not
a substitute for the wrapper's source/linkage checks. `verify` compares the
three checked-in inventory files exactly, including source/tool identities,
runtime/compiler labels, locale-file hashes and transcript digests. Another
reference build needs an explicitly reviewed record, not a silent update.
`oracle-binaries.sha256` identifies each run's executables separately; temporary
debug/build paths may change those binary hashes without changing capabilities.

The next step after this inventory was the plan's [scalar-data/profile work](LOCALE-PROFILES.md):
generate and independently verify immutable class/simple-case data, preserve
distinct strict and GNU comparison policies, and design the typed profile
selection surface. Collation weight interpretation and multi-scalar parsing
are now recorded in the [collation foundation](LOCALE-COLLATION.md); matcher
changes, broader selection matrices and release qualification remain later
steps. All four language profiles remain unsupported until their full gates pass.
