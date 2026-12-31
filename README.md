# Icod.Expressions

## NAME

`Icod.Expressions` — managed POSIX and GNU regular expressions for .NET strings and
authoritative byte input.

## STATUS

This repository develops the GNU/POSIX regex engine extracted from
[`Icod.CommandFramework`](https://github.com/uniblab/Icod.CommandFramework).
Version `0.1.0-alpha.4` adds `Bre.Provider` and `Ere.Provider` and an opt-in
`Locale.CUtf8` for strict POSIX matching. Invariant C remains the default.
This version also corrects GNU backreference validation across alternatives
and reports the first malformed UTF-8 byte and its source offset when decoding
throws. See the [alpha.4 release notes](https://github.com/uniblab/Icod.Expressions/blob/main/doc/ALPHA-4-RELEASE.md)
and [publication procedure](doc/ALPHA-4-PUBLISH.md).

For the current development branch, start with the [package guide](doc/nuget/README.md)
and the [1.0 API and conformance review](doc/BRE-ERE-1.0-AUDIT.md).
The [POSIX/GNU conformance matrix](doc/POSIX-GNU-CONFORMANCE-MATRIX.md)
records the supported grammars, six locale profiles, accepted deviations
and limits of the qualification. Release validation remains a separate gate.

Current development after `0.1.0-alpha.4` adds opt-in matching for
`en_US.UTF-8`, `tr_TR.UTF-8`, `de_DE.UTF-8` and `cs_CZ.UTF-8`. Strict BRE,
strict ERE and the first-class GNU provider use [immutable profiles](doc/LOCALE-PROFILES.md)
with [pinned character and collation data](doc/LOCALE-DATA-INVENTORY.md).
The GNU factory also accepts [C.UTF-8](doc/GNU-C-UTF8.md) across all 13
syntax profiles. The [locale plan](doc/LOCALE-SUPPORT-PLAN.md) defines the scope.

See [collation](doc/LOCALE-COLLATION.md), [variable-width matching](doc/LOCALE-MATCHING.md)
and [strict selection and resource qualification](doc/LOCALE-QUALIFICATION.md).
All 13 canonical GNU syntax profiles have tests for [brackets](doc/GNU-LOCALE-BRACKETS.md),
[capture selection and backreferences](doc/GNU-LOCALE-SELECTION.md),
[execution flags and boundaries](doc/GNU-LOCALE-EXECUTION.md) and
[quoted letters under case folding](doc/GNU-LOCALE-QUOTED.md). The tests
distinguish pinned glibc results, included Gnulib observations and managed
expectations. The [input checks](doc/LOCALE-INPUT.md),
[work limits, cancellation and concurrent reuse tests](doc/LOCALE-OPERATIONS.md)
and [restored package checks](doc/LOCALE-PACKAGE.md) exercise the public API.

Qualification covers C-locale ranges and captures, UTF-8 captures and BRE
backreferences, and mixed shortest and greedy ERE repetitions. The recorded
repetition measurements include elapsed time, sampled peak live managed memory
and cancellation latency on .NET 8, 9 and 10. The matcher now streams
POSIX capture histories through sequences. With a single shortest operator,
it keeps the best eligible match for each occurrence count. See the
[repetition benchmarks and limits](doc/REPETITION-STORAGE.md).

The copied public types retain their original
`Icod.CommandFramework.RegularExpressions` and `Icod.CommandFramework.Text`
namespaces while extraction parity and the later compatibility bridge are
reviewed. Do not reference both assemblies' duplicate type names in one
consumer without an explicit migration plan.

The existing CommandFramework implementation remains in place. Extraction
does not remove it, redirect consumers, or fix its known behavior differences.

The internal PCRE engine, test suite and Unicode tools moved to
[Icod.Expressions.Pcre](https://github.com/uniblab/Icod.Expressions.Pcre).
The older alpha.2 package included the internal PCRE engine.

## SYNOPSIS

### Strict POSIX

Use namespace aliases to select BRE and ERE side by side. A bare plus sign
is literal in BRE and repeats the preceding atom in ERE.

```csharp
using Bre = Icod.Expressions.Bre;
using Ere = Icod.Expressions.Ere;

var basic = Bre.Provider.Default.Compile( "a+" );
var extended = Ere.Provider.Default.Compile( "a+" );
var literal = basic.Expression!.Match( "aaa+" );     // "a+" at index 2
var repeated = extended.Expression!.Match( "aaa+" ); // "aaa" at index 0
```

The short names are available from `0.1.0-alpha.4`. The original
`Bre.PosixBreRegularExpressionProvider` and `Ere.PosixEreRegularExpressionProvider`
remain available. See the [strict provider guide](doc/POSIX-PROVIDERS.md).

### GNU Extended

Use a canonical profile for GNU syntax. The named GNU `PosixExtended`
configuration supports backreferences. For strict ERE use `Ere.Provider`.

```csharp
using Icod.Expressions.Gnu;

var provider = GnuRegularExpressionProvider.Default;
var compiled = provider.Compile( @"(ab)\1", GnuRegexProfiles.PosixExtended );
var result = compiled.Expression!.Match( "zabab" ).Match!;  // "abab" at index 1
```

### Original GNU compatibility providers

The original providers take `RegularExpressionOptions` and use the current
.NET culture by default. Pass the C character provider explicitly for invariant
matching with their historical syntax.

```csharp
using System;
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

The [shared engine](doc/SHARED-ENGINE.md) parses POSIX and GNU expressions and
uses the same matcher for ordinary and prepared subjects. Each provider selects
its own grammar and character policy.

| Provider | Grammar and options | Character policy by default |
|---|---|---|
| `Bre.Provider` | Strict POSIX basic with `PosixRegularExpressionOptions` | Invariant C |
| `Ere.Provider` | Strict POSIX extended with `PosixRegularExpressionOptions`, including `Minimal` | Invariant C |
| `Icod.Expressions.Gnu.GnuRegularExpressionProvider` | [GNU profiles](doc/GNU-REGEX-CONTRACT.md) with `GnuRegexOptions` | Invariant C |
| `GnuBasicRegularExpressionProvider`, `GnuExtendedRegularExpressionProvider`, `GnuEmacsRegularExpressionProvider` | GNU Basic, Extended or Emacs with `RegularExpressionOptions` | Current .NET culture |

Strict BRE and ERE default to [invariant C](doc/POSIX-CASE-FOLDING.md#supported-locale-boundary)
with ASCII classes and case pairs. Select [C.UTF-8](doc/POSIX-C-UTF8.md)
at compile time for wider character classes and single-scalar case mappings.
Both use code-point order and preserve the original matched text and bytes.

```csharp
using Icod.Expressions.Posix;
using Ere = Icod.Expressions.Ere;

var options = new PosixRegularExpressionOptions { Locale = Locale.CUtf8 };
var word = Ere.Provider.Default.Compile( "[[:alpha:]]+", options ).Expression!;
var match = word.Match( "123café!" ).Match!;  // "café" at index 3
```

The `Locale` option is available from `0.1.0-alpha.4`. For the four additional
locales in current development, set `LocaleProfile` for strict matching or
pass the same profile to the GNU factory. The tables ship in the assembly.

```csharp
using Icod.Expressions.Posix;
using Ere = Icod.Expressions.Ere;

var czech = Icod.Expressions.Locales.Profiles.CsCzUtf8;
var options = new PosixRegularExpressionOptions { LocaleProfile = czech };
var pair = Ere.Provider.Default.Compile( "([[.ch.]])", options ).Expression!;
var match = pair.Match( "ach" ).Match!;  // One element captures "ch" at index 1.
var gnu = Icod.Expressions.Gnu.GnuRegularExpressionProvider.ForLocale( czech );
```

`Profiles.Get` selects the current policy by name. Persist `Profile.Id` and
use `Profiles.GetById` to pin a policy. Earlier `scalar-v1` IDs still support
character queries only. The original `c-utf8-v1` ID keeps its strict-only
behavior. The current `c-utf8-v2` profile also supports GNU matching.

```csharp
using Icod.Expressions.Gnu;
using Icod.Expressions.Locales;

var provider = GnuRegularExpressionProvider.ForLocale( Profiles.CUtf8 );
var options = GnuRegexProfiles.PosixBasic with { IgnoreCase = true };
var pair = provider.Compile( @"^\(i\)\1$", options ).Expression!;
var match = pair.Match( "ıi"u8.ToArray() ).Match!;  // 3 bytes, first capture 2 bytes
```

GNU C.UTF-8 uses directed uppercase mappings. For example, `k` and `K` compare
differently with case ignored. Multibyte literals such as `[é]` work.
In this profile, range endpoints must fit in one ASCII byte after case
projection. Collating names also exclude NUL. The [four language profiles](doc/GNU-LOCALE-BRACKETS.md)
use their own collation tables.

`ICompiledRegularExpression.Match(string)` returns UTF-16 positions. Its
`ReadOnlyMemory<byte>` overload defaults to UTF-8 with
`InvalidEncodingPolicy.PreserveBytes` and returns authoritative source-byte
positions. For one unit per byte, set `RegularExpressionInputOptions.DecodingMode`
to `TextDecodingMode.Bytes`. Prepared byte input supports
repeated searches without changing the source-byte coordinate contract.

The GNU providers accept a character-class and collation policy. Use
`PosixCLocaleRegularExpressionCharacterClassProvider.Instance` for the invariant
C locale. On the three grammar-specific GNU providers,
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

Install the .NET 8, 9, and 10 SDKs. On Windows 10 x64, use the x64 SDKs and run
`build.cmd` to build and test all three frameworks locally.
The local build scripts follow the shared `uniblab/.github` Debug sequence:
`clean → restore → build → test → pack → validate`. The package check
requires exactly one `Icod.Expressions` package with its README, the
net8.0, net9.0 and net10.0 library DLLs, all three locale manifests and
both data notices. Run the build from the repository root.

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

The [C-locale qualification](doc/POSIX-C-LOCALE.md) includes compact ASCII
checks in CI. The release workflow runs the full range and capture enumeration
before packaging. To repeat it locally, run the following command with each
of `net8.0`, `net9.0` and `net10.0`.

```sh
dotnet run --project tools/PosixCLocale -c Release -f net10.0
```

On Linux/glibc, run the additional C-locale ASCII differential with

```sh
dotnet run --project tools/PosixRegexDifferential/PosixRegexDifferential.csproj -c Staging
```

Pull requests use Staging. Pushes to `main`, release validation and version tags
use Release. All three workflows build with C# 13 and test .NET 8, 9 and 10
on x64 and ARM64 versions of Ubuntu, Windows and macOS. Each of the six jobs
also verifies extraction parity and runs a fresh consumer of the locally
built NuGet package on every runtime. See the [CI matrix](doc/CI-VALIDATION.md).

The [compatibility workflow](https://github.com/uniblab/Icod.Expressions/actions/workflows/compatibility.yml)
runs the frozen comparison and old-client probes after main pushes and on
manual dispatch. Only a reviewed version tag can publish a package.

Each framework must pass all [17,724 tests](tests/README.md) across 59 subsets.
The original 15,969 outcomes include the 214 focused
cases, 32 prefix regressions, 80 [anchor outcomes](doc/POSIX-CONFORMANCE.md) and
49 POSIX provider cases, plus 114 [capture outcomes](doc/POSIX-CAPTURES.md),
168 [Issue 8 shortest outcomes](doc/POSIX-SHORTEST.md), 16 additional
[mixed repetition checks](doc/POSIX-SHORTEST.md#mixed-repetitions) and 327
[bracket/quoting outcomes](doc/POSIX-BRACKETS.md), plus 273
[grammar outcomes](doc/POSIX-GRAMMAR.md), 36 generated
[C-locale checks](doc/POSIX-C-LOCALE.md), 156
[C.UTF-8 outcomes](doc/POSIX-C-UTF8.md) and 34
[work-limit outcomes](doc/POSIX-WORK-LIMITS.md), plus 285
[execution-flag outcomes](doc/POSIX-EXECUTION.md) and 77
[input-decoding outcomes](doc/INPUT-DECODING.md), 10 direct [text and ASCII checks](doc/SHARED-ENGINE.md), plus 92
[capture-history outcomes](doc/CAPTURE-HISTORY.md) and 279
[case-folding outcomes](doc/POSIX-CASE-FOLDING.md), plus 184
[GNU pattern-newline outcomes](doc/GNU-NEWLINE-ALTERNATION.md) and 236
[GNU bracket-quoting outcomes](doc/GNU-BRACKET-QUOTING.md), plus 216
[GNU anchor outcomes](doc/GNU-CONTEXT-INDEPENDENT-ANCHORS.md), plus 260
[GNU limited-operator outcomes](doc/GNU-LIMITED-OPERATORS.md), plus 271
[GNU backreference-control outcomes](doc/GNU-BACKREFERENCE-CONTROL.md), plus 260
[GNU operator-control outcomes](doc/GNU-OPERATOR-CONTROL.md), plus 262
[GNU capture-result outcomes](doc/GNU-CAPTURE-RESULTS.md), plus 326
[strict POSIX capture-result outcomes](doc/POSIX-CAPTURE-RESULTS.md), plus 264
[GNU dot/newline outcomes](doc/GNU-DOT-NEWLINE.md), plus 339
[GNU negated-bracket newline outcomes](doc/GNU-NEGATED-BRACKET-NEWLINE.md), plus 269
[GNU named-class recognition outcomes](doc/GNU-CHARACTER-CLASS-RECOGNITION.md), plus 269
[GNU interval recognition outcomes](doc/GNU-INTERVAL-RECOGNITION.md), plus 341
[GNU plus/question-mark spelling outcomes](doc/GNU-PLUS-QUESTION-MARK.md), plus 380
[GNU interval-brace spelling outcomes](doc/GNU-INTERVAL-BRACES.md), plus 380
[GNU group-parenthesis spelling outcomes](doc/GNU-GROUP-PARENTHESES.md), plus 380
[GNU alternation-bar spelling outcomes](doc/GNU-ALTERNATION-BARS.md), plus 380
[GNU unmatched-parenthesis outcomes](doc/GNU-UNMATCHED-PARENTHESES.md), plus 392
[GNU invalid-interval outcomes](doc/GNU-INVALID-INTERVALS.md), plus 1,605
[GNU repetition-context outcomes](doc/GNU-REPETITION-CONTEXTS.md), plus 1,125
[canonical GNU profile outcomes](doc/GNU-PREDEFINED-PROFILES.md), plus 447
[malformed-pattern/diagnostic outcomes](doc/POSIX-DIAGNOSTICS.md) and 34 independent
[POSIX/GNU complete-span outcomes](doc/GNU-CAPTURE-RESULTS.md#complete-span-normalization), plus 272
[cross-profile GNU capture outcomes](doc/GNU-PROFILE-CAPTURES.md), plus 879
[byte-domain and UTF-8 capture outcomes](doc/BYTE-DOMAIN-QUALIFICATION.md), plus 1,453
[GNU word and boundary outcomes](doc/GNU-WORD-BOUNDARIES.md), plus 469
[anchor-search outcomes](doc/ANCHOR-SEARCH-QUALIFICATION.md), plus 1,877
[bracket-domain outcomes](doc/BRACKET-DOMAIN-QUALIFICATION.md), plus 157
[collating-name outcomes](doc/COLLATING-NAME-QUALIFICATION.md).

Ordinary prefix retries reuse one decoded subject per search. For an unanchored
search such as `.*ERROR`, the matcher can rule out every start in one scan when
the required literal `ERROR` is absent. The 77 additional
[required literal checks](doc/REQUIRED-LITERAL-SEARCH.md) cover both misses
and successful matches.

String and byte match options
expose `NotBeginningOfLine` and `NotEndOfLine`. Strict ERE supports the
question-mark repetition modifiers and `PosixRegularExpressionOptions.Minimal`.
The [BRE](doc/POSIX-BRE-CONTRACT.md) and
[ERE](doc/POSIX-ERE-CONTRACT.md) providers implement the declared strict syntax
surfaces. The [consolidated matrix](doc/POSIX-GNU-CONFORMANCE-MATRIX.md)
records their current status and qualification limits. The original source manifest, tests and
44-case fixture remain pinned. Reviewed prefix, parser, diagnostic-enum, matcher
and match-option changes are recorded separately in the source correction ledger. Run `sh tools/verify-a05-candidate.sh` to check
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

The same script checks the [migrated DiffUtils commands](doc/E03-Compatibility-Bridge.md#migrated-diffutils-package-check)
separately. It runs 23 `diff` and 41 `sdiff` tests with their published
Expressions dependency and again with the local package. Nine additional
command checks exercise ignored lines and invalid backreferences through
the candidate. These checks leave the 725 historical cases intact.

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

## CANONICAL GNU PROFILES

Use the first-class GNU API for exact pinned profile compositions and independent caller overrides:

```csharp
using Icod.Expressions.Gnu;

var options = GnuRegexProfiles.Grep with { IgnoreCase = true };
var compiled = GnuRegularExpressionProvider.Default.Compile("alpha\nbeta", options);
var result = compiled.Expression!.Match("BETA");
```

The default character policy is the invariant C locale. Null options select
`PosixBasic`. Gnulib profiles named PosixBasic/PosixExtended are independent
of the strict BRE/ERE APIs. Names denote language configurations; consumers
own record splitting, iteration, replacement and command behavior.
See the [GNU contract](doc/GNU-REGEX-CONTRACT.md),
[syntax-bit matrix](doc/GNU-SYNTAX-BIT-MATRIX.md) and
[profile inventory](doc/GNU-PREDEFINED-PROFILES.md).

## COMPATIBILITY AND LIMITS

The [conformance matrix](doc/POSIX-GNU-CONFORMANCE-MATRIX.md) is the current
summary of supported targets, accepted compatibility boundaries and future
scope. The extraction records below retain their historical acceptance bounds.

The [extraction readiness record](https://github.com/uniblab/Icod.Expressions/blob/main/doc/EXTRACTION-READINESS.md) and
[accepted A05 baseline](https://github.com/uniblab/Icod.Expressions/blob/main/doc/Icod.Expressions-A05-Final-Candidate.md) link the
copy-time source, API, tests, fixtures, reference revisions, and known gaps.
Bounded E02 parity over the final A05 corpus passed. The bounded A05 extraction
baseline was accepted on 2026-10-23 with its classified limits; this does not
establish strict standards conformance or an ownership change.
The inherited GNU defaults preserve extraction compatibility, including
Extended middle-anchor behavior. Separately selected [strict BRE/ERE providers](doc/POSIX-PROVIDERS.md)
implement the qualified POSIX contracts. Independent GNU syntax
controls include pattern-newline alternation and the [repetition-context policies](doc/GNU-REPETITION-CONTEXTS.md).
The [canonical Gnulib profiles](doc/GNU-PREDEFINED-PROFILES.md) supply all thirteen
pinned names through the first-class `Icod.Expressions.Gnu` API, with exact
composition checks and bounded native qualification for the documented
profiles. The four language profiles support their catalogued multi-scalar
elements in brackets.
The probed empty-anchor
captures agree with the included pinned Gnulib engine. The `tac` consumer's provider/options mismatch is tracked
separately in [Icod.CoreUtils #190](https://github.com/uniblab/Icod.CoreUtils/issues/190).

[`diff` and `sdiff`](https://github.com/uniblab/Icod.DiffUtils/pull/9)
use the published Expressions alpha.1 package. Migrate and validate all
remaining consumers before replacing any CommandFramework production regex code. Consumer
migration and the later ownership change require separate reviews under the
[compatibility bridge plan](https://github.com/uniblab/Icod.Expressions/blob/main/doc/E03-Compatibility-Bridge.md).
No consumer should silently fall back to `System.Text.RegularExpressions` for the
GNU/POSIX calls owned by this engine.

## LICENSE

LGPL-3.0-or-later, as recorded in the source project's package metadata.
The repository includes the
[license text](https://github.com/uniblab/Icod.Expressions/blob/main/LICENSE);
source and test provenance is recorded in CommandFramework's A00/A05 audit.
