#requires -Version 7.4

[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidateRange(1, 2147483647)][int]$PullRequest,
    [ValidatePattern('\A[\w.-]+/[\w.-]+\z')][string]$Repository = 'jiripolasek/DesktopToolkit',
    [switch]$Push
)

$ErrorActionPreference = 'Stop'
if ($Push -and $env:GITHUB_ACTIONS -eq 'true') { throw 'Sign and push release tags locally.' }
$root = Split-Path -Parent $PSScriptRoot
$pr = gh api "repos/$Repository/pulls/$PullRequest" | ConvertFrom-Json
if ($LASTEXITCODE) { throw "Cannot read PR #$PullRequest." }
if (!$pr.merged -or $pr.base.ref -cne 'main' -or $pr.base.repo.full_name -ne $Repository -or
    $pr.head.repo.full_name -ne $Repository -or $pr.head.ref -cnotlike 'feature/release-v*') {
    throw "Expected a release PR from feature/release-v<version> merged into $Repository main."
}
$commit = $pr.merge_commit_sha
if ($commit -cnotmatch '\A[a-f0-9]{40}\z') { throw 'Missing release merge commit.' }
git -C $root merge-base --is-ancestor $commit refs/remotes/origin/main
if ($LASTEXITCODE) { throw "Cannot confirm $commit is on main. Fetch main and full history first." }

# Read the merged files as data. Keep running the validators from the current checkout.
$folder = [IO.Directory]::CreateTempSubdirectory('toolkit-tag-')
try {
    $source = Join-Path $folder.FullName 'source'
    $archive = Join-Path $folder.FullName 'source.zip'
    $packages = Join-Path $folder.FullName 'packages'
    $gallery = 'gallery/app/JPSoftworks.DesktopToolkit.Gallery.csproj'
    git -C $root archive --format=zip "--output=$archive" $commit -- components $gallery CHANGELOG.md
    if ($LASTEXITCODE) { throw "Cannot read release sources for $commit." }
    [IO.Compression.ZipFile]::ExtractToDirectory($archive, $source)

    $tag = & "$PSScriptRoot/Get-ReleaseCandidate.ps1" -Branch $pr.head.ref -BaseCommit "$commit^1" -Repository $Repository -SourceRoot $source
    $version = $tag.Substring(1)
    $options = @{ Tag = $tag; Commit = $commit; Repository = $Repository; PackageDirectory = $packages; SourceRoot = $source }
    $catalog = @(& "$PSScriptRoot/Get-ValidatedReleasePackage.ps1" @options)
    if (!$catalog.Count) { throw 'Expected validated release packages.' }
    foreach ($component in $catalog) {
        $path = Join-Path $packages "$($component.packageId).$version.nupkg"
        if (& "$PSScriptRoot/Test-PackagePublication.ps1" -PackagePath $path) {
            throw "$($component.packageId) $version already exists on NuGet.org. Resume an existing release from its workflow."
        }
    }
} finally {
    if ($folder.Parent.FullName -eq [IO.Path]::TrimEndingDirectorySeparator([IO.Path]::GetTempPath())) { $folder.Delete($true) }
}

Write-Host "Verified $tag at $commit for PR #$PullRequest."
if ($Push) {
    git -C $root tag -s $tag -m "JPSoftworks Desktop Toolkit $version" $commit
    if ($LASTEXITCODE) { throw "Cannot sign $tag." }
    & "$PSScriptRoot/Test-ReleaseTag.ps1" -Tag $tag -Commit $commit
    git -C $root push origin "refs/tags/$tag"
    if ($LASTEXITCODE) { throw "Cannot push $tag. Inspect the local tag before retrying." }
}
[pscustomobject]@{ Tag = $tag; Commit = $commit }
