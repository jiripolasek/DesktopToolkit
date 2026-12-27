#requires -Version 7.4
[CmdletBinding()]
param([string]$SourceRoot = (Split-Path -Parent $PSScriptRoot))

$ErrorActionPreference = 'Stop'
$issues = [Collections.Generic.List[string]]::new()
$parts = 0
$resources = 0

# Some packages contain several controls or share a resource family.
$families = @{
    Charts = '(?:CartesianChart|HierarchyChart|Chart)'
    DateTime = 'CalendarDateRangePicker'
    Dialogs = '(?:Compact)?Dialog'
    HexEditor = '(?:Default|Plain)?HexEditor'
    KeyVisual = '(?:Capture|Default|Subtle|Accent|Small|Large|TextOnly)?KeyVisual'
    Markdown = '(?:Markdown|(?:Form|Workspace)MarkdownEditor)'
    Notifications = '(?:Default|Fluent2|AccentRail|Compact|Native|Minimal|Acrylic)?Notification'
    SearchableFlyouts = 'Searchable(?:Flyout|Menu)'
    Styles = '(?:PillSearchBox|StoreNavigationView)'
    'Markdown.Mermaid' = 'MarkdownMermaid'
}
# Keys that override a WinUI resource must retain the platform spelling.
$platform = @(
    'CalendarViewWeekDayPadding', 'ContentDialogTopOverlay', 'ContentDialogMinHeight', 'ContentDialogPadding',
    'InfoBarInformationalSeverityIconBackground', 'SubtleButtonBackgroundPointerOver', 'SubtleButtonBorderBrushPointerOver',
    'TextControlBackgroundFocused', 'TextControlBackgroundPointerOver', 'TextControlBorderBrushFocused',
    'TextControlBorderBrushPointerOver', 'TextControlBorderThemeThicknessFocused', 'TextControlBackground'
)
$suffixes = @{
    Style = 'Style'
    ControlTemplate = 'Template'
    DataTemplate = 'Template'
    SolidColorBrush = 'Brush'
    LinearGradientBrush = 'Brush'
    Color = 'Color'
}
# Only the inheritance paths used by toolkit templates are needed here.
$baseTypes = @{
    BreadcrumbMenuButton = 'Button'
    Button = 'ButtonBase'
    HyperlinkButton = 'ButtonBase'
    ToggleButton = 'ButtonBase'
    RepeatButton = 'ButtonBase'
    NotificationInfoBar = 'InfoBar'
    Grid = 'Panel'
    StackPanel = 'Panel'
    Canvas = 'Panel'
    Panel = 'FrameworkElement'
    Rectangle = 'FrameworkElement'
    Border = 'FrameworkElement'
    FrameworkElement = 'UIElement'
    DropDownButton = 'Button'
    RadioButton = 'ToggleButton'
    CheckBox = 'ToggleButton'
    Path = 'SelectionPath'
}
function Test-PartType([string]$Actual, [string]$Expected) {
    while ($Actual) {
        if ($Actual -ceq $Expected) { return $true }
        $Actual = $baseTypes[$Actual]
    }
    return $false
}

function Test-ThemeDictionaries($Group, $File) {
    $themes = @{}
    foreach ($dictionary in $Group.SelectNodes('*')) {
        $theme = $dictionary.GetAttribute('x:Key')
        $keys = @($dictionary.SelectNodes('*') | ForEach-Object { $_.GetAttribute('x:Key') } | Sort-Object -CaseSensitive)
        if ($theme -cnotin 'Light', 'Dark', 'HighContrast' -or $themes.ContainsKey($theme)) {
            $issues.Add("$File has unexpected or duplicate theme '$theme'.")
        }
        # A scoped platform override can deliberately fall back to WinUI in other themes.
        $themes[$theme] = ($keys | Where-Object { $_ -cnotin $platform }) -join ','
    }
    if ($themes.Count -ne 3 -or $themes.Light -cne $themes.Dark -or $themes.Light -cne $themes.HighContrast) {
        $issues.Add("$File must define the same keys in Light, Dark and HighContrast.")
    }
}

function Test-ResourceKey($Node, $Family, $File) {
    $key = $Node.GetAttribute('x:Key')
    if ($key -cin $platform) { return }
    if ($key -cnotmatch "^($Family)[A-Za-z0-9]*$") {
        $issues.Add("$File resource '$key' needs a component prefix.")
    }
    $suffix = $suffixes[$Node.LocalName]
    # TextControlSelectionHighlightColor is a WinUI brush despite its name.
    if ($Node.GetAttribute('ResourceKey') -ceq 'TextControlSelectionHighlightColor') {
        $suffix = 'Brush'
    } elseif ($Node.LocalName -eq 'StaticResource' -and $Node.GetAttribute('ResourceKey') -cmatch '(Brush|Color)$') {
        $suffix = $Matches[1]
    }
    if ($suffix -and !$key.EndsWith($suffix, [StringComparison]::Ordinal)) {
        $issues.Add("$File resource '$key' needs the suffix '$suffix'.")
    }
    $target = $Node.GetAttribute('TargetType').Split(':')[-1]
    if ($target -in 'Dialog', 'HexEditor', 'KeyVisual', 'MarkdownEditor', 'NotificationCard', 'NotificationHost' -and
        !$key.EndsWith("$target$suffix", [StringComparison]::Ordinal)) {
        $issues.Add("$File resource '$key' must put the variant before '$target$suffix'.")
    }
}

