// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Windows.System;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

public partial class App
{
    private async Task CanvasReadmeAndCommands(MarkdownEditor view)
    {
        using var reader = new StreamReader(typeof(App).Assembly.GetManifestResourceStream("ToolkitReadme.md")!);
        var readme = await reader.ReadToEndAsync();
        var session = view.Session;
        // Keep the corpus offline, including remote badge images.
        var parsed = new MarkdownCanvasDocument(MarkdownDocumentSnapshot.Parse(readme));
        view.Layout!.Arrange(parsed, 540);
        Check(
            parsed.Parts.Any(p => p.Heading == 1 && p.Text.Contains("Desktop Toolkit"))
            && parsed.Parts.Any(p =>
                p.Table is not null
                && p.Runs.Any(r => r.Image?.Url?.Contains("shields.io") == true)
                && p.Markup.Any(g => g.Address?.Contains("nuget.org") == true)),
            "The toolkit README lost an HTML heading or linked package badge.");
        Check(
            parsed.Parts.Any(p => p.Table is not null && p.Runs.Any(r => r.Image?.Url?.EndsWith(".svg") == true)),
            "The package table lost an SVG icon.");
        session.Load("before [**notes**](guide.md \"title\") after");
        var label = session.Document.Text.IndexOf("notes", StringComparison.Ordinal);
        session.Select(label + 2, label + 2);
        var link = MarkdownElementEdit.ForCanvas(MarkdownElementKind.Link, session);
        Check(
            link.Existing && link.Label == "notes" && link.Address == "guide.md" && link.Title == "title",
            "The link dialog read the wrong properties.");
        session.ApplyElement(link, link.LinkMarkup(false, "notes", "updated.md", "title"));
        Check(
            view.Text == "before [**notes**](updated.md \"title\") after",
            "Editing the destination dropped formatting from the link label.");
        view.Undo();
        view.InsertTable();
        Check(
            session.Document.Parts.Count(p => p.Table is not null) == 4 && session.Copy()?.Text == "Column 1",
            "Insert table did not select its first header.");
        session.Replace("Name");
        Check(view.Text.Contains("| Name | Column 2 |"), view.Text);
        foreach (var fence in new[] { "~~~csharp\nvar x = 1;", "~~~csharp\nvar x = 1;\n~~~" })
        {
            view.Text = fence;
            view.SetCaretFromSourceOffset(fence.IndexOf("var", StringComparison.Ordinal));
            view.InsertTable();
            Check(
                session.Copy()?.Text == "Column 1"
                && session.Document.Parts.Single(p => p.Fence is not null).Text == "var x = 1;"
                && (fence.EndsWith("~~~", StringComparison.Ordinal)
                    ? view.Text.StartsWith(fence, StringComparison.Ordinal)
                    : view.Text.EndsWith(fence, StringComparison.Ordinal)),
                "Inserting a table beside a fence changed the code or selected the wrong block.");
            view.Undo();
            Check(view.Text == fence, "Undo did not restore the original fence.");
        }

        view.Text = "| A | B | C |\n|---|---|---|\n| Q |";
        var missing = session.Document.Parts.Last();
        session.Select(missing.Start, missing.End);
        session.Replace("New");
        Check(
            session.Document.Parts[^1].Text == "New"
            && session.Document.Parts[^2].Text.Length == 0
            && session.Document.Parts[^3].Text == "Q", "Typing in an omitted cell changed another column: " + view.Text);
        view.Text = "| ![only](img.png) |\n| --- |";
        session.Select(0, 1);
        session.Delete(false);
        Check(view.Text == "|  |\n| --- |", "Deleting the sole image also removed its table.");
        view.Undo();
        view.HandleKey(VirtualKey.A, true, false);
        view.HandleKey(VirtualKey.Delete, false, false);
        Check(view.Text.Length == 0, "Explicit Select All left the table behind.");
        view.Undo();
        var previous = view.Text;
        view.ReplaceSource(readme);
        Check(view.Text == readme, "Source mode changed README line endings.");
        view.Undo();
        Check(view.Text == previous, "Source mode did not create one undo step.");
        var device = Microsoft.Graphics.Canvas.CanvasDevice.GetSharedDevice();
        using var stream = new Windows.Storage.Streams.InMemoryRandomAccessStream();
        using (var writer = new Windows.Storage.Streams.DataWriter(stream))
        {
            writer.WriteString(
                "<svg xmlns='http://www.w3.org/2000/svg' width='80' height='20'><rect width='80' height='20' fill='red'/></svg>");
            await writer.StoreAsync();
            writer.DetachStream();
        }

        stream.Seek(0);
        using var svg = (await WindowsSvgRenderer.Instance.RenderAsync(stream.AsStreamForRead(), new())).ToCanvasBitmap(device);
        Check(
            svg.SizeInPixels.Width == 80 && svg.SizeInPixels.Height == 20 && svg.GetPixelColors()[0].R == 255,
            "The native SVG decoder lost pixels or aspect ratio.");
        Console.WriteLine("PASS CanvasToolkitReadmeCommandsAndSvg");
    }

