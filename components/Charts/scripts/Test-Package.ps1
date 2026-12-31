[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$PackagePath,
    [ValidateSet('x64', 'ARM64', 'x86')][string]$Architecture = 'x64',
    [ValidateSet('Aot', 'Jit')][string]$Flavor = 'Aot',
    [string]$PreviousPackagePath,
    [switch]$ColdRestore
)

$ErrorActionPreference = 'Stop'
$componentRoot = Split-Path -Parent $PSScriptRoot
$root = Split-Path -Parent (Split-Path -Parent $componentRoot)
$id = 'JPSoftworks.DesktopToolkit.Controls.Charts'
$coreId = 'JPSoftworks.DesktopToolkit.Core'
$package = (Get-Item -LiteralPath $PackagePath).FullName
$validation = Join-Path ([IO.Path]::GetTempPath()) ('charts-' + [guid]::NewGuid().ToString('N').Substring(0, 8))
$feed = Join-Path $validation 'feed'
New-Item -ItemType Directory -Path $feed -Force | Out-Null
Copy-Item -LiteralPath $package -Destination $feed
$archive = [IO.Compression.ZipFile]::OpenRead($package)
try {
    foreach ($framework in 'net8.0', 'net10.0', 'net11.0') {
        $library = "lib/$framework-windows10.0.19041/$id"
        foreach ($entry in @("$library.dll", "$library.xml", "$library.pri", "$library/Themes/Generic.xaml")) {
            if (!$archive.GetEntry($entry)) { throw "Missing $entry in the Charts package." }
        }
    }
    foreach ($entry in 'LICENSE', 'licenses/DevDrive.LICENSE.txt') {
        if (!$archive.GetEntry($entry)) { throw "Missing $entry in the Charts package." }
    }
    $reader = [IO.StreamReader]::new($archive.GetEntry("$id.nuspec").Open())
    try { [xml]$spec = $reader.ReadToEnd() } finally { $reader.Dispose() }
} finally {
    $archive.Dispose()
}
$version = $spec.package.metadata.version
$dependencies = @($spec.package.metadata.dependencies.group.dependency)
$coreVersion = @($dependencies | Where-Object id -eq $coreId | ForEach-Object version | Sort-Object -Unique)
if ($coreVersion.Count -ne 1 -or
    $dependencies.id -notcontains 'Microsoft.Graphics.Win2D' -or
    $dependencies.id -notcontains 'Microsoft.WindowsAppSDK.WinUI' -or
    $dependencies.id -notcontains 'Microsoft.Windows.CsWinRT' -or
    $dependencies.id -contains 'Microsoft.WindowsAppSDK' -or
    $dependencies.id -contains 'Microsoft.Windows.SDK.BuildTools' -or
    $spec.package.metadata.license.InnerText -ne 'Apache-2.0') {
    throw 'Unexpected Charts package dependencies or license.'
}
$dependencyArchive = Join-Path (Split-Path -Parent $package) "$coreId.$($coreVersion[0]).nupkg"
Copy-Item -LiteralPath $dependencyArchive -Destination $feed
$galleryProject = Join-Path $root 'gallery/app/JPSoftworks.DesktopToolkit.Gallery.csproj'
$evaluation = & dotnet msbuild $galleryProject '-getItem:PackageVersion' '-p:Configuration=Release' "-p:Platform=$Architecture"
if ($LASTEXITCODE -ne 0) { throw 'Cannot evaluate the Gallery package versions.' }
$centralVersions = ($evaluation | Out-String | ConvertFrom-Json).Items.PackageVersion
$gallerySdk = ($centralVersions | Where-Object Identity -eq 'Microsoft.WindowsAppSDK').Version
$buildTools = ($centralVersions | Where-Object Identity -eq 'Microsoft.Windows.SDK.BuildTools').Version
if (!$gallerySdk -or !$buildTools) { throw 'Missing Windows App SDK or Build Tools version.' }

. "$root/eng/PackageConsumer.ps1"
$restoreArgs = New-ConsumerRestoreArguments $validation $feed -ColdRestore:$ColdRestore
$runtime = "win-$($Architecture.ToLowerInvariant())"

function Invoke-Dotnet([string[]]$Arguments) {
    & dotnet @Arguments
    if ($LASTEXITCODE -ne 0) { throw "dotnet $($Arguments[0]) failed. See $validation." }
}

