# C-locale grammar and error qualification

The strict BRE and ERE providers now have a separate
[127-fixture grammar corpus](../tests/Conformance/posix-grammar.jsonl).
These cases qualify existing behavior; no engine, public API or extraction
correction changes are required for this corpus.

| Classification | Cases | Meaning of the strict result |
|---|---:|---|
| `standard-required` | 63 | Required compile and matching behavior |
| `standard-invalid` | 6 | Invalid BRE references must produce a controlled error |
| `undefined` | 52 | The documented rejection policy, without a portable POSIX result claim |
| `managed-policy` | 6 | Rejection above the declared 32,767 interval bound |

The authorities are [Issue 8 XBD chapter 9](https://pubs.opengroup.org/onlinepubs/9799919799/basedefs/V1_chap09.html),
especially 9.1, 9.2, 9.3.2, 9.3.3, 9.3.6, 9.4.2, 9.4.3, 9.4.6, 9.4.7
and the grammar in 9.5. The distinction in 9.1 matters: a grammar violation
is not automatically a standard-required error. Additional rejection is a
library policy wherever the standard leaves behavior undefined.

## Qualified behavior

The corpus covers exact, bounded and open intervals, zero repetitions,
leading decimal zeros, grouped and backreference repetition, the portable
255 interval bound, and 256-byte patterns. Separate managed compile checks
exercise the declared 32,767 boundary, including open and zero-lower-bound
forms, without asking the native oracle to expand such large intervals.

BRE coverage includes bare operator characters, literal initial stars after
the optional initial caret and inside groups, repetition of a literal initial
star, empty references, opening-order numbering, the ninth reference and
the one-digit interpretation of `\10`. Ten capture groups are allowed;
`\10` still denotes reference one followed by literal zero. References to
missing, forward or still-open groups are diagnosed at their original escape.

ERE controls include contextual unmatched closing parentheses, alternation
precedence, grouped alternatives, escaped operators and required literal
`\}`. GNU ERE numeric references remain outside the strict grammar.
The [bracket corpus](POSIX-BRACKETS.md) separately qualifies BRE `\]` and
the implementation-defined choices for BRE `\+`, `\?` and `\|`.

The undefined cases record the existing rejection policies for malformed
intervals, adjacent duplications, empty expressions/groups/alternatives,
unbalanced groups, unsupported escapes and leading ERE duplication symbols.
BRE leading stars remain valid literals. Supported Issue 8 shortest ERE
modifiers retain their separate [qualification](POSIX-SHORTEST.md).

## Evidence and limits

Each fixture records one standards section, C locale, ASCII encoding,
case and newline flags, strict and GNU outcomes, diagnostic names and UTF-16
pattern offsets, an explicit policy where needed, and an independent glibc
observation. `[]` means a successful compile with no match; `null` means a
compile failure. The policy-selected `posix` column on undefined rows does
not prescribe that result to another conforming implementation.

All 127 fixtures pass against the merged baseline's strict providers. The
GNU column records 24 differences; native glibc observations record 22.
Every difference concerns undefined syntax and names its rejection policy.
All 63 required and six standard-invalid cases agree in this bounded set.
The Linux oracle verifies every native observation and records its glibc
version. A native result never establishes the standard expectation.

The 273 managed outcomes comprise 254 strict/GNU fixture results, two
independent interval checks over 196 bound/subject combinations, an independent
backreference check over all 127 binary subjects through length six, two
boundary compile checks, two managed UTF-16 diagnostic checks and twelve
fixture validation cases. Successful matching checks strings, prepared strings,
raw bytes, UTF-8 and prepared bytes, including async APIs. Non-ASCII diagnostic
tests establish managed offsets only. CI requires all 10,120 suite outcomes
on each runtime.

The [malformed-pattern matrix](POSIX-DIAGNOSTICS.md) broadens this evidence with
189 classified cases, named native errors, compile-flag invariance and managed
diagnostic precedence. It retains every expectation in this earlier corpus.

The original 35-source manifest, 214 frozen GNU tests, 44-case extraction
fixture and historical API snapshot remain pinned. Current API and source
gates remain required, with ten reviewed source corrections. This corpus does not qualify non-C locales, multi-character
collating elements, mixed shortest/greedy nesting, every possible malformed
pattern or unbounded execution resources. Those limits remain separate from
the specified C-locale grammar cases.
