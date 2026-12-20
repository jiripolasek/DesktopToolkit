#requires -Version 7.4

$ErrorActionPreference = 'Stop'
$folder = [IO.Directory]::CreateTempSubdirectory('toolkit-tag-tests-')
$entry = Join-Path $folder.FullName 'Tag-Release.ps1'
$sha = 'a' * 40
$repo = @{ full_name = 'example/toolkit' }
$prData = @{
    merged = $true; merge_commit_sha = $sha
    head = @{ ref = 'feature/release-v1.2.3-preview.10'; repo = $repo }
    base = @{ ref = 'main'; repo = $repo }
}
$expectedTag = 'v1.2.3-preview.10'
$actions = [Collections.Generic.List[string]]::new()
$remoteRefs = '[]'
$oldVersion = '1.2.3-preview.9'
$hosted = $env:GITHUB_ACTIONS
$fingerprint = '5CC3DCD680DC401861A93978D03F638CD9398C31'
$tagName = $expectedTag
$target = $sha
$tagObject = 'b' * 40

function gh {
    $global:LASTEXITCODE = 0
    switch ($args[1]) {
        'repos/example/toolkit/pulls/42' { $prData | ConvertTo-Json -Depth 5 }
        "repos/example/toolkit/git/matching-refs/tags/$expectedTag" { $remoteRefs }
        default { throw "Unexpected gh request: $args" }
    }
}

function git {
    $global:LASTEXITCODE = 0
    switch ($args[2]) {
        'merge-base' {
            if ($args[4] -cne $sha -or $args[5] -cne 'refs/remotes/origin/main') { throw 'Wrong ancestry check.' }
            if ($unreachable) { $global:LASTEXITCODE = 1 }
        }
        'archive' {
            if ($args[5] -cne $sha) { throw 'Expected to inspect the merged commit.' }
            [IO.Compression.ZipFile]::CreateFromDirectory($fixture.FullName, $args[4].Substring('--output='.Length))
        }
        'show' { "<Project><PropertyGroup><Version>$oldVersion</Version></PropertyGroup><PropertyGroup /></Project>" }
        'tag' {
            if ($args[3] -eq '--list') { return }
            if ($args[3] -cne '-s' -or $args[4] -cne $expectedTag -or $args[-1] -cne $sha) { throw 'Wrong tag or commit.' }
            $actions.Add('sign')
        }
        'rev-parse' {
            if ($args[4] -cne "refs/tags/$expectedTag^{tag}") { throw 'Expected an annotated tag lookup.' }
            if ($lightweight) { $global:LASTEXITCODE = 1 } else { $tagObject }
        }
        'cat-file' {
            if ($args[3] -ne 'tag' -or $args[4] -cne $tagObject) { throw 'Expected signed tag metadata.' }
            "object $target"; 'type commit'; "tag $tagName"
        }
        'verify-tag' {
            if ($args[3] -ne '--raw' -or $args[4] -cne $tagObject) { throw 'Expected the signed object.' }
            $actions.Add('verify')
            if ($badSignature) { $global:LASTEXITCODE = 1 }
            "[GNUPG:] VALIDSIG $fingerprint 2026-12-12"
        }
        'push' {
            if (($args[3..($args.Count - 1)] -join ' ') -cne "origin refs/tags/$expectedTag") { throw 'Unexpected push.' }
            $actions.Add('push')
        }
        default { throw "Unexpected git call: $args" }
    }
}

function Assert-Blocked([string]$Message) {
    try { & $entry -PullRequest 42 -Repository example/toolkit -Push } catch {
        if ($_.Exception.Message -like $Message) { return }
        throw
    }
    throw "Expected an error matching $Message."
}

