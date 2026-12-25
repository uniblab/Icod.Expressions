param(
    [Parameter(Mandatory)][string]$SnapshotPath,
    [string]$BaselinePath = (Join-Path $PSScriptRoot '../doc/Icod.Expressions-A00-Compiled-API.txt')
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
function Read-Api([string]$Path) {
    $types = [Collections.Generic.Dictionary[string,object]]::new([StringComparer]::Ordinal)
    $members = $null
    foreach ($line in Get-Content -LiteralPath $Path) {
        if ([string]::IsNullOrWhiteSpace($line) -or $line.StartsWith('#')) { continue }
        if ($line.StartsWith('  ')) {
            if ($null -eq $members -or -not $members.Add($line)) { throw 'Invalid or duplicate API member.' }
        } else {
            if ($types.ContainsKey($line)) { throw 'Duplicate API type.' }
            $members = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
            $types.Add($line, $members)
        }
    }
    if ($types.Count -eq 0) { throw 'Empty API snapshot.' }
    return ,$types
}
$baseline = Read-Api $BaselinePath
$current = Read-Api $SnapshotPath
foreach ($entry in $baseline.GetEnumerator()) {
    if (-not $current.ContainsKey($entry.Key)) { throw "Original API type changed or missing. $($entry.Key)" }
    foreach ($member in $entry.Value) {
        if (-not $current[$entry.Key].Contains($member)) { throw "Original API member missing from $($entry.Key). $member" }
    }
}
Write-Host "All $($baseline.Count) original public types and their declared members are preserved."
