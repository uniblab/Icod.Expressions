#requires -Version 7.0
param([string]$ArtifactDirectory = 'artifacts')

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

# Stop at the next fence so an unpaired program cannot borrow another example's output.
$pattern = '(?m)^```csharp\n(?<source>(?:(?!```)[^\n]*\n)+)```\n\n```text\n(?<expected>(?:(?!```)[^\n]*\n)+)```$'
$root = Split-Path -Parent $PSScriptRoot
$examples = foreach ($file in 'samples/README.md', 'doc/HOWTO-RECORDS.md') {
    $guide = (Get-Content -Raw -LiteralPath (Join-Path $root $file)).Replace("`r`n", "`n")
    $pairs = [regex]::Matches($guide, $pattern)
    if ($pairs.Count -eq 0 -or $pairs.Count -ne [regex]::Matches($guide, '(?m)^```csharp$').Count -or
        $pairs.Count -ne [regex]::Matches($guide, '(?m)^```text$').Count) {
        throw "Each C# example in $file needs a matching expected output block."
    }
    foreach ($pair in $pairs) {
        [pscustomobject]@{
            Location = "$file line " + $guide.Substring(0, $pair.Index).Split("`n").Length
            Source = $pair.Groups['source'].Value
            Expected = $pair.Groups['expected'].Value
        }
    }
}

Import-Module (Join-Path $root 'packaging/RepositoryTools.psm1') -Force
$packages = @(Get-ChildItem -File -LiteralPath $ArtifactDirectory -Filter '*.nupkg')
if ($packages.Count -ne 1) { throw 'Expected a directory with one Icod.Expressions package.' }
$package = $packages[0]
$metadata = Get-PackageMetadata -PackagePath $package.FullName
if ($metadata.Id -cne 'Icod.Expressions') { throw 'Expected the Icod.Expressions package.' }

$work = Join-Path ([IO.Path]::GetTempPath()) ('expressions-examples-' + [guid]::NewGuid().ToString('N'))
$project = Join-Path $work 'Example.csproj'
$program = Join-Path $work 'Program.cs'
$cache = Join-Path $work 'cache'
$feed = Join-Path $work 'feed'
New-Item -ItemType Directory -Path $work | Out-Null
try {
    New-Item -ItemType Directory -Path $feed | Out-Null
    Copy-Item -LiteralPath $package.FullName -Destination $feed
    $version = [Security.SecurityElement]::Escape($metadata.Version)
    @"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <OutputType>Exe</OutputType>
    <UseAppHost>false</UseAppHost>
    <LangVersion>13.0</LangVersion>
    <Nullable>enable</Nullable>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="Icod.Expressions" Version="[$version]" />
  </ItemGroup>
</Project>
"@ | Set-Content -LiteralPath $project -Encoding utf8
    dotnet restore $project --source $feed --packages $cache --no-http-cache
    if ($LASTEXITCODE -ne 0) { throw 'Local example restore failed.' }

    foreach ($example in $examples) {
        Write-Host "Checking $($example.Location)"
        Set-Content -LiteralPath $program -Value $example.Source -Encoding utf8 -NoNewline
        dotnet build $project -c Release --no-restore -v:q
        if ($LASTEXITCODE -ne 0) { throw "Example at $($example.Location) failed to compile." }
        $lines = @(dotnet (Join-Path $work 'bin/Release/net10.0/Example.dll'))
        if ($LASTEXITCODE -ne 0) { throw "Example at $($example.Location) failed to run." }
        $actual = ($lines -join "`n") + "`n"
        if (!$actual.Equals($example.Expected, [StringComparison]::Ordinal)) {
            throw "Output differs at $($example.Location).`nExpected`n$($example.Expected)`nActual`n$actual"
        }
    }
    Write-Host "Verified $($examples.Count) examples against Icod.Expressions $version."
} finally {
    Remove-Item -LiteralPath $work -Recurse -Force
}
