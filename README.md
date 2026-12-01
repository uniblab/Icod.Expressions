# Icod.Expressions

## NAME

`Icod.Expressions` — managed GNU-style regular expressions for .NET strings and
authoritative byte input.

## STATUS

This repository contains the semantics-neutral extraction of the regex engine
from [`Icod.CommandFramework`](https://github.com/uniblab/Icod.CommandFramework).
Version `0.1.0-alpha.2` is a **prerelease internal-engine checkpoint** retaining
the original extraction baseline. Its [release notes](doc/ALPHA-2-RELEASE.md)
describe the public/internal scope and alpha limitations; the
[publish sequence](doc/ALPHA-2-PUBLISH.md) requires exact-commit qualification.
The alpha.1 [release record](doc/ALPHA-RELEASE.md) remains historical.
The copied public types retain their original
`Icod.CommandFramework.RegularExpressions` and `Icod.CommandFramework.Text`
namespaces while extraction parity and the later compatibility bridge are
reviewed. Do not reference both assemblies' duplicate type names in one
consumer without an explicit migration plan.

The existing CommandFramework implementation remains in place. Extraction
does not remove it, redirect consumers, or fix its known behavior differences.

The internal PCRE engines have a reviewed [four-mode complete-match profile](doc/PCRE-SUPPORTED-PROFILES.md)
for raw bytes, UTF8, raw 16-bit units and UTF16. The profile records supported,
deferred and rejected representatives, compiled declarations and public delivery
exit criteria. Qualified Soft/Hard partial matching now includes terminal controls
and ordinary/atomic script runs. PCRE APIs remain internal; the package's public
entry points are the inherited GNU providers. Iteration, substitution and public
PCRE delivery remain later roadmap work. [Partial operation](doc/PCRE-TERMINAL-SCRIPT-PARTIAL.md)

## SYNOPSIS

```csharp
using Icod.CommandFramework.RegularExpressions;

var provider = new GnuExtendedRegularExpressionProvider(
    PosixCLocaleRegularExpressionCharacterClassProvider.Instance
);
var compiled = provider.Compile("(a|aa)");
if (!compiled.IsSuccess) {
    Console.Error.WriteLine(compiled.Diagnostic?.Code);
    return;
}

var result = compiled.Expression!.Match("zaa");
if (result.IsSuccess && result.IsMatch) {
    Console.WriteLine($"{result.Match!.Index}: {result.Match.Value}"); // 1: aa
}
```

The [package-only sample](https://github.com/uniblab/Icod.Expressions/blob/main/samples/PackageSmoke/Program.cs) also checks source
byte offsets. Its project references the locally built NuGet package, not the
library project or CommandFramework.

## DESCRIPTION

The three providers compile GNU Basic, Extended, and Emacs-style operator
profiles. The engine selects a leftmost-longest whole match, returns numbered
captures, and provides controlled compile and match diagnostics. Providers
accept an injectable character-class/collation policy; the default uses the
current .NET culture, while `PosixCLocaleRegularExpressionCharacterClassProvider.Instance`
selects the built-in invariant C-locale policy.

`ICompiledRegularExpression.Match(string)` returns UTF-16 positions. Its
`ReadOnlyMemory<byte>` overload accepts byte-valued input or explicitly
decoded UTF-8 and returns authoritative source-byte positions. Set
`RegularExpressionInputOptions.DecodingMode` and `InvalidEncodingPolicy` to
choose decoding and malformed-input behavior. Prepared byte input supports
repeated searches without changing the source-byte coordinate contract.

`RegularExpressionOptions` controls case comparison, newline sensitivity,
line separator, NUL matching, compatibility handling of invalid repetition
and empty ranges, and nesting/match-state limits. The compile provider
selects the grammar: passing an option record whose `Syntax` names another
grammar does not override that provider.

## RESULTS

Check `IsSuccess` before using a compile or match result. A successful
no-match has `IsSuccess == true`, `IsMatch == false`, and a null `Match`;
controlled failures carry a `RegularExpressionDiagnostic`. String captures
use UTF-16 indices and byte captures use source-byte indices. Cancellation
tokens are accepted by compile and match operations; the async overloads
do not offload synchronous matching to a thread pool.

## BUILD AND TEST

Install the .NET 8, 9, and 10 SDKs or targeting packs and runtimes.
The local build scripts follow the shared `uniblab/.github` Debug sequence:
`clean → restore → build → test → pack → validate`. The package check
requires exactly one `Icod.Expressions` package containing its README and
the net8.0, net9.0, and net10.0 library DLLs. Run from the repository root:

```cmd
build.cmd
```

```sh
./build.sh
```

Pass `clean`, `restore`, `build`, `test`, `pack`, or `validate` as the
first argument to run one stage. For the Staging parity and consumer probes:

```sh
dotnet restore Icod.Expressions.sln
dotnet build Icod.Expressions.sln -c Staging --no-restore
dotnet test Icod.Expressions.sln -c Staging --no-build --no-restore
dotnet run --project tools/RegularExpressionParityBaseline/RegularExpressionParityBaseline.csproj \
  -c Staging -f net10.0 -- --verify doc/Icod.Expressions-A04-Parity-Baseline.jsonl
sh tools/verify-frozen-corpus.sh
sh tools/verify-frozen-source.sh
```

On Linux/glibc, run the additional C-locale ASCII differential:

```sh
dotnet run --project tools/PosixRegexDifferential/PosixRegexDifferential.csproj -c Staging
```

The library and parity runner target `net8.0`, `net9.0`, and `net10.0` with
C# 13. Pull requests compile and run the complete suite only on Linux x64 targeting
`net8.0`. The PR overrides `TargetFrameworks` for the solution, test project,
validation tools and isolated package consumer. SDK 10 supplies the C# 13
compiler; the PR application and test outputs target .NET 8.

The test project defaults to `net10.0` for local builds and the existing main
and release paths. Main retains all six OS/architecture combinations, library
builds for .NET 8/9/10 and .NET 10 tests. Release validation retains its full
existing target/package gates. The full three-platform frozen comparison and
old-client consumer probes run after main pushes and by manual dispatch in
[compatibility CI](https://github.com/uniblab/Icod.Expressions/actions/workflows/compatibility.yml).
Build-script qualification runs on Linux for PRs and all three operating
systems for main pushes. See the [PR validation policy](doc/CI-PR-NET8-LINUX.md).
CI requires 214 focused tests: the original 193-test
copy-time corpus, five consumer-shaped cases, and 16 A02 syntax-option cases.
It also checks the original 44-case parity fixture on .NET 10 across
Windows, Linux, and macOS. The copied production files and original tests
retain their pinned Git blobs. Run `sh tools/verify-a05-candidate.sh` to check
the consolidated source, corpus, and oracle-tool identities.

To inspect a local, unpublished package and its independent consumer:

```sh
dotnet pack Icod.Expressions.csproj -c Staging -o artifacts
dotnet restore samples/PackageSmoke/PackageSmoke.csproj --source artifacts
dotnet run --project samples/PackageSmoke/PackageSmoke.csproj -c Staging -f net10.0
```

With PowerShell and .NET 10, the old-client forwarding check compiles against
the published CommandFramework 2.2.1 package, then checks all 26 forwarded
public identities and representative matches through the unpublished local
Expressions package. CI runs it on Windows, macOS, and Linux:

```powershell
./tools/ForwardingSmoke/run.ps1 -PackageFeed artifacts
```

The cross-platform consumer probe runs 725 old-package-compiled cases:
611 regex consumers from CoreUtils (174), ProcPs (24), DiffUtils (62), Grep
(113), and LineEditor (238), plus 114 CoreUtils shared-Text cases including
one direct Shared Text API integration case. It runs the original binaries
before and after replacing the CommandFramework DLL with a temporary full
bridge backed by the local package. CI runs it on Windows, macOS, and Linux:

```powershell
./tools/ConsumerBridgeProbe/run-cross-platform.ps1 -PackageFeed artifacts
```

That probe also packs an unpublished scratch CommandFramework bridge and
restores a fresh client with only the bridge package reference. It verifies
that NuGet supplies Expressions transitively and that forwarded regex and
Text enums work with the retained `TextUnitReader`. It then loads an old
client compiled solely against published CommandFramework 2.2.1 from the
package-backed output and checks all 26 forwarded types and representative
matches without copying the published CommandFramework DLL.

On Linux with .NET 10, the source-pinned consumer probe also uses that
unpublished package. It fetches six pinned public source commits, builds a
temporary forwarding bridge, and runs the original CoreUtils, ProcPs,
DiffUtils, Grep, and LineEditor command tests against both the published
CommandFramework dependencies and scratch bridge:

```sh
sh tools/ConsumerBridgeProbe/run.sh artifacts
```

The Grep suite needs Unix-domain socket creation for a device-policy test.
On a local environment where that is prohibited, set
`GREP_TEST_FILTER='FullyQualifiedName!=Icod.Grep.Tests.CommandTests.RecursiveDeviceDefaultsMatchGnuPolicy'`
for the probe. CI leaves the filter unset and runs the complete suite.

The bridge DLL and package exist only in disposable probe outputs; neither is shipped.

## COMPATIBILITY AND LIMITS

The [extraction readiness record](https://github.com/uniblab/Icod.Expressions/blob/main/doc/EXTRACTION-READINESS.md) and
[accepted A05 baseline](https://github.com/uniblab/Icod.Expressions/blob/main/doc/Icod.Expressions-A05-Final-Candidate.md) link the
copy-time source, API, tests, fixtures, reference revisions, and known gaps.
Bounded E02 parity over the final A05 corpus passed. The bounded A05 extraction
baseline was accepted on 2026-10-23 with its classified limits; this does not
establish strict standards conformance or an ownership change.
The inherited providers are not separate strict POSIX BRE/ERE contracts or
complete implementations of all Gnulib syntax bits. In particular,
multi-scalar collating elements are unsupported; ERE middle anchors diverge
from POSIX Issue 8 §9.4.9, and pattern-newline alternation is not a selectable
GNU syntax control. The probed empty-anchor captures agree with the included
pinned Gnulib engine. Those inherited outcomes are preserved during this
mechanical move. The `tac` consumer's provider/options mismatch is tracked
separately in [Icod.CoreUtils #190](https://github.com/uniblab/Icod.CoreUtils/issues/190).

Publish this package, then migrate and validate every known consumer before
removing or replacing any CommandFramework production regex code. Consumer
migration and the later ownership change require separate reviews under the
[compatibility bridge plan](https://github.com/uniblab/Icod.Expressions/blob/main/doc/E03-Compatibility-Bridge.md).
No consumer should silently fall back to `System.Text.RegularExpressions` for the
GNU/POSIX calls owned by this engine.

## LICENSE

LGPL-3.0-or-later, as recorded in the source project's package metadata.
The repository includes the
[license text](https://github.com/uniblab/Icod.Expressions/blob/main/LICENSE);
source and test provenance is recorded in CommandFramework's A00/A05 audit.
