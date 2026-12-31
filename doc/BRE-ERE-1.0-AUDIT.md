# BRE and ERE review for 1.0

The [engine after #502](https://github.com/uniblab/Icod.Expressions/tree/1c3e36d2c6ed618e1451b6b7122df766d44ef616)
meets the declared [POSIX and GNU scope](POSIX-GNU-CONFORMANCE-MATRIX.md)
within the tested limits. This review found no need for another public type,
renaming or grammar change before preparing 1.0. The remaining release work
is listed below. The development package still uses `0.1.0-alpha.4`.

## Public surface

The three Release assemblies built from the [alpha.4 tag](https://github.com/uniblab/Icod.Expressions/tree/bf39e551e19b8823419d04c340494fbac20d5c39)
and the three candidate assemblies produced identical declarations with
the same inspection tool. These were local builds from source. Each has
**40 exported types and 337 declared entries**, including compiler-generated
record members and enum values. The [original extraction](Icod.Expressions-A00-Compiled-API.txt)
accounts for 26 types and 188 entries, all retained.

| Namespace under `Icod` | Types | Contract |
| --- | ---: | --- |
| `CommandFramework.RegularExpressions` | 24 | Shared compile, match, capture, diagnostic and input APIs, character providers and original GNU providers |
| `CommandFramework.Text` | 2 | Byte decoding and malformed-input policies |
| `Expressions.Bre` and `Expressions.Ere` | 4 | Two `Provider` entry points and the original long provider names |
| `Expressions.Posix` | 3 | Strict provider interface, compile options and locale enum |
| `Expressions.Gnu` | 4 | GNU interface, provider, options and canonical profiles |
| `Expressions.Locales` | 3 | Immutable profiles, catalog and capability flags |

The [package comparison](../tools/RegularExpressionApiSnapshot/verify-package.sh)
reads every target DLL from the archive. The [snapshot](Icod.Expressions-Public-API.txt)
now records the value of the existing `GnulibRevision` constant. That change
is in the inspection format only. Reflection comparisons cover declarations,
not every attribute, option initializer, binary binding or behavioral outcome.

On Linux x64, a client compiled against each rebuilt alpha.4 target ran
unchanged with its corresponding candidate DLL. It exercised both long and
short strict provider names, original and canonical GNU calls, prepared
UTF-8 input, and the IDs, capabilities and character data hashes saved for
all six tagged profiles. This checks selected calls with the development
assembly version. Repeat compatibility checks after changing the version.

## What callers should rely on

- **Dialect matters.** Strict BRE supports numeric references. Strict ERE
  supports Issue 8 shortest modifiers and `Minimal`. GNU `PosixBasic` and
  `PosixExtended` are two of [13 named configurations](GNU-PREDEFINED-PROFILES.md),
  including aliases. Capture selection, suppression and incomplete native
  register pairs follow the [documented policies](POSIX-GNU-CONFORMANCE-MATRIX.md#accepted-policies-and-deviations).
- **Names follow the current catalog.** Five names now resolve to newer
  policies. C.UTF-8 adds GNU matching. English, German, Turkish and Czech
  add strict and GNU matching with pinned collation. Use `Profiles.GetById`
  to recover the strict-only `c-utf8-v1` or character-only `scalar-v1`
  policies. [C remains unchanged](LOCALE-PROFILES.md).
- **Offsets refer to the supplied input.** Strings use UTF-16 code units.
  Raw and decoded bytes use source-byte offsets. Ordinary byte results
  reference caller memory. [Prepared input](INPUT-DECODING.md) owns a snapshot.
- **Work remains input-dependent.** [Required literals](REQUIRED-LITERAL-SEARCH.md)
  can rule out a failed search early. [Streaming capture histories](REPETITION-STORAGE.md)
  reduces live storage. Ambiguous repetitions and backreferences can still
  require exponential work. Set finite work limits and use cancellation where needed.
- **Scope stays fixed.** GNU first-success selection (`RE_NO_POSIX_BACKTRACKING`)
  remains deferred. Arbitrary system locales, normalization, grapheme matching
  and full case expansion are outside the [supported feature set](POSIX-GNU-CONFORMANCE-MATRIX.md#unsupported-and-deferred-features).

## Verification

On Linux x64, .NET 8, 9 and 10 each passed all 17,724 Staging tests across
59 required subsets with no skips, the 44-case extraction baseline and the
full [C-locale enumeration](POSIX-C-LOCALE.md). Linux glibc 2.41 comparisons
reproduced the classified POSIX outcomes, including the 100 whole-match
and 26 capture observations for C.UTF-8. The [merged main run](https://github.com/uniblab/Icod.Expressions/actions/runs/52872677577)
also passed the pinned Gnulib job and all six native jobs. The [compatibility
run](https://github.com/uniblab/Icod.Expressions/actions/runs/52872677558)
passed on all three platforms.

Both Staging and Release candidates passed [archive checks](LOCALE-PACKAGE.md)
and isolated consumer tests. Both [NuGet examples](nuget/README.md) ran
against each target in each package. To repeat the artifact checks from the
repository root with a single packed candidate, use the matching configuration.

```sh
pwsh -NoProfile -File tests/Build/PackageArtifact.Tests.ps1 -Configuration Release -ArtifactDirectory artifacts
BUILD_CONFIGURATION=Release sh tools/RegularExpressionApiSnapshot/verify-package.sh artifacts/*.nupkg
```

## Before publishing 1.0.0

1. Update the [project](../Icod.Expressions.csproj), NuGet release notes,
   [package sample](../samples/PackageSmoke/PackageSmoke.csproj) and candidate
   version pins in [forwarding](../tools/ForwardingSmoke/) and [bridge probes](../tools/ConsumerBridgeProbe/).
   Keep the historical comparison versions pinned.
2. The [version validator](../.github/scripts/Validate-ReleaseMetadata.ps1)
   currently requires an alpha suffix. Update its [tests](../tests/Build/ReleaseMetadata.Tests.ps1)
   and the [release workflow](../.github/workflows/release.yaml) together.
   Select the exact stable version, stable release notes and GitHub release
   flags. Retain the tag, commit, ancestry and job checks.
3. After merge, verify the [required jobs](CI-VALIDATION.md) and run the
   non-publishing release workflow on the exact release commit before tagging.
