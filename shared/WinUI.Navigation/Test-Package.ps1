[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$ComponentSlug,
    [Parameter(Mandatory)][string[]]$ExpectedChecks,
    [Parameter(Mandatory)][string]$PackagePath,
    [string[]]$Dependencies = @('core'),
    [switch]$PublishOnly,
    [ValidateSet('x64', 'ARM64')][string]$Architecture = 'x64',
    [ValidateSet('Aot')][string]$Flavor = 'Aot',
    [ValidateSet('net8.0-windows10.0.19041', 'net10.0-windows10.0.19041', 'net11.0-windows10.0.19041')]
    [string]$TargetFramework = 'net11.0-windows10.0.19041',
    [string]$WindowsAppSdkVersion = '1.8.260317003',
    [string]$DotNetSdkVersion,
    [string]$WorkRoot,
    [switch]$ColdRestore,
    [switch]$Offline
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$package = Get-Item -LiteralPath $PackagePath
$catalog = & "$root/eng/Get-Components.ps1"
$control = $catalog | Where-Object slug -eq $ComponentSlug
if ($package.Name -ne "$($control.packageId).$($control.version).nupkg") { throw "Expected the $ComponentSlug package." }
$component = Split-Path -Parent (Split-Path -Parent (Join-Path $root $control.project))
$packages = $catalog | Where-Object { $_.slug -eq $ComponentSlug -or $_.slug -in $Dependencies }

# A feed containing only new packages can mask an outdated dependency floor.
$archive = [IO.Compression.ZipFile]::OpenRead($package.FullName)
try {
    $reader = [IO.StreamReader]::new($archive.GetEntry("$($control.packageId).nuspec").Open())
    try { $manifest = [xml]$reader.ReadToEnd() } finally { $reader.Dispose() }
} finally { $archive.Dispose() }
$groups = $manifest.package.metadata.dependencies.group
if (!$groups) { throw "Missing dependency groups in $package." }
foreach ($group in $groups) {
    foreach ($dependency in ($packages | Where-Object slug -in $Dependencies)) {
        $entry = $group.dependency | Where-Object id -eq $dependency.packageId
        if (!$entry -or $entry.version -cne $dependency.version) {
            throw "$($group.targetFramework) must require $($dependency.packageId) $($dependency.version) in $package."
        }
    }
}

$work = if ($WorkRoot) {
    $scratch = [IO.Directory]::CreateDirectory([IO.Path]::GetFullPath($WorkRoot)).FullName
    [IO.Directory]::CreateDirectory((Join-Path $scratch ('dt-nav-' + [IO.Path]::GetRandomFileName()))).FullName
} else {
    [IO.Directory]::CreateTempSubdirectory('dt-nav-').FullName
}
$consumer = [IO.Directory]::CreateDirectory((Join-Path $work 'consumer')).FullName
$publish = Join-Path $work 'publish'
Write-Host "Validating the $Architecture $TargetFramework Native AOT consumer in $work"

Copy-Item -LiteralPath "$component/tests/App.xaml", "$component/tests/App.xaml.cs",
    "$PSScriptRoot/ControlTestHelpers.cs", "$PSScriptRoot/PackageConsumer/PackageConsumer.csproj" -Destination $consumer
Copy-Item -LiteralPath "$root/eng/WinUI.ControlTests.manifest" -Destination "$consumer/app.manifest"
foreach ($file in 'Directory.Build.props', 'Directory.Build.targets', 'Directory.Packages.props') {
    Set-Content -LiteralPath "$work/$file" -Value '<Project />'
}
if ($DotNetSdkVersion) {
    @{ sdk = @{ version = $DotNetSdkVersion; rollForward = 'disable' } } | ConvertTo-Json |
        Set-Content -LiteralPath "$work/global.json" -Encoding utf8
} else {
    Copy-Item -LiteralPath "$root/global.json" -Destination $work
}

[xml]$config = @'
<configuration>
  <packageSources><clear /></packageSources>
  <packageSourceMapping><clear /></packageSourceMapping>
  <fallbackPackageFolders><clear /></fallbackPackageFolders>
</configuration>
'@
function Add-PackageSource([string]$Name, [string]$Path, [string]$Pattern) {
    $source = $config.CreateElement('add')
    $source.SetAttribute('key', $Name)
    $source.SetAttribute('value', $Path)
    [void]$config.configuration.packageSources.AppendChild($source)
    $mapping = $config.CreateElement('packageSource')
    $mapping.SetAttribute('key', $Name)
    $entry = $config.CreateElement('package')
    $entry.SetAttribute('pattern', $Pattern)
    [void]$mapping.AppendChild($entry)
    [void]$config.configuration.packageSourceMapping.AppendChild($mapping)
}

Add-PackageSource 'packed' $package.DirectoryName 'JPSoftworks.DesktopToolkit.*'
$cache = if ($env:NUGET_PACKAGES) { $env:NUGET_PACKAGES } else { Join-Path $env:USERPROFILE '.nuget/packages' }
if (Test-Path -LiteralPath $cache -PathType Container) {
    Add-PackageSource 'cached' (Resolve-Path -LiteralPath $cache).ProviderPath '*'
}
if (!$Offline) {
    Add-PackageSource 'nuget.org' 'https://api.nuget.org/v3/index.json' '*'
}
$configPath = Join-Path $work 'NuGet.Config'
$config.Save($configPath)

$versions = ([xml](Get-Content -Raw -LiteralPath "$root/Directory.Packages.props")).Project.ItemGroup.PackageVersion
$buildTools = ($versions | Where-Object Include -eq 'Microsoft.Windows.SDK.BuildTools').Version
$analyzer = ($versions | Where-Object Include -eq 'Microsoft.Windows.SDK.BuildTools.WinUIAnalyzer').Version
$runtime = 'win-' + $Architecture.ToLowerInvariant()
$publishArgs = @('publish', 'PackageConsumer.csproj', '-c', 'Release', '-r', $runtime, '-o', $publish, '-warnaserror',
    "-p:ConsumerTargetFramework=$TargetFramework", "-p:Platform=$Architecture", "-p:ControlPackageId=$($control.packageId)", "-p:ControlPackageVersion=$($control.version)",
    "-p:ConsumerWindowsAppSdkVersion=$WindowsAppSdkVersion", "-p:ConsumerBuildToolsVersion=$buildTools",
    "-p:ConsumerAnalyzerVersion=$analyzer", "-p:RestoreConfigFile=$configPath", "-bl:$work/publish.binlog")
if ($ColdRestore -or $Offline) {
    $publishArgs += "-p:RestorePackagesPath=$work/n"
}
if ($Offline) {
    $publishArgs += '-p:NuGetAudit=false'
}
Push-Location $consumer
try {
    & dotnet.exe @publishArgs
    if ($LASTEXITCODE -ne 0) { throw "Native AOT publish failed. See $work." }
} finally {
    Pop-Location
}

$assets = Get-Content -Raw -LiteralPath "$consumer/obj/project.assets.json" | ConvertFrom-Json -AsHashtable
$expectedPackages = $packages | ForEach-Object { "$($_.packageId)/$($_.version)" }
$actualPackages = $assets.libraries.Keys | Where-Object { $_ -like 'JPSoftworks.DesktopToolkit.*' }
$extra = $actualPackages | Where-Object { $_ -notin $expectedPackages }
if ($extra) { throw "Unexpected toolkit dependencies in the $ComponentSlug consumer: $extra" }
foreach ($reference in $packages) {
    $identity = "$($reference.packageId)/$($reference.version)"
    $archive = if ($reference.slug -eq $ComponentSlug) { $package.FullName }
        else { Join-Path $package.DirectoryName "$($reference.packageId).$($reference.version).nupkg" }
    $hash = (Get-FileHash -LiteralPath $archive -Algorithm SHA512).Hash
    $expected = [Convert]::ToBase64String([Convert]::FromHexString($hash))
    if ($assets.libraries[$identity].sha512 -cne $expected) {
        throw "The restored $identity differs from the local package. Use -ColdRestore."
    }
}

$required = @('App.xbf', 'PackageConsumer.pri', "$($control.packageId)/Themes/Generic.xbf")
if ($ComponentSlug -eq 'omnibox') { $required += "$($control.packageId)/Themes/OmniboxEditorResources.xbf" }
foreach ($path in $required) {
    if (!(Test-Path -LiteralPath "$publish/$path" -PathType Leaf)) { throw "Missing $path in the published consumer." }
}
if ((Test-Path -LiteralPath "$publish/coreclr.dll") -or (Test-Path -LiteralPath "$publish/PackageConsumer.dll")) {
    throw 'The published consumer contains the managed app or CoreCLR.'
}
$executable = Join-Path $publish 'PackageConsumer.exe'
$stream = [IO.File]::OpenRead($executable)
try {
    $pe = [System.Reflection.PortableExecutable.PEReader]::new($stream)
    try {
        $machine = @{ x64 = 'Amd64'; ARM64 = 'Arm64' }[$Architecture]
        if ($pe.PEHeaders.CorHeader -or $pe.PEHeaders.CoffHeader.Machine.ToString() -ne $machine) {
            throw "Expected a native $Architecture executable."
        }
    } finally { $pe.Dispose() }
} finally { $stream.Dispose() }
Write-Host "PASS Published a native $Architecture consumer using the local $ComponentSlug package and its dependencies."

if ($PublishOnly) {
    Write-Output $publish
    return
}
if ([Runtime.InteropServices.RuntimeInformation]::OSArchitecture.ToString() -ine $Architecture) {
    Write-Host "Runtime validation requires a matching $Architecture Windows host."
    return
}
$stdout = Join-Path $work 'consumer.log'
$stderr = Join-Path $work 'consumer-error.log'
$process = Start-Process -FilePath $executable -WorkingDirectory $publish -WindowStyle Hidden -PassThru `
    -RedirectStandardOutput $stdout -RedirectStandardError $stderr
if (!$process.WaitForExit(60000)) {
    $process.Kill()
    throw "The native consumer timed out. See $work."
}
Get-Content -LiteralPath $stdout
if ($process.ExitCode -ne 0) {
    throw "The native consumer failed ($($process.ExitCode)). $(Get-Content -Raw -LiteralPath $stderr)"
}
foreach ($check in $ExpectedChecks) {
    if (!(Select-String -LiteralPath $stdout -SimpleMatch $check -Quiet)) { throw "The native consumer did not complete '$check'." }
}
