# Issue 8 shortest repetitions

The strict ERE provider accepts `*?`, `+?`, `??`, `{m}?`, `{m,}?` and
`{m,n}?`. The modifier selects the shortest matching character span. For
example, `([ab]{6}|a)*?b` on `aaaabbbb` matches `aaaab`, although a single
six-character alternative would use fewer repetitions.

`PosixRegularExpressionOptions.Minimal` exposes the ERE-only `REG_MINIMAL`
policy. It defaults to false. Setting it makes plain repetitions shortest
and modified repetitions longest. BRE ignores this option and retains its
ordinary literal question mark. GNU providers keep their existing syntax.

```csharp
var provider = Icod.Expressions.Ere.PosixEreRegularExpressionProvider.Default;
var first = provider.Compile("a+?").Expression!.Match("aaa"); // length 1
var minimal = provider.Compile("a+", new() { Minimal = true });
var inverted = provider.Compile("a+?", new() { Minimal = true }); // length 3
```

## Candidate qualification

Searching still chooses the earliest whole-match start. At that start, the
matcher gathers successful paths and qualifies shortest repetitions before
choosing the longest eligible whole span and applying greedy capture ordering.
Suffix requirements can force a shortest repetition to consume additional
characters. An alternative that does not use a shortest repetition remains
eligible. Thus `a.*?b|a.*b` on `a1b2b` selects the five-character whole match.

The qualification pass uses syntax order and chronological occurrences of
each shortest repetition. It keeps the earliest start and shortest span for
each occurrence among the remaining paths. Missing occurrences impose no
constraint. This preserves alternatives that a pairwise streaming comparison
could discard prematurely. Empty and absent captures remain distinct and the
existing repeated-parent capture scope remains in effect.

Only expressions containing shortest repetitions buffer completed candidates.
Their [child histories share immutable trace segments](CAPTURE-HISTORY.md).
The shortest-occurrence traversal skips subtrees known to contain no shortest
repetition while preserving chronological occurrence order and state charges.
Greedy POSIX captures and GNU matching retain their streaming selection path.
History traversal and qualification count against `MaximumMatchStates` and
observe cancellation. Ordinary and prepared matching share the same selector.
The matcher remains exhaustive, with potentially exponential time and memory
use for ambiguous expressions. Finite work limits remain the caller's control.

## Corpus and scope

The [shortest corpus](../tests/Conformance/posix-shortest.jsonl) has 53 C-locale
ASCII fixtures. Forty-six record required behavior. Seven mixed nesting rows
are explicitly `managed-policy`, including overlapping repetitions. Their
`posix` arrays describe this implementation's deterministic choice and are not
portable conformance assertions. The Issue 8 interpretation records ambiguity
in nested greedy and non-greedy repetition; this PR does not claim to settle it.

The 79 new test outcomes include the corpus, extra duplication diagnostics,
GNU syntax controls, BRE option behavior, UTF-16 and UTF-8 coordinates, work
limits, cancellation and concurrency. Four bounded language checks enumerate
all 127 binary subjects through length six, checking both explicit modifiers
and the equivalent `Minimal` option against independent length enumeration.
The full suite requires 1,879 passing outcomes on each target framework.

Thirty-three fixtures are selected for independent native comparison. Both
macOS architectures compile a C oracle against the system's actual `regex_t`
and flags. Older macOS interfaces need `REG_ENHANCED` to expose these forms;
the runner records that flag and the host version. Any native discrepancy must
be reviewed and recorded in `nativeObservation` and `nativeDeviation`, without
replacing the standard expectation. Managed-policy rows are excluded.

Linux hosts without `REG_MINIMAL` explicitly report that the native shortest
comparison is unavailable. They still run all managed tests, the glibc anchor
and capture comparisons and the pinned Gnulib oracle. Windows runs the complete
managed suite. Non-ASCII cases verify managed source coordinates only. Locale,
collation, broader error matrices and mixed nesting need further qualification.

## API and extraction records

The shortest repetition change added the `Minimal` property. Execution-flag
additions are documented in [POSIX-EXECUTION.md](POSIX-EXECUTION.md). The historical API
snapshot and original 26-type preservation gate remain unchanged. The frozen
35-source manifest, 214 GNU tests and 44-case parity fixture stay pinned. The
current nine reviewed source corrections are recorded, leaving 26 original source
blobs unchanged. Fresh package consumers exercise shortest spans and option
inversion on .NET 8, 9 and 10.

The authorities are [Issue 8 XBD 9.4.6](https://pubs.opengroup.org/onlinepubs/9799919799/basedefs/V1_chap09.html#tag_09_04_06)
and [regcomp's REG_MINIMAL definition](https://pubs.opengroup.org/onlinepubs/9799919799/functions/regcomp.html).
The [approved interpretation for Austin Group issue 1857](https://www.austingroupbugs.net/view.php?id=1857#c6919)
and [the editor's precedence clarification](https://www.mail-archive.com/austin-group-l%40opengroup.org/msg13645.html)
explain the remaining nested-repetition ambiguity. These are shortest-span
semantics; source-order Perl-style backtracking is a different selection policy.
