[CmdletBinding()]
param(
    [Parameter(Mandatory, Position = 0)][ValidateSet('Integration', 'PackageCompatibility')][string]$Check,
    [hashtable]$Parameters = @{}
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$property = @{
    Integration = 'integrationCheck'
    PackageCompatibility = 'packageCompatibilityCheck'
}[$Check]
$components = @(& "$PSScriptRoot/Get-Components.ps1" | Where-Object -Property $property)
if (!$components.Count) { throw "No component checks are registered for $Check." }

foreach ($component in $components) {
    Write-Host "Running $Check for $($component.title)"
    # A PowerShell check can finish normally after a native test fails.
    $global:LASTEXITCODE = 0
    & (Join-Path $root $component.$property) @Parameters
    if (!$? -or $global:LASTEXITCODE -ne 0) {
        throw "$Check failed for $($component.slug) with exit code $global:LASTEXITCODE."
    }
}