function Invoke-Check([string]$Exe, [string[]]$Arguments, [int]$TimeoutSeconds = 60) {
    $process = Start-Process -FilePath $Exe -WorkingDirectory (Split-Path -Parent $Exe) `
        -ArgumentList $Arguments -WindowStyle Hidden -PassThru
    if (!$process.WaitForExit($TimeoutSeconds * 1000)) {
        Stop-Process -Id $process.Id
        throw "Charts check (PID $($process.Id)) timed out after $TimeoutSeconds seconds. See $validation."
    }
    if ($process.ExitCode -ne 0) {
        $code = '{0} (0x{0:X8})' -f $process.ExitCode
        throw "Charts check (PID $($process.Id)) failed with exit $code. See $validation."
    }
}

function Test-PreviousConsumer([string]$CandidateExe, [string]$Project) {
    $previous = (Get-Item -LiteralPath $PreviousPackagePath).FullName
    $name = [IO.Path]::GetFileNameWithoutExtension($previous)
    if (!$name.StartsWith("$id.", [StringComparison]::OrdinalIgnoreCase)) { throw "Expected a $id package." }
    $baseline = $name.Substring($id.Length + 1)
    if ($baseline -notmatch '^[0-9]+\.[0-9]+\.[0-9]+(-[0-9A-Za-z.-]+)?$' -or $baseline -eq $version) {
        throw "Expected a different released package version, got $baseline."
    }

    $oldCore = Join-Path (Split-Path -Parent $previous) "$coreId.$baseline.nupkg"
    Copy-Item -LiteralPath $previous, $oldCore -Destination $feed
    $sources = Join-Path $validation 'previous.zip'
    $folder = Join-Path $validation 'previous'
    $probe = 'components/Charts/tests/PackageConsumer'
    & git -C $root archive --format=zip -o $sources "v$baseline" -- $probe
    if ($LASTEXITCODE) { throw "Fetch tag v$baseline to run the Charts upgrade test." }
    [IO.Compression.ZipFile]::ExtractToDirectory($sources, $folder)
    $consumer = Join-Path $folder $probe
    $oldProject = Join-Path $consumer 'ChartsPackageConsumer.csproj'
    (Get-Content -LiteralPath $Project -Raw).Replace("Include=`"$id`" Version=`"$version`"", "Include=`"$id`" Version=`"[$baseline]`"") |
        Set-Content -LiteralPath $oldProject
    Invoke-Dotnet (@('build', $oldProject, '-c', 'Release', '-warnaserror') + $restoreArgs)
    $exe = Get-ChildItem -LiteralPath (Join-Path $consumer 'bin') -Recurse -Filter 'ChartsPackageConsumer.exe' |
        Select-Object -First 1
    $installed = Join-Path $exe.DirectoryName "$id.dll"
    $archive = [IO.Compression.ZipFile]::OpenRead($previous)
    try {
        $stream = $archive.GetEntry("lib/net8.0-windows10.0.19041/$id.dll").Open()
        try { $expected = (Get-FileHash -InputStream $stream).Hash } finally { $stream.Dispose() }
    } finally { $archive.Dispose() }
    if ((Get-FileHash -LiteralPath $installed).Hash -ne $expected) { throw 'Baseline DLL mismatch.' }
    $report = Join-Path $consumer 'baseline.txt'
    Invoke-Check $exe.FullName @('"' + $report + '"')
    if ((Get-Content -LiteralPath $report -Raw) -ne 'Passed') { throw "Baseline failed. See $report." }

    # Keep the original app assembly and compiled XAML. Replace only the Toolkit runtime assets.
    $candidate = Split-Path -Parent $CandidateExe
    $app = Join-Path $exe.DirectoryName 'ChartsPackageConsumer.dll'
    $original = (Get-FileHash -LiteralPath $app).Hash
    Get-ChildItem -LiteralPath $candidate | Where-Object { $_.Name -like "$id*" -or $_.Name -like "$coreId*" } |
        Copy-Item -Destination $exe.DirectoryName -Recurse -Force
    if ((Get-FileHash -LiteralPath $app).Hash -ne $original -or
        (Get-FileHash -LiteralPath $installed).Hash -ne (Get-FileHash -LiteralPath (Join-Path $candidate "$id.dll")).Hash) {
        throw 'The upgrade must preserve the consumer and use the exact candidate DLL.'
    }
    $report = Join-Path $consumer 'upgrade.txt'
    Invoke-Check $exe.FullName @('"' + $report + '"')
    if ((Get-Content -LiteralPath $report -Raw) -ne 'Passed') { throw "Upgrade failed. See $report." }
    Write-Host "The unchanged $baseline JIT consumer loaded $version and passed."

    $rebuild = Join-Path $validation 'rebuild'
    [IO.Compression.ZipFile]::ExtractToDirectory($sources, $rebuild)
    $sourceDir = Join-Path $rebuild $probe
    Copy-Item -LiteralPath $Project -Destination $sourceDir
    $sourceProject = Join-Path $sourceDir 'ChartsPackageConsumer.csproj'
    Invoke-Dotnet (@('build', $sourceProject, '-c', 'Release', '-warnaserror') + $restoreArgs)
    $rebuilt = Get-ChildItem -LiteralPath (Join-Path $sourceDir 'bin') -Recurse -Filter 'ChartsPackageConsumer.exe' |
        Select-Object -First 1
    $assets = Get-Content -LiteralPath (Join-Path $sourceDir 'obj/project.assets.json') -Raw | ConvertFrom-Json -AsHashtable
    Assert-ConsumerPackages $assets $feed @("$id/$version", "$coreId/$($coreVersion[0])") Jit `
        -Runtime $runtime -OutputDirectory $rebuilt.DirectoryName -Resources App.xbf, ChartPage.xbf, ChartsPackageConsumer.pri
    $report = Join-Path $sourceDir 'rebuilt.txt'
    Invoke-Check $rebuilt.FullName @('"' + $report + '"')
    if ((Get-Content -LiteralPath $report -Raw) -ne 'Passed') { throw "Source upgrade failed. See $report." }
    Write-Host "The $baseline sources rebuilt and passed against $version."
}

function Test-Standalone([string]$Framework, [bool]$Aot, [string]$WindowsAppSdkVersion) {
    $frameworkVersion = $Framework.Split('-')[0]
    $mode = if ($Aot) { "$frameworkVersion-aot" } else { "$frameworkVersion-jit" }
    $consumer = Join-Path $validation $mode
    New-Item -ItemType Directory -Path $consumer | Out-Null
    Get-ChildItem -LiteralPath (Join-Path $componentRoot 'tests/PackageConsumer') -File |
        Copy-Item -Destination $consumer
    $project = Join-Path $consumer 'ChartsPackageConsumer.csproj'
    $sdkReference = if ($WindowsAppSdkVersion) {
        '    <PackageReference Include="Microsoft.WindowsAppSDK" Version="{0}" />' -f $WindowsAppSdkVersion
    } else { '' }
    @"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>WinExe</OutputType>
    <ApplicationManifest>app.manifest</ApplicationManifest>
    <TargetFramework>$Framework</TargetFramework>
    <TargetPlatformMinVersion>10.0.19041.0</TargetPlatformMinVersion>
    <UseWinUI>true</UseWinUI>
    <WinUISDKReferences>false</WinUISDKReferences>
    <WindowsPackageType>None</WindowsPackageType>
    <WindowsAppSDKSelfContained>true</WindowsAppSDKSelfContained>
    <SelfContained>true</SelfContained>
    <PublishAot>$($Aot.ToString().ToLowerInvariant())</PublishAot>
    <RuntimeIdentifier>win-$($Architecture.ToLowerInvariant())</RuntimeIdentifier>
    <Platform>$Architecture</Platform>
    <ImplicitUsings>enable</ImplicitUsings>
    <AllowUnsafeBlocks>true</AllowUnsafeBlocks>
    <Nullable>enable</Nullable>
  </PropertyGroup>
  <ItemGroup>
    <Manifest Include="app.manifest" />
    <PackageReference Include="$id" Version="$version" />
$sdkReference
    <PackageReference Include="Microsoft.Windows.SDK.BuildTools" Version="$buildTools" PrivateAssets="all" />
  </ItemGroup>
  <Target Name="CopyProbeXamlToPublish" AfterTargets="Publish" Condition="'`$(PublishAot)' == 'true'">
    <ItemGroup>
      <ProbeXaml Include="`$(TargetDir)App.xbf;`$(TargetDir)ChartPage.xbf;`$(TargetDir)`$(AssemblyName).pri" />
    </ItemGroup>
    <Copy SourceFiles="@(ProbeXaml)" DestinationFolder="`$(PublishDir)" SkipUnchangedFiles="true" />
  </Target>
</Project>
"@ | Set-Content -LiteralPath $project
    if ($Aot) {
        $out = Join-Path $consumer 'publish'
        Invoke-Dotnet (@('publish', $project, '-c', 'Release', '-o', $out, '-warnaserror',
            "-bl:$consumer/publish.binlog") + $restoreArgs)
        $exe = Join-Path $out 'ChartsPackageConsumer.exe'
    } else {
        Invoke-Dotnet (@('build', $project, '-c', 'Release', '-warnaserror',
            "-bl:$consumer/build.binlog") + $restoreArgs)
        $exe = (Get-ChildItem -LiteralPath (Join-Path $consumer 'bin') -Recurse -File -Filter 'ChartsPackageConsumer.exe' |
            Select-Object -First 1).FullName
    }

    $assetsPath = Join-Path $consumer 'obj/project.assets.json'
    $assets = Get-Content -LiteralPath $assetsPath -Raw | ConvertFrom-Json -AsHashtable
    $publishMode = if ($Aot) { 'Aot' } else { 'Jit' }
    Assert-ConsumerPackages $assets $feed @("$id/$version", "$coreId/$($coreVersion[0])") $publishMode `
        -Runtime $runtime -OutputDirectory (Split-Path -Parent $exe) -Resources App.xbf, ChartPage.xbf, ChartsPackageConsumer.pri
    $target = $assets.targets.Keys -like "$frameworkVersion-windows*/$runtime" | Select-Object -First 1
    $selected = $assets.targets[$target]["$id/$version"]
    $expectedAsset = "lib/$frameworkVersion-windows10.0.19041/$id.dll"
    if ($expectedAsset -notin $selected.compile.Keys -or $expectedAsset -notin $selected.runtime.Keys) {
        throw "NuGet did not select $expectedAsset in $assetsPath."
    }
    if (!$WindowsAppSdkVersion) {
        if ($assets.libraries.Keys -like 'Microsoft.WindowsAppSDK/*') {
            throw "The $mode consumer restored the full Windows App SDK. See $assetsPath."
        }
    }
    $report = Join-Path $consumer 'result.txt'
    Invoke-Check $exe @('"' + $report + '"')
    if ((Get-Content -LiteralPath $report -Raw) -ne 'Passed') {
        throw "Standalone $mode rendering did not pass. See $report."
    }
    Write-Host "The $mode package consumer loaded chart templates and drew Win2D surfaces twice."
    if (!$Aot -and $PreviousPackagePath) { Test-PreviousConsumer $exe $project }
}

Write-Host "Validating $id $version at $validation"
$dev = Join-Path $componentRoot 'dev/JPSoftworks.DesktopToolkit.Controls.Charts.DevApp.csproj'
$devOutput = Join-Path $validation 'dev'
Invoke-Dotnet (@('build', $dev, '-c', 'Release', '-warnaserror', "-p:Platform=$Architecture", '-p:EnableSmokeTests=true',
    '-p:UseChartsPackage=true', "-p:ChartsPackageVersion=$version", '-p:UseArtifactsOutput=true',
    "-p:ArtifactsPath=$devOutput", "-bl:$validation/dev.binlog") + $restoreArgs)
$devExe = Get-ChildItem -LiteralPath (Join-Path $devOutput 'bin') -Filter 'JPSoftworks.DesktopToolkit.Controls.Charts.DevApp.exe' -Recurse -File |
    Select-Object -First 1
if (!$devExe) { throw "The package smoke host was not built. See $validation." }
$assetsPath = Join-Path $devOutput 'obj/JPSoftworks.DesktopToolkit.Controls.Charts.DevApp/project.assets.json'
$assets = Get-Content -LiteralPath $assetsPath -Raw | ConvertFrom-Json -AsHashtable
Assert-ConsumerPackages $assets $feed "$id/$version" Jit -Runtime $runtime -OutputDirectory $devExe.DirectoryName `
    -Resources App.xbf, MainWindow.xbf, "$($devExe.BaseName).pri"
$report = Join-Path $validation 'smoke-results.json'
& "$root/eng/Invoke-ControlTest.ps1" -Slug charts -Framework (@($assets.project.frameworks.Keys)[0]) -Architecture $Architecture `
    -AssetsPath $assetsPath -OutputLog $report -Run {
    param($report)
    try {
        Invoke-Check $devExe.FullName @('--smoke-test', ('"' + $report + '"')) -TimeoutSeconds 360
        $results = Get-Content -LiteralPath $report -Raw | ConvertFrom-Json
        if (!$results.Passed -or !$results.Checks.Count) { throw "The package smoke checks failed. See $report." }
        Write-Host "Passed $($results.Checks.Count) chart smoke checks."
        Get-Content -LiteralPath $env:TOOLKIT_TEST_TRACE_FILE -ErrorAction SilentlyContinue | Write-Host
    } catch {
        Add-Content -LiteralPath $env:TOOLKIT_TEST_TRACE_FILE -Value $_.Exception.Message -ErrorAction SilentlyContinue
        Get-Content -LiteralPath $report -Tail 6 -ErrorAction SilentlyContinue | Write-Host
        throw
    }
}
Test-Standalone 'net8.0-windows10.0.26100.0' $false
if ($Flavor -eq 'Aot') {
    Test-Standalone 'net10.0-windows10.0.26100.0' $true
    Test-Standalone 'net11.0-windows10.0.26100.0' $true $gallerySdk
}
