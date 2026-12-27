param(
    [Parameter(Mandatory = $true)][string]$OutputDirectory,
    [Parameter(Mandatory = $true)][string]$Scratch
)

$ErrorActionPreference = 'Stop'
# A difference and a usage error are both expected command outcomes.
$PSNativeCommandUseErrorActionPreference = $false
$left = Join-Path $Scratch 'left.txt'
$right = Join-Path $Scratch 'right.txt'
$stdout = Join-Path $Scratch 'stdout.txt'
$stderr = Join-Path $Scratch 'stderr.txt'

function Assert-Comparison {
    param([string]$Command, [string[]]$Options, [int]$Status, [string]$Output = '', [string]$Diagnostic = '')
    $binary = Join-Path $OutputDirectory "$Command.dll"
    & dotnet $binary @Options $left $right > $stdout 2> $stderr
    $actualStatus = $LASTEXITCODE
    $actualOutput = [IO.File]::ReadAllText($stdout).Replace("`r`n", "`n")
    $actualDiagnostic = [IO.File]::ReadAllText($stderr).Replace("`r`n", "`n")
    if ($actualStatus -ne $Status -or $actualOutput -cne $Output -or $actualDiagnostic -cne $Diagnostic) {
        throw "$Command $Options expected status $Status, got $actualStatus. stdout=[$actualOutput] stderr=[$actualDiagnostic]"
    }
}

[IO.File]::WriteAllText($left, "DEBUG one`n")
[IO.File]::WriteAllText($right, "DEBUG two`n")
Assert-Comparison diff @('-I', '^DEBUG') 0
Assert-Comparison sdiff @('-s', '-I', '^DEBUG') 0
Assert-Comparison diff @('-I', '^debug') 1 "1c1`n< DEBUG one`n---`n> DEBUG two`n"

# A group closed only in the other alternative cannot supply this reference.
$invalid = '\(DEBUG\)\|x\1'
foreach ($command in 'diff', 'sdiff') {
    $message = "${command}: invalid back-reference \1`nTry '$command --help' for more information.`n"
    Assert-Comparison $command @('-I', $invalid) 2 '' $message
    if ($command -eq 'diff') {
        Assert-Comparison diff @('-F', $invalid) 2 '' $message
    }
}

[IO.File]::WriteAllText($right, "TRACE two`n")
Assert-Comparison diff @('-I', '^DEBUG', '-I', '^TRACE') 0
[IO.File]::WriteAllText($right, "DEBUG two`nkeep`n")
Assert-Comparison diff @('-I', '^DEBUG') 1 "1c1,2`n< DEBUG one`n---`n> DEBUG two`n> keep`n"
[IO.File]::WriteAllText($left, "core`n")
[IO.File]::WriteAllText($right, "core`nDEBUG two`n")
Assert-Comparison diff @('-I', '^DEBUG') 0
Write-Host 'Nine diff and sdiff command checks passed with the candidate package.'
