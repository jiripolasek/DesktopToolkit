$ErrorActionPreference = 'Stop'
$compare = Join-Path $PSScriptRoot '../scripts/Compare-WindowedPopupLifetime.ps1'
$runtime = "Runtime WinUI=test (SHA256 $('A' * 64)), Input=test (SHA256 $('B' * 64)), OS=test"

function New-Samples([string]$Control, [bool]$Mouse, [bool]$Siblings = $false, [bool]$RepeatSiblings = $false) {
    "Native AOT=True, placement=windowed, control=$Control"
    $runtime
    'cycle,phase,popup,input,mit,composition,visible'
    if ($Siblings) {
        $popups = if ($Control -eq 'Toolkit') { 2 } else { 3 }
        $composition = if ($Control -eq 'Toolkit') { 21 } else { 27 }
        $menus = if ($RepeatSiblings) { 5 } else { 1 }
        for ($menu = 0; $menu -lt $menus; $menu++) {
            $first = 8 * $menu
            "$first,baseline,0,1,1,$(5 + 2 * $menu),0"
            foreach ($cycle in 1..8) {
                $index = $first + $cycle
                "$index,open,$popups,4,4,$composition,2"
                if ($cycle -in 3, 7) { "$index,collapsed,$popups,4,4,$($composition - 2),1" }
                if ($cycle -in 4, 8) { "$index,closed-held,$popups,4,4,$($composition - 4),0" }
            }
            "$index,idle,0,1,1,$(7 + 2 * $menu),0"
            $composition += 2
        }
        return
    }
    if ($Mouse) {
        '0,baseline,1,3,3,16,0'
        '0,pointer-baseline,1,3,3,16,1'
        '0,plain-host-closed,0,1,1,6,0'
    } else {
        '0,baseline,0,1,1,5,0'
    }
    foreach ($cycle in 1..8) {
        if ($Mouse) {
            "$cycle,open,2,4,4,$(20 + $cycle),1"
            "$cycle,closed-held,2,4,4,$(20 + $cycle),0"
            if ($cycle % 2) { "$cycle,collected,2,4,4,$(20 + $cycle),0" }
            else { "$cycle,collected,1,3,3,$(16 + $cycle),0" }
        } else {
            "$cycle,open,3,4,4,$(17 + 3 * $cycle),3"
            "$cycle,collected,0,1,1,$(5 + 3 * $cycle),0"
        }
    }
    if ($Mouse) {
        '8,pointer-idle,1,3,3,24,1'
        '8,host-closed,0,1,1,14,0'
    } else {
        '8,idle,0,1,1,29,0'
    }
}

function New-SettledMouseSamples([string]$Control) {
    $samples = (New-Samples $Control $true) -replace '^8,pointer-idle,.*$', '8,pointer-idle,1,3,3,16,1'
    $samples -notmatch '^8,host-closed,'
    if ($Control -eq 'Toolkit') { '8,host-before-layout,0,1,1,9,0' }
    '8,host-closed,0,1,1,6,0'
}

function Test-Rejection([bool]$Mouse, [string]$Original, [string[]]$Replacement, [string]$Expected, [switch]$Siblings, [switch]$RepeatSiblings, [switch]$Both) {
    $stock = @(New-Samples 'WinUI MenuFlyout' $Mouse $Siblings $RepeatSiblings)
    $toolkit = @(New-Samples 'Toolkit' $Mouse $Siblings $RepeatSiblings)
    if ($toolkit -cnotcontains $Original) { throw "Missing test fixture row $Original." }
    $changed = foreach ($line in $toolkit) {
        if ($line -cne $Original) { $line }
        elseif ($Replacement) { $Replacement }
    }
    if ($Both) { $stock = $stock -creplace "^$([regex]::Escape($Original))$", $Replacement[0] }
    try {
        & $compare -StockLog $stock -ToolkitLog $changed -Mouse:$Mouse -Siblings:$Siblings -RepeatSiblings:$RepeatSiblings 3>$null 6>$null
    } catch {
        if (!$_.Exception.Message.Contains($Expected)) { throw }
        return
    }
    throw "Comparison accepted an invalid change to $Original."
}

