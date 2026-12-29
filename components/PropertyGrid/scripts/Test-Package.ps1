[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$PackagePath,
    [ValidateSet('x64', 'ARM64')][string]$Architecture = 'x64',
    [ValidateSet('Aot')][string]$Flavor = 'Aot',
    [switch]$ColdRestore,
    [switch]$ControlsBundle
)

$ErrorActionPreference = 'Stop'
$package = Get-Item -LiteralPath $PackagePath
$component = Split-Path -Parent $PSScriptRoot
$root = [IO.Path]::GetFullPath((Join-Path $component '../..'))
$id = 'JPSoftworks.DesktopToolkit.Controls.PropertyGrid'
$version = ([xml](Get-Content -Raw -LiteralPath "$component/component.props")).Project.PropertyGroup.Version
$editingPackage = ([xml](Get-Content -Raw -LiteralPath "$component/packages/PropertyEditing/component.props")).Project.PropertyGroup
$coreVersion = ([xml](Get-Content -Raw -LiteralPath "$root/components/Core/component.props")).Project.PropertyGroup.Version
$directId = $id
$packedVersions = [ordered]@{
    $id = $version
    ([string]$editingPackage.PackageId) = [string]$editingPackage.Version
    'JPSoftworks.DesktopToolkit.Core' = $coreVersion
}
if ($ControlsBundle) {
    $bundle = ([xml](Get-Content -Raw -LiteralPath "$root/components/Controls/component.props")).Project.PropertyGroup
    $dialogs = ([xml](Get-Content -Raw -LiteralPath "$root/components/Dialogs/component.props")).Project.PropertyGroup
    $directId = [string]$bundle.PackageId
    $packedVersions[$directId] = [string]$bundle.Version
    $packedVersions[[string]$dialogs.PackageId] = [string]$dialogs.Version
    foreach ($name in 'BreadcrumbsBar', 'KeyVisual', 'Omnibox', 'SearchableFlyouts') {
        $packedVersions["JPSoftworks.DesktopToolkit.Controls.$name"] = [string]$bundle.Version
    }
}
if ($package.Name -ne "$directId.$($packedVersions[$directId]).nupkg") { throw "Expected the $directId package." }
$work = [IO.Directory]::CreateTempSubdirectory('dt-pg-').FullName
Write-Host "Validating $directId in $work"
$consumer = Join-Path $work 'PackageConsumer'
$null = New-Item -ItemType Directory -Path $consumer -Force
Copy-Item -Path "$component/tests/PackageConsumer/App.xaml", "$component/tests/PackageConsumer/App.xaml.cs",
    "$component/tests/PackageConsumer/Document.cs", "$component/tests/PackageConsumer/PackageConsumer.csproj" -Destination $consumer
foreach ($file in 'Directory.Build.props', 'Directory.Build.targets', 'Directory.Packages.props') {
    Set-Content -LiteralPath (Join-Path $work $file) -Value '<Project />'
}

. "$root/eng/PackageConsumer.ps1"
$central = ([xml](Get-Content -Raw -LiteralPath "$root/Directory.Packages.props")).Project
$versions = $central.ItemGroup.PackageVersion
$sdk = $central.PropertyGroup.DesktopToolkitWindowsAppSDKVersion
$buildTools = ($versions | Where-Object Include -eq 'Microsoft.Windows.SDK.BuildTools').Version
$analyzer = ($versions | Where-Object Include -eq 'Microsoft.Windows.SDK.BuildTools.WinUIAnalyzer').Version
$project = Join-Path $consumer 'PackageConsumer.csproj'
$output = Join-Path $work 'publish'
$rid = 'win-' + $Architecture.ToLowerInvariant()
$settings = @("-p:PropertyGridPackageVersion=$version", "-p:ConsumerWindowsAppSDKVersion=$sdk",
    "-p:ConsumerBuildToolsVersion=$buildTools", "-p:ConsumerAnalyzerVersion=$analyzer", "-p:Platform=$Architecture")
$settings += New-ConsumerRestoreArguments $work $package.DirectoryName -ColdRestore:$ColdRestore

