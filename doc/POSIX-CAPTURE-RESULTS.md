# Strict POSIX capture-result policy

`PosixRegularExpressionOptions.SuppressCaptures` exposes the result policy
corresponding to `REG_NOSUB` for both strict BRE and ERE. It defaults to false.

```csharp
var expression = Icod.Expressions.Bre.Provider.Default.Compile(@"\(ab\)\1", new() {
    SuppressCaptures = true
}).Expression!;
var result = expression.Match("zabab");
// CaptureCount == 1; whole match at 1 with value "abab"; Captures.Count == 0.
```

Suppression omits numbered result captures. Compiled `CaptureCount` still
reports the number of groups, including on a successful search with no match.
Whole-match index, length and original source value remain available through
string, raw-byte, prepared and async APIs. The ordinary default still returns
all capture slots, including absent and empty captures.

Groups retain their syntax and internal matching state. BRE references,
POSIX subpattern selection, repeated-group scopes, shortest ERE forms and
`Minimal` continue to work. The option does not bypass history decoration,
change search order or alter finite work charging. GNU-only syntax remains
rejected. Case folding, LF sensitivity, execution boundary flags and search
offsets compose with the option. Cancellation and diagnostics are preserved.

## Native interface and portable qualification

The authority is [Issue 8 regcomp/regexec](https://pubs.opengroup.org/onlinepubs/9799919799/functions/regcomp.html).
With native `REG_NOSUB`, `regexec` ignores `nmatch` and `pmatch`, including
register zero; `re_nsub` is not required to be initialized. The managed match
object intentionally retains whole-match data and compiled group metadata.
This is a result-interface mapping, not a claim that native `regexec` returns
whole spans under `REG_NOSUB`.

The [portable C oracle](../tools/PosixConformance/capture-results-oracle.c)
compiles an ordinary expression first, reading only its defined `re_nsub` and
obtaining its spans. For suppressed rows it also compiles the same pattern
with `REG_NOSUB`, checks matching success/no-match agrees and verifies every
sentinel register remains untouched. Whole spans come from the ordinary
mirror, never from ignored `REG_NOSUB` registers. No GNU regex API or native
internal structure field is used. Ordinary rows compare every returned slot.

The [runner](../tools/PosixConformance/run-capture-results.sh) requires all
104 observations from the [paired corpus](../tests/Conformance/posix-capture-results.jsonl).
The Linux native qualification and both macOS shortest-qualification jobs
invoke it. Fifty-two suppressed observations exercise successful and no-match
searches. The corpus covers BRE/ERE groups, offsets, absent/empty/nested/
repeated groups, intervals, literal prefixes, ninth/tenth groups, no-group
patterns, case folding, LF boundaries, execution flags and BRE references.
Known ambiguous native subpattern-selection differences remain in the existing
capture corpus. This corpus separately records two macOS observations for
the case-insensitive BRE reference `\(ab\)\1` on `abAB`: native matching reports
no match, with suppression both off and on. The required POSIX/managed match
is preserved in its own column. Linux agrees with all 104 standard outcomes;
macOS has 102 agreements and these two classified differences. Native truth
and untouched-register checks remain required for every suppressed row.

## Managed evidence and preservation

The [complete-span qualification](../tests/Conformance/CompleteSpanCaptureTests.cs)
records strict BRE expectations independently of GNU register selection. For
`^\(\(a*b*\)\{2,\}\2\)$` on `baba`, strict BRE requires no match. The
last repetition's empty capture cannot consume the remaining input through its
backreference before the final anchor. Unanchored forms can instead select a
shorter strict match. The sixteen shared fixtures give strict POSIX its own
literal expected spans, including empty and absent captures, rather than
deriving expected results from native Gnulib or managed GNU. Every managed
capture is checked against its exact source slice. The
[GNU result policy](GNU-CAPTURE-RESULTS.md#complete-span-normalization) records
the separate GNU interpretation and native raw-register observations.

The 326 additional outcomes include all 104 paired observations, all 49
existing POSIX capture fixtures with suppression enabled, and all 141 shortest
fixtures with their standard-required or managed-policy classification
preserved. Every successful compilation checks original capture metadata;
whole spans are checked across ordinary/prepared strings and raw/prepared
bytes, synchronous and asynchronous entry points.

Other checks cover defaults and immutable copies, original UTF-16/UTF-8
coordinates and values, search offsets and boundary flags, concurrency,
cancellation, unchanged errors and eighteen malformed-fixture mutations,
including unclassified or invalid native differences.
Finite-budget comparisons check every limit from 1 through 128, require both
failure and success, and preserve internal selection charging. Independent
BRE reference checks enumerate all 127 binary subjects through length six at
every offset, with and without a required start match.
See the [current test requirements](../tests/README.md#current-test-requirements).

Only the strict options record and its compiler mapping change in production.
The shared materializers already avoid public capture arrays, objects and
value materialization under suppression, as covered by the
[GNU allocation regressions](GNU-CAPTURE-RESULTS.md). Internal captures remain
allocated and tracked. Both changed files are outside the original 35-source
extraction manifest. Historical source/API records, 214 frozen tests,
exact extraction parity and pinned GNU qualification are unchanged. The
current API snapshot and fresh package consumers cover the strict option.

This closes the missing strict `REG_NOSUB` result surface.
See [locale matching](LOCALE-MATCHING.md) for captures spanning multi-scalar
elements and [locale profiles](LOCALE-PROFILES.md) for simple case mapping.
The [C-locale checks](POSIX-C-LOCALE.md) extend grammar and error coverage.
