$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$validator = Join-Path $root 'tools/VerifySourceManifest.ps1'
$temporary = Join-Path ([IO.Path]::GetTempPath()) ('icod-source-' + [guid]::NewGuid().ToString('N'))
$manifest = 'doc/Icod.Expressions-A05-Source-Blobs.txt'
$corrections = 'doc/Icod.Expressions-Source-Corrections.json'
$source = 'src/RegularExpressions/RequiredLiteralPrefixAnalyzer.cs'
$frozen = 'src/RegularExpressions/PosixCLocaleRegularExpressionCharacterClassProvider.cs'
$checks = 0

function Reset-Fixture {
    $paths = @($manifest, $corrections, '.gitattributes') + @(
        Get-Content (Join-Path $root $manifest) | ForEach-Object { ($_ -split ' ', 2)[1] }
    )
    foreach ($path in $paths) {
        $target = Join-Path $temporary $path
        New-Item -ItemType Directory -Path (Split-Path $target) -Force | Out-Null
        Copy-Item -LiteralPath (Join-Path $root $path) -Destination $target -Force
    }
}
function Write-Corrections($Entries) {
    ConvertTo-Json -InputObject @($Entries) -Depth 8 | Set-Content (Join-Path $temporary $corrections)
}
function Read-Correction {
    return @(Get-Content (Join-Path $temporary $corrections) -Raw | ConvertFrom-Json -AsHashtable)[0]
}
function Reject([string]$Name, [scriptblock]$Mutation, [string]$Expected) {
    Reset-Fixture
    & $Mutation
    $rejected = $false
    try { & $validator -RepositoryRoot $temporary } catch {
        if ($_.Exception.Message -notlike $Expected) { throw }
        $rejected = $true
    }
    if (-not $rejected) { throw "Accepted invalid source state $Name." }
    $script:checks++
}
try {
    New-Item -ItemType Directory $temporary | Out-Null
    & git -C $temporary init -q
    if ($LASTEXITCODE -ne 0) { throw 'Fixture git init failed.' }
    Reset-Fixture
    & $validator -RepositoryRoot $temporary
    $checks++
    Reject 'changed baseline hash' {
        $path = Join-Path $temporary $manifest
        (Get-Content $path -Raw).Replace('5c1951795830e79720f73e09cabdbdb37cb27982', ('0' * 40)) | Set-Content $path
    } 'The original A05 source manifest changed.'
    Reject 'missing baseline entry' {
        $path = Join-Path $temporary $manifest
        @(Get-Content $path)[0..33] | Set-Content $path
    } 'The original A05 source manifest changed.'
    Reject 'duplicate baseline entry' {
        $path = Join-Path $temporary $manifest
        Add-Content $path (Get-Content $path)[0]
    } 'The original A05 source manifest changed.'
    Reject 'missing correction' { Write-Corrections @() } 'Source drift for *'
    Reject 'duplicate correction' {
        $entry = Read-Correction
        Write-Corrections @($entry, $entry)
    } 'Duplicate source correction for *'
    Reject 'unknown source' {
        $entry = Read-Correction
        $entry.path = 'src/RegularExpressions/Unknown.cs'
        Write-Corrections @($entry)
    } 'Unknown source correction path.'
    Reject 'path traversal' {
        $entry = Read-Correction
        $entry.path = '../RequiredLiteralPrefixAnalyzer.cs'
        Write-Corrections @($entry)
    } 'Unknown source correction path.'
    Reject 'changed original correction blob' {
        $entry = Read-Correction
        $entry.originalBlob = '0' * 40
        Write-Corrections @($entry)
    } 'Original correction blob differs from A05 for *'
    Reject 'no-op correction' {
        $entry = Read-Correction
        $entry.correctedBlob = $entry.originalBlob
        Write-Corrections @($entry)
    } 'Invalid corrected blob or reason for *'
    Reject 'malformed corrected hash' {
        $entry = Read-Correction
        $entry.correctedBlob = 'invalid'
        Write-Corrections @($entry)
    } 'Invalid corrected blob or reason for *'
    Reject 'incorrect corrected hash' {
        $entry = Read-Correction
        $entry.correctedBlob = '0' * 40
        Write-Corrections @($entry)
    } 'Source drift for *'
    Reject 'missing reason' {
        $entry = Read-Correction
        $entry.reason = ''
        Write-Corrections @($entry)
    } 'Invalid corrected blob or reason for *'
    Reject 'unexpected record property' {
        $entry = Read-Correction
        $entry.extra = 'unexpected'
        Write-Corrections @($entry)
    } 'Invalid source correction record.'
    Reject 'non-object record' { Write-Corrections @('invalid') } 'Invalid source correction record.'
    Reject 'edited corrected source' { Add-Content (Join-Path $temporary $source) '// mutation' } 'Source drift for *'
    Reject 'edited unlisted source' { Add-Content (Join-Path $temporary $frozen) '// mutation' } 'Source drift for *'
    Reject 'missing source' { Remove-Item (Join-Path $temporary $frozen) } 'Source drift for *'

    Reset-Fixture
    & git -C $temporary add .
    if ($LASTEXITCODE -ne 0) { throw 'Fixture git add failed.' }
    & git -C $temporary -c user.name=Fixture -c user.email=fixture@example.invalid commit -qm fixture
    if ($LASTEXITCODE -ne 0) { throw 'Fixture commit failed.' }
    $rejected = $false
    try { & $validator -RepositoryRoot $temporary -OriginalRoot $temporary } catch {
        if ($_.Exception.Message -notlike 'A05 original source mismatch for *') { throw }
        $rejected = $true
    }
    if (-not $rejected) { throw 'Accepted corrected source as the original extraction.' }
    $checks++
    Write-Host "PASS $checks source manifest and reviewed correction checks."
} finally {
    Remove-Item $temporary -Recurse -Force -ErrorAction SilentlyContinue
}
