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
$version = (Get-PackageMetadata -PackagePath $candidate.FullName).Version
$temporary = Join-Path ([IO.Path]::GetTempPath()) ('artifact-' + [guid]::NewGuid().ToString('N'))
$copy = Join-Path $temporary $candidate.Name

function Test-CandidateCopy {
    & $verify -ArtifactDirectory $temporary -Configuration $Configuration -ExpectedVersion $version -ExpectedId Icod.Expressions -ExpectedPackageCount 1
}

function Edit-Nuspec($Entry, [string]$Change) {
    $reader = [IO.StreamReader]::new($Entry.Open())
    try { [xml]$spec = $reader.ReadToEnd() } finally { $reader.Dispose() }
    $metadata = $spec.package.metadata
    $readme = $metadata.SelectSingleNode("*[local-name()='readme']")
    switch ($Change) {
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
        Test-CandidateCopy 6>$null
    } catch {
        if (-not $_.Exception.Message.Contains($ExpectedError)) { throw }
        return
    }
    throw "Accepted $Change of $Path."
}

New-Item -ItemType Directory -Path $temporary | Out-Null
try {
    Copy-Item -LiteralPath $candidate.FullName -Destination $copy
    Test-CandidateCopy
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
} finally {
    Remove-Item -LiteralPath $temporary -Recurse -Force
}
