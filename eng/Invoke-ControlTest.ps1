#requires -Version 7.4

[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Slug,
    [Parameter(Mandatory)][string]$Framework,
    [Parameter(Mandatory)][string]$Architecture,
    [Parameter(Mandatory)][string]$AssetsPath,
    [Parameter(Mandatory)][scriptblock]$Run,
    [string]$OutputLog,
    [string]$ErrorLog,
    [string]$FailureDirectory = "$PSScriptRoot/../artifacts/control-test-failures"
)

$ErrorActionPreference = 'Stop'
$folder = [IO.Directory]::CreateTempSubdirectory('control-check-')
$previous = $env:TOOLKIT_TEST_TRACE_FILE
$trace = Join-Path $folder.FullName 'trace.log'
if (!$OutputLog) { $OutputLog = Join-Path $folder.FullName 'stdout.log' }
if (!$ErrorLog) { $ErrorLog = Join-Path $folder.FullName 'stderr.log' }
try {
    $env:TOOLKIT_TEST_TRACE_FILE = $trace
    & $Run $OutputLog $ErrorLog
} catch {
    # Never replace the test failure with an error collecting diagnostics.
    try {
        $destination = Join-Path $FailureDirectory "$Slug-$Framework-$Architecture-$($folder.Name)"
        $null = New-Item -ItemType Directory -Path $destination
        foreach ($log in @{ 'stdout.log' = $OutputLog; 'stderr.log' = $ErrorLog; 'trace.log' = $trace }.GetEnumerator()) {
            if (Test-Path -LiteralPath $log.Value -PathType Leaf) {
                Copy-Item -LiteralPath $log.Value -Destination (Join-Path $destination $log.Key)
            }
        }

        $report = Join-Path $destination 'trace.log'
        Add-Content -LiteralPath $report -Value "Component=$Slug TargetFramework=$Framework Architecture=$Architecture Attempt=$env:GITHUB_RUN_ATTEMPT"
        $assets = Get-Content -Raw -LiteralPath $AssetsPath | ConvertFrom-Json -AsHashtable
        $sdk = $assets.libraries.Keys -match '^Microsoft\.WindowsAppSDK(\.WinUI)?/'
        Add-Content -LiteralPath $report -Value "WindowsAppSDK=$($sdk -join ', ')"
        Write-Host "Control test evidence: $destination"
    } catch {
        Write-Warning "Could not collect all test diagnostics. $_"
    }

    throw
} finally {
    $env:TOOLKIT_TEST_TRACE_FILE = $previous
    if ($folder.Parent.FullName -eq [IO.Path]::TrimEndingDirectorySeparator([IO.Path]::GetTempPath())) {
        try { $folder.Delete($true) } catch { Write-Warning "Could not remove $folder." }
    }
}
