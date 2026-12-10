// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System;
using System.IO;
using System.Linq;
using Microsoft.Graphics.Canvas.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownPad;

public sealed partial class MarkdownPadWindow
{
    private static string[]? _fontFamilies;

    [WinRT.DynamicWindowsRuntimeCast(typeof(Brush))]
    private async void SettingsClick(object sender, RoutedEventArgs args)
    {
        _fontFamilies ??= CanvasTextFormat.GetSystemFontFamilies().Order(StringComparer.CurrentCultureIgnoreCase).ToArray();
        var family = new ComboBox
        {
            Header = "Font",
            ItemsSource = _fontFamilies,
            SelectedItem = Settings.FontFamily,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            MaxDropDownHeight = 360
        };
        var size = new NumberBox
        {
            Header = "Size",
            Minimum = 8,
            Maximum = 48,
            Value = Settings.FontSize,
            SmallChange = 1,
            LargeChange = 4,
            SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Inline,
            ValidationMode = NumberBoxValidationMode.InvalidInputOverwritten,
        };
        var spacing = new NumberBox
        {
            Header = "Line spacing",
            Minimum = .8,
            Maximum = 2.5,
            Value = Settings.LineSpacing,
            SmallChange = .1,
            LargeChange = .5,
            SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Inline,
            ValidationMode = NumberBoxValidationMode.InvalidInputOverwritten,
            NumberFormatter = new Windows.Globalization.NumberFormatting.DecimalFormatter
            {
                FractionDigits = 2, NumberRounder = new Windows.Globalization.NumberFormatting.IncrementNumberRounder { Increment = .05 },
            },
        };
        var theme = new ComboBox
        {
            Header = "App theme",
            ItemsSource = new[] { "Use system setting", "Light", "Dark" },
            SelectedIndex = (int)Settings.Theme,
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        var fences = new ComboBox
        {
            Header = "New code blocks use",
            ItemsSource = new[] { "Backticks (```)", "Tildes (~~~)" },
            SelectedIndex = Settings.BacktickFences ? 0 : 1,
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        var sample = new TextBlock
        {
            Text = "The quick brown fox jumps over the lazy dog. Pack my box with five dozen liquor jugs.",
            TextWrapping = TextWrapping.Wrap,
            Margin = new(0, 4, 0, 0),
            LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
        };

        void Preview()
        {
            sample.FontFamily = new FontFamily(family.SelectedItem as string ?? Settings.FontFamily);
            sample.FontSize = double.IsNaN(size.Value) ? Settings.FontSize : size.Value;
            // Approximates the editor, which scales the font's natural line height.
            sample.LineHeight = sample.FontSize * 1.33 * (double.IsNaN(spacing.Value) ? Settings.LineSpacing : spacing.Value);
        }

        family.SelectionChanged += (_, _) => Preview();
        size.ValueChanged += (_, _) => Preview();
        spacing.ValueChanged += (_, _) => Preview();
        Preview();

        var fontRow = new Grid
        {
            ColumnSpacing = 12,
            ColumnDefinitions =
            {
                new() { Width = new(1, GridUnitType.Star) }, new() { Width = GridLength.Auto }, new() { Width = GridLength.Auto }
            }
        };
        Grid.SetColumn(size, 1);
        Grid.SetColumn(spacing, 2);
        fontRow.Children.Add(family);
        fontRow.Children.Add(size);
        fontRow.Children.Add(spacing);
        var samplePanel = new Border
        {
            Child = sample,
            Padding = new(12),
            CornerRadius = new(4),
            MinHeight = 72,
            Background = (Brush)Application.Current.Resources["CardBackgroundFillColorDefaultBrush"],
            BorderBrush = (Brush)Application.Current.Resources["CardStrokeColorDefaultBrush"],
            BorderThickness = new(1),
        };
        var dialog = new ContentDialog
        {
            XamlRoot = this.Root.XamlRoot,
            RequestedTheme = this.Root.ActualTheme,
            Title = "Settings",
            PrimaryButtonText = "Save",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Primary,
            Content = new StackPanel { Spacing = 12, MinWidth = 420, Children = { fontRow, samplePanel, theme, fences } },
        };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary)
        {
            return;
        }

        Settings.FontFamily = family.SelectedItem as string ?? Settings.FontFamily;
        if (!double.IsNaN(size.Value))
        {
            Settings.FontSize = size.Value;
        }

        if (!double.IsNaN(spacing.Value))
        {
            Settings.LineSpacing = Math.Clamp(spacing.Value, .8, 2.5);
        }

        Settings.Theme = (ElementTheme)Math.Max(0, theme.SelectedIndex);
        Settings.BacktickFences = fences.SelectedIndex == 0;
        Settings.Save();
        this.ApplySettings();
    }

    private async void AboutClick(object sender, RoutedEventArgs args)
    {
        var dialog = new ContentDialog
        {
            XamlRoot = this.Root.XamlRoot,
            RequestedTheme = this.Root.ActualTheme,
            Title = AppName,
            CloseButtonText = "OK",
            Content = new TextBlock
            {
                TextWrapping = TextWrapping.Wrap,
                MaxWidth = 420,
                Text
                    = "A sample WYSIWYG Markdown editor built on the JPSoftworks Desktop Toolkit MarkdownEditor and MarkdownViewer controls.\n\n"
                      + "Open a README from a local clone: relative and root-relative images and links resolve like on GitHub, links to other "
                      + "Markdown files open here, and saving keeps the file's encoding and line endings.",
            },
        };
        await dialog.ShowAsync();
    }

    private void GuideClick(object sender, RoutedEventArgs args)
    {
        new MarkdownPadWindow(null, GuideDocument.Text).Activate();
    }
}
