# Build and test coverage

Each workflow runs the same six native jobs. Each job checks the runner
and SDK architecture, builds the solution with C# 13 and runs the entire
suite on .NET 8, 9 and 10. That gives 18 combinations per workflow.

| Platform | x64 | ARM64 |
|---|---|---|
| Ubuntu | `ubuntu-latest` | `ubuntu-26.04-arm` |
| Windows | `windows-latest` | `windows-11-arm` |
| macOS | `macos-26-intel` | `macos-latest` |

The SDK 10 compiler builds all three targets. Each job installs the three
SDKs so that the tests, the 44-case parity runner and the package consumer
can execute on each matching runtime. The consumer restores the verified
package from a local feed in a fresh cache. The [locale checks](LOCALE-PACKAGE.md)
verify six current profiles, five earlier IDs and three collation tables on each
runtime. Linux x64 also tests 70 damaged package copies covering nuspec
metadata, repository identity, dependency groups, XML documentation,
bundled files and extra assemblies.
On that host the [example runner](../samples/RunExamples.ps1) also compiles
each program from the [examples guide](../samples/README.md) and the
[record processing guide](HOWTO-RECORDS.md) against the local package on
.NET 10 and compares the actual output with the adjacent text block.
These checks are separate from the xUnit inventory.

| Trigger | Configuration | Additional checks |
|---|---|---|
| Pull request | Staging | Pinned Gnulib oracle and Linux build-script tests |
| Push to `main` | Release | Pinned Gnulib oracle, three-platform compatibility and build-script tests |
| Manual release validation | Release | Qualify the exact main commit, validate one release artifact and skip all publishing jobs |
| Reviewed version tag | Release | Qualify the same commit and publish the verified artifact after all six native jobs pass |

Linux x64 checks the A05 identities and glibc comparisons. The shared
package consumer step on Linux x64 runs the [public API comparison](../tools/RegularExpressionApiSnapshot/verify-package.sh)
before restoring the candidate. This includes the separate release package
job. The .NET 10 inspection tool loads each target DLL from the archive in
isolation, checks its assembly name and target framework, then compares the
assembly version and all exported types against the [reviewed snapshot](Icod.Expressions-Public-API.txt).
It also checks the packaged [XML documentation](LOCALE-PACKAGE.md#before-restoration)
against the public members of that assembly.
A second check requires the [original types and members](Icod.Expressions-A00-Compiled-API.txt)
to remain present even if the current snapshot changes. See the [1.0 review](BRE-ERE-1.0-AUDIT.md)
for the limits of these checks and local commands.

Both macOS jobs independently check the bounded Issue 8 shortest
corpus with their system regex implementation. Linux x64 and both macOS jobs
also run the portable [POSIX capture-result oracle](POSIX-CAPTURE-RESULTS.md),
including actual `REG_NOSUB` calls and sentinel-register checks.
The separate [Gnulib oracle](CI-GNULIB-ORACLE-HOST.md) stays on
Ubuntu 24.04 because its frozen source requires `S_TYPEISTMO`. The release
workflow requires all seven main jobs and the three compatibility jobs to
succeed at the release commit. The [1.0.0 publishing checklist](1.0.0-PUBLISH.md)
explains how to verify the non-publishing run before tagging.

All six jobs run the compact [C-locale checks](POSIX-C-LOCALE.md).
On manual release validation and reviewed tags, the Linux package job also
runs the full ASCII range and capture enumeration on .NET 8, 9 and 10
before packing the artifact. The package job checks the nuspec repository
commit against the workflow SHA. On tag runs, all three publication jobs
verify their downloads against the SHA-256 of the package tested by the
isolated consumer in that run.

On Windows 10 x64, install the x64 SDKs and run `build.cmd` from the
repository root. The local Debug build tests all three frameworks and
validates the multi-target package. See the [test result checks](CI-TEST-RESULTS-DESIGN.md)
for how CI verifies each runtime.
