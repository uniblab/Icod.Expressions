# C-locale brackets and BRE quoting

In the default C locale, the strict providers evaluate range endpoints in ordinal order, then
extend membership to ASCII case counterparts when `IgnoreCase` is enabled.
This preserves punctuation between the uppercase and lowercase letter blocks.
`[A-z]` continues to match `_`, and `[Z-a]` remains a valid range, including
`_` and its letter members' counterparts. Negated lists invert the resulting
set. The optional [C.UTF-8 profile](POSIX-C-UTF8.md) extends each range
using all single-scalar case counterparts. The GNU providers retain their existing folded-endpoint behavior.

| Pattern and input | Strict behavior with IgnoreCase |
|---|---|
| `[A-z]` on `_` | Match |
| `[Z-a]` on `_` or `z` | Match |
| `[[.Z.]-[.a.]]` on `_` | Match |
| `[^A-z]` on `_` | No match |
| `[a-Z]` | Controlled `InvalidRange` under the empty-range rejection policy |

Issue 8 explicitly permits BRE `\]` as a literal closing bracket. It also
makes the meanings of BRE `\+`, `\?` and `\|` implementation-defined. The
strict provider chooses literal meanings consistently, including after an
ordinary atom. Thus `a\+` matches `a+`. Bare BRE plus, question mark and bar
also remain literal. The GNU Basic provider keeps its operator profile.
`Minimal` remains ERE-only and does not change these BRE choices.

Backslash inside a POSIX bracket is an ordinary list member. Existing behavior
is retained, including the range in `[\-a]` and the two-character pattern
formed by `[\]]`. Literal leading closing brackets and edge hyphens, all 12
standard character classes, one-character collating symbols and equivalence
classes remain covered. GNU word/space escapes remain outside the strict API.
The [bracket-domain extension](BRACKET-DOMAIN-QUALIFICATION.md) adds every raw
byte and selected Unicode case families, with independent strict and GNU
profile expectations for quoting and range construction.
The [collating-name extension](COLLATING-NAME-QUALIFICATION.md) adds the named
symbol/equivalence delimiters, scalar range endpoints and source-coordinate checks.

## Evidence

The [corpus](../tests/Conformance/posix-brackets.jsonl) contains 135 ASCII
C-locale fixtures. Every row records dialect, ignore-case and newline flags,
standards sections, a `policy` field, the strict result, GNU observation and
separate glibc observation.

| Classification | Cases | Meaning of the strict result |
|---|---:|---|
| `standard-required` | 101 | Required matching behavior, with a null policy |
| `standard-invalid` | 2 | Required rejection of `[[.ab.]]` in the C locale, with a null policy |
| `undefined` | 18 | The library's explicit rejection policy for syntax without a portable result |
| `unspecified` | 6 | The library's explicit rejection policy where the standard leaves a choice |
| `implementation-defined` | 8 | The documented BRE literal-escape choice |

### Required errors and selected rejection policies

