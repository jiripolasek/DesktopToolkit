// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.ComponentModel;
using System.Globalization;
using JPSoftworks.DesktopToolkit.PropertyEditing;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.Samples;

public sealed partial class MultipleSelectionExample : Page
{
    public RateOptions Standard { get; } = new();

    public RateOptions Rush { get; } = new() { Rate = 12.50m };

    public MultipleSelectionExample()
    {
        this.InitializeComponent();
        this.Inspector.SelectedObjects = new[] { this.Standard, this.Rush };
    }
}

[GeneratePropertySheet(nameof(Rate))]
public sealed partial class RateOptions : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    public decimal? Rate
    {
        get;
        set
        {
            if (field == value)
            {
                return;
            }

            field = value;
            this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(this.Rate)));
            this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(this.DisplayRate)));
        }
    }

    public string DisplayRate => this.Rate?.ToString(CultureInfo.CurrentCulture) ?? "Not set";
}
