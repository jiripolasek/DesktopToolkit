[CmdletBinding()]
param(
    [Parameter(Mandatory, Position = 0)][string]$Path,
    [ValidateRange(1, 1000)][int]$BatchSize = 2,
    [hashtable]$MaxIdleGrowth = @{}
)

$ErrorActionPreference = 'Stop'
$lines = Get-Content -LiteralPath $Path
$header = @($lines -match '^cycle,phase,')
if ($header.Count -ne 1) { throw 'Expected one CSV header starting with cycle,phase.' }
$data = @($lines -match '^\d+,(baseline|open|collected|idle),')
$samples = @(($header + $data) | ConvertFrom-Csv)
$collected = @($samples | Where-Object phase -eq 'collected')
$batchStart = $collected.Count - 3 * $BatchSize
if ($batchStart -lt 0 -or $samples.Count -ne 2 * $collected.Count + 2) {
    throw 'Expected a baseline, three complete batches of opens and collections, and an idle sample.'
}
$baseline = $samples[0]
$idle = $samples[-1]
if ($baseline.phase -ne 'baseline' -or [int]$baseline.cycle -ne 0 -or $idle.phase -ne 'idle' -or [int]$idle.cycle -ne $collected.Count) {
    throw 'Expected a baseline at cycle zero and an idle sample after the last collection.'
}
for ($cycle = 1; $cycle -le $collected.Count; $cycle++) {
    $open = $samples[2 * $cycle - 1]
    $closed = $samples[2 * $cycle]
    if ($open.phase -ne 'open' -or $closed.phase -ne 'collected' -or [int]$open.cycle -ne $cycle -or [int]$closed.cycle -ne $cycle) {
        throw "Expected an open followed by a collection at cycle $cycle."
    }
}

$metrics = 'popup', 'input', 'mit', 'composition'
foreach ($key in $MaxIdleGrowth.Keys) {
    if ($key -notin $metrics -or $MaxIdleGrowth[$key] -notmatch '^\d+$') {
        throw "Invalid idle growth limit for $key."
    }
}

$failures = foreach ($metric in $metrics) {
    foreach ($sample in $samples) {
        if ($sample.$metric -notmatch '^\d+$') { throw "Missing or invalid $metric count at cycle $($sample.cycle)." }
    }

    $peaks = for ($batch = 0; $batch -lt 3; $batch++) {
        $offset = $batchStart + $batch * $BatchSize
        $counts = for ($i = $offset; $i -lt $offset + $BatchSize; $i++) { [int]$collected[$i].$metric }
        ($counts | Measure-Object -Maximum).Maximum
    }
    $settled = [int]$idle.$metric
    $increase = $settled - [int]$baseline.$metric
    Write-Host "$metric post-collection peaks [$($peaks -join ', ')], final idle $settled"
    if ($MaxIdleGrowth.ContainsKey($metric) -and $increase -gt [int]$MaxIdleGrowth[$metric]) {
        "$metric grew by $increase at idle (allowed $($MaxIdleGrowth[$metric]))"
    } elseif ($peaks[0] -lt $peaks[1] -and $peaks[1] -lt $peaks[2] -and $settled -gt $peaks[0]) {
        "$metric grew across three batches and remained elevated at idle"
    }
}
if ($failures) { throw ($failures -join '. ') }
