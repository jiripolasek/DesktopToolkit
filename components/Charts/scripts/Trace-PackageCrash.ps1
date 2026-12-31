[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
if ($env:CHARTS_RUNNER -ne 'github-hosted') { throw 'Use an ephemeral hosted runner.' }
$hostName = 'JPSoftworks.DesktopToolkit.Controls.Charts.DevApp.exe'
$dumpDir = [IO.Directory]::CreateTempSubdirectory('charts-dumps-').FullName
$key = "HKLM:\SOFTWARE\Microsoft\Windows\Windows Error Reporting\LocalDumps\$hostName"

function Get-Debugger {
    $kits = (Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows Kits\Installed Roots').KitsRoot10
    $cdb = Join-Path $kits 'Debuggers\x64\cdb.exe'
    if (!(Test-Path -LiteralPath $cdb)) {
        $setup = Join-Path $env:RUNNER_TEMP 'winsdksetup-19041.exe'
        if (!(Test-Path -LiteralPath $setup)) {
            Invoke-WebRequest 'https://go.microsoft.com/fwlink/?linkid=2120843' -OutFile $setup
        }
        $signature = Get-AuthenticodeSignature $setup
        if ($signature.Status -ne 'Valid' -or $signature.SignerCertificate.Subject -notlike '*O=Microsoft Corporation,*') {
            throw 'Unexpected Windows SDK installer signature.'
        }
        $process = Start-Process $setup -ArgumentList '/features OptionId.WindowsDesktopDebuggers /quiet /norestart' -WindowStyle Hidden -PassThru -Wait
        Write-Host "Debugger setup exit $($process.ExitCode)"
    }
    (Get-Item -LiteralPath $cdb).FullName
}

function Show-Crash {
    $dump = Get-ChildItem -LiteralPath $dumpDir -Filter '*.dmp' | Select-Object -First 1
    $cdb = Get-Debugger
    $pdb = Get-ChildItem -Path (Join-Path ([IO.Path]::GetTempPath()) 'charts-*/n/winuiedit/*/runtimes/win-x64/native/WinUIEditor.pdb') |
        Select-Object -First 1
    $symbols = "$($pdb.DirectoryName);srv*$dumpDir\symbols*https://msdl.microsoft.com/download/symbols"
    $commands = '.exr -1; .ecxr; kn 60; .frame /r b; .if (@ebx == 0x8001010e) { .echo Confirmed RPC_E_WRONG_THREAD }; ~* kn 40; q'
    $log = Join-Path $dumpDir 'debugger.txt'
    if ($dump) {
        Write-Host "Analyzing private runner dump ($($dump.Length) bytes)"
        & $cdb -y $symbols -z $dump.FullName -c $commands *> $log
    } else {
        Write-Host 'No local dump. Repeating the same smoke test under CDB.'
        $exe = Get-ChildItem -LiteralPath ([IO.Path]::GetTempPath()) -Directory -Filter 'charts-*' |
            Get-ChildItem -Filter $hostName -Recurse -File | Select-Object -First 1
        if (!$exe) { throw 'No Charts smoke host found.' }
        $env:TOOLKIT_TEST_TRACE_FILE = Join-Path $dumpDir 'repeat.log'
        Push-Location $exe.DirectoryName
        try {
            & $cdb -y $symbols -G -c "g; $commands" $exe.FullName --smoke-test "$dumpDir\repeat.json" *> $log
        } finally {
            Pop-Location
        }
        Get-Content $env:TOOLKIT_TEST_TRACE_FILE -ErrorAction SilentlyContinue
    }

    # Publish only exception details and stack frames. Keep process memory private.
    Get-Content $log | Where-Object {
        $_ -match '^\s*(Exception(Address|Code|Flags)|NumberParameters|Parameter\[|Subcode:|FailFast|[0-9a-f]{2,3}\s+([0-9a-f]{8}.[0-9a-f]{8}|\(Inline Function\))|[.# ]*\d+\s+Id:|[0-9a-f]+\.[0-9a-f]+:)'
    } | ForEach-Object { Write-Host $_ }
    Select-String -Path $log -Pattern '^Confirmed RPC_E_WRONG_THREAD' | ForEach-Object { Write-Host $_.Line }
}

$selected = ./eng/Get-PackageConsumers.ps1 -Slugs charts
if (Test-Path -LiteralPath $key) { throw 'Unexpected existing Charts dump settings.' }
$null = New-Item -Path $key -Force
try {
    $null = New-ItemProperty -LiteralPath $key -Name DumpFolder -PropertyType ExpandString -Value $dumpDir
    $null = New-ItemProperty -LiteralPath $key -Name DumpType -PropertyType DWord -Value 2
    ./eng/Invoke-ComponentCheck.ps1 Package -Components $selected -Parameters @{ Architecture = 'x64' }
} catch {
    Get-ChildItem ./artifacts/control-test-failures -Filter trace.log -Recurse -ErrorAction SilentlyContinue |
        ForEach-Object { Get-Content $_.FullName }
    try { Show-Crash } catch { Write-Warning "Stack inspection failed: $_" }
    throw
} finally {
    Remove-Item -LiteralPath $key -ErrorAction SilentlyContinue
}
