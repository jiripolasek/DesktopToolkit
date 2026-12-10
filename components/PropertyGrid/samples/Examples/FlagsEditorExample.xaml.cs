// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.ComponentModel;
using JPSoftworks.DesktopToolkit.PropertyEditing;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.Samples;

public sealed partial class FlagsEditorExample : Page
{
    public MetadataOptions Options { get; } = new();

    public FlagsEditorExample()
    {
        this.InitializeComponent();
    }
}

[Flags]
public enum MetadataFields
{
    None = 0,
    Title = 1,
    Author = 2,
    Keywords = 4,
}

[GeneratePropertySheet(nameof(Fields))]
public sealed partial class MetadataOptions : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    public MetadataFields Fields
    {
        get;
        set
        {
            if (field == value)
            {
                return;
            }

            field = value;
            this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(this.Fields)));
            this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(this.Selection)));
        }
    } = MetadataFields.Title;

    public string Selection => $"Included metadata: {this.Fields}";
}
