// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Diagnostics;
using System.Runtime.InteropServices.WindowsRuntime;
using JPSoftworks.DesktopToolkit.Localization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Foundation;
using Windows.System;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

public partial class App
{
    private static void CheckMermaidTokens(string text, MarkdownCodeSpan[] spans, params (string Token, string Key)[] expected)
    {
        foreach (var (token, key) in expected)
        {
            var start = text.IndexOf(token, StringComparison.Ordinal);
            Check(
                spans.Any(s => s.Start == start && s.Length == token.Length && s.Style.ResourceKey == key),
                $"Expected Mermaid token '{token}' at UTF-16 offset {start} to use {key}.");
        }
    }

    private static void MermaidHighlighting()
    {
        var lexilla = new LexillaCodeHighlighter();
        var highlighter = new MermaidCodeHighlighter(lexilla);
        var configuration = new MarkdownConfiguration { CodeHighlighter = highlighter };
        var languages = configuration.GetCodeLanguages();
        Check(
            languages.Any(l => l.Id == "mermaid" && l.DisplayName == "Mermaid")
            && languages.Any(l => l.Matches("cs"))
            && new MermaidCodeHighlighter(highlighter).Languages.Count(l => l.Matches("mermaid")) == 1,
            "The language picker lost Mermaid or C#, or advertised Mermaid twice.");
        const string csharp = "return 12;";
        var fallback = configuration.HighlightCode("cs", csharp);
        Check(fallback.Length > 0 && fallback.SequenceEqual(lexilla.Highlight("cs", csharp)), "Mermaid changed Lexilla's C# spans.");

        const string flow = "flowchart LR\r\n    %% Growth\r\n    Seed[New \U0001f331] --> Plant";
        CheckMermaidTokens(
            flow, configuration.HighlightCode("MeRmAiD", flow), ("flowchart", "CodeKeywordForeground"),
            ("%% Growth", "CodeCommentForeground"), ("New \U0001f331", "CodeStringForeground"), ("-->", "CodeKeywordOperatorForeground"),
            ("Plant", "CodeVariableForeground"));
        const string sequence = "sequenceDiagram\n    participant Editor\n    Editor->>Viewer: Publish notes";
        CheckMermaidTokens(
            sequence, configuration.HighlightCode("mermaid", sequence), ("sequenceDiagram", "CodeKeywordForeground"),
            ("participant", "CodeKeywordForeground"), ("->>", "CodeKeywordOperatorForeground"), ("Publish notes", "CodeStringForeground"));
    }

