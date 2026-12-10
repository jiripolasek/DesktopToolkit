// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Runtime.CompilerServices;
using JPSoftworks.DesktopToolkit.PropertyEditing;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.Samples;

public sealed partial class SelectedObjectExample : Page
{
    public CaptionOptions Caption { get; } = new();

    public SelectedObjectExample()
    {
        this.InitializeComponent();
    }
}

[GeneratePropertySheet]
public sealed partial class CaptionOptions : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    public string Text { get; set => this.SetProperty(ref field, value); } = "Sample caption";

    [DisplayName("Font size"), Range(12d, 36d)]
    public double FontSize { get; set => this.SetProperty(ref field, value); } = 20;

    private void SetProperty<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return;
        }

        field = value;
        this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}
