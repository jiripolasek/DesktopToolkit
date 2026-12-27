// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.UI.ViewManagement;

namespace JPSoftworks.DesktopToolkit.Controls.Samples;

internal sealed partial class FindInRegistryForm : UserControl
{
    private readonly UISettings _settings = new();

    public FindInRegistryForm()
        : this(expanded: true)
    {
    }

    internal FindInRegistryForm(bool expanded)
    {
        this.InitializeComponent();
        this.MoreFilters.IsExpanded = expanded;
    }

    internal TextBox FirstInput => this.QueryInput;

    internal string Query => this.QueryInput.Text.Trim();

    internal string Scope => (string)this.ScopePicker.SelectedItem;

    private void Filters_SizeChanged(object sender, SizeChangedEventArgs args)
    {
        var stacked = args.NewSize.Width < 360 * this._settings.TextScaleFactor;
        this.Filters.RowSpacing = stacked ? 12 : 0;
        Grid.SetColumnSpan(this.ActivityPicker, stacked ? 2 : 1);
        Grid.SetColumnSpan(this.ModifiedPicker, stacked ? 2 : 1);
        Grid.SetColumn(this.ModifiedPicker, stacked ? 0 : 1);
        Grid.SetRow(this.ModifiedPicker, stacked ? 1 : 0);
    }
}
