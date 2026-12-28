# POSIX capture selection and repeated captures

The strict BRE and ERE providers select captures using the greedy POSIX
subpattern rules. The original GNU providers retain their recorded ordering.
The [capture corpus](../tests/Conformance/posix-captures.jsonl) contains 49
C-locale ASCII cases, comprising 12 BRE and 37 ERE cases. Sixteen distinguish
the strict result from the existing GNU result.
The [C.UTF-8 capture corpus](POSIX-C-UTF8.md#numbered-captures-and-backreferences)
checks these selection rules and BRE backreferences with multibyte source spans.

## Selection and reporting

`PosixRegularExpressionOptions.SuppressCaptures` can omit numbered results.
It preserves all selection rules and internal group state described here,
along with whole-match data and compiled capture counts. See the
[result contract](POSIX-CAPTURE-RESULTS.md) for `REG_NOSUB` qualification.

The earliest whole-match start takes priority, followed by the longest whole
match. Among candidates with the same whole span, subpatterns are ranked in
syntactic order with containing expressions ahead of their children. This
includes components without capture parentheses. A participating empty match
outranks an absent match. Repeated subpatterns retain the ordering of earlier
iterations while the API reports the final participating iteration.

| Pattern and input | Required captures after the whole match |
|---|---|
| `(a\|aa)(a*)` on `aaa` | `aa`, then `a` |
| `a*(a*)` on `aaa` | Empty at offset 3 |
| `(a\|aa)*` on `aaaa` | Final `aa` at offsets 2–4 |
| `(a\|aa)*` on `aaa` | Final `a` at offsets 2–3 |
| `(a*){2}` on `aaa` | Required final empty match at offset 3 |
| `((a)\|b)*` on `ab` | Final parent `b`, child absent |
| `((a*)b)*` on `abb` | Final parent `b`, child empty at offset 2 |

The POSIX `regexec` reporting rules require nested captures to belong to the
final match of their containing group. Entering a parent clears its own and
its descendants' registers. BRE backreferences use those scoped registers,
so `\(a\(b\)*\)*\2` cannot match `abab` using a stale child from an earlier
parent iteration. A required empty iteration may supply a final empty capture.
Optional empty repetitions cannot keep extending a completed nonempty repeat.

## Implementation and controls

Only strict POSIX expressions with captures receive immutable parse-history
wrappers. The histories retain the hierarchy, absent alternative branches and
chronological repetition paths. Equal final registers cannot be deduplicated
when their earlier iterations differ. Empty-cycle detection separately compares
positions and registers, without history identity. Both ordinary and prepared
matching use the same final candidate comparison.

History children now use [immutable trace views](CAPTURE-HISTORY.md). Repetition
prefixes share existing trace nodes, with absent alternative branches retained
in their original syntax slots. This removes the repeated child-array copies.

History construction counts against `MaximumMatchStates`. Compilation,
evaluation and rank comparison observe cancellation. The exhaustive matcher
can still use exponential work for ambiguous patterns. This change does not
establish a linear-time bound. Capturing POSIX expressions use the general
matcher at each candidate. A safe literal prefix may restrict candidate starts
for ordinary and prepared searches. Ordinary retries reuse the
[same decoded subject](INPUT-DECODING.md). GNU expressions do not
allocate POSIX histories or change capture semantics.

## Evidence and native observations

Every row has separate `posix`, `gnu` and `glibc` span arrays. The `deviation`
and `nativeDeviation` fields classify differences as subpattern selection or
repeated-capture scope. The POSIX expectations come from the language and
`regexec` rules. They are not generated from native output. The glibc column
records observations, initially on glibc 2.41, and CI prints its host version.
Sixteen recorded glibc results differ from the standard expectations, including
the stale nested capture. The native runner verifies its observation column
and reports 33 agreements and 16 differences separately. A changed observation
fails for review and must not automatically replace a standard expectation.

Managed tests require 98 corpus outcomes for the strict and GNU providers,
plus 16 additional cases covering all 127 binary subjects through length six,
repeated ambiguous alternatives, mandatory empty iterations, UTF-16 and UTF-8
coordinates, nonzero starts, finite work limits, cancellation, shared prepared
inputs and fixture validation. Each corpus row exercises synchronous and async
strings, prepared strings, raw bytes, UTF-8 and prepared bytes. The fresh package
consumer also checks representative ambiguous and repeated captures.

The 35-source extraction manifest remains frozen. The
214 frozen GNU tests, 44-case parity fixture, original API preservation checks
and current exact API snapshot remain required.

## Scope and references

This qualification covers greedy C-locale ASCII captures. Non-ASCII tests
verify managed coordinates without asserting portable C-locale semantics.
The [grammar corpus](POSIX-GRAMMAR.md) separately qualifies intervals and
reference numbering. The [C-locale enumeration](POSIX-C-LOCALE.md) independently
checks both providers against every partition of the selected two-group cases.
Other locales and multi-character collating elements remain outside its scope.
The [Issue 8 shortest guide](POSIX-SHORTEST.md) describes the implemented ERE
forms, `Minimal` option, bounded corpus and explicit managed policy for
ambiguous nested repetitions.

The authorities are [POSIX Issue 8 chapter 9](https://pubs.opengroup.org/onlinepubs/9799919799/basedefs/V1_chap09.html),
especially greedy matching and BRE repetition, and the capture reporting rules
of [regexec](https://pubs.opengroup.org/onlinepubs/9799919799/functions/regcomp.html).
The [accepted Austin Group correction 1857](https://austingroupbugs.net/view.php?id=1857#c6919)
clarifies Issue 8 shortest-match behavior. Parse-tree ordering is discussed in
Borsotti and Trofimovich's [Efficient POSIX Submatch Extraction on NFA](https://re2c.org/2019_borsotti_trofimovich_efficient_posix_submatch_extraction_on_nfa.pdf).
This implementation uses the existing managed matcher and contains no copied
native regex implementation.
