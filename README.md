# Icod.Expressions

![Icod.Expressions — POSIX and GNU regular expressions for .NET](https://raw.githubusercontent.com/uniblab/Icod.Expressions/aab5a931f9157a7ffa59cdd0346dd7f151e9a704/Icod.Expressions.banner.png)

[![PR Staging build](https://github.com/uniblab/Icod.Expressions/actions/workflows/pull-request.yml/badge.svg?event=pull_request)](https://github.com/uniblab/Icod.Expressions/actions/workflows/pull-request.yml)
[![Main Release validation](https://github.com/uniblab/Icod.Expressions/actions/workflows/main.yaml/badge.svg?branch=main)](https://github.com/uniblab/Icod.Expressions/actions/workflows/main.yaml)

A dependency-free, managed regular expression engine for .NET 8, 9 and 10.
Compile a POSIX basic (BRE), POSIX extended (ERE) or GNU pattern once and
search strings or byte buffers. String matches report UTF-16 positions.
Byte matches and captures preserve the original bytes and their offsets.

The package includes its character and collation tables. It runs without
a native regex library or an installed system locale.

[User guides](https://github.com/uniblab/Icod.Expressions/blob/main/doc/README.md) · [Examples](https://github.com/uniblab/Icod.Expressions/blob/v1.0.0/samples/README.md) · [Conformance](https://github.com/uniblab/Icod.Expressions/blob/v1.0.0/doc/POSIX-GNU-CONFORMANCE-MATRIX.md) · [Adding locales](https://github.com/uniblab/Icod.Expressions/blob/main/doc/HOWTO-LOCALES.md) · [Build and test](https://github.com/uniblab/Icod.Expressions/blob/main/doc/BUILD-AND-TEST.md)

## Status and installation

Install [Icod.Expressions 1.0.0](https://www.nuget.org/packages/Icod.Expressions/1.0.0)
from your project directory.

```sh
dotnet add package Icod.Expressions --version 1.0.0
```

The package includes XML documentation for IntelliSense on all three
frameworks. For example, hover over `StartIndex` or `StartByteOffset`
to check which input coordinates a search expects.

See the [1.0.0 release notes](https://github.com/uniblab/Icod.Expressions/blob/v1.0.0/doc/1.0.0-RELEASE.md) or
[build and restore a local package](https://github.com/uniblab/Icod.Expressions/blob/main/doc/BUILD-AND-TEST.md#test-the-package).

Upgrading from [0.1.0-alpha.4](https://github.com/uniblab/Icod.Expressions/releases/tag/v0.1.0-alpha.4)?
The [upgrade guide](https://github.com/uniblab/Icod.Expressions/blob/v1.0.0/doc/COMPATIBILITY.md) explains the assembly version
change and how to keep a saved locale policy.

## Support the Project

If `Icod.Expressions` saves you or your team time, please consider supporting
its continued development and maintenance.

[![GitHub Sponsors](https://img.shields.io/badge/GitHub-Sponsor-BF3989?logo=githubsponsors)](https://github.com/sponsors/uniblab)
[![Ko-fi](https://img.shields.io/badge/Ko--fi-Support-087EA4?logo=kofi)](https://ko-fi.com/TimothyBruce)
[![PayPal](https://img.shields.io/badge/PayPal-Support-0070BA?logo=paypal)](https://paypal.me/uniblab)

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
    Console.WriteLine( message.Index );                 // 2 UTF-16 code units
    Console.WriteLine( buffer.ByteIndex );              // 3 source bytes
    Console.WriteLine( message.Captures[0].Value );     // 42
    Console.WriteLine( buffer.Captures[0].ByteIndex );  // 9
}
```

If `IsSuccess` is false, inspect `Diagnostic.Code`. A successful search can
still find no match. Check `IsMatch` or `Match` for the outcome. In this
example, `Match.Value` is `ERROR 42` and `Match.Captures[0].Value` is `42`.
See [results and diagnostics](https://github.com/uniblab/Icod.Expressions/blob/v1.0.0/doc/MATCHING.md).

## Choose a grammar

| If the pattern needs | Start with | Example |
| --- | --- | --- |
| POSIX basic groups and backreferences | `Icod.Expressions.Bre.Provider.Default` | `^\(ab\)\1$` accepts `abab` |
| POSIX extended groups, alternatives or shortest repetitions | `Icod.Expressions.Ere.Provider.Default` | `(a\|aa)` on `aa` takes both letters |
| A particular GNU language configuration | `Icod.Expressions.Gnu.GnuRegularExpressionProvider.Default` and a `GnuRegexProfiles` entry | `GnuRegexProfiles.PosixExtended` recognizes `(ab)\1` |
| An existing compatibility provider | Keep the original Basic, Extended or Emacs provider and `RegularExpressionOptions` | See [compatibility and defaults](https://github.com/uniblab/Icod.Expressions/blob/v1.0.0/doc/COMPATIBILITY.md) |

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
numeric backreferences. It supports the `Minimal` compile option and
Issue 8 shortest modifiers. For example, `a+?` matches just the first `a`
in `aaa+`. See the [grammar comparison](https://github.com/uniblab/Icod.Expressions/blob/v1.0.0/doc/DIALECTS.md)
and [strict provider reference](https://github.com/uniblab/Icod.Expressions/blob/v1.0.0/doc/POSIX-PROVIDERS.md).

### GNU syntax

Choose a named profile explicitly when reproducing another application's
syntax. GNU `PosixExtended` accepts numeric backreferences such as `\1`.
Use `with` for per-expression overrides.

```csharp
using System;
using Icod.Expressions.Gnu;

var options = GnuRegexProfiles.PosixExtended with { IgnoreCase = true };
var expression = GnuRegularExpressionProvider.Default.Compile( @"(ab)\1", options ).Expression!;
var match = expression.Match( "zAbab" ).Match!;
Console.WriteLine( match.Value );              // Abab
Console.WriteLine( match.Captures[0].Value );  // Ab
```

The [13 GNU configurations](https://github.com/uniblab/Icod.Expressions/blob/v1.0.0/doc/GNU-PREDEFINED-PROFILES.md) include
`Grep`, `Egrep`, `Sed`, `Emacs` and the Awk variants. The names select
syntax. Applications handle record splitting, iteration, replacement
and utility-specific diagnostics.

## Select a locale

Locale governs classes, case and collation. Choose the byte decoding mode
separately when supplying input.

All six profiles work with strict BRE, strict ERE and the canonical GNU
provider. The default is C.

| Locale | Member of `Icod.Expressions.Locales.Profiles` | Example behavior |
| --- | --- | --- |
| C, alias POSIX | `C` | ASCII classes and case pairs |
| C.UTF-8 | `CUtf8` | `[[:alpha:]]` recognizes `é` |
| en_US.UTF-8 and de_DE.UTF-8 | `EnUsUtf8` and `DeDeUtf8` | Pinned language collation and equivalence classes |
| tr_TR.UTF-8 | `TrTrUtf8` | Separate dotted and dotless I families |
| cs_CZ.UTF-8 | `CsCzUtf8` | One collating element can consume `ch` |

For strict matching, select C.UTF-8 at compile time.

```csharp
using System;
using Icod.Expressions.Posix;
using Ere = Icod.Expressions.Ere;

var options = new PosixRegularExpressionOptions { Locale = Locale.CUtf8 };
var word = Ere.Provider.Default.Compile( "[[:alpha:]]+", options ).Expression!;
Console.WriteLine( word.Match( "123café!" ).Match?.Value );  // café
```

In GNU basic syntax, the first group captures a word and `\1` requires
the same word after a space. Select C.UTF-8 so `[[:alpha:]]` includes `é`.

```csharp
using System;
using Icod.Expressions.Gnu;
using Icod.Expressions.Locales;

var provider = GnuRegularExpressionProvider.ForLocale( Profiles.CUtf8 );
var pair = provider.Compile( @"^\([[:alpha:]]\{1,\}\) \1$", GnuRegexProfiles.PosixBasic );
if ( !pair.IsSuccess ) {
    throw new InvalidOperationException( pair.Diagnostic?.Message );
}
var result = pair.Expression!.Match( "café café" );
if ( !result.IsSuccess ) {
    throw new InvalidOperationException( result.Diagnostic?.Message );
}
Console.WriteLine( result.Match?.Captures[0].Value );  // café
```

Both grammar families can use the same language profile. Here a single
Czech collating element spans two letters.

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
call `Profiles.GetById(id)` to retain an exact policy.
[Profile selection](https://github.com/uniblab/Icod.Expressions/blob/v1.0.0/doc/LOCALE-PROFILES.md) explains aliases,
capabilities and earlier IDs. The [locale HOWTO](https://github.com/uniblab/Icod.Expressions/blob/main/doc/HOWTO-LOCALES.md)
walks maintainers through a capability upgrade and a new-language trial.

## Search strings and byte buffers

Import `Icod.CommandFramework.RegularExpressions` for search options, results
and prepared-input extension methods. Import `Icod.CommandFramework.Text`
for the decoding enums. Both namespaces ship in `Icod.Expressions`.

- **Starting positions.** Set `StartIndex` for a string or `StartByteOffset`
  for bytes. Choose a decoded boundary. `RequireMatchAtStart` restricts
  where the match can begin while preserving the original anchors. After
  an empty match, advance to the next boundary or stop at the end.
- **Decoding.** `RegularExpressionInputOptions` defaults to UTF-8 with
  `InvalidEncodingPolicy.PreserveBytes`. Under `Throw`, a malformed byte
  raises `DecoderFallbackException` even after a potential match. Choose
  `TextDecodingMode.Bytes` to treat each byte as a separate unit. See the
  [decoding examples](https://github.com/uniblab/Icod.Expressions/blob/v1.0.0/samples/README.md#choose-a-decoding-policy).
- **Repeated searches.** [Prepare a string once](https://github.com/uniblab/Icod.Expressions/blob/v1.0.0/samples/README.md#find-successive-matches)
  with `RegularExpressionPreparedStringInput.Prepare` to reuse its decoded
  text and UTF-16 offsets with `Match` or `MatchAsync`.
- **Byte ownership.** Ordinary byte results refer to the supplied memory.
  Copy any slices you need before reusing the buffer.
  [Preparing a byte buffer](https://github.com/uniblab/Icod.Expressions/blob/v1.0.0/samples/README.md#prepare-a-byte-buffer) with
  `RegularExpressionPreparedByteInput.Prepare` copies and decodes it once.

## Architecture and guarantees

- **Compilation.** A provider selects syntax and locale. The [shared parser
  and matcher](https://github.com/uniblab/Icod.Expressions/blob/v1.0.0/doc/SHARED-ENGINE.md) produce a reusable expression. Concurrent
  searches have independent match state.
- **Selection.** The earliest eligible start wins. Greedy whole-match length,
  shortest modifiers and capture priorities depend on the dialect.
  [POSIX and GNU can agree on the whole match and return different captures](https://github.com/uniblab/Icod.Expressions/blob/v1.0.0/samples/README.md#compare-capture-selection).
- **Work limits.** Use `MaximumNestingDepth`, `MaximumMatchStates` and
  a cancellation token for expensive searches. Async methods can complete
  inline. Cancellation can throw `OperationCanceledException`.
  [Ambiguous repetitions](https://github.com/uniblab/Icod.Expressions/blob/v1.0.0/doc/REPETITION-STORAGE.md) can require exponential work.
- **Scope.** The [conformance matrix](https://github.com/uniblab/Icod.Expressions/blob/v1.0.0/doc/POSIX-GNU-CONFORMANCE-MATRIX.md)
  records the qualified behavior and accepted differences. Arbitrary system
  locales, Unicode normalization and multi-character case expansion are outside
  this contract. PCRE development lives in [Icod.Expressions.Pcre](https://github.com/uniblab/Icod.Expressions.Pcre).

## Samples and documentation

| Task | Start here |
| --- | --- |
| Filter complete lines, validate fields or replace captured bytes | [Search and edit records](https://github.com/uniblab/Icod.Expressions/blob/v1.0.0/doc/HOWTO-RECORDS.md) |
| Interpret a pattern from a utility or a configuration file | [Dialect and flag reference](https://github.com/uniblab/Icod.Expressions/blob/v1.0.0/doc/DIALECTS.md) |
| Read matches, scan from offsets, handle malformed data or diagnose a failure | [Matching guide](https://github.com/uniblab/Icod.Expressions/blob/v1.0.0/doc/MATCHING.md) · [Runnable examples](https://github.com/uniblab/Icod.Expressions/blob/v1.0.0/samples/README.md) |
| Upgrade from alpha.4 or recognize original provider names | [Compatibility](https://github.com/uniblab/Icod.Expressions/blob/v1.0.0/doc/COMPATIBILITY.md) |
| Trace a result to the parser, matcher or native evidence | [Documentation index](https://github.com/uniblab/Icod.Expressions/blob/main/doc/README.md) · [Conformance matrix](https://github.com/uniblab/Icod.Expressions/blob/v1.0.0/doc/POSIX-GNU-CONFORMANCE-MATRIX.md) |
| Add or extend a locale | [Maintainer HOWTO](https://github.com/uniblab/Icod.Expressions/blob/main/doc/HOWTO-LOCALES.md) |

## Build and test

Use the .NET 10 SDK with the .NET 8, 9 and 10 runtimes and PowerShell 7.
From the repository root run `build.cmd` on Windows or `sh build.sh` on Unix.
[Build and test](https://github.com/uniblab/Icod.Expressions/blob/main/doc/BUILD-AND-TEST.md) covers focused tests, package verification,
native comparisons and compatibility probes. [CI](https://github.com/uniblab/Icod.Expressions/blob/main/doc/CI-VALIDATION.md)
covers Windows, Linux and macOS on x64 and ARM64.

## Acknowledgements

[Stephen Cole Kleene](https://en.wikipedia.org/wiki/Stephen_Cole_Kleene)
formalized regular expressions in his work on finite automata in the 1950s.
The `*` in `a*` is the *Kleene star*. It matches zero or more occurrences
of `a`.

[Ken Thompson](https://en.wikipedia.org/wiki/Ken_Thompson) first implemented
regular expression search and substitution in
[his version of the QED text editor](https://www.nokia.com/bell-labs/about/dennis-m-ritchie/qed.html).
He later brought regular expressions to Unix through `ed` and `grep`.

## Authors

Managed .NET implementation by Timothy J. Bruce <uniblab@hotmail.com>.

## Copyright

Copyright (c) 2026 Timothy J. Bruce

## License

`Icod.Expressions` is licensed under the
[GNU Lesser General Public License, version 3 or later](https://github.com/uniblab/Icod.Expressions/blob/v1.0.0/LICENSE)
(`LGPL-3.0-or-later`). The package includes the
[locale data notices](https://github.com/uniblab/Icod.Expressions/blob/v1.0.0/licenses/Locale-Data.txt) and the
[Unicode License](https://github.com/uniblab/Icod.Expressions/blob/v1.0.0/licenses/Unicode-3.0.txt).
