# GNU numeric-backreference control

`RegularExpressionOptions.DisableBackReferences` corresponds to GNU
`RE_NO_BK_REFS`. When enabled, escapes from `\1` through `\9` match literal
digits instead of captured text. It defaults to false for Basic, Extended and
Emacs providers and all existing compatibility presets.

```csharp
var expression = GnuExtendedRegularExpressionProvider.Default.Compile(@"(a)\1", new() {
    DisableBackReferences = true
}).Expression!;
var result = expression.Match("a1"); // whole match "a1", capture "a"
```

Undefined, forward and self-references become valid literal digits with this
option. Capturing parentheses still create captures and retain their normal
numbering, selection and source values. There is no requirement to have a
participating capture before matching a disabled numeric escape. Star, plus,
question mark and intervals can repeat these literal digits.

GNU numeric references are single-digit tokens: `\10` is normally reference
one followed by literal zero, and becomes literal `10` when disabled. A tenth
capture does not change that tokenization. `\0` remains literal zero in both
modes; this option does not introduce octal escapes. An escaped backslash
followed by a digit remains literal text. Digits inside brackets retain their
existing bracket meanings, independently of `BackslashEscapeInBrackets`.

The option composes with LF alternation, context-independent anchors, limited
operators, case comparison, custom input separators and execution boundary
flags. GNU character classes and word/subject assertions retain their meanings.
Strict BRE keeps its standard backreferences and strict ERE keeps rejecting
numeric references. Their public options do not expose this GNU control.

## Backreferences across alternatives

Each alternative starts with the groups already closed on entry to the
alternation. Within a branch, closing a group makes it available to later
references in that branch. Capture numbers continue in opening order across
all branches. The following examples use the GNU PosixExtended profile.

| Pattern | Result |
| --- | --- |
| `(a)\|b\1` | Compilation fails with `InvalidBackReference` at UTF-16 index 5. Only the first branch defines group 1. |
| `(a)(b\|\1)` | Both branches can use group 1. The second matches the second `a` in `aa`. |
| `(a)\|(b)\2` | The second branch defines group 2 and matches `bb`. |
| `((a)\|b)\2` | After the alternation, group 2 is available. The pattern matches `aa` and fails on `bb` because group 2 did not participate. |

The same rule applies to an active escaped bar or pattern LF. Literal bars
and literal newlines leave the current scope intact. Suppressing the returned
captures preserves validation. Disabling references makes the digits literal.

## Backreferences to repeated captures

