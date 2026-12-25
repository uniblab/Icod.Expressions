# Strict provider work limits

`MaximumMatchStates` is a managed work-budget policy for both strict providers.
For configured limits below `Int32.MaxValue`, every attempted search start
consumes at least one unit, including attempts whose first token fails.
Successful transitions and POSIX capture-history work consume additional units.
Exceeding the budget returns `MatchResourceLimitExceeded`, a failed result with
no partial match. A completed unsuccessful search remains a successful result
whose match is absent.

Previously a search without captures or shortest repetitions charged successful
transitions but omitted its initial candidate states. A literal `z` search over
`aaaaaaaa` could therefore finish with no match under a budget of two, after
examining every position. These searches now charge their root entry. Captured
and shortest searches already charged that entry through their history
decorators and keep that accounting. Ordinary, prepared, byte and async APIs
use the same compiled root.

## Search boundaries and coordinates

For a literal that is absent from an input containing N matching units, a
complete search tries N+1 starts, including the end boundary. A budget of N+1
permits those failed attempts; N does not. A successful one-character literal
also needs a unit for its successful transition. For example, searching for
`z` in `aaaaz` requires six units: five starts and one transition.

`StartIndex` and `StartByteOffset` restrict the first candidate. With
`RequireMatchAtStart`, only that candidate is tried; it does not redefine the
subject's anchors. A mismatch can complete under a budget of one, while a
successful literal requires two. Empty matches also charge their initial state
and the work needed to yield that match.

Candidate positions follow matching units. Strings and UTF-8 use decoded
scalars; byte mode uses individual bytes. Matching `z` in `😀😀z` needs four
units in scalar mode and ten in byte mode. Public string offsets still use
UTF-16, and byte offsets still refer to the original source bytes. Opaque
preserved malformed bytes remain individual matching units.

## Operational contract

The budget belongs to one search. A failure does not consume another call's
budget or mutate prepared input. Concurrent calls keep independent counters.
Cancellation continues to throw `OperationCanceledException`. Invalid source
offsets retain their controlled positioning diagnostics. Malformed UTF-8
retains the selected preserve, replace or throw policy.

Input copying, decoding and preparation happen before matching and are outside
this budget. Cancellation also applies to those operations. State/history
counts are work units, not a time or byte-allocation limit; complex patterns
can consume more units than the simple literal examples above. The default
`Int32.MaxValue` configuration retains its existing optimized search path.

## Verification and compatibility

The [work-limit suite](../tests/Conformance/PosixWorkLimitTests.cs) adds 34
outcomes. Twelve regressions fail against merged #426 and pass with the fix.
They cover literal, bracket, sequence, anchor, interval and quoted-literal
starts in both dialects. Additional checks enumerate absent-literal searches
through 32 matching units, verify exact success boundaries, nonzero starts,
empty matches, scalar/byte accounting, malformed UTF-8, invalid offsets,
cancellation, sequential reuse and concurrent prepared matching.

The suite exercises ordinary and prepared strings, raw bytes, UTF-8 and
prepared bytes, including async calls. GNU controls preserve its previously
recorded finite-budget behavior. The correction affects only strict searches
with configured limits below `Int32.MaxValue` and without an existing POSIX
history decorator.

The full suite requires 1,487 passing outcomes on each runtime. All existing
language corpora and native comparisons remain required. The frozen original
35-source manifest, 214 GNU tests, 44-case fixture and historical API snapshot
stay pinned. The current API and source gates remain required, with eight
reviewed correction records. The added search-start node
is internal and lives with the strict provider implementation.
