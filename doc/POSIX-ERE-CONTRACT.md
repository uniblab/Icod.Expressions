# Strict POSIX ERE contract

The strict provider exposes default-false `SuppressCaptures` for the
[`REG_NOSUB` result policy](POSIX-CAPTURE-RESULTS.md). Numbered results can be
omitted while whole-match data, compiled group counts and POSIX selection remain
available, including shortest and `Minimal` repetition behavior.

`Icod.Expressions.Ere.Provider` implements the strict ERE grammar with C as
the default. Select [C.UTF-8](POSIX-C-UTF8.md) or one of the four
[language profiles](LOCALE-PROFILES.md) at compile time.
The [provider guide](POSIX-PROVIDERS.md) describes its
API, rejection policies and qualification boundaries. The existing GNU Extended
provider retains its behavior. This contract remains the standards target.
The [consolidated matrix](POSIX-GNU-CONFORMANCE-MATRIX.md) records current
implementation status, accepted deviations and unsupported/deferred scope.

The language authority is [POSIX.1-2024 Issue 8, XBD chapter 9](https://pubs.opengroup.org/onlinepubs/9799919799/basedefs/V1_chap09.html),
especially sections 9.1, 9.2 and 9.4. The [BRE contract](POSIX-BRE-CONTRACT.md)
defines a different grammar. Gnulib's named `POSIX_EXTENDED` profile belongs
to GNU configuration and does not select this strict interface.

## Required behavior

| Area | Strict contract |
|---|---|
| Operators | Apply unescaped ERE grouping, alternation, plus, question mark, star and interval forms under 9.4, including Issue 8 shortest modifiers. Use the quoting rules of 9.4.3. |
| Selection and captures | Apply the whole-match and subexpression rules of 9.1. Verify numbered spans and distinguish participating empty captures from absent captures. |
| Backreferences | GNU Extended backreferences are an extension. A strict ERE contract cannot promise them as portable ERE syntax. |
| Brackets and locale | Apply the shared bracket rules, preserving C-locale ordinal range members under ASCII case closure, with explicit locale and collation scope. |
| Invalid syntax | Distinguish required errors from undefined or unspecified constructs. Record any additional rejection policy separately. |

The strict surface uses a 32,767 interval bound, compile-time locale selection
and the greedy capture ordering documented in [POSIX-CAPTURES.md](POSIX-CAPTURES.md).
Issue 8 shortest quantifiers and the ERE-only
`Minimal` option are implemented with the bounded qualification and explicit
mixed-nesting policy documented in [POSIX-SHORTEST.md](POSIX-SHORTEST.md).

## Context-independent anchors

Section 9.4.9 makes unescaped caret and dollar anchors wherever they occur
outside bracket expressions. The strict parser must retain that meaning
inside a sequence, group or alternative.

| Case | New POSIX provider result | Existing GNU provider result |
|---|---|---|
| `a^b` on `a^b` | No match | Literal whole match |
| `a$b` on `a$b` | No match | Literal whole match |
| `a^\|b` on `a^` | No match | Literal whole match |
| `a$\n^b` on `a\nb`, REG_NEWLINE enabled | Whole match | No match |

Dollar directly before an alternative, as in `a$|b`, already anchors in the
current GNU provider and is an agreement control.

The [corpus](../tests/Conformance/posix-anchors.jsonl) records these four
differences under `ere-context-independent-anchors`. Tests now check the new
provider against the POSIX column and the old provider against the GNU column.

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

The new provider passes all four anchor differences and the remaining corpus,
with additional grammar and diagnostic tests. The [capture corpus](POSIX-CAPTURES.md)
adds 37 ERE cases for greedy subpattern priority, chronological repetition,
empty versus absent captures and final-parent scope. The [mixed repetition
suite](POSIX-SHORTEST.md#mixed-repetitions) documents nested capture selection
and distinguishes portable expectations from managed policy. The
[grammar corpus](POSIX-GRAMMAR.md) now qualifies intervals, contextual closing
parentheses, quoting, alternation and explicit rejection policies. A passing GNU
characterization test remains evidence for the recorded GNU result. The POSIX column tests the new surface independently.

The [bracket corpus](POSIX-BRACKETS.md) adds matching, class, collating-symbol,
newline and diagnostic coverage. Native range-folding observations are recorded
separately from the required case-counterpart behavior.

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
exercise branch-local anchors, all six duplication forms with both `Minimal`
settings, and the shared bracket and capture rules.
