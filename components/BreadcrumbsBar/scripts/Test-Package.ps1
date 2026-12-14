[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$PackagePath,
    [switch]$PublishOnly,
    [string]$Architecture,
    [string]$Flavor,
    [string]$TargetFramework,
    [string]$WindowsAppSdkVersion,
    [string]$DotNetSdkVersion,
    [string]$WorkRoot,
    [switch]$ColdRestore,
    [switch]$Offline
)

$checks = @(
    'PASS Live localization and per-instance overrides'
    'PASS Runtime binding for breadcrumb item templates'
    'PASS Styled breadcrumb overflow and width constraints'
    'PASS Overflow restores the focused button without stealing focus'
    'PASS Async breadcrumb menu navigation and chevron state'
    'PASS App-provided breadcrumb failure detail'
    'PASS Standard child menu selection and searchable fallback'
    'PASS Child menu opt-in, canceled opening and canceled dismissal'
    'PASS Custom root flyout without a provider, dismissal and reuse'
    'PASS Custom overflow menu routes hidden ancestors by trail index'
    'PASS Retemplated root and overflow expose ExpandCollapse and reject invalidated selections'
    'PASS Observable trail stays live after reparenting'
)
& "$PSScriptRoot/../../../shared/WinUI.Navigation/Test-Package.ps1" -ComponentSlug 'breadcrumbs-bar' -Dependencies @('core', 'searchable-flyouts') -ExpectedChecks $checks @PSBoundParameters
