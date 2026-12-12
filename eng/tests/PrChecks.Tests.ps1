#requires -Version 7.4

$ErrorActionPreference = 'Stop'
function Assert-Checks([string[]]$Paths, [string]$Integration = 'all', [bool]$ArchiveOnly = $false) {
    $checks = & "$PSScriptRoot/../Get-PrChecks.ps1" -ChangedPaths $Paths
    if ($checks.Integration -cne $Integration -or $checks.ArchiveOnly -ne $ArchiveOnly) {
        throw "Unexpected checks for [$($Paths -join ', ')]. Got $($checks.Integration), archive only $($checks.ArchiveOnly)."
    }
}

$markdown = 'components/Markdown/src/MarkdownEditor.cs'
$hex = 'components/HexEditor/dev/App.xaml.cs'
$flyouts = 'components/SearchableFlyouts/scripts/Test-PopupLifetime.ps1'
Assert-Checks @($markdown, 'gallery/app/GalleryCatalog.cs') '[]' $true
Assert-Checks @('components/PropertyGrid/packages/PropertyEditing/src/Model.cs') '[]' $true
Assert-Checks @($hex, $markdown) '["hex-editor"]' $true
Assert-Checks @($flyouts, $flyouts) '["searchable-flyouts"]'
Assert-Checks @($flyouts, $hex) '["hex-editor","searchable-flyouts"]'

Assert-Checks @()
foreach ($path in @(
    'shared/WinUI.Localization/Resources.cs', 'components/Core/src/Resource.cs',
    'components/Controls/src/Bundle.csproj', 'components/Markdown/component.props',
    'components/Unknown/src/Control.cs', 'components/hexeditor/src/Control.cs', 'eng/Build.ps1',
    'Directory.Packages.props', 'global.json', '.github/workflows/ci.yml', 'unknown'
)) {
    Assert-Checks @($markdown, $path)
}
Write-Host 'Passed component selection and full validation fallback checks.'
