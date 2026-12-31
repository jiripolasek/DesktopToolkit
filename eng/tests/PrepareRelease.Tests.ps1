#requires -Version 7.4

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$folder = [IO.Directory]::CreateTempSubdirectory('toolkit-prepare-')
$catalog = @(& "$root/eng/Get-Components.ps1")
$original = $catalog[0].version
$lastTag = "v$original"
$baseVersion = $original
$version = "$(([semver]$original).Major + 1).0.0-preview.1"
$gallery = 'gallery/app/JPSoftworks.DesktopToolkit.Gallery.csproj'
$storeManifest = 'gallery/app/Package.appxmanifest'
$storePath = Join-Path $folder.FullName $storeManifest
$storeXml = "<Package>`r`n  <Identity Name=`"Gallery`" Version=`"0.1.0.0`" />`r`n  <Other Version=`"0.1.0.0`" />`r`n</Package>`r`n"
$updatedXml = $storeXml.Replace('Name="Gallery" Version="0.1.0.0"', 'Name="Gallery" Version="0.1.1.0"')
$prepare = Join-Path $folder.FullName 'eng/Prepare-Release.ps1'
$changelogPath = Join-Path $folder.FullName 'CHANGELOG.md'
$fixtureHeader = "# Changelog`n`n"
$previousNotes = "## $original`n`n- Previous release.`n"
$authored = "### Migration`n`n- Update [styles](eng/STYLING-MIGRATION.md)."
$subjects = "- First change (#12)`n- Second change (#13)"
$expectedLog = "$fixtureHeader## $version`n`n$subjects`n`n$previousNotes"
$requests = [Collections.Generic.List[string]]::new()
$lookups = [Collections.Generic.List[string]]::new()
$base = 'b' * 40
$check = {
    & "$root/eng/Get-ReleaseCandidate.ps1" -Branch "feature/release-v$version" -BaseCommit $base -Repository example/toolkit -SourceRoot $folder.FullName -CheckNuGet
}

function git {
    $global:LASTEXITCODE = 0
    switch ($args[2]) {
        'tag' { if ($tagExists) { "v$version" } }
        'describe' {
            if ($args -notcontains '--first-parent' -or $args -notcontains '--tags') { throw 'Expected release history.' }
            $lastTag
        }
        'log' {
            if ($args -cnotcontains "refs/tags/$lastTag..HEAD") { throw 'Wrong notes base.' }
            'First change (#12)'; 'Second change (#13)'
        }
        'rev-parse' { 'a' * 40 }
        'status' { if ($dirty) { ' M README.md' } }
        'show' {
            if ($args[3] -cne "$($base):$gallery") { throw 'Expected the base Gallery project.' }
            "<Project><PropertyGroup><Version>$baseVersion</Version></PropertyGroup></Project>"
        }
        default { throw "Unexpected git call: $args" }
    }
}

function gh {
    $global:LASTEXITCODE = 0
    $requests.Add($args[1])
    switch ($args[1]) {
        "repos/example/toolkit/git/matching-refs/tags/v$version" { $refs }
        'repos/example/toolkit/git/refs' {
            if ($args -cnotcontains "ref=refs/heads/feature/release-v$version") { throw 'Wrong release branch.' }
            if ($branchExists) { $global:LASTEXITCODE = 1 }
        }
        'graphql' {
            $commit = ($input | ConvertFrom-Json).variables.input
            $additions = $commit.fileChanges.additions
            if ($commit.expectedHeadOid -cne ('a' * 40) -or $additions -isnot [array]) {
                throw 'Expected a commit based on HEAD with all edited files.'
            }
            if ($additions.path -like '*README.md') { throw 'Release preparation must leave install guides alone.' }
            if ($version -ceq $original) {
                if ($additions.Count -ne 1 -or $additions[0].path -cne 'CHANGELOG.md') { throw 'Expected only a changelog change.' }
            } else {
                if ($additions.Count -ne ($catalog.Count + 3) -or
                    ($additions.path -like '*/component.props').Count -ne $catalog.Count -or $additions.path -cnotcontains $gallery) {
                    throw 'Expected updated versions for the full catalog and Gallery.'
                }
                $appxEdit = $additions | Where-Object path -ceq $storeManifest
                $xml = [Text.Encoding]::UTF8.GetString([Convert]::FromBase64String($appxEdit.contents))
                if ($xml -cne $updatedXml.ReplaceLineEndings("`n")) { throw 'Expected the new Store version in the release PR.' }
            }
            $log = $commit.fileChanges.additions | Where-Object path -ceq 'CHANGELOG.md'
            $text = [Text.Encoding]::UTF8.GetString([Convert]::FromBase64String($log.contents))
            if ($text -cne $expectedLog) {
                throw 'Expected draft notes above the previous release with LF endings.'
            }
        }
        'create' {
            if ($args -cnotcontains '--draft' -or $args -cnotcontains "feature/release-v$version") { throw 'Expected a draft release PR.' }
        }
        default { throw "Unexpected gh call: $args" }
    }
}

