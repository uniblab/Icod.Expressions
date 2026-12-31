# GNU capture-result policy

`RegularExpressionOptions.SuppressCaptures` supplies the managed submatch-result
policy corresponding to GNU `RE_NO_SUB`. It defaults to false for Basic,
Extended and Emacs providers and all compatibility presets. When enabled,
successful matches have an empty `Captures` collection. Whole-match index,
length and original value remain available, and compiled `CaptureCount` still
reports the number of parenthesized subexpressions in the pattern.

```csharp
var expression = GnuExtendedRegularExpressionProvider.Default.Compile(@"(a)\1", new() {
    SuppressCaptures = true
}).Expression!;
var result = expression.Match("aa");
// CaptureCount == 1; whole value == "aa"; returned Captures.Count == 0.
```

Groups still participate in matching and numeric references. Suppression does
not rewrite groups as non-capturing syntax, disable references or relax their
diagnostics. It retains whole-match selection, including GNU ordering, repeated
captures needed internally, empty matches and successful no-match results.
All other syntax controls, case comparison, separators and execution boundary
flags continue to compose independently. The strict providers expose their own
default-false `PosixRegularExpressionOptions.SuppressCaptures`, with the
[POSIX result contract](POSIX-CAPTURE-RESULTS.md). Both provider families return
captures by default.

## Managed and native contracts

### Complete-span normalization

Engine-produced GNU captures use complete half-open source spans. A successful
capture has nonnegative bounds, a length within the selected whole match and
a value equal to that exact source slice. String coordinates are UTF-16 code
units. Byte coordinates and values refer to the original input bytes. A
participating empty capture uses `[p,p)` with `Success == true`. A
nonparticipating capture uses index `-1`, length zero and `Success == false`,
with a null string value or empty byte memory.

An enclosing group that is already open when an interval register cycle is
selected closes with its complete source span. Inner participating groups use
the selected managed register path's complete spans. This is the intended GNU
managed result policy. It does not infer a span by clamping or filling missing
native endpoints. Later groups retain their independently selected reported
participation, even when structural captures remain available to a backreference.

For `^\(\(a*b*\)\{2,\}\2\)$` on `baba`, the independently recorded results are

| Interface | Whole match | Group 1 | Group 2 |
| --- | --- | --- | --- |
| Strict managed BRE | No match | — | — |
| Managed GNU PosixBasic | `[0,4)` | `[0,4)` (`baba`) | `[1,3)` (`ab`) |
| Pinned Gnulib raw registers | `[0,4)` | `(0,-1)` | `(0,-1)` |

Strict BRE requires the last repeated group's empty capture for this attempted
whole span. Its empty backreference cannot consume the remaining input before
`$`. GNU interval/backreference selection accepts the whole match. Gnulib's
incomplete register pairs describe its raw interface and cannot serve as valid
managed captures. At a nonzero search start the pinned raw pairs can also be
reversed, such as `(1,0)`. These observations are intentional compatibility
boundaries, separate from differences in whole-match acceptance or later-group
participation.

The [complete-span fixtures](../tests/Gnu/GnuCompleteSpanCases.cs) contain sixteen
manually specified rows with separate strict POSIX, managed GNU, raw Gnulib and
native-suppression expectations. The [managed qualification](../tests/Conformance/CompleteSpanCaptureTests.cs)
checks each provider against its own expectations through ordinary/prepared,
synchronous/asynchronous, string/raw-byte/UTF-8 paths, with capture suppression
off and on. Nested enclosing groups, subsequent references, later groups,
empty and absent captures, case folding, nonzero starts and no-match controls
keep their own expected outcomes. Two further tests check supplementary-scalar
UTF-16/UTF-8 coordinates and exact source values for each provider.

The profile runner verifies all 32 raw native observations without repairing
their bounds and separately checks the two managed contracts. These rows are
kept outside the native-equals-managed parity corpora. Qualification is bounded
to the listed cases and pinned revision, rather than a claim of exhaustive
capture equivalence.

