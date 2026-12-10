// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using JPSoftworks.DesktopToolkit.PropertyEditing;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.Samples;

public sealed partial class ExternalDescriptorExample : Page
{
    public ExternalDescriptorExample()
    {
        this.InitializeComponent();
        this.Inspector.ObjectDescriptors.Add(
            PropertyObjectDescriptor.Create<TextBlock>(text =>
            {
                var group = new PropertyGroup("text", "Text");
                group.Entries.Add(PropertyEntry.Text("text", "Text", () => text.Text, value => text.Text = value));
                group.Entries.Add(
                    PropertyEntry.Number("fontSize", "Font size", () => text.FontSize, value => text.FontSize = value, 12, 36));
                return new PropertySheet { Groups = { group } };
            }));
        this.Inspector.SelectedObject = this.Preview;
    }
}
