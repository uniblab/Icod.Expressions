# Locale qualification in the NuGet package

The 1.0.0 package exposes the following [profiles](LOCALE-PROFILES.md).
Each target DLL embeds the character and collation tables. Name lookup
selects a current profile. Exact ID lookup also accepts the earlier identities.

| Profile | Policy | Strict BRE and ERE | GNU factory | Embedded language collation |
| --- | --- | --- | --- | --- |
| `C` (alias `POSIX`) | `c-v1` | Enabled | Enabled | None |
| `C.UTF-8` (alias `C.utf8`) | `c-utf8-v2` | Enabled | [Enabled](GNU-C-UTF8.md) | None |
| Earlier C.UTF-8 ID | `c-utf8-v1` | Enabled | Unavailable | None |
| `en_US.UTF-8` | `posix-gnu-v1` | Enabled | Enabled | `international.br` |
| `de_DE.UTF-8` | `posix-gnu-v1` | Enabled | Enabled | `international.br` |
| `tr_TR.UTF-8` | `posix-gnu-v1` | Enabled | Enabled | `turkish.br` |
| `cs_CZ.UTF-8` | `posix-gnu-v1` | Enabled | Enabled | `czech.br` |
| Earlier IDs for these four languages | `scalar-v1` | Unavailable | Unavailable | No binding |

## Before restoration

The [package verifier](../packaging/VerifyPackageArtifact.ps1) checks the
package ID, version, authors, copyright, description, license expression,
tags, release notes and repository against the [library project](../Icod.Expressions.csproj).
Each target framework must have one empty dependency group, one library
DLL and a matching XML file. The release job passes `-ExpectedCommit` to check the repository commit
in the nuspec. The [API comparison](CI-VALIDATION.md) checks the assembly
version and declarations in each packaged DLL on Linux x64.

Each `lib/<tfm>/Icod.Expressions.xml` must occur exactly once, name the
assembly and contain member entries. The [API tool](../tools/RegularExpressionApiSnapshot/PublicDocumentation.cs)
uses `--verify-xml` to look up summaries by public type and member signature.
It checks parameter descriptions and return values for each overload.

The nuspec must name `README.md` exactly once. The verifier compares six
files with the checkout byte for byte using SHA-256.

- [Repository README](../README.md) at the archive root, shared by GitHub and NuGet
- [Character data](../src/Internal/Locales/character-data.json), [collation data](../src/Internal/Locales/Collation/collation-data.json) and [source inventory](../tools/LocaleInventory/reference/source-inventory.json) in `locale-data/`
- [Locale notice](../licenses/Locale-Data.txt) and [Unicode notice](../licenses/Unicode-3.0.txt) in `licenses/`

Each path must occur exactly once with its canonical spelling. Case variants
and duplicate entries can otherwise collide during extraction. Linux x64
[checks temporary copies](../tests/Build/PackageArtifact.Tests.ps1) of the
verified candidate. For each of the six paths it independently removes
the entry, changes a byte without changing the length, adds a duplicate
and adds a case variant. The three XML files get those four checks plus
two more each for an incorrect assembly name and an empty member list.
Other copies change or duplicate metadata, remove
the notes, redirect the README, change dependency groups, or add DLLs under
`ref/` or `runtimes/`. In CI, the original must pass and all 70 copies must
fail for the expected reason. A local build from a source archive can lack
Git metadata. In that case the two repository commit cases are omitted.

## After restoration

The [isolated consumer](../.github/actions/package-consumer/action.yml)
restores the candidate from a private feed. Its [project](../samples/PackageSmoke/PackageSmoke.csproj)
copies the three JSON files from NuGet's resolved package directory.
The [checks](../samples/PackageSmoke/LocaleChecks.cs) use the restored DLL,
its manifest resources and those files.

- Verify the pinned source revision and inventory digest in both data
  manifests. Compare names, aliases, versioned IDs, policies, capabilities,
  Unicode versions and character digests with the public catalog.
- Check six current profiles and five previous IDs against an independent
  capability table. Probe Unicode 16 uppercase U+1C89 and both Turkish I families.
- Require exactly the three named collation resources. For each language
  verify the profile and resource binding, then compare lengths and SHA-256
  digests before and after Brotli decompression.
- Compile through both the short and original BRE and ERE providers,
  synchronously and asynchronously. Explicit C and C.UTF-8 selections
  override the opposite fallback enum. Check accented letters, Turkish case
  and multi-scalar matches with original captures in strings and UTF-8 bytes.
- Check GNU folded `\q`, backreferences, Czech `ch` and the corresponding
  unsupported-element diagnostic for the other three languages. Check
  C.UTF-8 character classes, directed folding, byte widths and rejection of
  multibyte range endpoints. Only the older C.UTF-8 ID rejects GNU construction.
- Require every earlier `scalar-v1` ID to fail strict compilation before
  parsing a literal, range, element or incomplete bracket. The GNU factory
  rejects each scalar-only ID as well.

These checks run outside the counted xUnit suite on all
[18 platform and runtime combinations](CI-VALIDATION.md).
To reproduce the archive checks after a local build, run
`./tests/Build/PackageArtifact.Tests.ps1 -ArtifactDirectory artifacts`
in PowerShell from the repository root. Follow the
[sample instructions](../samples/PackageSmoke/README.md) for a fresh restore.

## Release boundary

These tests verify the candidate built from the checkout. The [qualification
plan](LOCALE-SUPPORT-PLAN.md#independent-qualification-and-release-gates)
separates managed expectations from native observations. Keep the policy IDs,
capabilities, generated manifests and package checks together when updating
a profile. The `v0.1.0-alpha.4` tag contains the four `scalar-v1` identities.
Language-specific matching through `posix-gnu-v1` is a later change.
