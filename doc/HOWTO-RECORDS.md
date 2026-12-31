# Search and edit records

Suppose a log reader gets a buffer that begins and ends partway through
a line. It needs to find complete warnings, validate their fields and
redact an identifier without damaging the rest of the data. The engine
can locate a record or a field. The reader decides what counts as a
complete record and what bytes to write.

Each section contains a standalone program. [Install the package](../README.md#status-and-installation)
in a .NET 8, 9 or 10 console project, replace `Program.cs` and run
`dotnet run`. The [example runner](../samples/README.md) checks the output
shown below against a locally built package.

| Task | Decision |
| --- | --- |
| [Filter a buffer](#filter-complete-lines) | Which outer line boundaries are real? |
| [Validate fields](#stop-at-the-first-invalid-field) | Can the search skip over bad text? |
| [Check a repeated word](#check-a-repeated-word) | Which grammar accepts a backreference? Which letters count? |
| [Redact identifiers](#replace-only-the-captured-bytes) | Which source slices should reach the output unchanged? |
| [Iterate over UTF-8](#advance-after-an-empty-byte-match) | How far should the next search move after an empty match? |

## Filter complete lines

The first and last records in this buffer are fragments. Suppress both
outer boundaries for this search. Strict `NewLineSensitive` still allows
`^` and `$` at internal LF boundaries. The pattern accepts either LF or
CRLF by consuming an optional CR **outside** the captured message.

```csharp
using System;
using Icod.CommandFramework.RegularExpressions;
using Icod.Expressions.Posix;
using Ere = Icod.Expressions.Ere;

const string buffer = "WARN first\nWARN id=17;id=23\r\nWARN id=31\nWARN last";
var input = RegularExpressionPreparedStringInput.Prepare( buffer );
var options = new PosixRegularExpressionOptions { NewLineSensitive = true };
var warning = Ere.Provider.Default.Compile( "^WARN ([^\r\n]+)\r?$", options ).Expression!;
var bounds = new RegularExpressionMatchOptions {
    NotBeginningOfLine = true,
    NotEndOfLine = true
};
while ( true ) {
    var result = warning.Match( input, bounds );
    if ( !result.IsSuccess ) {
        throw new InvalidOperationException( result.Diagnostic?.Message );
    }
    if ( result.Match is not { } match ) {
        break;
    }
    var message = match.Captures[0];
    Console.WriteLine( $"Message at {message.Index} [{message.Value}]" );
    bounds = bounds with { StartIndex = match.Index + match.Length };
}
```

```text
Message at 16 [id=17;id=23]
Message at 34 [id=31]
```

Each search keeps the full buffer, so both message positions refer to the
original string. With the default outer boundaries the loop would also
return `first` and `last`. The flags only affect assertions. They cannot
join fragments or repair a split UTF-8 sequence. Keep an unfinished
record for the next read. At the end of the stream, decide whether to
accept an unterminated last record. For GNU,
[line anchors, dot and negated lists](DIALECTS.md#5-separate-the-pattern-from-its-input-lines)
have independent switches.

## Stop at the first invalid field

Now parse a message containing decimal identifiers. Each field must start
where its predecessor ended. A semicolon terminates a field and is
optional after the last one. Require an exact start so a malformed field
cannot disappear between two valid ones.

```csharp
using System;
using Icod.CommandFramework.RegularExpressions;
using Ere = Icod.Expressions.Ere;

var field = Ere.Provider.Default.Compile( "id=([[:digit:]]+)(;|$)" ).Expression!;
foreach ( var message in new[] { "id=17;id=23", "id=17;?id=23" } ) {
    var input = RegularExpressionPreparedStringInput.Prepare( message );
    var start = 0;
    while ( start < input.Length ) {
        var options = new RegularExpressionMatchOptions {
            StartIndex = start,
            RequireMatchAtStart = true
        };
        var result = field.Match( input, options );
        if ( !result.IsSuccess ) {
            throw new InvalidOperationException( result.Diagnostic?.Message );
        }
        if ( result.Match is not { } match ) {
            Console.WriteLine( $"Invalid field at {start}" );
            break;
        }
        Console.WriteLine( $"ID {match.Captures[0].Value}" );
        start = match.Index + match.Length;
    }
}
```

```text
ID 17
ID 23
ID 17
Invalid field at 6
```

A forward search would have skipped `?` and found `id=23` at index 7.
An exact start keeps the full subject, so prefixing the pattern with `^`
would block the second field. Every match here consumes at least four
characters. If the entire message must be valid before any IDs are used,
collect them until the loop reaches the end and discard them on failure.

## Check a repeated word

Suppose a second rule accepts only a word repeated after one space.
Use a numeric reference to compare the actual letters. The spelling
depends on the [dialect](DIALECTS.md#2-read-the-pattern-as-the-engine-sees-it).
A named GNU profile selects syntax. Locale controls `[[:alpha:]]`.

```csharp
using System;
using Icod.CommandFramework.RegularExpressions;
using Icod.Expressions.Gnu;
using Icod.Expressions.Locales;
using Icod.Expressions.Posix;
using Bre = Icod.Expressions.Bre;
using Ere = Icod.Expressions.Ere;

const string basic = @"^\([[:alpha:]]\{1,\}\) \1$";
const string extended = @"^([[:alpha:]]+) \1$";
var options = new PosixRegularExpressionOptions { LocaleProfile = Profiles.CUtf8 };
var gnu = GnuRegularExpressionProvider.ForLocale( Profiles.CUtf8 );

Check( "Strict BRE in C", Bre.Provider.Default.Compile( basic ) );
Check( "Strict BRE", Bre.Provider.Default.Compile( basic, options ) );
Check( "Strict ERE", Ere.Provider.Default.Compile( extended, options ) );
Check( "GNU BRE", gnu.Compile( basic, GnuRegexProfiles.PosixBasic ) );
Check( "GNU ERE", gnu.Compile( extended, GnuRegexProfiles.PosixExtended ) );

static void Check( string label, RegularExpressionCompileResult compiled ) {
    if ( !compiled.IsSuccess ) {
        Console.WriteLine( $"{label} {compiled.Diagnostic!.Code}" );
        return;
    }
    foreach ( var text in new[] { "café café", "café cafe" } ) {
        var result = compiled.Expression!.Match( text );
        if ( !result.IsSuccess ) {
            throw new InvalidOperationException( result.Diagnostic?.Message );
        }
        Console.WriteLine( $"{label} [{text}] {result.IsMatch}" );
    }
}
```

```text
Strict BRE in C [café café] False
Strict BRE in C [café cafe] False
Strict BRE [café café] True
Strict BRE [café cafe] False
Strict ERE InvalidBackReference
GNU BRE [café café] True
GNU BRE [café cafe] False
GNU ERE [café café] True
GNU ERE [café cafe] False
```

C excludes `é` from `[[:alpha:]]`. All remaining calls select C.UTF-8.
Strict ERE rejects the numeric reference during compilation. If a file
format promises strict ERE, report the error to its author. Silently
retrying in GNU mode can also change [which group gets which text](../samples/README.md#compare-capture-selection).

## Replace only the captured bytes

The following record starts with an invalid UTF-8 byte, includes `é` and
ends with NUL. Replace each run of digits following `id=` with the byte
for `X`. The application writes the replacement. The expression supplies
the exact intervals to remove.

```csharp
using System;
using System.IO;
using Icod.CommandFramework.RegularExpressions;
using Ere = Icod.Expressions.Ere;

byte[] source = [0xff, .. "é id=7;id=42"u8, 0x00];
var input = RegularExpressionPreparedByteInput.Prepare( source );
var id = Ere.Provider.Default.Compile( "id=([[:digit:]]+)" ).Expression!;
using var output = new MemoryStream();
var start = 0;
var copyFrom = 0;
while ( true ) {
    var options = new RegularExpressionByteMatchOptions { StartByteOffset = start };
    var result = id.Match( input, options );
    if ( !result.IsSuccess ) {
        throw new InvalidOperationException( result.Diagnostic?.Message );
    }
    if ( result.Match is not { } match ) {
        break;
    }

    var digits = match.Captures[0];
    output.Write( source.AsSpan( copyFrom, digits.ByteIndex - copyFrom ) );
    output.Write( "X"u8 );
    copyFrom = digits.ByteIndex + digits.ByteLength;
    start = match.ByteIndex + match.ByteLength;
    Console.WriteLine( $"Replaced [{digits.ByteIndex},{copyFrom})" );
}
output.Write( source.AsSpan( copyFrom ) );
Console.WriteLine( Convert.ToHexString( output.ToArray() ) );
```

```text
Replaced [7,8)
Replaced [12,14)
FFC3A92069643D583B69643D5800
```

The printed ranges include their start and exclude their end.
`start` advances past the whole match. `copyFrom` advances past just the
captured digits. This also works when the pattern consumes a suffix that
must appear in the output. The final write keeps the tail, or the entire
record when nothing matched. The hex output preserves `FF`, `C3 A9` and
the trailing `00`. Converting the whole record to a string and back
with UTF-8 replacement fallback would lose `FF`.

Preparation takes a private snapshot, but this program copies unchanged
bytes from `source`. Keep that array intact until the last write. The
default `PreserveBytes` policy permits the damaged byte. See [decoding
choices](../samples/README.md#choose-a-decoding-policy) for raw mode and
strict rejection.

## Advance after an empty byte match

To collect every non-overlapping match, a pattern like `[[:digit:]]*`
needs an extra rule. After an empty match, emit it once and move **one
decoded unit from its reported offset**. Stop after the empty match at
the end. Keep the full subject so that anchors retain their meaning.

```csharp
using System;
using System.Buffers;
using System.Text;
using Icod.CommandFramework.RegularExpressions;
using Ere = Icod.Expressions.Ere;

byte[] source = [.. "é😀"u8, 0xff, (byte)'7', 0xe2, 0x82];
var input = RegularExpressionPreparedByteInput.Prepare( source );
var digits = Ere.Provider.Default.Compile( "[[:digit:]]*" ).Expression!;
var start = 0;
while ( true ) {
    var options = new RegularExpressionByteMatchOptions { StartByteOffset = start };
    var result = digits.Match( input, options );
    if ( !result.IsSuccess ) {
        throw new InvalidOperationException( result.Diagnostic?.Message );
    }
    if ( result.Match is not { } match ) {
        break;
    }
    Console.WriteLine( $"Offset {match.ByteIndex} length {match.ByteLength}" );
    start = match.ByteIndex + match.ByteLength;
    if ( match.ByteLength == 0 ) {
        if ( start == input.Length ) {
            break;
        }
        var status = Rune.DecodeFromUtf8( source.AsSpan( start ), out _, out var width );
        start += status == OperationStatus.Done ? width : 1;
    }
}
```

```text
Offset 0 length 0
Offset 2 length 0
Offset 6 length 0
Offset 7 length 1
Offset 8 length 0
Offset 9 length 0
Offset 10 length 0
```

The first two skips consume two and four bytes. The invalid `FF` and the
two bytes of the truncated `E2 82` each take one step under `PreserveBytes`.
Using `width` on an incomplete sequence could skip a preserved byte. In
raw byte mode always advance by one after a nonterminal empty match.
For a .NET string use the [UTF-16 loop](../samples/README.md#find-successive-matches).

These examples use fixed patterns. For caller-supplied patterns, check
[compile diagnostics and search limits](../samples/README.md#report-failures)
before using a result. A failed search cannot establish that a record
contains no more matches.
