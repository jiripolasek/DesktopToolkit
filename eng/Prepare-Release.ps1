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
if ($next -le [semver]$previous) { throw "Version $Version must be newer than $previous." }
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
    $edits[$file] = $content.Replace($old, "<Version>$Version</Version>")
}

foreach ($file in 'README.md', 'components/Controls/src/README.md') {
    $content = [IO.File]::ReadAllText((Join-Path $root $file))
    $edits[$file] = $content.Replace("--version $previous", "--version $Version").Replace("controls/v$previous", "controls/$tag")
}

$changelog = [IO.File]::ReadAllText((Join-Path $root 'CHANGELOG.md'))
$nl = if ($changelog.Contains("`r`n")) { "`r`n" } else { "`n" }
$header = "# Changelog$nl$nl"
if (!$changelog.StartsWith($header) -or $changelog.Split("`n").Trim() -contains "## $Version") {
    throw "Expected a changelog with no existing section for $Version."
}

$history = $changelog.Substring($header.Length)
$notes = ''
if ($history -match '\A## Unreleased[ \t]*(?:\r?\n|\z)') {
    $sections = $history.Substring($Matches[0].Length) -split '(?m)(?=^## )', 2
    $notes = $sections[0].Trim("`r`n")
    $history = [string]$sections[1]
}
if ($history -match '(?m)^## Unreleased[ \t]*\r?$') {
    throw 'Expected a single Unreleased section at the top of the changelog.'
}

if (!$SkipNotes) {
    git -C $root merge-base --is-ancestor "refs/tags/v$previous" HEAD
    if ($LASTEXITCODE) { throw "Fetch the v$previous tag and full history or use -SkipNotes." }
    $subjects = @(git -C $root log --first-parent --reverse --format=%s "refs/tags/v$previous..HEAD" --)
    if ($LASTEXITCODE -or !$subjects.Count) { throw "No release notes found since v$previous. Use -SkipNotes to write them manually." }
    $draft = ($subjects | ForEach-Object { "- $_" }) -join $nl
    $notes = if ($notes) { "$draft$nl$nl$notes" } else { $draft }
}
if ([string]::IsNullOrWhiteSpace($notes)) { $notes = '<!-- Add release notes before merging. -->' }
$edits['CHANGELOG.md'] = "$header## $Version$nl$nl$notes$nl$nl$history"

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
$additions = foreach ($file in $edits.Keys) {
    $bytes = [Text.Encoding]::UTF8.GetBytes($edits[$file].ReplaceLineEndings("`n"))
    @{ path = $file; contents = [Convert]::ToBase64String($bytes) }
}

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
Update $($catalog.Count) packages and the Gallery to $Version.

- [ ] Review CHANGELOG.md for breaking changes, migration steps and upgrade requirements.
- [ ] Check the install examples and component guides against the new version.

After merging, wait for full CI on the merge commit before tagging.
"@
gh pr create --repo $Repository --base main --head $branch --draft --title $title --body $body
if ($LASTEXITCODE) { throw "Open a draft PR from $branch into main manually." }
