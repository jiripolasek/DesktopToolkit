// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using JPSoftworks.DesktopToolkit.PropertyEditing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.Samples;

public sealed partial class FluentPropertyGridExample : Page
{
    public FluentPropertyGridExample()
    {
        this.InitializeComponent();
        var preview = this.PreviewText;
        var frame = this.PreviewFrame;
        var text = PropertyEntry.Text("text", "Text", () => preview.Text, value => preview.Text = value).WithDefaultValue(preview.Text);
        text.Description = "The text displayed in the preview.";
        var fontSize = PropertyEntry.Number("fontSize", "Font size", () => preview.FontSize, value => preview.FontSize = value, 12, 36);
        fontSize.Description = "The size of the preview text in effective pixels.";
        var alignment = PropertyEntry.Choice(
            "alignment", "Alignment", () => preview.TextAlignment, value => preview.TextAlignment = value,
            new[] { (TextAlignment.Left, "Left"), (TextAlignment.Center, "Center"), (TextAlignment.Right, "Right") });
        alignment.Description = "The horizontal alignment of the text within the preview.";
        var horizontal = PropertyEntry.Number(
            "horizontal", "Horizontal", () => frame.Padding.Left,
            value => frame.Padding = new Thickness(value, frame.Padding.Top, value, frame.Padding.Bottom), 0, 32);
        horizontal.Description = "The space on the left and right of the text.";
        var vertical = PropertyEntry.Number(
            "vertical", "Vertical", () => frame.Padding.Top,
            value => frame.Padding = new Thickness(frame.Padding.Left, value, frame.Padding.Right, value), 0, 32);
        vertical.Description = "The space above and below the text.";
        var padding = PropertyEntry.Expandable(
            "padding", "Padding", () => frame, new[] { horizontal, vertical },
            border => $"{border.Padding.Left:g} horizontal, {border.Padding.Top:g} vertical");
        padding.Description = "The space between the text and the edge of the preview.";
        padding.IsExpanded = true;

        this.Inspector.Properties = new PropertySheet
        {
            Groups =
            {
                new PropertyGroup("typography", "Typography") { Entries = { text, fontSize } },
                new PropertyGroup("layout", "Layout") { Entries = { alignment, padding } },
            },
        };
        this.Inspector.Loaded += (_, _) => this.Inspector.SelectedProperty ??= text;
    }

    public FrameworkElement TakeSampleControls()
    {
        this.SampleLayout.Children.Remove(this.SampleSettings);
        return this.SampleSettings;
    }
}
