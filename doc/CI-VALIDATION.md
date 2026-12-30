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
runtime. Linux x64 also verifies that changing, removing or duplicating
any locale manifest or data notice causes package validation to fail.

| Trigger | Configuration | Additional checks |
|---|---|---|
| Pull request | Staging | Pinned Gnulib oracle and Linux build-script tests |
| Push to `main` | Release | Pinned Gnulib oracle, three-platform compatibility and build-script tests |
| Manual release validation | Release | Qualify the exact main commit, validate one release artifact and skip all publishing jobs |
| Reviewed version tag | Release | Qualify the same commit and publish the verified artifact after all six native jobs pass |

Linux x64 also checks the A05 identities, glibc comparisons and compiled
public API. Both macOS jobs independently check the bounded Issue 8 shortest
corpus with their system regex implementation. Linux x64 and both macOS jobs
also run the portable [POSIX capture-result oracle](POSIX-CAPTURE-RESULTS.md),
including actual `REG_NOSUB` calls and sentinel-register checks.
The separate [Gnulib oracle](CI-GNULIB-ORACLE-HOST.md) stays on
Ubuntu 24.04 because its frozen source requires `S_TYPEISTMO`. The release
workflow requires all seven main jobs and the three compatibility jobs to
succeed at the release commit.

All six jobs run the compact [C-locale checks](POSIX-C-LOCALE.md).
On manual release validation and reviewed tags, the Linux package job also
runs the full ASCII range and capture enumeration on .NET 8, 9 and 10
before packing the artifact.

On Windows 10 x64, install the x64 SDKs and run `build.cmd` from the
repository root. The local Debug build tests all three frameworks and
validates the multi-target package. See the [test result checks](CI-TEST-RESULTS-DESIGN.md)
for how CI verifies each runtime.