    private async Task MermaidDiagrams()
    {
        MermaidHighlighting();
        const string prefix = "flowchart LR\r\n    accTitle: Save notes\r\n    accDescr: Open before saving.\r\n    Open --> ";
        const string body = prefix + "Save";
        const string source = "~~~Mermaid sample\r\n" + body + "\r\n~~~";
        string? copied = null;
        var configuration = new MarkdownConfiguration
        {
            BlockExtensions = new MarkdownBlockExtension[] { MermaidBlockExtension.Create() },
            CodeHighlighter = new MermaidCodeHighlighter(),
            CopyCode = text =>
            {
                copied = text;
                return true;
            }
        };
        var editor = new MarkdownEditor { Configuration = configuration, Text = source, Width = 440, Height = 280 };
        var viewer = new MarkdownViewer
        {
            Configuration = configuration,
            Document = editor.Document,
            Width = 440,
            Height = 230,
            ShowCodeLineNumbers = true,
            CanToggleCodeLineNumbers = true,
        };
        var root = new StackPanel { RequestedTheme = ElementTheme.Light, Children = { editor, viewer } };
        this._window.Content = root;
        var reader = await WaitForReader(viewer);

        static Image? Diagram(MarkdownEditor surface)
        {
            return Visuals<Image>(surface).SingleOrDefault(image =>
                AutomationProperties.GetAutomationId(image) == "MarkdownMermaidDiagram"
                && image is { IsLoaded: true, Visibility: Visibility.Visible, ActualWidth: > 0, ActualHeight: > 0 }
                && image.Source is WriteableBitmap);
        }

        static bool HasError(MarkdownEditor surface)
        {
            return Visuals<TextBlock>(surface).Any(label =>
                AutomationProperties.GetAutomationId(label) == "MarkdownMermaidError"
                && label is { IsLoaded: true, Visibility: Visibility.Visible, ActualWidth: > 0, ActualHeight: > 0 }
                && !string.IsNullOrWhiteSpace(label.Text));
        }

        static Button? Expand(MarkdownEditor surface)
        {
            return Visuals<Button>(surface).SingleOrDefault(button =>
                AutomationProperties.GetAutomationId(button) == "MarkdownMermaidExpand"
                && button is { IsLoaded: true, Visibility: Visibility.Visible, ActualWidth: > 0, ActualHeight: > 0 });
        }

        bool BothRendered()
        {
            return Diagram(editor) is not null
                   && Diagram(reader) is not null
                   && editor.Layout?.Boxes.FirstOrDefault() is { IsReplacement: false }
                   && reader.Layout?.Boxes.FirstOrDefault() is { IsReplacement: true };
        }

        bool BothClear()
        {
            return BothRendered()
                   && Diagram(editor)!.Opacity == 1
                   && Diagram(reader)!.Opacity == 1
                   && !HasError(editor)
                   && !HasError(reader);
        }

        await WaitFor(
            () => BothRendered() && reader.CodeHeaders.Count == 1,
            () => "The editor preview, viewer replacement or Copy header did not load.", TimeSpan.FromSeconds(15));
        Check(
            reader.Layout!.Boxes[0].CodeGutter.Width == 0 && reader.CodeHeaders.Single().OverflowButton.Visibility == Visibility.Collapsed,
            "The rendered diagram exposed source line numbers or their menu.");
        Check(
            editor.Document.Blocks.Single().ExtensionId == "mermaid"
            && editor.Document == viewer.Document
            && editor.ShowCodePreviews
            && editor.Layout!.BlockPreviews.Single().Bounds.Top >= editor.Layout.Boxes[0].Bounds.Bottom,
            "The preview lost the shared snapshot or did not follow the editable code.");
        var fence = editor.Layout!.Boxes[0];
        CheckMermaidTokens(
            fence.Part.Text, fence.CodeSpans, ("flowchart", "CodeKeywordForeground"), ("-->", "CodeKeywordOperatorForeground"));
        foreach (var image in new[] { Diagram(editor)!, Diagram(reader)! })
        {
            Check(
                AutomationProperties.GetName(image) == "Save notes" && AutomationProperties.GetHelpText(image) == "Open before saving.",
                "The diagram lost its accessibility title or description.");
        }

        Invoke(reader.CodeHeaders.Single().CopyButton);
        await WaitFor(() => copied == body, () => $"Mermaid Copy changed the code or its line endings: [{copied}]");

        var light = (WriteableBitmap)Diagram(reader)!.Source;
        var pixels = light.PixelBuffer.ToArray();
        root.RequestedTheme = ElementTheme.Dark;
        await WaitFor(
            () => BothRendered() && Diagram(reader)!.Source != light, () => "The viewer kept the old Mermaid image after a theme change.");
        var savedPixels = ((WriteableBitmap)Diagram(reader)!.Source).PixelBuffer.ToArray();
        Check(!pixels.SequenceEqual(savedPixels), "The Mermaid colors did not follow the theme.");

        bool ShowsSavedDiagram(MarkdownEditor surface)
        {
            return Diagram(surface)?.Source is WriteableBitmap bitmap && savedPixels.SequenceEqual(bitmap.PixelBuffer.ToArray());
        }

        await WaitFor(() => ShowsSavedDiagram(editor), () => "The editor did not adopt the viewer's dark Mermaid colors.");
        var session = editor.Session;
        var code = session.Document.Parts.Single(p => p.Fence is not null);
        session.Select(code.End, code.End - "Save".Length);
        var selection = session.Selection;
        session.Replace("Unfinished[");
        var incomplete = editor.Text;
        viewer.Document = editor.Document;
        await WaitForReader(viewer);
        Check(reader.Layout!.Boxes[0].IsReplacement, "The viewer dropped the previous diagram while the edit was pending.");
        await Task.Delay(750);
        Check(
            BothClear() && ShowsSavedDiagram(editor) && ShowsSavedDiagram(reader),
            "An unfinished edit dimmed the last good diagram or showed a warning while typing.");

        // The second incomplete edit restarts the four-second delay in both controls.
        var sinceEdit = Stopwatch.StartNew();
        session.Replace("Publish");
        viewer.Document = editor.Document;
        await WaitForReader(viewer);
        await WaitFor(
            () => HasError(editor) || HasError(reader) || Diagram(editor) is { Opacity: < 1 } || Diagram(reader) is { Opacity: < 1 },
            () => "The incomplete diagram never became stale.", TimeSpan.FromSeconds(8));
        Check(
            sinceEdit.Elapsed >= TimeSpan.FromMilliseconds(3800),
            $"A diagram dimmed or showed a warning only {sinceEdit.ElapsedMilliseconds} ms after the last edit.");
        await WaitFor(
            () => BothRendered()
                  && Diagram(editor)!.Opacity == 0.5
                  && Diagram(reader)!.Opacity == 0.5
                  && HasError(editor)
                  && HasError(reader), () => "An incomplete edit did not dim both diagrams and show their warnings.");
        Check(
            ShowsSavedDiagram(editor)
            && ShowsSavedDiagram(reader)
            && editor.Layout!.Boxes[0].Part.Text.EndsWith("Unfinished[Publish", StringComparison.Ordinal),
            "The incomplete edit changed the last good diagram or hid the editable source.");
        fence = editor.Layout!.Boxes[0];
        CheckMermaidTokens(fence.Part.Text, fence.CodeSpans, ("Unfinished", "CodeVariableForeground"), ("Publish", "CodeStringForeground"));
        Invoke(reader.CodeHeaders.Single().CopyButton);
        await WaitFor(
            () => copied == prefix + "Unfinished[Publish", () => "Copy returned the previous diagram instead of the current code.");

        session.Replace(" notes]");
        viewer.Document = editor.Document;
        await WaitForReader(viewer);
        await WaitFor(
            () => BothClear() && !ShowsSavedDiagram(editor) && !ShowsSavedDiagram(reader) && reader.CodeHeaders.Count == 1,
            () => "Completing the diagram did not replace both images, restore full opacity and clear the warnings.");
        Invoke(reader.CodeHeaders.Single().CopyButton);
        await WaitFor(
            () => copied == prefix + "Unfinished[Publish notes]", () => $"Mermaid Copy did not use the corrected source: [{copied}]");

        editor.Undo();
        editor.Undo();
        editor.Undo();
        viewer.Document = editor.Document;
        await WaitForReader(viewer);
        await WaitFor(
            () => BothClear() && ShowsSavedDiagram(editor) && ShowsSavedDiagram(reader),
            () => "Undo did not restore both Mermaid previews.");
        Check(
            editor.Text == source && viewer.Text == source && session.Selection == selection && !session.CanUndo,
            "Rendering changed the original fence, directed selection or history.");

        // The same invalid text in a new document has no previous diagram.
        editor.LoadSource(incomplete);
        viewer.Document = editor.Document;
        await WaitForReader(viewer);
        await WaitFor(
            () => HasError(editor)
                  && HasError(reader)
                  && Diagram(editor) is null
                  && Diagram(reader) is null
                  && editor.Layout?.Boxes is [{ IsReplacement: false }]
                  && reader.Layout?.Boxes is [{ IsReplacement: false }],
            () => "A fresh invalid document inherited a diagram or delayed its error and native source.", TimeSpan.FromSeconds(1));
        Check(
            reader.Layout!.Boxes[0].CodeGutter.Width > 0 && reader.CodeHeaders.Single().OverflowButton.Visibility == Visibility.Visible,
            "The viewer failed to restore line numbers and their menu on the fallback source.");
        Check(
            viewer.FindNext("Unfinished[") is { } invalid && viewer.RevealMatch(invalid) && reader.FindSelection() == "Unfinished[",
            "The source of a fresh invalid Mermaid diagram was not selectable.");
        await VerifyLocalizedMermaidError(reader);

        editor.LoadSource("");
        Check(
            editor.TryInsertBlock("mermaid") && editor.Document.Blocks.Single() is { IsFencedCode: true, CodeLanguage: "mermaid" },
            "The insert command did not create an editable Mermaid fence.");
        viewer.Document = editor.Document;
        await WaitForReader(viewer);
        await WaitFor(BothRendered, () => "The inserted Mermaid template did not render.");
        editor.Undo();
        Check(editor.Text == "" && !session.CanUndo, "Mermaid insertion was not a single undo step.");

        editor.LoadSource(source);
        viewer.Document = editor.Document;
        await WaitFor(BothRendered, () => "The saved diagram did not reload.");
        var editorImage = Diagram(editor);
        var viewerImage = Diagram(reader);
        code = session.Document.Parts.Single(p => p.Fence is not null);
        session.Select(code.End, code.End);
        foreach (var letter in "Now")
        {
            session.Replace(letter.ToString());
            viewer.Document = editor.Document;
            await WaitForReader(viewer);
            Check(
                BothRendered() && Diagram(editor) == editorImage && Diagram(reader) == viewerImage,
                "Typing a letter discarded the editor or viewer preview.");
        }

        await WaitFor(
            () => BothRendered() && !ShowsSavedDiagram(editor) && !ShowsSavedDiagram(reader) && !HasError(reader),
            () => "Typing did not replace the previous diagram with the latest result.");

        const string openFence = "~~~mermaid\nflowchart LR\n    Open --> Save";
        editor.LoadSource(openFence);
        viewer.Document = editor.Document;
        await WaitForReader(viewer);
        await WaitFor(BothClear, () => "The unclosed Mermaid fence did not render.");
        var openEditor = Diagram(editor)!.Source;
        var openViewer = Diagram(reader)!.Source;
        editor.ReplaceSource(openFence + "[");
        viewer.Document = editor.Document;
        await WaitForReader(viewer);
        await Task.Delay(350);
        Check(
            BothClear() && Diagram(editor)!.Source == openEditor && Diagram(reader)!.Source == openViewer,
            "Appending an incomplete label to a fence at the end of the document discarded or dimmed its diagram.");
        editor.ReplaceSource(openFence + "[Finished]");
        viewer.Document = editor.Document;
        await WaitForReader(viewer);
        await WaitFor(
            () => BothClear() && Diagram(editor)!.Source != openEditor && Diagram(reader)!.Source != openViewer,
            () => "A quick correction did not immediately refresh both diagrams.");
        await Task.Delay(4200);
        Check(BothClear(), "A canceled warning dimmed a corrected Mermaid diagram.");

        const string tall = "~~~mermaid\nflowchart TD\n    A --> B --> C --> D --> E --> F --> G --> H\n~~~";
        editor.LoadSource(tall);
        viewer.Document = editor.Document;
        await WaitForReader(viewer);
        var viewport = Visuals<ScrollViewer>(editor).First(scroll => scroll.Content is Canvas);

        bool FitsEditor()
        {
            return Diagram(editor) is { } preview
                   && Math.Abs(preview.ActualHeight - viewport.ViewportHeight * 0.4) <= 2
                   && editor.Layout?.BlockPreviews is [var item]
                   && Math.Abs(item.Bounds.Height - preview.ActualHeight) <= 2
                   && Expand(editor) is { IsEnabled: true };
        }

        await WaitFor(
            () => BothClear() && FitsEditor() && Diagram(reader)!.ActualHeight > viewer.ActualHeight,
            () => "The tall chart did not fit 40% of the editor viewport or was also capped in the viewer.");
        var full = Diagram(reader)!;
        Check(
            Math.Abs(full.ActualHeight - ((WriteableBitmap)full.Source).PixelHeight / full.XamlRoot.RasterizationScale) <= 2
            && Expand(reader) is null, "The viewer shrank a chart that fits its width or offered to expand an unscaled chart.");
        var originalHeight = Diagram(editor)!.ActualHeight;
        editor.Height = 200;
        await WaitFor(
            () => FitsEditor() && Diagram(editor)!.ActualHeight < originalHeight - 10,
            () => "The editor did not recalculate the chart height after a viewport resize.");
        editor.ShowCodePreviews = false;
        await WaitFor(
            () => Diagram(editor) is null
                  && Expand(editor) is null
                  && editor.Layout is { Boxes: [{ IsReplacement: false }], BlockPreviews.Count: 0 }
                  && editor.Text == tall
                  && Diagram(reader) == full, () => "Hiding the preview affected the editable code or the shared viewer diagram.");
        editor.ShowCodePreviews = true;
        await WaitFor(
            () => FitsEditor() && Diagram(reader) == full && editor.Document == viewer.Document && !session.CanUndo,
            () => "Restoring the editor preview lost the diagram or changed document history.");

        // A live preview must be discoverable even when the opening fence is several screens away.
        editor.ShowCodePreviews = false;
        var comments = string.Concat(Enumerable.Repeat("    %% comment\n", 100));
        editor.LoadSource($"~~~mermaid\nflowchart LR\n{comments}    Open --> Finish\n~~~");
        await WaitFor(
            () => editor.Layout?.Boxes is [var box] && box.Bounds.Height > editor.ActualHeight * 5, () => "The long fence did not load.");
        Check(editor.RevealMatch(editor.FindNext("Finish")!), "Could not navigate to the end of the long fence.");
        await WaitFor(() => editor.ScrollOffset > editor.ActualHeight * 3, () => "The long fence stayed at its opening line.");
        editor.ShowCodePreviews = true;
        await WaitFor(
            () => Diagram(editor) is not null
                  && editor.Layout?.BlockPreviews is [var preview]
                  && preview.Bounds.Top >= editor.Layout.Boxes[0].Bounds.Bottom,
            () => "The diagram below a long fence was missing when its opening line was offscreen.");
        var longPreview = Diagram(editor)!;
        var previousBitmap = longPreview.Source;
        var sourceTop = editor.Layout!.Boxes[0].Bounds.Top;
        session.Replace("Review");
        await WaitFor(
            () => Diagram(editor) == longPreview && longPreview.Source != previousBitmap && editor.Layout?.Boxes[0].Bounds.Top == sourceTop,
            () => "Editing a long fence lost its preview or moved its source.");

        editor.Visibility = Visibility.Collapsed;
        viewer.Height = 600;
        var nodes = string.Join(" --> ", Enumerable.Range(1, 24).Select(i => $"Step{i}"));
        var context = string.Concat(Enumerable.Repeat("Process notes.\n\n", 12));
        viewer.Text = $"{context}~~~mermaid\nflowchart LR\n    accTitle: Process steps\n    {nodes}\n~~~\n\n{context}{context}";
        await WaitForReader(viewer);
        await WaitFor(
            () => Expand(reader) is { IsEnabled: true } && Diagram(reader) is { } wide && wide.ActualWidth <= viewer.ActualWidth + 1,
            () => "A wide chart did not fit the viewer column or offer expansion.");
        await VerifyExpandedMermaid(Expand(reader)!, ViewerScroll(viewer));

        viewer.Text = source + "\r\n\r\n" + incomplete;
        await WaitForReader(viewer);
        await WaitFor(
            () => reader.Layout?.Boxes is [{ IsReplacement: true }, { IsReplacement: false }]
                  && ShowsSavedDiagram(reader)
                  && HasError(reader), () => "An incomplete block borrowed the neighboring diagram or lost its own error.");

        // Wait for a new diagram beyond the invalid fences before checking their fallbacks.
        viewer.Text = "~~~mermaid\n~~~\n\n~~~mermaid\nflowchart LR\n~~~\n\n~~~mermaid\nunknownDiagram\n~~~\n\n"
                      + "~~~mermaid\nflowchart LR\n A -->\n~~~\n\n~~~mermaid\nflowchart TD\n Read --> Write\n~~~";
        await WaitForReader(viewer);
        await WaitFor(
            () => reader.Layout?.Boxes is { Count: 5 } boxes
                  && boxes[4].IsReplacement
                  && Diagram(reader)?.Source is WriteableBitmap bitmap
                  && bitmap.PixelHeight > bitmap.PixelWidth,
            () => "The viewer did not display the new vertical diagram after the invalid fences.");
        Check(
            reader.Layout!.Boxes.Take(4).All(box => !box.IsReplacement)
            && viewer.FindNext("unknownDiagram") is { } match
            && viewer.RevealMatch(match)
            && reader.FindSelection() == "unknownDiagram", "A blank, unknown or incomplete diagram lost its selectable native fallback.");
        await WaitFor(
            () => Visuals<TextBlock>(reader).Any(label => AutomationProperties.GetAutomationId(label) == "MarkdownMermaidError"
                                                          && label.Text.Contains("Line 2, column 7", StringComparison.Ordinal)),
            () => "The invalid arrow did not identify its source line and column.");

        configuration.ViewerCodeBlockHeader = MarkdownCodeBlockHeaderOptions.None;
        viewer.Text = "~~~MERMAID\nsequenceDiagram\n    accTitle: Recording a flower count\n"
                      + "    Observer->>Journal: Six open snowdrops\n    Journal-->>Observer: Two more than last week\n~~~";
        await WaitForReader(viewer);
        await WaitFor(
            () => reader.Layout?.Boxes is [{ IsReplacement: true }]
                  && reader.CodeHeaders.Count == 0
                  && Diagram(reader) is { } sequence
                  && AutomationProperties.GetName(sequence) == "Recording a flower count",
            () => "The sample sequence diagram did not render with the viewer's header disabled.");
    }

