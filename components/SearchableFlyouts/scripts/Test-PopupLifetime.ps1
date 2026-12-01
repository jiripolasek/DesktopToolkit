[CmdletBinding()]
param(
    [ValidateSet('Default', 'Constrained', 'Windowed')][string[]]$Placement = @('Default'),
    [string]$WindowsAppSdkVersion,
    [switch]$Mouse
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false
$component = Split-Path -Parent $PSScriptRoot
& "$component/tests/Test-WindowedPopupComparison.ps1"
$root = (Get-Item $component).Parent.Parent.FullName
$name = 'JPSoftworks.DesktopToolkit.Controls.SearchableFlyouts.ControlTests'
$project = Join-Path $component "tests/SearchableFlyouts.ControlTests/$name.csproj"
$arch = [System.Runtime.InteropServices.RuntimeInformation]::ProcessArchitecture.ToString().ToLowerInvariant()
if ($arch -notin 'x64', 'arm64') { throw "Unsupported test architecture $arch." }

$framework = 'net11.0-windows10.0.19041'
$platform = if ($arch -eq 'arm64') { 'ARM64' } else { 'x64' }
$variant = if ($WindowsAppSdkVersion) { $WindowsAppSdkVersion } else { 'pinned' }
$buildRoot = Join-Path $root "artifacts/popup-build/$arch/$variant"
$settings = @("-p:Platform=$platform", "-p:RuntimeIdentifier=win-$arch", '-p:Configuration=Release',
    '-p:PublishAot=true', '-p:UseArtifactsOutput=true', '-p:ArtifactsPivots=release', "-p:ArtifactsPath=$buildRoot")
if ($WindowsAppSdkVersion) { $settings += "-p:DesktopToolkitWindowsAppSDKVersion=$WindowsAppSdkVersion" }
$output = Join-Path $root "artifacts/popup-lifetime/$arch/$variant"
dotnet publish $project -c Release -f $framework -o $output @settings
if ($LASTEXITCODE) { throw "Native AOT publish failed with exit code $LASTEXITCODE." }

$build = & dotnet msbuild $project "-p:TargetFramework=$framework" @settings -getProperty:TargetDir
if ($LASTEXITCODE -or !$build) { throw 'Cannot locate the compiled control test resources.' }
foreach ($resource in Get-ChildItem -LiteralPath $build -Recurse -Filter '*.xbf' -File) {
    $path = Join-Path $output ([IO.Path]::GetRelativePath($build, $resource.FullName))
    New-Item -ItemType Directory -Force -Path (Split-Path -Parent $path) | Out-Null
    Copy-Item -LiteralPath $resource.FullName -Destination $path
}
Copy-Item -LiteralPath (Join-Path $output "$name.pri") -Destination (Join-Path $output 'resources.pri')
$testApp = Join-Path $output "$name.exe"
$failed = @()
& $testApp
if ($LASTEXITCODE) { $failed += 'control suite' }

function Invoke-LifetimeCheck([string]$Mode, [bool]$MouseInput, [bool]$Siblings = $false, [bool]$RepeatSiblings = $false) {
    $arguments = @('--popup-lifetime', '--require-native-aot')
    if ($Mode -ne 'Default') { $arguments += "--$($Mode.ToLowerInvariant())" }
    if ($MouseInput) { $arguments += '--mouse' }
    if ($Siblings) { $arguments += '--siblings' }
    if ($RepeatSiblings) { $arguments += '--repeat-siblings' }
    if ($Mode -eq 'Windowed') {
        & $testApp @arguments --stock | Tee-Object -Variable stockLog
        if ($LASTEXITCODE) { throw 'The stock WinUI reference failed.' }
        & $testApp @arguments --compare-stock | Tee-Object -Variable toolkitLog
        if ($LASTEXITCODE) { throw 'The Toolkit windowed check failed.' }
        & "$PSScriptRoot/Compare-WindowedPopupLifetime.ps1" -StockLog $stockLog -ToolkitLog $toolkitLog -Mouse:$MouseInput -Siblings:$Siblings -RepeatSiblings:$RepeatSiblings
    } else {
        & $testApp @arguments
        if ($LASTEXITCODE) { throw 'The absolute popup lifetime check failed.' }
    }
}

foreach ($mode in $Placement) {
    if ($mode -eq 'Windowed') {
        foreach ($attempt in 1..3) {
            Write-Host "Windowed sibling comparison $attempt of 3."
            try {
                Invoke-LifetimeCheck $mode $false $true ($attempt -eq 3)
            } catch {
                $failed += "Windowed siblings $attempt"
                Write-Warning "Windowed siblings $attempt failed. $($_.Exception.Message)"
            }
        }
    }
    $inputModes = if ($Mouse) { $false, $true } else { $false }
    foreach ($mouseInput in $inputModes) {
        try {
            Invoke-LifetimeCheck $mode $mouseInput
        } catch {
            $label = if ($mouseInput) { "$mode mouse" } else { $mode }
            $failed += $label
            Write-Warning "$label failed. $($_.Exception.Message)"
        }
    }
}
if ($failed) { throw "Native AOT checks failed ($($failed -join ', '))." }
