// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace JPSoftworks.DesktopToolkit.Gallery;

internal sealed partial class DeferredExample : UserControl
{
    internal event EventHandler? Requested;

    internal GalleryExample Example { get; }

    internal FocusState ButtonFocusState => this.LoadButton.FocusState;

    internal bool Backward { get; private set; }

    internal DeferredExample(GalleryExample example)
    {
        this.Example = example;
        this.InitializeComponent();
        this.MinHeight = example.EstimatedHeight;
        this.LoadButton.GettingFocus += (_, args) => this.Backward = args.Direction == FocusNavigationDirection.Previous;
        AutomationProperties.SetName(this.LoadButton, GalleryCatalog.Strings.Format("LoadExampleName", example.Title));
    }

    private void OnSizeChanged(object sender, SizeChangedEventArgs args)
    {
        this.MinHeight = this.Example.LastSize is { } size && Math.Abs(size.Width - args.NewSize.Width) < 32
            ? size.Height
            : this.Example.EstimatedHeight;
    }

    private void OnClick(object sender, RoutedEventArgs args)
    {
        this.Requested?.Invoke(this, EventArgs.Empty);
    }
}
