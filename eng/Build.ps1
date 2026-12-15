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
            $_.slug -ne $selected.slug -and
                $assets.libraries.ContainsKey("$($_.packageId)/$($_.version)")
        })
        $components = $dependencies + $components
    }
    foreach ($component in ($components | Sort-Object -Stable { $_.slug -ne 'core' }, { $_.slug -eq 'controls' })) {
        if ($component.testProject) {
            $settings = & dotnet msbuild $component.testProject '-getProperty:IsTestProject,TargetFrameworks,MSBuildProjectExtensionsPath'
            if ($LASTEXITCODE -ne 0) { throw "Cannot resolve test targets for $($component.slug)." }
            $properties = ($settings | Out-String | ConvertFrom-Json).Properties
            if ($properties.IsTestProject -eq 'true') {
                Invoke-Dotnet @('test', $component.testProject, '-c', 'Release', "-p:Platform=$Platform", '--no-build')
            } else {
                if (!$properties.TargetFrameworks) { throw "Missing test frameworks for $($component.slug)." }
                foreach ($framework in ($properties.TargetFrameworks -split ';')) {
                    $testArgs = @('run', '--project', $component.testProject, '-f', $framework, '-c', 'Release', "-p:Platform=$Platform", '--no-build')
                    if ($component.slug -notin 'dialogs', 'omnibox', 'notifications') {
                        Invoke-Dotnet $testArgs
                        continue
                    }
                    $assets = Join-Path $properties.MSBuildProjectExtensionsPath 'project.assets.json'
                    & "$PSScriptRoot/Invoke-ControlTest.ps1" -Slug $component.slug -Framework $framework -Architecture $Platform -AssetsPath $assets -Run {
                        param($stdout, $stderr)
                        & dotnet @testArgs 1> $stdout 2> $stderr
                        $code = $LASTEXITCODE
                        Get-Content -LiteralPath $stdout
                        Get-Content -LiteralPath $stderr | ForEach-Object { [Console]::Error.WriteLine($_) }
                        if ($code -ne 0) { throw "$($component.slug) $framework failed with exit code $code." }
                    }
                }
            }
        }
        Invoke-Dotnet @('pack', $component.project, '-c', 'Release', "-p:Platform=$Platform", '-p:EnableStrictModeForCompatibleTfms=true', '-warnaserror', '--no-build', '-o', $packages)
        & "$PSScriptRoot/Test-PackageMetadata.ps1" -Tag $component.tag -PackageDirectory $packages
    }
    if ($TestPackage -and ($components | Where-Object packageCheck)) {
        & "$PSScriptRoot/Invoke-ComponentCheck.ps1" Package -Components $components -Parameters @{ Architecture = $Platform }
    }
} finally { Pop-Location }
