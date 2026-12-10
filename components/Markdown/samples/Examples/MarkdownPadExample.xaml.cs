// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using JPSoftworks.DesktopToolkit.Controls.MarkdownPad;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.Samples;

public sealed partial class MarkdownPadExample : Page
{
    public MarkdownPadExample()
    {
        this.InitializeComponent();
    }

    // Each click opens an independent window that outlives this page.
    private void OpenClick(object sender, RoutedEventArgs args)
    {
        new MarkdownPadWindow().Activate();
    }

    private void OpenGuideClick(object sender, RoutedEventArgs args)
    {
        new MarkdownPadWindow(initialText: GuideDocument.Text).Activate();
    }
}
