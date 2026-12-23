// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>Provides WinUI typography, spacing and colors for Markdown editor or viewer render resources.</summary>
public sealed partial class FluentMarkdownResources : ResourceDictionary
{
    /// <summary>Creates a Fluent preset. Add local resources to override individual values.</summary>
    [WinRT.DynamicWindowsRuntimeCast(typeof(ResourceDictionary))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(XamlControlsResources))]
    public FluentMarkdownResources()
    {
        var controls = Application.Current.Resources.MergedDictionaries.OfType<XamlControlsResources>().FirstOrDefault()
                       ?? new XamlControlsResources();
        var light = (ResourceDictionary)controls.ThemeDictionaries["Light"];
        var dark = (ResourceDictionary)controls.ThemeDictionaries["Default"];
        var defaults = new ResourceDictionary
        {
            ["Heading1Scale"] = 1.75d,
            ["Heading2Scale"] = 1.25d,
            ["Heading3Scale"] = 1d,
            ["Heading4Scale"] = .875d,
            ["Heading5Scale"] = .875d,
            ["Heading6Scale"] = .75d,
            ["HeadingSpacing"] = 16d,
            ["HeadingSpacingAfter"] = 4d,
            ["HeadingRuleThickness"] = 0d,
            ["ParagraphSpacing"] = 8d,
            ["BodyLineHeight"] = 1.375d,
            ["ListBulletIndent"] = 0d,
            ["ListBulletSpacing"] = 6d,
            ["QuoteRailWidth"] = 2d,
            ["QuoteInset"] = 12d,
            ["ThematicBreakThickness"] = 1d,
            ["TableCellPadding"] = new Thickness(12, 6, 12, 6),
            ["CodePadding"] = new Thickness(12),
            ["CodeCornerRadius"] = ((CornerRadius)light["OverlayCornerRadius"]).TopLeft,
            ["InlineCodePadding"] = new Thickness(4, 1, 4, 1),
            ["InlineCodeCornerRadius"] = light["ControlCornerRadius"],
        };
        defaults.ThemeDictionaries["Light"] = Palette(light);
        defaults.ThemeDictionaries["Dark"] = Palette(dark);
        this.MergedDictionaries.Add(defaults);
    }

    private static ResourceDictionary Palette(ResourceDictionary theme)
    {
        // A shared WinUI brush can resolve its color against the app's theme instead of this control's theme.
        SolidColorBrush Brush(string key) => new((Color)theme[key]);

        return new()
        {
            ["LinkForeground"] = theme["AccentTextFillColorPrimaryBrush"],
            ["LinkHoverForeground"] = theme["AccentTextFillColorSecondaryBrush"],
            ["CodeBlockBackground"] = Brush("SubtleFillColorSecondary"),
            ["InlineCodeBackground"] = Brush("ControlAltFillColorTertiary"),
            ["QuoteForeground"] = Brush("TextFillColorSecondary"),
            ["QuoteBorderBrush"] = theme["AccentFillColorDefaultBrush"],
            ["TableBorderBrush"] = Brush("DividerStrokeColorDefault"),
            ["TableAlternateRowBackground"] = Brush("SubtleFillColorSecondary"),
            ["ThematicBreakBrush"] = Brush("DividerStrokeColorDefault"),
            ["TipForeground"] = Brush("SystemFillColorSuccess"),
            ["WarningForeground"] = Brush("SystemFillColorCaution"),
            ["CautionForeground"] = Brush("SystemFillColorCritical"),
        };
    }
}
