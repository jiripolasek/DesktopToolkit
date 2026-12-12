[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidateSet('x86', 'x64', 'arm64')][string]$Arch,
    [Parameter(Mandatory)][string]$OutputRoot
)

$ErrorActionPreference = 'Stop'
$OutputRoot = [IO.Path]::GetFullPath($OutputRoot)
$work = Join-Path $OutputRoot "win-$Arch"
$dll = Join-Path $work 'JPSoftworks.Markdown.Lexilla.dll'
[void][IO.Directory]::CreateDirectory($work)

function Expand-Source([string]$Name, [string]$Hash, [string]$Pattern) {
    $archive = Join-Path $OutputRoot "$Name.zip"
    if (!(Test-Path -LiteralPath $archive)) {
        $download = "$archive.download"
        foreach ($attempt in 1..3) {
            try {
                Invoke-WebRequest "https://www.scintilla.org/$Name.zip" -OutFile $download -TimeoutSec 30
                break
            } catch [System.Net.Http.HttpRequestException], [System.OperationCanceledException] {
                $status = [int]$_.Exception.Response.StatusCode
                if ($attempt -eq 3 -or ($status -and $status -lt 500 -and $status -notin 408, 429)) { throw }
                Write-Warning "Download of $Name.zip failed on attempt $attempt. Retrying. $($_.Exception.Message)"
                Start-Sleep -Seconds (2 * $attempt)
            }
        }
        if ((Get-FileHash -LiteralPath $download).Hash -ne $Hash) { throw "Invalid SHA-256 for $Name." }
        Move-Item -LiteralPath $download -Destination $archive
    }
    if ((Get-FileHash -LiteralPath $archive).Hash -ne $Hash) { throw "Invalid SHA-256 for $archive." }
    $zip = [IO.Compression.ZipFile]::OpenRead($archive)
    try {
        foreach ($entry in $zip.Entries) {
            if ($entry.FullName -cmatch $Pattern) {
                $path = Join-Path $work $entry.Name
                [IO.Compression.ZipFileExtensions]::ExtractToFile($entry, $path, $true)
                if ($entry.Name.EndsWith('.cxx')) { $path }
            }
        }
    } finally { $zip.Dispose() }
}

# Framework builds can request the same native binary concurrently.
$key = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData([Text.Encoding]::UTF8.GetBytes($OutputRoot.ToUpperInvariant())))
$mutex = [Threading.Mutex]::new($false, "Local\MarkdownLexilla-$key")
try {
    try { [void]$mutex.WaitOne() } catch [Threading.AbandonedMutexException] {}
    if (Test-Path -LiteralPath $dll) {
        $built = (Get-Item -LiteralPath $dll).LastWriteTimeUtc
        if (!(Get-ChildItem -File -LiteralPath $PSScriptRoot | Where-Object LastWriteTimeUtc -gt $built)) { return }
    }

    $vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio/Installer/vswhere.exe'
    $component = if ($Arch -eq 'arm64') { 'ARM64' } else { 'x86.x64' }
    $vs = & $vswhere -latest -products '*' -requires "Microsoft.VisualStudio.Component.VC.Tools.$component" -property installationPath
    if (!$vs) { throw "Install the Visual Studio C++ build tools for $Arch to build Markdown.Lexilla." }
    & "$vs/Common7/Tools/Launch-VsDevShell.ps1" -NoLogo -SkipAutomaticLocation -Arch $Arch -HostArch amd64 | Out-Null

    $sources = @(
        Expand-Source 'lexilla550' 'B165BEA71E80B43EFF3AE833CAD560CEB3C5F1DDF150A2A30C6313EEA7E1EFEE' '^lexilla/(lexlib/\w+\.(h|cxx)|include/SciLexer\.h|lexers/Lex(CPP|HTML|JSON|YAML)\.cxx)$'
        Expand-Source 'scintilla563' 'B2EDDD6771D7D989854D336673965BA8036D41BF7682D69806262C7ACDA6D1F4' '^scintilla/include/(ILexer|Scintilla|Sci_Position)\.h$'
    )
    Push-Location -LiteralPath $work
    try {
        & git apply --no-index --ignore-space-change "$PSScriptRoot/LexHTML.patch"
        if ($LASTEXITCODE -ne 0) { throw 'Failed to apply the markup lexer patch.' }
        & cl.exe /nologo /std:c++17 /EHsc /utf-8 /O2 /Gy /MT /DNDEBUG /D_CRT_SECURE_NO_DEPRECATE /guard:cf /MP4 /LD /I. `
            "$PSScriptRoot/Highlight.cpp" @sources /link /OPT:REF /OPT:ICF /INCREMENTAL:NO /GUARD:CF /OUT:Lexilla.build.dll
        if ($LASTEXITCODE -ne 0) { throw "Lexilla compilation failed for $Arch." }
        [IO.File]::Move((Join-Path $work 'Lexilla.build.dll'), $dll, $true)
    } finally { Pop-Location }
} finally {
    $mutex.ReleaseMutex()
    $mutex.Dispose()
}
