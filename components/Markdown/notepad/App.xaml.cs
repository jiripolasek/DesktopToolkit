// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownPad;

public sealed partial class App : Application
{
    private MarkdownPadWindow? _window;

    public App()
    {
        this.InitializeComponent();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        // The first command-line argument may name a Markdown file, e.g. a README in a local clone.
        var path = Environment.GetCommandLineArgs().Skip(1).FirstOrDefault(a => !a.StartsWith('-'));
        this._window = new MarkdownPadWindow(path);
        this._window.Activate();
    }
}
