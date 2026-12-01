# Publishing 0.1.0-alpha.2

The [release notes](ALPHA-2-RELEASE.md) describe the public surface, internal
checkpoint and retained limitations. The [readiness checklist](ALPHA-2-READINESS.md)
defines the required evidence. The alpha.1 [publication record](ALPHA-RELEASE.md)
is historical.

## Before tagging

1. Merge the reviewed release-preparation PR. At the proposed main commit,
   require successful `main.yaml` push CI with all eight jobs accepted by
   `.github/scripts/verify-main-jobs.jq`, plus all three `compatibility.yml`
   jobs accepted by `.github/scripts/verify-compatibility-jobs.jq`. Check the
   exact head SHA, event and branch. Earlier PR-head evidence is supplementary.
2. Confirm version 0.1.0-alpha.2 in the library and candidate consumers. Check
   frozen/API contracts and the accurate public/internal scope. PR validation
   stays .NET 8/Linux x64; the release retains the full matrix.
3. Dispatch `release.yaml` on **main**. A manual run performs metadata checks,
   six-host Release validation and packaging. It never publishes or creates a
   GitHub release. Metadata requires the checkout's exact SHA to be on main and
   requires successful main/compatibility push runs for that same commit.
4. Require the manual run to finish successfully at the proposed SHA. Inspect
   all jobs with `.github/scripts/verify-release-validation-jobs.jq`: metadata,
   six OS/architecture validations and package must pass; both package
   publishers and GitHub release creation must be skipped. The package job
   verifies exactly one versioned nupkg, its README/nuspec and only the expected
   net8.0/net9.0/net10.0 library DLLs. It verifies the exact packed artifact in
   an isolated package consumer, requiring all 49 PCRE records and their
   protocol/view/cancellation/reuse counts.
5. Record immutable commit and exact-commit run/job links, including candidate
   package evidence. If main advances, qualify the chosen commit explicitly;
   do not transfer successful results to a different SHA. Pending tag-triggered
   checks are not evidence of a successful pre-tag run.

The manual validation path can be started with:

```sh
gh workflow run release.yaml --repo uniblab/Icod.Expressions --ref main
```

Identify the resulting workflow_dispatch run by its exact SHA. Verify its jobs
after completion:

```sh
gh api 'repos/uniblab/Icod.Expressions/actions/runs/RUN_ID/jobs?per_page=100' \
  | jq -e -f .github/scripts/verify-release-validation-jobs.jq
```

## Tag and publication

Create `v0.1.0-alpha.2` at the qualified main commit through the repository's
reviewed release process. Only this reviewed tag is accepted for publication.
The tag-triggered `release.yaml` rechecks version, ancestry and exact-commit
main/compatibility prerequisites, repeats the six-host validation and verifies
its packed candidate before either publisher can run.

NuGet trusted publishing retains owner `uniblab`, package `Icod.Expressions`,
workflow `release.yaml` and environment `Release`. `NUGET_USER` selects the
publishing profile; the workflow obtains a short-lived OIDC credential. GitHub
Packages uses the workflow token. Both receive the same package artifact.
After both succeed, GitHub prerelease creation attaches the nupkg and SHA256SUMS
with the reviewed release notes; it does not mark the alpha as latest stable.

Existing immutable package versions are never overwritten. `--skip-duplicate`
supports retrying a partially completed publication; it does not authorize
different package contents under an existing version. A correction needs a new
alpha version and reviewed release preparation.

After publication, verify the package and checksum against the recorded release
commit, install exactly 0.1.0-alpha.2 from NuGet in a clean public-API consumer,
and record the package/release URLs. Consumer migration and production source
retirement remain separate reviews.
