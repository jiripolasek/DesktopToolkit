// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.Demo.Examples;

public sealed partial class InlineDoughnutGraphExample : Page
{
    public static readonly DependencyProperty SuccessCountProperty = DependencyProperty.Register(
        nameof(SuccessCount), typeof(double), typeof(InlineDoughnutGraphExample), new PropertyMetadata(68d));

    public double SuccessCount
    {
        get => (double)this.GetValue(SuccessCountProperty);
        set => this.SetValue(SuccessCountProperty, value);
    }

    public InlineDoughnutGraphExample()
    {
        this.InitializeComponent();
    }
}
