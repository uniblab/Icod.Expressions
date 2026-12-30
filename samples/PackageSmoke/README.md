# GNU/POSIX package consumer

The consumer restores `Icod.Expressions` from an isolated local feed. It checks
the assembly identity, leftmost-longest matching on strings and source-byte
offsets on byte input. [Locale checks](LocaleChecks.cs) exercise the
public providers and compare the catalog and embedded collation resources
to the manifests from the restored package. The [qualification guide](../../doc/LOCALE-PACKAGE.md)
lists expected capabilities and the conditions for enabling matching.

To test a local .NET 8 candidate from the repository root with a fresh cache,
run the following in PowerShell.

```powershell
$env:NUGET_PACKAGES = Join-Path ([IO.Path]::GetTempPath()) ([guid]::NewGuid().ToString('N'))
dotnet pack Icod.Expressions.csproj -c Staging -p:TargetFrameworks=net8.0 -o artifacts
dotnet restore samples/PackageSmoke/PackageSmoke.csproj -p:TargetFrameworks=net8.0 --source artifacts
dotnet run --project samples/PackageSmoke/PackageSmoke.csproj -c Staging -f net8.0 -p:TargetFrameworks=net8.0 --no-restore
```
