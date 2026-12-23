// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Windows.Graphics;

namespace MarkdownMathDemo;

public partial class App : Application
{
    private Window _window = null!;

    public App()
    {
        this.InitializeComponent();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        if (Environment.GetCommandLineArgs() is [_, "--verify", var output])
        {
            Directory.CreateDirectory(output);
            this.UnhandledException += (_, e) => File.AppendAllText(Path.Combine(output, "verify.txt"), $"Unhandled {e.Exception}\n");
        }

        var page = new MathPage();
        this._window = new Window { Content = page, Title = "Markdown math - Desktop Toolkit" };
        page.Loaded += this.PageLoaded;
        this._window.Activate();
    }

    private void PageLoaded(object sender, RoutedEventArgs args)
    {
        var page = (MathPage)sender;
        page.Loaded -= this.PageLoaded;
        var area = DisplayArea.GetFromWindowId(this._window.AppWindow.Id, DisplayAreaFallback.Primary).WorkArea;
        var scale = page.XamlRoot.RasterizationScale;
        var width = Math.Min(area.Width - 48, (int)(1160 * scale));
        var height = Math.Min(area.Height - 48, (int)(880 * scale));
        this._window.AppWindow.MoveAndResize(
            new RectInt32(area.X + (area.Width - width) / 2, area.Y + (area.Height - height) / 2, width, height));
        if (Environment.GetCommandLineArgs() is [_, "--verify", var directory])
        {
            page.Verify(directory);
        }
    }
}
