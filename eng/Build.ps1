[CmdletBinding()]
param(
    [ValidateSet('x64', 'ARM64')][string]$Platform = 'x64',
    [string]$ReleaseTag,
    [switch]$BuildOnly,
    [switch]$TestPackage
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$packages = Join-Path $root 'artifacts/packages'

function Invoke-Dotnet([string[]]$Arguments) {
    & dotnet @Arguments
    if ($LASTEXITCODE -ne 0) { throw "dotnet $($Arguments[0]) failed with exit code $LASTEXITCODE." }
}

Push-Location $root
try {
    $components = @(& "$PSScriptRoot/Get-Components.ps1" -Tag $ReleaseTag)
    Invoke-Dotnet @('build', 'JPSoftworks.DesktopToolkit.slnx', '-c', 'Release', "-p:Platform=$Platform", '-warnaserror')
    if ($BuildOnly) { return }
    if ($components.Count -eq 1 -and $components[0].slug -ne 'core') {
        $assetsPath = & dotnet msbuild $components[0].project '-p:Configuration=Release' "-p:Platform=$Platform" '-getProperty:ProjectAssetsFile'
        if ($LASTEXITCODE -ne 0 -or !$assetsPath) { throw "Cannot resolve package dependencies for $($components[0].slug)." }
        $assets = Get-Content -Raw -LiteralPath $assetsPath | ConvertFrom-Json -AsHashtable
        $selected = $components[0]
        $dependencies = @(& "$PSScriptRoot/Get-Components.ps1" | Where-Object {
            $_.slug -ne $selected.slug -and ($selected.slug -eq 'controls' -or $_.slug -eq 'core' -or $_.isCompanion) -and
                $assets.libraries.ContainsKey("$($_.packageId)/$($_.version)")
        })
        $components = $dependencies + $components
    }
    foreach ($component in ($components | Sort-Object -Stable { $_.slug -ne 'core' }, { $_.slug -eq 'controls' })) {
        if ($component.testProject) {
            $settings = & dotnet msbuild $component.testProject '-getProperty:IsTestProject,TargetFrameworks'
            if ($LASTEXITCODE -ne 0) { throw "Cannot resolve test targets for $($component.slug)." }
            $properties = ($settings | Out-String | ConvertFrom-Json).Properties
            if ($properties.IsTestProject -eq 'true') {
                Invoke-Dotnet @('test', $component.testProject, '-c', 'Release', "-p:Platform=$Platform", '--no-build')
            } else {
                if (!$properties.TargetFrameworks) { throw "Missing test frameworks for $($component.slug)." }
                foreach ($framework in ($properties.TargetFrameworks -split ';')) {
                    Invoke-Dotnet @('run', '--project', $component.testProject, '-f', $framework, '-c', 'Release', "-p:Platform=$Platform", '--no-build')
                }
            }
        }
        Invoke-Dotnet @('pack', $component.project, '-c', 'Release', "-p:Platform=$Platform", '-p:EnableStrictModeForCompatibleTfms=true', '-warnaserror', '--no-build', '-o', $packages)
        $nupkg = Join-Path $packages "$($component.packageId).$($component.version).nupkg"
        & "$PSScriptRoot/Test-PackageMetadata.ps1" -Tag $component.tag -PackageDirectory $packages
        if ($TestPackage -and $component.packageCheck) {
            & (Join-Path $root $component.packageCheck) -PackagePath $nupkg -Architecture $Platform -ColdRestore -Flavor Aot
        }
    }
} finally { Pop-Location }
