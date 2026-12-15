#requires -Version 7.4

$ErrorActionPreference = 'Stop'
$runner = "$PSScriptRoot/../Invoke-ControlTest.ps1"
$workspace = [IO.Directory]::CreateTempSubdirectory('control-test-evidence-')
$previous = $env:TOOLKIT_TEST_TRACE_FILE
try {
    $assets = Join-Path $workspace.FullName 'project.assets.json'
    $evidence = Join-Path $workspace.FullName 'failures'
    Set-Content -LiteralPath $assets -Value '{"libraries":{"Microsoft.WindowsAppSDK.WinUI/1.2.3":{}}}'
    $settings = @{
        Slug = 'dialogs'
        Framework = 'net8.0-windows10.0.19041'
        Architecture = 'x64'
        AssetsPath = $assets
        FailureDirectory = $evidence
    }

    & $runner @settings -Run {
        param($stdout, $stderr)
        Set-Content -LiteralPath $stdout -Value 'Passed'
    }
    if (Test-Path -LiteralPath $evidence) { throw 'A passing run saved diagnostics.' }

    $calls = [Collections.Generic.List[string]]::new()
    foreach ($attempt in 'first', 'manual') {
        try {
            & $runner @settings -Run {
                param($stdout, $stderr)
                $calls.Add($attempt)
                Set-Content -LiteralPath $stdout -Value "output $attempt"
                Set-Content -LiteralPath $stderr -Value "error $attempt"
                Set-Content -LiteralPath $env:TOOLKIT_TEST_TRACE_FILE -Value "focus $attempt"
                throw "failed $attempt"
            }
            throw 'The failing control test was reported as passing.'
        } catch {
            if ($_.Exception.Message -cne "failed $attempt") { throw }
        }
        if ($env:TOOLKIT_TEST_TRACE_FILE -ne $previous) { throw 'The trace path leaked to the next control test.' }
    }

    $runs = @(Get-ChildItem -LiteralPath $evidence -Directory)
    if ($runs.Count -ne 2 -or ($calls -join ',') -cne 'first,manual') { throw 'Overwritten evidence or an automatic retry.' }
    foreach ($attempt in $calls) {
        $run = $runs | Where-Object { (Get-Content -LiteralPath "$_/stdout.log" -Raw).Trim() -ceq "output $attempt" }
        if (!$run -or (Get-Content -LiteralPath "$run/stderr.log" -Raw).Trim() -cne "error $attempt") {
            throw "Missing $attempt test logs."
        }
        $trace = Get-Content -LiteralPath "$run/trace.log" -Raw
        foreach ($expected in "focus $attempt", $settings.Framework, 'Architecture=x64', 'Microsoft.WindowsAppSDK.WinUI/1.2.3') {
            if (!$trace.Contains($expected)) { throw "Missing $expected from $attempt." }
        }
    }
    Write-Host 'Passed control test failure collection and rerun checks.'
} finally {
    if ($workspace.Parent.FullName -eq [IO.Path]::TrimEndingDirectorySeparator([IO.Path]::GetTempPath())) { $workspace.Delete($true) }
}
