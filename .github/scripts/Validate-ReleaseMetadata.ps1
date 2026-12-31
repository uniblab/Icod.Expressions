param(
    [string]$EventName = $env:GITHUB_EVENT_NAME,
    [string]$GitRef = $env:GITHUB_REF,
    [string]$RefName = $env:GITHUB_REF_NAME,
    [string]$Commit = $env:GITHUB_SHA,
    [string]$ExpectedVersion = $env:RELEASE_VERSION,
    [string]$OutputPath = $env:GITHUB_OUTPUT
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

if ($ExpectedVersion -cnotmatch '\A(?:0|[1-9][0-9]*)(?:\.(?:0|[1-9][0-9]*)){2}\z') {
    throw 'A reviewed stable version in major.minor.patch form is required.'
}
if ($EventName -ceq 'push') {
    $tag = "v$ExpectedVersion"
    if ($GitRef -cne "refs/tags/$tag" -or $RefName -cne $tag) {
        throw "Only the reviewed $tag tag is accepted for publication."
    }
} elseif ($EventName -ceq 'workflow_dispatch') {
    if ($GitRef -cne 'refs/heads/main' -or $RefName -cne 'main') {
        throw 'Release validation must be dispatched on main.'
    }
} else {
    throw 'Release metadata requires a tag push or main validation dispatch.'
}
if ($Commit -cnotmatch '^[0-9a-f]{40}$') { throw 'A full release commit SHA is required.' }
if ([string]::IsNullOrWhiteSpace($OutputPath)) { throw 'A workflow output path is required.' }
$head = (& git rev-parse HEAD).Trim()
if ($LASTEXITCODE -ne 0 -or $head -cne $Commit) { throw 'The checkout differs from the release commit.' }
git fetch --quiet origin main --no-tags
if ($LASTEXITCODE -ne 0) { throw 'Could not fetch main.' }
git merge-base --is-ancestor $Commit origin/main
if ($LASTEXITCODE -ne 0) { throw 'The release commit must be contained in main.' }
try { [xml]$project = Get-Content -LiteralPath Icod.Expressions.csproj -Raw }
catch { throw 'Release project XML could not be read.' }
$versions = @($project.SelectNodes('/Project/PropertyGroup/Version'))
if ($versions.Count -ne 1 -or $versions[0].InnerText -cne $ExpectedVersion) {
    throw "The project must select the reviewed version $ExpectedVersion exactly once."
}
$notes = "doc/$ExpectedVersion-RELEASE.md"
if (-not (Test-Path -LiteralPath $notes -PathType Leaf) -or
    [string]::IsNullOrWhiteSpace((Get-Content -LiteralPath $notes -Raw))) {
    throw "Release notes are missing or empty at $notes."
}
[IO.File]::AppendAllText($OutputPath, "version=$ExpectedVersion`n", [Text.UTF8Encoding]::new($false))
Write-Host "Validated $ExpectedVersion at $Commit ($EventName)."
