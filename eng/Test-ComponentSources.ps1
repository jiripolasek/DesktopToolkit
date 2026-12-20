#requires -Version 7.4

[CmdletBinding()]
param(
    [ValidateNotNullOrEmpty()][string]$Slug,
    [string]$SourceRoot = (Split-Path -Parent $PSScriptRoot),
    [switch]$RequireBasicLanguages
)

$ErrorActionPreference = 'Stop'
$catalog = @(& "$PSScriptRoot/Get-Components.ps1" -SourceRoot $SourceRoot)
if ($Slug) {
    $catalog = @($catalog | Where-Object slug -CEQ $Slug)
    if (!$catalog.Count) { throw "Unknown component slug '$Slug'." }
}
$index = [string](Get-Content -Raw -LiteralPath (Join-Path $SourceRoot 'README.md'))

$basicLanguages = 'cs-CZ', 'de-DE', 'es-ES', 'fr', 'it-IT', 'ja-JP', 'ko-KR', 'nl-NL', 'pl-PL', 'pt-BR', 'pt-PT', 'zh-CN', 'zh-TW'

function Read-Catalog([IO.FileInfo]$File, [switch]$Neutral) {
    $document = [xml](Get-Content -Raw -LiteralPath $File.FullName)
    $values = [Collections.Generic.Dictionary[string,string]]::new([StringComparer]::Ordinal)
    foreach ($entry in $document.SelectNodes('/root/data')) {
        $key = $entry.GetAttribute('name')
        if ([string]::IsNullOrWhiteSpace($key)) { throw "Missing resource name in $File." }
        $value = [string]$entry.value
        if (!$values.TryAdd($key, $value)) { throw "Duplicate resource '$key' in $File." }
        if ([string]::IsNullOrWhiteSpace($value)) {
            if ($Neutral) { throw "Blank English resource '$key' in $File." }
            throw "Blank translated resource '$key' in $File."
        }
    }
    if (!$values.Count) { throw "No resources in $File." }
    return $values
}

function Get-FormatSlots([string]$Text) {
    if (!$Text.Contains('{')) { return '' }
    # Compare argument numbers and format specifiers independent of word order.
    $slots = [string[]]@([regex]::Matches($Text.Replace('{{', ''), '\{[0-9]+[^{}]*\}').Value)
    [Array]::Sort($slots, [StringComparer]::Ordinal)
    return $slots -join ' '
}

function Assert-PreviewInstall([string]$File, [string]$Content) {
    $command = '(?im)^[ \t]*dotnet (?:add package|package add) JPSoftworks\.DesktopToolkit\.[\w.]+(?<options>[^\r\n]*)'
    foreach ($match in [regex]::Matches($Content, $command)) {
        $options = $match.Groups['options'].Value.Trim()
        # A local build can require the exact version produced by the preceding script.
        if ($options -match '^--version\s+\$[\w.]+$') { continue }
        if ($options -notmatch '(^|\s)--prerelease(\s|$)' -or $options -match '(^|\s)(--version|-v)(\s|=)') {
            throw "Use --prerelease for Toolkit installs in $File. Found $($match.Value.Trim())."
        }
    }
}

Assert-PreviewInstall 'README.md' $index
foreach ($component in $catalog) {
    $src = (Split-Path -Parent $component.project).Replace('\', '/')
    foreach ($name in 'README.md', 'PACKAGE.md') {
        $path = Join-Path $SourceRoot "$src/$name"
        $content = if (Test-Path -LiteralPath $path -PathType Leaf) { Get-Content -Raw -LiteralPath $path }
        if ([string]::IsNullOrWhiteSpace($content)) { throw "Missing or empty $src/$name." }
        Assert-PreviewInstall "$src/$name" $content
    }
    if (!$index.Contains("]($src/README.md)")) { throw "Link $src/README.md from the root README.md." }

    $project = [xml](Get-Content -Raw -LiteralPath (Join-Path $SourceRoot $component.project))
    $import = $project.Project.Import.Project -like '*JPSoftworks.DesktopToolkit.WinUI.Localization.projitems'
    $strings = Join-Path $SourceRoot "$src/Strings"
    $files = @(if (Test-Path -LiteralPath $strings -PathType Container) {
        foreach ($locale in Get-ChildItem -LiteralPath $strings -Directory) {
            Get-ChildItem -LiteralPath $locale.FullName -Filter 'JPSoftworks.DesktopToolkit.*.resw' -File
        }
    })
    if ($import -or $files.Count) {
        if (!$import) { throw "Missing shared localization import in $($component.project)." }
        $english = @($files | Where-Object { $_.Directory.Name -ceq 'en-US' })
        if ($english.Count -ne 1) { throw "Expected one English Toolkit catalog in $src/Strings/en-US." }
        $template = "$src/Strings/en-US/$($english[0].Name)"
        if (!$index.Contains("]($template)")) { throw "Link $template from the root README.md." }
        $defaults = Read-Catalog $english[0] -Neutral
        if ($RequireBasicLanguages) {
            foreach ($language in $basicLanguages) {
                if ($files.Directory.Name -cnotcontains $language) { throw "Missing $language catalog in $strings." }
            }
        }
        foreach ($file in $files) {
            if ($file.Directory.Name -ceq 'en-US') { continue }
            if ($file.Name -cne $english[0].Name) { throw "Use the catalog filename '$($english[0].Name)' for $file." }
            $translations = Read-Catalog $file
            foreach ($key in $translations.Keys) {
                if (!$defaults.ContainsKey($key)) { throw "Resource '$key' in $file is missing from $template." }
                $expected = Get-FormatSlots $defaults[$key]
                if ($expected -cne (Get-FormatSlots $translations[$key])) {
                    throw "Mismatched format arguments for '$key' in $file. Expected '$expected'."
                }
                if ($expected) {
                    try { $null = [Text.CompositeFormat]::Parse($translations[$key]) }
                    catch { throw "Invalid format for '$key' in $file. $_" }
                }
            }
            if ($RequireBasicLanguages -and $file.Directory.Name -cin $basicLanguages) {
                foreach ($key in $defaults.Keys) {
                    if (!$translations.ContainsKey($key)) { throw "Missing resource '$key' in $file." }
                }
            }
        }
    }
    Write-Host "Checked $($component.slug) guides and $($files.Count) Toolkit catalog(s)."
}
