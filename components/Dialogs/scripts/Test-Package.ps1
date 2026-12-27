[CmdletBinding(DefaultParameterSetName = 'Verify')]
param(
    [Parameter(Mandatory, ParameterSetName = 'Verify')][string]$PackagePath,
    [Parameter(Mandatory, ParameterSetName = 'Setup')][string]$SetupDirectory,
    [ValidateSet('x64', 'ARM64')][string]$Architecture = 'x64',
    [ValidateSet('Jit', 'Trimmed', 'Aot')][string[]]$Flavor = 'Aot',
    [switch]$ColdRestore,
    [Parameter(ParameterSetName = 'Verify')][switch]$RequireForeground
)

$ErrorActionPreference = 'Stop'
$component = Split-Path -Parent $PSScriptRoot
$root = [IO.Path]::GetFullPath((Join-Path $component '../..'))
$app = 'DialogsPackageConsumer'

function Copy-Consumer([string]$Destination) {
    $source = "$component/tests/PackageConsumer"
    Copy-Item -LiteralPath "$source/$app.csproj", "$source/App.xaml", "$source/App.xaml.cs",
        "$source/RenameDialog.xaml", "$source/RenameDialog.xaml.cs" -Destination $Destination
    Copy-Item -LiteralPath "$root/eng/WinUI.ControlTests.manifest" -Destination "$Destination/app.manifest"
}

if ($PSCmdlet.ParameterSetName -eq 'Setup') {
    Copy-Consumer $SetupDirectory
    return
}

. "$root/eng/PackageConsumer.ps1"
$package = Get-Item -LiteralPath $PackagePath
$metadata = ([xml](Get-Content -Raw -LiteralPath "$component/component.props")).Project.PropertyGroup
$id = $metadata.PackageId
$version = $metadata.Version
$core = 'JPSoftworks.DesktopToolkit.Core'
if ($package.Name -ne "$id.$version.nupkg") { throw "Expected $id $version." }
$versions = ([xml](Get-Content -Raw -LiteralPath "$root/Directory.Packages.props")).Project.ItemGroup.PackageVersion
$tools = ($versions | Where-Object Include -eq 'Microsoft.Windows.SDK.BuildTools').Version
$rid = 'win-' + $Architecture.ToLowerInvariant()
$work = [IO.Directory]::CreateTempSubdirectory('dt-dialogs-').FullName
Write-Host "Validating $id $version in $work"
foreach ($file in 'Directory.Build.props', 'Directory.Build.targets', 'Directory.Packages.props') {
    Set-Content -LiteralPath "$work/$file" -Value '<Project />'
}
$settings = New-ConsumerRestoreArguments $work $package.DirectoryName -ColdRestore:$ColdRestore
$resources = @('App.xbf', 'RenameDialog.xbf', "$app.pri", "$id/Themes/DialogResources.xbf", "$id/Themes/DialogHeader.xbf",
    "$id/Themes/Generic.xbf", "$id/Themes/DialogStyles.xbf")
foreach ($mode in ($Flavor | Select-Object -Unique)) {
    $consumer = [IO.Directory]::CreateDirectory("$work/$mode").FullName
    Copy-Consumer $consumer
    $output = "$consumer/publish"
    $aot = $mode -eq 'Aot'
    $trim = $mode -ne 'Jit'
    & dotnet publish "$consumer/$app.csproj" -c Release -r $rid -o $output -warnaserror -nr:false @settings `
        "-p:DialogsVersion=$version" "-p:BuildToolsVersion=$tools" "-p:Platform=$Architecture" `
        "-p:PublishAot=$aot" "-p:PublishTrimmed=$trim"
    if ($LASTEXITCODE) { throw "Dialogs $mode publish failed. See $consumer." }

    $assets = Get-Content -Raw -LiteralPath "$consumer/obj/project.assets.json" | ConvertFrom-Json -AsHashtable
    $direct = @($assets.project.frameworks.Values.dependencies.Keys -like 'JPSoftworks.DesktopToolkit.*')
    if ($direct.Count -ne 1 -or $direct[0] -ne $id) { throw "Expected only $id as a direct Toolkit dependency." }
    Assert-ConsumerPackages $assets $package.DirectoryName @("$id/$version", "$core/$version") $mode `
        -Runtime $rid -OutputDirectory $output -Resources $resources
    if ((Test-Path -LiteralPath "$output/coreclr.dll") -eq $aot -or (Test-Path -LiteralPath "$output/$app.dll") -eq $aot) {
        throw "Unexpected runtime layout for $mode."
    }
    if ([Runtime.InteropServices.RuntimeInformation]::OSArchitecture.ToString() -ine $Architecture) {
        if ($RequireForeground) { throw "Foreground checks require a matching $Architecture host." }
        Write-Host "Published $mode for $Architecture. Runtime checks require a matching host."
        continue
    }

    $stdout = "$consumer/results.log"
    $stderr = "$consumer/errors.log"
    $process = Start-Process -FilePath "$output/$app.exe" -WorkingDirectory $output -WindowStyle Hidden -PassThru `
        -RedirectStandardOutput $stdout -RedirectStandardError $stderr
    if (!$process.WaitForExit(60000)) {
        $process.Kill()
        throw "Dialogs $mode consumer timed out. See $consumer."
    }
    Get-Content -LiteralPath $stdout
    if ($process.ExitCode) { throw "Dialogs $mode failed ($($process.ExitCode)). $(Get-Content -Raw -LiteralPath $stderr)" }
    foreach ($check in 'Default Dialog', 'Custom modal window activation', 'Modal validation', 'XAML dialog', 'Optional dialog style', 'Localization overrides') {
        if (!(Select-String -Quiet -LiteralPath $stdout -SimpleMatch "PASS $check")) { throw "$mode did not complete '$check'." }
    }
    if ($RequireForeground -and @(Select-String -LiteralPath $stdout -Pattern '^PASS Modal foreground for ').Count -ne 4) {
        throw "$mode did not verify all four foreground cases. Run on an interactive desktop with the consumer in front."
    }
}
