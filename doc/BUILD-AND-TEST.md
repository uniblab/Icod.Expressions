# Build, verify and inspect the package

Run these commands from the repository root. Install the .NET 8, 9 and 10
SDKs and PowerShell 7. The .NET 10 compiler builds C# 13 for all three
targets. Having the matching runtimes installed lets you run the same
tests against each. No native locale installation is required for the
managed suite.

## Local build

Run `build.cmd` on Windows or `sh build.sh` on Unix. Both use the
[PowerShell build driver](../packaging/Invoke-Build.ps1) in Debug.
The stages are `clean`, `restore`, `build`, `test`, `pack` and `validate`.
Pass a stage name as the first argument to run just that step after its
prerequisites. Packing replaces local `artifacts/*.nupkg` files. Keep
packages you want to compare in a different directory.

For an edit to a single subsystem, start with a focused run. This example
selects locale tests on one runtime.

```sh
dotnet test tests/Icod.Expressions.Tests.csproj -c Staging -f net10.0 \
    --filter 'FullyQualifiedName~Icod.Expressions.Tests.Locales'
```

For a PR-style build and the frozen parity comparison, run

```sh
dotnet restore Icod.Expressions.sln
dotnet build Icod.Expressions.sln -c Staging --no-restore
dotnet test Icod.Expressions.sln -c Staging --no-build --no-restore
for framework in net8.0 net9.0 net10.0; do
    dotnet run --project tools/RegularExpressionParityBaseline -c Staging \
        -f "$framework" -- --verify doc/Icod.Expressions-A04-Parity-Baseline.jsonl
done
sh tools/verify-a05-candidate.sh
```

