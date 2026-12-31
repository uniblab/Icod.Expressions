# Icod.Expressions

Dependency-free, managed GNU and POSIX regular expressions for .NET 8, 9 and 10.
Compile a basic (BRE) or extended (ERE) expression once and search strings or
byte buffers. Byte matches and captures retain offsets into the original input.
The package includes its character and collation tables and runs without a
native regex library or an installed system locale. XML documentation
ships alongside each target assembly for IntelliSense, including search
options, capture coordinates and locale selection.

## Match a string and a UTF-8 buffer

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

The whole match is separate from the captures. `Captures[0]` represents group 1.
Check `IsSuccess` on a result before using it. A successful search can have
`IsMatch == false`. A controlled failure has a `Diagnostic`.

## Choose a grammar

| Entry point | Use it for |
| --- | --- |
| `Icod.Expressions.Bre.Provider.Default` | Strict POSIX BRE, including `\(…\)` groups and backreferences |
| `Icod.Expressions.Ere.Provider.Default` | Strict POSIX ERE, including alternation, unescaped groups and Issue 8 shortest repetitions |
| `Icod.Expressions.Gnu.GnuRegularExpressionProvider` | GNU syntax selected by a named `GnuRegexProfiles` configuration or explicit `GnuRegexOptions` |

On `aaa+`, the pattern `a+` finds the last `a` and the literal plus under
strict BRE. Under strict ERE it finds the first three letters. ERE `a+?`
finds only the first letter. Select the dialect before compiling.

The GNU configurations named `PosixBasic` and `PosixExtended` follow GNU
rules. For instance, GNU `PosixExtended` permits numeric references while
the strict ERE provider rejects them.

For example, a GNU basic pattern can match a repeated word with a backreference.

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

## Choose a locale and input policy

The strict providers and parameterless GNU provider default to invariant C.
Pass a profile to `PosixRegularExpressionOptions.LocaleProfile` or to
`GnuRegularExpressionProvider.ForLocale`.

| Profile under `Icod.Expressions.Locales.Profiles` | Behavior to consider |
| --- | --- |
| `C` | ASCII classes and case pairs |
| `CUtf8` | Wider classes, with different strict and GNU case and range rules |
| `EnUsUtf8`, `DeDeUtf8` | Language collation, including equivalence classes |
| `TrTrUtf8` | Separate dotted and dotless I families |
| `CsCzUtf8` | A bracket such as `[[.ch.]]` can consume two scalars |

`Profiles.Get(name)` selects the current version. Store the complete
`Profile.Id` and use `Profiles.GetById(id)` when you need a specific policy.
Matching preserves the original spelling without normalization or
multi-character case expansion.

Locale and decoding are independent. Byte input defaults to UTF-8 with
`InvalidEncodingPolicy.PreserveBytes`. Use `RegularExpressionInputOptions`
with `TextDecodingMode.Bytes` for one unit per byte. The shared options and
results live in `Icod.CommandFramework.RegularExpressions` and the two decoding
enums in `Icod.CommandFramework.Text`, all in this package.

## Search safely and reuse inputs

- For repeated searches of one string, call `RegularExpressionPreparedStringInput.Prepare(text)`
  once and pass the result to `Match` or `MatchAsync`. Import
  `Icod.CommandFramework.RegularExpressions` for the extension methods.
  Match and capture positions stay in UTF-16 code units.
- Ordinary byte results retain slices of the supplied byte memory. Copy what
  you need before reusing the underlying buffer. For repeated searches
  `RegularExpressionPreparedByteInput.Prepare` copies and decodes it once.
- `StartIndex` and `StartByteOffset` must land on decoded boundaries.
  `RequireMatchAtStart` restricts the start without changing the subject's
  anchors. Advance past empty matches when iterating.
- Use `Diagnostic.Code` to distinguish a malformed pattern from an invalid
  offset or an exhausted work budget. UTF-8 `Throw` raises
  `DecoderFallbackException` even if a match could precede the damaged byte.
- For expensive expressions, set `MaximumNestingDepth` and `MaximumMatchStates`
  on the compile options and pass a cancellation token to searches.
  Cancellation can throw `OperationCanceledException`. Async calls can
  perform the search inline.

## Further reading

[1.0.0 release notes](https://github.com/uniblab/Icod.Expressions/blob/v1.0.0/doc/1.0.0-RELEASE.md)
· [Upgrading from alpha.4](https://github.com/uniblab/Icod.Expressions/blob/v1.0.0/doc/COMPATIBILITY.md)
· [Runnable examples](https://github.com/uniblab/Icod.Expressions/blob/v1.0.0/samples/README.md)
· [Search and edit records](https://github.com/uniblab/Icod.Expressions/blob/v1.0.0/doc/HOWTO-RECORDS.md)
· [Dialect guide](https://github.com/uniblab/Icod.Expressions/blob/v1.0.0/doc/DIALECTS.md)
· [Matching and diagnostics](https://github.com/uniblab/Icod.Expressions/blob/v1.0.0/doc/MATCHING.md)
· [Locale HOWTO](https://github.com/uniblab/Icod.Expressions/blob/v1.0.0/doc/HOWTO-LOCALES.md)
· [Conformance and limitations](https://github.com/uniblab/Icod.Expressions/blob/v1.0.0/doc/POSIX-GNU-CONFORMANCE-MATRIX.md)
· [LGPL-3.0-or-later](https://github.com/uniblab/Icod.Expressions/blob/v1.0.0/LICENSE)
