#requires -Version 7.4

$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/../PackageConsumer.ps1"

function New-TestPackage([string]$Id, [hashtable]$Files, [string]$Directory = $feed) {
    $file = "$Directory/$Id.1.0.0.nupkg"
    $archive = [IO.Compression.ZipFile]::Open($file, 'Create')
    try {
        foreach ($entry in $Files.GetEnumerator()) {
            $stream = $archive.CreateEntry($entry.Key).Open()
            try { $stream.Write([Text.Encoding]::UTF8.GetBytes($entry.Value)) }
            finally { $stream.Dispose() }
        }
    } finally { $archive.Dispose() }
    $hash = (Get-FileHash -LiteralPath $file -Algorithm SHA512).Hash
    @{ path = "$Id/1.0.0"; sha512 = [Convert]::ToBase64String([Convert]::FromHexString($hash)) }
}

function Assert-Rejected([string]$Reason, [scriptblock]$Check) {
    try { & $Check }
    catch {
        if (!$_.Exception.Message.Contains($Reason)) { throw }
        return
    }
    throw "Consumer verification should have failed with '$Reason'."
}

$work = [IO.Directory]::CreateTempSubdirectory('toolkit-consumer-')
try {
    $feed = $work.CreateSubdirectory('packages & symbols').FullName
    $obj = $work.CreateSubdirectory('obj').FullName
    $output = $work.CreateSubdirectory('publish').FullName
    $restore = New-ConsumerRestoreArguments $work.FullName $feed -ColdRestore
    $config = [xml](Get-Content -LiteralPath "$work/NuGet.Config" -Raw)
    if (!$config.SelectSingleNode('/configuration/fallbackPackageFolders/clear') -or
        !$config.SelectSingleNode('/configuration/packageSourceMapping/clear') -or
        $config.configuration.packageSources.add[0].value -ne $feed -or
        $config.configuration.packageSourceMapping.packageSource[0].package.pattern -ne 'JPSoftworks.DesktopToolkit.*' -or
        "-p:RestorePackagesPath=$work/n" -notin $restore) {
        throw 'Expected an isolated restore with Toolkit packages mapped to the local feed.'
    }

    $id = 'JPSoftworks.DesktopToolkit.Controls.Dialogs'
    $core = 'JPSoftworks.DesktopToolkit.Core'
    $tfm = 'net8.0-windows10.0.19041'
    $dll = "lib/$tfm/$id.dll"
    $pri = "lib/$tfm/$id.pri"
    $coreDll = "lib/net8.0/$core.dll"
    $libraries = @{
        "$id/1.0.0" = New-TestPackage $id @{
            $dll = 'dialogs'
            $pri = 'index'
            "buildTransitive/$tfm/Themes/Generic.xbf" = 'template'
        }
        "$core/1.0.0" = New-TestPackage $core @{ $coreDll = 'core' }
    }
    $graph = @{
        "$id/1.0.0" = @{ type = 'package'; runtime = @{ $dll = @{} }; dependencies = @{ $core = '1.0.0' } }
        "$core/1.0.0" = @{ type = 'package'; runtime = @{ $coreDll = @{} } }
    }
    $assets = @{
        project = @{ restore = @{ packagesPath = $work.FullName; outputPath = $obj } }
        targets = @{ "$tfm/win-x64" = $graph; "$tfm/win-arm64" = @{ "$core/2.0.0" = @{ type = 'package' } } }
        libraries = $libraries
    }
    $parameters = @{
        Assets = $assets
        PackageDirectory = $feed
        Required = "$id/1.0.0"
        Runtime = 'win-x64'
        OutputDirectory = $output
        Resources = @('App.xbf', 'Consumer.pri')
    }
    $restored = $work.CreateSubdirectory("$id/1.0.0").FullName
    [IO.Compression.ZipFile]::ExtractToDirectory("$feed/$id.1.0.0.nupkg", $restored)
    [void][IO.Directory]::CreateDirectory("$output/$id/Themes")
    [IO.File]::WriteAllText("$output/$id/Themes/Generic.xbf", 'template')
    [IO.File]::WriteAllText("$output/$core.dll", 'core')
    [IO.File]::WriteAllText("$output/$id.dll", 'dialogs')
    [IO.File]::WriteAllText("$output/App.xbf", 'app')
    Assert-Rejected 'Missing or empty resource' { Assert-ConsumerPackages @parameters -Flavor Jit }
    [IO.File]::WriteAllText("$output/Consumer.pri", 'app index')
    Assert-ConsumerPackages @parameters -Flavor Jit

    # The direct package is correct but NuGet picked another Core with the same version.
    $otherFeed = $work.CreateSubdirectory('other').FullName
    $original = $libraries["$core/1.0.0"]
    $libraries["$core/1.0.0"] = New-TestPackage $core @{ $coreDll = 'other' } $otherFeed
    Assert-Rejected "Restored $core/1.0.0 differs" { Assert-ConsumerPackages @parameters -Flavor Jit }
    $libraries["$core/1.0.0"] = $original

    # Correct package hashes do not guarantee that the deployed JIT assembly was refreshed.
    [IO.File]::WriteAllText("$output/$id.dll", 'stale')
    Assert-Rejected "$id.dll differs" { Assert-ConsumerPackages @parameters -Flavor Jit }
    foreach ($mode in 'Trimmed', 'Aot') {
        $inputs = "$obj/Toolkit.$mode.inputs"
        Set-Content -LiteralPath $inputs -Value "$restored/$dll", "$output/$core.dll"
        Assert-ConsumerPackages @parameters -Flavor $mode
        Set-Content -LiteralPath $inputs -Value "$output/$id.dll", "$output/$core.dll"
        Assert-Rejected "$id.dll differs" { Assert-ConsumerPackages @parameters -Flavor $mode }
        Set-Content -LiteralPath $inputs -Value "$restored/$dll"
        Assert-Rejected "Expected one $mode input for $core.dll" { Assert-ConsumerPackages @parameters -Flavor $mode }
    }
    [IO.File]::WriteAllText("$output/$id.dll", 'dialogs')
    [IO.File]::WriteAllText("$output/$id/Themes/Generic.xbf", 'stale')
    Assert-Rejected 'Generic.xbf differs' { Assert-ConsumerPackages @parameters -Flavor Jit }
    [IO.File]::WriteAllText("$restored/$pri", 'stale')
    Assert-Rejected "$id.pri differs" { Assert-ConsumerPackages @parameters -Flavor Jit }
    Write-Host 'PASS Isolated package restore, JIT output, linker inputs and WinUI resources.'
} finally {
    $work.Delete($true)
}