function Resolve-PartName([string]$Expression, $Constants) {
    $value = $Expression.Trim()
    if ($value -cmatch '^"(\w+)"$') { return $Matches[1] }
    if ($value -cmatch '^nameof\((?:this\.)?(\w+)\)$') { return "PART_$($Matches[1])" }
    return $Constants[$value]
}

# Match the repository's typed as/is lookups across partials, including HexEditor's FindPart helper.
$declaration = '\[TemplatePart\(\s*Name\s*=\s*([^,]+),\s*Type\s*=\s*typeof\((\w+)\)\s*\)\]'
$lookup = '\b(GetTemplateChild|FindPart)\((nameof\((?:this\.)?\w+\)|[^()]+)\)\s+(?:as|is(?:\s+not)?)\s+(\w+)'
$nativeParts = 'Dialog.Container', 'Dialog.LayoutRoot', 'Dialog.Title', 'Dialog.Content', 'Dialog.CommandSpace', 'Dialog.BackgroundElement',
    'Dialog.ContentScrollViewer', 'Dialog.PrimaryButton', 'Dialog.SecondaryButton', 'Dialog.CloseButton', 'DialogPresenter.BackgroundElement',
    'ColumnListView.ScrollViewer', 'NotificationInfoBar.CloseButton'
$alternativeParts = 'CalendarDateRangePicker.PART_StartDate', 'CalendarDateRangePicker.PART_EndDate'

function Get-ComponentFiles([string]$Path) {
    foreach ($item in Get-ChildItem -LiteralPath $Path) {
        if ($item.PSIsContainer) {
            if ($item.Name -notin 'bin', 'obj', 'ThirdParty') { Get-ComponentFiles $item.FullName }
        } elseif ($item.Extension -in '.cs', '.xaml') { $item }
    }
}

