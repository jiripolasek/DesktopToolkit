// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Runtime.CompilerServices;
using System.Runtime.InteropServices.WindowsRuntime;
using JPSoftworks.DesktopToolkit.Controls;
using Microsoft.Graphics.Canvas;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;
using Windows.UI.ViewManagement;

namespace MarkdownMathDemo;

public sealed partial class MathPage
{
    [WinRT.DynamicWindowsRuntimeCast(typeof(TextBox))]
    private async void VerifyAsync(Grid root, MarkdownEditor editor, MarkdownViewer viewer, MarkdownConfiguration config, string directory)
    {
        Directory.CreateDirectory(directory);
        var log = Path.Combine(directory, "verify.txt");
        File.WriteAllText(log, $"Dynamic code supported = {RuntimeFeature.IsDynamicCodeSupported}\n");
        var failures = new List<string>();
        editor.Failed += (_, e) => failures.Add($"Editor {e.Diagnostic} {e.ExceptionType}");
        viewer.Failed += (_, e) => failures.Add($"Viewer {e.Diagnostic} {e.ExceptionType}");
        try
        {
            var device = CanvasDevice.GetSharedDevice();
            foreach (var tex in new[] { @"\sqrt{3x-1}", @"\frac{a}{b}", @"\sum_{k=1}^n a_k", @"\begin{pmatrix}1&2\\3&4\end{pmatrix}" })
            {
                using var outline = config.MathRenderer!.CreateGeometry(device, tex, 18, true, out var size, out var baseline);
                Check(outline is not null && baseline > 0 && baseline <= size.Height, "Measure " + tex);
                using var bitmap = new CanvasRenderTarget(device, (float)size.Width, (float)size.Height, 96);
                using (var drawing = bitmap.CreateDrawingSession())
                {
                    drawing.Clear(Colors.Transparent);
                    drawing.FillGeometry(outline, Colors.Black);
                }

                Check(bitmap.GetPixelColors().Count(c => c.A > 100) > 15, "Draw " + tex);
            }

            using var invalid = config.MathRenderer!.CreateGeometry(device, @"\unknowncommand{", 16, false, out _, out _);
            Check(invalid is null, "Invalid LaTeX falls back to source");
            const string sample = @"Pay $5 and $10. \$x$ and `$y$` then $x_i$ or $`a*b_1`$.";
            var inlines = MarkdownDocumentSnapshot.Parse(sample, config).Blocks[0].Inlines.Where(i => i.Kind == MarkdownInlineKind.Math).ToArray();
            Check(inlines.Length == 2 && inlines[0].Text == "x_i" && inlines[1].Text == "a*b_1"
                && inlines[1].GetSourceText() == "$`a*b_1`$", "Inline syntax, currency, escapes and code");
            Check(MarkdownDocumentSnapshot.Parse(@"<code>$x$</code> and $5 (USD$).", config).Blocks[0].Inlines
                .All(i => i.Kind != MarkdownInlineKind.Math), "HTML code and ambiguous prices");
            Check(MarkdownDocumentSnapshot.Parse(sample).Blocks[0].Inlines.All(i => i.Kind != MarkdownInlineKind.Math), "Opt-in syntax");
            Check(MarkdownDocumentSnapshot.Parse("$$\nunfinished\n\n# Next", config).Outline.Count == 1, "Incomplete block recovery");
            Check(editor.Document.Blocks.Count(b => b.ExtensionId is "math" or "math-display") == 2, "Both display block forms");
            Check(editor.Document.Blocks.SelectMany(b => b.Inlines).Count(i => i.Kind == MarkdownInlineKind.Math) == 4,
                "Inline and single-line display equations");

            root.RequestedTheme = ElementTheme.Light;
            var highContrast = new AccessibilitySettings().HighContrast;
            var expected = highContrast ? 0 : 2;
            await WaitFor(() => PreviewCount(viewer) == expected && PreviewCount(editor) == expected,
                highContrast ? "Source fallback in high contrast" : "Two live previews in both controls");
            await Capture("light");
            var offset = Example.IndexOf("ax^2", StringComparison.Ordinal) + 1;
            editor.FocusDocument();
            Check(editor.TrySetSelection(new(editor.Document, offset, offset)) && editor.Selection.ActiveSourceOffset == offset,
                "Caret inside original source");
            await Capture("editing");
            var input = Microsoft.UI.Xaml.Input.FocusManager.GetFocusedElement(root.XamlRoot) as TextBox
                ?? throw new InvalidOperationException("The input surface lost focus.");
            input.Text = @"\alpha_i";
            await WaitFor(() => editor.Text == Example.Insert(offset, @"\alpha_i"), "Edit LaTeX without Markdown escaping");
            Check(editor.Undo() && editor.Text == Example, "Undo formula edit");
            editor.ReplaceSource("Formula ");
            editor.SetCaretFromSourceOffset(editor.Text.Length);
            const string typed = @"$\sqrt{x_i}$ and $2x_i^2$ or $`a*b_1`$ and $x*y*z$";
            foreach (var character in typed)
            {
                input.Text = character.ToString();
                await WaitFor(() => input.Text.Length == 0, "Commit character", logSuccess: false);
            }

            Check(editor.Text == "Formula " + typed && editor.Document.Blocks[0].Inlines.Count(i => i.Kind == MarkdownInlineKind.Math) == 4,
                "Type formulas one character at a time, including quoted math and paired asterisks");
            const string batch = @" then $a_i$ and $\frac{x}{y}$.";
            input.Text = batch;
            await WaitFor(() => editor.Text == "Formula " + typed + batch, "Commit multiple formulas with punctuation");
            if (!highContrast)
            {
                editor.ReplaceSource("~~~math\nx^2\n~~~");
                await WaitFor(() => PreviewCount(viewer) == 1 && PreviewCount(editor) == 1, "Fenced formula");
                editor.SetCaretFromSourceOffset(8);
                input.Text = @"\unknowncommand";
                await WaitFor(() => PreviewCount(viewer) == 0 && PreviewCount(editor) == 0, "Invalid edits clear both previews");
                Check(editor.Undo(), "Undo invalid edit");
                await WaitFor(() => PreviewCount(viewer) == 1 && PreviewCount(editor) == 1, "Undo restores both previews");
            }

            editor.ReplaceSource(Example);
            editor.ReplaceSource(Example.Replace("ax^2", "ax^3", StringComparison.Ordinal));
            Check(viewer.Document == editor.Document && editor.Text.Contains("ax^3"), "Shared live revision");
            Check(editor.Undo() && editor.Text == Example && editor.Redo() && editor.Undo(), "Undo and redo");
            editor.SetCaretFromSourceOffset(0);
            Check(editor.TryInsertBlock("math") && editor.Undo() && editor.Text == Example, "Insert and undo a math fence");
            root.RequestedTheme = ElementTheme.Dark;
            await Capture("dark");
            Check(failures.Count == 0, failures.Count == 0 ? "No control diagnostics" : string.Join(", ", failures));
            File.AppendAllText(log, "PASS\n");
            Environment.Exit(0);
        }
        catch (Exception error)
        {
            File.AppendAllText(log, $"FAIL {error}\n{string.Join("\n", failures)}");
            Environment.Exit(1);
        }

        void Check(bool success, string message)
        {
            if (!success)
            {
                throw new InvalidOperationException(message);
            }

            File.AppendAllText(log, message + "\n");
        }

        async Task WaitFor(Func<bool> ready, string message, bool logSuccess = true)
        {
            var start = Environment.TickCount64;
            while (!ready())
            {
                if (Environment.TickCount64 - start > 10000)
                {
                    throw new TimeoutException(message);
                }

                await Task.Delay(25);
            }

            if (logSuccess)
            {
                File.AppendAllText(log, message + "\n");
            }
        }

        async Task Capture(string name)
        {
            await Task.Delay(350);
            var bitmap = new RenderTargetBitmap();
            await bitmap.RenderAsync(root, (int)root.ActualWidth, 0);
            using var stream = new InMemoryRandomAccessStream();
            var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, stream);
            encoder.SetPixelData(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied, (uint)bitmap.PixelWidth, (uint)bitmap.PixelHeight,
                96, 96, (await bitmap.GetPixelsAsync()).ToArray());
            await encoder.FlushAsync();
            stream.Seek(0);
            using var output = File.Create(Path.Combine(directory, name + ".png"));
            await stream.AsStreamForRead().CopyToAsync(output);
        }
    }

    private static int PreviewCount(DependencyObject node)
    {
        var count = node is Image { Source: not null } image && AutomationProperties.GetAutomationId(image) == "MarkdownEquation" ? 1 : 0;
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++)
        {
            count += PreviewCount(VisualTreeHelper.GetChild(node, i));
        }

        return count;
    }
}
