param(
    [Parameter(Mandatory = $true)]
    [string]$ArtifactDirectory,

    [ValidateSet('Debug', 'Staging', 'Release')]
    [string]$Configuration = 'Release',

    [string]$ExpectedVersion = '',

    [string]$ExpectedId = '',

    [int]$ExpectedPackageCount = -1,

    [switch]$AllowNoPackages,

    [string]$GitHubOutputPath = ''
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$repositoryRoot = [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
Import-Module (Join-Path $PSScriptRoot 'RepositoryTools.psm1') -Force

if (-not [System.IO.Path]::IsPathRooted($ArtifactDirectory)) {
    $ArtifactDirectory = Join-Path $repositoryRoot $ArtifactDirectory
}
$ArtifactDirectory = [System.IO.Path]::GetFullPath($ArtifactDirectory)
if (-not (Test-Path -LiteralPath $ArtifactDirectory -PathType Container)) {
    throw "Artifact directory '$ArtifactDirectory' does not exist."
}

$packages = @(
    Get-ChildItem -LiteralPath $ArtifactDirectory -Filter '*.nupkg' -File |
        Where-Object { -not $_.Name.EndsWith('.symbols.nupkg', [System.StringComparison]::OrdinalIgnoreCase) } |
        Sort-Object Name
)

if (0 -eq $packages.Count -and -not $AllowNoPackages) {
    $suffix = if ([string]::IsNullOrWhiteSpace($ExpectedVersion)) { '' } else { " with version '$ExpectedVersion'" }
    throw "No NuGet packages$suffix were found in '$ArtifactDirectory'."
}
if (0 -le $ExpectedPackageCount -and $packages.Count -ne $ExpectedPackageCount) {
    throw "Expected $ExpectedPackageCount NuGet package(s) in '$ArtifactDirectory'; found $($packages.Count)."
}

Add-Type -AssemblyName System.IO.Compression.FileSystem
foreach ($package in $packages) {
    $metadata = Get-PackageMetadata -PackagePath $package.FullName
    if (-not [string]::IsNullOrWhiteSpace($ExpectedVersion) -and $metadata.Version -cne $ExpectedVersion) {
        throw "Package '$($package.Name)' has version '$($metadata.Version)', expected '$ExpectedVersion'."
    }
    if (-not [string]::IsNullOrWhiteSpace($ExpectedId)) {
        if ($metadata.Id -cne $ExpectedId -or
            $package.Name -cne "$ExpectedId.$ExpectedVersion.nupkg") {
            throw "Package '$($package.Name)' does not match $ExpectedId $ExpectedVersion."
        }
    }
    Write-Host "Verifying $($metadata.Id) $($metadata.Version): $($package.FullName)"

    $archive = [System.IO.Compression.ZipFile]::OpenRead($package.FullName)
    try {
        if (0 -eq $archive.Entries.Count) {
            throw "Package '$($package.FullName)' is empty."
        }

        if ($metadata.Id -ceq 'Icod.Expressions') {
            if ($metadata.Readme -cne 'README.md') {
                throw "Package '$($package.Name)' must declare README.md exactly once."
            }
            if ($metadata.DependencyCount -ne 0) {
                throw "Package '$($package.Name)' must have no NuGet dependencies."
            }
        } elseif (-not [string]::IsNullOrWhiteSpace($metadata.Readme)) {
            $readmeEntry = $archive.Entries |
                Where-Object { $_.FullName -eq $metadata.Readme } |
                Select-Object -First 1
            if ($null -eq $readmeEntry) {
                throw "Package '$($package.FullName)' declares missing readme '$($metadata.Readme)'."
            }
        }

        if (-not [string]::IsNullOrWhiteSpace($ExpectedId)) {
            # A ref/ or runtimes/ asset could take precedence over a verified lib/ assembly.
            $actualDlls = @(
                $archive.Entries |
                    Where-Object { $_.FullName -like '*.dll' } |
                    ForEach-Object { $_.FullName } |
                    Sort-Object
            )
            $expectedDlls = @(
                "lib/net8.0/$ExpectedId.dll",
                "lib/net9.0/$ExpectedId.dll",
                "lib/net10.0/$ExpectedId.dll"
            ) | Sort-Object
            if (($actualDlls -join '|') -cne ($expectedDlls -join '|')) {
                throw "Package '$($package.Name)' does not contain only the expected net8.0/net9.0/net10.0 library DLLs."
            }
        }

        if ($metadata.Id -ceq 'Icod.Expressions') {
            $requiredFiles = @{
                'README.md' = 'doc/nuget/README.md'
                'locale-data/character-data.json' = 'src/Internal/Locales/character-data.json'
                'locale-data/collation-data.json' = 'src/Internal/Locales/Collation/collation-data.json'
                'locale-data/source-inventory.json' = 'tools/LocaleInventory/reference/source-inventory.json'
                'licenses/Locale-Data.txt' = 'licenses/Locale-Data.txt'
                'licenses/Unicode-3.0.txt' = 'licenses/Unicode-3.0.txt'
            }
            foreach ($path in $requiredFiles.Keys) {
                # NuGet can extract on a case-insensitive file system.
                $entries = @($archive.Entries | Where-Object {
                    $_.FullName.Replace('\', '/').Equals($path, [StringComparison]::OrdinalIgnoreCase)
                })
                if ($entries.Count -ne 1 -or $entries[0].FullName -cne $path) {
                    throw "Package '$($package.Name)' must contain exactly one '$path' with that spelling."
                }
                $source = Join-Path $repositoryRoot $requiredFiles[$path]
                $expected = (Get-FileHash -LiteralPath $source -Algorithm SHA256).Hash
                $stream = $entries[0].Open()
                try {
                    $actual = (Get-FileHash -InputStream $stream -Algorithm SHA256).Hash
                } finally {
                    $stream.Dispose()
                }
                if ($actual -cne $expected) { throw "Packaged '$path' differs from '$source'." }
            }
        }

        $toolSettings = @(
            $archive.Entries |
                Where-Object { $_.FullName.EndsWith('/DotnetToolSettings.xml', [System.StringComparison]::OrdinalIgnoreCase) }
        )
        if (1 -lt $toolSettings.Count) {
            throw "Package '$($package.FullName)' contains multiple DotnetToolSettings.xml files."
        }
    } finally {
        $archive.Dispose()
    }
}

if (-not [string]::IsNullOrWhiteSpace($GitHubOutputPath)) {
    "package_count=$($packages.Count)" >> $GitHubOutputPath
    "has_packages=$((0 -lt $packages.Count).ToString().ToLowerInvariant())" >> $GitHubOutputPath
}

Write-Host "Exact package verification completed successfully for $($packages.Count) package(s) ($Configuration)."
