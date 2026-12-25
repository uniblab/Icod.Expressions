# C-locale brackets and BRE quoting

The strict providers evaluate range endpoints in C-locale ordinal order, then
extend membership to ASCII case counterparts when `IgnoreCase` is enabled.
This preserves punctuation between the uppercase and lowercase letter blocks.
`[A-z]` continues to match `_`, and `[Z-a]` remains a valid range, including
`_` and its letter members' counterparts. Negated lists invert the resulting
set. The GNU providers retain their existing folded-endpoint behavior.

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

## Evidence

The [corpus](../tests/Conformance/posix-brackets.jsonl) contains 135 ASCII
C-locale fixtures. There are 101 required matching cases, 16 standard-invalid
cases, eight implementation-defined quoting cases and ten managed-policy
cases. Every row records dialect, ignore-case and newline flags, the strict
expectation, GNU observation and separate glibc observation.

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

The 288 managed bracket outcomes include 270 corpus results, the three
regressions that fail on the merged baseline, exhaustive positive-set case
closure over all 127 non-NUL ASCII characters for eight patterns in each
dialect, diagnostics, UTF-16/UTF-8 coordinates, work limits, cancellation,
concurrency and fixture validation. The full suite requires 1,448 passing
outcomes on each runtime. Package-only consumers exercise the range and quoting
fixes. The current API and original-member preservation gates remain required.

The original 35-source manifest, 214 frozen GNU tests and 44-case fixture stay
pinned. The parser's existing correction entry is updated. There are currently eight
reviewed corrections and 27 unchanged original source blobs. The new range
term is internal and is used only by the strict providers.

## Scope and authority

The language authority is [Issue 8 XBD 9.3.2 and 9.3.5](https://pubs.opengroup.org/onlinepubs/9799919799/basedefs/V1_chap09.html),
with ERE brackets sharing the rules through 9.4.5. The case-counterpart
requirement is in [XBD 4.1](https://pubs.opengroup.org/onlinepubs/9799919799/basedefs/V1_chap04.html#tag_04_01).
The choice to reject empty/reversed ranges is a documented policy where the
standard permits rejection or an empty set. Unsupported multi-scalar collating
elements and unspecified range endpoints are separately classified policies.
This bounded corpus does not establish other locales, general collation,
mixed-nesting semantics or the entire syntax/error matrix. Non-ASCII tests
verify managed source coordinates only.
