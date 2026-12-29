#requires -Version 7.4

$ErrorActionPreference = 'Stop'
$folder = [IO.Directory]::CreateTempSubdirectory('toolkit-github-release-')
$eng = $folder.CreateSubdirectory('eng').FullName
$assets = $folder.CreateSubdirectory('assets').FullName
$log = Join-Path $folder.FullName 'CHANGELOG.md'
$state = @{ Draft = $null; Remote = @{}; Uploads = 0; Edits = 0; Views = 0 }

function gh {
    $global:LASTEXITCODE = 0
    if ($args[0] -ne 'release' -or $args[2] -cne "v$testVersion") { throw "Unexpected gh command $args" }
    switch ($args[1]) {
        'view' {
            $state.Views++
            if ($null -eq $state.Draft) { $global:LASTEXITCODE = 1; return }
            @{ isDraft = $state.Draft; assets = @($state.Remote.Values) } | ConvertTo-Json -Depth 4
        }
        'create' {
            if ($null -ne $state.Draft -or $args -notcontains '--verify-tag' -or $args -notcontains '--draft' -or
                ($args -contains '--prerelease') -ne $testVersion.Contains('-')) { throw 'Incorrect release creation.' }
            $state.Draft = $true
        }
        'upload' {
            if (!$state.Draft -or $args -notcontains '--clobber') { throw 'Only replace draft assets.' }
            foreach ($path in $args[3..($args.IndexOf('--repo') - 1)]) {
                $name = Split-Path -Leaf $path
                if ($name -like '*.msixupload') { throw 'Store uploads must stay out of GitHub release assets.' }
                $state.Uploads++
                $digest = 'sha256:' + (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash.ToLowerInvariant()
                if ($name -eq 'SHA256SUMS' -and $badUpload) { $digest = 'sha256:wrong' }
                $state.Remote[$name] = @{ name = $name; digest = $digest; state = 'uploaded' }
            }
        }
        'edit' {
            if (!$state.Draft -or $args -notcontains '--draft=false' -or $state.Views -lt 2) { throw 'Published before verification.' }
            $state.Notes = Get-Content -Raw -LiteralPath $args[$args.IndexOf('--notes-file') + 1]
            $state.Edits++
            $state.Draft = $false
        }
        default { throw "Unexpected gh release command $args" }
    }
}

function Invoke-TestRelease {
    & "$eng/Publish-GitHubRelease.ps1" -Tag "v$testVersion" -Repository example/toolkit -PackageDirectory $assets
}

function Assert-Blocked([string]$Message) {
    $before = $state.Edits
    try { Invoke-TestRelease } catch {
        if ($_.Exception.Message -like $Message -and $state.Edits -eq $before) { return }
        throw
    }
    throw "Expected an error matching $Message."
}

try {
    foreach ($file in 'Publish-GitHubRelease.ps1', 'Get-ReleaseNotes.ps1') {
        Copy-Item -LiteralPath "$PSScriptRoot/../$file" -Destination $eng
    }
    @'
param($Tag)
[pscustomobject]@{packageId='Example.Core';hasSymbols=$true}
[pscustomobject]@{packageId='Example.Bundle';hasSymbols=$false}
'@ | Set-Content -LiteralPath (Join-Path $eng 'Get-Components.ps1')

    foreach ($arch in 'x64', 'ARM64') {
        $upload = "JPSoftworks.DesktopToolkit.Gallery_0.1.0.0_$arch.msixupload"
        Set-Content -LiteralPath (Join-Path $assets $upload) -Value $upload
    }
    foreach ($testVersion in '1.2.3-preview.5', '1.2.3') {
        $state.Draft = $null
        $state.Remote.Clear()
        $state.Uploads = $state.Edits = $state.Views = 0
        Set-Content $log "# Changelog`n`n## $testVersion`n`n<!-- Add release notes before merging. -->"
        Assert-Blocked 'Complete the changelog*'
        Set-Content $log "# Changelog`n`n## $testVersion`n`n### Migration`n[Guide](components/Test/README.md#upgrade) [Site](https://example.org/)`n`n## 1.0.0`nOlder notes"
        foreach ($name in "Example.Core.$testVersion.nupkg", "Example.Core.$testVersion.snupkg", "Example.Bundle.$testVersion.nupkg") {
            Set-Content -LiteralPath (Join-Path $assets $name) -Value $name
        }
        $zips = foreach ($arch in 'x64', 'arm64') {
            foreach ($suffix in '', '-single-file') {
                $zip = "JPSoftworks.DesktopToolkit.Gallery-$testVersion-win-$arch$suffix.zip"
                Set-Content -LiteralPath (Join-Path $assets $zip) -Value $zip
                $zip
            }
        }
        $badUpload = $true
        Assert-Blocked 'Unexpected or incorrect release asset SHA256SUMS*'
        if (!$state.Draft -or $state.Uploads -ne 8) { throw 'Expected a draft with all eight assets.' }
        $badUpload = $false
        Invoke-TestRelease
        if ($state.Edits -ne 1 -or $state.Uploads -ne 9) { throw 'Retry should replace only the incorrect upload.' }
        $url = 'https://github.com/example/toolkit'
        foreach ($link in @($zips) + 'SHA256SUMS') {
            if (!$state.Notes.Contains("]($url/releases/download/v$testVersion/$link)")) { throw "Missing $link download link." }
        }
        if (!$state.Notes.Contains('### Migration') -or !$state.Notes.Contains("$url/blob/v$testVersion/components/Test/README.md#upgrade") -or
            !$state.Notes.Contains('[Site](https://example.org/)') -or $state.Notes.Contains('Older notes')) { throw 'Wrong changelog section or links.' }
        $sums = @(Get-Content -LiteralPath (Join-Path $assets 'SHA256SUMS'))
        if ($state.Notes -like '*.msixupload*' -or $sums -like '*.msixupload') {
            throw 'Store uploads must stay out of release notes and checksums.'
        }
        if ($sums.Count -ne 7) { throw 'Expected one checksum per download.' }
        foreach ($line in $sums) {
            $hash, $name = $line -split '  ', 2
            if ($state.Remote[$name].digest -cne "sha256:$hash") { throw "Invalid checksum for $name." }
        }
        Invoke-TestRelease
        $state.Remote.Remove('SHA256SUMS')
        Assert-Blocked 'Missing release assets*'
        if ($state.Uploads -ne 9 -or $state.Edits -ne 1) { throw 'A rerun mutated a published release.' }
    }
    Write-Host 'Passed release notes, Gallery links, asset verification and draft recovery checks.'
} finally {
    if ($folder.Parent.FullName -eq [IO.Path]::TrimEndingDirectorySeparator([IO.Path]::GetTempPath())) { $folder.Delete($true) }
}
