# Strict POSIX BRE contract

This is the design contract for a separately selectable
`Icod.Expressions.Bre` surface. The current public providers implement GNU
profiles. This PR establishes the first executable standards fixtures and
records their relationship to those providers. A strict provider remains
implementation work.

The language authority is [POSIX.1-2024 Issue 8, XBD chapter 9](https://pubs.opengroup.org/onlinepubs/9799919799/basedefs/V1_chap09.html),
especially sections 9.1, 9.2 and 9.3. The [ERE contract](POSIX-ERE-CONTRACT.md)
has its own grammar. The earlier [A01 audit](https://github.com/uniblab/Icod.CommandFramework/blob/456f543f40a75503af250e0eb4efbdd845e62c56/doc/Icod.Expressions-A01-POSIX-Semantic-Audit.md)
records the inherited behavior and open standards questions.

## Required behavior

| Area | Strict contract |
|---|---|
| Ordinary characters | Apply the context rules of 9.3.2. Bare plus, question mark, parentheses and vertical bar have ordinary BRE meanings. |
| Grouping and backreferences | Use escaped parentheses and the BRE numeric backreference rules. Test opening-order numbering, empty or absent groups and repeated groups independently. |
| Repetition | Support star and the standard escaped interval spellings within a documented implementation bound. Classify GNU omitted lower bounds and escaped plus/question mark separately. |
| Selection | Apply 9.1 to the earliest whole match and its longest endpoint, then the applicable subexpression rules. Capture priority requires its own fixtures. |
| Brackets and locale | Apply 9.3.5 to lists, negation, ranges, named classes, collating symbols and equivalence classes. State the supported locale and representation limits. |

GNU word escapes and escaped alternation are extensions. They belong to the
GNU API and require an explicit classification if encountered by a strict API.
An unspecified or undefined construct does not automatically require a POSIX
error. When the library chooses to diagnose such a construct, document that
choice as managed policy. Cases expressly specified as invalid must fail
with a controlled diagnostic.

## Anchor rules

Under 9.3.8, an initial unescaped caret anchors the beginning of the subject.
A final unescaped dollar anchors its end. In `a^b` and `a$b`, the middle
characters are ordinary and must match literally.

Caret and dollar inside bracket lists obey bracket syntax. In `[a^]`, the
caret is a list member. An initial caret after the opening bracket instead
negates the list. The first corpus covers the literal controls.

BRE recognition of anchors at subexpression boundaries is a permitted
implementation choice. Freeze that choice with dedicated cases before
introducing the strict public surface. The initial corpus avoids depending
on it.

The newline option in the corpus models [REG_NEWLINE](https://pubs.opengroup.org/onlinepubs/9799919799/functions/regcomp.html).
When enabled, LF also supplies beginning and ending line boundaries. Without
it, a trailing LF is part of the subject and prevents `^a$` from matching
`a\n`. Utility record splitting and alternative line separators remain
separate application or managed policies.

## Initial evidence and acceptance

The [anchor corpus](POSIX-CONFORMANCE.md) contains 14 BRE cases. They cover
whole-subject anchors, empty subjects, ordinary middle anchors and operators,
bracket members, LF boundaries and the final-LF control. Each row specifies
the standard expectation and the existing GNU observation.

The first corpus uses ASCII in the C locale, with whole-match and numbered
capture spans. It does not establish full locale, Unicode, collation, capture
priority, malformed-pattern or backreference conformance. UTF-16 and source
byte coordinates, nonzero search starts, malformed encoding, cancellation
and work limits need separately identified managed-policy cases.

Before this contract can support a strict release, implement the public
surface and make it pass the POSIX column, expand the remaining grammar and
error matrix, decide BRE subexpression-anchor behavior, and state the supported
locale scope. Preserve the frozen extraction corpus alongside new tests.
