#requires -Version 7.4

[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Branch,
    [Parameter(Mandatory)][ValidatePattern('\A[a-f0-9]{40}(\^1)?\z')][string]$BaseCommit,
    [Parameter(Mandatory)][string]$Repository,
    [string]$SourceRoot = (Split-Path -Parent $PSScriptRoot),
    [switch]$CheckNuGet
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
if ($Branch -cnotmatch '\Afeature/release-v([0-9][0-9A-Za-z.-]*)\z') {
    throw 'Expected a release PR from feature/release-v<version>.'
}
$version = $Matches[1]
$parsed = $version -as [semver]
if (!$parsed -or $parsed.ToString() -cne $version) { throw "Invalid release version $version." }
$tag = "v$version"
$local = git -C $root tag --list $tag
if ($LASTEXITCODE) { throw 'Cannot list local tags.' }
$remote = gh api "repos/$Repository/git/matching-refs/tags/$tag" | ConvertFrom-Json
if ($LASTEXITCODE) { throw 'Cannot list remote tags.' }
if ($local -or $remote.ref -ccontains "refs/tags/$tag") { throw "Tag $tag already exists." }

$gallery = 'gallery/app/JPSoftworks.DesktopToolkit.Gallery.csproj'
$project = [xml](Get-Content -Raw -LiteralPath (Join-Path $SourceRoot $gallery))
$xpath = '/Project/PropertyGroup/Version'
if ($project.SelectSingleNode($xpath).InnerText -cne $version) { throw "Gallery version must match $tag." }
$previous = git -C $root show "$($BaseCommit):$gallery"
if ($LASTEXITCODE) { throw 'Cannot read the previous Gallery version.' }
$before = ([xml]($previous -join "`n")).SelectSingleNode($xpath).InnerText
if (!$before -or ($version -cne $before -and $parsed -le [semver]$before)) {
    throw "The release PR cannot lower the Gallery version from $before."
}
& "$PSScriptRoot/Get-ReleaseNotes.ps1" -Version $version -SourceRoot $SourceRoot | Out-Null

# Local tagging checks the catalog and NuGet against the actual CI archives.
if ($CheckNuGet) {
    . "$PSScriptRoot/NuGetFeed.ps1"
    $catalog = & "$PSScriptRoot/Get-Components.ps1" -Tag $tag -SourceRoot $SourceRoot
    foreach ($component in $catalog) {
        $id = $component.packageId
        $uri = Get-PackageUri $id $version
        $response = Invoke-WebRequest -Method Head -Uri $uri -SkipHttpErrorCheck -TimeoutSec 10
        if ($response.StatusCode -eq 200) { throw "$id $version already exists on NuGet.org." }
        if ($response.StatusCode -ne 404) { throw "Cannot check $id $version on NuGet.org (HTTP $($response.StatusCode))." }
    }
    Write-Host "Checked $tag against $($catalog.Count) packages, the Gallery, changelog, Git tags and NuGet.org."
}
$tag
