// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.Samples;

public sealed partial class MarkdownStylingExample : Page
{
    public MarkdownStylingExample()
    {
        this.InitializeComponent();
        this.Editor.Text = """
                           # The shape of sound

                           The same note can sound very different on a synthesizer.

                           ## Oscillator waveforms

                           - `Sine` sounds smooth, like a tuning fork.
                           - `Triangle` adds a soft buzz.
                           - `Sawtooth` has a bright, brassy edge.
                           """;

        var synthwave = this.Editor.RenderResources;
        var fluent = new FluentMarkdownResources();
        this.TextStyle.SelectionChanged += (_, _) =>
            this.Editor.RenderResources = this.TextStyle.SelectedIndex == 0 ? synthwave : fluent;

        var artworkMargin = this.Editor.Margin;
        this.ShowArtwork.Toggled += (_, _) =>
        {
            this.Artwork.Visibility = this.ShowArtwork.IsOn ? Visibility.Visible : Visibility.Collapsed;
            this.Editor.Margin = this.ShowArtwork.IsOn ? artworkMargin : default;
        };
    }

    public FrameworkElement TakeSampleControls()
    {
        this.SampleLayout.Children.Remove(this.Settings);
        return this.Settings;
    }
}
