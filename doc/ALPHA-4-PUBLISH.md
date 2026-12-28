# Publishing Icod.Expressions 0.1.0-alpha.4

The release workflow builds one package for .NET 8, 9 and 10. Use the
same full commit SHA for each step and record the workflow run links with
the release. See the [alpha.4 release notes](ALPHA-4-RELEASE.md).

## Qualify the merged commit

1. After the preparation PR merges, record the chosen commit on `main`.
   Check that the library, the in-repository package fixtures and
   `release.yaml` select `0.1.0-alpha.4` and that the workflow uses
   `doc/ALPHA-4-RELEASE.md` for the GitHub prerelease.
2. Verify successful `main.yaml` and `compatibility.yml` **push** runs at
   that SHA. The main workflow requires six native hosts plus the pinned
   Gnulib oracle. Compatibility requires Linux, Windows and macOS. The
   release workflow checks the individual jobs with
   [verify-main-jobs.jq](../.github/scripts/verify-main-jobs.jq) and
   [verify-compatibility-jobs.jq](../.github/scripts/verify-compatibility-jobs.jq).
3. Dispatch `release.yaml` on `main` and confirm the run's head SHA.
   Verify the completed jobs with
   [verify-release-validation-jobs.jq](../.github/scripts/verify-release-validation-jobs.jq).
   Metadata, all six native validation jobs and the package job must pass.
   Both package publishers and the GitHub release job must be skipped.
4. Check the 10,575 managed outcomes per runtime, the frozen extraction and
   public API checks, the native oracle results and the isolated-feed package
   smoke tests. In the package job, verify that the full C-locale sweep passed
   on all three runtimes and that there is one
   `Icod.Expressions.0.1.0-alpha.4.nupkg` containing the reviewed nuspec,
   README and library DLL for each target. Record the package hash from that
   job with the commit and run links.

If `main` advances before dispatch, repeat qualification for the commit that
the dispatch actually checks.

## Tag and verify publication

1. Create `v0.1.0-alpha.4` at the qualified SHA through the GitHub connector.
   The tag run verifies the version, main ancestry and prerequisite jobs,
   then repeats Release validation and packaging.
2. Verify that NuGet.org and GitHub Packages each received the package from
   the tag run. After both publishers succeed, the workflow creates a GitHub
   prerelease with the alpha.4 notes, the nupkg and `SHA256SUMS.txt`.
3. Check the release assets with `sha256sum -c SHA256SUMS.txt`. Restore
   exactly `[0.1.0-alpha.4]` from NuGet.org in a fresh package cache and run
   the package smoke sample on .NET 8, 9 and 10. Record the release and
   package URLs with the tag run. A published NuGet version is immutable.
