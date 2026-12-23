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
        var body = (double)controls["BodyTextBlockFontSize"];
        var defaults = new ResourceDictionary
        {
            ["BodyFontSize"] = body,
            ["Heading1Scale"] = (double)controls["TitleTextBlockFontSize"] / body,
            ["Heading2Scale"] = (double)controls["SubtitleTextBlockFontSize"] / body,
            ["Heading3Scale"] = 16d / body,
            ["Heading4Scale"] = 1d,
            ["Heading5Scale"] = 1d,
            ["Heading6Scale"] = (double)controls["CaptionTextBlockFontSize"] / body,
            ["HeadingSpacing"] = 16d,
            ["HeadingSpacingAfter"] = 4d,
            ["HeadingRuleThickness"] = 0d,
            ["ParagraphSpacing"] = 8d,
            ["BodyLineHeight"] = 20d / body,
            ["ListBulletIndent"] = 0d,
            ["ListBulletSpacing"] = 6d,
            ["QuoteRailWidth"] = 2d,
            ["QuoteInset"] = 12d,
            ["ThematicBreakThickness"] = 1d,
            ["TableCellPadding"] = new Thickness(12, 6, 12, 6),
            ["CodePadding"] = new Thickness(12),
            ["CodeCornerRadius"] = ReadCornerRadius(light["OverlayCornerRadius"]).TopLeft,
            ["InlineCodePadding"] = new Thickness(4, 1, 4, 1),
            ["InlineCodeCornerRadius"] = ReadCornerRadius(light["ControlCornerRadius"]),
        };
        defaults.ThemeDictionaries["Light"] = Palette(light);
        defaults.ThemeDictionaries["Dark"] = Palette(dark);
        this.MergedDictionaries.Add(defaults);
    }

    private static CornerRadius ReadCornerRadius(object value)
    {
        if (value is CornerRadius radius)
        {
            return radius;
        }

        // Native AOT can return a boxed XAML value. Let WinUI read it through a typed property.
        var border = new Border();
        border.SetValue(Border.CornerRadiusProperty, value);
        return border.CornerRadius;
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
