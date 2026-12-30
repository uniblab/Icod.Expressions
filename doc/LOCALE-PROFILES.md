# Immutable locale profiles and pinned scalar data

`Icod.Expressions.Locales.Profile` is an immutable, versioned descriptor with
character-class queries, directed simple upper/lower mappings and managed
symmetric case closure. `Profiles` supplies a finite catalog. These APIs are
part of current development; they do not describe every previously published
alpha package.

| Profile | Scalar data | Strict BRE/ERE compilation | GNU factory compilation |
| --- | --- | --- | --- |
| `Profiles.C` | ASCII classes and case mappings | Existing invariant C policy | Existing invariant C policy |
| `Profiles.CUtf8` | Pinned Unicode 16.0.0 classes and case mappings | Existing managed C.UTF-8 policy | Unavailable |
| `Profiles.EnUsUtf8` | Pinned en_US.UTF-8 character data | Unavailable | Unavailable |
| `Profiles.TrTrUtf8` | Pinned tr_TR.UTF-8 character data, including separate I families | Unavailable | Unavailable |
| `Profiles.DeDeUtf8` | Pinned de_DE.UTF-8 character data | Unavailable | Unavailable |
| `Profiles.CsCzUtf8` | Pinned cs_CZ.UTF-8 character data | Unavailable | Unavailable |

The four language profiles currently have only `CharacterClasses`,
`SimpleCaseMappings` and `CaseClosure` capabilities. They are **data-only**:
they do not enable language-specific ranges, equivalence classes, contractions
or matching. Selection of one for compilation throws `NotSupportedException`
before pattern parsing. No scalar-order or host-locale fallback is used.

## Catalog and identity

```csharp
using System.Text;
using Icod.Expressions.Locales;

var profile = Profiles.Get( "tr_TR.UTF-8" );
var same = Profiles.GetById( profile.Id );
var capital = profile.ToUpper( new Rune( 'i' ) ); // U+0130
var equivalent = profile.AreCaseEquivalent( new Rune( 'I' ), new Rune( 'i' ) ); // false
var alpha = profile.IsCharacterClass( new Rune( 'é' ), "alpha" ); // true
```

`Name`, `DataRevision`, `PolicyRevision`, `Version`, `Id`, source revision,
Unicode version, raw-data/case-closure digests and capabilities are read-only.
The canonical identity is `Name@DataRevision+PolicyRevision`. The data revision
contains glibc 2.41 and the full source commit
`74f59e9271cbb4071671e5a474e7d4f1622b186f`. Policies are `c-v1`, `c-utf8-v1`
and `scalar-v1`. A published identity must retain its data and policy; an update
needs a new identity and explicit catalog registration.

`Profiles.All` and every `CharacterClassNames` list are read-only collections.
Profiles cannot be constructed or modified through the public API. Catalog
lookups return the same registered object. Names and IDs use ordinal, exact
comparisons. The only aliases are `POSIX` for C and `C.utf8` for C.UTF-8;
the [generated manifest](../src/Internal/Locales/character-data.json) records them.
Unknown names, versions, spellings, modifiers and codesets throw
`ArgumentException`; null arguments throw `ArgumentNullException`.
There is no BCP 47 conversion, case normalization, parent-language lookup or
consultation of `CurrentCulture`, `LANG`, `LC_ALL` or installed locale files.

## Scalar semantics

| Operation | Contract |
| --- | --- |
| `IsSupportedClass` | Exact lowercase name from the profile's list; no culture conversion |
| `IsCharacterClass(value, name)` | Raw pinned `LC_CTYPE` membership; unknown names return false |
| `IsCharacterClass(value, name, true)` | Membership in any member of the managed symmetric case family |
| `ToUpper` / `ToLower` | Raw directed one-scalar mappings; no closure, normalization or string expansion |
| `AreCaseEquivalent` | Symmetric transitive closure of simple mappings, under the managed strict policy |

