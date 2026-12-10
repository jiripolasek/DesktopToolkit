// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Markdig.Syntax;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Automation.Text;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Windows.ApplicationModel.DataTransfer;
using Windows.Foundation;
using Windows.System;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

public partial class App
{
    private async Task ReviewRegressions(MarkdownEditor editor)
    {
        this._window.Content = editor;
        var session = editor.Session;
        var failures = new List<string>();
        await Run(nameof(NestedQuoteEditing), NestedQuoteEditing);
        await Run(nameof(NestedFenceAndListEditing), NestedFenceAndListEditing);
        await Run(nameof(InlineBoundariesAndQuotedTables), InlineBoundariesAndQuotedTables);
        await Run(nameof(ContainerCommandsAndKeyboard), ContainerCommandsAndKeyboard);
        await Run(nameof(AutomationAcrossThreadsAndReparenting), AutomationAcrossThreadsAndReparenting);
        await Run(nameof(ViewerHtmlAndFootnoteBoundaries), ViewerHtmlAndFootnoteBoundaries);
        await Run(nameof(ImageLifetimeAndContentLimits), ImageLifetimeAndContentLimits);
        if (failures.Count != 0)
        {
            throw new InvalidOperationException(string.Join(Environment.NewLine, failures));
        }

        async Task Run(string name, Func<Task> test)
        {
            try
            {
                await test();
                Console.WriteLine("PASS " + name);
            }
            catch (Exception error)
            {
                failures.Add(name + " " + error);
                Console.Error.WriteLine("FAIL " + name + " " + error.Message);
            }
        }

        CanvasParagraph At(string text, int offset)
        {
            var part = session.Document.Parts.Single(p => p.Text == text);
            session.Select(part.Start + offset, part.Start + offset);
            return part;
        }

        Task NestedQuoteEditing()
        {
            foreach (var prefix in new[] { "> ", "> > ", "  > " })
            {
                var source = prefix + "first second";
                editor.Text = source;
                At("first second", 6);
                editor.HandleKey(VirtualKey.Enter, false, false);
                Check(
                    editor.Text == prefix + "first \n" + prefix.TrimEnd() + "\n" + prefix + "second"
                    && session.Document.Parts.All(p => p.Quote is not null), editor.Text);
                editor.Undo();
                Check(editor.Text == source, "Undo changed quote markers.");
            }

            editor.Text = "> [!TIP]\n> first second";
            At("first second", 6);
            editor.HandleKey(VirtualKey.Enter, false, false);
            Check(session.Document.Parts.Count(p => p.Kind == CanvasParagraphKind.Alert) == 2, editor.Text);
            editor.Text = "quotation";
            At("quotation", 3);
            Check(session.ChangeQuoteDepth(false) && session.ChangeQuoteDepth(false) && editor.Text == "> > quotation", editor.Text);
            Check(session.ChangeQuoteDepth(true) && editor.Text == "> quotation" && session.Selection.Active == 3, editor.Text);
            editor.HandleKey(VirtualKey.End, true, false);
            editor.HandleKey(VirtualKey.Enter, false, false);
            Check(session.Document.PartAt(session.Selection.Active) is { Length: 0, Quote: not null }, editor.Text);
            editor.HandleKey(VirtualKey.Enter, false, false);
            Check(session.Document.PartAt(session.Selection.Active) is { Length: 0, Quote: null }, editor.Text);
            editor.Text = "> First\n>\n> Second\n>\n> Third";
            At("Second", 1);
            Check(
                session.ChangeQuoteDepth(true)
                && editor.Text == "> First\n\nSecond\n\n> Third"
                && At("First", 0).Quote is not null
                && At("Second", 0).Quote is null
                && At("Third", 0).Quote is not null, editor.Text);
            editor.Text = "- Label\n\n  > First\n  >\n  > Second";
            At("Second", 0);
            Check(session.ChangeQuoteDepth(false) && At("Second", 0).Quote?.Parent?.Syntax is QuoteBlock, editor.Text);
            Check(
                session.ChangeQuoteDepth(true)
                && session.ChangeQuoteDepth(true)
                && At("Second", 0).Quote is null
                && At("Second", 0).Item == At("Label", 0).Item, editor.Text);
            return Task.CompletedTask;
        }

        Task NestedFenceAndListEditing()
        {
            foreach (var block in new[] { "  >", "  ~~~cs\n  ~~~" })
            {
                foreach (var key in new[] { VirtualKey.Back, VirtualKey.Delete })
                {
                    var source = "- Keep label\n\n" + block + "\n\nAfter";
                    editor.Text = source;
                    At("", 0);
                    editor.HandleKey(key, false, false);
                    Check(
                        editor.Text.StartsWith("- Keep label", StringComparison.Ordinal)
                        && session.Document.Parts.Any(p => p.Text == "After")
                        && !session.Document.Parts.Any(p => p.Quote is not null || p.Fence is not null), editor.Text);
                    editor.Undo();
                    Check(editor.Text == source, "Undo lost nested source.");
                }
            }

            editor.Text = "- Keep\n\n  ~~~cs\n  abcd\n  ~~~";
            At("abcd", 2);
            editor.HandleKey(VirtualKey.Enter, false, false);
            Check(editor.Text == "- Keep\n\n  ~~~cs\n  ab\n  cd\n  ~~~" && session.Document.Parts[^1].Text == "ab\ncd", editor.Text);
            editor.Text = "9. first second\n   - child\n10. last";
            At("first second", 6);
            editor.HandleKey(VirtualKey.Enter, false, false);
            Check(At("child", 0).Item?.Parent?.Parent == At("second", 0).Item, editor.Text);
            editor.Text = "1. first\n2. second";
            At("second", 0);
            editor.HandleKey(VirtualKey.Tab, false, false);
            Check(editor.Text == "1. first\n   1. second" && editor.Document.SyntaxTree![0] is ListBlock { IsLoose: false }, editor.Text);
            return Task.CompletedTask;
        }

        Task InlineBoundariesAndQuotedTables()
        {
            editor.Text = "**hello x**";
            At("hello x", 7);
            editor.HandleKey(VirtualKey.Back, false, false);
            Check(editor.Text == "**hello** " && session.Document.Parts[0].Runs[0].Style.HasFlag(MarkdownStyle.Bold), editor.Text);
            editor.Text = "## Heading";
            At("Heading", 4);
            editor.HandleKey(VirtualKey.Enter, false, true);
            Check(editor.Text == "## Head<br />ing" && session.Document.Parts is [{ Heading: 2 }], editor.Text);
            editor.Text = "";
            foreach (var letter in "&copy;")
            {
                session.Replace(letter.ToString(), typing: true);
            }

            Check(session.Document.Text == "&copy;", editor.Text);
            editor.Text = "> | Name | Value |\n> | --- | --- |\n> | a | b |";
            At("a", 0);
            session.Replace("X", typing: true);
            Check(editor.Text.EndsWith("> | Xa | b |", StringComparison.Ordinal) && At("Xa", 0).Column == 0, editor.Text);
            return Task.CompletedTask;
        }

        async Task AutomationAcrossThreadsAndReparenting()
        {
            var left = new Grid();
            var right = new Grid();
            this._window.Content = new Grid { Children = { left, right } };
            left.Children.Add(editor);
            editor.Text = "Document text\n\n| A |\n| --- |\n| B |";
            await WaitFor(() => editor.IsLoaded && editor.Layout?.Boxes.Count >= 3, () => "Editor did not arrange.");
            var peer = (MarkdownCanvasAutomationPeer)FrameworkElementAutomationPeer.CreatePeerForElement(editor)!;
            var result = await Task.Run(() =>
            {
                var range = peer.DocumentRange.FindText("Document", false, false);
                range.Select();
                range.GetBoundingRectangles(out var geometry);
                Check(geometry.Length >= 4 && geometry[2] > 0 && geometry[3] > 0, "The selected word has no visible bounds.");
                var hit = peer.RangeFromPoint(new Point(geometry[0] + geometry[2] / 2, geometry[1] + geometry[3] / 2));
                hit.ExpandToEnclosingUnit(TextUnit.Word);
                return (Selected: range.GetText(-1), Hit: hit.GetText(-1).TrimEnd(), Visible: peer.GetVisibleRanges().Length);
            });
            Check(result.Selected == "Document" && result.Hit == result.Selected && result.Visible > 0, result.ToString());
            var inputPeer = FrameworkElementAutomationPeer.CreatePeerForElement(editor.Input)!;
            Check(
                inputPeer.EventsSource == peer
                && inputPeer.GetPattern(PatternInterface.Text) is ITextProvider inputText
                && inputText.DocumentRange.GetText(-1) == session.Document.Text
                && peer.GetName().Length > 0, "The text input did not forward its events to the named editor.");
            var selection = session.Selection;
            left.Children.Remove(editor);
            right.Children.Add(editor);
            await WaitFor(() => editor.IsLoaded && editor.Layout?.Boxes.Count >= 3, () => "Editor lost its layout after a panel move.");
            Check(selection == session.Selection && peer.GetSelection()[0].GetText(-1) == "Document", "Panel move lost selection.");
            right.Children.Remove(editor);
            await WaitFor(() => editor.Layout is null, () => "Detached canvas was not released.");
            left.Children.Add(editor);
            await WaitFor(() => editor.Layout?.Boxes.Count >= 3, () => "Reloaded canvas did not draw.");
            session.Replace("New");
            Check(editor.Text.StartsWith("New text", StringComparison.Ordinal), editor.Text);
        }

        async Task ContainerCommandsAndKeyboard()
        {
            editor.Text = "Body";
            At("Body", 2);
            Check(
                session.ChangeDiv(false) && session.ChangeDiv(false) && editor.Text == "<div>\n\n<div>\n\nBody\n\n</div>\n\n</div>",
                editor.Text);
            Check(session.ChangeDiv(true) && editor.Text == "<div>\n\nBody\n\n</div>" && session.Selection.Active == 2, editor.Text);
            editor.Text = "> Before";
            At("Before", 2);
            editor.InsertTable();
            Check(session.Document.Parts.Any(p => p.Table is not null && p.Quote is not null), editor.Text);
            editor.Text = "<details open><summary>Outer</summary>Body</details>";
            At("Body", 1);
            editor.InsertCollapsibleSection();
            Check(
                session.Document.Disclosures.Count == 2 && session.Document.Disclosures[1].Parent == session.Document.Disclosures[0],
                editor.Text);
            editor.Text = string.Join("\n\n", Enumerable.Range(1, 45).Select(i => $"Line {i}"));
            editor.FocusDocument();
            await WaitFor(() => editor.Layout?.Boxes.Count == 45, () => "Long document did not arrange.");
            At("Line 1", 0);
            Check(
                editor.HandleKey(VirtualKey.PageDown, false, true) && session.Selection.Anchor == 0 && session.Selection.End > 6,
                "Page Down did not extend the selection.");
            Check(editor.HandleKey(VirtualKey.PageUp, false, false) && session.Selection.Empty, "Page Up did not collapse the selection.");
            Check(editor.HandleKey(VirtualKey.F10, false, true), "Keyboard menu was not handled.");
            await WaitFor(
                () => Microsoft.UI.Xaml.Media.VisualTreeHelper.GetOpenPopupsForXamlRoot(editor.XamlRoot)
                          .Count(p => Visuals<MenuFlyoutPresenter>(p.Child).Any())
                      == 1, () => "Expected one document menu.");
            var presenter = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetOpenPopupsForXamlRoot(editor.XamlRoot)
                .SelectMany(p => Visuals<MenuFlyoutPresenter>(p.Child)).Single();
            await WaitFor(
                () => presenter.Items.OfType<MenuFlyoutItem>().Any(i => AutomationProperties.GetAutomationId(i) == "CanvasCopy"),
                () => "The popup did not contain the document clipboard commands.");
            Check(
                editor.Input.ContextFlyout?.IsOpen != true && editor.Input.SelectionFlyout?.IsOpen != true,
                "The native input opened a competing menu.");
            foreach (var popup in Microsoft.UI.Xaml.Media.VisualTreeHelper.GetOpenPopupsForXamlRoot(editor.XamlRoot))
            {
                popup.IsOpen = false;
            }
        }

        async Task ViewerHtmlAndFootnoteBoundaries()
        {
            var viewer = new MarkdownViewer { Text = "<a href=\"mailto:x\">x</a>" };
            this._window.Content = viewer;
            var reader = await WaitForReader(viewer);
            var part = reader.Layout!.Boxes.Single().Part;
            Check(
                part.Markup.Single(m => m.Address is not null).Address == "mailto:x" && part.Text == "x", "HTML mail link lost its label.");
            viewer.Text = "<div>\n\n<details open>\n<summary>Summary</summary>\n\n</div>\n\n</details>\n\nAfter";
            await WaitForReader(viewer);
            Check(reader.Session.Document.Text.Contains("After"), "A split div lost its trailing paragraph.");
            viewer.Text = "<details open><summary>Summary</summary>Unique prose</details>\n\nAfter[^a].\n\n[^a]: Footnote.";
            await WaitForReader(viewer);
            Check(
                reader.Layout!.Boxes.Count(b => b.Part.Text.Contains("Unique prose")) == 1, "The footnote duplicated the disclosure body.");
            viewer.Text = "<div><b>Visible</b></div>\n\n<table><tr><td>Native cell</td></tr></table>";
            await WaitForReader(viewer);
            Check(
                reader.Layout!.Boxes.Single(b => b.Part.Text == "Native cell").Part.Cell is not null, "HTML did not produce a table cell.");
        }

        async Task ImageLifetimeAndContentLimits()
        {
            const string ordinary = "<div><p><em>text</em></p></div>";
            Check(
                MarkdownContentLimits.ParseHtml(ordinary) is not null
                && MarkdownContentLimits.ParseHtml(ordinary, maxDepth: 2) is null
                && !MarkdownContentLimits.FitsTable(300, 250)
                && MarkdownContentLimits.FitsRaster(8192, 4096)
                && !MarkdownContentLimits.FitsRaster(8193, 4096), "Resource budget was ignored.");
            using var svg = new MemoryStream("<svg><g><path /></g></svg>"u8.ToArray());
            MarkdownContentLimits.CheckSvg(svg, default);
            var rejected = false;
            try
            {
                MarkdownContentLimits.CheckSvg(svg, default, maxNodes: 2);
            }
            catch (InvalidDataException)
            {
                rejected = true;
            }

            Check(rejected, "SVG node budget was ignored.");
            var basis = new Uri("file:///C:/docs/readme.md");
            Check(
                MarkdownMedia.Resolve("icons/sample%20icon.png", basis, true)?.LocalPath
                    .EndsWith("sample icon.png", StringComparison.Ordinal)
                == true
                && MarkdownMedia.Resolve("icons%2fsample.png", basis, true) is null, "Local assets lost their path boundaries.");
            const string missing = "![Unavailable](missing-clipboard-review.png)";
            var unavailable = new MarkdownClipboard("", missing, "missing-clipboard-review.png");
            var clipboard = (await unavailable.PackageAsync(basis, MarkdownFeatures.GitHub, null)).GetView();
            Check(
                !clipboard.Contains(StandardDataFormats.Bitmap) && await MarkdownClipboard.ReadMarkdownAsync(clipboard) == missing,
                "An unavailable image lost its Markdown clipboard format.");
            var loads = 0;
            var viewer = new MarkdownViewer
            {
                Configuration = new()
                {
                    OpenImageAsync = (_, _) =>
                    {
                        loads++;
                        return Task.FromResult<Stream?>(File.OpenRead(Path.Combine(AppContext.BaseDirectory, "Assets", "StoreLogo.png")));
                    }
                },
                Text = "First\n\n![Icon](logo.png)"
            };
            this._window.Content = viewer;
            var reader = await WaitForReader(viewer);

            Microsoft.Graphics.Canvas.CanvasBitmap? Picture()
            {
                return ReaderPictures(reader).FirstOrDefault() is { } p ? reader.LoadedImage(p.Image) : null;
            }

            await WaitFor(() => Picture() is not null, () => $"Custom image did not decode after {loads} requests.");
            var original = Picture();
            viewer.Text = "Changed\n\n![Icon](logo.png)";
            await WaitForReader(viewer);
            Check(original == Picture(), "An unrelated edit discarded the decoded image.");
            Check(loads == 1, $"Expected one image load, saw {loads}.");
        }
    }
}
