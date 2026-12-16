[CmdletBinding(DefaultParameterSetName = 'All')]
param(
    [Parameter(Mandatory)][int]$AppPid,
    [string]$ResultPath = "$PSScriptRoot\..\..\..\artifacts\property-grid-import\gallery-ui.json",
    [ValidateSet('local', 'sandbox')][string]$Target = 'local',
    [Parameter(ParameterSetName = 'Editors')][switch]$EditorsOnly,
    [Parameter(ParameterSetName = 'Samples')][switch]$SamplesOnly,
    [Parameter(ParameterSetName = 'Keyboard')][switch]$KeyboardOnly
)

$ErrorActionPreference = 'Stop'
$results = [System.Collections.Generic.List[object]]::new()
$scopeArgs = @(if ($Target -eq 'sandbox') { '--on'; 'sandbox' })

function Invoke-Ui {
    param([string[]]$Arguments)
    for ($attempt = 1; ; $attempt++) {
        $output = & winapp ui @Arguments @scopeArgs -a $AppPid --json 2>&1
        if ($LASTEXITCODE -eq 0) { break }
        $detail = $output -join [Environment]::NewLine
        if ($Target -ne 'sandbox' -or $attempt -ge 4 -or $detail -notmatch '"code"\s*:\s*"(sandbox_input_not_ready|no_interactive_desktop)"') {
            throw ("winapp ui " + ($Arguments -join " ") + [Environment]::NewLine + $detail)
        }
        Start-Sleep -Seconds 1
    }
    if ($Arguments[0] -in 'invoke', 'set-value') { Start-Sleep -Milliseconds 250 }
}

function Wait-Value {
    param([string]$Id, [string]$Value)
    Invoke-Ui @('wait-for', $Id, '--value', $Value, '-t', '5000')
}

function Test-Scenario {
    param([string]$Name, [scriptblock]$Action)
    try {
        & $Action
        $results.Add([pscustomobject]@{ Name = $Name; Result = 'Passed'; Detail = '' })
        Write-Output "PASS: $Name"
    }
    catch {
        $results.Add([pscustomobject]@{ Name = $Name; Result = 'Failed'; Detail = $_.Exception.Message })
        Write-Output "FAIL: $Name - $($_.Exception.Message)"
    }
}

function Write-Results {
    $directory = Split-Path -Parent $ResultPath
    New-Item -ItemType Directory -Path $directory -Force | Out-Null
    $results | ConvertTo-Json | Set-Content -LiteralPath $ResultPath -Encoding utf8
    $failed = @($results | Where-Object Result -eq 'Failed').Count
    Write-Output "Passed: $($results.Count - $failed); Failed: $failed"
    if ($failed -gt 0) { exit 1 }
}

