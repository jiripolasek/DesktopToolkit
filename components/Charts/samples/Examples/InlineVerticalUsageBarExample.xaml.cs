// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.Demo.Examples;

public sealed partial class InlineVerticalUsageBarExample : Page
{
    public static readonly DependencyProperty DocumentSizeProperty = DependencyProperty.Register(
        nameof(DocumentSize), typeof(double), typeof(InlineVerticalUsageBarExample), new PropertyMetadata(68d));

    public double DocumentSize
    {
        get => (double)this.GetValue(DocumentSizeProperty);
        set => this.SetValue(DocumentSizeProperty, value);
    }

    public InlineVerticalUsageBarExample()
    {
        this.InitializeComponent();
    }
}
