[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$PackagePath,
    [ValidateSet('x64', 'ARM64')][string]$Architecture = 'x64',
    [ValidateSet('Aot')][string]$Flavor = 'Aot',
    [switch]$ColdRestore
)

& "$PSScriptRoot/../../PropertyGrid/scripts/Test-Package.ps1" @PSBoundParameters -ControlsBundle
