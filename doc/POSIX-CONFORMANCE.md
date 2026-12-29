# POSIX anchor corpus

This guide describes the original anchor corpus and its subsequent checks.
The [POSIX/GNU conformance matrix](POSIX-GNU-CONFORMANCE-MATRIX.md) is the
current overall feature, deviation and qualification status record.

The [BRE](POSIX-BRE-CONTRACT.md) and [ERE](POSIX-ERE-CONTRACT.md) contracts
start with 40 anchor cases in
`tests/Conformance/posix-anchors.jsonl`. There are 14 BRE and 26 ERE cases,
with 36 matching observations and four recorded GNU differences.

## Fixture fields

Each JSONL row identifies its dialect, classification and standards sections.
It explicitly records C locale, ASCII encoding, search start zero and whether
REG_NEWLINE semantics are enabled. The two expected result columns are
`posix` and `gnu`.

A result is an array of half-open spans, starting with the whole match and
then captures in group order. An empty array means no match. `[0,0]` is a
participating empty capture, while `[-1,-1]` is a nonparticipating group.
ASCII makes the byte and UTF-16 offsets identical in this first corpus.

All 40 rows are classified `standard-required`. Future additions must
identify standard-invalid, undefined/unspecified, GNU-defined and managed-policy
cases explicitly, with suitable expectation forms. An unspecified case must
not be assigned a single portable answer because one native library returns it.

The four differences are the ERE middle caret and dollar, caret before an
alternative, and anchors inside a sequence containing LF. Dollar immediately
before an alternative already anchors in the current GNU provider.
They share `ere-context-independent-anchors` as the recorded legacy-provider
difference. Canonical GNU profiles select their own explicit anchor policy.
BRE middle anchors, escaped ERE anchors and literal bracket members
provide controls.

## Executable checks

The managed suite runs every row against both the new POSIX provider and the
existing GNU provider using
ordinary strings, prepared strings, raw bytes, UTF-8 and prepared bytes.
It verifies each provider's own result column. CI requires 80 anchor outcomes
on each .NET runtime, plus 49 provider grammar and operational cases.
The separate [capture corpus](POSIX-CAPTURES.md) requires another 114 outcomes,
including GNU compatibility and managed operational tests.
The [shortest repetition corpus](POSIX-SHORTEST.md) supplies 168 outcomes
and 16 additional checks cover mixed nesting. Both macOS architectures
compare 57 selected cases with the system implementation.
The [bracket and quoting corpus](POSIX-BRACKETS.md) adds 327 outcomes over 135
classified fixtures. Its native comparison records 20 separate differences.
The [grammar and error corpus](POSIX-GRAMMAR.md) adds 273 outcomes over 127
fixtures, with required errors separated from undefined syntax and bound policy.
The [malformed-pattern and diagnostic matrix](POSIX-DIAGNOSTICS.md) adds 447
outcomes over 189 cases, including 131 independently named native errors.
The [work-limit suite](POSIX-WORK-LIMITS.md) adds 34 managed-policy outcomes
for finite search budgets across the ordinary and prepared APIs.
The [execution corpus](POSIX-EXECUTION.md) adds 285 outcomes over 128 native
flag fixtures for `REG_NOTBOL`, `REG_NOTEOL` and internal LF boundaries.

The [case-folding corpus](POSIX-CASE-FOLDING.md) adds 279 outcomes over 98
paired fixtures for literals, positive brackets, captures and BRE references.
Its native comparison records 93 agreements and five separate differences.
The [locale checks](POSIX-CASE-FOLDING.md#supported-locale-boundary) also verify
9,728 raw high-byte observations against glibc, separately from ASCII fixtures.
The [C.UTF-8 profile](POSIX-C-UTF8.md) adds 100 native whole-match observations
and [26 capture and backreference observations](POSIX-C-UTF8.md#numbered-captures-and-backreferences).
The Linux runner needs the `C.UTF-8` locale installed.

On Linux/glibc, run the independent native comparison from the repository root.

```sh
sh tools/PosixConformance/run.sh
```

The runner compiles a small C program against the host's real `regex_t`,
`regmatch_t`, REG_EXTENDED and REG_NEWLINE declarations. It uses `regcomp`
and `regexec` in C for the original corpora and in C.UTF-8 for the separate
locale cases. It compares the anchor POSIX column and reports
the glibc version, case identities and result count. It requires a C compiler
and the .NET 10 SDK. Native behavior is an independent observation of this
bounded corpus, with the host version recorded on every run. The runner does
not pin a particular glibc release or certify the implementation against
the entire standard. For capture fixtures it verifies the separate glibc
observation column. It reports 33 standard agreements and 16 native differences
without treating native differences as the POSIX expectation. Bracket and
quoting observations have an independent column for the same reason.

Standards references use POSIX.1-2024 Issue 8 chapter 9 and the
`regcomp` interface. The [original semantic audit](https://github.com/uniblab/Icod.CommandFramework/blob/456f543f40a75503af250e0eb4efbdd845e62c56/doc/Icod.Expressions-A01-POSIX-Semantic-Audit.md)
already records the middle-anchor rule and the initial known differences.
The corpus extends those records with executable branch and newline cases.

The old 15-case glibc supplement remains an extraction record. This new
corpus lives outside the frozen test directory. The initial providers add
reviewed parser, diagnostic-enum and matcher corrections. The bounded
[grammar qualification](POSIX-GRAMMAR.md) now covers intervals, references
and contextual syntax. The separate diagnostic matrix broadens malformed-pattern
evidence without changing the engine. The [mixed repetition cases](POSIX-SHORTEST.md#mixed-repetitions)
distinguish portable outcomes from managed choices. The [generated C-locale checks](POSIX-C-LOCALE.md)
extend grammar coverage and provide a separate release enumeration of ASCII
sets and two-group captures. See the [provider guide](POSIX-PROVIDERS.md)
for the boundary between C-locale and wider managed behavior.