foreach ($component in Get-ChildItem (Join-Path $SourceRoot 'components') -Directory) {
    $src = Join-Path $component.FullName 'src'
    if (!(Test-Path -LiteralPath $src)) { continue }
    $family = $families[$component.Name] ?? [regex]::Escape($component.Name)
    $files = Get-ComponentFiles $src
    $defined = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
    $references = [hashtable]::new([StringComparer]::Ordinal)
    $declared = [hashtable]::new([StringComparer]::Ordinal)
    $used = [hashtable]::new([StringComparer]::Ordinal)
    $templates = [hashtable]::new([StringComparer]::Ordinal)
    $basedOn = [hashtable]::new([StringComparer]::Ordinal)
    $constants = [hashtable]::new([StringComparer]::Ordinal)
    $namedElements = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
    $nestedNames = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
    $sources = [hashtable]::new([StringComparer]::Ordinal)
    foreach ($file in $files) {
        $text = [IO.File]::ReadAllText($file.FullName)
        if ($file.Extension -eq '.cs') {
            foreach ($match in [regex]::Matches($text, '(?:Resources|resources|styles|_presentationResources|this)\["(\w+)"\]')) {
                $key = $match.Groups[1].Value
                if ($key -cmatch "^($family)") { $references[$key] = $file.Name }
            }
            # Data templates and adapted native controls have separate namescopes.
            foreach ($match in [regex]::Matches($text, '\b(?:FindName\(|(?:Find(?:OrDefault)?|FindEditorPart<\w+>)\(\w+(?:\.\w+)?,\s*)"([\w]+)"')) {
                $name = $match.Groups[1].Value
                if ("$($file.BaseName).$name" -cin $nativeParts) { continue }
                if ($name -cin 'SuggestionsList', 'SuggestionsContainer', 'DeleteButton', 'MenuFlyoutPresenterScrollViewer', 'PART_TitleText') { continue }
                if ($name -cnotmatch '^PART_[A-Z][A-Za-z0-9]*$') { $issues.Add("$($file.Name) lookup '$name' needs a PART_ name.") }
                [void]$nestedNames.Add($name)
            }
            if ($text -notmatch 'TemplatePart|GetTemplateChild|\bFindPart\(|const string \w+ = "PART_') { continue }
            $control = $file.Name.Split('.')[0]
            $sources[$control] += "`n$text"
            foreach ($constant in [regex]::Matches($text, 'const string (\w+)\s*=\s*"(PART_\w+)"')) {
                $constants["$control.$($constant.Groups[1].Value)"] = $constant.Groups[2].Value
            }
            continue
        }
        foreach ($reference in [regex]::Matches($text, '(?:\{(?:Static|Theme)Resource |ResourceKey=")(\w+)')) {
            $key = $reference.Groups[1].Value
            if ($key -cmatch "^($family)") { $references[$key] = $file.Name }
        }
        $xml = [xml]$text
        $label = "$($component.Name)/$($file.Name)"
        foreach ($node in $xml.SelectNodes("//*[@*[name()='x:Name']]")) {
            [void]$namedElements.Add($node.GetAttribute('x:Name'))
        }
        foreach ($group in $xml.SelectNodes("//*[local-name()='ResourceDictionary.ThemeDictionaries']")) {
            Test-ThemeDictionaries $group $label
        }
        foreach ($node in $xml.SelectNodes("//*[@*[name()='x:Key'] and not(local-name()='ResourceDictionary')]")) {
            Test-ResourceKey $node $family $label
            [void]$defined.Add($node.GetAttribute('x:Key'))
            $resources++
        }
        foreach ($style in $xml.SelectNodes("//*[local-name()='Style' and @BasedOn]")) {
            if ($style.GetAttribute('BasedOn') -cmatch '^\{StaticResource (\w+)\}$') {
                $basedOn[$style.GetAttribute('TargetType').Split(':')[-1]] = $Matches[1]
            }
        }
        foreach ($template in $xml.SelectNodes("//*[local-name()='ControlTemplate']")) {
            $owner = $template.GetAttribute('TargetType').Split(':')[-1]
            if ($owner -eq 'Control') {
                $style = $template.SelectSingleNode("ancestor::*[local-name()='Style'][1]")
                if ($style) { $owner = $style.GetAttribute('x:Key') }
            }
            foreach ($child in $template.SelectNodes(".//*[@*[name()='x:Name']]")) {
                $name = $child.GetAttribute('x:Name')
                $templates["$owner.$name"] += @($child.LocalName)
            }
        }
    }

    foreach ($name in $nestedNames) {
        if (!$namedElements.Contains($name)) { $issues.Add("$($component.Name) is missing XAML element '$name'.") }
    }
    foreach ($key in $references.Keys) {
        if (!$defined.Contains($key)) { $issues.Add("$($references[$key]) references undefined resource '$key'.") }
    }
    foreach ($control in $sources.Keys) {
        $source = $sources[$control]
        $names = $constants.Clone()
        foreach ($key in $constants.Keys) {
            if ($key.StartsWith("$control.")) { $names[$key.Split('.')[1]] = $constants[$key] }
        }
        foreach ($match in [regex]::Matches($source, $declaration)) {
            $name = Resolve-PartName $match.Groups[1].Value $names
            $id = "$control.$name"
            if ($name -cnotmatch '^PART_[A-Z][A-Za-z0-9]*$' -or $declared.ContainsKey($id)) {
                $issues.Add("$id is an invalid or duplicate template part.")
            }
            $type = $match.Groups[2].Value
            if ($type -ceq 'Button' -and $control -notin 'BreadcrumbsBar', 'BreadcrumbSegment') {
                $issues.Add("$id should use ButtonBase for click handling or document its Button dependency.")
            }
            $declared[$id] = $type
            $parts++
        }
        $untyped = [regex]::Replace($source, $lookup, '')
        if ($control -eq 'HexEditor') {
            # FindPart adds the prefix. GetTemplatePart is a diagnostic accessor.
            $untyped = $untyped.Replace('GetTemplateChild("PART_" + name)', '').Replace('GetTemplateChild(name)', '')
        }
        if ($untyped -cmatch '\bGetTemplateChild\s*\(') {
            $issues.Add("$control has an unrecognized template lookup. Use a typed as/is lookup.")
        }
        foreach ($match in [regex]::Matches($source, $lookup)) {
            $expression = $match.Groups[2].Value
            $name = Resolve-PartName $expression $names
            if ($match.Groups[1].Value -eq 'FindPart' -and $expression.StartsWith('"')) { $name = "PART_$name" }
            $id = "$control.$name"
            if ($id -cin $nativeParts) { continue }
            $type = $match.Groups[3].Value
            if ($declared[$id] -cne $type -or $name -cnotmatch '^PART_[A-Z]') {
                $issues.Add("$id lookup '$expression' as $type must match its TemplatePart declaration.")
            }
            $used[$id] = $true
        }
    }
    # The app can replace the preset combo box header after template application.
    if ($sources['CalendarDateRangePicker'] -cmatch 'Header is (\w+) \{ Name: "(PART_\w+)" \}') {
        $id = "CalendarDateRangePicker.$($Matches[2])"
        if ($declared[$id] -cne $Matches[1]) { $issues.Add("$id must match the combo box header type.") }
        $used[$id] = $true
    }
    foreach ($id in $declared.Keys) {
        $control, $name = $id.Split('.')
        if (!$used[$id]) {
            $issues.Add("$id has no typed lookup.")
        }
        $actual = $templates[$id] ?? $templates["$($basedOn[$control]).$name"]
        if (!$actual -and $id -cnotin $alternativeParts) { $issues.Add("$id is missing from its XAML template.") }
        foreach ($type in $actual) {
            if (!(Test-PartType $type $declared[$id])) {
                $issues.Add("$id requires $($declared[$id]), found $type in XAML.")
            }
        }
    }
}
if ($issues.Count) { throw ($issues -join [Environment]::NewLine) }
if (!$parts -or !$resources) { throw 'No component styling contracts found.' }
Write-Host "Checked $parts template parts and $resources resource declarations."
