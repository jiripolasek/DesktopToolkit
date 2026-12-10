// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Markdig.Extensions.Tables;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

public partial class App
{
    private static async Task AlignedHeaderAndBadgeLabels()
    {
        const string source = "<div align='center'>\n\n<p><img src='icon.png'></p>\n\n<h1>Title<br/>Subtitle</h1>\n\n"
                              + "[![Badge](label.svg)](#link)\n\n<div align='right'><p>Right</p><p align='left'>Left</p></div>\n\n</div>\n\nOutside";
        var doc = new MarkdownCanvasDocument(MarkdownDocumentSnapshot.Parse(source), editing: true);
        Check(
            doc.Parts.Select(p => p.Alignment).SequenceEqual(
                new TableColumnAlign?[]
                {
                    TableColumnAlign.Center, TableColumnAlign.Center, TableColumnAlign.Center, TableColumnAlign.Right,
                    TableColumnAlign.Left, null
                })
            && doc.Parts[1].Text == "Title\nSubtitle"
            && doc.Parts[2].Markup.Any(m => m.Address == "#link"), "An HTML wrapper lost its title, image link, or scoped alignment.");
        await SkiaBadgeLabels();
        Console.WriteLine("PASS AlignedHeaderAndBadgeLabels");
    }

    private async Task ViewerRendersQuotesAlertsAndDivs()
    {
        const string source = "<div align='center'>\n\n## Middle\n\n> [!NOTE]\n> A **bold** body.\n\n</div>\n\n"
                              + "<div title='align=left' align=right>Read &amp; write</div>\n\n> [!CUSTOM]\n> Text\n\n"
                              + "<div><span>Preserve me</span></div>";
        var viewer = new MarkdownViewer { Text = source };
        this._window.Content = viewer;
        await WaitFor(() => viewer.IsLoaded, () => "Block viewer did not load.");
        var reader = await WaitForReader(viewer);
        var boxes = reader.Layout!.Boxes;
        Check(
            boxes[0].Part.Alignment == TableColumnAlign.Center && reader.Layout.AlertTitles.Any(t => t.Label == "Note"),
            "The div alignment or alert title was lost.");
        var bold = boxes.Single(box => box.Part.Text.Contains("bold"));
        Check(
            bold.Origin.X > boxes[0].Bounds.Left && bold.Part.Runs.Any(r => r.Style.HasFlag(MarkdownStyle.Bold)),
            "Alert indentation or emphasis was lost.");
        Check(
            boxes.Any(box => box.Part is { Alignment: TableColumnAlign.Right, Text: "Read & write" })
            && reader.Layout.AlertTitles.Any(t => t.Label == "[!CUSTOM]")
            && boxes[^1].Part.Text == "Preserve me", "The HTML body or unrecognized alert was lost.");
        Check(viewer.ScrollToHeading(viewer.Document.Outline.Single()), "A heading inside a div lost its navigation target.");

        viewer = new MarkdownViewer { Text = "> [!NOTE]\n> - First item\n> - Second item" };
        this._window.Content = viewer;
        await WaitFor(() => viewer.IsLoaded, () => "List alert viewer did not load.");
        reader = await WaitForReader(viewer);
        var rows = reader.Layout!.Boxes;
        Check(
            reader.Layout.AlertTitles.Single().Label == "Note"
            && rows.Count == 2
            && rows[0].Part.Text == "First item"
            && rows[0].Part.Marker.Length > 0
            && rows[1].Bounds.Top > rows[0].Bounds.Bottom, "The alert lost its list or spacing.");
    }
}
