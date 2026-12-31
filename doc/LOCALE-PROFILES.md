# Immutable locale profiles and matching

`Icod.Expressions.Locales.Profile` is an immutable, versioned descriptor with
character-class queries, directed simple upper/lower mappings and managed
symmetric case closure. `Profiles` supplies a finite catalog. These APIs are
part of current development; they do not describe every previously published
alpha package. For maintenance, see [how to extend a policy or add a
language](HOWTO-LOCALES.md).

| Profile | Scalar data | Strict BRE/ERE compilation | GNU factory compilation |
| --- | --- | --- | --- |
| `Profiles.C` | ASCII classes and case mappings | Existing invariant C policy | Existing invariant C policy |
| `Profiles.CUtf8` | Pinned Unicode 16.0.0 classes and case mappings | Existing managed C.UTF-8 policy | [GNU C.UTF-8](GNU-C-UTF8.md) |
| `Profiles.EnUsUtf8` | Pinned en_US.UTF-8 | Enabled | Enabled |
| `Profiles.TrTrUtf8` | Pinned tr_TR.UTF-8 with separate I families | Enabled | Enabled |
| `Profiles.DeDeUtf8` | Pinned de_DE.UTF-8 | Enabled | Enabled |
| `Profiles.CsCzUtf8` | Pinned cs_CZ.UTF-8 with Czech collation | Enabled | Enabled |

The four language profiles have `StrictPosixMatching` and `GnuMatching` in
addition to `CharacterClasses`, `SimpleCaseMappings` and `CaseClosure`. They
support [locale ranges, equivalence and multi-scalar elements](LOCALE-COLLATION.md).
The syntax still comes from the selected provider and options.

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
`74f59e9271cbb4071671e5a474e7d4f1622b186f`. C uses `c-v1` and C.UTF-8 uses
`c-utf8-v2`. The four languages use `posix-gnu-v1` for matching.

`Profiles.All`, the named properties and `Get(name)` expose one current profile
per name. Store the complete ID and call `GetById(id)` to retain a policy
across catalog updates. The earlier `c-utf8-v1` ID preserves strict matching
and rejects GNU construction. The four earlier `scalar-v1` IDs still resolve to
their original data and three scalar capabilities. Selecting those IDs for
strict compilation or the GNU factory throws `NotSupportedException` before
parsing. The character manifest retains them in `previousEntries`. Only the
current language IDs have a binding in the collation manifest.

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
using Icod.Expressions.Gnu;
using Icod.Expressions.Locales;
using Icod.Expressions.Posix;
using Ere = Icod.Expressions.Ere;

var locale = Profiles.CsCzUtf8;
var options = new PosixRegularExpressionOptions { LocaleProfile = locale };
var strict = Ere.Provider.Default.Compile( "([[.ch.]])", options ).Expression!;
var provider = GnuRegularExpressionProvider.ForLocale( locale );
var gnu = provider.Compile( "([[.ch.]])", GnuRegexProfiles.PosixExtended ).Expression!;
var captured = strict.Match( "ach" ).Match!.Captures[0].Value; // "ch"
var length = gnu.Match( "ch" ).Match!.Length; // 2 UTF-16 code units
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

`GnuRegularExpressionProvider.ForLocale` accepts all six current profiles.
[GNU C.UTF-8](GNU-C-UTF8.md) uses directed uppercase comparison and
single-byte collation for range endpoints and names. The constructor taking
`IRegularExpressionCharacterClassProvider` is unchanged. The thirteen GNU
syntax compositions and custom character providers retain their defaults.

In the example, `[[.ch.]]` consumes two scalars as a single bracket element.
The other three language profiles diagnose `UnsupportedCollatingElement`
for this name. Both grammars preserve the original captures and source
offsets. With case ignored, strict literals use symmetric case closure and
GNU literals use directed uppercase mapping. For example, `k` matches `K` in
strict mode only. See the [GNU comparison rules](GNU-LOCALE-BRACKETS.md)
and [documented deviations](POSIX-GNU-CONFORMANCE-MATRIX.md).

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

The 44 scalar-profile outcomes check raw data, case families, catalog
identity, manifest bindings, provider selection and culture independence.
The 64 [provider outcomes](../tests/Locales/LocaleProviderTests.cs) check the
four pairs of policy IDs and all 60 combinations of four languages, two
strict grammars and thirteen GNU syntaxes. They cover character policies,
element names, cancellation and original UTF-16 and UTF-8 capture spans.
The [selection tests](LOCALE-QUALIFICATION.md) use the same compilation
paths. The [package checks](LOCALE-PACKAGE.md) exercise all six current and
five previous identities without a library project reference.