function Invoke-WebRequest([uri]$Uri, [string]$Method, [switch]$SkipHttpErrorCheck, [int]$TimeoutSec) {
    if ($Method -ne 'Head' -or $Uri.Host -ne 'api.nuget.org' -or !$Uri.AbsolutePath.Contains("/$version/")) {
        throw "Unexpected NuGet request for $Uri."
    }
    $lookups.Add($Uri.AbsolutePath)
    @{ StatusCode = $status }
}

function Assert-Rejected([scriptblock]$Action, [string]$Message) {
    try { & $Action } catch {
        if ($_.Exception.Message -like $Message) { return }
        throw
    }
    throw "Expected an error matching $Message."
}

try {
    $files = @('eng/Get-Components.ps1', 'eng/Prepare-Release.ps1', 'eng/Get-ReleaseCandidate.ps1',
        'eng/Get-ReleaseNotes.ps1', 'eng/NuGetFeed.ps1', 'CHANGELOG.md', $gallery)
    foreach ($component in $catalog) {
        $files += $component.project.Replace("/src/$($component.packageId).csproj", '/component.props')
        $paths = $component.project, $component.testProject, $component.packageCheck, $component.integrationCheck, $component.packageCompatibilityCheck
        foreach ($path in $paths | Where-Object { $_ }) {
            New-Item -ItemType File -Path (Join-Path $folder.FullName $path) -Force | Out-Null
        }
        New-Item -ItemType File -Path (Join-Path $folder.FullName (Split-Path $component.project) -AdditionalChildPath 'README.md') -Force | Out-Null
    }
    function Restore-Fixture {
        foreach ($path in $files) {
            $file = Join-Path $folder.FullName $path
            [IO.Directory]::CreateDirectory((Split-Path $file)) | Out-Null
            Copy-Item -LiteralPath (Join-Path $root $path) -Destination $file
        }
        [IO.File]::WriteAllText($storePath, $storeXml)
    }

    Restore-Fixture
    foreach ($bad in '1.2', 'v1.2.3', '1.2.3+a', '4.0.0-rc.01', "1.2.3`ninvalid") {
        Assert-Rejected { & $prepare -Version $bad } 'Enter a semantic version*'
    }
    Assert-Rejected { & $prepare -Version '0.0.0' } 'Version * cannot precede*'
    $tagExists = $true
    Assert-Rejected { & $prepare -Version $original } 'Tag * already exists.'
    Assert-Rejected { & $prepare -Version $version } 'Tag * already exists.'
    $tagExists = $false
    $dirty = $true
    $open = { & $prepare -Version $version -OpenPullRequest -Repository example/toolkit }
    Assert-Rejected $open 'Start with a clean checkout*'
    $dirty = $false
    [IO.File]::WriteAllText($storePath, $storeXml.Replace('0.1.0.0', '0.1.0.1'))
    Assert-Rejected { & $prepare -Version $version } 'Expected a Gallery Store version*'
    [IO.File]::WriteAllText($storePath, $storeXml.Replace('0.1.0.0', '0.1.65535.0'))
    Assert-Rejected { & $prepare -Version $version } 'Cannot advance Gallery Store version*'
    Set-Content -LiteralPath (Join-Path $folder.FullName $gallery) -Value '<Project />'
    Assert-Rejected { & $prepare -Version $version } 'Expected one *'
    & "$($folder.FullName)/eng/Get-Components.ps1" -Tag "v$original" | Out-Null

    Restore-Fixture
    foreach ($invalid in "$previousNotes`n## Unreleased`n", "## Unreleased`n`n## Unreleased`n`n$previousNotes") {
        [IO.File]::WriteAllText($changelogPath, "$fixtureHeader$invalid")
        Assert-Rejected { & $prepare -Version $version } 'Expected a single Unreleased*'
    }
    [IO.File]::WriteAllText($changelogPath, "$fixtureHeader## Unreleased`n`n$previousNotes")
    & $prepare -Version $version -SkipNotes
    if ([IO.File]::ReadAllText($storePath) -cne $updatedXml) { throw 'Expected only the Store build number to advance.' }
    & $prepare -Version $version -SkipNotes
    if ([IO.File]::ReadAllText($storePath) -cne $updatedXml) { throw 'Store build number advanced twice.' }
    if ($requests.Count -or [IO.File]::ReadAllText($changelogPath) -cne "$fixtureHeader## $version`n`n<!-- Add release notes before merging. -->`n`n$previousNotes") {
        throw 'Manual preparation should leave a placeholder and make no GitHub requests.'
    }
    $refs = '[]'
    Assert-Rejected $check 'Complete the changelog*'
    $requests.Clear()

    foreach ($skip in $true, $false) {
        Restore-Fixture
        $draft = "$fixtureHeader## Unreleased`n`n$authored`n`n$previousNotes"
        [IO.File]::WriteAllText($changelogPath, $draft.ReplaceLineEndings("`r`n"))
        & $prepare -Version $version -SkipNotes:$skip
        $expected = $authored
        if (!$skip) { $expected = "- First change (#12)`n- Second change (#13)`n`n$authored" }
        if ([IO.File]::ReadAllText($changelogPath) -cne "$fixtureHeader## $version`n`n$expected`n`n$previousNotes".ReplaceLineEndings("`r`n")) {
            throw "Expected Unreleased notes and previous releases to survive preparation with SkipNotes=$skip."
        }
    }

    Restore-Fixture
    $branchExists = $true
    Assert-Rejected $open 'Cannot create *'
    if ($requests.Count -ne 1) { throw 'Attempted to update an existing release branch.' }
    $requests.Clear()
    $branchExists = $false
    Restore-Fixture
    [IO.File]::WriteAllText($changelogPath, "$fixtureHeader$previousNotes".ReplaceLineEndings("`r`n"))
    & $open
    if (($requests -join ',') -cne 'repos/example/toolkit/git/refs,graphql,create') { throw 'Expected release branch, commit and PR.' }
    if (!(Get-Content -Raw (Join-Path $folder.FullName $gallery)).Contains("<Version>$version</Version>")) { throw 'Gallery version was not updated.' }
    $refs = "[{`"ref`":`"refs/tags/v$version`"}]"
    Assert-Rejected $check 'Tag * already exists.'
    $refs = '[]'
    $status = 200
    Assert-Rejected $check '* already exists on NuGet.org.'
    $status = 503
    Assert-Rejected $check 'Cannot check *HTTP 503*'
    $status = 404
    $lookups.Clear()
    if ((& $check) -cne "v$version" -or ($lookups | Sort-Object -Unique).Count -ne $catalog.Count) {
        throw 'Expected an availability check for every package, including companions.'
    }
    $manifest = $catalog[0].project -creplace '/src/[^/]+\.csproj$', '/component.props'
    Copy-Item -LiteralPath (Join-Path $root $manifest) -Destination (Join-Path $folder.FullName $manifest)
    $lookups.Clear()
    Assert-Rejected $check 'Toolkit tag * must match every package version*'
    if ($lookups.Count) { throw 'Queried NuGet before checking the catalog.' }

    # A feature PR already set the catalog, Gallery and first changelog heading.
    Restore-Fixture
    $version = $original
    $lastTag = 'v0.0.1'
    $previousNotes = "## 0.0.1`n`n- Published.`n"
    $existingLog = "$fixtureHeader## $version`n`n$authored`n`n$previousNotes"
    $expectedLog = "$fixtureHeader## $version`n`n$subjects`n`n$authored`n`n$previousNotes"
    [IO.File]::WriteAllText($changelogPath, $existingLog)
    $requests.Clear()
    & $prepare -Version $version -SkipNotes
    if ([IO.File]::ReadAllText($changelogPath) -cne $existingLog) { throw 'Changed authored release notes.' }
    Assert-Rejected { & $prepare -Version $version -OpenPullRequest -Repository example/toolkit -SkipNotes } 'No changes for a release PR*'
    if ($requests.Count) { throw 'Created an empty release branch.' }
    $refs = "[{`"ref`":`"refs/tags/v$version`"}]"
    Assert-Rejected $open 'Tag * already exists.'
    $refs = '[]'
    $status = 200
    [IO.File]::WriteAllText($changelogPath, $existingLog)
    Assert-Rejected $open '* already exists on NuGet.org.'
    if ($requests -contains 'repos/example/toolkit/git/refs') { throw 'Created a branch for an unavailable version.' }
    $status = 404
    $requests.Clear()
    $lookups.Clear()
    [IO.File]::WriteAllText($changelogPath, $existingLog.ReplaceLineEndings("`r`n"))
    & $open
    if ($lookups.Count -ne $catalog.Count -or $requests[-1] -ne 'create') { throw 'Expected checks and a draft PR.' }
    & $prepare -Version $version
    if ([IO.File]::ReadAllText($storePath) -cne $storeXml) { throw 'Changed the Store version when reusing the toolkit version.' }
    if ([IO.File]::ReadAllText($changelogPath) -cne $expectedLog.ReplaceLineEndings("`r`n")) { throw 'Duplicated draft notes.' }
    [IO.File]::WriteAllText($changelogPath, "$existingLog`n## $version`n")
    Assert-Rejected { & $prepare -Version $version } 'Unexpected or duplicate changelog*'
    Assert-Rejected $check 'Complete the changelog*'
    $baseVersion = '99.0.0'
    Assert-Rejected $check 'The release PR cannot lower*'
    Write-Host 'Passed release preparation, version safeguards, changelog and draft PR checks.'
} finally {
    if ($folder.Parent.FullName -eq [IO.Path]::TrimEndingDirectorySeparator([IO.Path]::GetTempPath())) { $folder.Delete($true) }
}
