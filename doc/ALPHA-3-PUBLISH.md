# Publishing 0.1.0-alpha.3

The [release notes](ALPHA-3-RELEASE.md) describe this GNU/POSIX candidate and
its retained limits. This PR prepares the version and publishing configuration;
it does not establish that a package has already been published.

## Exact-commit qualification

1. Merge the release-preparation PR. Record the chosen main SHA. Confirm
   `0.1.0-alpha.3` in the library, package consumers/bridges and release workflow,
   and `ALPHA-3-RELEASE.md` as the workflow's release-note source.
2. Require successful `main.yaml` and `compatibility.yml` **push** runs for that
   exact SHA on main. Check every job with
   `.github/scripts/verify-main-jobs.jq` and
   `.github/scripts/verify-compatibility-jobs.jq`. Earlier PR or other-commit
   evidence is supplementary. The main run includes the pinned GNU native job.
3. Dispatch `release.yaml` on main through the GitHub connector. Its metadata
   job verifies main ancestry, reviewed version and successful exact-commit
   prerequisite runs. The manual path performs Release validation and packaging
   without publishing packages or creating a GitHub release.
4. Require that dispatch to pass at the chosen SHA. Validate its jobs with
   `.github/scripts/verify-release-validation-jobs.jq`: metadata, six native
   OS/architecture hosts and package must pass; the two publishers and GitHub
   release job must be skipped. Each validation host builds/tests .NET 8, 9 and
   10, checks the full test-result contract and runs the exact package consumer.
5. Record the commit and main, compatibility and manual-release run/job links.
   Check the 10,120-outcome contract on each runtime, including 443 diagnostic
   outcomes; preserved extraction/API/source checks; Linux POSIX observations;
   macOS shortest observations; and isolated-feed package results. The package
   job must verify one `Icod.Expressions.0.1.0-alpha.3.nupkg`, its nuspec/README
   and only the expected net8.0/net9.0/net10.0 library DLLs. Windows 10 x64
   remains a maintainer-local validation target, separate from hosted CI.

If main advances, verify the chosen release commit explicitly. Do not transfer
successful evidence to another SHA or treat pending tag checks as pre-tag
qualification. No numeric completion percentage or complete-conformance claim
is implied by these bounded checks.

## Tag and publication

Create `v0.1.0-alpha.3` at the qualified main SHA through the GitHub connector.
Only the reviewed version is accepted by release metadata. Tag-triggered CI
rechecks ancestry, version and prerequisites, repeats Release validation and
verifies the exact candidate before publishing it.

NuGet trusted publishing uses owner `uniblab`, package `Icod.Expressions`,
workflow `release.yaml`, environment `Release` and `NUGET_USER` to select its
short-lived OIDC credential. GitHub Packages receives the same artifact using
the workflow token. After both publishers succeed, the workflow creates a
GitHub prerelease with the reviewed alpha.3 notes, nupkg and SHA256SUMS. It does
not mark the alpha as latest stable.

After publication, verify the package/checksum against the recorded release
commit and restore exactly `0.1.0-alpha.3` from NuGet in a clean public-API
consumer. Record the package and release URLs. NuGet versions are immutable;
`--skip-duplicate` only supports retrying a partial publication of the same
artifact. Corrections require a new version. Consumer migration and any PCRE
release remain separate work.
