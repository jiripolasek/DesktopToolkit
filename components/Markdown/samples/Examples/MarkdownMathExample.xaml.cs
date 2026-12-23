// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.Samples;

public sealed partial class MarkdownMathExample : Page
{
    private readonly MarkdownConfiguration _math = new() { MathRenderer = new MarkdownMathRenderer() };

    public MarkdownMathExample()
    {
        this.InitializeComponent();
        this.Editor.Configuration = this.Reader.Configuration = this._math;
        this.Editor.Text = """
                           ## Distance between points

                           For $P=(x_1,y_1)$ and $Q=(x_2,y_2)$,

                           $$d=\sqrt{(x_2-x_1)^2+(y_2-y_1)^2}$$

                           The distance from $(0,0)$ to $(3,4)$ is

                           ```math
                           d=\sqrt{3^2+4^2}=5
                           ```
                           """;
        this.Reader.Document = this.Editor.Document;
        this.Editor.DocumentChanged += (_, _) => this.Reader.Document = this.Editor.Document;
        this.Insert.Click += (_, _) => this.Editor.TryInsertBlock("math");
        this.RenderMath.Toggled += (_, _) =>
        {
            this.Insert.IsEnabled = this.RenderMath.IsOn;
            this.Reader.Configuration = this.Editor.Configuration = this.RenderMath.IsOn ? this._math : null;
            this.Reader.Document = this.Editor.Document;
        };
    }

    private void ArrangePreview(object sender, SizeChangedEventArgs args)
    {
        var stacked = args.NewSize.Width < 680;
        Grid.SetColumnSpan(this.EditPane, stacked ? 2 : 1);
        Grid.SetColumnSpan(this.ReadPane, stacked ? 2 : 1);
        Grid.SetColumn(this.ReadPane, stacked ? 0 : 1);
        Grid.SetRow(this.ReadPane, stacked ? 1 : 0);
    }
}