    private void CanvasHtmlAndMovement(MarkdownEditor view)
    {
        const string source = "# Start\r\n\r\nGo to [Start](#start). ![pin](badge.png)\r\n\r\n"
                              + "<table data-owner='readme'>\r\n<tr><th rowspan='2'>Kind</th><th colspan='2'>Survey</th></tr>\r\n"
                              + "<tr><td><b>Snow</b><br />&amp; ice</td><td><a href='guide.md'><img src='logo.png' alt='Guide'></a></td></tr>\r\n</table>\r\n\r\n"
                              + "~~~mermaid title\r\nflowchart LR\r\n  A --> B\r\n~~~";
        view.Text = source;
        var s = view.Session;
        var doc = s.Document;
        var layout = view.Layout!;
        var cells = doc.Parts.Where(p => p.Table is not null).ToArray();
        Check(
            cells.Length == 4
            && cells[0].RowSpan == 2
            && cells[1].ColumnSpan == 2
            && cells[2].Text == "Snow\n& ice"
            && cells[3].Runs.Single().Image is { Label: "Guide", Url: "logo.png" },
            "HTML table, badge, or cell text was projected incorrectly.");
        var first = layout.Boxes.Single(b => b.Part == cells[0]).Bounds;
        var last = layout.Boxes.Single(b => b.Part == cells[3]).Bounds;
        Check(
            Math.Abs(first.Bottom - last.Bottom) < .01 && layout.Hit(new(first.X + 10, last.Y + 3)).Part == cells[0],
            "Merged-cell geometry did not match hit testing.");
        var peer = (MarkdownCanvasAutomationPeer)FrameworkElementAutomationPeer.CreatePeerForElement(view)!;
        var grid = (IGridProvider)peer.Nodes.Single(n => n.Kind == AutomationControlType.Table);
        Check(
            grid.RowCount == 2
            && grid.ColumnCount == 3
            && peer.RangeFromChild(grid.GetItem(1, 0)).GetText(-1) == "Kind"
            && peer.RangeFromChild(grid.GetItem(0, 2)).GetText(-1) == "Survey",
            "Merged coordinates have different accessible and visual owners.");
        s.Select(cells[2].Start, cells[2].Start + 4);
        s.Replace("Rain & hail");
        Check(view.Text == source.Replace("<b>Snow</b>", "<b>Rain &amp; hail</b>"), view.Text);
        view.Undo();
        s.Select(cells[2].Start, cells[2].Start + 4);
        view.ToggleBold();
        Check(view.Text == source.Replace("<b>Snow</b>", "Snow"), view.Text);
        view.Undo();
        var image = doc.Text.IndexOf('\uFFFC');
        s.Select(image, image + 1);
        Check(s.MoveImage(cells[2].End, true), "The Markdown image did not move into an HTML cell.");
        Check(
            !view.Text.Contains("![pin]")
            && view.Text.Contains("ice<img src=\"badge.png\" alt=\"pin\"")
            && view.Text.EndsWith("  A --> B\r\n~~~"), view.Text);
        view.Undo();
        Check(view.Text == source && s.Selection == new CanvasSelection(image, image + 1), "Undo lost the original image or selection.");
        var badge = peer.Nodes.Single(n => n.Kind == AutomationControlType.Hyperlink && n.Start == cells[3].Start);
        Check(badge.GetPattern(PatternInterface.Invoke) is IInvokeProvider, "The badge link has no accessible action.");
        Check(view.ScrollToHeading(view.Document.Outline[0]) && s.Selection.Active == 0, "The outline did not reach the heading.");
        Console.WriteLine("PASS CanvasMergedHtmlTableAndImageMove");
    }