The [repeated-group searches](GNU-PROFILE-CAPTURES.md#repeated-group-searches)
also expose incomplete registers in nested loops. For `(a*)*\1` on `aaa`,
both engines match `[0,3)`. Pinned Gnulib reports `(0,-1)` for group 1.
The managed path captures the second `a` at `[1,2)` and uses it to match the
third. For `((a?)(b?))*\1` on `ab`, the managed path reports three
participating empty captures at zero. The native second group lacks an end.
The [fixtures](../tests/Gnu/GnuIncompleteRegisterCases.cs) keep both arrays
for every affected input, including inner groups whose participation differs.

The managed API returns match objects, so it preserves whole-match data and
suppresses only numbered submatch results. Native POSIX `regexec` with no-sub
set ignores its entire match-register array, including register zero. These
are different result interfaces. GNU `re_search` and `re_match` can still
return start and length with `no_sub` set, while withholding capture registers.
The native qualification uses those entry points without clearing the flag.

For `\(a*\)\{2\}\1` on `aaa`, pinned Gnulib finds no match with registers
and an empty match at offset zero with `RE_NO_SUB`. Managed suppression
returns no match in both modes. The native runner records both observations
in the [repeated-capture cases](GNU-BACKREFERENCE-CONTROL.md#backreferences-to-repeated-captures).

The [oracle](../tools/GnuNewlineConformance/oracle.c) compiles with `RE_NO_SUB`,
asserts the resulting `no_sub` field, fills every register with sentinels,
and verifies that `regexec` leaves all registers untouched on both success
and no-match. It checks agreement with `re_search` and obtains the whole
length from `re_match`. This validates match existence and whole spans under
native suppression without presenting native `regexec` as a managed match API.
Normal rows continue to obtain full registers through `regexec`.

## Implementation and preservation

Ordinary and prepared string/byte materializers omit capture arrays, capture
objects and their value slices/copies when suppression is enabled. The existing
whole-match ownership and source-coordinate paths stay in place. Internal
capture state, search, selection, prefix acceleration and work counters are
unchanged. Matching still tracks captures, including unreferenced groups, to
preserve backreferences, ordering and exact finite-budget behavior. This is
result-allocation suppression, not an existence-only matcher optimization.

The public API snapshot gains one property. The source ledger tracks the options and
[shared result conversion](SHARED-ENGINE.md). The historical API, 35-source
manifest, 214 frozen cases, exact 44-case extraction fixture and frozen native
runner stay pinned. Fresh package consumers verify metadata, backreferences,
whole values and empty result captures through string and prepared-byte APIs.

## Evidence and bounds

The [cross-profile capture suite](GNU-PROFILE-CAPTURES.md) extends the repeated
capture and complete-span cases to GNU ERE and every applicable canonical
profile, with independent native registers and managed captures. It also
qualifies the literal syntax of configurations that disable these features.

The [corpus](../tests/Gnu/capture-results.jsonl) contains 216 manually specified
ASCII C-locale observations: thirty-six scenarios through all three providers
with suppression off and on. It covers no-group patterns, adjacent/nested/
optional/empty/repeated groups, GNU capture ordering, ninth/tenth groups,
backreferences including empty/absent captures, intervals, prefix retries,
line boundaries, other syntax controls and preserved errors. Twenty-four rows
remain compile errors. `expected: null` denotes an error with a diagnostic and
original offset; `expected: []` denotes successful no-match. Other rows carry
half-open spans: whole plus every capture normally, whole only when suppressed.
Each successful compilation also checks the unchanged compiled capture count.
Fixture IDs remain distinct in xUnit/TRX output; malformed capture counts and
result shapes are rejected by the reader.

The 262 new outcomes include three regressions that fail before materialization
is changed, defaults/copies, independent enumeration over all 127 binary subjects
through length six at every search offset with both anchored-start modes,
supplementary-scalar and UTF-8 source data, cancellation, diagnostics, concurrent
reuse, strict-provider controls and twenty-two malformed-fixture checks.
Finite-budget tests compare suppression off/on at every limit from 1 through
64 and require both failing and successful limits. Four-path allocation
regressions require at least 3 KiB saved per 128-capture match after warmup.
See the [current test requirements](../tests/README.md#current-test-requirements).

The [runner](../tools/GnuNewlineConformance/Program.cs) uses `--captures-oracle`.
The optional suppression argument follows the GNU-operator switch; all earlier
argument forms retain their meanings. The [wrapper](../tools/GnuNewlineConformance/run-pinned.sh)
reuses one included Gnulib build for all nineteen GNU corpora: 144 newline,
192 bracket, 180 anchor, 216 limited-operator, 216 backreference-control,
216 GNU-operator, 216 capture-result, 216 dot/newline and 288 negated-bracket
newline, 216 named-class recognition and 216 interval recognition and 288 plus/question-mark spelling and 324 interval-brace spelling and 324 group-parenthesis spelling and 324 alternation-bar spelling and 324 unmatched-parenthesis and 336 invalid-interval and 1,536 repetition-context and 702 canonical-profile observations. Repeated capture cases add 458 observations across both capture modes. The runner also checks 1,764 anchored interval/backreference comparisons, 8,988 variable-interval searches, 20,544 composed searches, 5,760 longer offset-zero controls, 35,584 searches for consecutive references and 40,320 for a single reference. Variable suffixes add 6,420 searches through length five and 80,640 at lengths six through ten. Suffixes with later backreferences add 5,136 searches through length five and 80,640 at lengths six through ten. Alternating-group bodies add 8,988 searches through length five and 80,640 at lengths six through ten. Later captured groups add 3,852 searches through length five and 80,640 at lengths six through ten.
Complete-span fixtures add 32 raw observations with independent POSIX and managed GNU expectations.
It checks source revision
and the linked included-regex symbol and retains the frozen runner unchanged.
Local qualification uses glibc; CI uses included Gnulib at
`fb7312fa8d3df29f0ca0678f669b9a5b88a078ec`.

This is bounded ASCII C-locale qualification, not complete named-profile or
locale parity. The native newline-mode bounds in the
[anchor guide](GNU-CONTEXT-INDEPENDENT-ANCHORS.md) still apply. Expectations
are independent of the implementation; changed observations fail for review.

Primary sources: pinned [compiler](https://github.com/coreutils/gnulib/blob/fb7312fa8d3df29f0ca0678f669b9a5b88a078ec/lib/regcomp.c)
and [execution/result entry points](https://github.com/coreutils/gnulib/blob/fb7312fa8d3df29f0ca0678f669b9a5b88a078ec/lib/regexec.c).

## Planning

This supplies the seventh of the seven originally missing required controls in
the [A02 ledger](https://github.com/uniblab/Icod.CommandFramework/blob/456f543f40a75503af250e0eb4efbdd845e62c56/doc/Icod.Expressions-A02-GNU-Syntax-Bit-Matrix.md).
It completes that missing-control cohort, following LF alternation, bracket
quoting, independent anchors, limited operators, numeric-reference disabling
and GNU-operator disabling. It does not complete GNU/POSIX conformance overall.
The [canonical profiles](GNU-PREDEFINED-PROFILES.md) now supply all thirteen names with bounded native qualification. First-success selection remains deferred.
The independent [dot/newline control](GNU-DOT-NEWLINE.md) closes the first
of the thirteen originally partial controls.
The [negated-bracket newline control](GNU-NEGATED-BRACKET-NEWLINE.md) closes a second.
The [named-class recognition control](GNU-CHARACTER-CLASS-RECOGNITION.md) closes a third.
The [interval recognition control](GNU-INTERVAL-RECOGNITION.md) closes a fourth.
Broader locale and Unicode case folding remain separate work.
