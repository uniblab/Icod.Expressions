# Icod.Expressions examples

Each example below is a complete `Program.cs`. Use a .NET 8, 9 or 10
console project with the [package installed](../README.md#status-and-installation).
The examples use fixed, valid patterns. The last one shows how to handle
a caller-supplied pattern and a failed search.

To run every example against a local package, [pack the candidate](../doc/BUILD-AND-TEST.md#test-the-package)
and run the following from the repository root with the .NET 10 SDK and PowerShell 7.

```sh
pwsh -NoProfile -File samples/RunExamples.ps1 -ArtifactDirectory artifacts
```

[PackageSmoke](PackageSmoke/README.md) separately checks the installed
assembly, profiles, manifests and compatibility cases on all three runtimes.

| Task | Example |
| --- | --- |
| Choose between strict and GNU capture priority | [Compare capture selection](#compare-capture-selection) |
| Tell a missing field from a present, empty one | [Inspect optional groups](#inspect-optional-groups) |
| Scan past a zero-length match without splitting an emoji | [Find successive matches](#find-successive-matches) |
| Reuse decoded bytes and keep source offsets | [Prepare a byte buffer](#prepare-a-byte-buffer) |
| Decide how to treat a damaged byte | [Choose a decoding policy](#choose-a-decoding-policy) |
| Distinguish an invalid expression, a miss and a work limit | [Report failures](#report-failures) |

## Compare capture selection

For `(a|aa)(a*)` both providers consume all three letters. Strict ERE
gives the longer eligible span to group 1. The GNU profile can complete
the match using its first alternative. Switching grammars can therefore
change an extracted field while leaving the whole match untouched.

```csharp
using System;
using Icod.Expressions.Gnu;
using Ere = Icod.Expressions.Ere;

const string pattern = "(a|aa)(a*)";
var strict = Ere.Provider.Default.Compile( pattern ).Expression!;
var gnu = GnuRegularExpressionProvider.Default.Compile(
    pattern, GnuRegexProfiles.PosixExtended
).Expression!;

foreach ( var expression in new[] { strict, gnu } ) {
    var match = expression.Match( "aaa" ).Match!;
    Console.WriteLine( $"{match.Value} -> [{match.Captures[0].Value}] [{match.Captures[1].Value}]" );
}
```

```text
aaa -> [aa] [a]
aaa -> [a] [aa]
```

## Inspect optional groups

Group 1 captures an optional sign. Group 2 always participates, even when
it consumes no digits. Use `Success` before reading a group's position.

```csharp
using System;
using Ere = Icod.Expressions.Ere;

var expression = Ere.Provider.Default.Compile( "^(-)?([[:digit:]]*)$" ).Expression!;
foreach ( var group in expression.Match( "" ).Match!.Captures ) {
    Console.WriteLine( $"{group.Success} index={group.Index} length={group.Length}" );
}
```

```text
False index=-1 length=0
True index=0 length=0
```

## Find successive matches

Prepare the complete string once so each call can reuse the decoded text.
The loop chooses non-overlapping matches. A positive-length match advances
to its end. An empty match at the end is emitted once. Any other empty
match advances one scalar **from the returned position**. Keeping the
complete input preserves the meaning of anchors and word boundaries.

```csharp
using System;
using Icod.CommandFramework.RegularExpressions;
using Ere = Icod.Expressions.Ere;

const string input = "a😀bb";
var prepared = RegularExpressionPreparedStringInput.Prepare( input );
var expression = Ere.Provider.Default.Compile( "[a-z]*" ).Expression!;
var start = 0;
while ( true ) {
    var options = new RegularExpressionMatchOptions { StartIndex = start };
    var result = expression.Match( prepared, options );
    if ( !result.IsSuccess ) {
        throw new InvalidOperationException( result.Diagnostic?.Message );
    }
    if ( result.Match is not { } match ) {
        break;
    }
    Console.WriteLine( $"{match.Index} [{match.Value}]" );
    start = match.Index + match.Length;
    if ( match.Length == 0 ) {
        if ( start == input.Length ) {
            break;
        }
        start += Char.IsSurrogatePair( input, start ) ? 2 : 1;
    }
}
```

```text
0 [a]
1 []
3 [bb]
5 []
```

The empty match at index 1 advances past both UTF-16 code units of the
emoji. A second expression can search the same `prepared` input with
its own options. See [when to prepare an input](../doc/MATCHING.md#repeated-searches).

A byte scan needs its own advancement rule. In raw mode each byte is a
unit. In UTF-8 mode advance to the next decoded boundary using the same
malformed-input policy as the search. Incrementing every byte can land
inside a multi-byte character.

## Prepare a byte buffer

The prepared input takes a snapshot before the caller reuses its buffer.
Offsets remain relative to the supplied memory. Bring the prepared-input
extension methods into scope with `Icod.CommandFramework.RegularExpressions`.

```csharp
using System;
using System.Text;
using Icod.CommandFramework.RegularExpressions;
using Ere = Icod.Expressions.Ere;

byte[] input = "é id=7 id=42"u8.ToArray();
var prepared = RegularExpressionPreparedByteInput.Prepare( input );
Array.Clear( input );

var expression = Ere.Provider.Default.Compile( "id=([[:digit:]]+)" ).Expression!;
var first = expression.Match( prepared ).Match!;
var options = new RegularExpressionByteMatchOptions {
    StartByteOffset = first.ByteIndex + first.ByteLength
};
var second = ( await expression.MatchAsync( prepared, options ) ).Match!;
var number = second.Captures[0];
Console.WriteLine( $"{number.ByteIndex} {Encoding.UTF8.GetString( number.Value.Span )}" );
```

```text
11 42
```

## Choose a decoding policy

The same three bytes represent one valid two-byte letter followed by an
invalid byte. Dot consumes one decoded unit. The reported lengths below
are always **source bytes**, even when decoding fails under `Throw`.

```csharp
using System;
using System.Text;
using Icod.CommandFramework.RegularExpressions;
using Icod.CommandFramework.Text;
using Bre = Icod.Expressions.Bre;

byte[] input = [0xc3, 0xa9, 0xff];
var one = Bre.Provider.Default.Compile( "." ).Expression!;
var raw = new RegularExpressionInputOptions { DecodingMode = TextDecodingMode.Bytes };
var reject = new RegularExpressionInputOptions { InvalidEncodingPolicy = InvalidEncodingPolicy.Throw };

Console.WriteLine( $"UTF-8 length={one.Match( input ).Match!.ByteLength}" );
Console.WriteLine( $"Raw length={one.Match( input, raw ).Match!.ByteLength}" );
try {
    one.Match( input, reject );
} catch ( DecoderFallbackException error ) {
    Console.WriteLine( $"Malformed at {error.Index} byte={error.BytesUnknown![0]:X2}" );
}
```

```text
UTF-8 length=2
Raw length=1
Malformed at 2 byte=FF
```

The first letter could match, but `Throw` validates the entire supplied
input first. With `PreserveBytes` the final byte remains an opaque unit.
`Replace` supplies a replacement character for comparison and retains
the original source bytes in byte results.

## Report failures

A controlled diagnostic and a completed search with no match call for
different actions. This example deliberately sets the budget too low
for the final search. It is a demonstration of accounting, not a suggested
production budget.

```csharp
using System;
using Icod.Expressions.Posix;
using Ere = Icod.Expressions.Ere;

foreach ( var pattern in new[] { "[", "z" } ) {
    var options = new PosixRegularExpressionOptions { MaximumMatchStates = 2 };
    var compiled = Ere.Provider.Default.Compile( pattern, options );
    if ( !compiled.IsSuccess ) {
        var error = compiled.Diagnostic!;
        Console.WriteLine( $"{error.Code} at {error.PatternIndex}" );
        continue;
    }
    foreach ( var input in new[] { "a", "aaa" } ) {
        var result = compiled.Expression!.Match( input );
        if ( result.Diagnostic is { } failure ) {
            Console.WriteLine( failure.Code );
        } else {
            Console.WriteLine( result.IsMatch ? "Found" : "No match" );
        }
    }
}
```

```text
UnterminatedBracketExpression at 0
No match
MatchResourceLimitExceeded
```

See [matching and diagnostics](../doc/MATCHING.md) for exception,
cancellation, offset and budget behavior.
