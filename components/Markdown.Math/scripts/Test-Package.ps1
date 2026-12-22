[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$PackagePath,
    [ValidateSet('x64', 'ARM64')][string]$Architecture = 'x64',
    [ValidateSet('Aot', 'Trimmed', 'Jit')][string]$Flavor = 'Aot',
    [switch]$ColdRestore
)

$ErrorActionPreference = 'Stop'
$package = Get-Item -LiteralPath $PackagePath
$component = Split-Path -Parent $PSScriptRoot
$root = [IO.Path]::GetFullPath((Join-Path $component '../..'))
$metadata = ([xml](Get-Content -Raw -LiteralPath "$component/component.props")).Project.PropertyGroup
$version = $metadata.Version
$id = $metadata.PackageId
$markdown = Join-Path $package.DirectoryName "JPSoftworks.DesktopToolkit.Controls.Markdown.$version.nupkg"
if (!(Test-Path -LiteralPath $markdown)) {
    # A single-component build only packs Core and the selected component.
    & dotnet pack "$component/../Markdown/src" -c Release "-p:Platform=$Architecture" -warnaserror -o $package.DirectoryName
    if ($LASTEXITCODE) { throw 'Could not pack the Markdown dependency.' }
}
$work = Join-Path $root "artifacts/math-$Architecture-$Flavor"
$cache = Join-Path $work 'packages'
if ($ColdRestore) { $cache = Join-Path $work ([IO.Path]::GetRandomFileName()) }
$publish = Join-Path $work 'publish'
$rid = 'win-' + $Architecture.ToLowerInvariant()
Write-Host "Checking $id $version on $rid ($Flavor, .NET SDK $(dotnet --version))"
$arguments = @(
    'publish', "$component/dev/$id.DevApp.csproj", '-c', 'Release', '-f', 'net11.0-windows10.0.19041',
    '-r', $rid, "-p:Platform=$Architecture", '-warnaserror', "-p:MathPackageVersion=$version",
    "-p:PublishAot=$($Flavor -eq 'Aot')", "-p:PublishTrimmed=$($Flavor -ne 'Jit')",
    "-p:RestoreAdditionalProjectSources=$($package.DirectoryName)", "-p:RestorePackagesPath=$cache", '-o', $publish
)
& dotnet @arguments
if ($LASTEXITCODE) { throw "Publish failed for $Flavor." }
foreach ($name in $id, 'JPSoftworks.DesktopToolkit.Controls.Markdown', 'JPSoftworks.DesktopToolkit.Core') {
    $expected = Join-Path $package.DirectoryName "$name.$version.nupkg"
    $actual = Join-Path $cache "$name/$version/$name.$version.nupkg"
    if ((Get-FileHash -LiteralPath $expected).Hash -ne (Get-FileHash -LiteralPath $actual).Hash) {
        throw "Unexpected package content for $name. Run with -ColdRestore."
    }
}

$report = Join-Path $work 'verify.txt'
[IO.File]::WriteAllText($report, '')
$app = Start-Process -FilePath "$publish/$id.DevApp.exe" -ArgumentList '--verify', ('"' + $work + '"') -PassThru -WindowStyle Hidden
if (!$app.WaitForExit(60000)) {
    $app.Kill()
    throw 'The preview test did not finish in one minute.'
}
$result = @(Get-Content -LiteralPath $report)
$result | Write-Host
if ($app.ExitCode -ne 0 -or $result.Count -lt 2 -or $result[-1] -ne 'PASS' -or
    ($Flavor -eq 'Aot' -and $result[0] -ne 'Dynamic code supported = False')) {
    throw "Preview test failed for $Flavor with exit code $($app.ExitCode)."
}
