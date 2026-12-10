// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using JPSoftworks.DesktopToolkit.PropertyEditing;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.Samples;

public sealed partial class CustomEditorExample : Page
{
    private double _zoom = 100;

    public PropertyEntry Zoom { get; }

    public CustomEditorExample()
    {
        this.Zoom = PropertyEntry.Number("zoom", "Zoom", () => this._zoom, value => this._zoom = value, 50, 150, 5);
        this.Zoom.EditorKey = "zoom";
        this.InitializeComponent();
        this.Inspector.Properties = new PropertySheet { Groups = { new PropertyGroup("view", "View") { Entries = { this.Zoom } } } };
    }

    public static double PreviewSize(double zoom)
    {
        return 20 * zoom / 100;
    }

    public static string Percent(double zoom)
    {
        return $"{zoom:0}%";
    }
}
