# Icod.Expressions

A dependency-free, managed regular expression engine for POSIX basic (BRE),
POSIX extended (ERE) and GNU syntax on .NET 8, 9 and 10. Search a string
and get UTF-16 positions, or search a byte buffer and get the exact bytes
and offsets that matched.

[User guides](doc/README.md) · [Examples](samples/README.md) · [Conformance](doc/POSIX-GNU-CONFORMANCE-MATRIX.md) · [Adding locales](doc/HOWTO-LOCALES.md) · [Build and test](doc/BUILD-AND-TEST.md)

## Status and installation

These examples target [Icod.Expressions 1.0.0](doc/1.0.0-RELEASE.md).
From a project directory with access to a feed containing this version, run

```sh
dotnet add package Icod.Expressions --version 1.0.0
```

The package includes XML documentation for IntelliSense on all three
frameworks. For example, hover over `StartIndex` or `StartByteOffset`
to check which input coordinates a search expects.

To try this checkout before publication, [build and restore the package locally](doc/BUILD-AND-TEST.md#test-the-package).

Upgrading from [0.1.0-alpha.4](https://github.com/uniblab/Icod.Expressions/releases/tag/v0.1.0-alpha.4)?
The [upgrade guide](doc/COMPATIBILITY.md) explains the assembly version
change and how to keep a saved locale policy.

## Quick start

A log contains `é ERROR 42`. The leading letter occupies one UTF-16 code unit
and two UTF-8 bytes. Compile once, then compare the two coordinate systems.

```csharp
using System;
using Ere = Icod.Expressions.Ere;

var compiled = Ere.Provider.Default.Compile( "ERROR ([[:digit:]]+)" );
if ( !compiled.IsSuccess ) {
    throw new InvalidOperationException( compiled.Diagnostic?.Message );
}

var expression = compiled.Expression!;
var text = expression.Match( "é ERROR 42" );
var bytes = expression.Match( "é ERROR 42"u8.ToArray() );
if ( !text.IsSuccess || !bytes.IsSuccess ) {
    throw new InvalidOperationException( text.Diagnostic?.Message ?? bytes.Diagnostic?.Message );
}
if ( text.Match is { } message && bytes.Match is { } buffer ) {
    Console.WriteLine( message.Index );                 // 2
    Console.WriteLine( buffer.ByteIndex );              // 3
    Console.WriteLine( message.Captures[0].Value );     // 42
    Console.WriteLine( buffer.Captures[0].ByteIndex );  // 9
}
```

A search can succeed without finding a match. Check `IsSuccess` for a
diagnostic, then `IsMatch` or `Match` for the search outcome. The whole
match lives in `Match`. The first pair of capturing parentheses supplies
`Captures[0]`. See [results and diagnostics](doc/MATCHING.md).

## Choose a grammar

| If the pattern needs | Start with | Example |
| --- | --- | --- |
| POSIX basic groups and backreferences | `Icod.Expressions.Bre.Provider.Default` | `^\(ab\)\1$` accepts `abab` |
| POSIX extended groups, alternatives or shortest repetitions | `Icod.Expressions.Ere.Provider.Default` | `(a\|aa)` on `aa` takes both letters |
| A particular GNU language configuration | `Icod.Expressions.Gnu.GnuRegularExpressionProvider.Default` and a `GnuRegexProfiles` entry | `GnuRegexProfiles.PosixExtended` recognizes `(ab)\1` |
| An existing compatibility provider | Keep the original Basic, Extended or Emacs provider and `RegularExpressionOptions` | See [compatibility and defaults](doc/COMPATIBILITY.md) |

### Strict POSIX

The same pattern text can have different meanings. Alias the two namespaces
when using both in one file. In C# verbatim strings such as `@"\(ab\)\1"`,
each backslash reaches the regex parser unchanged.

```csharp
using System;
using Bre = Icod.Expressions.Bre;
using Ere = Icod.Expressions.Ere;

var basic = Bre.Provider.Default.Compile( "a+" ).Expression!;
var extended = Ere.Provider.Default.Compile( "a+" ).Expression!;
Console.WriteLine( basic.Match( "aaa+" ).Match?.Value );     // a+
Console.WriteLine( extended.Match( "aaa+" ).Match?.Value );  // aaa

var twice = Bre.Provider.Default.Compile( @"^\(ab\)\1$" ).Expression!;
Console.WriteLine( twice.Match( "abab" ).IsMatch );          // True
```

Both providers default to the invariant C locale. Strict ERE rejects
numeric backreferences. It supports Issue 8 shortest modifiers such as
`+?` and the `Minimal` compile option. See the [grammar comparison](doc/DIALECTS.md)
and [strict provider reference](doc/POSIX-PROVIDERS.md).

### GNU syntax

Choose a named profile explicitly when reproducing another application's
syntax. Use `with` for per-expression overrides.

```csharp
using System;
using Icod.Expressions.Gnu;

var options = GnuRegexProfiles.PosixExtended with { IgnoreCase = true };
var expression = GnuRegularExpressionProvider.Default.Compile( @"(ab)\1", options ).Expression!;
var match = expression.Match( "zAbab" ).Match!;
Console.WriteLine( match.Value );              // Abab
Console.WriteLine( match.Captures[0].Value );  // Ab
```

The [13 GNU configurations](doc/GNU-PREDEFINED-PROFILES.md) include
`Grep`, `Egrep`, `Sed`, `Emacs` and the Awk variants. The names select
syntax. Applications handle record splitting, iteration, replacement
and utility-specific diagnostics.

## Select a locale

Locale governs classes, case and collation. Choose the byte decoding mode
separately when supplying input.

All six profiles work with strict BRE, strict ERE and the canonical GNU
provider. The default is C.

| Profile | Example behavior |
| --- | --- |
| C, alias POSIX | ASCII classes and case pairs |
| C.UTF-8 | `[[:alpha:]]` recognizes `é` |
| en_US.UTF-8 and de_DE.UTF-8 | Pinned language collation and equivalence classes |
| tr_TR.UTF-8 | Separate dotted and dotless I families |
| cs_CZ.UTF-8 | One collating element can consume `ch` |

For strict matching, select C.UTF-8 at compile time.

```csharp
using System;
using Icod.Expressions.Posix;
using Ere = Icod.Expressions.Ere;

var options = new PosixRegularExpressionOptions { Locale = Locale.CUtf8 };
var word = Ere.Provider.Default.Compile( "[[:alpha:]]+", options ).Expression!;
Console.WriteLine( word.Match( "123café!" ).Match?.Value );  // café
```

Select the same language profile for either grammar family. Here a single
Czech element spans two letters.

```csharp
using System;
using Icod.Expressions.Gnu;
using Icod.Expressions.Locales;
using Icod.Expressions.Posix;
using Ere = Icod.Expressions.Ere;

var czech = Profiles.CsCzUtf8;
var options = new PosixRegularExpressionOptions { LocaleProfile = czech };
var strict = Ere.Provider.Default.Compile( "([[.ch.]])", options ).Expression!;
var gnu = GnuRegularExpressionProvider.ForLocale( czech );
var extended = gnu.Compile( "([[.ch.]])", GnuRegexProfiles.PosixExtended ).Expression!;
Console.WriteLine( strict.Match( "ach" ).Match?.Captures[0].Value );  // ch
Console.WriteLine( extended.Match( "ach"u8.ToArray() ).Match?.ByteLength );  // 2
```

Use `Profiles.Get(name)` for the current policy. Persist `Profile.Id` and
call `Profiles.GetById(id)` to retain an exact policy. The tables ship in
the assembly. [Profile selection](doc/LOCALE-PROFILES.md) explains aliases,
capabilities and earlier IDs. The [locale HOWTO](doc/HOWTO-LOCALES.md)
walks maintainers through a capability upgrade and a new-language trial.

## Architecture and guarantees

- **Compilation.** A provider selects syntax and locale. The [shared parser
  and matcher](doc/SHARED-ENGINE.md) produce a reusable expression. Concurrent
  searches have independent match state.
- **Selection.** The earliest eligible start wins. Greedy whole-match length,
  shortest modifiers and capture priorities depend on the dialect.
  [POSIX and GNU can agree on the whole match and return different captures](samples/README.md#compare-capture-selection).
- **Repeated searches.** [Prepare a string once](samples/README.md#find-successive-matches)
  with `RegularExpressionPreparedStringInput.Prepare` to reuse its decoded
  text and UTF-16 offsets across searches.
- **Byte ownership.** Ordinary byte results refer to the supplied memory.
  Prepared byte input owns a snapshot. UTF-8 defaults to preserving
  malformed bytes. Raw byte mode consumes one byte per unit.
- **Work limits.** Use `MaximumNestingDepth`, `MaximumMatchStates` and
  cancellation for expensive workloads. Async methods can complete inline.
  [Ambiguous repetitions](doc/REPETITION-STORAGE.md) can require exponential work.
- **Scope.** The [conformance matrix](doc/POSIX-GNU-CONFORMANCE-MATRIX.md)
  records the qualified behavior and accepted differences. Arbitrary system
  locales, Unicode normalization and multi-character case expansion are outside
  this contract. PCRE development lives in [Icod.Expressions.Pcre](https://github.com/uniblab/Icod.Expressions.Pcre).

## Samples and documentation

| Task | Start here |
| --- | --- |
| Filter complete lines, validate fields or replace captured bytes | [Search and edit records](doc/HOWTO-RECORDS.md) |
| Interpret a pattern from a utility or a configuration file | [Dialect and flag reference](doc/DIALECTS.md) |
| Read matches, scan from offsets, handle malformed data or diagnose a failure | [Matching guide](doc/MATCHING.md) · [Runnable examples](samples/README.md) |
| Upgrade from alpha.4 or recognize original provider names | [Compatibility](doc/COMPATIBILITY.md) |
| Trace a result to the parser, matcher or native evidence | [Documentation index](doc/README.md) · [Conformance matrix](doc/POSIX-GNU-CONFORMANCE-MATRIX.md) |
| Add or extend a locale | [Maintainer HOWTO](doc/HOWTO-LOCALES.md) |

## Build and test

Use the .NET 10 SDK with the .NET 8, 9 and 10 runtimes and PowerShell 7.
From the repository root run `build.cmd` on Windows or `sh build.sh` on Unix.
[Build and test](doc/BUILD-AND-TEST.md) covers focused tests, package verification,
native comparisons and compatibility probes. [CI](doc/CI-VALIDATION.md)
covers Windows, Linux and macOS on x64 and ARM64.

## License

[LGPL-3.0-or-later](LICENSE). The package includes the
[locale data notices](licenses/Locale-Data.txt) and the
[Unicode License](licenses/Unicode-3.0.txt).
