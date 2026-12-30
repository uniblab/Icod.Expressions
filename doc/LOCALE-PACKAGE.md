# Locale qualification in the NuGet package

The four language profiles expose character data. Their collation tables
are embedded in each target DLL so the internal compilers can be qualified.
Public BRE, ERE and GNU selection still reject these profiles.

| Profile | Policy | Strict BRE and ERE | GNU factory | Embedded language collation |
| --- | --- | --- | --- | --- |
| `C` (alias `POSIX`) | `c-v1` | Enabled | Enabled | None |
| `C.UTF-8` (alias `C.utf8`) | `c-utf8-v1` | Enabled | Unavailable | None |
| `en_US.UTF-8` | `scalar-v1` | Unavailable | Unavailable | `international.br` |
| `de_DE.UTF-8` | `scalar-v1` | Unavailable | Unavailable | `international.br` |
| `tr_TR.UTF-8` | `scalar-v1` | Unavailable | Unavailable | `turkish.br` |
| `cs_CZ.UTF-8` | `scalar-v1` | Unavailable | Unavailable | `czech.br` |

## Before restoration

The [package verifier](../packaging/VerifyPackageArtifact.ps1) compares
these five files with the checkout byte for byte using SHA-256.

- [Character data](../src/Internal/Locales/character-data.json), [collation data](../src/Internal/Locales/Collation/collation-data.json) and [source inventory](../tools/LocaleInventory/reference/source-inventory.json) in `locale-data/`
- [Locale notice](../licenses/Locale-Data.txt) and [Unicode notice](../licenses/Unicode-3.0.txt) in `licenses/`

Each path must occur exactly once with its canonical spelling. Case variants
and duplicate entries can otherwise collide during extraction. Linux x64
[checks temporary copies](../tests/Build/PackageLocales.Tests.ps1) of the
verified candidate. For each of the five paths it independently removes
the entry, changes a byte without changing the length, adds a duplicate
and adds a case variant. The unmodified copy must pass and each of the
20 altered packages must fail on the affected path.

## After restoration

The [isolated consumer](../.github/actions/package-consumer/action.yml)
restores the candidate from a private feed. Its [project](../samples/PackageSmoke/PackageSmoke.csproj)
copies the three JSON files from NuGet's resolved package directory.
The [checks](../samples/PackageSmoke/LocaleChecks.cs) use the restored DLL,
its manifest resources and those files.

- Verify the pinned source revision and inventory digest in both data
  manifests. Compare names, aliases, versioned IDs, policies, capabilities,
  Unicode versions and character digests with the public catalog.
- Check all six profiles against an independent capability table. Probe the
  Unicode 16 uppercase character U+1C89 and both Turkish I families.
- Require exactly the three named collation resources. For each language
  verify the profile and resource binding, then compare lengths and SHA-256
  digests before and after Brotli decompression.
- Compile through both the short and original BRE and ERE providers,
  synchronously and asynchronously. Explicit C and C.UTF-8 selections
  override the opposite fallback enum. Check accented letters in strings
  and UTF-8 bytes. Each language selection must throw `NotSupportedException`
  on a literal, a range, a collating element and an incomplete bracket.
- Require the GNU factory to accept C and reject every other profile.
  In C, folded `\q` matches `Q` and misses `!`.

These checks run outside the counted xUnit suite on all
[18 platform and runtime combinations](CI-VALIDATION.md).
To reproduce the archive checks after a local build, run
`./tests/Build/PackageLocales.Tests.ps1 -ArtifactDirectory artifacts`
in PowerShell from the repository root. Follow the
[sample instructions](../samples/PackageSmoke/README.md) for a fresh restore.

## Before enabling matching

The [internal tests](LOCALE-SUPPORT-PLAN.md#independent-qualification-and-release-gates)
exercise language-specific matching directly. The package checks above
establish the current public restrictions. To enable a language profile,
give the matching policy a versioned identity, keep previously published
identities stable and update the manifests and capabilities together.
Exercise the newly enabled public providers with positive and negative
language-specific cases, including capture values and source offsets.
Retain rejection tests for every unavailable combination and run the full
platform matrix against the candidate package.
