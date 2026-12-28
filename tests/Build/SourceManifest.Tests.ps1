$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$validator = Join-Path $root 'tools/VerifySourceManifest.ps1'
$temporary = Join-Path ([IO.Path]::GetTempPath()) ('icod-source-' + [guid]::NewGuid().ToString('N'))
$manifest = 'doc/Icod.Expressions-A05-Source-Blobs.txt'
$corrections = 'doc/Icod.Expressions-Source-Corrections.json'
$source = 'src/RegularExpressions/RegularExpressionDiagnosticCode.cs'
$frozen = 'src/RegularExpressions/RegularExpressionCompileResult.cs'
$checks = 0

function Reset-Fixture {
    # Copy the actual tree so an unlisted/missing split file cannot be hidden by the ledger.
    $fixtureSource = Join-Path $temporary 'src'
    if (Test-Path $fixtureSource) { Remove-Item $fixtureSource -Recurse -Force }
    Copy-Item -LiteralPath (Join-Path $root 'src') -Destination $fixtureSource -Recurse
    $paths = @($manifest, $corrections, '.gitattributes')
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
    return Get-Content (Join-Path $temporary $corrections) -Raw | ConvertFrom-Json -AsHashtable |
        Where-Object { $_.path -ceq $source }
}
function Read-Split {
    return Get-Content (Join-Path $temporary $corrections) -Raw | ConvertFrom-Json -AsHashtable |
        Where-Object { $_.path -ceq 'src/RegularExpressions/GnuBasicCompiledRegularExpression.cs' }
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
    Reject 'unsafe relocation' {
        $entry = Read-Split
        $entry.replacements[0].path = 'src/Internal/Text/../DecodedInput.cs'
        Write-Corrections @($entry)
    } 'Invalid replacement for *'
    Reject 'colliding relocation' {
        $entry = Read-Split
        $entry.replacements[1].path = $entry.replacements[0].path.Replace('CompiledExpression.cs', 'compiledExpression.cs')
        Write-Corrections @($entry)
    } 'Duplicate replacement path *'
    Reject 'original source reused as another destination' {
        $entry = Read-Split
        $entry.replacements[0].path = $frozen
        Write-Corrections @($entry)
    } 'Invalid replacement for *'
    Reject 'duplicate destination across different records' {
        $entry = Read-Split
        $other = Read-Correction
        $other.Remove('correctedBlob')
        $other.replacements = @($entry.replacements[0])
        Write-Corrections @($entry, $other)
    } 'Duplicate replacement path *'
    Reject 'no-op at original path' {
        $entry = Read-Split
        $entry.replacements = @(@{path=$entry.path; blob=$entry.originalBlob})
        Write-Corrections @($entry)
    } 'Invalid replacement for *'
    Reject 'no replacement' {
        $entry = Read-Split
        $entry.replacements = @()
        Write-Corrections @($entry)
    } 'Invalid replacements for *'
    Reject 'malformed replacement blob' {
        $entry = Read-Split
        $entry.replacements[0].blob = 'invalid'
        Write-Corrections @($entry)
    } 'Invalid replacement for *'
    Reject 'unreviewed extra property' {
        $entry = Read-Split
        $entry.replacements[0].extra = 'unexpected'
        Write-Corrections @($entry)
    } 'Invalid replacement for *'
    Reject 'old source alongside move' {
        Set-Content (Join-Path $temporary (Read-Split).path) '// obsolete source'
    } 'Source drift for *old path*'
    Reject 'edited part of a split source' {
        Add-Content (Join-Path $temporary 'src/Internal/Text/DecodedInput.cs') '// mutation'
    } 'Source drift for src/Internal/Text/DecodedInput.cs*'
    Reject 'missing relocated parser' {
        Remove-Item (Join-Path $temporary 'src/Internal/Parsing/Parser.cs')
    } 'Source drift for src/Internal/Parsing/Parser.cs*'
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
