#requires -Version 7.4

$ErrorActionPreference = 'Stop'
$folder = [IO.Directory]::CreateTempSubdirectory('toolkit-checks-')
try {
    $eng = $folder.CreateSubdirectory('eng')
    $dispatch = Join-Path $eng.FullName 'Invoke-ComponentCheck.ps1'
    Copy-Item -LiteralPath "$PSScriptRoot/../Invoke-ComponentCheck.ps1" -Destination $dispatch
    @'
foreach ($name in 'first', 'second') {
    [pscustomobject]@{ slug = $name; title = $name; integrationCheck = "$name.ps1" }
}
'@ | Set-Content -LiteralPath (Join-Path $eng.FullName 'Get-Components.ps1')
    @'
param([switch]$Fail)
$PSNativeCommandUseErrorActionPreference = $false
if ($Fail) { & pwsh -NoProfile -NonInteractive -Command 'exit 37' } else { 'first' }
'@ | Set-Content -LiteralPath (Join-Path $folder.FullName 'first.ps1')
    "'second'" | Set-Content -LiteralPath (Join-Path $folder.FullName 'second.ps1')

    try {
        & $dispatch Integration -Parameters @{ Fail = $true }
        throw 'A second check masked the first native test failure.'
    } catch {
        if ($_.Exception.Message -ne 'Integration failed for first with exit code 37.') { throw }
    }

    $results = @(& $dispatch Integration)
    if (($results -join ',') -ne 'first,second') { throw 'Expected both registered checks to run successfully.' }
    try {
        & $dispatch PackageCompatibility
        throw 'An empty check category passed.'
    } catch {
        if ($_.Exception.Message -ne 'No component checks are registered for PackageCompatibility.') { throw }
    }
    Write-Host 'Passed component check dispatch and native exit propagation.'
} finally {
    if ($folder.Parent.FullName -eq [IO.Path]::TrimEndingDirectorySeparator([IO.Path]::GetTempPath())) { $folder.Delete($true) }
}
