// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Automation.Text;
using Windows.ApplicationModel.DataTransfer;
using Windows.Foundation;
using Windows.System;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

public partial class App
{
    private const string CanvasSample
        = "## Survey\r\n\r\nRead [field notes](https://example.org) and ![logo](ms-appx:///Assets/StoreLogo.png) here.\r\n\r\n"
          + "| Key | Observation |\r\n| --- | --- |\r\n| A | **cold**<br />[hedge](https://example.org) |\r\n\r\n"
          + "~~~mermaid config\r\nflowchart LR\r\n  A --> B\r\n~~~";

    private async Task WithCanvas(Func<MarkdownEditor, Task> scenario)
    {
        var editor = new MarkdownEditor { Text = CanvasSample, Width = 430, Height = 360 };
        this._window.Content = editor;
        await WaitFor(() => editor.Layout is { Boxes.Count: >= 6 }, () => "Win2D did not arrange the document.");
        await scenario(editor);
    }

    private async Task CanvasEditing(MarkdownEditor view)
    {
        var s = view.Session;
        Check(
            view.Text == CanvasSample && s.Document.Parts.Single(p => p.FenceInfo == "mermaid").Text.Contains("  A --> B"),
            "Fence language or source was lost.");
        var prose = s.Document.Parts[1];
        var cell = s.Document.Parts.Single(p => p.Table is not null && p.Row == 1 && p.Column == 1);
        Check(
            cell.Text == "cold\nhedge" && cell.Runs[0].Style.HasFlag(MarkdownStyle.Bold),
            "Rich table projection lost formatting or a break.");
        var layout = view.Layout!;

        Point InCharacter(int position, bool last = false)
        {
            var r = layout.Rectangles(position, position + 1).Single();
            return new(r.X + r.Width * (last ? .8 : .2), r.Y + r.Height / 2);
        }

        var first = prose.Start + 2;
        var end = cell.Start + cell.Text.IndexOf("hedge", StringComparison.Ordinal) + 2;
        view.SelectPoint(InCharacter(first), false);
        view.SelectPoint(InCharacter(end - 1, true), true);
        Check(s.Selection == new CanvasSelection(first, end), $"Cross-table drag selected {s.Selection}.");
        Check(
            s.Copy()!.Text.StartsWith("ad field notes", StringComparison.Ordinal)
            && s.Copy()!.Text.EndsWith("cold\r\nhe", StringComparison.Ordinal), "Cross-table selection copied the wrong fragment.");
        s.Replace("selected");
        Check(
            view.Text.Contains("Re selected", StringComparison.Ordinal) || view.Text.Contains("Reselected", StringComparison.Ordinal),
            view.Text);
        Check(
            view.Text.Contains("| --- | --- |")
            && view.Text.Contains("[dge](https://example.org)")
            && view.Text.EndsWith("  A --> B\r\n~~~"), view.Text);
        view.Undo();
        Check(
            view.Text == CanvasSample && s.Selection == new CanvasSelection(first, end),
            "One undo did not restore source and directed selection.");
        Console.WriteLine("PASS CanvasCrossTableSelectionAndUndo");

        var imageAt = s.Document.Text.IndexOf('\uFFFC');
        view.SelectPoint(InCharacter(imageAt), false);
        var image = s.Copy()!;
        Check(
            s.Selection == new CanvasSelection(imageAt, imageAt + 1)
            && image.Text == string.Empty
            && image.Markdown == "![logo](ms-appx:///Assets/StoreLogo.png)", "The picture included nearby text.");
        var data = image.Package(null).GetView();
        Check(
            data.Contains(MarkdownClipboard.ImageSourceFormat) && !data.Contains(StandardDataFormats.Text),
            "Picture clipboard advertised adjacent text.");
        var dest = s.Document.Parts.Single(p => p.Table is not null && p.Row == 1 && p.Column == 0).End;
        s.Select(dest, dest);
        await view.PasteAsync(data);
        Check(view.Text.Contains("| A![logo](ms-appx:///Assets/StoreLogo.png) |"), view.Text);
        view.Undo();
        var link = s.Document.Text.IndexOf("field notes", StringComparison.Ordinal);
        s.Select(link + 2, link + 5);
        Check(s.Copy() is { Text: "eld", Markdown: "eld" }, "Partial link selection included the URL.");
        var sourcePosition = s.Document.Parts[1].End;
        var caret = layout.Caret(s.Document, sourcePosition);
        var margin = layout.Hit(new(600, caret.Y + caret.Height / 2));
        Check(margin.Position == sourcePosition, "Right margin did not resolve to the end of the paragraph.");
        Console.WriteLine("PASS CanvasImageAndPartialLinkClipboard");

        var from = s.Document.Text.IndexOf("cold", StringComparison.Ordinal);
        s.Select(from, from + 4);
        s.BeginComposition();
        s.Compose("\u306B", false);
        Check(view.Text == CanvasSample && s.Document.Text.Contains('\u306B'), "IME preview changed the saved document.");
        s.CancelComposition();
        Check(
            view.Text == CanvasSample && s.Selection == new CanvasSelection(from, from + 4),
            "IME cancellation lost the replacement selection.");
        s.BeginComposition();
        s.Compose("\u306B", false);
        s.Compose("\u65E5\u672C", true);
        Check(view.Text.Contains("\u65E5\u672C") && !view.Text.Contains("cold"), "IME commit lost its replacement range.");
        view.Undo();
        Check(view.Text == CanvasSample && s.Selection == new CanvasSelection(from, from + 4), "IME commit was not one undo.");
        view.Input.Focus(FocusState.Programmatic);
        s.Select(from + 2, from + 2);
        view.Input.Text = "z";
        await WaitFor(
            () => view.Text.Contains("**cozld**"),
            () => $"Native input [{view.Input.Text}] at {s.Selection}, composing {s.IsComposing}, reached {view.Text}");
        view.Undo();
        Check(view.Text == CanvasSample, "Native input undo changed the source.");
        view.IsReadOnly = true;
        view.HandleKey(VirtualKey.Delete, false, false);
        Check(view.Text == CanvasSample, "The viewer accepted a destructive key.");
        view.IsReadOnly = false;
        Console.WriteLine("PASS CanvasNativeInputAndComposition");

        var peer = (MarkdownCanvasAutomationPeer)FrameworkElementAutomationPeer.CreatePeerForElement(view)!;
        var provider = (ITextProvider)peer.GetPattern(PatternInterface.Text);
        var whole = provider.DocumentRange;
        Check(whole.GetText(-1) == s.Document.Text, "Automation exposed a different document.");
        var label = whole.FindText("field notes", false, false);
        label.MoveEndpointByUnit(TextPatternRangeEndpoint.Start, TextUnit.Character, 2);
        label.MoveEndpointByUnit(TextPatternRangeEndpoint.End, TextUnit.Character, -6);
        label.Select();
        Check(
            provider.GetSelection().Single().GetText(-1) == "eld" && s.Copy()!.Text == "eld", "Automation and editor selection diverged.");
        label.GetBoundingRectangles(out var rects);
        Check(rects.Length >= 4 && rects[2] > 0 && rects[3] > 0, "Automation selection has no bounds.");
        var tablePeer = peer.Nodes.Single(n => n.Kind == AutomationControlType.Table);
        var grid = (IGridProvider)tablePeer.GetPattern(PatternInterface.Grid);
        Check(
            grid.RowCount == 2 && grid.ColumnCount == 2 && provider.RangeFromChild(grid.GetItem(1, 1)).GetText(-1) == "cold\nhedge",
            "Automation could not address the table cell.");
        var picPeer = peer.Nodes.Single(n => n.Kind == AutomationControlType.Image);
        Check(
            picPeer.GetName() == "logo" && ((ITextChildProvider)picPeer).TextRange.GetText(-1) == "\uFFFC",
            "Automation lost the picture and alt text.");
        Console.WriteLine("PASS CanvasAccessibilityRangesAndTable");

        var preserved = s.Document.Source;
        view.Width = 265;
        await WaitFor(() => view.Layout!.Boxes.First(b => b.Part.Table is not null).Bounds.Right < 200, () => "Table did not reflow.");
        Check(s.Document.Source == preserved, "Resizing rewrote the document.");
    }

