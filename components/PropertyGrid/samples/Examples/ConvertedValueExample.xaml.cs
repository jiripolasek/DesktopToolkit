// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.ComponentModel;
using JPSoftworks.DesktopToolkit.PropertyEditing;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.Samples;

public sealed partial class ConvertedValueExample : Page
{
    private TimeSpan _duration = TimeSpan.FromSeconds(30);

    public ConvertedValueExample()
    {
        this.InitializeComponent();
        var seconds = PropertyEntry.Number(
            "seconds", "Total seconds", () => this._duration.TotalSeconds, value => this.Save(TimeSpan.FromSeconds(value)));
        PropertyEntry[] children = [seconds];
        var duration = PropertyEntry.Expandable(
            "duration", "Duration", () => this._duration, this.Save, children, new TimeSpanConverter());
        this.Inspector.Properties = new PropertySheet { Groups = { new PropertyGroup("timing", "Timing") { Entries = { duration } } } };
        this.ShowSavedDuration();
    }

    private void Save(TimeSpan duration)
    {
        this._duration = duration;
        this.ShowSavedDuration();
    }

    private void ShowSavedDuration()
    {
        this.SavedDuration.Text = $"Saved duration: {this._duration:c}";
    }
}
