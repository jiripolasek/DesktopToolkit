// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.ComponentModel;
using JPSoftworks.DesktopToolkit.PropertyEditing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.Samples;

public sealed partial class CategoriesExample : Page
{
    public PageSettings Settings { get; } = new();

    public CategoriesExample()
    {
        this.InitializeComponent();
    }

    public FrameworkElement TakeSampleControls()
    {
        this.SampleLayout.Children.Remove(this.Options);
        return this.Options;
    }
}

[PropertyCategory("page", "Page", Order = 0)]
[PropertyCategory("margins", "Margins", Order = 1)]
[GeneratePropertySheet]
public sealed partial class PageSettings
{
    [Category("page")]
    public string Title { get; set; } = "Untitled";

    [Category("page"), DisplayName("Page numbers")]
    public bool PageNumbers { get; set; } = true;

    [Category("margins"), DisplayName("Top margin")]
    public int TopMargin { get; set; } = 24;

    [Category("margins"), DisplayName("Bottom margin")]
    public int BottomMargin { get; set; } = 24;
}
