[CmdletBinding()]
param([string]$WindowsAppSdkVersion)

$ErrorActionPreference = 'Stop'
$lifetime = Join-Path $PSScriptRoot '../scripts/Test-PopupLifetime.ps1'
if ($WindowsAppSdkVersion) {
    & $lifetime -Placement Windowed -WindowsAppSdkVersion $WindowsAppSdkVersion -Mouse
} else {
    & $lifetime -Placement Default,Constrained,Windowed -Mouse
}