if ($ControlsBundle) {
    $bundleTests = Join-Path $root 'components/Controls/tests'
    Copy-Item -LiteralPath "$bundleTests/DialogChecks.cs", "$bundleTests/NavigationChecks.cs", "$bundleTests/ShortcutChecks.cs" -Destination $consumer
    $settings += "-p:ControlsBundleVersion=$($bundle.Version)"
} else {
    $modelConsumer = (New-Item -ItemType Directory -Path (Join-Path $work 'ModelConsumer')).FullName
    Copy-Item -LiteralPath "$component/tests/ModelConsumer/ModelConsumer.csproj" -Destination $modelConsumer
    & dotnet build "$modelConsumer/ModelConsumer.csproj" -c Release "-p:PropertyEditingPackageVersion=$($editingPackage.Version)" @settings -m:1 -warnaserror
    if ($LASTEXITCODE) { throw 'The model-only consumer failed to build.' }
    $modelAssets = Get-Content -Raw -LiteralPath "$modelConsumer/obj/project.assets.json" | ConvertFrom-Json -AsHashtable
    Assert-ConsumerPackages $modelAssets $package.DirectoryName "$($editingPackage.PackageId)/$($editingPackage.Version)" Restore
    $uiPackages = $modelAssets.libraries.Keys | Where-Object {
        $_ -like 'Microsoft.WindowsAppSDK*' -or $_ -like 'Microsoft.Windows.CsWinRT/*' -or $_ -like "$id/*" -or $_ -like 'JPSoftworks.DesktopToolkit.Core/*'
    }
    if ($uiPackages) { throw "The model-only consumer restored UI dependencies: $($uiPackages -join ', ')." }
    Write-Host 'PASS Model-only restore and source generation on .NET 8 and Windows-targeted .NET 8.'
}

& dotnet publish $project -r $rid -c Release -o $output @settings -m:1 -warnaserror
if ($LASTEXITCODE) { throw "Native AOT publish failed for $project." }
$assets = Get-Content -Raw -LiteralPath "$consumer/obj/project.assets.json" | ConvertFrom-Json -AsHashtable
if ($ControlsBundle) {
    $explicit = @($assets.project.frameworks.Values.dependencies.GetEnumerator() |
        Where-Object { !$_.Value.autoReferenced } | ForEach-Object Key)
    if ($explicit.Count -ne 1 -or $explicit[0] -cne $directId) {
        throw "Expected $directId as the only explicit package reference, found: $($explicit -join ', ')."
    }
    Write-Host "PASS Only explicit package reference: $directId."
}
$required = $packedVersions.Keys | ForEach-Object { "$_/$($packedVersions[$_])" }
Assert-ConsumerPackages $assets $package.DirectoryName $required $Flavor `
    -Runtime $rid -OutputDirectory $output -Resources App.xbf, PackageConsumer.pri
if (Test-Path -LiteralPath "$output/coreclr.dll") { throw 'The published consumer contains CoreCLR.' }
$nativeArchitecture = [Runtime.InteropServices.RuntimeInformation]::OSArchitecture.ToString()
if ($nativeArchitecture -ine $Architecture) {
    Write-Host "Published $Architecture Native AOT consumer. Runtime validation requires a matching Windows host."
    return
}
$stdout = Join-Path $work 'consumer.log'
$stderr = Join-Path $work 'consumer-error.log'
$process = Start-Process -FilePath "$output/PackageConsumer.exe" -WorkingDirectory $output -WindowStyle Hidden -PassThru `
    -RedirectStandardOutput $stdout -RedirectStandardError $stderr
if (!$process.WaitForExit(60000)) {
    $process.Kill()
    throw "The consumer timed out. See $work."
}
Get-Content -LiteralPath $stdout
if ($process.ExitCode -ne 0) {
    throw "The consumer failed ($($process.ExitCode)). $(Get-Content -Raw -LiteralPath $stderr)"
}
$checks = 'PASS SelectedObject', 'PASS Expandable parent text', 'PASS Mixed custom editor', 'PASS Responsive column headers', 'PASS Background model validation',
    'PASS Background PropertyChanged', 'PASS Localized validation', 'PASS Restored selection'
if ($ControlsBundle) {
    $checks += 'PASS Bundled Dialog resources and actions', 'PASS Breadcrumb menu veto and editor focus', 'PASS Shortcut template bindings'
}
foreach ($check in $checks) {
    if (!(Select-String -LiteralPath $stdout -SimpleMatch $check -Quiet)) { throw "The consumer did not complete '$check'." }
}
