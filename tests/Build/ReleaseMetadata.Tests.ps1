$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$validator = Join-Path $root '.github/scripts/Validate-ReleaseMetadata.ps1'
$temporary = Join-Path ([IO.Path]::GetTempPath()) ('icod-release-metadata-' + [guid]::NewGuid().ToString('N'))
$origin = Join-Path $temporary 'origin.git'
$checkout = Join-Path $temporary 'checkout'
$output = Join-Path $temporary 'output.txt'
$project = '<Project><PropertyGroup><Version>0.1.0-alpha.2</Version></PropertyGroup></Project>'
$script:checks = 0

function Invoke-Git([string[]]$Arguments) {
    & git @Arguments | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "Fixture git command failed: $Arguments" }
}
function Reset-Fixture {
    Invoke-Git @('checkout', '--quiet', '--force', 'main')
    Invoke-Git @('remote', 'set-url', 'origin', $origin)
    Set-Content -LiteralPath Icod.Expressions.csproj -Value $project
    Remove-Item -LiteralPath $output -Force -ErrorAction SilentlyContinue
}
function Assert-Rejected([string]$Name, [scriptblock]$Change, [string]$ExpectedMessage) {
    Reset-Fixture
    $arguments = @{} + $baseArguments
    & $Change $arguments
    $rejected = $false
    try { & $validator @arguments } catch {
        $rejected = $true
        if (-not $_.Exception.Message.Contains($ExpectedMessage)) { throw "Unrelated rejection for $Name`: $_" }
    }
    if (-not $rejected -or (Test-Path -LiteralPath $output)) { throw "Accepted invalid release metadata: $Name" }
    $script:checks++
}

New-Item -ItemType Directory -Path $checkout -Force | Out-Null
Push-Location $checkout
try {
    Invoke-Git @('init', '--quiet', '--bare', $origin)
    Invoke-Git @('init', '--quiet', '--initial-branch=main')
    Invoke-Git @('config', 'user.name', 'Release metadata fixture')
    Invoke-Git @('config', 'user.email', 'fixture@example.invalid')
    Set-Content -LiteralPath Icod.Expressions.csproj -Value $project
    Invoke-Git @('add', 'Icod.Expressions.csproj')
    Invoke-Git @('commit', '--quiet', '-m', 'Candidate on main')
    $mainCommit = (& git rev-parse HEAD).Trim()
    Invoke-Git @('remote', 'add', 'origin', $origin)
    Invoke-Git @('push', '--quiet', 'origin', 'main')
    Invoke-Git @('checkout', '--quiet', '-b', 'topic')
    Set-Content -LiteralPath outside.txt -Value 'Outside main'
    Invoke-Git @('add', 'outside.txt')
    Invoke-Git @('commit', '--quiet', '-m', 'Unmerged candidate')
    $topicCommit = (& git rev-parse HEAD).Trim()
    $baseArguments = @{
        EventName = 'push'; GitRef = 'refs/tags/v0.1.0-alpha.2'; RefName = 'v0.1.0-alpha.2'
        Commit = $mainCommit; ExpectedVersion = '0.1.0-alpha.2'; OutputPath = $output
    }
    Reset-Fixture
    & $validator @baseArguments
    if ((Get-Content -LiteralPath $output -Raw).Trim() -cne 'version=0.1.0-alpha.2') { throw 'Missing validated tag version.' }
    $script:checks++
    Reset-Fixture
    $dispatch = @{} + $baseArguments
    $dispatch.EventName = 'workflow_dispatch'; $dispatch.GitRef = 'refs/heads/main'; $dispatch.RefName = 'main'
    & $validator @dispatch
    if ((Get-Content -LiteralPath $output -Raw).Trim() -cne 'version=0.1.0-alpha.2') { throw 'Missing validated dry-run version.' }
    $script:checks++

    Assert-Rejected 'old alpha tag' { param($a) $a.GitRef='refs/tags/v0.1.0-alpha.1'; $a.RefName='v0.1.0-alpha.1' } 'Only the reviewed'
    Assert-Rejected 'stable tag' { param($a) $a.GitRef='refs/tags/v0.1.0'; $a.RefName='v0.1.0' } 'Only the reviewed'
    Assert-Rejected 'branch push' { param($a) $a.GitRef='refs/heads/main'; $a.RefName='main' } 'Only the reviewed'
    Assert-Rejected 'tag/ref-name mismatch' { param($a) $a.RefName='v0.1.0-alpha.3' } 'Only the reviewed'
    Assert-Rejected 'untrusted event' { param($a) $a.EventName='pull_request' } 'tag push or main validation'
    Assert-Rejected 'event casing' { param($a) $a.EventName='Push' } 'tag push or main validation'
    Assert-Rejected 'feature dispatch' { param($a) $a.EventName='workflow_dispatch'; $a.GitRef='refs/heads/topic'; $a.RefName='topic' } 'dispatched on main'
    Assert-Rejected 'tag dispatch' { param($a) $a.EventName='workflow_dispatch' } 'dispatched on main'
    Assert-Rejected 'dispatch ref-name mismatch' { param($a) $a.EventName='workflow_dispatch'; $a.GitRef='refs/heads/main'; $a.RefName='topic' } 'dispatched on main'
    Assert-Rejected 'short SHA' { param($a) $a.Commit=$mainCommit.Substring(0,7) } 'full release commit'
    Assert-Rejected 'different checkout' { param($a) $a.Commit=$topicCommit } 'checkout differs'
    Assert-Rejected 'unmerged commit' { param($a) Invoke-Git @('checkout','--quiet','topic'); $a.Commit=$topicCommit } 'contained in main'
    Assert-Rejected 'unavailable origin' { Invoke-Git @('remote','set-url','origin',(Join-Path $temporary 'missing.git')) } 'Could not fetch main'
    Assert-Rejected 'missing expected version' { param($a) $a.ExpectedVersion='' } 'reviewed alpha version'
    Assert-Rejected 'non-alpha expectation' { param($a) $a.ExpectedVersion='0.1.0' } 'reviewed alpha version'
    Assert-Rejected 'missing output path' { param($a) $a.OutputPath='' } 'output path'
    Assert-Rejected 'old project version' { Set-Content Icod.Expressions.csproj ($project.Replace('alpha.2','alpha.1')) } 'project must select'
    Assert-Rejected 'missing project version' { Set-Content Icod.Expressions.csproj '<Project />' } 'project must select'
    Assert-Rejected 'duplicate project version' { Set-Content Icod.Expressions.csproj '<Project><PropertyGroup><Version>0.1.0-alpha.2</Version><Version>0.1.0-alpha.2</Version></PropertyGroup></Project>' } 'project must select'
    Assert-Rejected 'malformed project' { Set-Content Icod.Expressions.csproj '<Project>' } 'project XML'
} finally {
    Pop-Location
    Remove-Item -LiteralPath $temporary -Recurse -Force -ErrorAction SilentlyContinue
}
Write-Host "PASS: $script:checks release metadata checks with real git ancestry"
