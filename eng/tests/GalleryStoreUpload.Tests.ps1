#requires -Version 7.4

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$identity = ([xml](Get-Content -Raw -LiteralPath "$root/gallery/app/Package.appxmanifest")).Package.Identity
$work = [IO.Directory]::CreateTempSubdirectory('gallery-upload-')
$name = 'JPSoftworks.DesktopToolkit.Gallery'

function Add-Entry($Zip, $File, $Text = 'sample') {
    $writer = [IO.StreamWriter]::new($Zip.CreateEntry($File).Open())
    try { $writer.Write($Text) } finally { $writer.Dispose() }
}

function Add-Executable($Zip, [Reflection.PortableExecutable.Machine]$Machine) {
    # Minimal PE32+ header for the architecture check.
    $writer = [IO.BinaryWriter]::new($Zip.CreateEntry("$name.exe").Open())
    try {
        $writer.Write([uint16]0x5a4d)
        $writer.Write([byte[]]::new(58))
        $writer.Write(64)
        $writer.Write(0x4550)
        $writer.Write([uint16]$Machine)
        $writer.Write([byte[]]::new(14))
        $writer.Write([uint16]240)
        $writer.Write([uint16]0)
        $writer.Write([uint16]0x20b)
        $writer.Write([byte[]]::new(238))
    } finally { $writer.Dispose() }
}

function Test-Upload([string]$Platform, [string]$Fault = '', [string]$ExpectedError = '') {
    $base = "$($name)_$($identity.Version)_$Platform"
    $path = Join-Path $work.CreateSubdirectory([guid]::NewGuid().ToString('N')).FullName "$base.msixupload"
    $upload = [IO.Compression.ZipFile]::Open($path, 'Create')
    try {
        $extension = if ($Fault -eq 'bundle') { 'msixbundle' } else { 'msix' }
        $app = [IO.Compression.ZipArchive]::new($upload.CreateEntry("$base.$extension").Open(), 'Create')
        try {
            $arch = if ($Fault -eq 'architecture') { 'x86' } else { $Platform.ToLowerInvariant() }
            $manifest = "<Package><Identity Name='$($identity.Name)' Publisher='$($identity.Publisher)' Version='$($identity.Version)' ProcessorArchitecture='$arch'/></Package>"
            Add-Entry $app 'AppxManifest.xml' $manifest
            $machine = if ($Platform -eq 'x64' -or $Fault -eq 'machine') { 'Amd64' } else { 'Arm64' }
            Add-Executable $app $machine
            foreach ($file in 'resources.pri', 'Microsoft.ui.xaml.dll', 'Microsoft.Graphics.Canvas.dll',
                     'WinUIEditor.dll', 'JPSoftworks.Markdown.Lexilla.dll', 'Assets/HomeHero.jpg', 'LICENSE', 'NOTICE.md') {
                if ($file -ne $Fault) { Add-Entry $app $file }
            }
            if ($Fault -eq 'signed') { Add-Entry $app 'AppxSignature.p7x' }
        } finally { $app.Dispose() }
        $symbols = [IO.Compression.ZipArchive]::new($upload.CreateEntry("$base.appxsym").Open(), 'Create')
        try {
            if ($Fault -ne 'symbols') { Add-Entry $symbols "$name.pdb" }
        } finally { $symbols.Dispose() }
    } finally { $upload.Dispose() }

    try { & "$root/eng/Test-GalleryStoreUpload.ps1" -Path $path -Platform $Platform }
    catch {
        if ($ExpectedError -and $_.Exception.Message -like $ExpectedError) { return }
        throw
    }
    if ($ExpectedError) { throw "Accepted an upload with fault $Fault." }
}

try {
    Test-Upload x64
    Test-Upload ARM64
    Test-Upload x64 bundle 'Expected one standalone MSIX*'
    Test-Upload ARM64 architecture 'Unexpected Store identity or architecture*'
    Test-Upload ARM64 machine 'Gallery executable must target ARM64*'
    Test-Upload x64 signed 'Expected an unsigned Store package*'
    Test-Upload x64 'resources.pri' 'Missing Gallery payload*'
    Test-Upload ARM64 symbols 'Missing Gallery symbols*'
    Write-Host 'Gallery Store upload tests passed.'
} finally {
    if ($work.Parent.FullName -eq [IO.Path]::TrimEndingDirectorySeparator([IO.Path]::GetTempPath())) { $work.Delete($true) }
}
