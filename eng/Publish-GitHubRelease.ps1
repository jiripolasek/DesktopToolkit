#requires -Version 7.4

[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidatePattern('\Av[0-9]')][string]$Tag,
    [Parameter(Mandatory)][string]$Repository,
    [Parameter(Mandatory)][string]$PackageDirectory
)

$ErrorActionPreference = 'Stop'
$version = $Tag.Substring(1)
$components = & "$PSScriptRoot/Get-Components.ps1" -Tag $Tag
$notes = & "$PSScriptRoot/Get-ReleaseNotes.ps1" -Version $version
$repoUrl = "https://github.com/$Repository"
$download = "$repoUrl/releases/download/$Tag"
$directory = (Get-Item -LiteralPath $PackageDirectory).FullName

# Point repository guides at the tagged files, including their section anchors.
$notes = $notes -creplace '\]\((?:\./)?(?=(?:components|eng|gallery|docs)/|[\w.-]+\.md\b)', "]($repoUrl/blob/$Tag/"
$rows = [Collections.Generic.List[string]]::new()
$files = @(foreach ($component in $components) {
    $package = "$($component.packageId).$version"
    "$package.nupkg"
    if ($component.hasSymbols) { "$package.snupkg" }
})
foreach ($arch in 'x64', 'arm64') {
    $base = "JPSoftworks.DesktopToolkit.Gallery-$version-win-$arch"
    $files += "$base.zip", "$base-single-file.zip"
    $label = if ($arch -eq 'arm64') { 'ARM64' } else { 'x64' }
    $rows.Add("| $label | [Portable ZIP]($download/$base.zip) | [Single-file ZIP]($download/$base-single-file.zip) |")
}

$body = @"
$notes

## Gallery downloads

Extract the ZIP for your Windows PC and run ``JPSoftworks.DesktopToolkit.Gallery.exe``.
The single-file build extracts its dependencies on first launch.

| Windows architecture | Portable Native AOT | Single file |
| --- | --- | --- |
$($rows -join "`n")

[SHA-256 checksums for all downloads]($download/SHA256SUMS)
"@

$expected = @{}
$checksums = foreach ($name in $files | Sort-Object -CaseSensitive) {
    $path = Join-Path $directory $name
    if (!(Get-Item -LiteralPath $path).Length) { throw "Empty release asset $name." }
    $hash = (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash.ToLowerInvariant()
    $expected[$name] = "sha256:$hash"
    "$hash  $name"
}
$manifest = Join-Path $directory 'SHA256SUMS'
[IO.File]::WriteAllText($manifest, ($checksums -join "`n") + "`n")
$expected['SHA256SUMS'] = 'sha256:' + (Get-FileHash -LiteralPath $manifest -Algorithm SHA256).Hash.ToLowerInvariant()

$notesFile = (New-TemporaryFile).FullName
try {
    [IO.File]::WriteAllText($notesFile, $body.ReplaceLineEndings("`n"))
    $info = gh release view $Tag --repo $Repository --json isDraft,assets 2>$null
    if ($LASTEXITCODE) {
        $options = @()
        if ($version.Contains('-')) { $options += '--prerelease' }
        gh release create $Tag --repo $Repository --draft --verify-tag --notes-file $notesFile --title "JPSoftworks Desktop Toolkit $version" @options
        if ($LASTEXITCODE) { throw "Cannot create a draft release for $Tag." }
        $release = @{ isDraft = $true }
    } else {
        $release = $info | ConvertFrom-Json
    }

    if ($release.isDraft) {
        $paths = @(foreach ($name in $expected.Keys) {
            $existing = $release.assets | Where-Object name -ceq $name
            if ($existing.state -cne 'uploaded' -or $existing.digest -cne $expected[$name]) {
                Join-Path $directory $name
            }
        })
        if ($paths.Count) {
            gh release upload $Tag @paths --repo $Repository --clobber
            if ($LASTEXITCODE) { throw "Cannot upload release assets for $Tag." }
        }
        $release = gh release view $Tag --repo $Repository --json isDraft,assets | ConvertFrom-Json
        if ($LASTEXITCODE -or !$release.isDraft) { throw "Cannot confirm the draft for $Tag." }
    }

    # Check the exact asset set, including the checksum file, before publishing.
    foreach ($asset in $release.assets) {
        if ($asset.name -cnotin $expected.Keys -or $asset.state -cne 'uploaded' -or $asset.digest -cne $expected[$asset.name]) {
            throw "Unexpected or incorrect release asset $($asset.name) on $Tag."
        }
        $expected.Remove($asset.name)
    }
    if ($expected.Count) { throw "Missing release assets on $Tag ($($expected.Keys -join ', '))." }
    if ($release.isDraft) {
        $prerelease = $version.Contains('-').ToString().ToLowerInvariant()
        gh release edit $Tag --repo $Repository --notes-file $notesFile "--prerelease=$prerelease" --draft=false
        if ($LASTEXITCODE) { throw "Cannot publish the verified draft for $Tag." }
    }
} finally { Remove-Item -LiteralPath $notesFile }
