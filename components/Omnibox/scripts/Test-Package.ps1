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
    'PASS Default omnibox resources follow the requested theme'
    'PASS Runtime binding for suggestion templates'
    'PASS Omnibox template and submit icon styling'
    'PASS Windowed suggestion groups and opening query'
    'PASS Auto, Always and Never suggestion icon columns in inline and windowed editors'
    'PASS Unselected groups, accessible names, live labels and UI Automation expansion in all presentations'
    'PASS Command availability, asynchronous validation and callback errors'
    'PASS Command availability failure disables the row and preserves editing'
    'PASS Observable edit state and focus after delayed rejection'
    'PASS Localized actions and submission preserve provider identity'
    'PASS Invoked suggestion survives focus transfer before submission'
    'PASS Large reorders use one reset and preserve equal but distinct suggestions'
    'PASS Editor transfers between roots and survives reparenting'
    'PASS Pending edit survives reparenting during unload and closes on removal'
    'PASS Windowed editor and suggestions follow theme, language and flow direction'
    'PASS Windowed editor reopens below after opening above'
)
& "$PSScriptRoot/../../../shared/WinUI.Navigation/Test-Package.ps1" -ComponentSlug 'omnibox' -Dependencies @('core') -ExpectedChecks $checks @PSBoundParameters