    private void CanvasKeyboard(MarkdownEditor view)
    {
        const string source = "- First\n- [x] **Second**";
        view.Text = source;
        var s = view.Session;
        s.Select(s.Document.Text.Length, s.Document.Text.Length);
        view.HandleKey(VirtualKey.Tab, false, false);
        Check(view.Text == "- First\n  - [x] **Second**", view.Text);
        view.HandleKey(VirtualKey.Tab, false, true);
        Check(view.Text == source, view.Text);
        view.HandleKey(VirtualKey.Enter, false, false);
        Check(view.Text == source + "\n- [ ] " && s.Document.PartAt(s.Selection.Active).TaskOffset >= 0, view.Text);
        s.Replace("Third");
        Check(view.Text.EndsWith("\n- [ ] Third"), view.Text);
        view.Undo();
        view.HandleKey(VirtualKey.Enter, false, false);
        s.Replace("After");
        Check(
            view.Text.StartsWith(source) && view.Text.EndsWith("\n\nAfter") && s.Document.Parts[^1].Kind == CanvasParagraphKind.Paragraph,
            view.Text);
        view.Text = "| A | B |\r\n| --- | --- |\r\n| one | two |";
        var cell = s.Document.Parts[^1];
        s.Select(cell.End, cell.End);
        view.HandleKey(VirtualKey.Enter, false, true);
        s.Replace("next");
        Check(view.Text.EndsWith("| one | two<br />next |"), view.Text);
        view.HandleKey(VirtualKey.Enter, true, false);
        s.Replace("Outside");
        Check(view.Text.EndsWith("| one | two<br />next |\r\n\r\nOutside"), view.Text);
        view.Text = "~~~mermaid\n~~~";
        s.Select(0, 0);
        s.Replace("flowchart LR");
        Check(view.Text == "~~~mermaid\nflowchart LR\n~~~" && s.Selection.Active == "flowchart LR".Length, view.Text);
        view.Undo();
        Check(view.Text == "~~~mermaid\n~~~", "Undo lost the empty Mermaid block.");
        view.Text = "~~~mermaid options\nA\n~~~";
        s.Select(1, 1);
        s.Replace("\n~~~\nB");
        Check(
            view.Text == "~~~~mermaid options\nA\n~~~\nB\n~~~~" && s.Document.Parts.Count == 1,
            "A fence typed into diagram source closed the block.");
        view.Undo();
        Check(view.Text == "~~~mermaid options\nA\n~~~", "Undo changed the original diagram fence.");
        view.Text = "~~~mermaid";
        s.Replace("flowchart LR");
        Check(view.Text == "~~~mermaid\nflowchart LR", view.Text);
        view.Text = "[guide]: docs.md";
        s.Replace("Start here");
        Check(view.Text == "[guide]: docs.md\n\nStart here", "Typing in an apparently empty document corrupted a reference definition.");
        Console.WriteLine("PASS CanvasListTableAndFenceKeyboardEditing");
    }
}
