# GNU pattern newline alternation

`RegularExpressionOptions.NewlineIsAlternation` independently controls whether
an unescaped LF outside a bracket expression separates GNU alternatives. It
defaults to false for Basic, Extended and Emacs providers and all existing
compatibility presets. It corresponds to Gnulib's `RE_NEWLINE_ALT` control.

```csharp
var provider = GnuBasicRegularExpressionProvider.Default;
var expression = provider.Compile("alpha\nbeta", new() {
    NewlineIsAlternation = true
}).Expression!;
var result = expression.Match("beta"); // match at offset zero
```

This is a pattern-syntax option. `NewLineSensitive` and `LineSeparator`
independently govern input boundaries, dot and negated lists. Only LF gains
alternation meaning. CR and a configured input separator retain their existing
pattern meanings. A backslash followed by LF quotes that LF, and LF within a
bracket remains a bracket member. Ordinary escaped or bare vertical-bar
alternation keeps the spelling selected by the existing syntax bundle.

LF consumes one pattern character, including in Basic and Emacs modes where
vertical-bar alternation consumes two. Branch-local caret and dollar recognize
the LF boundary. Grouping, suffixes, backreferences and empty alternatives
retain their existing GNU semantics. Selection still chooses the earliest
start and longest whole match with the existing GNU capture ordering.

The strict BRE and ERE providers keep literal pattern LF. They do not expose
this GNU option. Enabling the option does not turn a legacy provider into an
exact named Gnulib profile or a strict POSIX provider.

## Implementation and regressions

The parser recognizes LF at the alternation boundary before parsing the next
sequence. Quoted characters and brackets are consumed within their own parser
paths. Both ordinary and prepared wrappers conservatively bypass their plain
literal and required-prefix optimizations when the option is enabled and the
pattern contains LF. An LF-separated branch can bypass the entire prefix of
the first branch. Quoted and bracket LF may also take this general path.
Patterns without LF retain their existing acceleration.

Six prefix regressions fail when only parsing is enabled, before correcting
the two wrappers. They cover all three providers with both plain literals and
a first branch containing dot followed by a separately anchored alternative.
A pattern such as `zz\nb` must match the first character of `bzz`.

## Evidence

The [corpus](../tests/Gnu/newline-alternation.jsonl) has 144 manually specified
ASCII C-locale cases. Twenty-four scenarios run in both option modes through
each GNU provider. Coverage includes ordinary and quoted LF, CR, brackets,
empty branches, anchors, dot/line independence, groups, intervals, references,
bar spelling, earliest starts and longest matches. Each managed case checks
sync and async matching through ordinary/prepared strings, raw bytes and UTF-8.

The 184 new outcomes include those 144 cases and 40 additional default,
prefix, independent search-enumeration, source-value, cancellation, work-limit,
concurrency, strict-provider and validator checks. Independent enumeration
compares all 127 binary subjects through length six at every search offset,
with both values of `RequireMatchAtStart`. Unicode cases verify UTF-16 and
UTF-8 source coordinates and original capture values as managed policy.
The complete suite requires 10,120 passes on each runtime.

The [native harness](../tools/GnuNewlineConformance/oracle.c) uses the actual
GNU `re_set_syntax`, `re_compile_pattern` and `regexec` interfaces. Local
qualification checks all 144 rows against glibc. The GNU CI job checks these
rows and the later bracket corpus against the included engine at pinned Gnulib
revision
`fb7312fa8d3df29f0ca0678f669b9a5b88a078ec`.

The [wrapper](../tools/GnuNewlineConformance/run-pinned.sh) runs the original
frozen oracle script in isolated temporary space, reuses its single build,
verifies the source revision and checks the linked included-regex symbol.
It adds the new harness without editing the frozen runner or downloading
another source copy. Both the PR and main workflows run it. Release validation
continues to require the exact commit's successful main GNU job.

The harness isolates this control rather than claiming whole-profile parity.
It uses Basic syntax bits, Extended bits with context-independent anchors
cleared to match the legacy managed bundle, and the pinned Emacs composition
`RE_CHAR_CLASSES | RE_INTERVALS`. Some system headers still use the older
zero-bit Emacs macro, so the harness spells out the pinned composition.
Input line sensitivity separately sets dot/negated-list flags and the native
buffer's newline-anchor control. Changed observations fail for review.

## Planning and preservation

This closes the independent `RE_NEWLINE_ALT` control in the
[A02 syntax ledger](https://github.com/uniblab/Icod.CommandFramework/blob/456f543f40a75503af250e0eb4efbdd845e62c56/doc/Icod.Expressions-A02-GNU-Syntax-Bit-Matrix.md).
The later [bracket quoting option](GNU-BRACKET-QUOTING.md) closes a second
missing control. The [context-independent anchor option](GNU-CONTEXT-INDEPENDENT-ANCHORS.md)
closes a third. The [limited-operator option](GNU-LIMITED-OPERATORS.md) closes
a fourth. The [backreference control](GNU-BACKREFERENCE-CONTROL.md) closes a fifth.
The [GNU operator control](GNU-OPERATOR-CONTROL.md) closes a sixth, and
[capture-result suppression](GNU-CAPTURE-RESULTS.md) closes the last of the
original seven missing controls. The [canonical profiles](GNU-PREDEFINED-PROFILES.md) now have a first-class API and bounded native qualification. The first-success
selection policy remains deferred. This option does not close those items.

The current public API snapshot adds one property. The historical snapshot,
35-source manifest, 214 frozen cases and 44-case parity fixture stay pinned.
The correction ledger updates the parser and both wrappers and adds the
options record, giving ten reviewed source blobs and 25 original blobs
unchanged. The package consumer exercises the new option through the public
API. Existing defaults and compatibility presets retain their prior results.
