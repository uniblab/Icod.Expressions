# GNU context-independent anchors

`RegularExpressionOptions.ContextIndependentAnchors` corresponds to the GNU
`RE_CONTEXT_INDEP_ANCHORS` syntax control. When true, unescaped `^` and `$`
are zero-width line assertions in every expression context. It defaults to
false in Basic, Extended and Emacs providers and all compatibility presets.

```csharp
var expression = GnuExtendedRegularExpressionProvider.Default.Compile("a$\n^b", new() {
    ContextIndependentAnchors = true,
    NewLineSensitive = true
}).Expression!;
var result = expression.Match("a\nb"); // whole match at zero, length three
```

With the default syntax, a mid-branch caret or dollar is a literal. For example,
`a^b` matches the literal subject `a^b`. With this option it requires a beginning
assertion after consuming `a`, so that subject does not match. Consecutive
assertions such as `^^a$$` are supported. Quoted `\^` and `\$` and bracket
members keep their literal meanings. Existing repetition grammar still applies
to assertions; this option does not select independent repetition-context bits.

`NewLineSensitive` and `LineSeparator` continue to select input line boundaries.
With line sensitivity disabled, anchors only see subject boundaries. This
remains separate from `NewlineIsAlternation`, which controls pattern syntax,
and `BackslashEscapeInBrackets`. Execution flags `NotBeginningOfLine` and
`NotEndOfLine` suppress subject boundaries while retaining internal line
boundaries when enabled. Search offsets and `RequireMatchAtStart` retain their
existing meanings. Ignore-case matching retains original values and offsets.

## Implementation and preservation

The parser chooses its existing assertion path when the new GNU option is
enabled. Strict ERE keeps context-independent anchors; strict BRE keeps its
existing context-dependent grammar. Their public options do not expose this
GNU control. Both ordinary and prepared prefix analyzers already stop at caret
and dollar, so any extracted prefix remains mandatory. The matcher and prefix
optimizations require no changes.

The current public API snapshot adds one property. Existing parser and options
entries in the correction ledger receive new reviewed hashes: ten reviewed
source blobs and 25 original blobs unchanged. The historical API, 35-source
manifest, 214 frozen tests, exact 44-case extraction fixture and frozen native
oracle script remain pinned. A fresh package consumer uses the new option
through string and prepared-byte public APIs.

## Evidence and bounds

The [corpus](../tests/Gnu/context-independent-anchors.jsonl) contains 180
manually specified ASCII C-locale observations: thirty scenarios through all
three GNU providers, with the control both off and on. It covers mid-branch
and repeated anchors, empty matches, quoting, bracket members, groups and
captures, alternatives, earliest starts, longest matches and composition with
LF alternation, bracket quoting and input line sensitivity. Every managed
fixture checks sync/async ordinary and prepared strings, bytes and UTF-8.
Expected spans are half-open; an empty array denotes successful no-match.

Three focused regressions fail before the parser uses the option. The 216
new outcomes also check defaults, record copies, diagnostics at original UTF-16
positions, supplementary scalars and UTF-8 byte slices, cancellation, finite
work limits, concurrent reuse and sixteen invalid fixture mutations. Independent
enumeration checks all 127 subjects over `a` and LF through length six at every
search offset, both with and without `RequireMatchAtStart`. The complete suite
requires 10,120 passing outcomes on each runtime.

The existing [GNU harness](../tools/GnuNewlineConformance/oracle.c) accepts an
additional optional anchor switch after its bracket switch. Earlier argument
forms retain their meanings. It explicitly sets or clears the GNU syntax bit.
The [runner](../tools/GnuNewlineConformance/Program.cs) checks the new corpus
through `--anchors-oracle`. The [pinned wrapper](../tools/GnuNewlineConformance/run-pinned.sh)
reuses the single included Gnulib build for all three GNU corpora. Local GNU
qualification uses glibc; CI verifies the included Gnulib engine at
`fb7312fa8d3df29f0ca0678f669b9a5b88a078ec` with source and link-symbol checks.

The native GNU `re_compile_pattern` API enables newline anchor constraints
during compilation. Changing its public buffer field afterward does not undo
all compiled constraints. Native fixtures with meaningful internal LF anchor
boundaries therefore use line sensitivity enabled. Disabled line sensitivity
on the same subjects is checked separately as managed policy. This qualification
does not claim arbitrary native newline-mode equivalence or full named-profile
parity. Native expectations are independently specified and changed observations
fail for review.

Primary sources: pinned [syntax definition](https://github.com/coreutils/gnulib/blob/fb7312fa8d3df29f0ca0678f669b9a5b88a078ec/lib/regex.h)
and [compiler](https://github.com/coreutils/gnulib/blob/fb7312fa8d3df29f0ca0678f669b9a5b88a078ec/lib/regcomp.c).

## Planning

This closes the third of the original seven missing required controls in the
[A02 ledger](https://github.com/uniblab/Icod.CommandFramework/blob/456f543f40a75503af250e0eb4efbdd845e62c56/doc/Icod.Expressions-A02-GNU-Syntax-Bit-Matrix.md),
following pattern LF alternation and bracket backslash quoting. The later
[limited-operator option](GNU-LIMITED-OPERATORS.md) closes a fourth, and the
[backreference control](GNU-BACKREFERENCE-CONTROL.md) closes a fifth. The
[GNU operator control](GNU-OPERATOR-CONTROL.md) closes a sixth, and
[capture-result suppression](GNU-CAPTURE-RESULTS.md) closes the last of the
original seven. The [canonical profiles](GNU-PREDEFINED-PROFILES.md) now have exact composition and bounded native qualification. First-success
selection remains deferred. Broader locale, Unicode case-folding and mixed
shortest/greedy qualification remain separate work.
