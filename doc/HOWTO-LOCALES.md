# HOWTO — Extend a locale or add one

Use this guide to change the locale catalog maintained in Icod.Expressions.
To select an existing locale in an application, see [using profiles](LOCALE-PROFILES.md#provider-selection-and-compatibility).
Applications can select a catalog entry or an earlier ID. There is no
runtime installer for locale files. Installing a system locale or changing
`CurrentCulture` cannot add a profile to the catalog.

The examples use the current C.UTF-8 policy change and a trial inventory
for `fr_FR.UTF-8`. **French is a worked example only.** The shipped catalog
contains C, C.UTF-8, English (US), German (Germany), Turkish (Türkiye) and
Czech (Czechia).

[Reproduce the tables](#2-reproduce-the-unchanged-data) ·
[Try French](#3-try-a-fifth-language-without-changing-the-library) ·
[Extend a policy](#4-extend-an-existing-profile) ·
[Add a language](#5-add-a-language) ·
[Change a data revision](#6-change-a-data-revision) ·
[Verify the change](#7-qualify-and-package-the-change) ·
[Troubleshooting](#troubleshooting)

## 1. Decide what needs to change

| Request | Starting point | Compatibility check |
| --- | --- | --- |
| Recognize an additional spelling for the same profile | [Name lookup](../src/Locales/Profiles.cs) and manifest aliases | The new spelling resolves to the same object and ID. Test near misses too. |
| Extend a profile to another grammar or change a matching rule | [Policy revision](#4-extend-an-existing-profile) | Earlier IDs keep their original capabilities and results. |
| Add a language at the existing glibc revision | [New language](#5-add-a-language) | Give it a distinct name and ID, even when it shares data. |
| Change the pinned glibc or Unicode inputs | [Data revision](#6-change-a-data-revision) | Retain the previous data and its lookup path wherever the old IDs remain supported. |

Write down a distinguishing case before changing code. For Turkish this
could be a pair of case-insensitive searches for `I` against `ı` and `i`.
For Czech, compare `^[[.ch.]]$` on `ch` with `^[ch]$` on the same input.
The first pattern names one element. The second accepts one of two letters.
For each case specify the dialect, input representation, flags, whole span
and capture participation. A locale's name alone does not predict those results.

## 2. Reproduce the unchanged data

Run from the repository root on the [reference host](LOCALE-DATA-INVENTORY.md#reference-identities).
The current reference uses Linux x64, Debian glibc and localedef
`2.41-12+deb13u6`, GCC 14.2, Git, a .NET 10 SDK and POSIX shell tools.
The included Gnulib build also uses Autoconf, Automake, M4, Make and
`nm`. Use UTF-8, LF checkouts. The generators hash files as bytes.
Keep the following variables in the same shell. The commands write to a fresh
directory outside the checkout.

```sh
set -eu
pin=74f59e9271cbb4071671e5a474e7d4f1622b186f
out=$(mktemp -d)
glibc="$out/glibc"
reference=tools/LocaleInventory/reference
inventory=tools/LocaleInventory/bin/Release/net10.0/LocaleInventory.dll

git init -q "$glibc"
git -C "$glibc" fetch --depth=1 https://github.com/bminor/glibc.git "$pin"
git -C "$glibc" checkout -q --detach FETCH_HEAD
test "$(git -C "$glibc" rev-parse HEAD)" = "$pin"
getconf GNU_LIBC_VERSION
localedef --version | head -1
printf 'Work directory %s\n' "$out"
```

First verify the source files and element declarations. This step does
not require building the native regex engines.

```sh
dotnet build tools/LocaleInventory/LocaleInventory.csproj -c Release -m:1
dotnet "$inventory" sources "$glibc" "$out/sources"
cmp "$reference/source-inventory.json" "$out/sources/source-inventory.json"
cmp "$reference/elements.tsv" "$out/sources/elements.tsv"
```

Expect **32 pinned inputs and 872 declarations** across the four language
roots. The inventory follows whole-file `copy` and `include` edges. Its
declarations are candidates for checking against compiled collation data.

Next, reproduce the native observations. This step fetches the pinned
Gnulib revision and builds its included regex implementation. Allow time
for the build. Its bootstrap, configure and build logs are under
`$out/inventory`. Compare the recorded identities and observations with
the checked-in reference.

```sh
sh tools/LocaleInventory/run.sh "$glibc" "$out/inventory"
dotnet "$inventory" verify "$reference" "$out/inventory"
```

The [inventory wrapper](../tools/LocaleInventory/run.sh) compiles private
locale categories, checks the linked regex implementation and exercises
rejection cases. Its work directory is temporary. Retain the three reference
files and review the transcripts separately. Native executables and private
locale directories do not belong in the NuGet package.

The following generators consume the **checked-in reference files**. They
can also be run without rebuilding Gnulib when checking the existing tables.
Use fresh output directories. All eight comparisons must be silent on an
unchanged reference build.

```sh
sh tools/LocaleCharacterData/run.sh "$glibc" "$out/characters"
for name in AsciiData.g.cs InternationalData.g.cs TurkishData.g.cs character-data.json; do
    cmp "src/Internal/Locales/$name" "$out/characters/$name"
done

sh tools/LocaleCollationData/run.sh "$glibc" "$out/collation"
for name in international.br turkish.br czech.br collation-data.json; do
    cmp "src/Internal/Locales/Collation/$name" "$out/collation/$name"
done
```

| Data | Current output | What to compare |
| --- | --- | --- |
| Character classes and simple case | ASCII, international and Turkish C# tables | Per-scalar masks and upper/lower mappings, native and managed case components, largest family and file digests |
| Collation | International, Turkish and Czech Brotli resources | Scalar and sequence counts, order, full primary weight equivalence, rule, semantic and artifact digests |
| Catalog | Character and collation JSON manifests | Canonical names, aliases, complete IDs, capability bits, source pins and artifact bindings |

## 3. Try a fifth language without changing the library

For a first look at French, compare just the two categories used by regex
with the English reference. This compiles both with the same inputs and
private names. The host locale archive is left alone.

```sh
mkdir -p "$out/trial"
for name in en_US fr_FR; do
    I18NPATH="$glibc/localedata" localedef --no-archive --no-warnings=ascii \
        -f "$glibc/localedata/charmaps/UTF-8" \
        -i "$glibc/localedata/locales/$name" \
        "$out/trial/icod_${pin}_$name.UTF-8"
done
for category in LC_CTYPE LC_COLLATE; do
    if cmp -s "$out/trial/icod_${pin}_en_US.UTF-8/$category" \
              "$out/trial/icod_${pin}_fr_FR.UTF-8/$category"; then
        echo "$category matches"
    else
        echo "$category differs"
    fi
done
```

On the pinned build both categories match. To inspect the independent
source inventory, make a scratch copy of the [inventory tool](../tools/LocaleInventory/Program.cs).
The following edit appends `fr_FR` to the current `Names` array in that
copy only. It leaves the upstream checkout and library sources untouched.

```sh
mkdir "$out/experiment"
cp tools/LocaleInventory/LocaleInventory.csproj "$out/experiment/"
sed 's/"cs_CZ"\];/"cs_CZ", "fr_FR"];/' tools/LocaleInventory/Program.cs \
    > "$out/experiment/Program.cs"
dotnet build "$out/experiment/LocaleInventory.csproj" -c Release -m:1
dotnet "$out/experiment/bin/Release/net10.0/LocaleInventory.dll" \
    sources "$glibc" "$out/extended"
cmp "$out/extended/elements.tsv" "$out/sources/elements.tsv"
```

The inventory grows to 33 files. In `$out/extended/source-inventory.json`,
the French row in `profiles` has 868 elements, at most three scalars each.
The union still has 872 declarations because the common source is already
present. If the array has changed since this example, edit `Names` in the
scratch copy explicitly and confirm the new row before interpreting the counts.

This result makes the French profile a candidate for shared tables. The new profile
still needs its own identity, comparison results and package checks. A different
compiler, revision or locale can give different results. Verify each category
independently. Czech already shares character data with English but needs
a different collation table.

## 4. Extend an existing profile

Use C.UTF-8 as a model for adding a capability without changing scalar data.

1. Decide the exact additional behavior. The original `c-utf8-v1` exposed
   classification, case mapping, case closure and strict matching. Adding
   GNU produced `c-utf8-v2`. The [GNU C.UTF-8 cases](GNU-C-UTF8.md)
   specify directed uppercase matching and single-byte collation boundaries.
2. In [Profiles.cs](../src/Locales/Profiles.cs), keep one current instance
   per canonical name in `All`. Retain the old instance and its original
   capabilities in `Previous`. `Get(name)` returns the current object.
   `GetById(id)` resolves both generations.
3. In [Profile.cs](../src/Locales/Profile.cs), check capability bits before
   routing to a provider. Strict C.UTF-8 can share its semantics across
   both revisions. GNU matching on the old ID must still throw
   `NotSupportedException`. If two revisions have different matching
   behavior, dispatch them separately, including their collation data.
4. Mirror the change in the [character generator](../tools/LocaleCharacterData/Program.cs).
   It writes `entries` and `previousEntries`. The value 15 includes the
   three scalar capabilities and strict matching. Adding `GnuMatching`
   yields 31. Check [the flags](../src/Locales/Capabilities.cs) when
   calculating any new combination. Regenerate the manifest.
5. Test the transition with a saved ID from the earlier build. Cover name
   lookup, exact ID lookup, allowed calls and rejected calls. Compare
   [the C.UTF-8 tests](../tests/Locales/GnuCUtf8Tests.cs) with the
   [language-profile transitions](../tests/Locales/LocaleProviderTests.cs).

Do not bump a shared policy constant for an isolated behavior change.
`LanguagePolicy` and `Profiles.Language` currently apply to all four
languages. A revision for just one requires per-profile policy selection
in the generators, catalog and tests.

## 5. Add a language

Work from a separate branch. Add one input at a time and inspect the
differences before copying any generated output. The inventory, generators,
runtime registry and test oracles each have their own lists of supported
names. That independence lets tests catch a missing or incorrectly mapped
profile.

### Inventory the source and native behavior

- Add the glibc basename, such as `fr_FR`, to `Names` in
  [LocaleInventory/Program.cs](../tools/LocaleInventory/Program.cs) and the
  private locale loop in [run.sh](../tools/LocaleInventory/run.sh). Review
  `SourcesAsync`, `ObserveAsync`, the oracle and the rejection tests. Update
  fixed counts in status messages.
- Run `sh tools/LocaleInventory/run.sh "$glibc" "$out/proposed"`. Review
  `files`, `dependencies` and `profiles` in `source-inventory.json`.
  Review the declarations in `elements.tsv` against the source locations.
  A new import syntax, conditional declaration, empty element set or
  conflicting name needs explicit handling. Check the added files' notices
  against [the packaged provenance](../licenses/Locale-Data.txt).
- Inspect both engine rows for the new canonical name in
  `native-capabilities.json`. Check the private locale name, compiled category
  hashes, class digest, syntax masks, element results and rejected cases.
  Investigate differences for the existing names before proceeding.
- After review, update **only** the three named files in
  [reference](../tools/LocaleInventory/reference/). Repeat into a fresh
  directory and run `verify` against that independent run. The downstream
  wrappers compare against this reference before generating their tables.

### Generate character data

Add the language to **both** loops in
[LocaleCharacterData/run.sh](../tools/LocaleCharacterData/run.sh) and the
canonical name with `.UTF-8` to [the generator's `Names`](../tools/LocaleCharacterData/Program.cs).
Confirm that the glibc row supplies a digest for it. The character generator
treats an absent digest as optional, so verify inventory coverage explicitly.

The current dataset choice falls through to `International`. Choose it only
when the raw masks and directed mappings agree. If they differ, assign a
distinct dataset, extend `DataKind` and update **all** switches in
[CharacterData.cs](../src/Internal/Locales/CharacterData.cs) for run starts,
scalar reads, raw hashes and case-closure hashes. Add the new output to
[the replay check](../tools/LocaleCharacterData/test.sh). Review both
four-member traversal limits in `Profile` if the maximum case family grows.

Decide which capabilities have evidence. For a data-only stage, expose only
the scalar flags and exercise the rejected provider calls. For a first
release with matching, avoid manufacturing a historical `scalar-v1` identity.
The current generator creates one for every language because the original
four previously shipped that way. Make that list explicit for a new entry.

Rerun the character wrapper. Inspect `character-data.json` and generated
`*Data.g.cs` files together. Copy reviewed outputs into
[src/Internal/Locales](../src/Internal/Locales/). Keep the generator and
oracle hashes in sync by regenerating after their last edits.

### Generate collation data

1. Extend the loop in [LocaleCollationData/run.sh](../tools/LocaleCollationData/run.sh)
   and the names in [Program.cs](../tools/LocaleCollationData/Program.cs).
   Update [native-probes.tsv](../tools/LocaleCollationData/native-probes.tsv)
   and [verify-native.sh](../tools/LocaleCollationData/verify-native.sh)
   together. Its locale order selects the expected TSV column. Extend the
   shell `read` fields so the last field does not swallow the new column.
2. Review how `declared` is constructed. The current Czech branch takes all
   declarations and the other languages select the common source. A new
   tailored source can pollute the Czech set. Select declarations from
   each language's own `profiles[].inputs` closure and check names and
   sequences against the compiled symbol table.
3. Assign each language an explicit artifact. The current final branch
   chooses `czech.br` and could overwrite the Czech file for an unhandled
   name. Verify **every** shared artifact before writing. English and German
   provide an existing example. Check the whole primary weight vector,
   rule and ordering, even when the character tables are identical.
4. Run the collation wrapper again. Copy reviewed resources and the manifest
   into [Collation](../src/Internal/Locales/Collation/). A distinct table needs
   a lazy loader with its own element and equivalence counts and a mapping
   in [CollationData.ForProfile](../src/Internal/Locales/Collation/CollationData.cs).
   This lookup uses object identity. A shared table still needs a mapping.
5. Check the limits of [CollatingElement](../src/Internal/Locales/Collation/CollatingElement.cs),
   the binary reader, bracket parsing and matching. The current sequence
   representation accepts two or three scalars in addition to single-scalar
   entries. A longer sequence needs coordinated representation, execution,
   budget and cancellation tests. Never shorten it to fit.

### Expose the profile

Register the immutable instance in `Profiles.All` and use exact ordinal
name lookup. Add aliases only when intended. A public convenience property
such as `Profiles.FrFrUtf8` would be an API addition. Applications can
also select a registered name through `Profiles.Get`. The two-value
`Posix.Locale` enum is the fallback for the original C choices.

Check `Profile.StrictProvider()` and `GnuProvider()` independently. Strict
matching uses symmetric case families. GNU folding uses directed uppercase
mappings. Test class membership, word boundaries and references through the
public providers, including shortcuts that reject a missing literal.

## 6. Change a data revision

A change in upstream data can affect all languages even when only one
motivated the update. Keep the old checkout and generated files available
for comparison. Audit all revision references first.

```sh
git grep -n -F "$pin" -- src tools tests doc licenses
git grep -n -E 'scalar-v1|posix-gnu-v1|c-utf8-v[12]' -- src tools tests samples
```

The current `Profile.DataRevision` comes from one shared `CharacterData.Revision`.
Changing that constant also changes the ID computed for every previous
instance. To retain historical IDs across a data upgrade, bind each
generation to its own revision, scalar data and collation data first. Test
with actual IDs and hashes saved before the change. Recheck the localedef
layout and Unicode notices. The glibc source pin, compiler version and
Gnulib revision identify separate inputs.

## 7. Qualify and package the change

| Evidence | Checks to add or refresh |
| --- | --- |
| [Profile and collation tests](../tests/Locales/) | Exact names, rejected spellings, old IDs, class masks, simple case, equivalence, element widths, malformed ranges and manifest hashes |
| [Strict matching](LOCALE-QUALIFICATION.md) | BRE and ERE with case on and off, overlapping elements, empty and absent captures, BRE references, ERE shortest repetitions, cancellation and finite work limits |
| [GNU native evidence](GNU-LOCALE-BRACKETS.md#reproduce-the-observations) | Extend the locale lists, independent weight checks and request/result fixtures. Keep libc and included Gnulib columns for all 13 profiles, [selection](GNU-LOCALE-SELECTION.md), [execution](GNU-LOCALE-EXECUTION.md) and [quoted letters](GNU-LOCALE-QUOTED.md). |
| [Input and operations](LOCALE-INPUT.md) | UTF-16 strings, UTF-8, raw bytes, prepared snapshots, malformed input, exact starts, original source spans and [concurrent reuse](LOCALE-OPERATIONS.md) |
| [Package consumer](../samples/PackageSmoke/LocaleChecks.cs) | Add independent expected IDs, capabilities and artifact names. Check counts and earlier IDs explicitly. Today the sample assumes every language once had a scalar-only ID. |

Update fixture resources in [the test project](../tests/Icod.Expressions.Tests.csproj)
when adding files. Adjust the affected method totals and required subsets
in [test-results.json](../packaging/test-results.json) using actual discovery.
Keep the historical extraction counts intact. The project embeds `*.br` and
compiles generated `*.g.cs` files. Check [the package project](../Icod.Expressions.csproj)
and [archive verifier](../packaging/VerifyPackageArtifact.ps1) together for new
manifests or notices.

Run a focused pass while developing, then the full build. These examples
assume an empty `artifacts` directory and the normal repository SDK setup.

```sh
dotnet test tests/Icod.Expressions.Tests.csproj -c Staging -f net10.0 \
    --filter 'FullyQualifiedName~Icod.Expressions.Tests.Locales'
sh build.sh
pwsh -NoProfile -File tests/Build/PackageArtifact.Tests.ps1 -ArtifactDirectory artifacts
BUILD_CONFIGURATION=Debug sh tools/RegularExpressionApiSnapshot/verify-package.sh artifacts/*.nupkg
```

If a reviewed public property was added, the exact snapshot check will
fail until the addition is recorded. Generate the proposed declarations
separately and inspect the diff. The original extraction baseline stays fixed.

```sh
dotnet build tools/RegularExpressionApiSnapshot -c Debug
dotnet run --project tools/RegularExpressionApiSnapshot -c Debug --no-build -- --all \
    > "$out/proposed-api.txt"
diff -u doc/Icod.Expressions-Public-API.txt "$out/proposed-api.txt"
```

After reviewing a deliberate change, update the current snapshot and
rerun the package comparison. A nonzero `diff` exits a shell using `set -e`.
Run the [fresh package consumer](../samples/PackageSmoke/README.md), update
the [catalog](LOCALE-PROFILES.md), [qualification matrix](POSIX-GNU-CONFORMANCE-MATRIX.md)
and package guide, then check the [native CI matrix](CI-VALIDATION.md).

## Troubleshooting

| Symptom | First check |
| --- | --- |
| `Wrong glibc source revision` or a changed blob | Check the detached revision and the bytes of the named file, including line endings. |
| The character wrapper stops before the oracle | Compare the checked-in inventory and the separate `localedata/locales/C` blob pin. |
| `Shared data differs` | Compare the new language's raw mappings with the selected dataset. A different case family may require its own table. |
| `Unpinned compiled locale` | Check both category hashes, the private locale name, the localedef build and compiler arguments. |
| `Compiled and source element inventories differ` | Inspect the per-locale import closure and the compiled sequence bytes. |
| `Get` succeeds but compilation throws | Check the selected ID's capabilities and the exact object registered in `ForProfile`. |
| Local tests pass but package tests fail | Inspect embedded resource names, the three packaged manifests, the independent consumer catalog and the package cache. |
