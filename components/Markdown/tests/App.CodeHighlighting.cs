// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.Graphics.Canvas.Brushes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

public partial class App
{
    private static void CodeHighlightingContract()
    {
        var style = new MarkdownCodeStyle("TestInk", Microsoft.UI.Colors.Red, Microsoft.UI.Colors.Lime);
        var config = new MarkdownConfiguration();
        var calls = 0;
        config.CodeHighlighter = new TestHighlighter(text =>
        {
            calls++;
            return new MarkdownCodeSpan[] { new(0, text.Length, style) };
        });
        Check(
            config.HighlightCode("cs", "plant").Length == 1 && config.HighlightCode("cs", "plant").Length == 1 && calls == 1,
            "The shared configuration reclassified identical code.");
        Check(
            config.HighlightCode(null, "plant").Length == 0 && config.HighlightCode("cs", new string('x', 65537)).Length == 0 && calls == 1,
            "Unlabeled or oversized code reached the synchronous classifier.");
        config.CodeHighlighter = new TestHighlighter(_ => new MarkdownCodeSpan[] { new(1, 1, style) });
        Check(
            config.HighlightCode("cs", "\U0001f331").Length == 0 && config.HighlightCode("cs", "\r\n").Length == 0,
            "The provider split a surrogate or a CRLF.");
        config.CodeHighlighter = new TestHighlighter(_ => new MarkdownCodeSpan[] { new(1, 2, style), new(0, 1, style) });
        Check(config.HighlightCode("cs", "plant").Length == 0, "Out-of-order ranges reached a text surface.");
        config.CodeHighlighter = new TestHighlighter(_ => throw new InvalidOperationException("test provider"));
        Check(config.HighlightCode("cs", "plant").Length == 0, "An unavailable highlighter prevented plain rendering.");
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(CanvasSolidColorBrush))]
    private async Task InlineCodeHighlighting()
    {
        const string source = "> - Field\r\n>\r\n>   ~~~cs\r\n>   // Count flowers\r\n>   return 12;\r\n>   ~~~\r\n\r\nContinue.\r\n\r\n"
                              + "<table><tr><td><pre><code class='language-csharp'>return 2;</code></pre></td></tr></table>";
        string? copied = null;
        var provider = new LexillaCodeHighlighter();
        var configuration = new MarkdownConfiguration
        {
            CodeHighlighter = provider,
            CopyCode = text =>
            {
                copied = text;
                return true;
            }
        };
        var editor = new MarkdownEditor { Configuration = configuration, Height = 210, Width = 480 };
        editor.LoadSource(source);
        var viewer = new MarkdownViewer { Configuration = configuration, Document = editor.Document, Height = 210, Width = 480 };
        var root = new StackPanel { RequestedTheme = ElementTheme.Light, Children = { editor, viewer } };
        this._window.Content = root;

        CanvasParagraph Code()
        {
            return editor.Session.Document.Parts.Single(p => p.Fence is not null);
        }

        var reader = await WaitForReader(viewer);

        MarkdownCanvasLayout.Box? Fence()
        {
            return reader.Layout?.Boxes.FirstOrDefault(b => b.Part.Fence is not null);
        }

        Windows.UI.Color? Comment()
        {
            return (Fence()?.Layout.GetBrush(1) as CanvasSolidColorBrush)?.Color;
        }

        await WaitFor(
            () => editor.Layout?.Boxes.Any(b => b.Part == Code() && b.CodeSpans.Length > 0) == true
                  && reader.Layout?.Boxes.Count(b => b.CodeSpans.Any(s => b.Part.Text.Substring(s.Start, s.Length) == "return")) == 2,
            () => "Missing syntax in the fence or table cell.");
        Check(Comment()?.G == 128, "The viewer comment lost its light theme ink.");
        var match = viewer.FindNext("Count flowers");
        Check(
            match is not null && viewer.RevealMatch(match) && reader.FindSelection() == "Count flowers",
            "Find could not select highlighted code.");
        root.RequestedTheme = ElementTheme.Dark;
        await WaitFor(
            () => Comment()?.R == 0x6A && reader.FindSelection() == "Count flowers", () => "Switching themes lost the color or selection.");
        configuration.Theme = new ResourceDictionary { ["CodeCommentForeground"] = new SolidColorBrush(Microsoft.UI.Colors.Orange) };
        await WaitFor(
            () => editor.Layout?.Boxes.FirstOrDefault(b => b.Part == Code())?.Layout.GetBrush(1) is CanvasSolidColorBrush brush
                  && brush.Color == Microsoft.UI.Colors.Orange
                  && Comment() == Microsoft.UI.Colors.Orange, () => "The host syntax color did not reach both surfaces.");
        Check(reader.FindSelection() == "Count flowers", "A brush change lost selection.");
        var header = Visuals<MarkdownCodeBlockHeader>(viewer).Single(h => h.LanguageLabel.Text == "cs");
        Invoke(header.CopyButton);
        Check(copied == "// Count flowers\r\nreturn 12;", "Highlighted Copy changed the code or its line endings.");
        var owner = Code();
        var start = owner.Start + owner.Text.IndexOf("flowers", StringComparison.Ordinal);
        editor.Session.Select(start + 7, start);
        var selection = editor.Session.Selection;
        editor.Input.Text = "buds";
        await WaitFor(
            () => editor.Text == source.Replace("Count flowers", "Count buds", StringComparison.Ordinal)
                  && editor.Layout?.Boxes.Any(b => b.Part == Code() && b.CodeSpans.Length > 0) == true,
            () => "Inline edit did not recolor the nested fence.");
        editor.SetCaretFromSourceOffset(editor.Text.IndexOf("Continue", StringComparison.Ordinal));
        editor.Undo();
        Check(
            editor.Text == source && editor.Session.Selection == selection && !editor.Session.CanUndo,
            "Undo from prose lost the original code or directed selection.");
        configuration.CodeHighlighter = null;
        await WaitFor(
            () => editor.Layout?.Boxes.Any(b => b.Part == Code() && b.CodeSpans.Length == 0) == true,
            () => "Disabling the provider left stale token colors.");
        Check(
            editor.Text == source && editor.Session.Selection == selection && reader.FindSelection() == "Count flowers",
            "Changing provider moved a selection.");
    }

    private sealed class TestHighlighter(Func<string, IReadOnlyList<MarkdownCodeSpan>> classify) : IMarkdownCodeHighlighter
    {
        public IReadOnlyList<MarkdownCodeSpan> Highlight(string language, string text)
        {
            return classify(text);
        }
    }
}
