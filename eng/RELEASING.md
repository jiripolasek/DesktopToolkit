# Releasing the toolkit

One locally signed Git tag releases every package in the catalog and the Gallery at the same version.
Prepare a release PR, review and merge it, and wait for CI. Sign the release tag locally at the verified merge commit.
GitHub Actions verifies the signer and publishes the CI artifacts to NuGet and GitHub.

## Prepare a release

Review the [upgrade impact and proposed version policy](COMPATIBILITY.md) before
choosing a version. Check API baselines, migrations and [public documentation](COMPONENT-DOCS.md)
as part of the release PR. The preparation script drafts notes and updates package
and Gallery versions only when you choose a newer version. Verify consumer behavior separately.

During preview, public install commands use `--prerelease`. Preparation leaves
the guides unchanged. Check the minimum version beside each new example and
provide local build instructions until that version is published. Before the
first stable release, review the install examples and the
[guide check](Test-ComponentSources.ps1) together.

Include previews in the [upgrade checks](COMPATIBILITY.md#verify-the-upgrade).
Check the approved API against the packed candidate and any prior release
before promoting entries to the shipped baseline. For Core, compare the
compatibility test's assembly list with all shipped friend grants, including
older consumers. Keep the expected list independent of the current grants
so a removed grant fails the test.

Choose a version newer than the last release tag and confirm that no package
has published it on NuGet.org. For example, after `v0.1.0-preview.6`, use
`0.1.0-preview.7` for the next preview. If `main` already contains that unpublished
version, preparation keeps the package and Gallery versions and the existing
first changelog section. The default draft adds first-parent commit subjects since
the last tag above the authored notes. Review and edit that list before merging.

- Run **Actions > Prepare release** on `main` to preview the diff. Only creating
  the draft PR from Actions requires the GitHub App. To do that, clear **Preview the diff**.
- To open the same draft PR locally, use PowerShell 7.4 or later and authenticated
  GitHub CLI. Start from a clean, up-to-date `main` checkout with full history.
  Run the following commands at the repository root. Preparation also edits the
  local checkout. Omit `-OpenPullRequest -Repository jiripolasek/DesktopToolkit`
  for local edits only.

```powershell
git fetch origin main --tags
./eng/Prepare-Release.ps1 -Version 0.1.0-preview.7 -OpenPullRequest -Repository jiripolasek/DesktopToolkit
```

For a new version, collect notes under one `## Unreleased` heading at the top of
`CHANGELOG.md`. Preparation replaces that heading with the version. Turn off commit
subjects or use `-SkipNotes` to keep only the hand-written notes. Complete any placeholder.
If there is no diff, enable commit subjects or open a PR with your own changelog edits
from `feature/release-v<version>`. Preparation never overwrites an existing branch.

CI checks the release PR before starting the Windows jobs. The branch version must
match the Gallery and every package. Downgrades, existing tags, published package
versions and incomplete or duplicate changelog sections fail validation. Review the
install examples and migration notes, mark the PR ready, then merge it.

### Optional GitHub App for creating PRs from Actions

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

**Verify release** runs after successful full CI on `main` for a merged
`feature/release-v<version>` PR. You can also run it from Actions on `main` with
the merged PR number. It checks the exact merge commit, release archive, Git tags
and NuGet availability with read-only permissions. Review the version and commit
in the summary. Actions never signs or pushes a tag.

Use a full checkout with GitHub CLI authenticated, `origin` pointing to this repository
and Git configured for the local OpenPGP release key. Replace `123` with the merged
release PR number. Omit `-Push` for a read-only rehearsal.

```powershell
git fetch origin main --tags
./eng/Tag-Release.ps1 -PullRequest 123 -Push
```

The script repeats verification and creates a signed annotated tag pointing to
the PR's merge commit, even if `main` has advanced. It verifies the signature
before pushing the tag. Only repository admins can
create `v*` tags. Separate rules block updates and deletions for everyone.

**Release toolkit** verifies the annotated tag name, commit and signing fingerprint
with the [public key](https://github.com/jiripolasek.gpg) before publishing.
Keep the private key local. When rotating the signing key, update the fingerprint in
[Test-ReleaseTag.ps1](Test-ReleaseTag.ps1) and the published public key before preparing the release.

The workflow verifies the CI archive digest, all four versioned Gallery ZIPs, and every package's metadata before NuGet publishing. It checks the entire catalog for conflicts and reads the dependency graph from the packed manifests. It uploads independent packages such as Core and Property Editing before waiting for indexing. Each dependent package can follow as soon as its own toolkit dependencies are available. For example, Property Grid needs both Core and Property Editing, while other controls can proceed with Core alone. The Controls bundle waits for all its direct dependencies. The GitHub release includes the same packages, symbols, and Gallery ZIPs. Prerelease tags create GitHub prereleases.

If publication stops partway through, wait for the accepted packages to appear on NuGet.org and rerun the failed jobs. The workflow compares previously published package contents with the validated files, allows for NuGet.org's repository signature, and resumes missing uploads. A conflicting published version requires a new toolkit version.

## Microsoft Store uploads

Preparing a new toolkit version advances the build number in the Gallery manifest once,
for example from `0.1.0.0` to `0.1.1.0`. This keeps preview releases distinct in the Store.
Repeating preparation for the same version preserves the number. Check it against the last
Partner Center submission before tagging.

After tag and CI validation, **Release toolkit** builds the x64 and ARM64 Native AOT packages
in parallel. Both builds must succeed before NuGet publication. Download `gallery-store-x64`
and `gallery-store-ARM64` from the workflow run within seven days. Extract the Actions archives
and submit both `.msixupload` files together in Partner Center for Store signing.

The workflow keeps these unsigned uploads separate from the GitHub release assets and checksums.
[Actions artifacts](https://docs.github.com/en/actions/how-tos/manage-workflow-runs/download-workflow-artifacts)
are accessible to signed-in users with repository read access. The workflow does not submit to the Store.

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

The [Pages workflow](../.github/workflows/pages.yml) publishes independently of
release tags. It combines component guides and APIs from `main` with the site
from `docs`. Check the [hand-written pages](COMPONENT-DOCS.md#github-pages)
against the release candidate, including links to renamed guide sections.
Verify the deployed [catalog](https://desktoptoolkit.jiripolasek.com/catalog/),
Gallery images, package examples and API search before pushing the signed tag.
After publication, confirm new packages are available on NuGet.org before
adding their badges and public install commands.

For a local preview, use Node 24 and PowerShell 7.4 or later. From the library
checkout you want to preview, set `$env:COMPONENTS_ROOT = (Get-Location).Path`.
In the same shell, open the `docs` worktree listed by `git worktree list`, or
create one with `git worktree add ../DesktopToolkit-docs docs`. Run `npm ci` there.

To include the API reference, use Windows with the SDK selected by `global.json`, the .NET 10 runtime,
and Windows SDK 10.0.19041.0. Run `npm run build:api` followed by `npm run build`.
Run `npm run preview` to inspect the built site or `npm run dev` while editing.
