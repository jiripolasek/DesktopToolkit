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
        this.Editor.Configuration = this._math;
        this.Editor.Text = """
                           ## Distance between points

                           For $P=(x_1,y_1)$ and $Q=(x_2,y_2)$,

                           $$d=\sqrt{(x_2-x_1)^2+(y_2-y_1)^2}$$

                           The distance from $(0,0)$ to $(3,4)$ is

                           ```math
                           d=\sqrt{3^2+4^2}=5
                           ```
                           """;
        this.Insert.Click += (_, _) => this.Editor.TryInsertBlock("math");
        this.RenderMath.Toggled += (_, _) => this.Editor.Configuration = this.RenderMath.IsOn ? this._math : null;
    }

    public FrameworkElement TakeSampleControls()
    {
        this.SampleLayout.Children.Remove(this.Settings);
        return this.Settings;
    }
}
