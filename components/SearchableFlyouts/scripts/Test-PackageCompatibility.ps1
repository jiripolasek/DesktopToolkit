[CmdletBinding(DefaultParameterSetName = 'Archive')]
param(
    [Parameter(ParameterSetName = 'Archive')][switch]$ArchiveOnly,
    [Parameter(Mandatory, ParameterSetName = 'Consumers')][string]$Net8SdkVersion,
    [Parameter(Mandatory, ParameterSetName = 'Consumers')][string]$Net10SdkVersion
)

$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../../..'
$component = & "$root/eng/Get-Components.ps1" | Where-Object slug -eq 'searchable-flyouts'
$package = Join-Path $root "artifacts/packages/$($component.packageId).$($component.version).nupkg"
$check = Join-Path $root $component.packageCheck

if ($PSCmdlet.ParameterSetName -eq 'Archive') {
    & $check -PackagePath $package -Flavor Archive
    return
}

foreach ($flavor in 'Trimmed', 'Aot') {
    & $check -PackagePath $package -ColdRestore -Flavor $flavor -DotNetSdkVersion $Net8SdkVersion -TargetFramework 'net8.0-windows10.0.19041'
}

$net10 = @{
    DotNetSdkVersion = $Net10SdkVersion
    TargetFramework = 'net10.0-windows10.0.26100.0'
    WindowsAppSdkVersion = '1.8.260317003'
    WindowsSdkPackageMinimumRevision = 87
}
& $check -PackagePath $package -ColdRestore -Flavor Trimmed @net10
