# Native soft/hard partial-match contract

## Qualification scope

This checkpoint follows the [complete-match profile freeze](PCRE-SUPPORTED-PROFILES.md)
and qualifies the native reference for the next internal execution work.
The existing managed entry points retain their complete-single-match behavior
and declaration snapshot. The v1 158-source/55-caller manifest and the
347-protocol word package gate remain fixed.

The independent [C oracle](../tests/Pcre/Native/partial-oracle.c) uses both
PCRE2 widths at commit `7978954dbd2efc6f2196869290553cf1871b4ce6`, with
SLJIT `de0259c7aaf36aa40cba8014f3fad3edde9307f9`.
The PCRE.NET 1.6.0 bridge source is pinned at
`09639d45d4c03a8269fa2cde6edc7a7383bbc18c`.
The [pinned partial manual](https://github.com/PCRE2Project/pcre2/blob/7978954dbd2efc6f2196869290553cf1871b4ce6/doc/pcre2partial.3)
and [API manual](https://github.com/PCRE2Project/pcre2/blob/7978954dbd2efc6f2196869290553cf1871b4ce6/doc/pcre2api.3)
provide the reference context.
A separately compiled C executable produced the reviewed
[19,808 protocols](../tests/Pcre/Native/partial-contract.txt), whose
[manifest](../tests/Pcre/Native/partial-contract.json) records the input,
protocol and oracle fingerprints. CI compares the native bridge with these
accepted values; it never refreshes them from a matcher under test.

The [72 source definitions](../tests/Pcre/PcreNativePartialCases.cs) cover
raw8, UTF8, raw16 and UTF16, requested JIT modes 0/1/7, complete/soft/hard/both
match modes, original nonzero/end/invalid starts, and malformed input.
The policy representative crosses eight compiled defaults and all 64 call
masks. [975 focused tests](../tests/Pcre/PcreNativePartialContractTests.cs)
include dispatch, ownership, scalar-coordinate, cancellation and complete-only
controls. These counts describe reviewed native representatives.

## Result data

| Native outcome | Code / data contract |
|---|---|
| Complete M | Positive native return code; Range is reported group zero and Captures contains the full declared vector, including unset groups and signed endpoints. |
| No match N | -1; no Range or capture values. A last-visited native mark may exist. |
| Partial P | -2; Range contains only the first native offset pair. Captures is empty because the other native vector slots are undefined. Declared CaptureCount remains compile metadata. |
| Runtime error X | A distinct negative code, including invalid options/start/UTF or resource exhaustion. No range, captures or mark are materialized. |
| Compile error E | Compile code and original-unit CompileOffset. Matching was not attempted. |

CompileOffset is meaningful only for E. The bridge does not expose native
invalid-subject positions; the zero placeholder on X is not a subject offset.
Existing managed UTF diagnostics retain their independently qualified owning
positions. Negative UTF error numbers can occur in both compile and runtime
phases, so phase and code must remain separate.

All spans use the original visible bytes or UTF16 units. The UTF fixtures
compare both widths through an independent scalar map while keeping the
original offsets. Raw profiles preserve their distinct unit identities.
A partial Range may be empty, and it does not carry ordinary completed-group
values. A complete allowed assertion reset can still report a reversed span.

## Soft and hard decisions

| Reviewed example | Complete | Soft | Hard |
|---|---|---|---|
| abc against ab | N | P at 0:2 | P at 0:2 |
| abc or a against ab | M at 0:1 | M at 0:1 | P at 0:2 |
| a or abc against ab | M at 0:1 | M at 0:1 | M at 0:1 |
| abc or b against ab | M at 1:1 | M at 1:1 | P at 0:2 |
| greedy ab+ against ab | M at 0:2 | M at 0:2 | P at 0:2 |

Soft matching remembers the first partial frontier while continuing to look
for a complete result, including later candidates. Hard matching stops when
that frontier is reached; an earlier completed path still wins. With both
native partial bits set, the hard outcome wins throughout the frozen corpus.
Greedy/lazy/possessive choices, empty alternatives, end assertions, boundaries,
lookarounds, calls, references, conditions and cuts have their own fixtures.

Backslash-K resets a completed reported range but does not reset the partial
frontier. For abc-backslash-K-123 against xabc12, the partial range is 1:5,
covering abc12. Lookbehind context may precede the returned partial range.
The range alone is therefore not a general resumable stream or a sufficient
buffer-retention recipe. Further input requires a fresh match over retained
original input and the required preceding context.

EndAnchored is incompatible with partial mode, whether supplied in compiled
defaults or per-call flags: the native result is BADOPTION (-34). Other call
restrictions retain the reviewed policy combinations. Minimum-length and
required-last-unit rejection shortcuts cannot discard a possible partial
frontier; the short literal and optimizer fixtures exercise that boundary.

## Native dispatch and resources

| Requested JIT flags | Reference behavior |
|---|---|
| 0 | Interpreter. |
| 1 | Complete-mode JIT code; partial calls use interpreter fallback. |
| 7 | Requests complete, soft and hard JIT code. Source NO_JIT and unsupported JIT shapes retain native fallback. |

Aggregate JIT size does not establish that the requested partial code exists.
The simple literal control proves additional partial compilation; depth-limit
controls distinguish complete-only fallback from partial JIT. JIT byte sizes
are platform dependent and excluded from the accepted protocol text.

Match-limit (-47), interpreter depth-limit (-53) and interpreter heap-limit
(-63) results remain errors, separate from partial. JIT does not apply those
interpreter depth/heap counters in the same way. Native counter units remain
independent of deterministic managed work, even when numeric defaults agree.
No native resource directive is newly admitted by this checkpoint.

The oracle's cancellation probe uses native automatic callouts solely to
interrupt reference execution. It verifies precancellation, cancellation at
each observed callout, managed observer exceptions, cleanup and subsequent
queries. Exceptions are caught inside the callback and rethrown after the
native call returns; they never unwind across the C ABI. This supplies test
infrastructure rather than a public executable-callout feature.

## Marks, ownership and bridge

Native complete marks describe the successful path. Native partial/no-match
marks describe the last encountered label, which may differ from a successful
path. Optimizer rejection can avoid visiting a label. The corpus pins explicit
marked partial/full/failing paths and a soft alternative with a different
successful mark. Native no-match marks remain reference data; the current
complete-only managed no-match result still has no match object.

Marks are copied by their native preceding length, in original-width hex.
Unicode and binary-NUL labels are retained without terminator truncation.
This native evidence is separate from existing managed label identity rules;
future result design must make that distinction explicit. Partial offset and
mark strings own their storage after native program/data release.

The test bridge reuses the already qualified 64-bit ABI. Its module selector
now supports width 8 as well as the unchanged default width 16; prior helper
entry points keep their signatures and defaults. New partial queries live in
a separate partial source file, copy bounded original inputs, read only the
defined vector slots for each result, and release resources on all exits.
Input mutation during a test callout, subsequent calls and concurrent queries
retain owned results. Adapter inputs are bounded to 4,096 units independently
of production admission limits.

## Next runtime increment

Implement bounded literal partial matching in all four modes through separate
internal mode/result surfaces, retaining existing complete Match signatures
and their v1 behavior. The result should distinguish complete, partial,
completed no-match and diagnostic failure, with an owned original-unit partial
range and no completed capture vector for P.

Use actual literal-mode fixtures for punctuation, directive/reset text, UTF
folding/restriction, FirstLine, NoStartOptimize, empty source/subject and starts.
Validate partial/EndAnchored combinations explicitly, preserve compile and UTF
diagnostic priority, and preserve deterministic work, cancellation, ownership
and compiled-pattern reuse. Bypass only complete-only candidate proofs that
would lose a partial frontier. Qualify regex partial propagation through
alternatives/assertions/calls/cuts in later bounded increments using this
native corpus. Keep public API publication, iteration, substitution and the
independent admission gates on their existing roadmap paths.
