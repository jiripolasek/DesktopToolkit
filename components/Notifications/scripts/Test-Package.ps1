[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$PackagePath,
    [ValidateSet('x64', 'ARM64')][string]$Architecture = 'x64',
    [ValidateSet('Aot', 'Trimmed', 'Jit')][string[]]$Flavor = 'Aot',
    [switch]$ColdRestore,
    [switch]$UsePublishedCore,
    [switch]$CheckAnnouncements
)

$ErrorActionPreference = 'Stop'
$component = Split-Path -Parent $PSScriptRoot
$root = [IO.Path]::GetFullPath((Join-Path $component '../..'))
$package = Get-Item -LiteralPath $PackagePath
$metadata = ([xml](Get-Content -Raw -LiteralPath "$component/component.props")).Project.PropertyGroup
$id = $metadata.PackageId
$core = 'JPSoftworks.DesktopToolkit.Core'
$versions = ([xml](Get-Content -Raw -LiteralPath "$root/Directory.Packages.props")).Project.ItemGroup.PackageVersion
$tools = ($versions | Where-Object Include -eq 'Microsoft.Windows.SDK.BuildTools').Version
$templates = Get-ChildItem -LiteralPath "$component/src/Themes" -Filter '*.xaml' -Recurse | ForEach-Object {
    [IO.Path]::ChangeExtension([IO.Path]::GetRelativePath("$component/src", $_.FullName), 'xbf').Replace('\', '/')
}
$archive = [IO.Compression.ZipFile]::OpenRead($package.FullName)
try {
    $stream = $archive.GetEntry("$id.nuspec").Open()
    try {
        $manifest = [xml]::new()
        $manifest.Load($stream)
    } finally { $stream.Dispose() }
    $version = $manifest.package.metadata.version
    foreach ($target in 'net8.0', 'net10.0', 'net11.0') {
        $tfm = "$target-windows10.0.19041"
        $group = $manifest.package.metadata.dependencies.group | Where-Object targetFramework -eq $tfm
        $dependency = @($group.dependency | Where-Object id -eq $core)
        if ($dependency.Count -ne 1 -or $dependency[0].version -cne $version) {
            throw "$id for $tfm must require the matching $core $version."
        }
        $files = @("lib/$tfm/$id.dll", "lib/$tfm/$id.xml", "lib/$tfm/$id.pri", "buildTransitive/$tfm/$id.targets")
        $files += $templates | ForEach-Object { "buildTransitive/$tfm/$_" }
        foreach ($file in $files) {
            if (!$archive.GetEntry($file).Length) { throw "Missing $file in $package." }
        }
    }
} finally { $archive.Dispose() }

$work = [IO.Directory]::CreateTempSubdirectory('dt-notices-').FullName
Write-Host "Checking $id $version in $work"
$localPattern = if ($UsePublishedCore) { $id } else { 'JPSoftworks.DesktopToolkit.*' }
$feed = [Security.SecurityElement]::Escape($package.DirectoryName)
@"
<configuration>
  <packageSources>
    <clear />
    <add key="local" value="$feed" />
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
  </packageSources>
  <packageSourceMapping>
    <packageSource key="local"><package pattern="$localPattern" /></packageSource>
    <packageSource key="nuget.org"><package pattern="*" /></packageSource>
  </packageSourceMapping>
  <fallbackPackageFolders><clear /></fallbackPackageFolders>
</configuration>
"@ | Set-Content -LiteralPath "$work/NuGet.Config"
foreach ($file in 'Directory.Build.props', 'Directory.Build.targets', 'Directory.Packages.props') {
    Set-Content -LiteralPath "$work/$file" -Value '<Project />'
}

$settings = @("-p:NotificationsVersion=$version", "-p:BuildToolsVersion=$tools", "-p:Platform=$Architecture",
    "-p:RestoreConfigFile=$work/NuGet.Config")
if ($ColdRestore -or $UsePublishedCore) { $settings += "-p:RestorePackagesPath=$work/packages" }
$rid = 'win-' + $Architecture.ToLowerInvariant()
$canRun = [Runtime.InteropServices.RuntimeInformation]::OSArchitecture.ToString() -ieq $Architecture
if ($CheckAnnouncements -and $canRun) {
    cl.exe /nologo /EHsc /std:c++20 "$component/tests/CheckAnnouncements.cpp" "/Fo$work/CheckAnnouncements.obj" `
        "/Fe$work/CheckAnnouncements.exe" /link user32.lib ole32.lib oleaut32.lib
    if ($LASTEXITCODE) { throw 'Could not build the UI Automation listener.' }
}
foreach ($mode in $Flavor) {
    # Run the control suite as an independent app, without project references or Gallery resources.
    $app = [IO.Directory]::CreateDirectory("$work/$mode").FullName
    Copy-Item -LiteralPath "$component/tests/PackageConsumer/PackageConsumer.csproj", "$component/tests/App.xaml" -Destination $app
    Copy-Item -Path "$component/tests/App*.cs" -Destination $app
    Copy-Item -LiteralPath "$root/shared/WinUI.Navigation/ControlTestHelpers.cs", "$root/shared/WinUI.Lifetime/ElementLifetime.cs" -Destination $app
    Copy-Item -LiteralPath "$component/tests/ExpansionBindingPage.xaml", "$component/tests/ExpansionBindingPage.xaml.cs" -Destination $app
    Copy-Item -LiteralPath "$component/tests/Strings" -Destination $app -Recurse
    Copy-Item -LiteralPath "$root/eng/WinUI.ControlTests.manifest" -Destination "$app/app.manifest"
    $output = "$app/publish"
    $aot = $mode -eq 'Aot'
    $trim = $mode -ne 'Jit'
    dotnet publish "$app/PackageConsumer.csproj" -c Release -r $rid -o $output -warnaserror @settings `
        "-p:PublishAot=$aot" "-p:PublishTrimmed=$trim"
    if ($LASTEXITCODE) { throw "$mode publish failed." }

    $assets = Get-Content -Raw -LiteralPath "$app/obj/project.assets.json" | ConvertFrom-Json -AsHashtable
    foreach ($name in $id, $core) {
        if ($name -eq $core -and $UsePublishedCore) {
            if (!$assets.libraries.ContainsKey("$core/$version")) { throw "Expected $core $version from NuGet.org." }
            Write-Host "Using $core $version from NuGet.org."
            continue
        }
        $file = if ($name -eq $id) { $package.FullName } else { Join-Path $package.DirectoryName "$core.$version.nupkg" }
        $hash = (Get-FileHash -LiteralPath $file -Algorithm SHA512).Hash
        if ($assets.libraries["$name/$version"].sha512 -cne [Convert]::ToBase64String([Convert]::FromHexString($hash))) {
            throw "Restored $name differs from $file. Use -ColdRestore."
        }
    }
    if ((Test-Path -LiteralPath "$output/coreclr.dll") -eq $aot) { throw "Unexpected runtime for $mode." }
    foreach ($template in $templates) {
        if (!(Test-Path -LiteralPath "$output/$id/$template")) { throw "Missing published $template." }
    }
    if (!$canRun) {
        Write-Host "Published $mode for $Architecture. Run on matching hardware to check the UI."
        continue
    }
    $process = Start-Process -FilePath "$output/PackageConsumer.exe" -WorkingDirectory $output -WindowStyle Hidden -PassThru `
        -RedirectStandardOutput "$app/results.log" -RedirectStandardError "$app/errors.log"
    if ($CheckAnnouncements) {
        $listener = Start-Process -FilePath "$work/CheckAnnouncements.exe" -ArgumentList $process.Id -WindowStyle Hidden -PassThru `
            -RedirectStandardOutput "$app/announcements.log"
    }
    if (!$process.WaitForExit(90000)) {
        $process.Kill()
        throw "$mode consumer timed out. See $app."
    }
    Get-Content -LiteralPath "$app/results.log"
    if ($process.ExitCode -ne 0 -or !(Select-String -Quiet -LiteralPath "$app/results.log" -Pattern '^PASS All [1-9][0-9]* notification tests$')) {
        throw "$mode consumer failed ($($process.ExitCode)). $(Get-Content -Raw -LiteralPath "$app/errors.log")"
    }
    if ($CheckAnnouncements) {
        if (!$listener.WaitForExit(10000)) {
            $listener.Kill()
            throw "$mode UI Automation listener timed out."
        }
        Get-Content -LiteralPath "$app/announcements.log"
        if ($listener.ExitCode) { throw "$mode announcement check failed." }
    }
}
