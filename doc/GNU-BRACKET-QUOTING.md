# GNU bracket backslash quoting

`RegularExpressionOptions.BackslashEscapeInBrackets` independently enables
Gnulib's `RE_BACKSLASH_ESCAPE_IN_LISTS` behavior for Basic, Extended and Emacs
providers. It defaults to false, including the existing compatibility presets.
When enabled, backslash quotes the next scalar within a bracket list.

```csharp
var provider = GnuExtendedRegularExpressionProvider.Default;
var expression = provider.Compile(@"[\a]", new() {
    BackslashEscapeInBrackets = true
}).Expression!;
var result = expression.Match(@"\a"); // matches a at index 1
```

With the default option, that bracket contains backslash and `a`. Quoting
removes the backslash's membership. It can quote closing/opening brackets,
caret, hyphen, backslash and ordinary characters. It does not turn `\n` into
LF, `\w` into a class, or a quoted digit into a backreference inside brackets.
Existing GNU escapes outside brackets keep their meanings.

A quoted hyphen is a literal member, and a quoted scalar can be a range
endpoint. For example, `[a\-c]` with quoting enabled contains `a`, `-` and `c`.
With quoting disabled, its backslash-to-`c` range has different membership.
The existing reverse-range policy remains profile-specific. In particular,
Emacs may accept an empty reverse range where Basic and Extended diagnose it.

Quoting an opening bracket prevents it from starting a nested named class,
collating symbol or equivalence class. Content within an already recognized
POSIX bracket construct retains its existing parsing. The corpus includes
literal backslash collating/equivalence controls in the C locale.

If the only closing bracket is quoted, the expression is unterminated. A
backslash at the end of an unfinished list also receives the existing
`UnterminatedBracketExpression` diagnostic at the original opening bracket.
No new diagnostic values are needed. String indices remain UTF-16 offsets;
byte matching returns authoritative source-byte offsets and original values.

## Independent composition and preservation

Bracket quoting is independent of `NewlineIsAlternation`, `NewLineSensitive`,
`LineSeparator` and `IgnoreCase`. LF inside a bracket remains a bracket member.
LF outside brackets may separate GNU alternatives when that separate option
is enabled. A configured input separator does not change quoting syntax.

The lexer consumes the backslash and one following scalar before interpreting
bracket-construct prefixes. The rest of the bracket parser, range validation
and matching engine remain in use. Existing prefix optimizations are safe for
this control and need no changes. Strict BRE/ERE providers keep their existing
literal-backslash bracket rules and do not expose this GNU option.

## Evidence

The [GNU bracket corpus](../tests/Gnu/bracket-quoting.jsonl) has 192 manually
specified ASCII C-locale cases. Thirty-two scenarios run with quoting disabled
and enabled through each legacy syntax bundle. They cover escaped punctuation,
letters and digits, negation, classes, range endpoints, quoted closers, malformed
lists, captures, prefix retries, repetition and LF composition. There are 16
controlled compile errors with explicit diagnostic codes and pattern positions.
All remaining rows specify whole-match and numbered capture spans.

The 236 new managed outcomes comprise those 192 fixtures and 44 additional
checks. Three focused membership regressions fail before implementing the
option. Independent set enumeration checks all 127 non-NUL ASCII characters
for both option modes in all three providers. Other cases cover option defaults,
case/line composition, supplementary scalars, original values and coordinates,
UTF-16 diagnostic positions, cancellation, finite work limits, concurrent reuse,
strict-provider controls and 20 malformed-fixture checks.
See the [current test requirements](../tests/README.md#current-test-requirements).
Fixtures remain outside the frozen tests.

The shared [native GNU harness](../tools/GnuNewlineConformance/oracle.c) now
accepts an optional bracket-quoting switch. The existing five arguments retain
their behavior. The metadata validator rejects unknown fields, inconsistent
success/error tuples, malformed spans, invalid error positions and incomplete
options. `null` expected spans mean a controlled compile error; `[]` means a
successful search with no match.

Local native checks use the actual GNU API on glibc. PR/main CI reuses the
single included Gnulib build at pinned revision
`fb7312fa8d3df29f0ca0678f669b9a5b88a078ec`, verifies its linked symbol, and
checks both the 144 newline and 192 bracket observations. The frozen oracle
script remains intact. Native syntax compositions isolate the relevant controls
and do not establish exact named-profile parity. See the
[newline guide](GNU-NEWLINE-ALTERNATION.md) for the selected bit compositions.

The source authority is the pinned
[bracket tokenizer](https://github.com/coreutils/gnulib/blob/fb7312fa8d3df29f0ca0678f669b9a5b88a078ec/lib/regcomp.c)
and [syntax-bit definition](https://github.com/coreutils/gnulib/blob/fb7312fa8d3df29f0ca0678f669b9a5b88a078ec/lib/regex.h).
This bounded corpus does not qualify general locale collation, Unicode case
folding, every malformed GNU expression or complete Awk/Grep profile behavior.

## Planning and records

This closes the independent bracket-backslash control in the
[A02 ledger](https://github.com/uniblab/Icod.CommandFramework/blob/456f543f40a75503af250e0eb4efbdd845e62c56/doc/Icod.Expressions-A02-GNU-Syntax-Bit-Matrix.md).
Together with LF alternation, [context-independent anchors](GNU-CONTEXT-INDEPENDENT-ANCHORS.md),
and [limited operators](GNU-LIMITED-OPERATORS.md), four controls gained independent
options. The [backreference control](GNU-BACKREFERENCE-CONTROL.md) closes a fifth.
The [GNU operator control](GNU-OPERATOR-CONTROL.md) closes a sixth, and
[capture-result suppression](GNU-CAPTURE-RESULTS.md) closes the last of the
original seven. The [canonical profiles](GNU-PREDEFINED-PROFILES.md) now supply all thirteen names with bounded native qualification. First-success
selection remains deferred.
The [bracket-domain extension](BRACKET-DOMAIN-QUALIFICATION.md) qualifies the
named profiles across all bytes, including folded endpoint order, empty-range
policy, nested construct recognition and exact capture values.

The current API snapshot adds one property. The parser and GNU options record
update their existing reviewed source hashes. The 35-source manifest, original API snapshot,
214 frozen cases, 44-case extraction fixture and frozen native runner stay
pinned. Fresh package consumers exercise the new property through public APIs.