All twelve standard classes are present. The five Unicode-data profiles also
expose `combining` and `combining_level3` for scalar queries. Native regex
acceptance of those names is a separate matter, as the
[native inventory](LOCALE-DATA-INVENTORY.md#character-data-and-notices) records.
C keeps ASCII membership; Unicode profiles classify Arabic-Indic `٣` as
alphabetic while `digit` and `xdigit` remain ASCII. U+00A0 is not `space`;
U+2003 is. U+1C89/U+1C8A use the pinned Unicode 16 character data even on a
runtime whose own Unicode tables predate that version.

Turkish `I`/`ı` and `i`/`İ` remain two disjoint case families. In the common
Unicode data, the four I forms share a managed family. Raw uppercase sharp S
stays sharp S, while raw lowercase capital sharp S becomes sharp S; closure
relates them symmetrically. Nothing expands sharp S into `ss`. Closure also
relates Kelvin sign and `k`, while the selected native GNU probes do not.
These are deliberately separate operations and comparison targets.

The API consumes `Rune`, so malformed UTF-16 or UTF-8 is not a new scalar-data
input format. Regex [decoding and source coordinates](INPUT-DECODING.md) keep
their existing contract. Selecting a profile does not select a byte encoding.

## Provider selection and compatibility

```csharp
using Icod.Expressions.Locales;
using Icod.Expressions.Posix;
using Ere = Icod.Expressions.Ere;

var options = new PosixRegularExpressionOptions { LocaleProfile = Profiles.CUtf8 };
var expression = Ere.Provider.Default.Compile( "[[:alpha:]]+", options ).Expression!;
```

`LocaleProfile` is optional. When null, the existing `Locale.C` / `Locale.CUtf8`
enum behaves exactly as before. An explicit profile is authoritative even
when the enum is nondefault, but the enum is still validated. An unknown enum
value throws `ArgumentOutOfRangeException` even with an explicit profile.
To return to enum selection, set `LocaleProfile` to null; changing only the
fallback enum on a copied options record does not clear the selector.

Both short and original strict provider names share this rule for sync and
async compilation. Pattern/null validation, cancellation precedence, match
flags, numbered captures and original string/byte values are preserved.
C/C.UTF-8 selection delegates to the existing singleton character providers;
the original C.UTF-8 table is unchanged.

`GnuRegularExpressionProvider.ForLocale(Profiles.C)` is the distinct named
factory. Other current profiles throw `NotSupportedException` there; C.UTF-8
is qualified for strict matching only. The existing constructor taking
`IRegularExpressionCharacterClassProvider` remains source-compatible,
including calls with null. No interface member or ambiguous constructor
overload is added. Named selection and an unrelated custom provider cannot
be supplied together. The thirteen GNU syntax compositions are unchanged.

## Data generation, qualification and package contents

The [generator](../tools/LocaleCharacterData/Program.cs) consumes independent
native scalar streams, validates every mask/mapping and checks the four
language digests against the frozen #486 inventory. A native minimum-root
union-find computes the reference case components; the C# generator instead
traverses an undirected mapping graph. Every component and scalar must agree.
Components are bounded at four scalars. A changed bound requires review.

Six reference snapshots produce three read-only datasets: ASCII, shared
international data and Turkish data. The C.UTF-8 raw stream equals the shared
snapshot, and its class/component digest is the existing frozen
`8765a91fc2fbecff85d40bf0c1ac6f82047c0c3ef40cfae2740d07bf7f402f13`.
Compression stores runs of masks, upper/lower deltas and cyclic case-family
links as primitive read-only spans. Runtime queries need no native library,
ICU, installed locale, mutable table or data-file loading.

Reproduce on the [pinned reference host](LOCALE-DATA-INVENTORY.md#reference-identities)
with a clean glibc checkout. Generate into an external directory, then compare
the four outputs with `src/Internal/Locales` before copying reviewed changes:

```sh
sh tools/LocaleCharacterData/run.sh /path/to/glibc-2.41 /path/to/generated-data
```

The runner verifies the original input manifest and the additional C.UTF-8
root `localedata/locales/C`, compiles private commit-qualified locales, and
uses C plus C# tooling. It executes no Python. Corrupt/truncated raw streams,
changed native digests, inconsistent components and unavailable locales fail.
The test runner also requires byte-identical generation on replay.

The generated manifest records profile IDs, aliases, capabilities, source and
policy revisions, input/generator/native-reference hashes, component bounds
and output checksums. NuGet includes that manifest, the original source-input
manifest and the [Unicode License V3 notice](../licenses/Unicode-3.0.txt).
No generator, native executable, native locale binary or raw reference stream
is shipped. The library's license expression and package version are unchanged.

The new managed subset has **44 outcomes**. It checks independent exhaustive
raw/component digests for all three datasets, every folded class over their
nontrivial case components, handwritten class/case examples, immutable catalogs,
manifest bindings, strict selection/precedence, fail-closed data profiles,
source-byte capture widths, async cancellation and concurrent culture changes.
Together with the existing 15,969 outcomes, this checkpoint requires
**16,013 outcomes per target runtime**, across **46 subsets**.
Package-only checks exercise the new API without project references.

This completes the scalar/profile foundation. The
[collation foundation](LOCALE-COLLATION.md) subsequently adds order,
equivalence, element data and parsing. The remaining steps are variable-width
matching/selection and independent strict/GNU release qualification. Four
data profiles becoming queryable does not close those gates.
