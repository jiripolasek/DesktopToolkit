// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using JPSoftworks.DesktopToolkit.PropertyEditing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.Samples;

public sealed partial class PropertyHelpExample : Page
{
    private double _quality = 85;

    public PropertyHelpExample()
    {
        this.InitializeComponent();
        var quality = PropertyEntry.Number("quality", "Quality", () => this._quality, value => this._quality = value, 1, 100);
        quality.Description = "JPEG quality from 1 to 100.";
        quality.HelpContent
            = "A higher value preserves more detail and produces a larger file. Start at 85 and compare the exported image.";
        this.Inspector.Properties = new PropertySheet { Groups = { new PropertyGroup("export", "Export") { Entries = { quality } } } };
    }

    public FrameworkElement TakeSampleControls()
    {
        this.SampleLayout.Children.Remove(this.DescriptionPane);
        return this.DescriptionPane;
    }
}
