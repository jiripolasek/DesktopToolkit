// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using JPSoftworks.DesktopToolkit.PropertyEditing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.Samples;

public sealed partial class ClassicPropertyGridExample : Page
{
    public ClassicPropertyGridExample()
    {
        this.InitializeComponent();
        var button = this.ApplyButton;
        var text = PropertyEntry.Text("text", "Text", () => (string)button.Content, value => button.Content = value)
            .WithDefaultValue("Apply");
        text.Description = "The caption displayed on the button.";
        var align = PropertyEntry.Choice(
            "textAlign", "TextAlign", () => button.HorizontalContentAlignment, value => button.HorizontalContentAlignment = value,
            new[] { (HorizontalAlignment.Left, "Left"), (HorizontalAlignment.Center, "Center"), (HorizontalAlignment.Right, "Right") });
        align.Description = "The horizontal alignment of the caption inside the button.";
        var enabled = PropertyEntry.Choice(
            "enabled", "Enabled", () => button.IsEnabled, value => button.IsEnabled = value, new[] { (true, "True"), (false, "False") });
        enabled.Description = "Whether the button responds to input.";
        var tip = PropertyEntry.Text(
            "toolTip", "ToolTip", () => (string)ToolTipService.GetToolTip(button), value => ToolTipService.SetToolTip(button, value));
        tip.Description = "The text shown when the pointer rests on the button.";
        var width = PropertyEntry.Number("width", "Width", () => button.Width, value => button.Width = value, 48, 200);
        width.Description = "The width of the button in effective pixels, from 48 to 200.";
        var height = PropertyEntry.Number("height", "Height", () => button.Height, value => button.Height = value, 28, 80);
        height.Description = "The height of the button in effective pixels, from 28 to 80.";
        var size = PropertyEntry.Expandable("size", "Size", () => button, new[] { width, height }, b => $"{b.Width:g}, {b.Height:g}");
        size.Description = "The width and height of the button.";
        size.IsExpanded = true;

        this.Inspector.Properties = new PropertySheet
        {
            Groups =
            {
                new PropertyGroup("appearance", "Appearance") { Entries = { text, align } },
                new PropertyGroup("behavior", "Behavior") { Entries = { enabled, tip } },
                new PropertyGroup("layout", "Layout") { Entries = { size } },
            },
        };
        this.Inspector.Loaded += (_, _) => this.Inspector.SelectedProperty ??= text;
    }

    public FrameworkElement TakeSampleControls()
    {
        this.SampleLayout.Children.Remove(this.SampleSettings);
        return this.SampleSettings;
    }

    public static ElementTheme InspectorTheme(bool? useGalleryTheme)
    {
        return useGalleryTheme == true ? ElementTheme.Default : ElementTheme.Light;
    }

    private void OnOrderClick(object sender, RoutedEventArgs args)
    {
        var grouped = ReferenceEquals(sender, this.Categorized);
        this.Inspector.IsGrouped = grouped;
        this.Categorized.IsChecked = grouped;
        this.Alphabetical.IsChecked = !grouped;
    }
}