function Choose([string]$Picker, [string]$Item) {
    Invoke-Ui @('invoke', $Picker)
    if ($Picker -eq 'GalleryExamplePicker') {
        Invoke-Ui @('wait-for', $Item, '--type', 'MenuItem', '-t', '5000')
        Invoke-Ui @('invoke', $Item, '--type', 'MenuItem')
        return
    }
    Invoke-Ui @('invoke', $Item, '--type', 'ListItem', '--action', 'select')
}
function Element([string]$Id) {
    $found = & winapp ui get-property $Id -p 'Name' @scopeArgs -a $AppPid --json | ConvertFrom-Json
    if (!$found.element) { throw "Could not read $Id." }
    return $found.element
}
function Key([string]$Keys, [string]$Id) {
    $commandArgs = @('send-keys', $Keys, '--via', 'send-input')
    if ($Id) { $commandArgs += @('--target', $Id) }
    Invoke-Ui $commandArgs
}
function Wait-Popup([string]$Id, [string]$Name) {
    $timer = [Diagnostics.Stopwatch]::StartNew()
    do {
        $found = & winapp ui search $Id @scopeArgs -a $AppPid --json | ConvertFrom-Json
        if ($found.matches | Where-Object { $_.automationId -eq $Id -and !$_.isOffscreen -and (!$Name -or $_.name -eq $Name) }) { return }
        Start-Sleep -Milliseconds 250
    } while ($timer.Elapsed.TotalSeconds -lt 8)
    throw "Popup element $Id with name '$Name' was not found."
}
function Wait-AutomationValue([string]$Id, [string]$Value, [string]$Property = 'ItemStatus') {
    # Read text bounds, item status, and scroll percentage through UI Automation.
    $check = {
        param([int]$ProcessId, [string]$ElementId, [string]$Expected, [string]$PropertyName)
        $ErrorActionPreference = 'Stop'
        $ProgressPreference = 'SilentlyContinue'
        Add-Type -AssemblyName UIAutomationClient,UIAutomationTypes
        $window = [Windows.Automation.AutomationElement]::FromHandle((Get-Process -Id $ProcessId).MainWindowHandle)
        $condition = [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::AutomationIdProperty, $ElementId)
        $timer = [Diagnostics.Stopwatch]::StartNew()
        do {
            $item = $window.FindFirst([Windows.Automation.TreeScope]::Descendants, $condition)
            if ($item) {
                $actual = if ($PropertyName -eq 'VerticalScrollPercent') {
                    $scroll = $item.GetCurrentPattern([Windows.Automation.ScrollPattern]::Pattern)
                    [Math]::Round($scroll.Current.VerticalScrollPercent)
                } elseif ($PropertyName -eq 'TextStartX') {
                    $text = $item.GetCurrentPattern([Windows.Automation.TextPattern]::Pattern)
                    $bounds = $text.DocumentRange.GetBoundingRectangles()
                    if ($bounds.Count) {
                        if ([Math]::Abs($bounds[0].Left - [double]$Expected) -le 1) { return }
                        $bounds[0].Left
                    }
                } else { $item.Current.ItemStatus }
                if ([string]$actual -ceq $Expected) { return }
            }
            Start-Sleep -Milliseconds 100
        } while ($timer.Elapsed.TotalSeconds -lt 5)
        throw "$ElementId $PropertyName expected '$Expected', found '$actual'."
    }
    if ($Target -eq 'local') { & $check $AppPid $Id $Value $Property; return }
    $command = "& { $check } $AppPid '$($Id.Replace("'", "''"))' '$($Value.Replace("'", "''"))' '$Property'"
    $encoded = [Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($command))
    $detail = & winapp target exec sandbox -- powershell.exe -NoProfile -NonInteractive -OutputFormat Text -EncodedCommand $encoded 2>&1
    if ($LASTEXITCODE -ne 0) { throw ($detail -join [Environment]::NewLine) }
}
function Assert-FluentValueAlignment {
    $headingX = (Element 'PART_ValueHeading').x
    Wait-AutomationValue 'PropertyEditor_text' $headingX 'TextStartX'
    Wait-AutomationValue 'PropertyEditor_padding' $headingX 'TextStartX'
}
function Key-To([string]$Keys, [string]$Id, [string]$Root) {
    Key $Keys
    $focus = @('wait-for', $Id, '-p', 'HasKeyboardFocus', '--value', 'True', '-t', '4000')
    if ($Root) { $focus += @('--root', $Root) }
    Invoke-Ui $focus
}
function Test-KeyboardNavigation {
    Test-Scenario 'Tab and Shift+Tab visit both categories, every editor and the surrounding controls' {
        Choose 'GalleryExamplePicker' 'Categories and filtering'
        $stops = @('PropertyFilter', 'PropertyColumnDivider', 'PropertyGroup_page', 'PropertyEditor_title',
            'PropertyEditor_pageNumbers', 'PropertyGroup_margins', 'PropertyEditor_topMargin', 'PropertyEditor_bottomMargin', 'CategoryGrouping')
        Invoke-Ui @('focus', $stops[0])
        for ($i = 1; $i -lt $stops.Count; $i++) { Key-To 'tab' $stops[$i] }
        for ($i = $stops.Count - 2; $i -ge 0; $i--) { Key-To 'shift+tab' $stops[$i] }
    }
    Test-Scenario 'Collapsed and filtered rows are skipped while numeric arrow keys still edit the value' {
        Invoke-Ui @('focus', 'PropertyGroup_page')
        Key 'left'
        Key-To 'tab' 'PropertyGroup_margins'
        Key-To 'up' 'PropertyGroup_page'
        Key 'right'
        Key-To 'right' 'PropertyEditor_title'
        Key 'ctrl+f'
        Invoke-Ui @('set-value', 'PropertyFilter', 'margin')
        Key-To 'enter' 'PropertyEditor_topMargin'
        Key-To 'ctrl+down' 'PropertyEditor_bottomMargin'
        Wait-Value 'PropertyEditor_bottomMargin' '24'
        Key 'up'
        Wait-Value 'PropertyEditor_bottomMargin' '25'
        Key-To 'ctrl+up' 'PropertyEditor_topMargin'
        Key-To 'shift+tab' 'PropertyColumnDivider'
    }
    Test-Scenario 'Arrow keys expand nested disclosures, enter their children and return to the parent' {
        Choose 'GalleryExamplePicker' 'Nested properties'
        Invoke-Ui @('focus', 'PropertyColumnDivider')
        Key-To 'tab' 'PropertyExpand_transform'
        Key-To 'down' 'PropertyExpand_transform.position'
        Key 'right'
        Key-To 'right' 'InputBox' 'PropertyEditor_transform.position.X'
        Key-To 'ctrl+down' 'InputBox' 'PropertyEditor_transform.position.Y'
        Key-To 'ctrl+up' 'InputBox' 'PropertyEditor_transform.position.X'
        Key-To 'ctrl+up' 'PropertyExpand_transform.position'
        Key 'left'
        Invoke-Ui @('wait-for', 'PropertyEditor_transform.position.X', '--gone', '-t', '4000')
        Key-To 'left' 'PropertyExpand_transform'
        Wait-Value 'NestedModelValue' 'Model position (2, 3, 4)'
    }
    Test-Scenario 'Tab reaches the clear action without changing either mixed value on focus' {
        Choose 'GalleryExamplePicker' 'Multiple selection and null'
        Invoke-Ui @('focus', 'PropertyColumnDivider')
        Key-To 'tab' 'PropertyEditor_rate'
        Key-To 'tab' 'PropertyClear_rate'
        Wait-AutomationValue 'PropertyEditor_rate' 'Multiple values'
        Key 'space'
        Wait-Value 'StandardRateValue' 'Not set'
        Wait-Value 'RushRateValue' 'Not set'
        Key-To 'shift+tab' 'PropertyEditor_rate'
    }
    Test-Scenario 'Reset is reachable from its editor and Undo returns the original value' {
        Choose 'GalleryExamplePicker' 'Reset, undo and redo'
        Invoke-Ui @('focus', 'PropertyColumnDivider')
        Key-To 'tab' 'PropertyEditor_indent'
        Key-To 'tab' 'PropertyReset_indent'
        Key-To 'space' 'PropertyEditor_indent'
        Wait-Value 'PropertyEditor_indent' '8'
        Key-To 'tab' 'HistoryUndo'
        Key 'space'
        Wait-Value 'PropertyEditor_indent' '24'
    }
    Test-Scenario 'A custom template participates in Tab order and keeps its own arrow keys' {
        Choose 'GalleryExamplePicker' 'Custom editor template'
        Invoke-Ui @('focus', 'PropertyColumnDivider')
        Key-To 'tab' 'CustomZoomSlider'
        Key 'right'
        Wait-Value 'CustomZoomValue' '105%'
        Key-To 'shift+tab' 'PropertyColumnDivider'
    }
    Test-Scenario 'The help button is reachable in both directions and F1 opens help from the editor' {
        Choose 'GalleryExamplePicker' 'Contextual help'
        Invoke-Ui @('focus', 'PropertyColumnDivider')
        Key-To 'tab' 'InputBox' 'PropertyEditor_quality'
        Key-To 'tab' 'PropertyHelp'
        Key-To 'shift+tab' 'InputBox' 'PropertyEditor_quality'
        Key 'f1'
        Wait-Popup 'PropertyHelpDescription' 'JPEG quality from 1 to 100.'
        Key 'esc'
    }
    Test-Scenario 'Tab crosses a scrolling inspector and row navigation returns to the first heading' {
        Choose 'GalleryExamplePicker' 'Comprehensive inspector'
        foreach ($id in 'PropertyExpand_author', 'PropertyExpand_author.contact', 'PropertyExpand_position', 'PropertyGroup_publishing') {
            if ((Element $id).name -like 'Expand *') { Invoke-Ui @('invoke', $id) }
        }
        Invoke-Ui @('scroll', 'PropertyList', '--to', 'top')
        Invoke-Ui @('focus', 'PropertyGroup_content')
        $stops = @('PropertyGroup_content', 'PropertyEditor_title', 'PropertyExpand_author', 'PropertyEditor_author.name',
            'PropertyExpand_author.contact', 'PropertyEditor_author.contact.email', 'PropertyEditor_priority', 'PropertyEditor_dueDate',
            'PropertyEditor_identifier', 'PropertyGroup_appearance', 'PropertyEditor_titleSize', 'PropertyEditor_showDetails',
            'PropertySampleZoom', 'PropertyExpand_position', 'PropertyEditor_position.X', 'PropertyEditor_position.Y',
            'PropertyEditor_position.Z', 'PropertyGroup_publishing', 'PropertyEditor_approvalRequired', 'PropertyEditor_budget',
            'PropertyClear_budget', 'PropertyEditor_copies', 'PropertyClear_copies', 'PropertyEditor_channels', 'PropertyEditor_trackingId',
            'PropertyClear_trackingId')
        function Move-ToStop([string]$Keys, [string]$Id) {
            if ($Id -eq 'PropertyEditor_titleSize' -or $Id -like 'PropertyEditor_position.*') { Key-To $Keys 'InputBox' $Id }
            else { Key-To $Keys $Id }
        }
        for ($i = 1; $i -lt $stops.Count; $i++) { Move-ToStop 'tab' $stops[$i] }
        Key-To 'tab' 'PropertySampleSelection'
        Key-To 'shift+tab' 'PropertyClear_trackingId'
        Key-To 'up' 'PropertyEditor_channels'
        Key-To 'ctrl+down' 'PropertyEditor_trackingId'
        $rows = @($stops | Where-Object { $_ -notlike 'PropertyClear_*' })
        for ($i = $rows.Count - 2; $i -ge 0; $i--) { Move-ToStop 'ctrl+up' $rows[$i] }
    }
    Test-Scenario 'A read-only toggle has a keyboard stop on its row' {
        Invoke-Ui @('invoke', 'PropertySampleReadOnly')
        Invoke-Ui @('set-value', 'PropertyFilter', 'Show details')
        Invoke-Ui @('focus', 'PropertyColumnDivider')
        Key-To 'tab' 'Property_showDetails'
        Key-To 'shift+tab' 'PropertyColumnDivider'
    }
}
function Test-FeatureSamples {
    Test-Scenario 'Inspect an object updates the caption from SelectedObject' {
        Wait-Value 'GeneratedCaptionPreview' 'Sample caption'
        Invoke-Ui @('set-value', 'PropertyEditor_text', 'Edited caption')
        Wait-Value 'GeneratedCaptionPreview' 'Edited caption'
    }
    Test-Scenario 'Categories can be filtered and grouping can be switched off' {
        Choose 'GalleryExamplePicker' 'Categories and filtering'
        $list = Element 'PropertyList'
        $grouping = Element 'CategoryGrouping'
        if ($grouping.x -lt $list.x + $list.width -and $grouping.y -lt $list.y + $list.height) {
            throw 'Group properties should be beside or below the inspector in the example settings.'
        }
        Invoke-Ui @('set-value', 'PropertyFilter', 'margin')
        Invoke-Ui @('wait-for', 'PropertyEditor_title', '--gone', '-t', '5000')
        Invoke-Ui @('wait-for', 'PropertyEditor_topMargin', '-t', '5000')
        Invoke-Ui @('set-value', 'PropertyFilter', '')
        Invoke-Ui @('invoke', 'CategoryGrouping')
        Invoke-Ui @('wait-for', 'PropertyGroup_margins', '--gone', '-t', '5000')
        Invoke-Ui @('wait-for', 'PropertyEditor_title', '-t', '5000')
    }
    Test-Scenario 'Editing nested Position.X preserves Y and Z in the model' {
        Choose 'GalleryExamplePicker' 'Nested properties'
        Wait-Value 'NestedModelValue' 'Model position (2, 3, 4)'
        Invoke-Ui @('invoke', 'PropertyExpand_transform.position')
        Invoke-Ui @('set-value', 'PropertyEditor_transform.position.X', '12')
        Wait-Value 'NestedModelValue' 'Model position (12, 3, 4)'
    }
    Test-Scenario 'Clearing a mixed rate sets both models to null before a shared edit' {
        Choose 'GalleryExamplePicker' 'Multiple selection and null'
        Wait-AutomationValue 'PropertyEditor_rate' 'Multiple values'
        Invoke-Ui @('invoke', 'PropertyClear_rate')
        Wait-AutomationValue 'PropertyEditor_rate' 'Not set'
        Wait-Value 'StandardRateValue' 'Not set'
        Wait-Value 'RushRateValue' 'Not set'
        Invoke-Ui @('set-value', 'PropertyEditor_rate', '18')
        Wait-Value 'StandardRateValue' '18'
        Wait-Value 'RushRateValue' '18'
    }
    Test-Scenario 'The flags picker adds Keywords to Title and clears to None' {
        Choose 'GalleryExamplePicker' 'Flags editor'
        Invoke-Ui @('invoke', 'PropertyEditor_fields')
        Invoke-Ui @('invoke', 'PropertyFlag_fields_3')
        Wait-Value 'IncludedMetadata' 'Included metadata: Title, Keywords'
        Invoke-Ui @('invoke', 'PropertyFlag_fields_0')
        Wait-Value 'IncludedMetadata' 'Included metadata: None'
    }
    Test-Scenario 'The custom Zoom template edits the bound number' {
        Choose 'GalleryExamplePicker' 'Custom editor template'
        Invoke-Ui @('set-value', 'CustomZoomSlider', '125')
        Wait-Value 'CustomZoomValue' '125%'
    }
    Test-Scenario 'Converted text reports invalid input and commits a valid duration' {
        Choose 'GalleryExamplePicker' 'Converted text and validation'
        Invoke-Ui @('focus', 'PropertyEditor_duration')
        Invoke-Ui @('set-value', 'PropertyEditor_duration', 'invalid')
        Key 'enter' 'PropertyEditor_duration'
        Invoke-Ui @('wait-for', 'PropertyError_duration', '-t', '5000')
        Wait-Value 'SavedDuration' 'Saved duration: 00:00:30'
        Invoke-Ui @('set-value', 'PropertyEditor_duration', '00:02:30')
        Key 'enter' 'PropertyEditor_duration'
        Wait-Value 'SavedDuration' 'Saved duration: 00:02:30'
        Invoke-Ui @('invoke', 'PropertyExpand_duration')
        Invoke-Ui @('set-value', 'PropertyEditor_duration.seconds', '90')
        Wait-Value 'SavedDuration' 'Saved duration: 00:01:30'
        Wait-Value 'PropertyEditor_duration' '00:01:30'
    }
    Test-Scenario 'The application can undo and redo a model-defined reset' {
        Choose 'GalleryExamplePicker' 'Reset, undo and redo'
        Wait-Value 'PropertyEditor_indent' '24'
        Invoke-Ui @('invoke', 'PropertyReset_indent')
        Wait-Value 'PropertyEditor_indent' '8'
        Invoke-Ui @('invoke', 'HistoryUndo')
        Wait-Value 'PropertyEditor_indent' '24'
        Invoke-Ui @('invoke', 'HistoryRedo')
        Wait-Value 'PropertyEditor_indent' '8'
    }
    Test-Scenario 'An external descriptor edits the live WinUI TextBlock' {
        Choose 'GalleryExamplePicker' 'External object descriptor'
        Invoke-Ui @('set-value', 'PropertyEditor_text', 'New heading')
        Wait-Value 'ExternalTextPreview' 'New heading'
    }
    Test-Scenario 'Contextual help works with the description pane hidden' {
        Choose 'GalleryExamplePicker' 'Contextual help'
        Invoke-Ui @('focus', 'InputBox', '--root', 'PropertyEditor_quality')
        Invoke-Ui @('wait-for', 'PropertyHelp', '-p', 'Name', '--value', 'Help for Quality', '-t', '5000')
        Invoke-Ui @('invoke', 'HelpPaneToggle')
        Invoke-Ui @('wait-for', 'PropertyHelp', '--gone', '-t', '5000')
        Invoke-Ui @('focus', 'InputBox', '--root', 'PropertyEditor_quality')
        Key 'f1'
        Wait-Popup 'PropertyHelpDescription' 'JPEG quality from 1 to 100.'
        Key 'esc'
    }
    Test-Scenario 'Each host view restores its filter when its sheet is recreated' {
        Choose 'GalleryExamplePicker' 'Remembering a view'
        Invoke-Ui @('set-value', 'PropertyFilter', 'width')
        Choose 'StateViewPicker' 'Output'
        Wait-Value 'PropertyFilter' ''
        Invoke-Ui @('wait-for', 'PropertyEditor_fileName', '-t', '5000')
        Choose 'StateViewPicker' 'Layout'
        Wait-Value 'PropertyFilter' 'width'
        Invoke-Ui @('wait-for', 'PropertyEditor_height', '--gone', '-t', '5000')
    }
    Test-Scenario 'The classic inspector edits its preview and preserves values across sort modes' {
        Choose 'GalleryExamplePicker' 'Classic WinForms style'
        Wait-Value 'ClassicHelpTitle' 'Text'
        Wait-Value 'ClassicHelpText' 'The caption displayed on the button.'
        $initialX = (Element 'PropertyEditor_text').x
        Invoke-Ui @('focus', 'PropertyColumnDivider')
        Key 'right'
        if ((Element 'PropertyEditor_text').x -le $initialX) { throw 'The classic name column did not widen.' }
        Key 'left'
        Invoke-Ui @('set-value', 'PropertyEditor_text', 'Save')
        Invoke-Ui @('wait-for', 'ClassicPreviewButton', '-p', 'Name', '--value', 'Save', '-t', '5000')
        Invoke-Ui @('invoke', 'PropertyReset_text')
        Invoke-Ui @('wait-for', 'ClassicPreviewButton', '-p', 'Name', '--value', 'Apply', '-t', '5000')
        Invoke-Ui @('focus', 'PropertyExpand_size')
        Key 'left'
        Invoke-Ui @('wait-for', 'PropertyEditor_size.width', '--gone', '-t', '5000')
        Key 'right'
        Key-To 'right' 'InputBox' 'PropertyEditor_size.width'
        Wait-Value 'ClassicHelpTitle' 'Width'
        $initialWidth = (Element 'ClassicPreviewButton').width
        Invoke-Ui @('set-value', 'PropertyEditor_size.width', '128')
        if ((Element 'ClassicPreviewButton').width -le $initialWidth) { throw 'The preview button did not widen.' }
        Invoke-Ui @('invoke', 'ClassicAlphabetical')
        Invoke-Ui @('wait-for', 'PropertyGroup_layout', '--gone', '-t', '5000')
        Invoke-Ui @('wait-for', 'InputBox', '--root', 'PropertyEditor_size.width', '--value', '128', '-t', '5000')
        Invoke-Ui @('invoke', 'ClassicCategorized')
        Invoke-Ui @('wait-for', 'PropertyGroup_layout', '-t', '5000')
        Invoke-Ui @('wait-for', 'InputBox', '--root', 'PropertyEditor_size.width', '--value', '128', '-t', '5000')
        Invoke-Ui @('set-value', 'PropertyEditor_text', 'Print')
        Invoke-Ui @('wait-for', 'PropertyReset_text', '-p', 'IsEnabled', '--value', 'True', '-t', '5000')
        Invoke-Ui @('invoke', 'PropertyReset_text')
        Invoke-Ui @('wait-for', 'ClassicPreviewButton', '-p', 'Name', '--value', 'Apply', '-t', '5000')
    }
    Test-Scenario 'The Fluent grid keeps native editing and hierarchy at both row densities' {
        Choose 'GalleryExamplePicker' 'Fluent grid'
        Wait-Value 'FluentTextPreview' 'Field notes'
        Invoke-Ui @('set-value', 'PropertyEditor_text', 'Chapter one')
        Wait-Value 'FluentTextPreview' 'Chapter one'
        Invoke-Ui @('invoke', 'PropertyReset_text')
        Wait-Value 'FluentTextPreview' 'Field notes'
        Assert-FluentValueAlignment
        $normalSpacing = (Element 'PropertyEditor_fontSize').y - (Element 'PropertyEditor_text').y
        Invoke-Ui @('invoke', 'FluentCompactRows')
        $compactSpacing = (Element 'PropertyEditor_fontSize').y - (Element 'PropertyEditor_text').y
        if ($compactSpacing -ge $normalSpacing) { throw 'Compact rows did not reduce row spacing.' }
        Assert-FluentValueAlignment
        Invoke-Ui @('focus', 'PropertyGroup_layout')
        Key 'left'
        Invoke-Ui @('wait-for', 'PropertyExpand_padding', '--gone', '-t', '4000')
        Key 'right'
        Invoke-Ui @('wait-for', 'PropertyExpand_padding', '-t', '4000')
        Invoke-Ui @('focus', 'PropertyExpand_padding')
        Invoke-Ui @('wait-for', 'PropertyExpand_padding', '-p', 'HasKeyboardFocus', '--value', 'True', '-t', '4000')
        Key 'left'
        Invoke-Ui @('wait-for', 'PropertyEditor_padding.horizontal', '--gone', '-t', '4000')
        Key 'right'
        Invoke-Ui @('wait-for', 'PropertyEditor_padding.horizontal', '-t', '4000')
        Key-To 'right' 'InputBox' 'PropertyEditor_padding.horizontal'
        $before = (Element 'FluentTextPreview').x
        Invoke-Ui @('set-value', 'PropertyEditor_padding.horizontal', '24')
        if ((Element 'FluentTextPreview').x -le $before) { throw 'Editing Padding did not inset the live text.' }
        Wait-Value 'PropertyEditor_padding' '24 horizontal, 12 vertical'
    }
}
function Test-ValueEditors {
    Test-Scenario 'Nullable Boolean distinguishes mixed, null and false' {
        Choose 'PropertySampleSelection' 'Both cards'
        Invoke-Ui @('set-value', 'PropertyFilter', 'Approval required')
        Wait-AutomationValue 'PropertyEditor_approvalRequired' 'Multiple values'
        Choose 'PropertyEditor_approvalRequired' 'PropertyChoice_approvalRequired_0'
        Wait-AutomationValue 'PropertyEditor_approvalRequired' 'Not set'
        Invoke-Ui @('invoke', 'PropertySampleUndo')
        Wait-AutomationValue 'PropertyEditor_approvalRequired' 'Multiple values'
        Choose 'PropertySampleSelection' 'Second card'
        Wait-Value 'PropertyEditor_approvalRequired' 'False'
    }
    Test-Scenario 'A mixed decimal survives focus and a precise value can be entered and stepped' {
        Choose 'PropertySampleSelection' 'Both cards'
        Invoke-Ui @('set-value', 'PropertyFilter', 'Budget')
        Invoke-Ui @('focus', 'PropertyEditor_budget')
        Invoke-Ui @('focus', 'PropertyFilter')
        Wait-AutomationValue 'PropertyEditor_budget' 'Multiple values'
        Invoke-Ui @('invoke', 'PropertyClear_budget')
        Wait-AutomationValue 'PropertyEditor_budget' 'Not set'
        Invoke-Ui @('invoke', 'PropertySampleUndo')
        Wait-AutomationValue 'PropertyEditor_budget' 'Multiple values'
        Invoke-Ui @('set-value', 'PropertyEditor_budget', '9007199254740993')
        Invoke-Ui @('invoke', 'PropertyIncrease_budget')
        Wait-Value 'PropertyEditor_budget' '9007199254740994'
        Invoke-Ui @('invoke', 'PropertySampleUndo')
        Wait-Value 'PropertyEditor_budget' '9007199254740993'
        Invoke-Ui @('invoke', 'PropertySampleUndo')
        Wait-AutomationValue 'PropertyEditor_budget' 'Multiple values'
    }
    Test-Scenario 'Checking one flag preserves each card and one undo restores both' {
        Choose 'PropertySampleSelection' 'Both cards'
        Invoke-Ui @('set-value', 'PropertyFilter', 'Channels')
        Wait-AutomationValue 'PropertyEditor_channels' 'Multiple values'
        Invoke-Ui @('invoke', 'PropertyEditor_channels')
        Invoke-Ui @('invoke', 'PropertyFlag_channels_1')
        Key 'esc'
        Choose 'PropertySampleSelection' 'First card'
        Wait-AutomationValue 'PropertyEditor_channels' 'Web'
        Choose 'PropertySampleSelection' 'Second card'
        Wait-AutomationValue 'PropertyEditor_channels' 'Web, Print'
        Invoke-Ui @('invoke', 'PropertySampleUndo')
        Wait-AutomationValue 'PropertyEditor_channels' 'Print'
        Choose 'PropertySampleSelection' 'First card'
        Wait-AutomationValue 'PropertyEditor_channels' 'Not set'
    }
    Test-Scenario 'The native converter editor rejects invalid text and clears a mixed selection' {
        Choose 'PropertySampleSelection' 'First card'
        Invoke-Ui @('set-value', 'PropertyFilter', 'Tracking ID')
        Wait-AutomationValue 'PropertyEditor_trackingId' 'Not set'
        Invoke-Ui @('set-value', 'PropertyEditor_trackingId', 'invalid')
        Invoke-Ui @('wait-for', 'PropertyError_trackingId', '-t', '5000')
        $id = '915feeef-2271-42b3-89f0-ba7d1efc8fa5'
        Invoke-Ui @('set-value', 'PropertyEditor_trackingId', $id)
        Invoke-Ui @('wait-for', 'PropertyError_trackingId', '--gone', '-t', '5000')
        Choose 'PropertySampleSelection' 'Both cards'
        Wait-AutomationValue 'PropertyEditor_trackingId' 'Multiple values'
        Invoke-Ui @('invoke', 'PropertyClear_trackingId')
        Wait-AutomationValue 'PropertyEditor_trackingId' 'Not set'
        Invoke-Ui @('invoke', 'PropertySampleUndo')
        Choose 'PropertySampleSelection' 'First card'
        Wait-Value 'PropertyEditor_trackingId' $id
        Invoke-Ui @('invoke', 'PropertySampleUndo')
        Wait-AutomationValue 'PropertyEditor_trackingId' 'Not set'
    }
    Choose 'PropertySampleSelection' 'First card'
    Invoke-Ui @('set-value', 'PropertyFilter', '')
}
Invoke-Ui @('wait-for', 'HomeItem', '-t', '15000')
Invoke-Ui @('invoke', 'HomeItem', '--type', 'ListItem', '--action', 'select')
Invoke-Ui @('invoke', 'Property grid', '--type', 'ListItem', '--action', 'select')
Invoke-Ui @('wait-for', 'GalleryExamplePicker', '-t', '10000')
if ($KeyboardOnly) { Test-KeyboardNavigation; Write-Results; return }
if (!$EditorsOnly) { Test-FeatureSamples }
Choose 'GalleryExamplePicker' 'Comprehensive inspector'
Invoke-Ui @('wait-for', 'PropertySampleSelection', '-t', '5000')
if (!$EditorsOnly) {
    Test-Scenario 'The comprehensive sidebar changes the selection and grouping' {
        Choose 'PropertySampleSelection' 'Second card'
        Wait-Value 'PropertyPreviewTitle' 'Review the release'
        Invoke-Ui @('invoke', 'PropertySampleGrouped')
        Invoke-Ui @('wait-for', 'PropertyGroup_content', '--gone', '-t', '5000')
        Invoke-Ui @('invoke', 'PropertySampleGrouped')
        Invoke-Ui @('wait-for', 'PropertyGroup_content', '-t', '5000')
        Choose 'PropertySampleSelection' 'First card'
        Wait-Value 'PropertyPreviewTitle' 'Plan your next release'
    }
}
if ($SamplesOnly) { Write-Results; return }
if ($EditorsOnly) { Test-ValueEditors; Write-Results; return }
Test-Scenario 'Generated inspector opens and previews live Zoom' {
    Wait-Value 'PropertyPreviewTitle' 'Plan your next release'
    Invoke-Ui @('set-value', 'PropertyFilter', 'Zoom')
    Invoke-Ui @('set-value', 'PropertySampleZoom', '125')
    Invoke-Ui @('wait-for', 'PropertyReset_zoom', '-p', 'IsEnabled', '--value', 'True', '-t', '5000')
    Invoke-Ui @('invoke', 'PropertyReset_zoom')
    Wait-Value 'PropertySampleZoomValue' '100%'
}
Test-Scenario 'Dragging the custom slider produces one undo step' {
    $slider = Element 'PropertySampleZoom'
    $start = '{0},{1}' -f [int]($slider.x + $slider.width / 2),[int]($slider.y + $slider.height / 2)
    $end = '{0},{1}' -f [int]($slider.x + $slider.width * 0.75),[int]($slider.y + $slider.height / 2)
    Invoke-Ui @('drag', $start, $end)
    Invoke-Ui @('wait-for', 'PropertyReset_zoom', '-p', 'IsEnabled', '--value', 'True', '-t', '5000')
    Invoke-Ui @('invoke', 'PropertySampleUndo')
    Wait-Value 'PropertySampleZoomValue' '100%'
}
Test-Scenario 'F1 and the help button show the selected property help' {
    Invoke-Ui @('set-value', 'PropertyFilter', 'Position')
    Invoke-Ui @('focus', 'PropertyExpand_position')
    Invoke-Ui @('wait-for', 'PropertyHelp', '-p', 'Name', '--value', 'Help for Position', '-t', '5000')
    Key 'f1'
    $details = 'X and Y move the preview. Z is its depth. Editing one coordinate preserves the other coordinates on every selected card.'
    Wait-Popup 'PropertyHelpBody' $details
    Key 'esc'
    $timer = [Diagnostics.Stopwatch]::StartNew()
    do {
        $popup = & winapp ui search 'PropertyHelpBody' @scopeArgs -a $AppPid --json | ConvertFrom-Json
        if (!($popup.matches | Where-Object { $_.automationId -eq 'PropertyHelpBody' -and !$_.isOffscreen })) { break }
        Start-Sleep -Milliseconds 200
    } while ($timer.Elapsed.TotalSeconds -lt 5)
    Invoke-Ui @('invoke', 'PropertyHelp')
    Wait-Popup 'PropertyHelpBody' $details
    Key 'esc'
}
Test-Scenario 'Token search and keyboard navigation reach the matching component' {
    Key 'ctrl+f' 'PropertyExpand_position'
    Invoke-Ui @('wait-for', 'PropertyFilter', '-p', 'HasKeyboardFocus', '--value', 'True', '-t', '5000')
    Invoke-Ui @('set-value', 'PropertyFilter', 'position x')
    Wait-Value 'PropertyHeading_appearance' 'Appearance'
    Invoke-Ui @('wait-for', 'PropertyEditor_position.X', '-p', 'Name', '--value', 'Position X', '-t', '5000')
    Invoke-Ui @('wait-for', 'PropertyEditor_position.Y', '--gone', '-t', '5000')
    Key 'enter' 'PropertyFilter'
    Key 'f1'
    Wait-Popup 'PropertyHelpTitle' 'Position X'
    Key 'esc'
    Key 'esc' 'PropertyFilter'
    Invoke-Ui @('wait-for', 'PropertyEditor_title', '-t', '5000')
}
Test-Scenario 'Category expansion, selected path and independent view filters survive replacement' {
    Invoke-Ui @('set-value', 'PropertyFilter', '')
    Invoke-Ui @('invoke', 'PropertyGroup_content')
    Invoke-Ui @('wait-for', 'PropertyGroup_content', '-p', 'Name', '--value', 'Expand Content', '-t', '5000')
    Invoke-Ui @('invoke', 'PropertyExpand_position')
    Invoke-Ui @('focus', 'InputBox', '--root', 'PropertyEditor_position.X')
    Choose 'PropertySampleSelection' 'Second card'
    Invoke-Ui @('wait-for', 'PropertyGroup_content', '-p', 'Name', '--value', 'Expand Content', '-t', '5000')
    Invoke-Ui @('wait-for', 'PropertyEditor_position.X', '-t', '5000')
    Invoke-Ui @('wait-for', 'PropertyHelp', '-p', 'Name', '--value', 'Help for Position X', '-t', '5000')
    Invoke-Ui @('set-value', 'PropertyFilter', 'position y')
    Choose 'PropertySampleView' 'Layout only'
    Invoke-Ui @('set-value', 'PropertyFilter', 'Zoom')
    Choose 'PropertySampleView' 'All properties'
    Wait-Value 'PropertyFilter' 'position y'
    Choose 'PropertySampleView' 'Layout only'
    Wait-Value 'PropertyFilter' 'Zoom'
    Choose 'PropertySampleView' 'All properties'
    Invoke-Ui @('set-value', 'PropertyFilter', '')
    Invoke-Ui @('invoke', 'PropertyGroup_content')
    Invoke-Ui @('invoke', 'PropertyExpand_position')
    Choose 'PropertySampleSelection' 'First card'
}
Test-Scenario 'Switching host views restores the scroll position' {
    $expandPublishing = (Element 'PropertyGroup_publishing').name -like 'Expand *'
    try {
        if ($expandPublishing) { Invoke-Ui @('invoke', 'PropertyGroup_publishing') }
        Invoke-Ui @('scroll', 'PropertyList', '--to', 'top')
        Wait-AutomationValue 'PropertyList' '0' 'VerticalScrollPercent'
        Invoke-Ui @('scroll', 'PropertyList', '--to', 'bottom')
        Wait-AutomationValue 'PropertyList' '100' 'VerticalScrollPercent'
        Choose 'PropertySampleView' 'Layout only'
        Invoke-Ui @('wait-for', 'PropertyGroup_content', '--gone', '-t', '5000')
        Choose 'PropertySampleView' 'All properties'
        Wait-Value 'PropertyFilter' ''
        Wait-AutomationValue 'PropertyList' '100' 'VerticalScrollPercent'
    }
    finally {
        if ($expandPublishing) { Invoke-Ui @('invoke', 'PropertyGroup_publishing') }
        Invoke-Ui @('scroll', 'PropertyList', '--to', 'top')
    }
}
Test-Scenario 'External layout descriptor preserves both cards through an edit and undo' {
    Choose 'PropertySampleView' 'Layout only'
    try {
        Choose 'PropertySampleSelection' 'Both cards'
        Invoke-Ui @('set-value', 'PropertyFilter', 'position x')
        Wait-Value 'PropertyHeading_appearance' 'Layout'
        Invoke-Ui @('set-value', 'PropertyEditor_position.X', '12')
        Wait-Value 'InputBox' '12'
        Choose 'PropertySampleSelection' 'Second card'
        Invoke-Ui @('set-value', 'PropertyFilter', 'position y')
        Wait-Value 'InputBox' '2'
        Invoke-Ui @('set-value', 'PropertyFilter', 'position z')
        Wait-Value 'InputBox' '4'
        Invoke-Ui @('invoke', 'PropertySampleUndo')
        Invoke-Ui @('set-value', 'PropertyFilter', 'position x')
        Wait-Value 'InputBox' '8'
        Choose 'PropertySampleSelection' 'First card'
        Wait-Value 'InputBox' '0'
    }
    finally { Choose 'PropertySampleView' 'All properties' }
}
Test-Scenario 'Position resets to each home or the external layout origin and supports undo' {
    Choose 'PropertySampleView' 'All properties'
    Choose 'PropertySampleSelection' 'Both cards'
    try {
        Invoke-Ui @('set-value', 'PropertyFilter', 'position x')
        Invoke-Ui @('set-value', 'PropertyEditor_position.X', '12')
        Invoke-Ui @('invoke', 'PropertyReset_position')
        Invoke-Ui @('wait-for', 'PropertyReset_position', '-p', 'IsEnabled', '--value', 'False', '-t', '5000')
        Choose 'PropertySampleSelection' 'First card'
        Wait-Value 'InputBox' '0'
        Choose 'PropertySampleSelection' 'Second card'
        Wait-Value 'InputBox' '8'
        Invoke-Ui @('invoke', 'PropertySampleUndo')
        Wait-Value 'InputBox' '12'
        Invoke-Ui @('invoke', 'PropertySampleUndo')
        Wait-Value 'InputBox' '8'
        Choose 'PropertySampleView' 'Layout only'
        Invoke-Ui @('set-value', 'PropertyFilter', 'position y')
        Wait-Value 'InputBox' '2'
        Invoke-Ui @('invoke', 'PropertyReset_position')
        Wait-Value 'InputBox' '0'
        Invoke-Ui @('invoke', 'PropertySampleUndo')
        Wait-Value 'InputBox' '2'
    }
    finally {
        Choose 'PropertySampleView' 'All properties'
        Choose 'PropertySampleSelection' 'First card'
        Invoke-Ui @('set-value', 'PropertyFilter', '')
    }
}
Test-Scenario 'Nested author branches connect visible rows and undo a shared email edit' {
    Choose 'PropertySampleView' 'All properties'
    Choose 'PropertySampleSelection' 'First card'
    Invoke-Ui @('set-value', 'PropertyFilter', '')
    if ((Element 'PropertyGroup_content').name -eq 'Expand Content') { Invoke-Ui @('invoke', 'PropertyGroup_content') }
    if ((Element 'PropertyExpand_author').name -eq 'Expand Author') { Invoke-Ui @('invoke', 'PropertyExpand_author') }
    if ((Element 'PropertyExpand_author.contact').name -eq 'Expand Author Contact') { Invoke-Ui @('invoke', 'PropertyExpand_author.contact') }
    Wait-Value 'PropertyEditor_author.contact.email' 'alex@example.com'
    if ((Element 'PropertyLabel_author.contact.email').isOffscreen) { Invoke-Ui @('scroll', 'PropertyList', '--direction', 'down') }
    Invoke-Ui @('wait-for', 'PropertyLabel_author.contact.email', '-p', 'IsOffscreen', '--value', 'False', '-t', '5000')
    $authorX = (Element 'PropertyExpandLabel_author').x
    $contactX = (Element 'PropertyExpandLabel_author.contact').x
    $emailX = (Element 'PropertyLabel_author.contact.email').x
    if ($authorX -ge $contactX -or $contactX -ge $emailX) { throw 'Author, Contact and Email should each be indented one level.' }
    $list = Element 'PropertyList'
    $author = Element 'PropertyExpand_author'
    $contact = Element 'PropertyExpand_author.contact'
    $name = Element 'PropertyLabel_author.name'
    $email = Element 'PropertyLabel_author.contact.email'
    $capture = Join-Path ([IO.Path]::GetTempPath()) ("author-branches-" + [Guid]::NewGuid() + ".png")
    $bitmap = $null
    try {
        Invoke-Ui @('screenshot', 'PropertyList', '-o', $capture)
        Add-Type -AssemblyName System.Drawing
        $bitmap = [Drawing.Bitmap]::new($capture)
        $scale = $bitmap.Width / [double]$list.width
        function HasRail([double]$screenX, [double]$screenY) {
            $x = [int](($screenX - $list.x) * $scale)
            $y = [int](($screenY - $list.y) * $scale)
            $background = $bitmap.GetPixel($x - 5, $y)
            foreach ($offset in -2..2) {
                $pixel = $bitmap.GetPixel($x + $offset, $y)
                if ([Math]::Abs([int]$pixel.R - $background.R) + [Math]::Abs([int]$pixel.G - $background.G) +
                    [Math]::Abs([int]$pixel.B - $background.B) -gt 15) { return $true }
            }
            return $false
        }
        $authorRail = ($author.x + $authorX) / 2
        $contactRail = ($contact.x + $contactX) / 2
        $beforeName = ($author.y + $author.height + $name.y) / 2
        $beforeContact = ($name.y + $name.height + $contact.y) / 2
        $beforeEmail = ($contact.y + $contact.height + $email.y) / 2
        if (!(HasRail $authorRail $beforeName) -or !(HasRail $authorRail $beforeContact) -or
            (HasRail $authorRail $beforeEmail) -or !(HasRail $contactRail $beforeEmail)) {
            throw 'The branch strokes must connect each parent to its children and stop at the last sibling.'
        }
    }
    finally {
        if ($bitmap) { $bitmap.Dispose() }
        [IO.File]::Delete($capture)
    }
    Choose 'PropertySampleSelection' 'Both cards'
    $beforeFirst = (Element 'PropertyPreviewDetails').name
    $beforeSecond = (Element 'PropertySecondPreview').name
    if (!$beforeFirst.Contains('alex@example.com') -or !$beforeSecond.Contains('sam@example.com')) { throw 'Expected both original addresses in the preview.' }
    Invoke-Ui @('set-value', 'PropertyEditor_author.contact.email', 'team@example.com')
    Wait-Value 'PropertyPreviewDetails' ($beforeFirst.Replace('alex@example.com', 'team@example.com'))
    Wait-Value 'PropertySecondPreview' ($beforeSecond.Replace('sam@example.com', 'team@example.com'))
    Invoke-Ui @('invoke', 'PropertySampleUndo')
    Wait-Value 'PropertyPreviewDetails' $beforeFirst
    Wait-Value 'PropertySecondPreview' $beforeSecond
    Choose 'PropertySampleSelection' 'First card'
    Invoke-Ui @('invoke', 'PropertyExpand_author.contact')
    Invoke-Ui @('invoke', 'PropertyExpand_author')
    Invoke-Ui @('set-value', 'PropertyFilter', 'author.contact.email')
    Wait-Value 'PropertyEditor_author.contact.email' 'alex@example.com'
    Wait-Value 'PropertyLabel_author.contact.email' 'Author > Contact > Email'
    Invoke-Ui @('set-value', 'PropertyFilter', '')
    Invoke-Ui @('wait-for', 'PropertyEditor_author.contact.email', '--gone', '-t', '5000')
}
Test-Scenario 'Deferred text cancels, commits on Enter, and commits on focus loss' {
    Invoke-Ui @('set-value', 'PropertyFilter', 'Title')
    Invoke-Ui @('invoke', 'PropertySampleOptions')
    Invoke-Ui @('invoke', 'PropertySampleCommitMode')
    Invoke-Ui @('focus', 'PropertyEditor_title')
    Invoke-Ui @('set-value', 'PropertyEditor_title', 'Draft title')
    Wait-Value 'PropertyPreviewTitle' 'Plan your next release'
    Key 'esc' 'PropertyEditor_title'
    Wait-Value 'PropertyEditor_title' 'Plan your next release'
    Invoke-Ui @('set-value', 'PropertyEditor_title', 'Committed title')
    Key 'enter' 'PropertyEditor_title'
    Wait-Value 'PropertyPreviewTitle' 'Committed title'
    Invoke-Ui @('set-value', 'PropertyEditor_title', 'Focus loss')
    Invoke-Ui @('focus', 'PropertyFilter')
    Wait-Value 'PropertyPreviewTitle' 'Focus loss'
    Invoke-Ui @('invoke', 'PropertyReset_title')
    Invoke-Ui @('invoke', 'PropertySampleOptions')
    Invoke-Ui @('invoke', 'PropertySampleCommitMode')
}
Test-Scenario 'Column resizing and compact density change the actual layout' {
    Invoke-Ui @('set-value', 'PropertyFilter', '')
    $normal = Element 'PropertyEditor_title'
    $gap = (Element 'PropertyEditor_priority').y - $normal.y
    Key 'right' 'PropertyColumnDivider'
    if ((Element 'PropertyEditor_title').x -le $normal.x) { throw 'The keyboard divider did not move the editor.' }
    Key 'left' 'PropertyColumnDivider'
    Invoke-Ui @('invoke', 'PropertySampleOptions')
    Invoke-Ui @('invoke', 'PropertySampleCompact')
    if (((Element 'PropertyEditor_priority').y - (Element 'PropertyEditor_title').y) -ge $gap) { throw 'Compact mode did not reduce row spacing.' }
    Invoke-Ui @('invoke', 'PropertySampleOptions')
    Invoke-Ui @('invoke', 'PropertySampleCompact')
}
Test-Scenario 'Zoom and Position are peers and only coordinates are indented' {
    Choose 'PropertySampleView' 'Layout only'
    try {
        Invoke-Ui @('set-value', 'PropertyFilter', '')
        if ((Element 'PropertyExpand_position').name -eq 'Collapse Position') { Invoke-Ui @('invoke', 'PropertyExpand_position') }
        Invoke-Ui @('scroll', 'PageScroll', '--to', 'bottom')
        Invoke-Ui @('click', 'PropertyExpandLabel_position')
        Invoke-Ui @('wait-for', 'PropertyEditor_position.X', '-t', '5000')
        Invoke-Ui @('scroll', 'PageScroll', '--to', 'bottom')
        Invoke-Ui @('wait-for', 'PropertyLabel_position.Z', '-p', 'IsOffscreen', '--value', 'False', '-t', '5000')
        $zoom = Element 'PropertyLabel_zoom'
        $position = Element 'PropertyExpandLabel_position'
        if ([Math]::Abs($zoom.x - $position.x) -gt 1) { throw 'Zoom and Position labels start in different columns.' }
        $childX = (Element 'PropertyLabel_position.X').x
        $valueX = (Element 'PropertyEditor_position').x
        if ($childX -le $position.x) { throw 'The child label is not indented from Position.' }
        foreach ($axis in 'X', 'Y', 'Z') {
            $labelX = (Element "PropertyLabel_position.$axis").x
            if ([Math]::Abs($labelX - $childX) -gt 1) { throw "$axis starts at $labelX, expected $childX." }
            if ([Math]::Abs((Element "PropertyEditor_position.$axis").x - $valueX) -gt 1) { throw "$axis left the shared value column." }
        }
        Key 'space' 'PropertyExpand_position'
        Invoke-Ui @('wait-for', 'PropertyEditor_position.X', '--gone', '-t', '5000')
        Key 'enter' 'PropertyGroup_appearance'
        Invoke-Ui @('wait-for', 'PropertyExpand_position', '--gone', '-t', '5000')
        Key 'space' 'PropertyGroup_appearance'
        Invoke-Ui @('wait-for', 'PropertyExpand_position', '-p', 'Name', '--value', 'Expand Position', '-t', '5000')
    }
    finally { Choose 'PropertySampleView' 'All properties' }
}
Test-Scenario 'The sample shows its embedded source' {
    Invoke-Ui @('invoke', 'PropertySampleCode')
    try { Wait-Popup 'PropertySampleSourceText' 'Sample source' }
    finally { Invoke-Ui @('invoke', 'CloseButton', '--type', 'Button') }
    Invoke-Ui @('wait-for', 'PropertySampleSourceText', '--gone', '-t', '5000')
}
Test-Scenario 'Hiding the description pane returns space to the list and preserves F1 help' {
    Invoke-Ui @('set-value', 'PropertyFilter', '')
    Invoke-Ui @('scroll', 'PageScroll', '--to', 'bottom')
    Invoke-Ui @('scroll', 'PropertyList', '--to', 'top')
    Invoke-Ui @('focus', 'PropertyEditor_title')
    Invoke-Ui @('wait-for', 'PropertyHelp', '-p', 'Name', '--value', 'Help for Title', '-t', '5000')
    $listHeight = (Element 'PropertyList').height
    Invoke-Ui @('invoke', 'PropertySampleOptions')
    Invoke-Ui @('invoke', 'PropertySampleDescriptionPane')
    try {
        Invoke-Ui @('wait-for', 'PropertyHelp', '--gone', '-t', '5000')
        if ((Element 'PropertyList').height -le $listHeight) { throw 'Hiding the pane did not increase the list height.' }
        Invoke-Ui @('set-value', 'PropertyFilter', 'Title')
        Invoke-Ui @('focus', 'PropertyEditor_title')
        Invoke-Ui @('wait-for', 'PropertyHelp', '--gone', '-t', '5000')
        Key 'f1'
        Wait-Popup 'PropertyHelpDescription' 'The heading shown in the card preview.'
        Key 'esc'
    }
    finally {
        Invoke-Ui @('invoke', 'PropertySampleOptions')
        Invoke-Ui @('invoke', 'PropertySampleDescriptionPane')
    }
    Invoke-Ui @('wait-for', 'PropertyHelp', '-p', 'Name', '--value', 'Help for Title', '-t', '5000')
    Invoke-Ui @('set-value', 'PropertyFilter', '')
    Invoke-Ui @('focus', 'PropertyEditor_priority')
    Invoke-Ui @('wait-for', 'PropertyHelp', '--gone', '-t', '5000')
}
Test-ValueEditors
Test-KeyboardNavigation
Write-Results
