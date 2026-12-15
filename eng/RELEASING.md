# Releasing the toolkit

One Git tag releases every package in the catalog and the gallery at the same version. Set `Version` in each component's `component.props`, including companion packages under `components/<component>/packages/<companion>/component.props`, and in `gallery/app/JPSoftworks.DesktopToolkit.Gallery.csproj`. Then check the package catalog with `./eng/Get-Components.ps1 -Tag v0.1.0-preview.5`.
The check fails if any version differs from the tag.

## Prepare a release

Review the [upgrade impact and proposed version policy](COMPATIBILITY.md) before
choosing a version. Check API baselines, migrations and [public documentation](COMPONENT-DOCS.md)
as part of the release PR. The preparation script updates selected version strings
and drafts notes. It does not reconcile API baselines or verify consumer behavior.

Include previews in the [upgrade checks](COMPATIBILITY.md#verify-the-upgrade).
Check the approved API against the packed candidate and any prior release
before promoting entries to the shipped baseline. For Core, compare the
compatibility test's assembly list with all shipped friend grants, including
older consumers. Keep the expected list independent of the current grants
so a removed grant fails the test.

Run **Actions > Prepare release** on `main`. Enter a newer version such as `0.1.0-preview.6`. The default dry run shows the diff without using any release credentials. Clear **Preview the diff** to create a draft PR from `feature/release-v0.1.0-preview.6`. The workflow never overwrites an existing branch.

You can collect notes under a single `## Unreleased` heading at the top of `CHANGELOG.md`. Preparation replaces that heading with the new version and keeps the notes. By default it lists first-parent commit subjects since the current catalog tag above those notes. Turn off **Draft changelog entries** or pass `-SkipNotes` to keep only the hand-written notes. If the section is empty or absent, this option leaves a placeholder to complete.

Review the draft changelog and install examples. Mark the PR ready, merge it and wait for full CI on its merge commit.

For local preparation, run `./eng/Prepare-Release.ps1 -Version 0.1.0-preview.6` in a checkout with tags and full history. Add `-SkipNotes` to skip history lookup. This edits the files locally. To also create the PR, start from clean, up-to-date `main` and add `-OpenPullRequest -Repository jiripolasek/DesktopToolkit` with GitHub CLI authenticated.

CI checks `feature/release-v<version>` PRs before starting the Windows jobs. The branch version must be newer than the base Gallery version and match the Gallery and every package in the PR. Complete the first changelog entry and resolve any Git tag or NuGet version conflicts before merging. Tagging checks the merged files and published packages again.

### One-time GitHub setup for creating PRs

1. Install a dedicated GitHub App on this repository only. Grant read and write access to **Contents** and **Pull requests**.
2. Create the `release-automation` environment and restrict deployments to the `main` branch. Set the environment variable `RELEASE_APP_CLIENT_ID` and environment secret `RELEASE_APP_PRIVATE_KEY` (the App's PEM key).
3. Keep the default workflow token read-only. The App creates a [GitHub-signed commit](https://github.blog/changelog/2021-09-13-a-simpler-api-for-authoring-commits/) and opens the PR so [CI starts automatically](https://docs.github.com/en/actions/how-tos/write-workflows/choose-when-workflows-run/trigger-a-workflow).

If PR creation fails after the commit, open a PR from the existing branch. If the commit failed, inspect the branch before removing it and retrying.

## Validate and publish

On pull requests, CI builds the Windows solution, runs the component tests, checks consumer setup and verifies package compatibility for the affected components. [Run selected Native AOT consumers](README.md#package-checks-on-pull-requests) on a PR branch when needed. Component integration suites run in parallel on three WinUI configurations. PRs can restore the NuGet cache. Only `main` saves new entries. The `validate` check requires all applicable [package checks](../.github/workflows/ci-packages.yml) and [integration tests](../.github/workflows/ci-integration-tests.yml) to pass.

On pushes to `main` and manual runs of **CI**, compatibility, Native AOT and .NET 10 WinUI checks run in parallel against the same `ci-packages` archives. The [CI workflow](../.github/workflows/ci.yml) builds both Gallery layouts on separate x64 and ARM64 build jobs. It assembles `release-assets` only after validation passes and all four Gallery ZIPs are present. If an intermediate `ci-packages`, `ci-gallery-x64` or `ci-gallery-ARM64` artifact has expired after seven days, rerun the full workflow.
Run `./eng/Build.ps1 -TestPackage` on Windows to build, test, and pack the complete toolkit locally.
Run `./eng/Publish-Gallery.ps1` to create both gallery downloads in `artifacts/gallery`, or pass `-Platform x64` or `-Platform ARM64` to build one architecture. Native AOT requires the Visual Studio C++ toolchain for the selected architectures.
Pass `-SingleFile` to create ZIPs containing one self-contained Gallery executable and the license notices. The executable extracts its dependencies on first launch.
Before the first release, set the `NUGET_USER` variable to `jiripolasek` in the `nuget` GitHub environment.
Configure NuGet.org trusted publishing for GitHub repository `jiripolasek/DesktopToolkit`, workflow file `release.yml`, and environment `nuget`.
Allow new packages and versions matching `JPSoftworks.DesktopToolkit.*`.

## Tag and publish

Wait for full CI on the release commit on `main` to upload its `release-assets` artifact. If automatic CI skipped that commit because only documentation changed, start the run with `gh workflow run ci.yml --ref main` while that commit is still at the tip of `main`.

Run **Actions > Tag and publish** on `main` and enter the merged release PR number without the #. Leave the dry run checked first. Review the version and commit in the summary, then run again with the box cleared to sign and push the tag. Follow **Release toolkit** for the separate NuGet and GitHub publication.

The PR must come from this repository's `feature/release-v<version>` branch and increase the Gallery version. The checks use its merge commit even if `main` has advanced. They require a completed changelog entry, matching catalog and Gallery versions, a verified full CI archive, an unused tag and unpublished NuGet versions. A dry run uses read-only permissions and needs no signing credentials.

### One-time GitHub setup for signing

1. Install a dedicated GitHub App on this repository with **Contents** read and write access. The App for preparing PRs can also push the tag. Its token lets the tag push [trigger the release workflow](https://docs.github.com/en/actions/how-tos/write-workflows/choose-when-workflows-run/trigger-a-workflow).
2. Restrict the `release-automation` environment to the `main` branch. Set the `RELEASE_APP_CLIENT_ID` variable and `RELEASE_APP_PRIVATE_KEY` secret if not already configured.
3. Use a dedicated OpenPGP signing key. Keep personal keys local. Set the environment variables `RELEASE_SIGNING_FINGERPRINT` (40 hex digits) and `RELEASE_SIGNING_EMAIL` (matching the key). Store the ASCII-armored private key in `RELEASE_SIGNING_KEY` and its optional passphrase in `RELEASE_SIGNING_PASSPHRASE` as environment secrets. For GitHub verification, [register the public key](https://docs.github.com/en/authentication/managing-commit-signature-verification/adding-a-gpg-key-to-your-github-account) with the signing account and verify the email there.

### Local signing

With GitHub CLI authenticated, run `git fetch origin main --tags` from a full checkout and then `./eng/Tag-Release.ps1 -PullRequest 123` with the actual PR number. Add `-Push` to sign with your configured local key and push to `origin` after verification. For a manually prepared release outside the branch convention, select the verified commit before using Git directly.

```powershell
git tag -s v0.1.0-preview.5 -m "JPSoftworks Desktop Toolkit 0.1.0-preview.5" HEAD
git push origin refs/tags/v0.1.0-preview.5
```

The workflow verifies the CI archive digest, all four versioned Gallery ZIPs, and every package's metadata before NuGet publishing. It checks the entire catalog for conflicts and reads the dependency graph from the packed manifests. It uploads independent packages such as Core and Property Editing before waiting for indexing. Each dependent package can follow as soon as its own toolkit dependencies are available. For example, Property Grid needs both Core and Property Editing, while other controls can proceed with Core alone. The Controls bundle waits for all its direct dependencies. The GitHub release includes the same packages, symbols, and Gallery ZIPs. Prerelease tags create GitHub prereleases.

If publication stops partway through, wait for the accepted packages to appear on NuGet.org and rerun the failed jobs. The workflow compares previously published package contents with the validated files, allows for NuGet.org's repository signature, and resumes missing uploads. A conflicting published version requires a new toolkit version.

## GitHub release notes and downloads

The first version section in `CHANGELOG.md` becomes the GitHub release notes. Replace draft commit subjects with the changes that matter to users. Keep migration steps, breaking changes and upgrade requirements in this section. Use repository-relative links such as `components/Markdown/src/README.md` for component guides.

The workflow adds a Gallery download table for both architectures and a `SHA256SUMS` file for the packages, symbols and ZIPs. Before publishing, it compares every uploaded asset, including the checksum file, with its expected SHA-256 digest. If verification fails, inspect the draft for unexpected files and rerun the release job. It reuses matching uploads and leaves published releases unchanged.

## Accessibility and platform verification

Use the gallery or the relevant component's development app for the interactions affected by a release.

- Exercise each changed interaction with the keyboard and Narrator. Check names, state announcements, and where focus goes after dismissal. Examples include choosing a date range, inspecting a chart value, and opening a menu.
- Check text, focus indicators, and layout in High Contrast, at 100% and 200% Windows text scale, with long localized strings and right-to-left layout. For windows and popups, also check movement between monitors with different DPI settings.
- Run the affected packages in a consumer on their minimum supported Windows version and on ARM64. Record the package version, runtime, and architecture exercised.

For `0.1.0-preview.1`, hands-on accessibility and display checks and runtime checks on Windows 10 build 19041 and ARM64 are deferred.

## Documentation site

In the repository's Pages settings, select GitHub Actions as the publishing source. If the `github-pages` environment restricts deployments, allow both `main` and `docs`.

For a local preview, install Node 24 and PowerShell 7. Open the `docs` worktree listed by `git worktree list`, or create one with `git worktree add ../DesktopToolkit-docs docs`. Run `npm ci` in the docs worktree.

To include the API reference, use Windows with the SDK selected by `global.json`, the .NET 10 runtime,
and Windows SDK 10.0.19041.0. Set `COMPONENTS_ROOT` to the library checkout, then run `npm run build:api`.
Run `npm run dev` to start the local preview.
