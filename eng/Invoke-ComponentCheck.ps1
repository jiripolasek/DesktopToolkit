[CmdletBinding()]
param(
    [Parameter(Mandatory, Position = 0)][ValidateSet('Integration', 'Package', 'PackageCompatibility')][string]$Check,
    [hashtable]$Parameters = @{},
    [object[]]$Components = (& "$PSScriptRoot/Get-Components.ps1")
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$property = @{
    Integration = 'integrationCheck'
    Package = 'packageCheck'
    PackageCompatibility = 'packageCompatibilityCheck'
}[$Check]
$checks = @($Components | Where-Object -Property $property)
if (!$checks.Count) { throw "No component checks are registered for $Check." }

foreach ($component in $checks) {
    Write-Host "Running $Check for $($component.title)"
    $arguments = $Parameters
    if ($Check -eq 'Package') {
        $package = Join-Path $root "artifacts/packages/$($component.packageId).$($component.version).nupkg"
        $arguments = $Parameters + @{ PackagePath = $package; ColdRestore = $true; Flavor = 'Aot' }
    }
    # A PowerShell check can finish normally after a native test fails.
    $global:LASTEXITCODE = 0
    try {
        & (Join-Path $root $component.$property) @arguments
        if (!$? -or $global:LASTEXITCODE -ne 0) {
            throw "$Check failed for $($component.slug) with exit code $global:LASTEXITCODE."
        }
    } catch [System.Management.Automation.ParameterBindingException] {
        throw "$Check failed for $($component.slug). $($_.Exception.Message)"
    }
}
