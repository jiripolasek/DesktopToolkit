#requires -Version 7.4

[CmdletBinding()]
param(
    [ValidateNotNullOrEmpty()][string]$Slug,
    [string]$SourceRoot = (Split-Path -Parent $PSScriptRoot)
)

$ErrorActionPreference = 'Stop'
$catalog = @(& "$PSScriptRoot/Get-Components.ps1" -SourceRoot $SourceRoot)
if ($Slug) {
    $catalog = @($catalog | Where-Object slug -CEQ $Slug)
    if (!$catalog.Count) { throw "Unknown component slug '$Slug'." }
}
$index = [string](Get-Content -Raw -LiteralPath (Join-Path $SourceRoot 'README.md'))

function Read-CatalogKeys([IO.FileInfo]$File, [switch]$Neutral) {
    $document = [xml](Get-Content -Raw -LiteralPath $File.FullName)
    $keys = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
    foreach ($entry in $document.SelectNodes('/root/data')) {
        $key = $entry.GetAttribute('name')
        if ([string]::IsNullOrWhiteSpace($key)) { throw "Missing resource name in $File." }
        if (!$keys.Add($key)) { throw "Duplicate resource '$key' in $File." }
        if ($Neutral -and [string]::IsNullOrWhiteSpace($entry.value)) { throw "Blank English resource '$key' in $File." }
    }
    if (!$keys.Count) { throw "No resources in $File." }
    return ,$keys
}

foreach ($component in $catalog) {
    $src = (Split-Path -Parent $component.project).Replace('\', '/')
    foreach ($name in 'README.md', 'PACKAGE.md') {
        $path = Join-Path $SourceRoot "$src/$name"
        if (!(Test-Path -LiteralPath $path -PathType Leaf) -or [string]::IsNullOrWhiteSpace((Get-Content -Raw -LiteralPath $path))) {
            throw "Missing or empty $src/$name."
        }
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
        $keys = Read-CatalogKeys $english[0] -Neutral
        foreach ($file in $files) {
            if ($file.Directory.Name -ceq 'en-US') { continue }
            if ($file.Name -cne $english[0].Name) { throw "Use the catalog filename '$($english[0].Name)' for $file." }
            foreach ($key in (Read-CatalogKeys $file)) {
                if (!$keys.Contains($key)) { throw "Resource '$key' in $file is missing from $template." }
            }
        }
    }
    Write-Host "Checked $($component.slug) guides and $($files.Count) Toolkit catalog(s)."
}
