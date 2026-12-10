// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Numerics;
using JPSoftworks.DesktopToolkit.PropertyEditing;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.Samples;

public sealed partial class NestedPropertiesExample : Page
{
    private readonly TransformSettings _transform = new();

    public NestedPropertiesExample()
    {
        this.InitializeComponent();

        var position = PropertyEntry.Vector("position", "Position", () => this._transform.Position, this.SetPosition);
        PropertyEntry[] children = [position];
        var transform = PropertyEntry.Expandable("transform", "Transform", () => this._transform, children, _ => "Translation");
        transform.IsExpanded = true;
        this.Inspector.Properties = new PropertySheet { Groups = { new PropertyGroup("layout", "Layout") { Entries = { transform } } } };
        this.ShowPosition();
    }

    private void SetPosition(Vector3 value)
    {
        this._transform.Position = value;
        this.ShowPosition();
    }

    private void ShowPosition()
    {
        var value = this._transform.Position;
        this.ModelPosition.Text = $"Model position ({value.X}, {value.Y}, {value.Z})";
    }

    private sealed class TransformSettings
    {
        public Vector3 Position { get; set; } = new(2, 3, 4);
    }
}
