# Strict POSIX BRE contract

The strict provider exposes default-false `SuppressCaptures` for the
[`REG_NOSUB` result policy](POSIX-CAPTURE-RESULTS.md). Numbered results can be
omitted while whole-match data, compiled group counts and BRE references remain
available. Internal group tracking and POSIX selection are preserved.

`Icod.Expressions.Bre.Provider` implements the strict BRE grammar with C as
the default. Select [C.UTF-8](POSIX-C-UTF8.md) or one of the four
[language profiles](LOCALE-PROFILES.md) at compile time.
See the [provider guide](POSIX-PROVIDERS.md) for the
public API, rejection policies and qualification boundaries. The GNU providers
retain their separate profiles. This contract remains the standards target.
The [consolidated matrix](POSIX-GNU-CONFORMANCE-MATRIX.md) records current
implementation status, accepted deviations and unsupported/deferred scope.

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

GNU word escapes remain extensions. Issue 8 makes BRE escaped plus, question
mark and alternation implementation-defined. The strict provider selects
literal meanings for all three. The GNU API keeps its operator meanings.
The explicitly required literal `\]` is supported. See the
[bracket and quoting contract](POSIX-BRACKETS.md).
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
implementation choice. The initial provider enables it, with a dedicated
escaped-group fixture. The shared anchor corpus avoids depending on it.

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

The new provider passes the POSIX column. The [capture corpus](POSIX-CAPTURES.md)
adds 12 BRE cases for subexpression priority, required empty repetitions,
scoped repeated captures and backreferences. It also tests managed source
coordinates and operational controls. The [grammar corpus](POSIX-GRAMMAR.md)
qualifies intervals, literal initial stars, reference numbering and invalid
reference errors, with undefined syntax classified separately. The bracket
corpus now covers C-locale lists, ranges, case closure, classes and classified diagnostics.
Preserve the frozen extraction corpus
alongside new tests.

The [case-folding qualification](POSIX-CASE-FOLDING.md) checks paired sensitive
and insensitive C-locale cases, preserving original source text and coordinates.
BRE references and ERE capture priority have separate strict, GNU and native
expectations. C and C.UTF-8 retain scalar-order collation. The four language
profiles support [multi-scalar collating elements](LOCALE-MATCHING.md) and
[separate selection tests](LOCALE-QUALIFICATION.md). None of these profiles
performs normalization or multi-character case expansion.

The [malformed-pattern and diagnostic matrix](POSIX-DIAGNOSTICS.md) expands
error qualification with required-invalid, undefined, unspecified and managed
policies kept distinct. It checks original UTF-16 positions, compile flags,
source validation and managed diagnostic precedence. The [C-locale checks](POSIX-C-LOCALE.md)
exercise all nine reference digits at each closing boundary, every non-NUL
ASCII reference pair, and the shared bracket and capture rules.
