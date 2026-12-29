#requires -Version 7.4

[CmdletBinding(DefaultParameterSetName = 'Local')]
param(
    [Parameter(Mandatory)][string]$Version,
    [switch]$SkipNotes,
    [Parameter(Mandatory, ParameterSetName = 'PullRequest')][switch]$OpenPullRequest,
    [Parameter(Mandatory, ParameterSetName = 'PullRequest')][string]$Repository
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$next = $Version -as [semver]
if (!$next -or $next.ToString() -cne $Version -or $Version.Contains('+')) {
    throw 'Enter a semantic version such as 0.1.0-preview.6 without a v prefix or build metadata.'
}

$catalog = @(& "$PSScriptRoot/Get-Components.ps1")
$previous = $catalog[0].version
$reuse = $Version -ceq $previous
if (!$reuse -and $next -le [semver]$previous) { throw "Version $Version cannot precede $previous." }
$tag = "v$Version"
$existing = git -C $root tag --list $tag
if ($LASTEXITCODE) { throw 'Cannot list release tags.' }
if ($existing) { throw "Tag $tag already exists." }
if ($OpenPullRequest) {
    $changes = git -C $root status --porcelain
    if ($LASTEXITCODE -or $changes) { throw 'Start with a clean checkout to open a release PR.' }
}

# Validate all inputs before changing files. Preserve XML formatting and line endings.
$edits = [ordered]@{}
$manifests = foreach ($component in $catalog) {
    $component.project -creplace '/src/[^/]+\.csproj$', '/component.props'
}
$gallery = 'gallery/app/JPSoftworks.DesktopToolkit.Gallery.csproj'
foreach ($file in @($manifests) + $gallery) {
    $content = [IO.File]::ReadAllText((Join-Path $root $file))
    $old = "<Version>$previous</Version>"
    if ($content.Split($old, [StringSplitOptions]::None).Count -ne 2) {
        throw "Expected one $old in $file."
    }
    if (!$reuse) { $edits[$file] = $content.Replace($old, "<Version>$Version</Version>") }
}

# Store builds advance independently of the toolkit prerelease suffix.
$appx = 'gallery/app/Package.appxmanifest'
$content = [IO.File]::ReadAllText((Join-Path $root $appx))
$identity = ([xml]$content).Package.Identity.Version
$storeVersion = $identity -as [version]
if (!$storeVersion -or $storeVersion.ToString() -cne $identity -or $storeVersion.Revision -ne 0 -or
    $storeVersion.Major -gt [uint16]::MaxValue -or $storeVersion.Minor -gt [uint16]::MaxValue -or $storeVersion.Build -gt [uint16]::MaxValue) {
    throw "Expected a Gallery Store version of the form major.minor.build.0 in $appx."
}
if (!$reuse) {
    if ($storeVersion.Build -eq [uint16]::MaxValue) { throw "Cannot advance Gallery Store version $identity. Choose a new major or minor version." }
    $attributes = [regex]::Matches($content, '<Identity\b[^>]*?\sVersion\s*=\s*"([^"]+)"')
    if ($attributes.Count -ne 1 -or $attributes[0].Groups[1].Value -cne $identity) { throw "Expected one Identity version in $appx." }
    $value = $attributes[0].Groups[1]
    $updatedVersion = [version]::new($storeVersion.Major, $storeVersion.Minor, $storeVersion.Build + 1, 0)
    $edits[$appx] = $content.Remove($value.Index, $value.Length).Insert($value.Index, $updatedVersion.ToString())
}

$changelog = [IO.File]::ReadAllText((Join-Path $root 'CHANGELOG.md'))
$nl = if ($changelog.Contains("`r`n")) { "`r`n" } else { "`n" }
$header = "# Changelog$nl$nl"
if (!$changelog.StartsWith($header)) { throw 'Expected a changelog starting with # Changelog.' }

$history = $changelog.Substring($header.Length)
$notes = ''
$heading = if ($reuse -and $history.StartsWith("## $Version$nl")) { $Version } else { 'Unreleased' }
if ($history -match ("\A## " + [regex]::Escape($heading) + '[ \t]*(?:\r?\n|\z)')) {
    $sections = $history.Substring($Matches[0].Length) -split '(?m)(?=^## )', 2
    $notes = $sections[0].Trim("`r`n")
    $history = [string]$sections[1]
}
if ($history -match '(?m)^## Unreleased[ \t]*\r?$') {
    throw 'Expected a single Unreleased section at the top of the changelog.'
}
if ($history.Split("`n").Trim() -contains "## $Version") {
    throw "Unexpected or duplicate changelog section for $Version."
}

if (!$SkipNotes) {
    $baseline = git -C $root describe --first-parent --tags --abbrev=0 --match 'v[0-9]*' HEAD
    if ($LASTEXITCODE -or !$baseline -or !($baseline.Substring(1) -as [semver])) {
        throw 'Fetch the previous release tag and full history or use -SkipNotes.'
    }
    if ($next -le [semver]$baseline.Substring(1)) { throw "Version $Version must be newer than $baseline." }
    $subjects = @(git -C $root log --first-parent --reverse --format=%s "refs/tags/$baseline..HEAD" --)
    if ($LASTEXITCODE -or !$subjects.Count) { throw "No release notes found since $baseline. Use -SkipNotes to write them manually." }
    $draft = ($subjects | ForEach-Object { "- $_" }) -join $nl
    if ($notes -cne $draft -and !$notes.StartsWith("$draft$nl$nl")) {
        $notes = if ($notes) { "$draft$nl$nl$notes" } else { $draft }
    }
}
if ([string]::IsNullOrWhiteSpace($notes)) { $notes = '<!-- Add release notes before merging. -->' }
$updated = "$header## $Version$nl$nl$notes$nl$nl$history"
if ($updated -cne $changelog) { $edits['CHANGELOG.md'] = $updated }
if (!$edits.Count -and $OpenPullRequest) {
    throw 'No changes for a release PR. Enable draft notes or prepare a reviewed changelog change locally.'
}

foreach ($file in $edits.Keys) {
    [IO.File]::WriteAllText((Join-Path $root $file), $edits[$file])
}
& "$PSScriptRoot/Get-Components.ps1" -Tag $tag | Out-Null
Write-Host "Prepared $tag for $($catalog.Count) packages and the Gallery."
if (!$OpenPullRequest) { return }

$base = git -C $root rev-parse HEAD
if ($LASTEXITCODE) { throw 'Cannot resolve the release base commit.' }
$branch = "feature/release-$tag"
$title = "Prepare release $tag"
if ($reuse) {
    & "$PSScriptRoot/Get-ReleaseCandidate.ps1" -Branch $branch -BaseCommit $base -Repository $Repository -CheckNuGet | Out-Null
}
$additions = @(foreach ($file in $edits.Keys) {
    $bytes = [Text.Encoding]::UTF8.GetBytes($edits[$file].ReplaceLineEndings("`n"))
    @{ path = $file; contents = [Convert]::ToBase64String($bytes) }
})

# GitHub signs the commit and checks that the branch has not moved.
$request = @{
    query = 'mutation($input: CreateCommitOnBranchInput!) { createCommitOnBranch(input: $input) { commit { url } } }'
    variables = @{
        input = @{
            branch = @{ repositoryNameWithOwner = $Repository; branchName = $branch }
            expectedHeadOid = $base
            message = @{ headline = $title }
            fileChanges = @{ additions = $additions }
        }
    }
}
gh api "repos/$Repository/git/refs" -f "ref=refs/heads/$branch" -f "sha=$base" --silent
if ($LASTEXITCODE) { throw "Cannot create $branch. Check for an existing release PR." }
$request | ConvertTo-Json -Depth 10 -Compress | gh api graphql --input - --jq '.data.createCommitOnBranch.commit.url'
if ($LASTEXITCODE) { throw "Cannot commit to $branch. Inspect the branch before retrying." }
$body = @"
Prepare $($catalog.Count) packages and the Gallery for $Version.

- [ ] Review CHANGELOG.md for breaking changes, migration steps and upgrade requirements.
- [ ] Check the install examples and component guides against the new version.

After merging, wait for full CI and release verification before signing the tag locally.
"@
gh pr create --repo $Repository --base main --head $branch --draft --title $title --body $body
if ($LASTEXITCODE) { throw "Open a draft PR from $branch into main manually." }
