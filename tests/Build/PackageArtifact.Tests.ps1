param(
    [string]$ArtifactDirectory = 'artifacts',
    [ValidateSet('Debug', 'Staging', 'Release')][string]$Configuration = 'Debug'
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
Import-Module (Join-Path $root 'packaging/RepositoryTools.psm1') -Force
$verify = Join-Path $root 'packaging/VerifyPackageArtifact.ps1'
$packages = @(Get-ChildItem -LiteralPath $ArtifactDirectory -File -Filter '*.nupkg')
if ($packages.Count -ne 1) { throw 'Expected one candidate package.' }
$candidate = $packages[0]
$original = Get-PackageMetadata -PackagePath $candidate.FullName
$temporary = Join-Path ([IO.Path]::GetTempPath()) ('artifact-' + [guid]::NewGuid().ToString('N'))
$copy = Join-Path $temporary $candidate.Name
$rejected = 0
$verification = @{
    ArtifactDirectory = $temporary
    Configuration = $Configuration
    ExpectedId = 'Icod.Expressions'
    ExpectedVersion = $original.Version
    ExpectedPackageCount = 1
}
# Source archives can be built locally without Git metadata. CI always knows the checkout SHA.
$commit = $env:GITHUB_SHA
if (-not $commit) { $commit = $original.NuspecMetadata.repository.GetAttribute('commit') }
if ($commit) { $verification.ExpectedCommit = $commit }

function Edit-Nuspec($Entry, [string]$Change) {
    $reader = [IO.StreamReader]::new($Entry.Open())
    try { [xml]$spec = $reader.ReadToEnd() } finally { $reader.Dispose() }
    $metadata = $spec.package.metadata
    $readme = $metadata.SelectSingleNode("*[local-name()='readme']")
    switch -Wildcard ($Change) {
        'authors'     { $metadata.authors = 'Unknown' }
        'copyright'   { $metadata.copyright = 'Incorrect copyright notice' }
        'description' { $metadata.description = 'Old package description' }
        'tags'        { $metadata.tags = 'regex' }
        'license'     { $metadata.license.InnerText = 'MIT' }
        'license-type' { $metadata.license.SetAttribute('type', 'file') }
        'releaseNotes' { $metadata.releaseNotes = $metadata.releaseNotes.Replace("/blob/v$($original.Version)/", '/blob/main/') }
        'repository-url' { $metadata.repository.SetAttribute('url', 'https://example.invalid/') }
        'repository-type' { $metadata.repository.SetAttribute('type', 'other') }
        'missing-commit' { $metadata.repository.RemoveAttribute('commit') }
        'wrong-commit' { $metadata.repository.SetAttribute('commit', ('0' * 40)) }
        'repeat-*' {
            $name = $Change.Substring('repeat-'.Length)
            $field = $spec.SelectSingleNode("//*[local-name()='$name']")
            $null = $field.ParentNode.AppendChild($field.CloneNode($true))
        }
        'missing-notes' { $null = $metadata.RemoveChild($metadata.SelectSingleNode("*[local-name()='releaseNotes']")) }
        'missing-dependencies' { $null = $metadata.RemoveChild($metadata.dependencies) }
        'missing-group' { $null = $metadata.dependencies.RemoveChild($metadata.dependencies.group[0]) }
        'duplicate-group' { $metadata.dependencies.group[0].targetFramework = $metadata.dependencies.group[1].targetFramework }
        'wrong-group' { $metadata.dependencies.group[0].targetFramework = 'net7.0' }
        'nonempty-group' { $metadata.dependencies.group[0].InnerText = 'unexpected' }
        'undeclared' { $null = $metadata.RemoveChild($readme) }
        'redirected' { $readme.InnerText = 'licenses/Locale-Data.txt' }
        'repeated'   { $null = $metadata.AppendChild($readme.CloneNode($true)) }
        'dependency' {
            $group = $metadata.dependencies.group[0]
            $dependency = $spec.CreateElement('dependency', $group.NamespaceURI)
            $dependency.SetAttribute('id', 'Unexpected.Dependency')
            $dependency.SetAttribute('version', '1.0.0')
            $null = $group.AppendChild($dependency)
        }
        default { throw "Unknown nuspec change '$Change'." }
    }
    $stream = $Entry.Open()
    try {
        $stream.SetLength(0)
        $spec.Save($stream)
    } finally {
        $stream.Dispose()
    }
}

function Assert-Rejected([string]$Path, [string]$Change, [string]$ExpectedError = $Path) {
    Copy-Item -LiteralPath $candidate.FullName -Destination $copy -Force
    $archive = [IO.Compression.ZipFile]::Open($copy, [IO.Compression.ZipArchiveMode]::Update)
    try {
        $entry = $archive.GetEntry($Path)
        if ($Change -eq 'extra-dll') {
            $source = $archive.GetEntry('lib/net8.0/Icod.Expressions.dll').Open()
            $target = $archive.CreateEntry($Path).Open()
            try { $source.CopyTo($target) } finally {
                $target.Dispose()
                $source.Dispose()
            }
        } elseif ($null -eq $entry) {
            throw "Missing original $Path."
        } elseif ($Path -eq 'Icod.Expressions.nuspec') {
            Edit-Nuspec $entry $Change
        } elseif ($Change -in 'wrong-assembly', 'empty-members') {
            $reader = [IO.StreamReader]::new($entry.Open())
            try { [xml]$documentation = $reader.ReadToEnd() } finally { $reader.Dispose() }
            if ($Change -eq 'wrong-assembly') {
                $documentation.doc.assembly.name = 'Other.Library'
            } else {
                $documentation.doc.members.RemoveAll()
            }
            $stream = $entry.Open()
            try {
                $stream.SetLength(0)
                $documentation.Save($stream)
            } finally { $stream.Dispose() }
        } elseif ($Change -eq 'remove') {
            $entry.Delete()
        } elseif ($Change -eq 'replace') {
            # Preserve the file length so the verifier must compare the contents.
            $stream = $entry.Open()
            try {
                $first = $stream.ReadByte()
                $stream.Position = 0
                $stream.WriteByte($first -bxor 1)
            } finally {
                $stream.Dispose()
            }
        } else {
            $name = if ($Change -eq 'case') { $Path.ToUpperInvariant() } else { $Path }
            $stream = $archive.CreateEntry($name).Open()
            try { $stream.WriteByte(0) } finally { $stream.Dispose() }
        }
    } finally {
        $archive.Dispose()
    }
    try {
        & $verify @verification 6>$null
    } catch {
        if (-not $_.Exception.Message.Contains($ExpectedError)) { throw }
        $script:rejected++
        return
    }
    throw "Accepted $Change of $Path."
}

New-Item -ItemType Directory -Path $temporary | Out-Null
try {
    Copy-Item -LiteralPath $candidate.FullName -Destination $copy
    & $verify @verification
    foreach ($framework in 'net8.0', 'net9.0', 'net10.0') {
        foreach ($change in 'remove', 'replace', 'duplicate', 'case', 'wrong-assembly', 'empty-members') {
            Assert-Rejected "lib/$framework/Icod.Expressions.xml" $change
        }
    }
    foreach ($field in 'authors', 'copyright', 'description', 'tags', 'license', 'releaseNotes') {
        Assert-Rejected 'Icod.Expressions.nuspec' $field $field
    }
    Assert-Rejected 'Icod.Expressions.nuspec' 'license-type' 'license'
    Assert-Rejected 'Icod.Expressions.nuspec' 'repository-url' 'repository'
    Assert-Rejected 'Icod.Expressions.nuspec' 'repository-type' 'repository'
    if ($commit) {
        Assert-Rejected 'Icod.Expressions.nuspec' 'missing-commit' 'repository commit'
        Assert-Rejected 'Icod.Expressions.nuspec' 'wrong-commit' 'repository commit'
    }
    foreach ($field in 'metadata', 'id', 'version', 'releaseNotes', 'dependencies') {
        Assert-Rejected 'Icod.Expressions.nuspec' "repeat-$field" $field
    }
    Assert-Rejected 'Icod.Expressions.nuspec' 'missing-notes' 'releaseNotes'
    foreach ($change in 'missing-dependencies', 'missing-group', 'duplicate-group', 'wrong-group', 'nonempty-group') {
        Assert-Rejected 'Icod.Expressions.nuspec' $change 'dependencies'
    }
    foreach ($change in 'undeclared', 'redirected', 'repeated') {
        Assert-Rejected 'Icod.Expressions.nuspec' $change 'README.md'
    }
    Assert-Rejected 'Icod.Expressions.nuspec' 'dependency' 'dependencies'
    Assert-Rejected 'ref/net8.0/Icod.Expressions.dll' 'extra-dll' 'library DLLs'
    Assert-Rejected 'runtimes/linux-x64/lib/net8.0/Icod.Expressions.dll' 'extra-dll' 'library DLLs'
    foreach ($path in @(
        'README.md',
        'locale-data/character-data.json', 'locale-data/collation-data.json', 'locale-data/source-inventory.json',
        'licenses/Locale-Data.txt', 'licenses/Unicode-3.0.txt'
    )) {
        foreach ($change in 'remove', 'replace', 'duplicate', 'case') {
            Assert-Rejected $path $change
        }
    }
    Write-Host "Verified the original and rejected $rejected damaged package copies."
} finally {
    Remove-Item -LiteralPath $temporary -Recurse -Force
}
