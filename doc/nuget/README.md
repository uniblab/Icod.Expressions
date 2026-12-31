# Icod.Expressions

Dependency-free, managed GNU and POSIX regular expressions for .NET 8, 9 and 10.
Compile a basic (BRE) or extended (ERE) expression once and search strings or
byte buffers. Byte matches and captures retain offsets into the original input.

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
Select C.UTF-8, en_US.UTF-8, de_DE.UTF-8, tr_TR.UTF-8 or cs_CZ.UTF-8 using
`PosixRegularExpressionOptions.LocaleProfile` or `GnuRegularExpressionProvider.ForLocale`.
The package includes the locale data. Matching preserves the original spelling
without normalization or multi-character case expansion.

Locale and decoding are independent. Byte input defaults to UTF-8 with
`InvalidEncodingPolicy.PreserveBytes`. Use `RegularExpressionInputOptions`
with `TextDecodingMode.Bytes` for one unit per byte. The shared options and
results live in `Icod.CommandFramework.RegularExpressions` and the two decoding
enums in `Icod.CommandFramework.Text`, all in this package.

For expensive expressions, set `MaximumNestingDepth` and `MaximumMatchStates`
on the compile options and pass a cancellation token to searches.

[Provider examples](https://github.com/uniblab/Icod.Expressions/blob/main/README.md#synopsis)
· [GNU profiles](https://github.com/uniblab/Icod.Expressions/blob/main/doc/GNU-REGEX-CONTRACT.md)
· [Conformance and limitations](https://github.com/uniblab/Icod.Expressions/blob/main/doc/POSIX-GNU-CONFORMANCE-MATRIX.md)
· [LGPL-3.0-or-later](https://github.com/uniblab/Icod.Expressions/blob/main/LICENSE)