In the C locale, pinned Gnulib returns no match for the PosixBasic pattern
`\(a*\)\{2\}\1` on `aaa` when capture registers are requested. The
[alpha.4 tag](https://github.com/uniblab/Icod.Expressions/tree/v0.1.0-alpha.4)
and current GNU providers both return no match. Strict BRE returns all
three characters with group 1 at `[3,3)`.

Gnulib expands an interval into separate copies of the group. When several
copies can close the same register at the same input offset, its backreference
search checks the first such closing node. In this pattern the first copy can
close wherever the second can. That first close cannot reach the reference
without passing through another copy of the group. The managed matcher tracks
these competing closes for required and optional copies of a referenced group.
A path can still report the capture or take a branch that skips the reference.
See the pinned [interval compiler](https://github.com/coreutils/gnulib/blob/fb7312fa8d3df29f0ca0678f669b9a5b88a078ec/lib/regcomp.c#L2566-L2598)
and [backreference search](https://github.com/coreutils/gnulib/blob/fb7312fa8d3df29f0ca0678f669b9a5b88a078ec/lib/regexec.c#L2800-L2887).

| GNU PosixBasic pattern | Input | Whole match | Group 1 |
| --- | --- | --- | --- |
| `\(a*\)\{2\}\1` | `aaa` | No match | — |
| `\(a*\)\{2\}` | `aaa` | `[0,3)` | `[3,3)` |
| `\(a*\)\1` | `z` | `[0,0)` | `[0,0)` |
| `\(a\)\{2\}\1` | `aaa` | `[0,3)` | `[1,2)` |
| `^\(a\?\)\{2\}\1$` | `aa` | No match | — |
| `^\(a\?\)\{2\}\1$` | `aaa` | `[0,3)` | `[1,2)` |

Setting native `RE_NO_SUB` changes the first example to a successful empty
match at `[0,0)`. Managed `SuppressCaptures` hides result registers and
preserves match selection, so it returns no match in both modes. The
[43 regression cases](../tests/Gnu/GnuRepeatedCaptureCases.cs) record both
native modes. Run `sh tools/GnuNewlineConformance/run-pinned.sh` to verify
them against the included Gnulib engine.

### Variable intervals followed by a reference

Several copies can close at the same offset. For a consuming reference,
the first close considered by forward matching and the exit retained during
backward pruning must admit the same captured span. This can shorten the
whole match even when the pattern uses standard GNU operators such as `+`.
For a nested reference, the inner capture can close before the repeated
group ends. A later copy can also skip an optional inner capture and retain
its earlier value.

| GNU PosixExtended pattern | Input | Result with captures enabled |
| --- | --- | --- |
| `(a+)+\1` | `aaa` | Whole `[0,2)`. Adding `^` and `$` makes the match fail. |
| `(a?){2,}b\1` | `aaab` | Whole `[0,4)`. The literal `b` precedes an empty reference. |
| `(a(b)?){0,2}\2` | `abab` | Whole `[0,4)`. The second copy skips group 2 and the reference uses the first `b`. |
| `(a?){2}\1` | `baaa` | No match from offset zero. Starting at offset one finds `[1,4)`. |

The [repeated-group matrices](GNU-PROFILE-CAPTURES.md#repeated-group-searches)
check acceptance, both whole-match boundaries and all numbered registers.
The [iteration examples](GNU-PROFILE-CAPTURES.md#which-iteration-supplies-the-capture)
show how changing an upper bound can change the reported capture.

An unbounded tail can revisit its own closing node without consuming another
character. For an eligible empty reference, the matcher traces viable
iterations in GNU order to recover the reported registers. An empty optional
iteration restores the preceding capture. A zero-width cycle with a group
still open causes the matcher to try its next alternative. See the pinned
[capture-boundary pruning](https://github.com/coreutils/gnulib/blob/fb7312fa8d3df29f0ca0678f669b9a5b88a078ec/lib/regexec.c#L2062-L2143)
and [register reconstruction](https://github.com/coreutils/gnulib/blob/fb7312fa8d3df29f0ca0678f669b9a5b88a078ec/lib/regexec.c#L1484-L1603).

| GNU PosixBasic pattern | Input | Whole match | Group 1 |
| --- | --- | --- | --- |
| `^\(a\?\)\{2,\}\1$` | `aaa` | `[0,3)` | `[2,3)` |
| `^\(a*b*\)\{2,\}\1$` | `baba` | `[0,4)` | `[1,3)` (`ab`) |

For `^\(a\|aa\)\{2,3\}\1$`, `aaaa` gives a whole match at `[0,4)`
with group 1 at `[2,3)`. The same pattern finds no match on `aaaaa`.

The [native runner](../tools/GnuNewlineConformance/Program.cs) compares the
whole match and every numbered capture for seven group bodies, the bounds
`{2}`, `{3}`, `{2,3}` and `{2,}`, and all 63 strings over `a` and `b`
through length five. All 1,764 anchored comparisons agree, including the ten
previous differences in variable intervals. The individual fixtures also
cover literal suffixes, direct group aliases and a second reference.

### Unanchored search starts

On `zaaaa!`, pinned Gnulib returns no match from offset zero for
`\(a\?\)\{2,\}\1`. Starting at offset one on the same input matches
`aaaa` at `[1,5)` with group 1 at `[4,5)`. The GNU providers now return
both results. `SuppressCaptures` preserves these whole-match decisions.
Raw native `RE_NO_SUB` can return an empty whole match at offset zero.

Gnulib allows an empty transition across a backreference when both the
reference and its group's closing node are reachable before consuming input.
If the entire expression can finish through that transition, Gnulib commits to
that start. It can still return a shorter match with valid registers there.
When every candidate length fails register reconstruction, the search ends.
See the pinned [initial state construction](https://github.com/coreutils/gnulib/blob/fb7312fa8d3df29f0ca0678f669b9a5b88a078ec/lib/regcomp.c#L975-L1014)
and [search and register selection](https://github.com/coreutils/gnulib/blob/fb7312fa8d3df29f0ca0678f669b9a5b88a078ec/lib/regexec.c#L783-L908).

The suffix determines whether the empty transition can complete the pattern.
For `\(a\?\)\{2,\}\1b` the following searches all start at zero.

| Input | Result with registers | Reason |
| --- | --- | --- |
| `bzaaaab` | No match | The first `b` completes the expression at start zero. Group 1 cannot supply the required reference there. |
| `zbzaaaab` | No match | The first viable start is one. The search stops there. |
| `zaaaab` | Whole `[1,6)`, group 1 `[4,5)` | The suffix fails at zero. The search advances and finds a match with valid registers. |

The native runner checks both exact-start and forward searches on the original
buffer at every offset. The seven group bodies, two variable bounds and 63
subjects above produce 8,988 comparisons of whole matches and capture spans.
The 129 named cases also cover required prefixes, suffixes, alternatives, group
aliases, multiple references and capture suppression.

### A second reference or an overlapping prefix

The GNU providers agree with pinned Gnulib on all 882 observations in the
original comparison of 14 patterns and 63 subjects. Eleven corrected results
involve a second reference. Eleven involve an overlapping `a*` prefix.

| GNU PosixBasic pattern | Subject | Whole match | Group 1 |
| --- | --- | --- | --- |
| `\(a\?\)\{2,\}\1\1` | `aaa` | `[0,3)` | `[2,3)` |
| `\(a\?\)\{2,\}\1b\1` | `aaab` | `[0,4)` | `[2,3)` |
| `\(a\?\)\{2,\}\1b\1` | `aaaba` | `[0,5)` | `[2,3)` |
| `a*\(a\?\)\{2,\}\1` | `aaa` | No match | — |
| `b*\(a\?\)\{2,\}\1` | `baaaa` | `[0,5)` | `[4,5)` |

At a given search start, a prefix can leave the repeated group several input
offsets to start from. Gnulib checks the first numbered copy that can close at
each offset across those possibilities. In the `a*` example, the prefix lets
the first copy close everywhere a later copy could supply the reference.
The managed matcher shares those first closes across prefix exits at that
start. See Gnulib's [close-node lookup](https://github.com/coreutils/gnulib/blob/fb7312fa8d3df29f0ca0678f669b9a5b88a078ec/lib/regexec.c#L2798-L2887).

For `aaab`, the final empty iteration supplies a zero-length reference
after `b`. Register reconstruction reports the preceding `a`. On `aaaba`
the second reference can also consume the last `a`. A suffix group can even
supply a reference after Gnulib has finished reconstructing the public
registers. For `\(a\?\)\{2,\}\1\(b\)\2\1` on `aaabba` the whole match
is `[0,6)`, group 1 is `[2,3)` and group 2 is reported as nonparticipating.
The managed matcher tracks the spans available to subsequent references
separately from the reported captures. See the pinned [forward search](https://github.com/coreutils/gnulib/blob/fb7312fa8d3df29f0ca0678f669b9a5b88a078ec/lib/regexec.c#L2677-L2856)
and [register reconstruction](https://github.com/coreutils/gnulib/blob/fb7312fa8d3df29f0ca0678f669b9a5b88a078ec/lib/regexec.c#L1484-L1603).

The runner compares 32 compositions at every offset of the 63 subjects in
both forward and exact-start modes, for 20,544 whole-match and capture
comparisons. It also checks 57 named fixtures with and without native
`RE_NO_SUB`. The cases include bounded intervals, direct group aliases,
independent groups, case folding and explicit starts.

### Group offsets after consecutive references

For `\(a*b*\)\{2,\}\1\1` on `bababab`, both pinned Gnulib and the managed
matcher select `[0,7)` for the whole match and `[3,5)` for group 1. A final
`$` gives the same result. Removing the last `b` moves group 1 to `[1,3)`.
Both captures contain `ab`, so the regression checks the source offsets as well
as the value.

Gnulib restricts its register walk to transitions that can reach the selected
match end. If a zero-width loop revisits a node with a group still open,
the walk restores a saved alternative and advances it before updating registers
again. The managed matcher records the viable starts of both references for
each end, then applies that ordering when an inner loop can revisit an open
group. Later references keep the capture spans available on their own path.
See [transition selection](https://github.com/coreutils/gnulib/blob/fb7312fa8d3df29f0ca0678f669b9a5b88a078ec/lib/regexec.c#L1280-L1398)
and the [register walk](https://github.com/coreutils/gnulib/blob/fb7312fa8d3df29f0ca0678f669b9a5b88a078ec/lib/regexec.c#L1488-L1534).

All 6,144 comparisons of the 32 compositions on binary inputs of length six
and seven now agree at offset zero. For the two spellings above, the pinned
runner also checks every search offset in both forward and exact-start modes
on all 960 binary subjects of lengths six through nine. These 35,584 comparisons
include the 384 offset-zero results for those two patterns through length seven.
The other 30 compositions contribute 5,760 longer offset-zero comparisons.

### Group offsets after one backreference

For `\(a*b*\)\{2,\}\1`, Gnulib selects different occurrences of `ab`
as the subject grows. The managed matcher reports the same source offsets.

| Subject | Whole match | Group 1 |
| --- | --- | --- |
| `bababa` | `[0,6)` | `[1,3)` |
| `babababa` | `[0,8)` | `[3,5)` |
| `bababababa` | `[0,10)` | `[5,7)` |

On `babababa`, an empty backreference at offset 8 admits the whole match.
When Gnulib reconstructs group 1, it retries a saved alternative inside the
interval and returns the capture closed at offset 5. The managed matcher
uses the same register walk for one reference when its end is fixed by the
outer branch. Trailing literals and assertions preserve that property. A
variable suffix can admit several reference ends, which the matcher collects
together before selecting the registers.

The pinned runner checks the single-reference pattern at every offset in both
forward and exact-start modes on all binary subjects through length ten.
Lengths six through ten add 40,320 comparisons to the 642 through length five.

### Group offsets with a variable suffix

For `\(a*b*\)\{2,\}\1b*`, group 1 agrees with pinned Gnulib for both
the later `ab` and cases that retain the earlier `ab`.

| Subject | Whole match | Group 1 |
| --- | --- | --- |
| `bababa` | `[0,6)` | `[1,3)` |
| `babababa` | `[0,8)` | `[3,5)` |
| `bababababa` | `[0,10)` | `[5,7)` |
| `babaabab` | `[0,8)` | `[1,3)` |
| `bababbab` | `[0,8)` | `[1,3)` |

The parser associates a single interval backreference with a trailing branch
suffix made from noncapturing atoms and repetitions of those atoms. For each
whole-match end, the matcher collects all reference starts whose suffix can
reach that end, then prunes the interval register walk with those starts.
On `babaabab`, several reference ends reach offset 8. Considering them
together restores the earlier capture at `[1,3)`.

The native runner checks ten suffix spellings at every search offset on
all binary subjects through length five, for 6,420 comparisons. The `b*`
and `b*$` suffixes add 80,640 forward and exact-start comparisons at every
offset on all binary subjects of lengths six through ten. Named cases also
check literal suffixes, direct aliases, explicit offsets, case folding,
GNU ERE spelling and native capture suppression.

### A backreference after the variable suffix

For `\(a*b*\)\{2,\}\1a*\1$` on `babababa`, group 1 now reports
`[3,5)`, matching pinned Gnulib. The later reference affects which occurrence
of `ab` the empty-cycle register walk selects. Further comparisons follow.

| Subject | Whole match | Group 1 |
| --- | --- | --- |
| `bababa` | `[0,6)` | `[1,3)` |
| `bababab` | `[0,7)` | `[1,3)` |
| `babababa` | `[0,8)` | `[3,5)` |
| `bababababa` | `[0,10)` | `[5,7)` |
| `bababaab` | `[0,8)` | `[1,3)` |

The parser can include later references to the repeated group or its direct
aliases in the suffix of a single interval backreference. Native pruning
combines transitions at each node and input position across the paths that
reach it. The managed matcher records those suffix transitions and walks
backward from the whole-match end to find the viable reference positions.
It then reconstructs registers with each path's own captures. On `bababab`,
the shared suffix transitions keep offset 6 available to the interval walk,
which restores the earlier capture at `[1,3)`.

Eight separated-reference suffixes add 5,136 native forward and exact-start
comparisons at every offset on every binary subject through length five.
Named cases also cover optional and finite repetitions, aliases, an earlier
group, another register, multiple later references, case folding and GNU ERE
spelling. Managed tests check original UTF-16 and UTF-8 source coordinates,
resource limits, cancellation and concurrent reuse.

### Consuming register paths

For `\(a*b*\)\{2,\}\1a*\1$`, consuming register reconstruction agrees
with pinned Gnulib in the following comparisons.

| Subject | Whole match | Group 1 |
| --- | --- | --- |
| `baaaaa` | `[0,6)` | `[2,3)` |
| `baaaaaa` | `[0,7)` | `[1,3)` |
| `baaaaaaa` | `[0,8)` | `[3,4)` |
| `baaaaaaaa` | `[0,9)` | `[3,4)` |
| `baaaaaaaaa` | `[0,10)` | `[4,5)` |

The matcher reconstructs these registers even when every accepted first
backreference consumes input. Before walking the tail, it removes required
prefix entries whose captures cannot reach an accepted close. A leading
unbounded suffix loop reuses its entry node after each iteration. The matcher
retains those entry positions when pruning the subsequent reference. A finite
suffix has distinct entries for its copies and keeps its own ordering.
For example, replacing `a*` with `a\{0,3\}` on `baaaaa` reports group 1
at `[1,2)` in both engines.

Register reconstruction can choose a capture that differs from the spans
used during forward discovery. The managed matcher reports that reconstructed
capture while retaining the structural spans for matching. The source-coordinate
test includes a supplementary scalar with different UTF-16 and UTF-8 widths.
Work-limit, cancellation and concurrent-reuse tests cover the consuming path.

The `a*\1` and `a*\1$` suffixes add 80,640 forward and exact-start
comparisons at every offset on every binary subject of lengths six through ten.
Together with the existing comparisons through length five, the two patterns
have 81,924 native whole-match and numbered-capture observations.

### Alternation inside repeated groups

For `\(a*\|b*\)\{2,\}\1\1` on `baaaa`, group 1 now reports
the participating empty capture `[0,0)`, matching pinned Gnulib. The whole
match is `[0,4)`.

| Subject | Whole match | Group 1 |
| --- | --- | --- |
| `baaa` | `[0,4)` | `[0,0)` |
| `baaaa` | `[0,4)` | `[0,0)` |
| `baaaaaa` | `[0,7)` | `[0,0)` |
| `aba` | `[0,3)` | `[0,1)` |

Gnulib can finish reconstructing registers at a closed empty cycle before
consuming the `b`, even when forward discovery consumes both references.
The managed matcher now walks those alternation paths. It also retains the
preceding register image when a later required copy is empty. For example,
`\(a*\|b*\)\{2,\}\1` on `abb` reports the first `a` at `[0,1)`.

The native runner compares seven branch shapes with one and two references
at every offset on every binary subject through length five, for 8,988
observations. The `a*\|b*` body adds 80,640 comparisons at lengths six
through ten, giving 81,924 observations for its two reference counts.
Named cases cover whole-match rejection, native capture suppression, direct
aliases, earlier groups, source offsets, case folding, optional branches and
GNU ERE spelling. Managed tests verify empty and nonempty captures across
UTF-16 and UTF-8 widths, work limits, cancellation and concurrent reuse.

### Later capture participation

For `\(a*b*\)\{2,\}\1\1\(b\)\2$`, the public captures agree
with pinned Gnulib in these comparisons.

| Subject | Whole match | Group 1 | Group 2 |
| --- | --- | --- | --- |
| `baaabb` | `[0,6)` | `[1,2)` | Nonparticipating |
| `babababbb` | `[0,9)` | `[3,5)` | Nonparticipating |

Gnulib finishes register reconstruction at an empty cycle before group 2.
Forward matching uses the structurally available `b` capture to satisfy
`\2`. The parser now includes a following single-atom capture and its
references in the interval's branch suffix, and the matcher selects reported
captures against the complete match end.

A nonnullable repeated group exercises ordinary participation.
`\(a\)\{2,\}\1\1\(b\)\2$` on `aaaabb` reports group 2 at `[4,5)`
in both engines. Managed tests check the referenced capture across UTF-16 and
UTF-8 source widths, resource limits, cancellation and concurrent reuse.

Six suffix forms add 3,852 forward and exact-start comparisons at every
offset of every binary subject through length five. The target with and
without the final `$` adds 80,640 comparisons at lengths six through ten,
giving 81,924 comparisons for those two spellings.

### Remaining capture differences

Enclosing captures follow the intentional
[complete-span normalization policy](GNU-CAPTURE-RESULTS.md#complete-span-normalization).
For `^\(\(a*b*\)\{2,\}\2\)$` on `baba`, managed GNU matches the whole subject
and returns group spans `[0,4)` and `[1,3)`. Pinned Gnulib matches the whole
subject with incomplete raw register pairs `(0,-1)` for both groups. Strict
managed BRE independently requires no match. Sixteen fixtures preserve
separate expected results for each contract, including later-group
participation and nonzero offsets. This closes the enclosing-register policy
question with a documented managed compatibility boundary.

## Implementation and preservation

The parser follows [Gnulib's alternation handling](https://github.com/coreutils/gnulib/blob/fb7312fa8d3df29f0ca0678f669b9a5b88a078ec/lib/regcomp.c#L2125-L2145).
It saves the closed groups at entry, restores them before each sibling and
combines all branches' closed groups on exit. Only group numbers 1 through 9
need bits in this mask. The matcher still checks actual participation.
Disabled escapes use the existing repeatable literal-scalar path.

The correction updates the reviewed parser hash. The 35-source manifest,
API snapshots, 214 frozen tests, exact 44-case extraction fixture and frozen
native runner remain pinned. Fresh package consumers check rejection across
branches and successful matching after an alternation.

## Evidence and bounds

The [corpus](../tests/Gnu/backreference-control.jsonl) contains 216 manually
specified ASCII C-locale observations: thirty-six scenarios through all three
GNU providers, with the option off and on. It covers every digit, undefined,
forward/open references, nested groups, ninth/tenth captures, single-digit
tokenization, zero, literal backslashes, quantified digits, bracket quoting,
alternatives, independent syntax controls, absent/repeated captures and prefix
retries. Fifty-one default-mode rows require compile errors; their disabled
counterparts compile. `expected: null` denotes a compile error with a diagnostic
and original pattern offset; an empty array denotes successful no-match.
Successful matches carry half-open whole/capture spans.
Fixture IDs remain short enough to stay distinct in xUnit/TRX output; the
existing result validator rejects duplicate displayed case identities.

The original 260 outcomes include three regressions that fail before implementing
the parser gate, default/copy checks, supplementary-scalar and UTF-8 source
coordinates, original capture values, trailing-escape/bracket diagnostics,
cancellation, finite work limits, concurrent reuse, strict-provider controls
and twenty malformed-fixture checks. Independent enumeration tests each of
the nine escaped digits over all 127 binary subjects through length six at
every search offset, both with and without `RequireMatchAtStart`.

Eleven further cases bring this suite to 271 outcomes. They cover inherited
providers, custom operator spellings, nested scopes, the ninth reference,
large capture numbers, UTF-16 offsets and strict POSIX controls. Separately,
the [canonical profiles](GNU-PREDEFINED-PROFILES.md) include 130 native
cases for alternative scope. The previous parser accepted 43 of these that
pinned Gnulib rejects.
See the [current test requirements](../tests/README.md#current-test-requirements).

The existing [native harness](../tools/GnuNewlineConformance/oracle.c) accepts
an optional backreference-disable switch after its limited-operator switch.
All earlier argument forms retain their meanings. The
[runner](../tools/GnuNewlineConformance/Program.cs) checks this corpus through
`--references-oracle` and the named profiles through `--profiles-oracle`.
The [wrapper](../tools/GnuNewlineConformance/run-pinned.sh) reuses a single
included Gnulib build for all nineteen GNU corpora. It verifies the source
revision `fb7312fa8d3df29f0ca0678f669b9a5b88a078ec` and linked included-regex
symbol.

This qualifies an independent control under the documented syntax compositions.
It does not establish full named-profile parity, broader locale/Unicode behavior
or every malformed-expression case. The native newline-mode bounds in the
[anchor guide](GNU-CONTEXT-INDEPENDENT-ANCHORS.md) still apply. Expectations are
independent of the implementation; changed observations fail for review.

Primary sources: pinned [syntax definition](https://github.com/coreutils/gnulib/blob/fb7312fa8d3df29f0ca0678f669b9a5b88a078ec/lib/regex.h)
and [numeric-escape tokenizer](https://github.com/coreutils/gnulib/blob/fb7312fa8d3df29f0ca0678f669b9a5b88a078ec/lib/regcomp.c).

## Planning

This closes the fifth of the original seven missing required controls in the
[A02 ledger](https://github.com/uniblab/Icod.CommandFramework/blob/456f543f40a75503af250e0eb4efbdd845e62c56/doc/Icod.Expressions-A02-GNU-Syntax-Bit-Matrix.md),
following LF alternation, bracket quoting, context-independent anchors and
limited operators. The [GNU operator control](GNU-OPERATOR-CONTROL.md) closes
a sixth, and [capture-result suppression](GNU-CAPTURE-RESULTS.md) closes the
last of the original seven. The [canonical profiles](GNU-PREDEFINED-PROFILES.md) now have exact composition and bounded native qualification. First-success selection remains
deferred. Broader locale and Unicode case folding remain separate work.
