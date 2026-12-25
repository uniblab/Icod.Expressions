$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$checker = Join-Path $root 'packaging/VerifyPublicApi.ps1'
$temporary = Join-Path ([IO.Path]::GetTempPath()) ('icod-api-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory $temporary | Out-Null
$baseline = Join-Path $temporary 'original.txt'
$snapshot = Join-Path $temporary 'current.txt'
$original = @('sealed class Original.A', '  ctor()', '  method int First()', 'enum Original.B', '  One = 0')
$current = @('sealed class Original.A', '  ctor()', '  method int First()', '  method int Added()',
    'enum Original.B', '  One = 0', '  Two = 1', 'sealed class New.Provider', '  ctor()', '  method int First()')
$checks = 0
function Reject([string[]]$Lines, [string]$Expected) {
    $Lines | Set-Content $snapshot
    $rejected = $false
    try { & $checker -SnapshotPath $snapshot -BaselinePath $baseline } catch {
        if ($_.Exception.Message -notlike $Expected) { throw }
        $rejected = $true
    }
    if (-not $rejected) { throw 'Accepted removal or modification of an original API.' }
    $script:checks++
}
try {
    $original | Set-Content $baseline
    $current | Set-Content $snapshot
    & $checker -SnapshotPath $snapshot -BaselinePath $baseline
    $checks++
    Reject @('enum Original.B', '  One = 0') 'Original API type changed or missing.*'
    Reject @('sealed class Original.A', '  ctor()', 'enum Original.B', '  One = 0',
        'sealed class New.Provider', '  method int First()') 'Original API member missing*'
    Reject @('sealed class Original.A', '  method int First()', 'enum Original.B', '  One = 0') 'Original API member missing*'
    Reject @('sealed class Original.A', '  ctor()', '  method long First()', 'enum Original.B', '  One = 0') 'Original API member missing*'
    Reject @('sealed class Original.A', '  ctor()', '  method int First()', 'enum Original.B', '  One = 1') 'Original API member missing*'
    Reject @('class Original.A', '  ctor()', '  method int First()', 'enum Original.B', '  One = 0') 'Original API type changed or missing*'
    Reject @('sealed class Original.A', '  ctor()', '  method int First()', '  method int First()') 'Invalid or duplicate API member.'
    Reject @('sealed class Original.A', 'sealed class Original.A') 'Duplicate API type.'
    Reject @('  method int First()') 'Invalid or duplicate API member.'
    Reject @('# empty') 'Empty API snapshot.'
    Write-Host "PASS $checks original API preservation checks."
} finally {
    Remove-Item $temporary -Recurse -Force -ErrorAction SilentlyContinue
}
