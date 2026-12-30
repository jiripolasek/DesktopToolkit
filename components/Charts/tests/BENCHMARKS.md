# Chart rendering benchmarks

Build the opt-in test host from the repository root in PowerShell.

```powershell
dotnet build components/Charts/dev -c Release -p:Platform=x64 -p:EnableSmokeTests=true
$exe = Get-ChildItem components/Charts/dev/bin/x64/Release -Recurse -Filter '*.DevApp.exe' | Select-Object -First 1
$path = Join-Path $PWD 'charts.json'
$process = Start-Process $exe.FullName -ArgumentList '--benchmark', ('"' + $path + '"') -PassThru -Wait
if ($process.ExitCode) { throw "Chart benchmark failed. Check $path" }
Get-Content $path -Raw | ConvertFrom-Json | ForEach-Object {
    $samples = $_.Samples | Where-Object { !$_.Initial }
    [pscustomobject]@{
        Case = $_.Name
        Size = $_.Size
        Elements = $_.Elements
        MedianUpdateMs = ($samples.UpdateMs | Sort-Object)[2]
        MedianTwoFramesMs = ($samples.TwoFramesMs | Sort-Object)[2]
        MedianUiBytes = ($samples.TwoFramesUiBytes | Sort-Object)[2]
    }
}
```

Use `--benchmark-full` for the additional 100k scatter, 100k and 1M line,
10-series line, 10k hierarchy and 50-chart dashboard workloads. The original
XAML paths can take substantial time and memory at those sizes.

Run each revision on the same display with the same scaling, refresh rate and
power settings. Leave the window unoccluded. The harness prepares each snapshot
before timing. It records the first update separately, skips one warm-up and
reports five further updates. Viewport cases reuse the loaded data.

- `UpdateMs` and `UiBytes` cover the setter and synchronous layout. Queued work
  such as line viewport changes can run later.
- `TwoFramesMs` and `TwoFramesUiBytes` extend the interval to the second XAML
  rendering callback. This includes scheduling delays and frame pacing.
  The callbacks do not signal GPU completion.
- `Elements` counts XAML descendants including the root. Geometry objects and
  compositor visuals are outside that count. `PrivateBytes` is a process-wide
  snapshot including caches from earlier cases.

Use these numbers for comparisons alongside the smoke checks. They do not
measure input latency, GPU memory or exact presentation time.
