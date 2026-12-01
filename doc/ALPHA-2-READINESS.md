# Next alpha readiness checkpoint

The recommended next version is **0.1.0-alpha.2**, after the terminal-control
and script-run partial operation has been reviewed and merged. This document
defines the checkpoint; it is not release authorization or evidence that a
particular commit has passed release qualification. The project version and
release workflow currently still select alpha.1.

## Required scope

The checkpoint is a reviewed partial operation covering terminal controls and
ordinary/atomic script runs in both native widths, together with an explicit
decision to resolve or retain every remaining partial admission gate. Iteration,
substitution, public PCRE APIs and stable-release completion are later roadmap
work; they are not prerequisites for this alpha.

The package's public surface remains the inherited GNU/POSIX providers and
their string/byte contracts. PCRE byte and word engines, their partial results
and the friend-assembly package probes remain internal. An alpha.2 announcement
must describe this as internal engine progress, without promising a public PCRE
consumer API. Known POSIX/GNU differences and bounded conformance claims remain
visible. [Extraction baseline](Icod.Expressions-A05-Final-Candidate.md)

## Retained admission decisions

| Gate | Decision for the checkpoint |
|---|---|
| Quantified extended-class expressions in partial calls | Retain UnsupportedMatchMode, including unreachable or script-wrapped occurrences, pending independent EOF qualification. |
| ACCEPT with selected-capture calls | Retain byte partial deferral and existing broad word compile rejection while native interpreter INTERNAL (-44) differs from JIT. |
| Assertions, calls, conditions, cuts/marks and terminals/scripts | Retain NoStartOptimize plus interpreter dispatch (source NO_JIT or call-time Anchored). |
| Consumption after an end assertion | Retain NoStartOptimize plus interpreter dispatch. |
| Left-context partials with interpreter anchoring | Retain NoStartOptimize until native first-unit/bitmap study is qualified. |
| Optimized unanchored regex FirstLine partials | Retain existing NoStartOptimize, NO_JIT or anchoring requirement pending cross-host start-study evidence. |
| Raw bounded greedy ALLANY partials | Retain source NO_JIT or per-call anchoring. |
| Word COMMIT with first-unit proof only in a positive assertion | Retain the existing compile rejection pending required-unit/bitmap qualification. |
| Compiled-EndAnchored ordinary-dot star/ACCEPT inference | Retain the existing word rejection pending a cross-host native JIT contract. EndAnchored partial calls remain invalid. |

Each decision must have current tests and accurate operation documentation.
Retaining these gates is an explicit alpha limitation, not a requirement to
finish general matching or optimize every native dispatch before releasing.
[Terminal/script operation](PCRE-TERMINAL-SCRIPT-PARTIAL.md)

## Release preparation and exact-commit evidence

1. Merge the reviewed terminal/script increment and reconcile this checklist
   with the resulting main roadmap. Review any changes to the public or internal
   API snapshots, frozen source identities, v1 profiles or frozen native corpus;
   otherwise require those contracts to remain unchanged.
2. Prepare a separate release PR setting the package to 0.1.0-alpha.2, updating
   release.yaml's alpha.1-only tag guard and messages, and adding current release
   notes and publish instructions. Keep the alpha.1 record historical. Verify
   version/tag/package consistency, main ancestry, exact-commit prerequisites,
   immutable package handling and the prerelease publication path.
3. At the proposed release commit, require successful main Release CI and all
   jobs required by its verifier, plus post-merge compatibility CI (frozen A05
   comparison, old-client forwarding and source-pinned consumer bridge). Check
   the exact SHA and each job; evidence from an earlier PR head is insufficient.
4. Require passing candidate package consumers, including all 49 PCRE records
   and the terminal/script 320 protocols, input views, cancellation and reuse.
   Restore the candidate from its isolated feed/cache. Verify its version,
   nuspec, target frameworks and accurate public-versus-internal package scope.
5. Verify release prerequisites for the same SHA, including the six-host Release
   validation matrix and publish metadata checks. Record which checks run before
   tagging and which are enforced by release.yaml after a tag; do not describe
   pending tag-triggered validation as already successful.
6. Recommend the version with an immutable commit link, exact-commit validation
   links, package-consumer evidence and remaining alpha limitations. Publish
   only through the reviewed release workflow, then verify a clean installation
   of the immutable published package.

PR validation stays .NET 8/Linux x64. Broader main, compatibility and release
requirements are independent of that faster PR policy. No version bump, tag,
publication or consumer migration is performed by the terminal/script PR.
[Historical alpha.1 sequence](ALPHA-RELEASE.md) · [Roadmap](PCRE-ROADMAP-STATUS.md)
