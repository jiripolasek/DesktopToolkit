#requires -Version 7.4

[CmdletBinding()]
param(
    [ValidateSet('x64', 'ARM64')][string[]]$Platform = @('x64', 'ARM64'),
    [string]$OutputDirectory = "$PSScriptRoot/../artifacts/gallery-store"
)

$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/GalleryNotices.ps1"
$root = Split-Path -Parent $PSScriptRoot
$name = 'JPSoftworks.DesktopToolkit.Gallery'
$project = Join-Path $root "gallery/app/$name.csproj"
$output = [IO.Directory]::CreateDirectory($ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputDirectory))
$version = ([xml](Get-Content -Raw -LiteralPath $project)).SelectSingleNode('/Project/PropertyGroup/Version').InnerText
& "$PSScriptRoot/Get-Components.ps1" -Tag "v$version" | Out-Null

# The SDK's Store symbol target selects a host tool even when packaging for ARM64.
$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio/Installer/vswhere.exe'
$vs = & $vswhere -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if (!$vs) { throw 'Install the Visual Studio C++ build tools.' }
$tools = (Get-Content -Raw -LiteralPath (Join-Path $vs 'VC/Auxiliary/Build/Microsoft.VCToolsVersion.default.txt')).Trim()
$pdbTool = Join-Path $vs "VC/Tools/MSVC/$tools/bin/Hostx64/x64/mspdbcmf.exe"
if (!(Test-Path -LiteralPath $pdbTool -PathType Leaf)) { throw "Missing Store symbol tool: $pdbTool" }

foreach ($arch in $Platform) {
    $rid = "win-$($arch.ToLowerInvariant())"
    $work = [IO.Directory]::CreateTempSubdirectory('dtgs-')
    try {
        $path = $work.FullName
        $notices = $work.CreateSubdirectory('notices').FullName
        $properties = @("-p:ArtifactsPath=$path", '-p:Configuration=Release', "-p:Platform=$arch")
        & dotnet restore $project @properties
        if ($LASTEXITCODE) { throw "Gallery restore failed for $rid." }
        Copy-GalleryNotices $root "$path/obj/$name/project.assets.json" $rid $notices

        $properties += @(
            '-p:GenerateAppxPackageOnBuild=true', '-p:UapAppxPackageBuildMode=StoreOnly',
            '-p:AppxBundle=Never', '-p:AppxPackageSigningEnabled=false', '-p:AppxSymbolPackageEnabled=true',
            "-p:PdbCmfx64ExeFullPath=$pdbTool", "-p:PdbCmfx86ExeFullPath=$pdbTool",
            "-p:GalleryStoreNotices=$notices", "-p:AppxPackageDir=$path\upload\"
        )
        & dotnet build $project --no-restore @properties
        if ($LASTEXITCODE) { throw "Gallery Store build failed for $rid." }

        $uploads = @(Get-ChildItem -LiteralPath "$path/upload" -File -Filter '*.msixupload')
        if ($uploads.Count -ne 1) { throw "Expected one Store upload for $rid, found $($uploads.Count)." }
        $upload = $uploads[0]
        & "$PSScriptRoot/Test-GalleryStoreUpload.ps1" -Path $upload.FullName -Platform $arch
        $destination = Join-Path $output.FullName $upload.Name
        [IO.File]::Move($upload.FullName, $destination, $true)
        Write-Host "Created $destination"
    } finally {
        if ($work.Parent.FullName -eq [IO.Path]::TrimEndingDirectorySeparator([IO.Path]::GetTempPath())) { $work.Delete($true) }
    }
}
