[CmdletBinding()]
param([string]$WindowsAppSdkVersion)

$ErrorActionPreference = 'Stop'
$project = Join-Path $PSScriptRoot '../dev/JPSoftworks.DesktopToolkit.Controls.HexEditor.DevApp.csproj'
$report = Join-Path ([IO.Path]::GetTempPath()) ("hex-editor-test-{0}.txt" -f [Guid]::NewGuid().ToString('N'))
$settings = @('-f', 'net11.0-windows10.0.19041', '-c', 'Release', '-p:Platform=x64')
if ($WindowsAppSdkVersion) {
    $settings += "-p:HexEditorTestWindowsAppSdkVersion=$WindowsAppSdkVersion"
}

try {
    & dotnet run --project $project @settings -- --self-test $report
    $exitCode = $LASTEXITCODE
    if (!(Test-Path -LiteralPath $report)) {
        throw "The Hex Editor self-test exited with code $exitCode without a report."
    }

    $result = Get-Content -Raw -LiteralPath $report
    if ($exitCode -ne 0 -or !$result.StartsWith('PASS.', [StringComparison]::Ordinal)) {
        throw "The Hex Editor self-test failed with exit code $exitCode. $result"
    }

    Write-Output $result.TrimEnd()
} finally {
    if (Test-Path -LiteralPath $report) { Remove-Item -LiteralPath $report }
}
