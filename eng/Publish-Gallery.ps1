#requires -Version 7.4

[CmdletBinding()]
param(
    [ValidateSet('x64', 'ARM64')][string[]]$Platform = @('x64', 'ARM64'),
    [string]$OutputDirectory = "$PSScriptRoot/../artifacts/gallery",
    [switch]$SingleFile
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$name = 'JPSoftworks.DesktopToolkit.Gallery'
$project = Join-Path $root "gallery/app/$name.csproj"
$output = [IO.Directory]::CreateDirectory($ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputDirectory))
$version = ([xml](Get-Content -Raw -LiteralPath $project)).SelectSingleNode('/Project/PropertyGroup/Version').InnerText
& "$PSScriptRoot/Get-Components.ps1" -Tag "v$version" | Out-Null

. "$PSScriptRoot/GalleryNotices.ps1"

# MakePRI needs short intermediate paths when embedding compiled XAML.
$work = [IO.Directory]::CreateTempSubdirectory('dtg-')
try {
    foreach ($arch in $Platform) {
        $rid = "win-$($arch.ToLowerInvariant())"
        $layout = Join-Path $work.FullName $rid
        & dotnet publish $project -c Release -r $rid "-p:Platform=$arch" -p:PublishPortableGallery=true "-p:PublishSingleFileGallery=$($SingleFile.IsPresent)" --artifacts-path $work.FullName -o $layout
        if ($LASTEXITCODE -ne 0) { throw "Gallery publish failed for $rid." }

        Get-ChildItem -LiteralPath $layout -File -Recurse -Filter '*.pdb' | Remove-Item
        $required = @("$name.exe")
        if ($SingleFile) {
            $sidecars = @(Get-ChildItem -LiteralPath $layout -File -Force -Recurse -Name |
                Where-Object { $_ -ne "$name.exe" })
            if ($sidecars.Count) { throw "Unexpected publish files in the $rid single-file layout: $($sidecars -join ', ')" }
        } else {
            $required += 'resources.pri', 'Microsoft.UI.Xaml.dll', 'Microsoft.Graphics.Canvas.dll', 'WinUIEditor.dll',
                'JPSoftworks.Markdown.Lexilla.dll', 'Assets/HomeHero.jpg'
        }
        foreach ($file in $required) {
            if (!(Test-Path -LiteralPath (Join-Path $layout $file) -PathType Leaf)) { throw "Missing $rid gallery file: $file" }
        }
        $stream = [IO.File]::OpenRead((Join-Path $layout "$name.exe"))
        try {
            $reader = [System.Reflection.PortableExecutable.PEReader]::new($stream)
            try { $machine = $reader.PEHeaders.CoffHeader.Machine } finally { $reader.Dispose() }
        } finally { $stream.Dispose() }
        $expectedMachine = if ($arch -eq 'x64') { 'Amd64' } else { 'Arm64' }
        if ($machine.ToString() -ne $expectedMachine) { throw "Expected a $rid gallery executable, found $machine." }

        $assetsPath = Join-Path $work.FullName "obj/$name/project.assets.json"
        Copy-GalleryNotices $root $assetsPath $rid $layout -IncludeDotNetRuntime:$SingleFile
        $suffix = if ($SingleFile) { '-single-file' } else { '' }
        $asset = Join-Path $output.FullName "$name-$version-$rid$suffix.zip"
        $partial = "$asset.$([guid]::NewGuid().ToString('N')).tmp"
        try {
            [IO.Compression.ZipFile]::CreateFromDirectory($layout, $partial)
            [IO.File]::Move($partial, $asset, $true)
        } finally {
            [IO.File]::Delete($partial)
        }
        Write-Host "Created $asset"
    }
} finally {
    if ($work.Parent.FullName -eq [IO.Path]::TrimEndingDirectorySeparator([IO.Path]::GetTempPath())) { $work.Delete($true) }
}
