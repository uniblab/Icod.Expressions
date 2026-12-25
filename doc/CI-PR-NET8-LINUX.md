# PR validation on Linux x64 and .NET 8

Pull requests use one Ubuntu 24.04 Linux x64 build/test job targeting net8.0.
The full test suite runs without filters, and its result contract still requires every
result to pass, fresh complete identities and the frozen 214 cases from 120
methods. Frozen source and test identities, compiled public API checks, the
GNU/POSIX package consumer, glibc and Gnulib stay on the Linux PR path.
The PCRE conformance suite moved to
[Icod.Expressions.Pcre](https://github.com/uniblab/Icod.Expressions.Pcre).

| Validation path | Targets and hosts |
|---|---|
| Pull request | Linux x64; compile, test and package-consumer execution target net8.0 only |
| Main | Existing six-host library builds for net8/net9/net10 and net10 test execution |
| Release | Existing full-target package and exact-main qualification gates |
| Compatibility | Frozen comparison, forwarding and source-pinned consumer probes on Linux, Windows and macOS after main pushes or manual dispatch |
| Build-script checks | Linux for pull requests; all three operating systems for main pushes |

The runner is pinned to Ubuntu 24.04 because the frozen Gnulib oracle uses
S_TYPEISTMO, unavailable on the ubuntu-26.04 image now selected by
ubuntu-latest. The existing oracle revision, runner script and strict-capture
checks remain unchanged. See [the oracle host record](CI-GNULIB-ORACLE-HOST.md).

C# 13 requires a newer compiler than SDK 8 provides. PR setup installs SDK 10
for compilation and SDK 8 for its runtime/target support. Explicit framework
properties restrict application/test/tool outputs to net8.0; installing SDK
10 does not enable a net10 build in the PR job.

The test project keeps its default net10.0 declaration. PR restore/build use
-p:TargetFrameworks=net8.0. The test runner propagates the selected framework
to the test project's build graph even when running with no-build/no-restore.
The shared result contract defaults to net10.0 and permits explicit net8.0
selection. Net8-only results cannot satisfy an unqualified main/default run.
Invalid selections, malformed policy, missing results, failures, skips and
frozen identity drift remain rejected.

The package action defaults to net10.0 execution and normal multi-target
packing for existing main/release callers. The PR explicitly selects net8.0
and single-framework mode for pack, restore, build and execution. A minimal project with no candidate reference primes SDK framework packs in
the isolated cache before the consumer restores exclusively from the candidate
feed. This handles differing SDK/targeting-pack patch versions without a
public-source fallback for Icod.Expressions. The isolated
candidate contains the net8 library; full release packages retain all three
library targets. No candidate package is published by this PR path.

Full compatibility probes move out of the PR workflow so their pinned
net10 consumers and three-host builds do not extend PR latency. The existing
compatibility job body is retained in compatibility.yml with main-push and
manual triggers. Main/release workflow files and the eight-job main
prerequisite contract are unchanged.

The result/runner qualification adds eight controls for explicit net8
selection, the default net10 path, invalid selection and malformed selectable
framework policy. All 31 earlier controls remain, for 39 checks total.
The complete eight-main-job qualification and thirteen rejection controls
remain unchanged.
