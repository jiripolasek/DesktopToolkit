[CmdletBinding()]
param(
    [Parameter(Mandatory)][string[]]$StockLog,
    [Parameter(Mandatory)][string[]]$ToolkitLog,
    [switch]$Mouse,
    [switch]$Siblings,
    [switch]$RepeatSiblings
)

$ErrorActionPreference = 'Stop'
$cycles = 8

function Read-Samples([string[]]$Lines, [string]$Control) {
    if ($Lines -cnotcontains "Native AOT=True, placement=windowed, control=$Control") {
        throw "Expected a windowed Native AOT run for $Control."
    }

    $header = 'cycle,phase,popup,input,mit,composition,visible'
    if (@($Lines -ceq $header).Count -ne 1) { throw "Missing or duplicate sample header for $Control." }
    $samples = @{}
    foreach ($line in $Lines -cmatch '^\d+,') {
        if ($line -cnotmatch '^\d+,[a-z-]+(?:,\d+){5}$') { throw "Invalid sample for $Control in $line." }
        $row = $line | ConvertFrom-Csv -Header ($header -split ',')
        $key = "$($row.cycle),$($row.phase)"
        if ($samples.ContainsKey($key)) { throw "Duplicate $key sample for $Control." }
        $samples[$key] = $row
    }
    return $samples
}

$stock = Read-Samples $StockLog 'WinUI MenuFlyout'
$toolkit = Read-Samples $ToolkitLog 'Toolkit'
$stockRuntime = @($StockLog -clike 'Runtime WinUI=*')
$toolkitRuntime = @($ToolkitLog -clike 'Runtime WinUI=*')
$digest = '\(SHA256 [0-9A-F]{64}\)'
if ($stockRuntime.Count -ne 1 -or $toolkitRuntime.Count -ne 1 -or
    $stockRuntime[0] -cnotmatch "^Runtime WinUI=.+ $digest, Input=.+ $digest, OS=.+$" -or
    $stockRuntime[0] -cne $toolkitRuntime[0]) {
    throw 'The stock and Toolkit runs require matching WinUI and Input binary hashes and OS versions.'
}

function Assert-Sample([string]$Key) {
    if (!$stock.ContainsKey($Key) -or !$toolkit.ContainsKey($Key)) { throw "Missing matched $Key sample." }
}

function Compare-Growth([string]$Start, [string]$End, [string]$StockEnd = $End) {
    Assert-Sample $Start
    Assert-Sample $End
    Assert-Sample $StockEnd
    $nativeGrowth = [int]$stock[$StockEnd].composition - [int]$stock[$Start].composition
    $toolkitGrowth = [int]$toolkit[$End].composition - [int]$toolkit[$Start].composition
    Write-Host "Composition change since $Start, stock WinUI $nativeGrowth ($StockEnd), Toolkit $toolkitGrowth ($End)."
    if ($toolkitGrowth -gt $nativeGrowth) { throw "Toolkit retained more Composition handles than stock WinUI at $End." }
}

function Test-WindowsWithinReference([string]$ToolkitKey, [string]$StockKey, [string]$Start = '0,baseline') {
    foreach ($field in 'popup', 'input', 'mit') {
        $stockDelta = [int]$stock[$StockKey].$field - [int]$stock[$Start].$field
        $toolkitDelta = [int]$toolkit[$ToolkitKey].$field - [int]$toolkit[$Start].$field
        if ($toolkitDelta -gt $stockDelta) { return $false }
    }
    return $true
}

function Assert-PointerSample([string]$Key) {
    Assert-Sample $Key
    foreach ($row in $stock[$Key], $toolkit[$Key]) {
        if ([int]$row.popup -ne 1 -or [int]$row.visible -ne 1) { throw "Expected one active stock pointer popup at $Key." }
    }
}

function Write-CleanupWarning([string]$Message) {
    if ($env:GITHUB_ACTIONS -eq 'true') { Write-Host "::warning title=Deferred WinUI popup cleanup::$Message" }
    else { Write-Warning $Message }
}

function Resolve-SiblingIdle([hashtable]$Samples, [string]$Control, [int]$Cycle) {
    $after = $Samples["$Cycle,after-layout"]
    if (!$after) { return }

    $idle = $Samples["$Cycle,idle"]
    if ([int]$idle.visible -ne 0 -or [int]$idle.popup -le [int]$Samples['0,baseline'].popup) {
        throw "Unexpected after-layout sample for $Control at cycle $Cycle."
    }

    # Apply the same HWND and Composition checks to the settled sample.
    $Samples["$Cycle,idle"] = $after
    Write-CleanupWarning "$Control needed an extra layout at sibling cycle $Cycle ($($idle.popup) hidden popups, $($after.popup) after layout)."
}

function Assert-SiblingWindowsReleased([string]$Key) {
    Assert-Sample $Key
    foreach ($samples in $stock, $toolkit) {
        $row = $samples[$Key]
        if ([int]$row.visible -ne 0) { throw "A discarded sibling popup was still visible at $Key." }
        foreach ($field in 'popup', 'input', 'mit') {
            if ([int]$row.$field -gt [int]$samples['0,baseline'].$field) {
                throw "Retained extra sibling HWNDs at $Key since the process baseline."
            }
        }
    }
}

