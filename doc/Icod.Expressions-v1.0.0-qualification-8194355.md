# Icod.Expressions v1.0.0 main branch qualification

31 December 2026

**All main branch checks passed** on commit [8194355ab6403bb77c1644cd180a3154a15018f6](https://github.com/uniblab/Icod.Expressions/commit/8194355ab6403bb77c1644cd180a3154a15018f6) from [PR #515](https://github.com/uniblab/Icod.Expressions/pull/515). All 13 push jobs passed, including six native jobs that each tested .NET 8, 9 and 10. The checks cover the [POSIX and GNU BRE/ERE contract](https://github.com/uniblab/Icod.Expressions/blob/8194355ab6403bb77c1644cd180a3154a15018f6/doc/POSIX-GNU-CONFORMANCE-MATRIX.md) for the six built-in locales.

The source tree is `d00c28c2402cb4479a6689f6eb0300457bb7dd8c`. The [release notes](https://github.com/uniblab/Icod.Expressions/blob/8194355ab6403bb77c1644cd180a3154a15018f6/doc/1.0.0-RELEASE.md) and [upgrade guide](https://github.com/uniblab/Icod.Expressions/blob/8194355ab6403bb77c1644cd180a3154a15018f6/doc/COMPATIBILITY.md) describe the stable package and changes from alpha.4.

## Evidence from GitHub Actions

| Workflow | Successful jobs | Checks |
| --- | ---: | --- |
| [main #501](https://github.com/uniblab/Icod.Expressions/actions/runs/53056850956) | 7 | Linux, Windows and macOS on x64 and ARM64, plus the pinned Gnulib oracle |
| [compatibility #220](https://github.com/uniblab/Icod.Expressions/actions/runs/53056850957) | 3 | Frozen CommandFramework parity, old-client forwarding and pinned consumers on Linux, Windows and macOS x64 |
| [test-build-scripts #1018](https://github.com/uniblab/Icod.Expressions/actions/runs/53056851009) | 3 | Result checks, API and source preservation, release metadata, ancestry and publishing conditions |

All three workflows ran on a push to `main` at the commit above. The repository's prerequisite filters accepted the main and compatibility job lists. Each of the **18 native runtime combinations** passed 17,967 tests across 65 required subsets with zero failures and zero skips. That is 323,406 test executions across the matrix. The pinned Gnulib job also verified 28,248 interval and backreference searches and 55 repeated-group span and register cases.

## Package evidence

The following SHA-256 values identify each native job's own `Icod.Expressions.1.0.0.nupkg` as logged by its isolated package consumer. The links open the corresponding job logs.

| Native job | Targets | Consumer runtimes | SHA-256 |
| --- | ---: | --- | --- |
| [Linux ARM64](https://github.com/uniblab/Icod.Expressions/actions/runs/53056850956/job/164292104687) | 3 | 8.0.34, 9.0.23, 10.0.16 | `415d71ecffbdc30785a803df9455d115bbb50e7d8765fa8d28841624f019c3fd` |
| [Linux x64](https://github.com/uniblab/Icod.Expressions/actions/runs/53056850956/job/164292104497) | 3 | 8.0.34, 9.0.23, 10.0.16 | `41c730b2765c0202ac81e8ef6e55fcac16158537723176acefbb6eaf35e27434` |
| [macOS ARM64](https://github.com/uniblab/Icod.Expressions/actions/runs/53056850956/job/164292104776) | 3 | 8.0.34, 9.0.23, 10.0.16 | `f889d6c68e3758b8b75de4de9bff19aab8bcc1cf40a94f5d8248eda9533ddb7f` |
| [macOS x64](https://github.com/uniblab/Icod.Expressions/actions/runs/53056850956/job/164292104714) | 3 | 8.0.34, 9.0.23, 10.0.16 | `6f017a54f18ae62cc5ec5b4531020c3dcc944f643379d9a4b80815909ab60fe0` |
| [Windows ARM64](https://github.com/uniblab/Icod.Expressions/actions/runs/53056850956/job/164292104508) | 3 | 8.0.34, 9.0.23, 10.0.16 | `9383f431bcdccf924afe6142a786ae15572c49aa994ac2584078fc4631963caf` |
| [Windows x64](https://github.com/uniblab/Icod.Expressions/actions/runs/53056850956/job/164292104662) | 3 | 8.0.34, 9.0.23, 10.0.16 | `4bc1be29a16d655e90a5cf3e96e0ab6f4b3bc5b1a00dab1b352f83ccd74152e2` |

The independent Linux x64 build used SDK 10.0.100 and runtimes 8.0.34, 9.0.23 and 10.0.0. Its package SHA-256 was `02070b19b7ea0994ce9aa9e4583cea9b68446a8b236b8ceb57ed8efb49cabb10`. Each build produces its own archive. Compare an artifact with the checksum from the job that produced that artifact.

## Independent checks on the merged source

- A clean Release build completed without warnings or errors. All 17,967 tests passed on each local runtime. The test inventory verifier accepted all three original result files after correcting their filename prefix to `full_`.
- The 44-case extraction baseline and full C-locale enumeration passed on each runtime. The enumeration included 8,323,072 range comparisons and 248,832 two-group searches per runtime.
- The project, release workflow, package and isolated consumer agree on 1.0.0. The package names the exact merge commit and has no package dependencies. The package verifier checked the README, licenses, locale data and target assemblies. It also rejected all 69 damaged package fixtures.
- All three packaged APIs match the reviewed 42-type, 341-member snapshot. All 40 alpha.4 types and their 337 declared members remain present. An existing client compiled against an alpha.4 source build passed with each 1.0.0 assembly without recompilation. Explicit version checks still need to account for the assembly version change to 1.0.0.0.
- XML documentation and the isolated package consumer passed on all targets. All 15 documented examples produced their expected output on .NET 10. The seven README snippets and release-note examples also passed on .NET 8, 9 and 10. All 25 links targeting the future v1.0.0 tag resolved to files and sections in the qualified tree.

## Separate release validation

The [publishing checklist](https://github.com/uniblab/Icod.Expressions/blob/8194355ab6403bb77c1644cd180a3154a15018f6/doc/1.0.0-PUBLISH.md) calls for a [manual release run](https://github.com/uniblab/Icod.Expressions/actions/workflows/release.yaml) on `main` for the chosen commit. That run must show successful metadata, six native jobs and packaging. Both package publishers and the GitHub release job must be skipped. Verify the extracted package against the SHA-256 in that run's package job. Recheck the commit if the branch moves.

This record covers the push workflows and local qualification. Tagging and publication are separate. The workflow triggered by the tag builds the package again and records the publication checksum.
