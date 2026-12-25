# Initial POSIX providers

The current source exposes `PosixBreRegularExpressionProvider` in
`Icod.Expressions.Bre` and `PosixEreRegularExpressionProvider` in
`Icod.Expressions.Ere`. Both implement `IPosixRegularExpressionProvider` from
`Icod.Expressions.Posix`. These additions are newer than the published alpha.2.

```csharp
using Icod.Expressions.Ere;

var provider = PosixEreRegularExpressionProvider.Default;
var compiled = provider.Compile("a$\n^b", new() { NewLineSensitive = true });
var result = compiled.Expression!.Match("a\nb");
```

The public options are `IgnoreCase`, `NewLineSensitive`,
`MaximumNestingDepth` and `MaximumMatchStates`. Classification uses the C-locale
provider and the line separator is LF. GNU presets, syntax selection, custom
separators, permissive repetitions and reversed ranges are absent from these
options. Both compile methods accept cancellation. Returned expressions retain
the common string, byte, prepared-input, async and source-coordinate APIs.

## Grammar and anchor behavior

ERE caret and dollar act as anchors at every unescaped position outside a
bracket expression. All 40 anchor fixtures now pass the POSIX column through
the new providers. The old GNU providers continue to pass their separate
column, including the four recorded differences.

BRE uses escaped groups, numeric backreferences and escaped intervals. Bare
parentheses, vertical bar, plus and question mark stay literal. The optional
BRE behavior of recognizing anchors just inside groups is enabled and tested.
ERE uses unescaped operators and rejects numeric backreferences. An unmatched
ERE closing parenthesis is literal under the context rule in section 9.4.3.
Both providers
reject GNU word/space/subject escapes and BRE escaped alternation, plus and
question mark.

The initial strict rejection policy also diagnoses empty expressions and
alternatives, unsupported ordinary-character
escapes, missing interval lower bounds and malformed interval text. Some of
these cases are undefined or unspecified by POSIX. Their rejection is a library
policy, separate from the standard's required errors. `UnsupportedSyntax`
identifies those unsupported constructs. Existing diagnostics handle invalid
backreferences, intervals, classes, ranges and groups. The interval bound is
32,767. NUL and malformed UTF-16 patterns are diagnosed without rewriting
the pattern or its UTF-16 diagnostic positions.

## Evidence and remaining qualification

The first qualification covers ASCII in the C locale. The 40 shared fixtures
exercise both the POSIX and GNU providers through strings, raw bytes, UTF-8 and
prepared inputs. Additional tests cover portable grammar, rejected extensions,
limits, cancellation, source positions and Unicode coordinate preservation.
The independent C oracle verifies the POSIX anchor expectations. Package-only
consumers compile and exercise both new providers on all three runtimes.

This is an initial implementation of the strict syntax surfaces. The shared
matcher still retains its inherited equal-endpoint capture ordering. Broader
POSIX subexpression priority, repeated-capture ties and non-C locale behavior
need a separate standards corpus and implementation review before a complete
conformance claim. Non-ASCII matching uses the existing managed scalar and byte
policies and is outside the initial POSIX qualification. Multi-scalar collating
elements remain unsupported. These limits also apply to the new entry points.

## Source and API records

The original 35-source manifest and 214-case extraction corpus remain pinned.
The source correction ledger adds reviewed parser and diagnostic-enum blobs to
the existing prefix correction, leaving 32 original source blobs unchanged.
The parser's POSIX mode is opt-in and every GNU call retains the default mode.

The full current API snapshot records the four new public types and appended
`UnsupportedSyntax` diagnostic value. CI compares that snapshot exactly and
also requires every original public type declaration and member to remain
present. The historical API snapshot stays unchanged. API guard tests reject
removed types, removed members, changed signatures and renumbered enum values.
