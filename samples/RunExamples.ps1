#requires -Version 7.0
param([string]$ArtifactDirectory = 'artifacts')

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

# Execute the same complete programs and check the output printed in the guide.
$guide = (Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot 'README.md')).Replace("`r`n", "`n")
$examples = [regex]::Matches($guide, '(?ms)^```csharp\n(?<source>.*?)^```\n\n```text\n(?<expected>.*?)^```$')
if ($examples.Count -eq 0 -or $examples.Count -ne [regex]::Matches($guide, '(?m)^```csharp$').Count) {
    throw 'Each C# example needs a matching expected output block.'
}

Import-Module (Join-Path $PSScriptRoot '../packaging/RepositoryTools.psm1') -Force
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

    $number = 0
    foreach ($example in $examples) {
        $number++
        Set-Content -LiteralPath $program -Value $example.Groups['source'].Value -Encoding utf8 -NoNewline
        dotnet build $project -c Release --no-restore -v:q
        if ($LASTEXITCODE -ne 0) { throw "Example $number failed to compile." }
        $lines = @(dotnet (Join-Path $work 'bin/Release/net10.0/Example.dll'))
        if ($LASTEXITCODE -ne 0) { throw "Example $number failed to run." }
        $actual = ($lines -join "`n") + "`n"
        $expected = $example.Groups['expected'].Value
        if ($actual -cne $expected) {
            throw "Example $number output differs.`nExpected`n$expected`nActual`n$actual"
        }
    }
    Write-Host "Verified $number examples against Icod.Expressions $version."
} finally {
    Remove-Item -LiteralPath $work -Recurse -Force
}
