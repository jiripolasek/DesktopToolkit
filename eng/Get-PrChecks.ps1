[CmdletBinding()]
param([string[]]$ChangedPaths)

$ErrorActionPreference = 'Stop'
$full = [pscustomobject]@{ Integration = 'all'; ArchiveOnly = $false }
if (!$ChangedPaths) { return $full }

$components = @(& "$PSScriptRoot/Get-Components.ps1")
$folders = @($components | ForEach-Object { $_.project.Split('/')[1] })
$affected = [Collections.Generic.HashSet[string]]::new()
foreach ($path in $ChangedPaths) {
    if ($path -cmatch '^gallery/(app|ui)/') { continue }
    if ($path -cnotmatch '^components/([^/]+)/.+') { return $full }

    $folder = $Matches[1]
    if ($folder -cnotin $folders -or $folder -in 'Core', 'Controls' -or $path -like '*/component.props') {
        return $full
    }
    [void]$affected.Add($folder)
}

$selected = @($components | Where-Object { $affected.Contains($_.project.Split('/')[1]) })
$integration = @($selected | Where-Object integrationCheck | ForEach-Object slug)
$compatibility = @($components | Where-Object packageCompatibilityCheck)
[pscustomobject]@{
    Integration = ConvertTo-Json -InputObject $integration -Compress
    # Only the Flyouts compatibility check supports archive-only validation.
    ArchiveOnly = $compatibility.Count -eq 1 -and $compatibility[0].slug -eq 'searchable-flyouts' -and
        !($selected | Where-Object packageCompatibilityCheck)
}
