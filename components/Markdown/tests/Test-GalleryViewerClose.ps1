param(
    [Parameter(Mandatory)][string]$GalleryPath,
    [ValidateRange(0, [int]::MaxValue)][int]$NavigationCycles = 0
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
$exe = Get-Item -LiteralPath $GalleryPath
$gallery = Start-Process -FilePath $exe.FullName -WorkingDirectory $exe.DirectoryName -PassThru -WindowStyle Hidden

function Wait-GalleryElement([scriptblock]$Find, [string]$Description) {
    $timeout = [Diagnostics.Stopwatch]::StartNew()
    do {
        $gallery.Refresh()
        if ($gallery.HasExited) { throw "Gallery exited with $($gallery.ExitCode) before $Description." }
        if ($gallery.MainWindowHandle -ne 0) {
            $window = [Windows.Automation.AutomationElement]::FromHandle($gallery.MainWindowHandle)
            $element = & $Find $window
            if ($element) { return $element }
        }
        Start-Sleep -Milliseconds 100
    } while ($timeout.Elapsed.TotalSeconds -lt 30)
    throw "Timed out waiting for $Description."
}

function Invoke-GalleryCommand([string]$Id) {
    $command = Wait-GalleryElement {
        param($window)
        $condition = [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::AutomationIdProperty, $Id)
        foreach ($item in $window.FindAll($scope, $condition)) {
            $invoke = $null
            if ($item.TryGetCurrentPattern([Windows.Automation.InvokePattern]::Pattern, [ref]$invoke)) { return $invoke }
        }
    } $Id
    $command.Invoke()
}

function Wait-GalleryDocument([string]$Text, [string]$AutomationId) {
    Wait-GalleryElement {
        param($window)
        $condition = [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::IsTextPatternAvailableProperty, $true)
        if ($AutomationId) {
            $id = [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::AutomationIdProperty, $AutomationId)
            $condition = [Windows.Automation.AndCondition]::new($condition, $id)
        }
        foreach ($item in $window.FindAll($scope, $condition)) {
            $pattern = $item.GetCurrentPattern([Windows.Automation.TextPattern]::Pattern)
            if ($pattern.DocumentRange.GetText(256).Contains($Text)) { return $item }
        }
    } "the rendered document containing '$Text'"
}

try {
    $scope = [Windows.Automation.TreeScope]::Descendants
    Write-Output "Started Gallery PID $($gallery.Id)."
    Invoke-GalleryCommand 'markdown-viewer'
    $documentClass = (Wait-GalleryDocument 'seasonal observations').Current.ClassName
    if ($documentClass -ne 'MarkdownViewer') { throw "Unexpected viewer document provider: $documentClass." }
    if ($gallery.Modules.ModuleName -contains 'coreclr.dll') { throw 'The supplied Gallery is running CoreCLR. Supply its Release Native AOT publish.' }
    Write-Output "Gallery PID $($gallery.Id) rendered the configured Field journal viewer ($documentClass)."
    for ($cycle = 1; $cycle -le $NavigationCycles; $cycle++) {
        Invoke-GalleryCommand 'TitleBarBackButton'
        Invoke-GalleryCommand 'markdown-editor'
        $null = Wait-GalleryDocument 'red squirrel' 'CanvasReadmeEditor'
        Invoke-GalleryCommand 'TitleBarBackButton'
        Invoke-GalleryCommand 'markdown-viewer'
        $null = Wait-GalleryDocument 'seasonal observations'
        Write-Output "Completed editor and viewer navigation cycle $cycle."
    }
    if (!$gallery.CloseMainWindow()) { throw 'The Gallery window rejected WM_CLOSE.' }
    if (!$gallery.WaitForExit(30000)) { throw 'The Gallery did not exit after WM_CLOSE.' }
    if ($gallery.ExitCode -ne 0) { throw "Gallery exited with $($gallery.ExitCode)." }
    Write-Output 'PASS Release Native AOT Gallery closed with its configured viewer attached. Exit code 0.'
}
finally {
    if (!$gallery.HasExited) {
        $null = $gallery.CloseMainWindow()
        if (!$gallery.WaitForExit(5000)) { $gallery.Kill() }
    }
    $gallery.Dispose()
}