    private static async Task VerifyExpandedMermaid(Button expand, ScrollViewer document)
    {
        static Rect Bounds(FrameworkElement child, FrameworkElement parent)
        {
            return child.TransformToVisual(parent).TransformBounds(new(0, 0, child.ActualWidth, child.ActualHeight));
        }

        Grid? Popup()
        {
            return VisualTreeHelper.GetOpenPopupsForXamlRoot(expand.XamlRoot).SelectMany(p => Visuals<Grid>(p.Child))
                .FirstOrDefault(grid => AutomationProperties.GetAutomationId(grid) == "MarkdownMermaidExpandedView");
        }

        await WaitFor(() => document.ScrollableHeight > 100, () => "The viewer did not lay out the long document.");
        document.ChangeView(null, 100, null, true);
        await WaitFor(() => Math.Abs(document.VerticalOffset - 100) <= 1, () => "The viewer did not scroll to the diagram.");
        Check(expand.Focus(FocusState.Keyboard), "Keyboard focus could not reach Expand.");
        var offset = document.VerticalOffset;
        Invoke(expand);
        await WaitFor(() => Popup() is { IsLoaded: true }, () => "Expand did not open the diagram viewer.");
        var popup = Popup()!;

        T Part<T>(string name)
            where T : FrameworkElement
        {
            return Visuals<T>(popup).Single(element => AutomationProperties.GetAutomationId(element) == "MarkdownMermaid" + name);
        }

        var viewport = Part<ScrollViewer>("Viewport");
        var diagram = Part<Image>("ExpandedDiagram");
        var panel = Part<Border>("Panel");
        var title = Part<TextBlock>("Title");
        var close = Part<Button>("Close");
        double DisplayWidth() => diagram.ActualWidth * viewport.ZoomFactor;

        await WaitFor(
            () => diagram is { Source: WriteableBitmap, ActualWidth: > 0, ActualHeight: > 0 }
                  && viewport.ViewportWidth > 0
                  && viewport.ViewportHeight > 0
                  && DisplayWidth() <= viewport.ViewportWidth + 2
                  && diagram.ActualHeight * viewport.ZoomFactor <= viewport.ViewportHeight + 2,
            () => "The expanded viewer did not initially fit the entire diagram.");
        var loader = ToolkitLocalization.StringResourceLoader;
        var authoredTitle = title.Text;
        try
        {
            ToolkitLocalization.StringResourceLoader = new MermaidTestStrings
            {
                Labels =
                {
                    ["MermaidExpand"] = "Open chart",
                    ["MermaidCloseAction"] = "Dismiss chart (Esc)",
                    ["MermaidViewport"] = "Chart canvas",
                },
            };
            await WaitFor(
                () => Equals(ToolTipService.GetToolTip(expand), "Open chart")
                      && AutomationProperties.GetName(close) == "Dismiss chart (Esc)"
                      && AutomationProperties.GetName(viewport) == "Chart canvas",
                () => "Mermaid strings did not refresh in the preview and open panel.");
            Check(title.Text == authoredTitle, "Localizing the diagram controls replaced the title.");
        }
        finally
        {
            ToolkitLocalization.StringResourceLoader = loader;
        }

        Check(popup.Background is not null, "The expanded diagram lost its backdrop.");
        if (popup.ActualWidth >= 640 && popup.ActualHeight >= 400)
        {
            var frame = Bounds(panel, popup);
            Check(
                frame.Left >= 8
                && frame.Top >= 8
                && popup.ActualWidth - frame.Right >= 8
                && popup.ActualHeight - frame.Bottom >= 8
                && Math.Abs(frame.Left + frame.Right - popup.ActualWidth) <= 2
                && Math.Abs(frame.Top + frame.Bottom - popup.ActualHeight) <= 2,
                "The diagram panel was not centered with a visible inset on every side.");
        }

        var headerBottom = Bounds(viewport, panel).Top;
        var button = Bounds(close, panel);
        Check(
            title is { Visibility: Visibility.Visible, ActualWidth: > 0, ActualHeight: > 0 }
            && !string.IsNullOrWhiteSpace(title.Text)
            && Bounds(title, panel).Bottom <= headerBottom + 1
            && close is { Visibility: Visibility.Visible, IsEnabled: true, ActualWidth: > 0, ActualHeight: > 0 }
            && button.Left >= -1
            && button.Top >= -1
            && button.Right <= panel.ActualWidth + 1
            && button.Bottom <= headerBottom + 1, "The diagram title or Close button was missing or outside the panel header.");

        var fit = DisplayWidth();
        Invoke(Part<Button>("ZoomIn"));
        await WaitFor(() => DisplayWidth() > fit + 2, () => "Zoom in did not magnify the diagram.");
        var magnified = DisplayWidth();
        Invoke(Part<Button>("ZoomOut"));
        await WaitFor(() => DisplayWidth() < magnified - 2, () => "Zoom out did not reduce the diagram.");
        Invoke(Part<Button>("ActualSize"));
        await WaitFor(
            () => Math.Abs(viewport.ZoomFactor - 1) < 0.001 && viewport.ScrollableWidth > 0,
            () => "Actual size did not restore 100% zoom with horizontal panning.");
        var panTo = viewport.HorizontalOffset < viewport.ScrollableWidth / 2 ? viewport.ScrollableWidth : 0;
        viewport.ChangeView(panTo, null, null, true);
        await WaitFor(() => Math.Abs(viewport.HorizontalOffset - panTo) <= 2, () => "The expanded diagram could not pan.");
        Invoke(Part<Button>("Fit"));
        await WaitFor(
            () => Math.Abs(DisplayWidth() - fit) <= 2 && viewport.HorizontalOffset <= 2,
            () => "Fit did not restore the full diagram after panning.");
        Check(close.KeyboardAccelerators.Any(key => key.Key == VirtualKey.Escape), "The expanded view lost its Escape shortcut.");
        Check(close.Focus(FocusState.Keyboard), "Keyboard focus could not reach Close.");
        Invoke(close);
        await WaitFor(() => Popup() is null, () => "Close left the expanded diagram open.");
        await WaitFor(
            () => Equals(FocusManager.GetFocusedElement(expand.XamlRoot), expand),
            () => "Closing the expanded diagram did not return keyboard focus to Expand.");
        Check(Math.Abs(document.VerticalOffset - offset) <= 1, "Closing the expanded diagram moved the document.");
    }

