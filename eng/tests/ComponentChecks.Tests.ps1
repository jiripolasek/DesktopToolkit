#requires -Version 7.4

$ErrorActionPreference = 'Stop'
$folder = [IO.Directory]::CreateTempSubdirectory('toolkit-checks-')
try {
    $eng = $folder.CreateSubdirectory('eng')
    $dispatch = Join-Path $eng.FullName 'Invoke-ComponentCheck.ps1'
    Copy-Item -LiteralPath "$PSScriptRoot/../Invoke-ComponentCheck.ps1" -Destination $dispatch
    @'
foreach ($name in 'first', 'second') {
    [pscustomobject]@{
        slug = $name; title = $name; integrationCheck = "$name.ps1"
        packageId = "Example.$name"; version = '1.2.3'; packageCheck = 'package.ps1'
    }
}
'@ | Set-Content -LiteralPath (Join-Path $eng.FullName 'Get-Components.ps1')
    @'
param([switch]$Fail)
$PSNativeCommandUseErrorActionPreference = $false
if ($Fail) { & pwsh -NoProfile -NonInteractive -Command 'exit 37' } else { 'first' }
'@ | Set-Content -LiteralPath (Join-Path $folder.FullName 'first.ps1')
    "'second'" | Set-Content -LiteralPath (Join-Path $folder.FullName 'second.ps1')
    @'
param([string]$PackagePath, [string]$Architecture, [string]$Flavor, [switch]$ColdRestore)
if (!$ColdRestore -or $Flavor -ne 'Aot') { throw 'Expected an isolated AOT consumer.' }
if ((Split-Path -Parent $PackagePath) -ne (Join-Path $PSScriptRoot 'artifacts/packages')) { throw 'Unexpected package directory.' }
"$Architecture/$(Split-Path -Leaf $PackagePath)"
'@ | Set-Content -LiteralPath (Join-Path $folder.FullName 'package.ps1')

    try {
        & $dispatch Integration -Parameters @{ Fail = $true }
        throw 'A second check masked the first native test failure.'
    } catch {
        if ($_.Exception.Message -ne 'Integration failed for first with exit code 37.') { throw }
    }

    $results = @(& $dispatch Integration)
    if (($results -join ',') -ne 'first,second') { throw 'Expected both registered checks to run successfully.' }
    $results = @(& $dispatch Package -Parameters @{ Architecture = 'x64' })
    if (($results -join ',') -ne 'x64/Example.first.1.2.3.nupkg,x64/Example.second.1.2.3.nupkg') {
        throw 'Full validation did not check both packed archives.'
    }
    $selected = @(& "$($eng.FullName)/Get-Components.ps1" | Where-Object slug -eq 'second')
    $results = @(& $dispatch Package -Components $selected -Parameters @{ Architecture = 'ARM64' })
    if (($results -join ',') -ne 'ARM64/Example.second.1.2.3.nupkg') { throw 'Expected only the selected package.' }
    try {
        & $dispatch PackageCompatibility
        throw 'An empty check category passed.'
    } catch {
        if ($_.Exception.Message -ne 'No component checks are registered for PackageCompatibility.') { throw }
    }
    $navigationChecks = foreach ($name in 'BreadcrumbsBar', 'Omnibox') {
        $path = "components/$name/scripts/Test-Package.ps1"
        $destination = Join-Path $folder.FullName $path
        New-Item -ItemType Directory -Path (Split-Path -Parent $destination) -Force | Out-Null
        Copy-Item -LiteralPath "$PSScriptRoot/../../$path" -Destination $destination
        [pscustomobject]@{
            title = $name; packageId = "Example.$name"; version = '1.2.3'; packageCheck = $path
        }
    }

    $navigation = $folder.CreateSubdirectory('shared/WinUI.Navigation')
    @'
param(
    [string]$ComponentSlug, [string[]]$Dependencies, [string[]]$ExpectedChecks,
    [string]$PackagePath, [string]$Architecture, [string]$Flavor,
    [ValidateSet('net8.0-windows10.0.19041', 'net11.0-windows10.0.19041')][string]$TargetFramework = 'net11.0-windows10.0.19041',
    [switch]$ColdRestore, [switch]$PublishOnly
)
if (!$ColdRestore -or $Flavor -ne 'Aot' -or !$ExpectedChecks.Count) {
    throw 'Expected an isolated navigation AOT consumer and its test cases.'
}
"$ComponentSlug/$Architecture/$TargetFramework/$PublishOnly/$(Split-Path -Leaf $PackagePath)/$($Dependencies -join '+')"
'@ | Set-Content -LiteralPath (Join-Path $navigation.FullName 'Test-Package.ps1')

    $results = @(& $dispatch Package -Components $navigationChecks -Parameters @{ Architecture = 'x64' })
    $expected = @(
        'breadcrumbs-bar/x64/net11.0-windows10.0.19041/False/Example.BreadcrumbsBar.1.2.3.nupkg/core+searchable-flyouts'
        'omnibox/x64/net11.0-windows10.0.19041/False/Example.Omnibox.1.2.3.nupkg/core'
    )
    if (($results -join ',') -cne ($expected -join ',')) { throw 'The navigation wrappers changed the package check arguments.' }
    $arguments = @{ Architecture = 'ARM64'; TargetFramework = 'net8.0-windows10.0.19041'; PublishOnly = $true }
    $result = & $dispatch Package -Components $navigationChecks[0] -Parameters $arguments
    if ($result -cne 'breadcrumbs-bar/ARM64/net8.0-windows10.0.19041/True/Example.BreadcrumbsBar.1.2.3.nupkg/core+searchable-flyouts') {
        throw 'The navigation wrapper did not forward the optional package check arguments.'
    }

    Write-Host 'Passed component check dispatch and native exit propagation.'
} finally {
    if ($folder.Parent.FullName -eq [IO.Path]::TrimEndingDirectorySeparator([IO.Path]::GetTempPath())) { $folder.Delete($true) }
}