The [result contract](../packaging/test-results.json) sets the minimum
outcomes and required subsets per runtime. The [test inventory](../tests/README.md#current-test-requirements) explains
the separate corpora and counts. [CI validation](CI-VALIDATION.md) also
checks runner identity, framework-specific results and native comparisons.
The original [extraction](EXTRACTION-READINESS.md) preserves a frozen
44-case fixture and source identities. Reviewed changes are recorded in
[the source ledger](Icod.Expressions-Source-Corrections.json).

## Test the package

Use a directory containing one candidate. The following commands assume
the Staging build above and an empty `artifacts` directory. If you used
the full Debug build instead, the package already exists. Skip packing
and use `Debug` in the checks.

```sh
dotnet pack Icod.Expressions.csproj -c Staging --no-build --no-restore -o artifacts
pwsh -NoProfile -File tests/Build/PackageArtifact.Tests.ps1 -Configuration Staging -ArtifactDirectory artifacts
BUILD_CONFIGURATION=Staging sh tools/RegularExpressionApiSnapshot/verify-package.sh artifacts/*.nupkg
pwsh -NoProfile -File samples/RunExamples.ps1 -ArtifactDirectory artifacts
```

The [archive tests](LOCALE-PACKAGE.md) verify the original and reject copies
with damaged metadata or files. The [API tool](../tools/RegularExpressionApiSnapshot/Program.cs)
compares each packaged assembly with the [reviewed version and declarations](Icod.Expressions-Public-API.txt)
and checks the original extraction independently. The script also passes
`--verify-xml` to check IntelliSense summaries, parameter descriptions and
return values against each assembly. The runner compiles the
[standalone examples](../samples/README.md) and [record processing programs](HOWTO-RECORDS.md)
on .NET 10 with a fresh package cache. In both guides, follow each
`csharp` block with a blank line and a `text` block showing its exact
output. The runner reports the source file and opening line for each
program. It compares output after normalizing line endings.

### Restore a fresh consumer

The package smoke project requires exactly `[1.0.1]`. Use a fresh cache and
an isolated source to ensure the consumer loads the file you just built.
The following PowerShell commands use a temporary cache. They assume all
framework and apphost packs are installed locally. The [CI consumer](../.github/actions/package-consumer/action.yml)
first restores SDK packs separately when required.

```powershell
$project = 'samples/PackageSmoke/PackageSmoke.csproj'
$cache = Join-Path ([IO.Path]::GetTempPath()) ([guid]::NewGuid().ToString('N'))
$previous = $env:NUGET_PACKAGES
try {
    $env:NUGET_PACKAGES = $cache
    dotnet restore $project --source artifacts --no-http-cache --force-evaluate
    if ($LASTEXITCODE -ne 0) { throw 'Package restore failed.' }
    foreach ($target in 'net8.0', 'net9.0', 'net10.0') {
        dotnet run --project $project -c Staging -f $target --no-restore
        if ($LASTEXITCODE -ne 0) { throw "Consumer failed on $target." }
    }
} finally {
    $env:NUGET_PACKAGES = $previous
    if (Test-Path -LiteralPath $cache) {
        Remove-Item -LiteralPath $cache -Recurse -Force
    }
}
```

Restore again before the next consumer build because the previous assets
file pointed into the temporary cache. The consumer uses a package reference
and checks the compiled locale resources and manifests from that package.

## Native comparisons

The following checks are separate from the managed test count.

| Command from the repository root | What it checks |
| --- | --- |
| `dotnet run --project tools/PosixCLocale -c Release -f net10.0` | [Full C enumeration](POSIX-C-LOCALE.md). Repeat with `net8.0` and `net9.0`. |
| `sh tools/PosixConformance/run.sh` | Linux/glibc [classified observations](POSIX-CONFORMANCE.md), including the capture-result runner |
| `dotnet run --project tools/PosixRegexDifferential -c Staging` | Small C-locale differential on Linux/glibc |
| `sh tools/PosixConformance/run-shortest.sh` | [Shortest operators](POSIX-SHORTEST.md) on supported macOS hosts |
| `sh tools/GnuNewlineConformance/run-pinned.sh` | Included [pinned Gnulib](CI-GNULIB-ORACLE-HOST.md) on the designated host |

For language profiles, use the [locale HOWTO](HOWTO-LOCALES.md). Its private
locale files and reference tools have separate prerequisites. A classified
difference is a recorded expectation. Inspect the failing fixture before
changing either engine behavior or the expected result.

## Compatibility probes

The [compatibility workflow](../.github/workflows/compatibility.yml)
runs on relevant PR changes, main pushes and manual dispatches. It includes
the [frozen comparison](E02-Final-Parity-Review.md) and the following
optional checks. They fetch pinned external sources and packages.

With PowerShell and .NET 10, the old-client forwarding check compiles against
the published CommandFramework 2.2.1 package, then checks all 26 forwarded
public identities and representative matches through the unpublished local
Expressions package. CI runs it on Windows, macOS, and Linux:

```powershell
./tools/ForwardingSmoke/run.ps1 -PackageFeed artifacts
```

The cross-platform consumer probe runs 725 cases built against the old package, covering
611 regex consumers from CoreUtils (174), ProcPs (24), DiffUtils (62), Grep
(113), and LineEditor (238), plus 114 CoreUtils shared-Text cases including
one direct Shared Text API integration case. It runs the original binaries
before and after replacing the CommandFramework DLL with a temporary full
bridge backed by the local package. CI runs it on Windows, macOS, and Linux:

```powershell
./tools/ConsumerBridgeProbe/run-cross-platform.ps1 -PackageFeed artifacts
```

The same script checks the [migrated DiffUtils commands](E03-Compatibility-Bridge.md#migrated-diffutils-package-check)
separately. It runs 23 `diff` and 41 `sdiff` tests with their published
Expressions dependency and again with the local package. Nine additional
command checks exercise ignored lines and invalid backreferences through
the candidate. These checks leave the 725 historical cases intact.

That probe also packs an unpublished scratch CommandFramework bridge and
restores a fresh client with only the bridge package reference. It verifies
that NuGet supplies Expressions transitively and that forwarded regex and
Text enums work with the retained `TextUnitReader`. It then loads an old
client compiled solely against published CommandFramework 2.2.1 from the
package-backed output and checks all 26 forwarded types and representative
matches without copying the published CommandFramework DLL.

On Linux with .NET 10, the source-pinned consumer probe also uses that
unpublished package. It fetches six pinned public source commits, builds a
temporary forwarding bridge, and runs the original CoreUtils, ProcPs,
DiffUtils, Grep, and LineEditor command tests against both the published
CommandFramework dependencies and scratch bridge:

```sh
sh tools/ConsumerBridgeProbe/run.sh artifacts
```

The Grep suite needs Unix-domain socket creation for a device-policy test.
On a local environment where that is prohibited, set
`GREP_TEST_FILTER='FullyQualifiedName!=Icod.Grep.Tests.CommandTests.RecursiveDeviceDefaultsMatchGnuPolicy'`
for the probe. CI leaves the filter unset and runs the complete suite.

The bridge DLL and package exist only in disposable probe outputs.
