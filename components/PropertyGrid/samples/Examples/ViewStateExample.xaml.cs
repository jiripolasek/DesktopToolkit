// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using JPSoftworks.DesktopToolkit.PropertyEditing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.Samples;

public sealed partial class ViewStateExample : Page
{
    private int _width = 800;
    private int _height = 600;
    private string _fileName = "Preview";
    private bool _includeMetadata = true;

    public ViewStateExample()
    {
        this.InitializeComponent();
        this.ViewPicker.SelectionChanged += this.OnViewChanged;
        this.ViewPicker.SelectedIndex = 0;
    }

    public FrameworkElement TakeSampleControls()
    {
        this.SampleLayout.Children.Remove(this.ViewPicker);
        return this.ViewPicker;
    }

    private void OnViewChanged(object sender, SelectionChangedEventArgs args)
    {
        if (this.ViewPicker.SelectedIndex == 0)
        {
            var group = new PropertyGroup("size", "Size");
            group.Entries.Add(PropertyEntry.Numeric("width", "Width", () => this._width, value => this._width = value, minimum: 1));
            group.Entries.Add(PropertyEntry.Numeric("height", "Height", () => this._height, value => this._height = value, minimum: 1));
            this.Inspector.Properties = new PropertySheet { ViewKey = "layout", Groups = { group } };
        }
        else
        {
            var group = new PropertyGroup("file", "File");
            group.Entries.Add(PropertyEntry.Text("fileName", "File name", () => this._fileName, value => this._fileName = value));
            group.Entries.Add(
                PropertyEntry.Toggle(
                    "includeMetadata", "Include metadata", () => this._includeMetadata, value => this._includeMetadata = value));
            this.Inspector.Properties = new PropertySheet { ViewKey = "output", Groups = { group } };
        }
    }
}
