# Strict POSIX ERE contract

This is the design contract for a separately selectable
`Icod.Expressions.Ere` surface. The existing Extended provider exposes GNU
behavior. A strict provider remains implementation work.

The language authority is [POSIX.1-2024 Issue 8, XBD chapter 9](https://pubs.opengroup.org/onlinepubs/9799919799/basedefs/V1_chap09.html),
especially sections 9.1, 9.2 and 9.4. The [BRE contract](POSIX-BRE-CONTRACT.md)
defines a different grammar. Gnulib's named `POSIX_EXTENDED` profile belongs
to GNU configuration and does not select this strict interface.

## Required behavior

| Area | Strict contract |
|---|---|
| Operators | Apply unescaped ERE grouping, alternation, plus, question mark, star and interval forms under 9.4. Use the quoting rules of 9.4.3. |
| Selection and captures | Apply the whole-match and subexpression rules of 9.1. Verify numbered spans and distinguish participating empty captures from absent captures. |
| Backreferences | GNU Extended backreferences are an extension. A strict ERE contract cannot promise them as portable ERE syntax. |
| Brackets and locale | Apply the shared bracket rules, with explicit locale and collation scope. |
| Invalid syntax | Distinguish required errors from undefined or unspecified constructs. Record any additional rejection policy separately. |

The current 32,767 interval bound, culture-based scalar comparisons and
inherited GNU capture ordering are existing implementation choices.
Characterize them before selecting the strict surface's corresponding limits
and policies. Full locale conformance requires representable multi-character
collating elements or a clearly scoped limitation.

## Context-independent anchors

Section 9.4.9 makes unescaped caret and dollar anchors wherever they occur
outside bracket expressions. The strict parser must retain that meaning
inside a sequence, group or alternative.

| Case | Strict ERE result | Current GNU observation |
|---|---|---|
| `a^b` on `a^b` | No match | Literal whole match |
| `a$b` on `a$b` | No match | Literal whole match |
| `a^\|b` on `a^` | No match | Literal whole match |
| `a$\n^b` on `a\nb`, REG_NEWLINE enabled | Whole match | No match |

Dollar directly before an alternative, as in `a$|b`, already anchors in the
current GNU provider and is an agreement control.

The [corpus](../tests/Conformance/posix-anchors.jsonl) records these four
differences under `ere-context-independent-anchors`. The standards answers
remain explicit even while tests check the existing GNU column.

Escaped `a\^b` and `a\$b` match literal caret and dollar. Bracket members
also retain their bracket meanings. The branch patterns `(^|foo)bar` and
`(foo|^)bar` on `bar` produce a whole match and a participating empty capture.

With [REG_NEWLINE](https://pubs.opengroup.org/onlinepubs/9799919799/functions/regcomp.html)
enabled, LF supplies additional line boundaries. Without it, dollar anchors
only the subject end. Utility record processing, other line separators and
search-start offsets require separate managed or application policies.

## Initial evidence and acceptance

The [initial corpus and oracle](POSIX-CONFORMANCE.md) cover 26 ERE cases in
ASCII and the C locale. Native observations check the POSIX column through
the host's `regcomp` and `regexec`. Managed tests check the GNU column and
require every observed difference to remain classified.

Before introducing the strict provider, make it consume the POSIX column,
implement the four anchor differences, add grammar and diagnostic fixtures,
and verify capture priority, locale scope and managed coordinate policies.
A passing GNU characterization test is evidence for the recorded GNU result.
The POSIX column is the acceptance target for the future strict surface.
