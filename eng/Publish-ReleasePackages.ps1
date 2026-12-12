#requires -Version 7.4

[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidatePattern('^v[0-9]')][string]$Tag,
    [Parameter(Mandatory)][string]$PackageDirectory
)

$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/NuGetFeed.ps1"
if (!$env:NUGET_API_KEY) { throw 'NuGet login must supply the publishing credential.' }
$source = 'https://api.nuget.org/v3/index.json'
$components = & "$PSScriptRoot/Get-Components.ps1" -Tag $Tag

function Get-ReadyPackages($Pending, $Indexed) {
    foreach ($item in $Pending) {
        if (!($item.Dependencies | Where-Object { !$Indexed.ContainsKey($_) })) { $item }
    }
}

# Check the entire release for missing files and version conflicts before the first upload.
$plan = foreach ($component in $components | Sort-Object -Stable { $_.slug -ne 'core' }) {
    $name = "$($component.packageId).$($component.version)"
    $package = Join-Path $PackageDirectory "$name.nupkg"
    $symbols = if ($component.hasSymbols) { Join-Path $PackageDirectory "$name.snupkg" }
    if (!(Test-Path -LiteralPath $package -PathType Leaf) -or ($symbols -and !(Test-Path -LiteralPath $symbols -PathType Leaf))) {
        throw "Missing release files for $name."
    }
    $metadata = $null
    $published = & "$PSScriptRoot/Test-PackagePublication.ps1" -PackagePath $package -PackageMetadata ([ref]$metadata)
    if ($metadata.id -cne $component.packageId -or $metadata.version -cne $component.version) {
        throw "Unexpected package identity in $name."
    }
    $dependencies = foreach ($dependency in $metadata.SelectNodes(".//*[local-name()='dependency']")) {
        $id = [string]$dependency.id
        if ($id -in $components.packageId) {
            if ($dependency.version -cne $component.version) { throw "Unexpected version of $id in $name." }
            $id
        } elseif ($id -like 'JPSoftworks.DesktopToolkit.*' -or $component.slug -eq 'controls') {
            throw "Unknown release dependency $id in $name."
        }
    }
    if ($component.slug -eq 'controls' -and !$dependencies) { throw 'The Controls bundle contains no dependencies.' }
    [pscustomobject]@{
        Id = $component.packageId
        Package = $package
        Symbols = $symbols
        Dependencies = @($dependencies | Sort-Object -Unique)
        Published = $published
    }
}

# Prove the graph can finish before making any changes to the feed.
$pending = $plan
$resolved = @{}
while ($pending.Count) {
    $ready = @(Get-ReadyPackages $pending $resolved)
    if (!$ready.Count) { throw "Circular release dependencies among $($pending.Id -join ', ')." }
    foreach ($item in $ready) { $resolved[$item.Id] = $true }
    $pending = @($pending | Where-Object { !$resolved.ContainsKey($_.Id) })
}

$available = @{}
$deadlines = @{}
$required = @($plan.Dependencies | Sort-Object -Unique)
foreach ($item in $plan) {
    if ($item.Published) { $available[$item.Id] = $true }
}
$pending = $plan
while ($pending.Count) {
    $ready = @(Get-ReadyPackages $pending $available)
    if (!$ready.Count) {
        # Poll only uploaded dependencies that still block a pending package.
        $waiting = @($pending.Dependencies | Sort-Object -Unique | Where-Object { $deadlines.ContainsKey($_) })
        if (!$waiting.Count) { throw 'No published dependency can unblock the remaining packages.' }
        foreach ($id in $waiting) {
            if (Test-PackageIndexed $id $Tag.Substring(1) $deadlines[$id]) {
                $available[$id] = $true
                $deadlines.Remove($id)
            }
        }
        if (!(Get-ReadyPackages $pending $available)) {
            Write-Host "Waiting for NuGet.org to index $($deadlines.Keys -join ', ')."
            Start-Sleep -Seconds 15
        }
        continue
    }
    foreach ($item in $ready | Where-Object { !$_.Published }) {
        & dotnet nuget push $item.Package --source $source --api-key $env:NUGET_API_KEY --no-symbols
        if ($LASTEXITCODE -ne 0) { throw "NuGet package push failed for $($item.Package)." }
        if ($item.Id -in $required) { $deadlines[$item.Id] = [DateTime]::UtcNow.AddMinutes(20) }
    }
    foreach ($item in $ready | Where-Object Symbols) {
        & dotnet nuget push $item.Symbols --source $source --api-key $env:NUGET_API_KEY --skip-duplicate
        if ($LASTEXITCODE -ne 0) { throw "NuGet symbol push failed for $($item.Symbols)." }
    }
    $pending = @($pending | Where-Object { $_ -notin $ready })
}
