// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using JPSoftworks.DesktopToolkit.Controls;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MarkdownMathDemo;

public sealed partial class MathPage : Page
{
    private const string Example = """
                                   ## The quadratic formula

                                   For $ax^2+bx+c=0$ with $a\ne 0$, the roots are

                                   $$x=\frac{-b\pm\sqrt{b^2-4ac}}{2a}$$

                                   The discriminant $`D=b^2-4ac`$ tells us how many real roots there are.

                                   ## Finite sums

                                   $$
                                   \sum_{k=1}^{n}k=\frac{n(n+1)}{2}
                                   $$

                                   ## Matrix multiplication

                                   ```math
                                   \begin{pmatrix}a&b\\c&d\end{pmatrix}
                                   \begin{pmatrix}x\\y\end{pmatrix}
                                   =\begin{pmatrix}ax+by\\cx+dy\end{pmatrix}
                                   ```
                                   """;

    public MathPage()
    {
        this.InitializeComponent();
        var config = new MarkdownConfiguration { MathRenderer = new MarkdownMathRenderer() };
        var editor = this.Editor;
        var viewer = this.Viewer;
        editor.Configuration = viewer.Configuration = config;
        editor.Text = Example;
        viewer.Document = editor.Document;
        editor.DocumentChanged += (_, _) => viewer.Document = editor.Document;
        this.Insert.Click += (_, _) => editor.TryInsertBlock("math");
        this.Reset.Click += (_, _) => editor.ReplaceSource(Example);
        this.Theme.Click += (_, _) =>
            this.Surface.RequestedTheme = this.Surface.ActualTheme == ElementTheme.Light ? ElementTheme.Dark : ElementTheme.Light;
    }

    internal void Verify(string directory)
    {
        this.VerifyAsync(this.Surface, this.Editor, this.Viewer, this.Editor.Configuration!, directory);
    }
}
