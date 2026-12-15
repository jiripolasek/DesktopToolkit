[CmdletBinding()]
param([Parameter(Mandatory)][string]$Slugs)

$ErrorActionPreference = 'Stop'
$checks = @(& "$PSScriptRoot/Get-Components.ps1" | Where-Object packageCheck)
$requested = $Slugs.Split(',', [StringSplitOptions]::TrimEntries)
foreach ($slug in $requested) {
    if ($slug -cnotin $checks.slug) {
        throw "Unknown package consumer '$slug'. Choose from $($checks.slug -join ', ')."
    }
}
$checks | Where-Object { $_.slug -cin $requested }