foreach ($mouseInput in $false, $true) {
    & $compare -StockLog (New-Samples 'WinUI MenuFlyout' $mouseInput) -ToolkitLog (New-Samples 'Toolkit' $mouseInput) -Mouse:$mouseInput 6>$null
}
$stock = @(New-Samples 'WinUI MenuFlyout' $true)
$toolkit = (New-Samples 'Toolkit' $true) -replace '^2,collected,.*$', '2,collected,2,4,4,22,0'
& $compare -StockLog $stock -ToolkitLog $toolkit -Mouse 6>$null
Test-Rejection $false '1,open,3,4,4,20,3' '1,open,1,2,2,20,1' 'visible windowed popup count'
Test-Rejection $false '3,collected,0,1,1,14,0' '3,collected,0,1,1,15,0' 'more Composition handles'
Test-Rejection $false '8,idle,0,1,1,29,0' '8,idle,0,1,1,30,0' 'more Composition handles'
Test-Rejection $true '1,closed-held,2,4,4,21,0' '1,closed-held,2,4,4,22,0' 'more Composition handles'
Test-Rejection $true '1,collected,2,4,4,21,0' '1,collected,1,3,3,22,0' 'more Composition handles'
Test-Rejection $true '2,collected,1,3,3,18,0' '2,collected,2,4,4,23,0' 'more Composition handles'
Test-Rejection $true '8,pointer-idle,1,3,3,24,1' '8,pointer-idle,1,3,3,25,1' 'more Composition handles'
Test-Rejection $true '8,host-closed,0,1,1,14,0' '8,host-closed,0,1,1,15,0' 'more Composition handles'
Test-Rejection $true '8,host-closed,0,1,1,14,0' '' 'Missing matched'
Test-Rejection $true $runtime ($runtime.Replace('A' * 64, 'C' * 64)) 'matching WinUI'
Test-Rejection $true $runtime 'Runtime WinUI=test, Input=test, OS=test' 'matching WinUI' -Both

$stock = @(New-SettledMouseSamples 'WinUI MenuFlyout')
$toolkit = @(New-SettledMouseSamples 'Toolkit')
& $compare -StockLog $stock -ToolkitLog $toolkit -Mouse 3>$null 6>$null
$retained = $toolkit -replace '^8,host-closed,.*$', '8,host-closed,0,1,1,9,0'
try {
    & $compare -StockLog $stock -ToolkitLog $retained -Mouse 3>$null 6>$null
    throw 'Comparison accepted persistent Composition growth after layout.'
} catch {
    if (!$_.Exception.Message.Contains('more Composition handles')) { throw }
}

& $compare -StockLog (New-Samples 'WinUI MenuFlyout' $false $true) -ToolkitLog (New-Samples 'Toolkit' $false $true) -Siblings 6>$null
Test-Rejection $false '8,open,2,4,4,21,2' '8,open,2,4,4,22,2' 'more Composition handles' -Siblings
Test-Rejection $false '8,closed-held,2,4,4,17,0' '8,closed-held,2,4,4,18,0' 'more Composition handles' -Siblings
Test-Rejection $false '7,collapsed,2,4,4,19,1' '7,collapsed,4,4,4,19,1' 'extra sibling HWNDs' -Siblings
Test-Rejection $false '7,collapsed,2,4,4,19,1' '7,collapsed,3,4,4,19,1' 'extra sibling HWNDs' -Siblings
Test-Rejection $false '7,collapsed,2,4,4,19,1' '7,collapsed,2,4,4,19,2' 'visible sibling popups' -Siblings
& $compare -StockLog (New-Samples 'WinUI MenuFlyout' $false $true $true) -ToolkitLog (New-Samples 'Toolkit' $false $true $true) -Siblings -RepeatSiblings 6>$null
Test-Rejection $false '40,idle,0,1,1,15,0' '40,idle,2,3,3,25,0' 'extra sibling HWNDs at 40,idle' -Siblings -RepeatSiblings
Test-Rejection $false '32,baseline,0,1,1,13,0' '' 'Missing matched 32,baseline' -Siblings -RepeatSiblings
Test-Rejection $false '32,baseline,0,1,1,13,0' '32,baseline,1,2,2,14,0' 'extra sibling HWNDs at 32,baseline' -Siblings -RepeatSiblings -Both
Test-Rejection $false '32,baseline,0,1,1,13,0' '32,baseline,0,1,1,14,0' 'more Composition handles' -Siblings -RepeatSiblings
Test-Rejection $false '32,baseline,0,1,1,13,0' '32,baseline,0,1,1,13,1' 'still visible' -Siblings -RepeatSiblings

$stock = @(New-Samples 'WinUI MenuFlyout' $false $true $true) -replace '^8,idle,.*$', '8,idle,3,4,4,23,0'
$toolkit = @(New-Samples 'Toolkit' $false $true $true) -replace '^16,idle,.*$', '16,idle,2,3,3,19,0'
& $compare -StockLog ($stock + '8,after-layout,0,1,1,7,0') -ToolkitLog ($toolkit + '16,after-layout,0,1,1,9,0') -Siblings -RepeatSiblings 3>$null 6>$null
$idle = '8,idle,0,1,1,7,0'
$delayed = '8,idle,2,3,3,17,0'
$settled = '8,after-layout,0,1,1,7,0'
Test-Rejection $false $idle @('8,idle,2,3,3,17,1', $settled) 'Unexpected after-layout' -Siblings
Test-Rejection $false $idle @('8,idle,0,1,1,8,0', $settled) 'Unexpected after-layout' -Siblings
Test-Rejection $false $idle @($delayed, '8,after-layout,1,2,2,12,0') 'extra sibling HWNDs' -Siblings
Test-Rejection $false $idle @($delayed, '8,after-layout,0,1,1,8,0') 'more Composition handles' -Siblings
Test-Rejection $false $idle @($delayed, '8,after-layout,1,2,2,12,1') 'still visible' -Siblings
Test-Rejection $false $idle @($delayed, $settled, $settled) 'Duplicate 8,after-layout' -Siblings
