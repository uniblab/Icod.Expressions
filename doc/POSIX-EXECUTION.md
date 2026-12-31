# POSIX execution boundary flags

`RegularExpressionMatchOptions` and `RegularExpressionByteMatchOptions` now
provide `NotBeginningOfLine` and `NotEndOfLine`. They default to false and
apply to one search, including prepared and async calls. The strict and GNU
providers share these controls.

These flags also compose with strict-provider `SuppressCaptures`; suppression
does not change anchor boundaries or search positioning. See the
[capture-result contract](POSIX-CAPTURE-RESULTS.md).

| Option | POSIX counterpart | Effect |
|---|---|---|
| `NotBeginningOfLine` | `REG_NOTBOL` | `^` cannot match the start of the supplied subject |
| `NotEndOfLine` | `REG_NOTEOL` | `$` cannot match the end of the supplied subject |

With `NewLineSensitive`, `^` still recognizes the position after LF and `$`
still recognizes the position before LF, regardless of these flags. The flags
do not disable internal line boundaries. Empty subjects have both outer
boundaries, so either flag can prevent `^$` from matching the empty string.

```csharp
var provider = Icod.Expressions.Ere.Provider.Default;
var expression = provider.Compile("^a$").Expression!;
var result = expression.Match("a", new() { NotBeginningOfLine = true });
// Successful search with no match.
```

The authority is the [Issue 8 regexec interface](https://pubs.opengroup.org/onlinepubs/9799919799/functions/regcomp.html),
including its interaction with `REG_NEWLINE`. These are execution controls;
compiling a pattern does not bind the flags to subsequent searches.

## Source and search semantics

The subject is the complete string or byte memory supplied to matching, or the
snapshot supplied to preparation. `StartIndex`, `StartByteOffset` and
`RequireMatchAtStart` select attempted positions within that subject. They do
not create a new subject or supply the context preceding a sliced buffer.
Callers can set the flags when an externally supplied buffer boundary should
not count as a line boundary.

Flags flow into a fresh match context. A prefix retry retains them, and they
do not persist between calls or change prepared input. GNU whole-subject
assertions and word assertions retain their meanings. GNU custom line
separators retain their internal-boundary behavior. Plain literals and quoted
anchor characters are unaffected.

Offsets remain UTF-16 indices for strings and authoritative source-byte offsets
for byte input. Existing invalid-offset diagnostics, cancellation and finite
work budgets continue to apply. These positioning and operational cases are
managed policy, separate from the portable C-locale observations.

## Qualification and preservation

The [execution corpus](../tests/Conformance/posix-execution.jsonl) contains 128
ASCII C-locale fixtures classified `standard-required`. It checks both dialects
under all four flag combinations, including whole subjects, empty subjects,
internal LF boundaries, disabled newline sensitivity, captures, literal anchors
and prefix retries. Strict and GNU providers each check every row through
ordinary and prepared strings, raw bytes, UTF-8 and prepared bytes, including
async matching.

The Linux oracle passes real `REG_NOTBOL` and `REG_NOTEOL` constants to the
host's `regexec`. All 128 cases agree with the manually specified expectations
on the initial glibc 2.41 run. Existing oracle invocations retain their meaning,
and CI records the host version and rejects changed observations.

The 285 managed outcomes include the 256 corpus results, four boundary
regressions, default-value controls, GNU subject/word and custom-separator
controls, nonzero and Unicode offsets, concurrency, cancellation, limits,
diagnostics and malformed-fixture checks.
See the [current test requirements](../tests/README.md#current-test-requirements).
Fresh package consumers exercise boundary suppression and
internal-line matching with both flags enabled.

The current API snapshot adds four properties across the two option records.
The historical API snapshot, original 35-source manifest, 214 frozen GNU tests
and 44-case fixture stay pinned. The
[source ledger](Icod.Expressions-Source-Corrections.json) records the matcher,
options and [input-decoding changes](INPUT-DECODING.md).
Default-false flags preserve the frozen
results and original public members. This bounded execution corpus does not
settle non-C locales or general collation. The [mixed repetition checks](POSIX-SHORTEST.md#mixed-repetitions)
also exercise line flags, start offsets and anchored searches.

The [generated anchor-search matrix](ANCHOR-SEARCH-QUALIFICATION.md) extends
these checks to every start under every flag pair, all thirteen canonical
GNU profiles, strict C/C.UTF-8 source coordinates and managed custom separators.
It adds 469 managed outcomes and 605,696 pinned GNU observations.
