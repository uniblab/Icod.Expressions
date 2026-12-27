# GNU syntax-bit disposition

This is the current layer-3 mapping for the pinned Gnulib revision
`fb7312fa8d3df29f0ca0678f669b9a5b88a078ec`. The historical
[A02 audit](https://github.com/uniblab/Icod.CommandFramework/blob/456f543f40a75503af250e0eb4efbdd845e62c56/doc/Icod.Expressions-A02-GNU-Syntax-Bit-Matrix.md)
remains frozen as provenance. The first-class `GnuRegexOptions` supplies definite,
independent boolean values for all 23 required semantic controls. The legacy
options keep their documented nullable compatibility policies.

| Pinned bit | GnuRegexOptions property | Mapping/disposition |
|---|---|---|
| `RE_BACKSLASH_ESCAPE_IN_LISTS` | `BackslashEscapeInBrackets` | `Direct` |
| `RE_BK_PLUS_QM` | `BackslashPlusQuestionMark` | `Direct` |
| `RE_CHAR_CLASSES` | `RecognizeCharacterClasses` | `Direct` |
| `RE_CONTEXT_INDEP_ANCHORS` | `ContextIndependentAnchors` | `Direct` |
| `RE_CONTEXT_INDEP_OPS` | `ContextIndependentOperators` | `Direct` |
| `RE_CONTEXT_INVALID_OPS` | `RejectLeadingOperators` | `Direct` |
| `RE_DOT_NEWLINE` | `DotMatchesNewline` | `Direct` |
| `RE_DOT_NOT_NULL` | `DotMatchesNull` | `Inverse` |
| `RE_HAT_LISTS_NOT_NEWLINE` | `NegatedBracketExcludesNewline` | `Direct` |
| `RE_INTERVALS` | `RecognizeIntervals` | `Direct` |
| `RE_LIMITED_OPS` | `LimitedOperators` | `Direct` |
| `RE_NEWLINE_ALT` | `NewlineIsAlternation` | `Direct` |
| `RE_NO_BK_BRACES` | `BareIntervalBraces` | `Direct` |
| `RE_NO_BK_PARENS` | `BareGroupParentheses` | `Direct` |
| `RE_NO_BK_REFS` | `DisableBackReferences` | `Direct` |
| `RE_NO_BK_VBAR` | `BareAlternationBar` | `Direct` |
| `RE_NO_EMPTY_RANGES` | `AllowEmptyRanges` | `Inverse` |
| `RE_UNMATCHED_RIGHT_PAREN_ORD` | `UnmatchedRightParenIsLiteral` | `Direct` |
| `RE_NO_POSIX_BACKTRACKING` | `None` | `Deliberately deferred` |
| `RE_NO_GNU_OPS` | `DisableGnuOperators` | `Direct` |
| `RE_DEBUG` | `None` | `Native/internal; no public semantic option` |
| `RE_INVALID_INTERVAL_ORD` | `InvalidIntervalIsOrdinary` | `Direct` |
| `RE_ICASE` | `IgnoreCase` | `Direct` |
| `RE_CARET_ANCHORS_HERE` | `None` | `Native parser helper; no public semantic option` |
| `RE_CONTEXT_INVALID_DUP` | `RejectInvalidDuplicate` | `Direct` |
| `RE_NO_SUB` | `SuppressCaptures` | `Managed result policy; whole data retained` |

`RE_NO_SUB` suppresses returned numbered captures while the managed API retains
whole-match data and capture metadata. Internal capture state continues to
support references and selection. The native profile harness obtains whole
spans from the length-aware GNU entry points under suppression.

`NewlineAnchors` corresponds to the separate native newline-anchor setting,
not a syntax bit. `LineSeparator`, nesting/work limits, cancellation and
input ownership are managed policies. Native profile qualification fixes the
separator to LF. C structs, global mutable syntax state, allocators, fastmap
pointers and calling conventions remain outside the public contract.

Every canonical profile's full 23-policy composition is checked against the
independent [manifest](../tests/Gnu/canonical-profiles.json). The C oracle
reports the actual thirteen header macros; aliases must retain the same mask
as their targets. Individual controls retain their existing corpora, and the
[canonical profile corpus](GNU-PREDEFINED-PROFILES.md) qualifies compositions.
None of the thirteen macros requires the deferred first-success control.

All seven originally missing required controls, thirteen originally partial
controls and thirteen named macro compositions now have public configuration
and bounded evidence. Full conformance remains scoped by the
[GNU contract](GNU-REGEX-CONTRACT.md); exact configuration identity is separate
from exhaustive matcher, locale or application equivalence.

Authority: pinned [syntax definitions](https://github.com/coreutils/gnulib/blob/fb7312fa8d3df29f0ca0678f669b9a5b88a078ec/lib/regex.h).
