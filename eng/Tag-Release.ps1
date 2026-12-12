#requires -Version 7.4

[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidateRange(1, 2147483647)][int]$PullRequest,
    [ValidatePattern('\A[\w.-]+/[\w.-]+\z')][string]$Repository = 'jiripolasek/DesktopToolkit',
    [switch]$Push
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$pr = gh api "repos/$Repository/pulls/$PullRequest" | ConvertFrom-Json
if ($LASTEXITCODE) { throw "Cannot read PR #$PullRequest." }
if (!$pr.merged -or $pr.base.ref -cne 'main' -or $pr.base.repo.full_name -ne $Repository -or
    $pr.head.repo.full_name -ne $Repository -or $pr.head.ref -cnotmatch '\Afeature/release-v([0-9][0-9A-Za-z.-]*)\z') {
    throw "Expected a release PR from feature/release-v<version> merged into $Repository main."
}
$version = $Matches[1]
$parsed = $version -as [semver]
if (!$parsed -or $parsed.ToString() -cne $version) { throw "Invalid release version $version." }
$tag = "v$version"
$commit = $pr.merge_commit_sha
if ($commit -cnotmatch '\A[a-f0-9]{40}\z') { throw 'Missing release merge commit.' }
git -C $root merge-base --is-ancestor $commit refs/remotes/origin/main
if ($LASTEXITCODE) { throw "Cannot confirm $commit is on main. Fetch main and full history first." }
$local = git -C $root tag --list $tag
if ($LASTEXITCODE) { throw 'Cannot list local tags.' }
$remote = gh api "repos/$Repository/git/matching-refs/tags/$tag" | ConvertFrom-Json
if ($LASTEXITCODE) { throw 'Cannot list remote tags.' }
if ($local -or $remote.ref -ccontains "refs/tags/$tag") { throw "Tag $tag already exists." }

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

    $project = [xml](Get-Content -Raw -LiteralPath (Join-Path $source $gallery))
    $xpath = '/Project/PropertyGroup/Version'
    if ($project.SelectSingleNode($xpath).InnerText -cne $version) { throw "Gallery version must match $tag." }
    $previous = git -C $root show "$commit^1:$gallery"
    if ($LASTEXITCODE) { throw 'Cannot read the previous Gallery version.' }
    $before = ([xml]($previous -join "`n")).SelectSingleNode($xpath).InnerText
    if (!$before -or $parsed -le [semver]$before) { throw "The release PR must increase the Gallery version from $before." }
    $log = Get-Content -Raw -LiteralPath (Join-Path $source 'CHANGELOG.md')
    $section = ($log -split '(?m)^## ', 3)[1] -split '\r?\n', 2
    if ($section.Count -ne 2 -or $section[0] -cne $version -or !$section[1].Trim() -or $section[1].Contains('<!-- Add release notes')) {
        throw "Complete the changelog for $tag before releasing."
    }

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
    git -C $root verify-tag $tag
    if ($LASTEXITCODE) { throw "Cannot verify the signature on $tag." }
    git -C $root push origin "refs/tags/$tag"
    if ($LASTEXITCODE) { throw "Cannot push $tag. Inspect the local tag before retrying." }
}
[pscustomobject]@{ Tag = $tag; Commit = $commit }
