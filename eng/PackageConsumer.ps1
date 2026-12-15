function New-ConsumerRestoreArguments {
    param(
        [Parameter(Mandatory)][string]$WorkDirectory,
        [Parameter(Mandatory)][string]$PackageDirectory,
        [switch]$ColdRestore,
        [string]$CachePath = "$WorkDirectory/n",
        [string]$LocalPattern = 'JPSoftworks.DesktopToolkit.*',
        [switch]$UseCachedSource,
        [switch]$Offline
    )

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

    Add-PackageSource 'packed' $PackageDirectory $LocalPattern
    if ($UseCachedSource -or $Offline) {
        $cache = if ($env:NUGET_PACKAGES) { $env:NUGET_PACKAGES } else { Join-Path $env:USERPROFILE '.nuget/packages' }
        if (Test-Path -LiteralPath $cache -PathType Container) {
            Add-PackageSource 'cached' (Resolve-Path -LiteralPath $cache).ProviderPath '*'
        }
    }
    if (!$Offline) { Add-PackageSource 'nuget.org' 'https://api.nuget.org/v3/index.json' '*' }
    $configPath = Join-Path $WorkDirectory 'NuGet.Config'
    $config.Save($configPath)

    "-p:RestoreConfigFile=$configPath"
    "-p:CustomAfterMicrosoftCommonTargets=$PSScriptRoot/PackageConsumer.targets"
    if ($ColdRestore -or $Offline) { "-p:RestorePackagesPath=$CachePath" }
    if ($Offline) { '-p:NuGetAudit=false' }
}

function Assert-ConsumerFile([IO.Compression.ZipArchive]$Archive, [string]$Entry, [string]$Path) {
    $asset = $Archive.GetEntry($Entry)
    if (!$asset.Length) { throw "Missing or empty package asset $Entry." }
    if (!(Test-Path -LiteralPath $Path -PathType Leaf)) { throw "Missing consumer file $Path." }
    $stream = $asset.Open()
    try { $expected = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($stream)) }
    finally { $stream.Dispose() }
    if ((Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash -cne $expected) {
        throw "$Path differs from the selected package asset $Entry."
    }
}

function Assert-ConsumerAssets {
    param($Archive, $Id, $Selected, $Restored, $OutputDirectory, $Flavor, $Inputs)

    $assemblies = @($Selected.runtime.Keys) -like '*.dll'
    if (!$assemblies -and @($Archive.Entries.FullName) -like 'lib/*/*.dll') {
        throw "No runtime assembly selected for $Id."
    }
    foreach ($entry in $assemblies) {
        $name = [IO.Path]::GetFileName($entry)
        $path = Join-Path $OutputDirectory $name
        if ($Flavor -ne 'Jit') {
            if ($Inputs[$name].Count -ne 1) { throw "Expected one $Flavor input for $name." }
            $path = $Inputs[$name][0]
        }
        Assert-ConsumerFile $Archive $entry $path

        # WinUI merges library resource indexes into the app's PRI.
        $framework = $entry.Split('/')[1]
        if ($framework -like '*-windows*') {
            $pri = [IO.Path]::ChangeExtension($entry, 'pri')
            Assert-ConsumerFile $Archive $pri (Join-Path $Restored $pri)
        }
        $prefix = "buildTransitive/$framework/"
        foreach ($xbf in (@($Archive.Entries.FullName) -like "$prefix*.xbf")) {
            $relative = $xbf.Substring($prefix.Length)
            Assert-ConsumerFile $Archive $xbf (Join-Path $OutputDirectory "$Id/$relative")
        }
    }
}

function Assert-ConsumerPackages {
    param(
        [Parameter(Mandatory)][System.Collections.IDictionary]$Assets,
        [Parameter(Mandatory)][string]$PackageDirectory,
        [Parameter(Mandatory)][string[]]$Required,
        [Parameter(Mandatory)][ValidateSet('Jit', 'Trimmed', 'Aot', 'Restore')][string]$Flavor,
        [string]$Runtime,
        [string]$OutputDirectory,
        [string[]]$Resources,
        [switch]$UsePublishedCore
    )

    $inputs = @{}
    $targets = @($Assets.targets.Keys -notlike '*/*')
    if ($Flavor -ne 'Restore') {
        if (!$Runtime -or !$OutputDirectory) { throw "Missing runtime or output directory for $Flavor." }
        $targets = @($Assets.targets.Keys -like "*/$Runtime")
        if ($targets.Count -ne 1) { throw "Expected one restored target for $Runtime." }
        foreach ($resource in $Resources) {
            $path = Join-Path $OutputDirectory $resource
            if (!(Get-Item -LiteralPath $path -ErrorAction SilentlyContinue).Length) { throw "Missing or empty resource $path." }
        }
        if ($Flavor -ne 'Jit') {
            $inputFile = Join-Path $Assets.project.restore.outputPath "Toolkit.$Flavor.inputs"
            $inputs = Get-Content -LiteralPath $inputFile -ErrorAction Stop |
                Group-Object -Property { [IO.Path]::GetFileName($_) } -AsHashTable -AsString
            if (!$inputs) { throw "No $Flavor inputs recorded in $inputFile." }
        }
    }
    if (!$targets.Count) { throw 'No restored consumer targets.' }

    foreach ($target in $targets) {
        $graph = $Assets.targets[$target]
        $identities = @($graph.Keys | Where-Object { $_ -like 'JPSoftworks.DesktopToolkit.*' -and $graph[$_].type -eq 'package' })
        foreach ($identity in $Required) {
            if ($identity -notin $identities) { throw "Missing package $identity for $target." }
        }

        foreach ($identity in $identities) {
            $id, $version = $identity.Split('/')
            $library = $Assets.libraries[$identity]
            $restored = Join-Path $Assets.project.restore.packagesPath $library.path
            $file = Join-Path $PackageDirectory "$id.$version.nupkg"
            if ($UsePublishedCore -and $id -eq 'JPSoftworks.DesktopToolkit.Core') {
                $file = Join-Path $restored "$id.$version.nupkg"
            }
            $hash = (Get-FileHash -LiteralPath $file -Algorithm SHA512 -ErrorAction Stop).Hash
            if ($library.sha512 -cne [Convert]::ToBase64String([Convert]::FromHexString($hash))) {
                throw "Restored $identity differs from $file. Use -ColdRestore."
            }
            if ($Flavor -eq 'Restore') { continue }

            $archive = [IO.Compression.ZipFile]::OpenRead($file)
            try {
                Assert-ConsumerAssets $archive $id $graph[$identity] $restored $OutputDirectory $Flavor $inputs
            } finally { $archive.Dispose() }
        }
    }
}
