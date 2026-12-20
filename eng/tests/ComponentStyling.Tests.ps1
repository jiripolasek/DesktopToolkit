#requires -Version 7.4
$ErrorActionPreference = 'Stop'
$check = Join-Path $PSScriptRoot '../Test-ComponentStyling.ps1'
& $check

$folder = [IO.Directory]::CreateTempSubdirectory('toolkit-styling-')
try {
    $src = $folder.CreateSubdirectory('components/Sample/src').FullName
    $control = @'
[TemplatePart(Name = "PART_Action", Type = typeof(ButtonBase))]
public partial class Sample { }
'@
    $lookup = 'this.GetTemplateChild("PART_Action") as ButtonBase;'
    $template = @'
<ResourceDictionary xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
    <ResourceDictionary.ThemeDictionaries>
        <ResourceDictionary x:Key="Light"><SolidColorBrush x:Key="SampleFillBrush" /></ResourceDictionary>
        <ResourceDictionary x:Key="Dark"><SolidColorBrush x:Key="SampleFillBrush" /></ResourceDictionary>
        <ResourceDictionary x:Key="HighContrast"><SolidColorBrush x:Key="SampleFillBrush" /></ResourceDictionary>
    </ResourceDictionary.ThemeDictionaries>
    <ControlTemplate TargetType="local:Sample">
        <HyperlinkButton x:Name="PART_Action" Background="{ThemeResource SampleFillBrush}" />
    </ControlTemplate>
</ResourceDictionary>
'@
    function Test-Fixture($Markup = $template, $Code = $lookup, $Metadata = $control, $Expected = $null) {
        Set-Content -LiteralPath (Join-Path $src 'Sample.cs') -Value $Metadata
        Set-Content -LiteralPath (Join-Path $src 'Sample.Template.cs') -Value $Code
        Set-Content -LiteralPath (Join-Path $src 'Generic.xaml') -Value $Markup
        try { & $check -SourceRoot $folder.FullName } catch {
            if ($Expected -and $_.Exception.Message.Contains($Expected)) { return }
            throw
        }
        if ($Expected) { throw "Expected a styling error containing '$Expected'." }
    }

    Test-Fixture
    Test-Fixture -Code 'FindPart(nameof(Action)) as ButtonBase;'
    Test-Fixture -Code 'FindPart(nameof(this.Action)) as ButtonBase;'
    Test-Fixture -Code 'FindPart(nameof(this.Other)) as ButtonBase;' -Expected 'TemplatePart declaration'
    Test-Fixture -Code 'FindPart(nameof(this.Action)) as Button;' -Expected 'as Button must match'
    Test-Fixture -Code 'this.GetTemplateChild("PART_Action");' -Expected 'unrecognized template lookup'
    Test-Fixture -Code ($lookup.Replace('Action', 'ACTION')) -Expected 'TemplatePart declaration'
    Test-Fixture -Code ($lookup.Replace('ButtonBase', 'Button')) -Metadata ($control.Replace('ButtonBase', 'Button')) -Expected 'should use ButtonBase'
    Test-Fixture -Metadata '' -Expected 'TemplatePart declaration'
    Test-Fixture -Code ($lookup.Replace('ButtonBase', 'Button')) -Expected 'as Button must match'
    Test-Fixture -Metadata ($control.Replace('PART_', '')) -Expected 'invalid or duplicate template part'
    Test-Fixture -Markup ($template.Replace('HyperlinkButton', 'Grid')) -Expected 'requires ButtonBase'
    Test-Fixture -Markup ($template.Replace('PART_Action', 'PART_ACTION')) -Expected 'missing from its XAML'
    Test-Fixture -Markup ($template.Replace('PART_Action', 'PART_Other')) -Expected 'missing from its XAML'
    Test-Fixture -Markup ($template.Replace('SampleFillBrush', 'FillBrush')) -Expected 'component prefix'
    Test-Fixture -Markup ($template.Replace('SampleFillBrush', 'SampleFill')) -Expected "suffix 'Brush'"
    Test-Fixture -Markup ($template.Replace('HighContrast', 'Default')) -Expected 'unexpected or duplicate theme'
    Test-Fixture -Markup ($template.Replace('ThemeResource SampleFillBrush', 'ThemeResource SampleMissingBrush')) -Expected 'undefined resource'
    Test-Fixture -Markup ($template.Replace('HighContrast"><SolidColorBrush x:Key="SampleFillBrush', 'HighContrast"><SolidColorBrush x:Key="SampleOtherBrush')) -Expected 'same keys'
} finally {
    $folder.Delete($true)
}