    private void CanvasCorpus(MarkdownEditor view)
    {
        var errors = new List<string>();
        var count = 0;
        var compared = 0;
        var blocks = 0;
        var edit = new MarkdownCanvasSession();
        foreach (var sample in GfmExample.All)
        {
            var source = sample.Markdown;
            count++;
            try
            {
                var doc = new MarkdownCanvasDocument(MarkdownDocumentSnapshot.Parse(source));
                view.Layout!.Arrange(doc, 320);
                Check(doc.Source == source && view.Layout.Boxes.Count == doc.Parts.Count, "Source or layout dropped a part.");
                edit.Load("Probe.\n\n" + source);
                edit.Select(0, 5);
                edit.Replace("Edited");
                Check(edit.Document.Source == "Edited.\n\n" + source, "Adjacent edit changed original source.");
                edit.Undo(false);
                Check(edit.Document.Source == "Probe.\n\n" + source, "Undo changed original source.");
                if (sample.CompareBlocks && CompareCanvasHtml(doc, sample.Html, sample.Section == "Autolinks"))
                {
                    blocks++;
                }

                if (sample.CompareInlines && CompareInlineExample(doc, sample.Html))
                {
                    compared++;
                }
            }
            catch (Exception ex)
            {
                errors.Add($"{sample.Number} ({sample.Section}): {ex.Message}");
            }
        }

        view.Layout!.Arrange(view.Session.Document, view.ActualWidth);
        Console.WriteLine(
            $"Canvas checked {count} GFM examples and {compared} inline rendering comparisons; {blocks} complete HTML comparisons.");
        Check(errors.Count == 0, string.Join("\n", errors));
        Check(count == 672 && compared == 157 && blocks == 604, "Canvas fixture count changed.");
        Console.WriteLine("PASS CanvasGfmSourceAndRendering");
    }
}
