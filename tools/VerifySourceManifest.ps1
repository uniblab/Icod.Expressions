param(
    [string]$RepositoryRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..')),
    [string]$OriginalRoot,
    [string]$ManifestPath,
    [string]$CorrectionsPath
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
if (-not $ManifestPath) { $ManifestPath = Join-Path $RepositoryRoot 'doc/Icod.Expressions-A05-Source-Blobs.txt' }
if (-not $CorrectionsPath) { $CorrectionsPath = Join-Path $RepositoryRoot 'doc/Icod.Expressions-Source-Corrections.json' }

# The extraction manifest stays immutable. Corrected source is reviewed separately.
$manifestBlob = & git hash-object --no-filters -- $ManifestPath
if ($LASTEXITCODE -ne 0 -or $manifestBlob -cne '15e6b8d82749a58c30f03faa13c014fb79e4d3fd') {
    throw 'The original A05 source manifest changed.'
}
$baseline = [Collections.Generic.Dictionary[string,string]]::new([StringComparer]::Ordinal)
foreach ($line in Get-Content -LiteralPath $ManifestPath) {
    if ($line -cnotmatch '^([0-9a-f]{40}) (src/[A-Za-z0-9_./-]+)$' -or
        $Matches[2].Split('/') -contains '..' -or $baseline.ContainsKey($Matches[2])) {
        throw 'Invalid or duplicate A05 source entry.'
    }
    $baseline.Add($Matches[2], $Matches[1])
}
if ($baseline.Count -ne 35) { throw 'The original A05 manifest must contain 35 entries.' }

$corrections = [Collections.Generic.Dictionary[string,string]]::new([StringComparer]::Ordinal)
$entries = @(Get-Content -LiteralPath $CorrectionsPath -Raw | ConvertFrom-Json -AsHashtable)
foreach ($entry in $entries) {
    if ($entry -isnot [Collections.IDictionary] -or
        (($entry.Keys | Sort-Object) -join ',') -cne 'correctedBlob,originalBlob,path,reason') {
        throw 'Invalid source correction record.'
    }
    $path = $entry.path
    if ($path -isnot [string] -or -not $baseline.ContainsKey($path)) { throw 'Unknown source correction path.' }
    if ($corrections.ContainsKey($path)) { throw "Duplicate source correction for $path." }
    if ($entry.originalBlob -cne $baseline[$path]) { throw "Original correction blob differs from A05 for $path." }
    if ($entry.correctedBlob -isnot [string] -or $entry.correctedBlob -cnotmatch '^[0-9a-f]{40}$' -or
        $entry.correctedBlob -ceq $entry.originalBlob -or $entry.reason -isnot [string] -or
        [string]::IsNullOrWhiteSpace($entry.reason)) { throw "Invalid corrected blob or reason for $path." }
    $corrections.Add($path, $entry.correctedBlob)
}

foreach ($path in $baseline.Keys) {
    if ($OriginalRoot) {
        $oldBlob = & git -C $OriginalRoot rev-parse "HEAD:$path"
        if ($LASTEXITCODE -ne 0 -or $oldBlob -cne $baseline[$path]) { throw "A05 original source mismatch for $path." }
    }
    $expected = $baseline[$path]
    if ($corrections.ContainsKey($path)) { $expected = $corrections[$path] }
    $actualPath = Join-Path $RepositoryRoot $path
    if (-not (Test-Path -LiteralPath $actualPath -PathType Leaf)) { throw "Source drift for $path. File is missing." }
    $actual = & git -C $RepositoryRoot hash-object "--path=$path" -- $actualPath
    if ($LASTEXITCODE -ne 0 -or $actual -cne $expected) { throw "Source drift for $path. Expected $expected, got $actual." }
}
Write-Host "A05 original manifest preserved. Verified $($baseline.Count - $corrections.Count) unchanged sources and $($corrections.Count) reviewed source correction(s)."