function Compare-SiblingMenu([int]$FirstCycle) {
    $start = "$FirstCycle,baseline"
    Assert-SiblingWindowsReleased $start
    if ($FirstCycle) {
        if (!(Test-WindowsWithinReference $start $start)) { throw "Toolkit retained extra sibling HWNDs at $start." }
        Compare-Growth '0,baseline' $start
    }
    $baselines = if ($FirstCycle) { @('0,baseline', $start) } else { $start }
    foreach ($cycle in 1..$cycles) {
        $phases = @('open')
        if ($cycle -in 3, 7) { $phases += 'collapsed' }
        if ($cycle -in 4, 8) { $phases += 'closed-held' }
        if ($cycle -eq $cycles) { $phases += 'idle' }
        foreach ($phase in $phases) {
            $key = "$($FirstCycle + $cycle),$phase"
            Assert-Sample $key
            if ($phase -eq 'idle') {
                Resolve-SiblingIdle $stock 'WinUI MenuFlyout' ($FirstCycle + $cycle)
                Resolve-SiblingIdle $toolkit 'Toolkit' ($FirstCycle + $cycle)
                Assert-SiblingWindowsReleased $key
            }
            $visible = switch ($phase) { 'open' { 2 } 'collapsed' { 1 } default { 0 } }
            if ([int]$stock[$key].visible -ne $visible -or [int]$toolkit[$key].visible -ne $visible) {
                throw "Unexpected number of visible sibling popups at $key."
            }
            foreach ($baseline in $baselines) {
                if (!(Test-WindowsWithinReference $key $key $baseline)) { throw "Toolkit retained extra sibling HWNDs at $key since $baseline." }
                Compare-Growth $baseline $key
            }
            $warm = switch ($phase) {
                'open' { if ($cycle -gt 2) { "$($FirstCycle + 2),open" } }
                'collapsed' { if ($cycle -eq 7) { "$($FirstCycle + 3),collapsed" } }
                'closed-held' { if ($cycle -eq 8) { "$($FirstCycle + 4),closed-held" } }
            }
            if ($warm) {
                if (!(Test-WindowsWithinReference $key $key $warm)) { throw "Toolkit retained extra sibling HWNDs at $key since $warm." }
                Compare-Growth $warm $key
            }
        }
    }
}
Assert-Sample '0,baseline'
if ($Siblings) {
    $menus = if ($RepeatSiblings) { 5 } else { 1 }
    for ($menu = 0; $menu -lt $menus; $menu++) { Compare-SiblingMenu ($menu * $cycles) }
    return
}
if ($Mouse) {
    Assert-PointerSample '0,pointer-baseline'
    Assert-PointerSample "$cycles,pointer-idle"
}
$expectedVisible = if ($Mouse) { 1 } else { 3 }
for ($cycle = 1; $cycle -le $cycles; $cycle++) {
    $open = "$cycle,open"
    $closed = "$cycle,collected"
    Assert-Sample $open
    Assert-Sample $closed
    $stockVisible = [int]$stock[$open].visible
    $toolkitVisible = [int]$toolkit[$open].visible
    if ($stockVisible -ne $expectedVisible -or $toolkitVisible -ne $expectedVisible) {
        throw "Unexpected visible windowed popup count at $open, stock WinUI $stockVisible, Toolkit $toolkitVisible."
    }
    if (!$Mouse) {
        Compare-Growth '0,baseline' $closed
    } else {
        $held = "$cycle,closed-held"
        Assert-Sample $held
        foreach ($row in $stock[$held], $toolkit[$held], $stock[$closed], $toolkit[$closed]) {
            if ([int]$row.visible -ne 0) { throw "A closed popup was still visible at cycle $cycle." }
        }
        if (!(Test-WindowsWithinReference $held $held)) { throw "Toolkit retained extra HWNDs with its closed flyout at cycle $cycle." }
        Compare-Growth '0,pointer-baseline' $held
        if (Test-WindowsWithinReference $closed $closed) {
            Compare-Growth '0,pointer-baseline' $closed
        } elseif (Test-WindowsWithinReference $closed $held) {
            # The pointer can retain the latest popup after its managed owner goes out of scope.
            Compare-Growth '0,pointer-baseline' $closed $held
        } else {
            throw "Toolkit retained more HWNDs after collection than the stock closed flyout at cycle $cycle."
        }
    }
}

if ($Mouse) {
    Compare-Growth '0,pointer-baseline' "$cycles,pointer-idle"
    if ($stock["$cycles,host-before-layout"] -or $toolkit["$cycles,host-before-layout"]) {
        Write-CleanupWarning 'Composition handles remained after mouse host shutdown. Rechecked after one layout.'
    }
    Compare-Growth '0,plain-host-closed' "$cycles,host-closed"
} else {
    Compare-Growth '0,baseline' "$cycles,idle"
}