    private static async Task VerifyLocalizedMermaidError(MarkdownEditor viewer)
    {
        var error = Visuals<TextBlock>(viewer).Single(label => AutomationProperties.GetAutomationId(label) == "MarkdownMermaidError");
        var originalMessage = error.Text;
        var loader = ToolkitLocalization.StringResourceLoader;
        var test = new MermaidTestStrings
        {
            Labels =
            {
                ["MermaidErrorAtLine"] = "Source position {0}. {1}", ["MermaidErrorAtColumn"] = "Source position {0}/{1}. {2}",
            },
        };
        try
        {
            ToolkitLocalization.StringResourceLoader = test;
            await WaitFor(
                () => error.Text.StartsWith("Source position ", StringComparison.Ordinal),
                () => "The existing Mermaid error did not update from the custom string loader.");
            test.Labels["MermaidErrorAtLine"] = "{";
            test.Labels["MermaidErrorAtColumn"] = "{9}";
            ToolkitLocalization.InvalidateStringResources();
            await WaitFor(
                () => error.Text == originalMessage, () => "Invalid Mermaid resource formats did not fall back to the original message.");
        }
        finally
        {
            ToolkitLocalization.StringResourceLoader = loader;
        }
    }

    private sealed class MermaidTestStrings : IStringResourceLoader
    {
        internal Dictionary<string, string> Labels { get; } = new(StringComparer.Ordinal);

        public string? GetString(string catalogName, string key) =>
            catalogName == "JPSoftworks.DesktopToolkit.Markdown.Mermaid" ? this.Labels.GetValueOrDefault(key) : null;
    }
}