try {
    Copy-Item -LiteralPath "$PSScriptRoot/../Tag-Release.ps1" -Destination $entry
    foreach ($file in 'Get-ReleaseCandidate.ps1', 'Get-ReleaseNotes.ps1', 'Test-ReleaseTag.ps1') {
        Copy-Item -LiteralPath "$PSScriptRoot/../$file" -Destination $folder.FullName
    }
    $fixture = $folder.CreateSubdirectory('fixture')
    $galleryPath = Join-Path $fixture.CreateSubdirectory('gallery/app').FullName 'JPSoftworks.DesktopToolkit.Gallery.csproj'
    $logPath = Join-Path $fixture.FullName 'CHANGELOG.md'
    @'
param($Tag, $Commit, $Repository, $PackageDirectory, $SourceRoot)
if ($Tag -cne $expectedTag -or $Commit -cne $sha -or !(Test-Path "$SourceRoot/CHANGELOG.md")) { throw 'Wrong CI inputs.' }
if ($missingAssets) { throw 'Missing release-assets.' }
[pscustomobject]@{packageId='Example.First'}
[pscustomobject]@{packageId='Example.Last'}
'@ | Set-Content -LiteralPath (Join-Path $folder.FullName 'Get-ValidatedReleasePackage.ps1')
    @'
param($PackagePath)
$collision -and $PackagePath.EndsWith('Example.Last.1.2.3-preview.10.nupkg')
'@ | Set-Content -LiteralPath (Join-Path $folder.FullName 'Test-PackagePublication.ps1')

    $env:GITHUB_ACTIONS = 'true'
    Assert-Blocked 'Sign and push release tags locally.'
    $env:GITHUB_ACTIONS = 'false'
    $prData.merged = $false
    Assert-Blocked 'Expected a release PR*'
    $prData.merged = $true
    $prData.head.repo = @{ full_name = 'fork/toolkit' }
    Assert-Blocked 'Expected a release PR*'
    $prData.head.repo = $repo
    $prData.head.ref = 'feature/unrelated'
    Assert-Blocked 'Expected a release PR*'
    $prData.head.ref = "feature/release-$expectedTag"
    $unreachable = $true
    Assert-Blocked 'Cannot confirm *'
    $unreachable = $false
    $remoteRefs = '[{"ref":"refs/tags/v1.2.3-preview.10"}]'
    Assert-Blocked 'Tag * already exists.'
    $remoteRefs = '[{"ref":"refs/tags/v1.2.3-preview.100"}]'
    Set-Content $galleryPath '<Project />'
    Assert-Blocked 'Gallery version must match *'
    Set-Content $galleryPath '<Project><PropertyGroup><Version>1.2.3-preview.10</Version></PropertyGroup><PropertyGroup /></Project>'
    $oldVersion = '1.2.3'
    Assert-Blocked 'The release PR cannot lower *'
    $oldVersion = '1.2.3-preview.9'
    Set-Content $logPath "# Changelog`n`n## 1.2.3-preview.10`n`n<!-- Add release notes before merging. -->"
    Assert-Blocked 'Complete the changelog *'
    Set-Content $logPath "# Changelog`r`n`r`n## 1.2.3-preview.10`r`n`r`n- Change`r`n`r`n## 1.2.3-preview.9"
    $missingAssets = $true
    Assert-Blocked 'Missing release-assets.'
    $missingAssets = $false
    $collision = $true
    Assert-Blocked 'Example.Last * already exists *'
    $collision = $false
    $result = & $entry -PullRequest 42 -Repository example/toolkit
    if ($actions.Count -or $result.Tag -cne $expectedTag -or $result.Commit -cne $sha) { throw 'Unsafe or incorrect dry run.' }
    $oldVersion = $expectedTag.Substring(1)
    $env:GITHUB_ACTIONS = 'true'
    $result = & $entry -PullRequest 42 -Repository example/toolkit
    if ($actions.Count -or $result.Tag -cne $expectedTag -or $result.Commit -cne $sha) { throw 'Cannot verify an unchanged version.' }
    $env:GITHUB_ACTIONS = 'false'
    $lightweight = $true
    Assert-Blocked 'Expected an annotated tag*'
    $lightweight = $false
    $tagName = 'v1.2.3-preview.9'
    Assert-Blocked 'Expected * to name commit *'
    $tagName = $expectedTag
    $target = 'd' * 40
    Assert-Blocked 'Expected * to name commit *'
    $target = $sha
    $trusted = $fingerprint
    $fingerprint = 'C' * 40
    Assert-Blocked 'Cannot verify the signature *'
    if ($actions -contains 'push') { throw 'Pushed a tag with an invalid target or signer.' }
    $fingerprint = $trusted
    $actions.Clear()
    $badSignature = $true
    Assert-Blocked 'Cannot verify the signature *'
    if (($actions -join ',') -cne 'sign,verify') { throw 'Pushed an unverified tag.' }
    $actions.Clear()
    $badSignature = $false
    & $entry -PullRequest 42 -Repository example/toolkit -Push | Out-Null
    if (($actions -join ',') -cne 'sign,verify,push') { throw 'Expected a single signed tag push.' }
    Write-Host 'Passed release PR, exact commit, dry run and signed tag checks.'
} finally {
    $env:GITHUB_ACTIONS = $hosted
    if ($folder.Parent.FullName -eq [IO.Path]::TrimEndingDirectorySeparator([IO.Path]::GetTempPath())) { $folder.Delete($true) }
}
