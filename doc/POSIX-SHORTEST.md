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
var provider = Icod.Expressions.Ere.Provider.Default;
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

With one shortest operator, the matcher [streams completed candidates](REPETITION-STORAGE.md)
and keeps a winner for each eligible occurrence count, including zero.
With several shortest operators, a path can skip one and later participate
in another. These expressions still buffer candidates for the ordered
qualification passes. Both paths [share child histories](CAPTURE-HISTORY.md),
skip subtrees without shortest operators, preserve the same
`MaximumMatchStates` charges and observe cancellation. Ordinary and prepared
matching share the same selector.
The matcher remains exhaustive, with potentially exponential time and memory
use for ambiguous expressions. Finite work limits remain the caller's control.
The [nested repetition measurements](POSIX-REPETITION-COSTS.md) compare an inner
shortest repetition, an outer shortest repetition and an all-greedy control.

## Mixed repetitions

The [shortest corpus](../tests/Conformance/posix-shortest.jsonl) has 141
ASCII fixtures in the C locale. Of these, 86 are `standard-required` and 55
are `managed-policy`. The latter pin this engine's choices where overlapping
repetitions admit competing interpretations. In these rows the `posix`
array carries the managed expectation. Portable code should avoid depending
on that particular partition.

The 88 new rows form 44 pairs. Each pair spells out a pattern and then
reverses every modifier with `Minimal` enabled. The pair must preserve the
input, classification, native selection and every expected span. The
[capture suppression suite](POSIX-CAPTURE-RESULTS.md) independently checks
the whole match of every row with numbered results suppressed.

| Mixed cases | Pairs | What they exercise |
| --- | ---: | --- |
| Required, checked natively | 12 | Separate runs, anchored or delimited nesting, empty captures and failed suffixes |
| Required, managed checks | 8 | Adjacent priorities, alternatives, suffix growth and earliest starts |
| Managed policy | 24 | Competing partitions, nullable parents, repeated alternatives, final capture scope and three levels of nesting |

For example, both patterns below match all of `aaaaab`. The five characters
before the final `b` must be split among three repetitions. Spans are
zero-based and exclude the end position.

| Pattern with default options | Widths of successive blocks | Final capture |
| --- | --- | --- |
| `(a{1,2}?){2,3}b` | 1, 2, 2 | `aa` at [3, 5) |
| `(a{1,2}){2,3}?b` | 2, 2, 1 | `a` at [4, 5) |

In the first row the first block can consume one character. In the second,
the suffix fixes the parent's span and greedy child ordering breaks the tie.
Setting `Minimal` on either pattern exchanges these results.

The [mixed repetition tests](../tests/Conformance/PosixMixedRepetitionTests.cs)
check the policy in two ways.

- An independent enumeration constructs all 14 partitions of one to three
  blocks of one or two `a` characters. It orders them by the shortest child
  widths or shortest parent width, then checks the literal subject and
  suffix directly. Two nesting directions, three suffixes, all 127 binary
  subjects through length six, every offset and both start policies give
  9,228 decisions. Each checks the whole span and final capture in ordinary
  text and prepared bytes.
- A separate consistency check combines ten pattern shapes, six pairs of
  repetition forms and both nesting directions. Across the 63 binary subjects
  through length five and every offset, 38,520 comparisons check modifier
  reversal, finite budgets and ordinary and prepared byte searches against
  the corresponding text result. This check detects disagreements between
  execution paths. The fixtures and partition enumeration supply independent
  expected results.

The suite also checks line flags, cancellation, prepared input reuse,
controlled budget exhaustion and original UTF-16 and UTF-8 capture values.

## Corpus and scope

The 168 shortest outcomes include the corpus, pair validation, extra duplication diagnostics,
GNU syntax controls, BRE option behavior, UTF-16 and UTF-8 coordinates, work
limits, cancellation and concurrency. Four bounded language checks enumerate
all 127 binary subjects through length six, checking both explicit modifiers
and the equivalent `Minimal` option against independent length enumeration.
Sixteen additional outcomes cover the mixed repetition checks above.
See the [current test requirements](../tests/README.md#current-test-requirements).

Fifty-seven fixtures are selected for independent native comparison. Both
macOS architectures compile a C oracle against the system's actual `regex_t`
and flags. Older macOS interfaces need `REG_ENHANCED` to expose these forms;
the runner records that flag and the host version. Any native discrepancy must
be reviewed and recorded in `nativeObservation` and `nativeDeviation`, without
replacing the standard expectation. Managed-policy rows are excluded.

Linux hosts without `REG_MINIMAL` explicitly report that the native shortest
comparison is unavailable. They still run all managed tests, the glibc anchor
and capture comparisons and the pinned Gnulib oracle. Windows runs the complete
managed suite. Non-ASCII cases verify managed source coordinates only. This
bounded qualification leaves general locale and collation behavior open.

## API and extraction records

The shortest repetition change added the `Minimal` property. Execution-flag
additions are documented in [POSIX-EXECUTION.md](POSIX-EXECUTION.md). The historical API
snapshot and original 26-type preservation gate remain unchanged. The frozen
35-source manifest, 214 GNU tests and 44-case parity fixture stay pinned.
Fresh package consumers exercise shortest spans and option
inversion on .NET 8, 9 and 10.

The authorities are [Issue 8 XBD 9.4.6](https://pubs.opengroup.org/onlinepubs/9799919799/basedefs/V1_chap09.html#tag_09_04_06)
and [regcomp's REG_MINIMAL definition](https://pubs.opengroup.org/onlinepubs/9799919799/functions/regcomp.html).
The [approved interpretation for Austin Group issue 1857](https://www.austingroupbugs.net/view.php?id=1857#c6919)
and [the editor's precedence clarification](https://www.mail-archive.com/austin-group-l%40opengroup.org/msg13645.html)
explain the remaining nested-repetition ambiguity. These are shortest-span
semantics; source-order Perl-style backtracking is a different selection policy.