[XBD 9.1](https://pubs.opengroup.org/onlinepubs/9799919799/basedefs/V1_chap09.html#tag_09_01_07)
reserves required rejection for constructs explicitly described as invalid.
A grammar violation alone has undefined results. The error names listed by
`regcomp` describe diagnostics without converting every malformed pattern
into a required error.

| Patterns in both dialects | Classification | Policy and authority |
|---|---|---|
| `[`, `[]`, `[^]`, `[[:digit:]`, `[[.a]]`, `[[=a]]` | `undefined` | `reject-malformed-bracket` under 9.1, 9.3.3 or 9.4.3, and 9.3.5 |
| `[[:missing:]]`, `[[::]]` | `undefined` | `reject-character-class` under 9.1 and 9.3.5 |
| `[a-[:digit:]]` | `undefined` | `reject-class-range-endpoint` under 9.1 and 9.3.5 |
| `[z-a]`, `[a-Z]` | `unspecified` | `reject-empty-range` under 9.3.5 |
| `[[=a=]-b]` | `unspecified` | `reject-equivalence-range-endpoint` under 9.3.5 |
| `[[.ab.]]` | `standard-invalid` | 9.3.5 requires rejection because `ab` is absent from C-locale collating elements |

The first `]` in a list is literal, including after an initial caret. Thus
`[]` and `[^]` are unterminated lists. Unknown and empty class names violate
the class syntax without an explicit invalid designation in 9.3.5. A class
range endpoint also violates the syntax, while an equivalence-class endpoint
has explicitly unspecified results. Reversed ranges may be rejected or
accepted as empty sets. This library selects rejection for each of these cases.

The [C-locale collation definition](https://pubs.opengroup.org/onlinepubs/9799919799/basedefs/V1_chap07.html#tag_07_03_02_06)
excludes multi-character collating elements. Section 9.3.5 explicitly makes
a symbol absent from the current locale invalid. Both strict providers
therefore must reject `[[.ab.]]` in C. The particular managed diagnostic,
`UnsupportedCollatingElement`, remains a library choice. With a
[language profile](LOCALE-PROFILES.md), the declared elements of that
profile apply. For example, `[[.ch.]]` matches both letters together in
`cs_CZ.UTF-8`.

BRE `\+`, `\?` and `\|` use `bre-literal-escape-choice` as their policy.
All `undefined`, `unspecified` and `implementation-defined` rows require a
named policy. The `posix` column on these rows records that policy's result.
The corpus reader checks its classification, diagnostic and standards sections
together. Missing policies, incompatible policies and unclassified differences
fail validation. Both standards-required categories require a null policy.

An outcome array starts with the whole span and then captures. `[]` means a
successful compile with no match. `null` means a compile failure, with a named
managed diagnostic and original UTF-16 position. The native column checks
compile failure without prescribing a libc-specific error code or message.
Both managed providers exercise strings, prepared strings, raw bytes, UTF-8,
prepared bytes and async matching where compilation succeeds.

The Linux C oracle verifies 135 observations. It records 115 agreements and
20 differences, initially observed on glibc 2.41. Twelve concern required
case-closure behavior. The remaining eight reflect empty-range policy or
implementation-defined quoting choices. A native observation never replaces
the strict expectation. CI records the host version and rejects unclassified
changes. Existing anchor, capture and shortest native checks remain in place.

The 327 managed bracket outcomes include 270 corpus results, the three
original range/quoting regressions, exhaustive positive-set case
closure over all 127 non-NUL ASCII characters for eight patterns in each
dialect, diagnostics, UTF-16/UTF-8 coordinates, work limits, cancellation,
concurrency and fixture validation. The 39 additional outcomes check 13
corrected classification families across both dialects and 26 malformed or
inconsistent evidence cases. All 13 classification checks fail against the
previous fixture metadata.
See the [current test requirements](../tests/README.md#current-test-requirements).
Package-only consumers exercise the range and quoting
fixes. The current API and original-member preservation gates remain required.

The original 35-source manifest, 214 frozen GNU tests and 44-case fixture stay
pinned. The parser's existing correction entry is updated. The range
term is internal and is used only by the strict providers. The classification
correction changes fixture metadata, its validator, tests and documentation.
All 135 fixture identities, inputs, options, diagnostics, spans and native
observations retain their previous values. No matcher or public API changes
are needed.

## Scope and authority

The language authority is [Issue 8 XBD 9.3.2 and 9.3.5](https://pubs.opengroup.org/onlinepubs/9799919799/basedefs/V1_chap09.html),
with ERE brackets sharing the rules through 9.4.5. The case-counterpart
requirement is in [XBD 4.1](https://pubs.opengroup.org/onlinepubs/9799919799/basedefs/V1_chap04.html#tag_04_01).
The choice to reject empty/reversed ranges is a documented policy where the
standard permits rejection or an empty set. Required invalid collating-symbol
errors, undefined malformed syntax and unspecified range endpoints have
separate classifications and authorities.
This bounded corpus does not establish other locales, general collation,
mixed-nesting semantics or the entire syntax/error matrix. Non-ASCII tests
verify managed source coordinates only.
