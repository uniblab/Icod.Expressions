# Next alpha readiness checkpoint

The proposed next version is **0.1.0-alpha.2**. The terminal-control and
script-run partial operation was reviewed and merged in
[#416](https://github.com/uniblab/Icod.Expressions/pull/416). This revision
prepares the version, candidate consumers, release notes and release workflow.
It does not establish that its eventual main commit has passed qualification.
Readiness requires successful main, compatibility and non-publishing release
validation at the exact proposed release SHA. [Publish sequence](ALPHA-2-PUBLISH.md)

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
[Terminal/script operation](https://github.com/uniblab/Icod.Expressions/blob/63c417e5ccd4fe93b8563253d304b9df770b8a85/doc/PCRE-TERMINAL-SCRIPT-PARTIAL.md)

## Release preparation and exact-commit evidence

1. Merge the reviewed terminal/script increment and reconcile this checklist
   with the resulting main roadmap. Review any changes to the public or internal
   API snapshots, frozen source identities, v1 profiles or frozen native corpus;
   otherwise require those contracts to remain unchanged.
2. Review and merge the separate release-preparation PR selecting
   0.1.0-alpha.2 in the package and consumers, the alpha.2 release guard,
   [release notes](ALPHA-2-RELEASE.md) and [publish instructions](ALPHA-2-PUBLISH.md).
   Keep the alpha.1 record historical. Verify version/tag/package consistency,
   main ancestry, exact-commit prerequisites, immutable package handling and
   publication guards. Manual workflow_dispatch on main validates without
   publication; tag pushes select the reviewed publication path.
3. At the proposed release commit, require successful main Release CI and all
   jobs required by its verifier, plus post-merge compatibility CI (frozen A05
   comparison, old-client forwarding and source-pinned consumer bridge). Check
   the exact SHA and each job; evidence from an earlier PR head is insufficient.
4. Require passing candidate package consumers, including all 49 PCRE records
   and the terminal/script 320 protocols, input views, cancellation and reuse.
   Restore the candidate from its isolated feed/cache. Verify its version,
   nuspec, target frameworks and accurate public-versus-internal package scope.
5. Require a successful release.yaml workflow_dispatch run on main at the same
   SHA. Its metadata, six-host Release matrix and package job must pass, while
   both publishers and GitHub release creation must be skipped. Verify this with
   .github/scripts/verify-release-validation-jobs.jq and inspect the exact packed
   candidate's isolated consumer results. The tag-triggered workflow repeats
   validation before publication; pending tag checks are not completed evidence.
6. Recommend the version with an immutable commit link, exact-commit validation
   links, package-consumer evidence and remaining alpha limitations. Publish
   only through the reviewed release workflow, then verify a clean installation
   of the immutable published package.

PR validation stays .NET 8/Linux x64. Broader main, compatibility and release
requirements are independent of that faster PR policy. Release preparation
updates the version and candidate probes. Tagging, publication and production
consumer migration follow their separate qualification steps.
[Historical alpha.1 sequence](ALPHA-RELEASE.md) · [Roadmap](https://github.com/uniblab/Icod.Expressions/blob/63c417e5ccd4fe93b8563253d304b9df770b8a85/doc/PCRE-ROADMAP-STATUS.md)
