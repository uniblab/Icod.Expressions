# Icod.Expressions 0.1.0-alpha.2

This alpha is an internal PCRE engine checkpoint after the original extraction
baseline. The NuGet package targets .NET 8, 9 and 10. Its public APIs remain the
GNU Basic, Extended and Emacs-style providers in the inherited
`Icod.CommandFramework.RegularExpressions` and `.Text` namespaces.

## Changes since alpha.1

The managed internal PCRE engines operate on original byte or 16-bit input,
including UTF8 and strict UTF16. The reviewed complete-match profile covers
captures, references, bounded calls/recursion, assertions, conditions, cuts,
marks, match-start resets, pinned Unicode properties, graphemes, script runs,
extended classes and qualified source/caller policies.

Soft/Hard partial matching now includes terminal controls (ACCEPT/FAIL) and
ordinary/atomic script runs across all four input modes. Existing executor
scopes preserve capture and label rollback, match-start resets, EOF priority,
cancellation and resource limits. The terminal/script increment was reviewed
and merged in [#416](https://github.com/uniblab/Icod.Expressions/pull/416).

The candidate package requires all 49 PCRE result records, including 320
terminal/script protocols, four input views, eight cancellation checks and four
reuse checks. The independent C supplement contains 2,600 protocols. The frozen
public/internal API snapshots, supported v1 profiles, 19,808 native protocols
and inherited A05 extraction contracts are retained.

## Public scope and alpha limitations

PCRE is **internal**. These engines and partial operations have no public PCRE
entry point in this package. Friend-assembly package probes verify internal
delivery; they do not establish a public consumer API. Public PCRE APIs,
iteration, substitution and stable-release qualification remain later work.

The following admission decisions are retained for this alpha:

- Quantified extended-class expressions remain unsupported in partial calls.
- Selected-capture calls combined with ACCEPT remain deferred in byte partial
  calls and rejected by word compilation while native interpreter INTERNAL
  (-44) differs from JIT behavior.
- Assertions, references/calls, conditions, cuts/marks, terminals/scripts and
  consumption after an end assertion retain NoStartOptimize plus interpreter
  dispatch (source NO_JIT or call-time Anchored).
- Left-context partials with interpreter anchoring retain NoStartOptimize.
  Optimized unanchored regex FirstLine and raw bounded greedy ALLANY partials
  retain their documented disabling/interpreter/anchoring policies.
- Word COMMIT whose first-unit proof comes only from a positive assertion, and
  compiled-EndAnchored ordinary-dot star/ACCEPT inference, retain existing
  compile rejections. EndAnchored partial requests remain invalid.

Source, expansion, work and shared-frame ceilings remain bounded. Conformance
evidence covers the reviewed profiles and fixtures, rather than every PCRE
shape. See the [partial operation](https://github.com/uniblab/Icod.Expressions/blob/63c417e5ccd4fe93b8563253d304b9df770b8a85/doc/PCRE-TERMINAL-SCRIPT-PARTIAL.md),
[supported profiles](https://github.com/uniblab/Icod.Expressions/blob/63c417e5ccd4fe93b8563253d304b9df770b8a85/doc/PCRE-SUPPORTED-PROFILES.md) and
[readiness decisions](ALPHA-2-READINESS.md).

The public GNU providers retain the inherited A05 baseline and known limits:
multi-scalar collating elements are unsupported, ERE middle anchors differ from
strict POSIX, and pattern-newline alternation is not a selectable GNU control.
Publishing this alpha does not migrate consumers or remove CommandFramework's
production copy. Its duplicate public type names still require an explicit
consumer migration/type-identity plan. [Extraction baseline](Icod.Expressions-A05-Final-Candidate.md)

Release artifacts and their immutable commit/checksum are attached to the GitHub
prerelease when publication succeeds. NuGet versions are immutable; corrections
require a new prerelease version.
