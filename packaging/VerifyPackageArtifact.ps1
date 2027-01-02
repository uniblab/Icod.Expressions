param(
    [Parameter(Mandatory = $true)]
    [string]$ArtifactDirectory,

    [ValidateSet('Debug', 'Staging', 'Release')]
    [string]$Configuration = 'Release',

    [string]$ExpectedVersion = '',

    [string]$ExpectedId = '',

    [int]$ExpectedPackageCount = -1,

    [switch]$AllowNoPackages,

    [string]$GitHubOutputPath = '',

    [ValidatePattern('\A[0-9a-f]{40}\z')]
    [string]$ExpectedCommit
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$repositoryRoot = [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
Import-Module (Join-Path $PSScriptRoot 'RepositoryTools.psm1') -Force

function Get-NuspecField([Xml.XmlElement]$Metadata, [string]$Name) {
    $fields = $Metadata.SelectNodes("*[local-name()='$Name']")
    if ($fields.Count -ne 1 -or $fields[0].NamespaceURI -cne $Metadata.NamespaceURI) {
        throw "Expected exactly one nuspec '$Name' field."
    }
    return $fields[0]
}

function Get-RequiredEntry($Archive, [string]$Path) {
    # NuGet can extract on a case-insensitive file system.
    $entries = @($Archive.Entries | Where-Object {
        $_.FullName.Replace('\', '/').Equals($Path, [StringComparison]::OrdinalIgnoreCase)
    })
    if ($entries.Count -ne 1 -or $entries[0].FullName -cne $Path) {
        throw "Package must contain exactly one '$Path' with that spelling."
    }
    return $entries[0]
}

function Assert-Documentation($Archive, [string]$Path) {
    $entry = Get-RequiredEntry $Archive $Path
    $stream = $entry.Open()
    try {
        $reader = [Xml.XmlReader]::Create($stream)
        try {
            $doc = [Xml.XmlDocument]::new()
            $doc.Load($reader)
        } finally { $reader.Dispose() }
        if ($doc.SelectNodes('/doc/assembly/name').Count -ne 1 -or
            $doc.SelectSingleNode('/doc/assembly/name').InnerText -cne 'Icod.Expressions' -or
            $doc.SelectNodes('/doc/members/member[@name]/summary').Count -eq 0) {
            throw 'Expected Icod.Expressions assembly identity and documented members.'
        }
    } catch {
        throw "Invalid XML documentation in '$Path'. $($_.Exception.Message)"
    } finally { $stream.Dispose() }
}

function Assert-ExpressionsMetadata([Xml.XmlElement]$Metadata) {
    [xml]$project = Get-Content -LiteralPath (Join-Path $repositoryRoot 'Icod.Expressions.csproj') -Raw
    $properties = $project.SelectSingleNode('/Project/PropertyGroup[Version]')
    # NuGet writes space-separated tags. The project interpolates Version in both parts of the notes URL.
    $expected = @{
        id = $properties.AssemblyName
        version = $properties.Version
        authors = $properties.Authors
        copyright = $properties.Copyright
        description = $properties.Description
        license = $properties.PackageLicenseExpression
        readme = $properties.PackageReadmeFile
        tags = $properties.PackageTags.Replace(';', ' ')
        releaseNotes = $properties.PackageReleaseNotes.Replace('$(Version)', $properties.Version)
    }
    foreach ($name in $expected.Keys) {
        $field = Get-NuspecField $Metadata $name
        if ($field.InnerText -cne $expected[$name] -or $field.SelectNodes('*').Count -ne 0) {
            throw "The nuspec '$name' differs from Icod.Expressions.csproj."
        }
    }
    if ((Get-NuspecField $Metadata 'license').GetAttribute('type') -cne 'expression') {
        throw 'The nuspec license must be an expression.'
    }
    $repository = Get-NuspecField $Metadata 'repository'
    if ($repository.GetAttribute('type') -cne $properties.RepositoryType -or
        $repository.GetAttribute('url') -cne $properties.RepositoryUrl) {
        throw 'The nuspec repository differs from Icod.Expressions.csproj.'
    }
    if ($ExpectedCommit -and $repository.GetAttribute('commit') -cne $ExpectedCommit) {
        throw "The nuspec repository commit must be $ExpectedCommit."
    }

    $dependencies = Get-NuspecField $Metadata 'dependencies'
    $targets = $properties.TargetFrameworks.Split(';')
    $groups = foreach ($group in $dependencies.SelectNodes('*')) {
        if ($group.LocalName -cne 'group' -or $group.NamespaceURI -cne $Metadata.NamespaceURI -or
            $group.SelectNodes('*').Count -ne 0) {
            throw 'The nuspec dependencies must contain only empty groups.'
        }
        $group.GetAttribute('targetFramework')
    }
    if (-not [string]::IsNullOrWhiteSpace($dependencies.InnerText) -or
        @($groups).Count -ne $targets.Count -or (Compare-Object $targets $groups -CaseSensitive)) {
        throw 'The nuspec dependencies must contain one empty group per target framework.'
    }
}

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
            Assert-ExpressionsMetadata $metadata.NuspecMetadata
            foreach ($target in 'net8.0', 'net9.0', 'net10.0') {
                Assert-Documentation $archive "lib/$target/Icod.Expressions.xml"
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
                'README.md' = 'README.md'
                'locale-data/character-data.json' = 'src/Internal/Locales/character-data.json'
                'locale-data/collation-data.json' = 'src/Internal/Locales/Collation/collation-data.json'
                'locale-data/source-inventory.json' = 'tools/LocaleInventory/reference/source-inventory.json'
                'licenses/Locale-Data.txt' = 'licenses/Locale-Data.txt'
                'licenses/Unicode-3.0.txt' = 'licenses/Unicode-3.0.txt'
            }
            foreach ($path in $requiredFiles.Keys) {
                $entry = Get-RequiredEntry $archive $path
                $source = Join-Path $repositoryRoot $requiredFiles[$path]
                $expected = (Get-FileHash -LiteralPath $source -Algorithm SHA256).Hash
                $stream = $entry.Open()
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
