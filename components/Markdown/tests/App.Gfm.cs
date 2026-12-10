// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Xml.Linq;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

public partial class App
{
    private async Task ViewerRendersGfmExamples()
    {
        var viewer = new MarkdownViewer { Width = 320 };
        this._window.Content = viewer;
        await WaitFor(() => viewer.IsLoaded, () => "The GFM viewer did not load.");
        viewer.ApplyTemplate();
        var reader = await WaitForReader(viewer);
        var failures = new List<string>();
        var total = 0;
        var compared = 0;
        foreach (var sample in GfmExample.All)
        {
            total++;
            try
            {
                var snapshot = MarkdownDocumentSnapshot.Parse(sample.Markdown);
                viewer.Document = snapshot;
                _ = snapshot.Outline.Count;
                if (sample.CompareInlines && CompareInlineExample(reader.Session.Document, sample.Html))
                {
                    compared++;
                }
            }
            catch (Exception ex)
            {
                failures.Add($"GFM {sample.Number} ({sample.Section}): {ex.Message}");
            }
        }

        Console.WriteLine($"Checked {total} GFM examples, including {compared} native inline comparisons.");
        Check(failures.Count == 0, string.Join("\n", failures));
        Check(total == 672 && compared == 157, $"Unexpected corpus coverage: {total} inputs, {compared} inline comparisons.");
    }

    private static bool CompareInlineExample(MarkdownCanvasDocument canvas, string html)
    {
        XElement expected;
        try
        {
            expected = XElement.Parse("<root>" + html + "</root>", LoadOptions.PreserveWhitespace);
        }
        catch (System.Xml.XmlException)
        {
            return false;
        }

        if (expected.Elements().Count() != 1
            || expected.Elements().Single() is not { Name.LocalName: "p" } paragraph
            || paragraph.Descendants().Any(e => e.Name.LocalName is not ("strong" or "em" or "del" or "code" or "br")))
        {
            return false;
        }

        var expectedText = new List<(char Value, MarkdownStyle Style)>();
        var actualText = new List<(char Value, MarkdownStyle Style)>();

        void FromHtml(XElement parent, MarkdownStyle inherited)
        {
            foreach (var node in parent.Nodes())
            {
                if (node is XText literal)
                {
                    var value = literal.Value;
                    if (node.PreviousNode is XElement { Name.LocalName: "br" } && value.StartsWith('\n'))
                    {
                        value = value[1..];
                    }

                    expectedText.AddRange(value.Replace('\n', ' ').Select(c => (c, inherited)));
                }
                else if (node is XElement { Name.LocalName: "br" })
                {
                    expectedText.Add(('\n', inherited));
                }
                else if (node is XElement child)
                {
                    var style = child.Name.LocalName switch
                    {
                        "strong" => MarkdownStyle.Bold,
                        "em" => MarkdownStyle.Italic,
                        "code" => MarkdownStyle.Code,
                        "del" => MarkdownStyle.Strike,
                        _ => MarkdownStyle.Plain,
                    };
                    FromHtml(child, inherited | style);
                }
            }
        }

        FromHtml(paragraph, MarkdownStyle.Plain);
        foreach (var run in canvas.Parts.Single().Runs)
        {
            var flags = run.Style & (MarkdownStyle.Bold | MarkdownStyle.Italic | MarkdownStyle.Strike | MarkdownStyle.Code);
            actualText.AddRange(run.Text.Select(c => (c, flags)));
        }

        Check(actualText.SequenceEqual(expectedText), $"Native text or formatting differed from {html.TrimEnd()}.");
        return true;
    }
}
