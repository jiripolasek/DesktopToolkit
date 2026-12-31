#requires -Version 7.4

[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Path,
    [Parameter(Mandatory)][ValidateSet('x64', 'ARM64')][string]$Platform
)

$ErrorActionPreference = 'Stop'
$manifest = Join-Path $PSScriptRoot '../gallery/app/Package.appxmanifest'
$expected = ([xml](Get-Content -Raw -LiteralPath $manifest)).Package.Identity
$name = 'JPSoftworks.DesktopToolkit.Gallery'
$base = [IO.Path]::GetFileNameWithoutExtension($Path)
if ((Split-Path -Leaf $Path) -ne "$($name)_$($expected.Version)_$Platform.msixupload") {
    throw "Unexpected Gallery upload filename: $Path."
}

$upload = [IO.Compression.ZipFile]::OpenRead($Path)
try {
    $package = $upload.GetEntry("$base.msix")
    $symbols = $upload.GetEntry("$base.appxsym")
    if ($upload.Entries.Count -ne 2 -or !$package -or !$symbols) {
        throw "Expected one standalone MSIX and matching symbols in $Path."
    }
    $msix = [IO.Compression.ZipArchive]::new($package.Open())
    try {
        $files = @($msix.Entries | Where-Object Length -gt 0 | Select-Object -ExpandProperty FullName)
        if ($files -contains 'AppxSignature.p7x') { throw 'Expected an unsigned Store package.' }
        $reader = [IO.StreamReader]::new($msix.GetEntry('AppxManifest.xml').Open())
        try { $identity = ([xml]$reader.ReadToEnd()).Package.Identity } finally { $reader.Dispose() }
        if ($identity.Name -cne $expected.Name -or $identity.Publisher -cne $expected.Publisher -or
            $identity.Version -ne $expected.Version -or $identity.ProcessorArchitecture -ne $Platform) {
            throw "Unexpected Store identity or architecture in $Path."
        }
        foreach ($file in "$name.exe", 'resources.pri', 'Microsoft.UI.Xaml.dll', 'Microsoft.Graphics.Canvas.dll',
                 'WinUIEditor.dll', 'JPSoftworks.Markdown.Lexilla.dll', 'Assets/HomeHero.jpg', 'LICENSE', 'NOTICE.md') {
            if ($files -notcontains $file) { throw "Missing Gallery payload: $file." }
        }
        $machine = if ($Platform -eq 'x64') { 'Amd64' } else { 'Arm64' }
        $exe = $msix.GetEntry("$name.exe").Open()
        $image = [IO.MemoryStream]::new()
        try {
            $exe.CopyTo($image)
            $image.Position = 0
            $pe = [Reflection.PortableExecutable.PEReader]::new($image)
            try {
                if ($pe.PEHeaders.CoffHeader.Machine.ToString() -ne $machine) { throw "Gallery executable must target $Platform." }
                if ($pe.HasMetadata -or $files -contains "$name.dll") { throw 'Expected a Native AOT Gallery executable.' }
            } finally { $pe.Dispose() }
        } finally { $exe.Dispose(); $image.Dispose() }
    } finally { $msix.Dispose() }

    $archive = [IO.Compression.ZipArchive]::new($symbols.Open())
    try {
        if (!$archive.GetEntry("$name.pdb").Length) { throw 'Missing Gallery symbols.' }
    } finally { $archive.Dispose() }
} finally { $upload.Dispose() }
