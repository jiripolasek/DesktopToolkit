// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Text;
using Microsoft.UI.Xaml.Controls;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;
using Windows.Storage.Streams;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

public partial class App
{
    private static DataPackage Browser(string html, string? text = null, string? origin = null, string before = "", string after = "")
    {
        var data = new DataPackage();
        if (text is not null)
        {
            data.SetText(text);
        }

        if (origin is null)
        {
            data.SetHtmlFormat(HtmlFormatHelper.CreateHtmlFormat(html));
            return data;
        }

        var prefix = "<html><body>" + before + "<!--StartFragment-->";
        var suffix = "<!--EndFragment-->" + after + "</body></html>";
        var header = "Version:1.0\r\nStartHTML:{0:D10}\r\nEndHTML:{1:D10}\r\nStartFragment:{2:D10}\r\nEndFragment:{3:D10}\r\nSourceURL:"
                     + origin
                     + "\r\n";
        var start = Encoding.UTF8.GetByteCount(string.Format(header, 0, 0, 0, 0));
        var begin = start + Encoding.UTF8.GetByteCount(prefix);
        var end = begin + Encoding.UTF8.GetByteCount(html);
        data.SetHtmlFormat(string.Format(header, start, end + Encoding.UTF8.GetByteCount(suffix), begin, end) + prefix + html + suffix);
        return data;
    }

    private static void CheckPasteUndo(MarkdownEditor editor, string source, CanvasSelection before)
    {
        var session = editor.Session;
        var pasted = editor.Text;
        var after = session.Selection;
        Check(pasted != source && session.CanUndo, "Paste did not create an edit.");
        editor.Undo();
        Check(
            editor.Text == source && session.Selection == before && !session.CanUndo,
            $"Undo did not restore source and selection {before}.");
        editor.Redo();
        Check(
            editor.Text == pasted && session.Selection == after && !session.CanRedo, "Redo did not restore the complete paste and caret.");
    }

    private MarkdownEditor ClipboardEditor()
    {
        var editor = new MarkdownEditor { Configuration = new MarkdownConfiguration() };
        this._window.Content = editor;
        return editor;
    }

    private static DataPackageView BrowserSelection()
    {
        return Browser(
            "<p><strong>bold</strong> and <a href='guide?q=1&amp;b=2'><em>guide</em></a></p>", "bold and guide",
            "https://example.org/docs/readme").GetView();
    }

    private async Task BrowserFormattingAndDirectedUndo()
    {
        var editor = this.ClipboardEditor();
        var s = editor.Session;
        const string url = "https://example.org/docs/guide?q=1&b=2";
        var browser = BrowserSelection();
        foreach (var source in new[]
                 {
                     "left old right", "| label |\r\n| --- |\r\n| left old right |",
                     "<table><tr><td id='keep'>left old right</td></tr></table>"
                 })
        {
            editor.LoadSource(source);
            var at = s.Document.Text.IndexOf("old", StringComparison.Ordinal);
            s.Select(at + 3, at);
            var before = s.Selection;
            var changes = 0;

            void Changed(object? sender, EventArgs args)
            {
                changes++;
            }

            editor.DocumentChanged += Changed;
            await editor.PasteAsync(browser);
            editor.DocumentChanged -= Changed;
            var part = s.Document.Parts.Single(p => p.Text.StartsWith("left"));
            Check(
                changes == 1
                && part.Text == "left bold and guide right"
                && part.Runs.Any(r => r.Text == "bold" && r.Style.HasFlag(MarkdownStyle.Bold))
                && part.Runs.Any(r => r.Text == "guide" && r.Style.HasFlag(MarkdownStyle.Italic))
                && part.Markup.Any(m => m.Address == url),
                $"Browser formatting, link or neighboring content lost in {editor.Text} ({changes} notifications).");
            CheckPasteUndo(editor, source, before);
        }

        editor.LoadSource("");
        await editor.PasteAsync(
            Browser(
                "caf\u00e9", "caf\u00e9", "https://example.org/docs/file", "<a href='guide'><strong>\U0001f600 outside ",
                " outside</strong></a>").GetView());
        var clipped = s.Document.Parts.Single();
        Check(
            clipped.Text == "caf\u00e9"
            && clipped.Runs.Any(r => r.Style.HasFlag(MarkdownStyle.Bold))
            && clipped.Markup.Any(g => g.Address == "https://example.org/docs/guide"), "Partial CF_HTML selection: " + editor.Text);
        Console.WriteLine("PASS BrowserFormattingAndDirectedUndo");
    }

    private async Task BrowserPastePoliciesAndLiteralCode()
    {
        var editor = this.ClipboardEditor();
        var s = editor.Session;
        var config = editor.Configuration!;
        var browser = BrowserSelection();
        editor.LoadSource("");
        await editor.PasteAsync(
            Browser(
                "<h2>Title</h2><p><span style='font-weight:700'>yes</span> "
                + "<code>2*3</code> <a href='tel:123'>label</a></p><ul><li>one</li><li>two</li></ul>").GetView());
        Check(
            s.Document.Parts.Any(p => p.Kind == CanvasParagraphKind.Heading && p.Text == "Title")
            && s.Document.Parts.Count(p => p.Kind == CanvasParagraphKind.List) == 2
            && s.Document.Parts.SelectMany(p => p.Runs).Any(r => r.Style.HasFlag(MarkdownStyle.Code) && r.Text == "2*3")
            && editor.Text.Contains("**yes**")
            && !editor.Text.Contains("tel:"), editor.Text);
        config.WriteFeatures &= ~(MarkdownFeatures.Strikethrough | MarkdownFeatures.Html);
        editor.LoadSource("");
        await editor.PasteAsync(Browser("<p><del>strike</del> <sup>two</sup> <em>yes</em></p>").GetView());
        Check(editor.Text == "strike two *yes*", editor.Text);
        config.WriteFeatures = MarkdownConfiguration.DefaultWriteFeatures;
        config.PasteOptions = MarkdownPasteOptions.None;
        editor.LoadSource("");
        await editor.PasteAsync(browser);
        Check(editor.Text == "bold and guide", editor.Text);
        config.PasteOptions = MarkdownPasteOptions.All;
        editor.LoadSource("");
        await editor.PasteAsync(browser, plainText: true);
        Check(editor.Text == "bold and guide" && s.Document.Parts[0].Markup.Count == 0, editor.Text);
        editor.LoadSource("~~~text\nxy\n~~~");
        s.Select(1, 1);
        await editor.PasteAsync(browser);
        Check(editor.Text == "~~~text\nxbold and guidey\n~~~", editor.Text);
        Console.WriteLine("PASS BrowserPastePoliciesAndLiteralCode");
    }

    private async Task BrowserPasteAtFormattingAndBlockBoundaries()
    {
        var editor = this.ClipboardEditor();
        var s = editor.Session;
        editor.LoadSource("before **onetwo** after");
        var middle = s.Document.Text.IndexOf("two", StringComparison.Ordinal);
        s.Select(middle, middle);
        await editor.PasteAsync(Browser("<strong>X</strong>").GetView());
        Check(
            s.Document.Text == "before oneXtwo after"
            && s.Document.Parts[0].Runs.Where(r => r.Text.Contains('X')).All(r => r.Style.HasFlag(MarkdownStyle.Bold)),
            editor.Text + " => " + s.Document.Text);
        editor.LoadSource("");
        await editor.PasteAsync(Browser("<b>One</b><b>Two</b> <em>Three</em><em>Four</em>").GetView());
        Check(s.Document.Text == "OneTwo ThreeFour", editor.Text + " => " + s.Document.Text);
        editor.LoadSource("left right");
        s.Select(5, 5);
        await editor.PasteAsync(Browser("<h2>Title</h2><p>Body</p>").GetView());
        Check(
            s.Document.Parts.Any(p => p.Kind == CanvasParagraphKind.Heading && p.Text == "Title")
            && s.Document.Parts[0].Text.TrimEnd() == "left"
            && s.Document.Parts[^1].Text == "Bodyright", editor.Text);
        const string linked = "[onetwo](https://old.example/)";
        editor.LoadSource(linked);
        s.Select(4, 2);
        var before = s.Selection;
        await editor.PasteAsync(Browser("<a href='https://new.example/'>NEW</a>").GetView());
        var links = s.Document.Parts[0].Markup.Where(m => m.Address is not null).OrderBy(m => m.Start).ToArray();
        Check(
            s.Document.Text == "onNEWwo"
            && links.Select(l => l.Address).SequenceEqual(new[] { "https://old.example/", "https://new.example/", "https://old.example/" }),
            editor.Text);
        CheckPasteUndo(editor, linked, before);
        Console.WriteLine("PASS BrowserPasteAtFormattingAndBlockBoundaries");
    }

    private async Task ExcelRectangleAndDirectedUndo()
    {
        var editor = this.ClipboardEditor();
        var s = editor.Session;
        var config = editor.Configuration!;
        const string sourceGrid = "> | A | B | C |\r\n> | :--- | ---: | --- |\r\n> | a0 | a1 | a2 |\r\n> | b0 | b1 | b2 |\r\n\r\nAfter";
        const string tsv = "x|y\t\"first\r\nsecond\"\r\n*b*\t\r\n";
        var excel = new DataPackage();
        excel.SetText(tsv);
        using var bitmap = new InMemoryRandomAccessStream();
        excel.SetBitmap(RandomAccessStreamReference.CreateFromStream(bitmap));
        var imports = 0;
        config.ImportImageAsync = (_, _) =>
        {
            imports++;
            return Task.FromResult<MarkdownImageSource?>(null);
        };
        editor.LoadSource(sourceGrid);
        var selected = s.Document.Parts.Single(p => p.Text == "a1");
        s.Select(selected.End, selected.Start);
        var rangeSelection = s.Selection;
        await editor.PasteAsync(excel.GetView());
        Check(
            editor.Text == sourceGrid.Replace("a1 | a2", @"x\|y | first<br />second").Replace("b1 | b2", @"\*b\* | ")
            && imports == 0
            && s.Document.PartAt(s.Selection.Active) is { Row: 2, Column: 2, Length: 0 }, editor.Text);
        CheckPasteUndo(editor, sourceGrid, rangeSelection);
        Console.WriteLine("PASS ExcelRectangleAndDirectedUndo");
    }

    private async Task CopyTableToSpreadsheet()
    {
        var editor = this.ClipboardEditor();
        var session = editor.Session;
        const string grid = "| Name | Qty | Notes |\r\n| :--- | ---: | --- |\r\n"
                            + "| **Fern** | 7 | First<br />Second |\r\n| 0012 | =1+1 | [guide](guide.md) |";
        var source = "Before\r\n\r\n" + grid + "\r\n\r\nAfter";
        editor.LoadSource(source);
        var table = session.Document.Parts.First(p => p.Cell is not null).Table!;
        session.Select(table.LastPart.End, table.FirstPart.Start);
        var selected = session.Selection;
        var copy = session.Copy()!;
        var data = copy.Package(new Uri("https://example.org/docs/readme")).GetView();
        var html = await data.GetHtmlFormatAsync();
        var text = await data.GetTextAsync();
        Check(text == "Name\tQty\tNotes\r\nFern\t7\t\"First\r\nSecond\"\r\n0012\t=1+1\tguide", "Wrong spreadsheet text: " + text);
        var owned = await MarkdownClipboard.ReadMarkdownAsync(data);
        Check(owned == grid, $"Copy table changed its Markdown: [{owned}] ({owned?.Length} instead of {grid.Length}).");
        Check(
            html.Contains("<table>")
            && html.Contains("<strong>Fern</strong>")
            && html.Contains("mso-data-placement:same-cell")
            && html.Contains("href=\"https://example.org/docs/guide.md\""), "Spreadsheet HTML lost formatting or link resolution: " + html);
        Check(session.Selection == selected && !session.CanUndo, "Copy changed the selection or undo history.");
        var first = table.CellAt(1, 0)!;
        var last = table.CellAt(2, 1)!;
        session.Select(last.LastPart.End, first.FirstPart.Start + 2);
        await WaitFor(() => editor.Layout is not null, () => "The table copy menu did not get a layout.");
        var copyMenu = editor.ContextMenuAt(default, keyboard: true)!;
        Check(!MenuKeys(copyMenu.Items).Contains("CopyCellRange"), "The menu still offered a separate rectangular copy.");
        var range = MarkdownTableClipboard.Selection(session.Document, session.Selection, rectangle: true)!;
        Check(range.Text == "Fern\t7\r\n0012\t=1+1", "The cell rectangle included adjacent cells.");
        // A selection across cells is highlighted as a cell rectangle, so ordinary Copy takes the same cells.
        Check(session.Copy()?.Text == range.Text, "Ordinary Copy did not match the highlighted cell range.");
        Check(
            MarkdownTableClipboard.Scope(session.Document, first, TablePart.Row)?.Text == "Fern\t7\t\"First\r\nSecond\""
            && MarkdownTableClipboard.Scope(session.Document, last, TablePart.Column)?.Text == "Qty\r\n7\r\n=1+1",
            "A row or column used the wrong bounds.");
        session.Select(first.FirstPart.Start + 1, first.FirstPart.End - 1);
        Check(session.Copy() is { Table: null, Text: "er" }, "A single-cell text selection copied a grid.");
        var before = session.Selection;
        editor.IsReadOnly = true;
        Check(
            MarkdownTableClipboard.Scope(session.Document, session.Document.Parts.First(p => p.Cell is not null).Cell!, TablePart.Table)
                ?.Text
            == text
            && session.Selection == before, "Read-only copy lost the cell values or selection.");
        await WaitFor(() => editor.Layout is not null, () => "The read-only table did not get a layout.");
        var readOnly = MenuKeys(editor.ContextMenuAt(default, keyboard: true)!.Items).ToHashSet();
        Check(
            new[] { "CopyTable", "CopyRow", "CopyColumn" }.All(readOnly.Contains) && !readOnly.Contains("DeleteRow"),
            "Read-only table menus must expose copying and omit destructive actions.");
        editor.IsReadOnly = false;
        editor.LoadSource("| A | B |\n| --- | --- |\n| keep | start |");
        var at = session.Document.Parts[^1];
        session.Select(at.End, at.Start);
        var dest = session.Selection;
        await editor.PasteAsync(data);
        Check(
            session.Document.Parts.Single(p => p.Text == "start" || p.Text == "Fern").Text == "Fern"
            && session.Document.Parts.Any(p => p.Row == 3 && p.Column == 3 && p.Text == "guide"),
            "Copying back into a table lost the rectangle.");
        CheckPasteUndo(editor, "| A | B |\n| --- | --- |\n| keep | start |", dest);

        const string htmlTable = "<table><tr><th rowspan='2'>H</th><td><strong>One</strong></td></tr>"
                                 + "<tr><td><p>a &amp; b</p><p><a href='javascript:void(0)'>two</a></p></td></tr></table>";
        editor.LoadSource(htmlTable);
        session.Select(0, session.Document.Text.Length, entireDocument: true);
        copy = session.Copy()!;
        data = copy.Package(null).GetView();
        html = await data.GetHtmlFormatAsync();
        Check(
            copy.Markdown == htmlTable
            && copy.Text == "H\tOne\r\n\t\"a & b\r\ntwo\""
            && html.Contains("rowspan=\"2\"")
            && html.Contains("<strong>One</strong>")
            && html.Contains("a &amp; b")
            && !html.Contains("javascript:", StringComparison.OrdinalIgnoreCase),
            "HTML table cell boundaries or safe formatting lost: " + html);
        editor.LoadSource("Before\n\n" + grid + "\n\nAfter");
        session.Select(0, session.Document.Text.Length, entireDocument: true);
        Check(session.Copy()?.Table is null, "A mixed document was exported as a table alone.");
        Console.WriteLine("PASS CopyTableToSpreadsheet");

        static IEnumerable<string> MenuKeys(IEnumerable<MenuFlyoutItemBase> items)
        {
            foreach (var item in items)
            {
                yield return Microsoft.UI.Xaml.Automation.AutomationProperties.GetAutomationId(item);
                if (item is MenuFlyoutSubItem submenu)
                {
                    foreach (var child in MenuKeys(submenu.Items))
                    {
                        yield return child;
                    }
                }
            }
        }
    }

    private async Task CopyTableLinkScopes()
    {
        const string site = "https://github.com/jiripolasek/DesktopToolkit";
        const string sentence = "The first flowers are open. Compare the previous count before recording another visit.";
        var grid = "| Location | Observation |\n| --- | --- |\n"
                   + $"| South wall | The **first flowers** are open. Compare the [previous count]({site}) before recording another visit. |\n"
                   + "| Whole | [**Field** guide](guide.md) |\n| Multiple | [one](a) [two](b) |\n| Unsafe | [bad](javascript:void) |";
        var editor = this.ClipboardEditor();
        editor.LoadSource(grid);
        var cell = editor.Session.Document.Parts.First(p => p.Cell is not null).Cell!;
        var copy = MarkdownTableClipboard.Scope(editor.Session.Document, cell, TablePart.Table)!;
        var data = copy.Package(new Uri("https://example.org/readme")).GetView();
        var html = await data.GetHtmlFormatAsync();
        Check(
            html.Contains($"<![if !excel]><a href=\"{site}\"><![endif]>previous count<![if !excel]></a><![endif]>")
            && html.Contains("<a href=\"https://example.org/guide.md\"><strong>Field</strong> guide</a>")
            && !html.Contains("javascript:", StringComparison.OrdinalIgnoreCase), "Wrong Excel hyperlink scope: " + html);
        Check(await MarkdownClipboard.ReadMarkdownAsync(data) == grid, "The original Markdown links changed during copy.");
        var content = await MarkdownPasteContent.ReadAsync(data, rich: true, preferTable: true);
        var cells = content.Html!.Table!.Descendants("td").ToList();
        var mixed = cells[1];
        Check(
            MarkdownHtmlPaste.VisibleText(mixed) == sentence
            && mixed.Descendants("strong").Single().InnerText == "first flowers"
            && mixed.Descendants("a").Single().GetAttributeValue("href", "") == site
            && MarkdownHtmlPaste.VisibleText(mixed.Descendants("a").Single()) == "previous count",
            "An HTML reader lost the sentence's inline formatting.");
        Check(
            cells[3].Descendants("a").Single().InnerText == "Field guide"
            && cells[5].Descendants("a").Select(MarkdownHtmlPaste.VisibleText).SequenceEqual(new[] { "one", "two" }),
            "Full-cell or multiple HTML links lost their labels.");
        Console.WriteLine("PASS CopyTableLinkScopes");
    }

    private async Task DesktopExcelFragment()
    {
        const string fragment = "<col span=3><tr><td>*one*</td><td>b</td><td>c</td></tr>"
                                + "<tr><td>d</td><td>x|y</td><td>f</td></tr><tr><td>g</td><td>h</td><td></td></tr>";
        const string tsv = "*one*\tb\tc\r\nd\tx|y\tf\r\ng\th\t\r\n";
        var package = Browser(fragment, tsv, "https://example.org/", "<!--StartFragment --><!--EndFragment --><table>", "</table>");
        var offer = package.GetView();
        var content = await MarkdownPasteContent.ReadAsync(offer, true);
        Check(
            content.Html?.Table is not null && content.Grid() is { Columns: 3, Rows.Count: 3 },
            "Excel column metadata hid the clipboard rows.");
        var editor = this.ClipboardEditor();
        await CheckSpreadsheetDestinations(editor, () => editor.PasteAsync(offer), MarkdownPasteGrid.FromText(tsv)!);

        editor.LoadSource("**leftRIGHT**");
        editor.Session.Select(4, 4);
        await editor.PasteAsync(offer);
        Check(
            editor.Text.StartsWith("**left**\n\n| ", StringComparison.Ordinal)
            && editor.Text.EndsWith("\n\n**RIGHT**", StringComparison.Ordinal), "A new table broke the surrounding bold text.");

        editor.LoadSource("");
        editor.Configuration!.PasteOptions = MarkdownPasteOptions.TableRanges;
        await editor.PasteAsync(offer);
        Check(editor.Session.Document.Parts.All(p => p.Table is null), "Created a table against the host's paste policy.");
        editor.Configuration.PasteOptions = MarkdownPasteOptions.All;
        editor.LoadSource("");
        await editor.PasteAsync(offer, plainText: true);
        Check(editor.Session.Document.Parts.All(p => p.Table is null), "Paste as plain text created a table.");

        var column = new DataPackage();
        column.SetData("Biff8", "format marker");
        column.SetText("first\r\nsecond\r\n");
        column.SetHtmlFormat(HtmlFormatHelper.CreateHtmlFormat("<span>alternate display</span>"));
        editor.LoadSource("");
        await editor.PasteAsync(column.GetView());
        Check(
            editor.Session.Document.Parts.Where(p => p.Table is not null).Select(p => p.Text).SequenceEqual(new[] { "first", "second" }),
            "Excel's single-column text fallback lost row boundaries.");
        Console.WriteLine("PASS DesktopExcelFragment");
    }

    private static async Task CheckSpreadsheetDestinations(MarkdownEditor editor, Func<Task> paste, MarkdownPasteGrid expected)
    {
        var session = editor.Session;
        const string table = "> | Keep | **Heading** |\r\n> | :--- | ---: |\r\n> | Before | old |\r\n\r\nAfter";
        foreach (var source in new[] { "", table })
        {
            editor.LoadSource(source);
            var inside = source.Length > 0;
            if (inside)
            {
                var cell = session.Document.Parts.Single(p => p.Text == "old");
                session.Select(cell.End, cell.Start);
            }

            var before = session.Selection;
            var changes = 0;

            void Changed(object? sender, EventArgs args)
            {
                changes++;
            }

            editor.DocumentChanged += Changed;
            try
            {
                await paste();
            }
            finally
            {
                editor.DocumentChanged -= Changed;
            }

            var target = session.Document.Parts.FirstOrDefault(p => p.Table is not null)?.Table;
            var offset = inside ? 1 : 0;
            Check(
                changes == 1 && target is not null && target.Cells.Count == (offset + expected.Rows.Count) * (offset + expected.Columns),
                "Spreadsheet paste did not create the expected rectangle in one edit.");
            for (var row = 0; row < expected.Rows.Count; row++)
            {
                for (var column = 0; column < expected.Columns; column++)
                {
                    var actual = target!.CellAt(offset + row, offset + column)?.FirstPart.Text.Replace('\v', '\n');
                    Check(
                        actual == expected.Rows[row][column].ReplaceLineEndings("\n"),
                        $"Spreadsheet value mismatch at row {row + 1}, column {column + 1}.");
                }
            }

            if (inside)
            {
                Check(
                    editor.Text.StartsWith("> | Keep | **Heading** |", StringComparison.Ordinal)
                    && editor.Text.Contains("> | :--- | ---: |", StringComparison.Ordinal)
                    && editor.Text.EndsWith("\r\n\r\nAfter", StringComparison.Ordinal)
                    && target!.CellAt(1, 0)?.FirstPart.Text == "Before",
                    "Growing a pipe table changed its header, alignment or neighboring content.");
            }

            Check(session.Document.PartAt(session.Selection.Active).Cell == target!.Cells[^1], "The paste caret missed the final cell.");
            CheckPasteUndo(editor, source, before);
        }
    }

    private async Task LiveExcelClipboard(string? historyId)
    {
        this._window.Activate();
        var editor = this.ClipboardEditor();
        var data = historyId is null
            ? Clipboard.GetContent()
            : (await Clipboard.GetHistoryItemsAsync()).Items.First(item => item.Id == historyId).Content;
        Check(data.Contains(StandardDataFormats.Text), "Copy a range from desktop Excel before running this check.");
        var expected = MarkdownPasteGrid.FromText(await data.GetTextAsync());
        Check(
            expected is not null && (expected.Columns > 1 || expected.Rows.Count > 1),
            "The Windows clipboard does not contain a multi-cell range.");
        await CheckSpreadsheetDestinations(editor, () => editor.PasteAsync(historyId is null ? null : data), expected!);
        Console.WriteLine(
            $"PASS Windows Excel clipboard offer, {expected!.Rows.Count} rows x {expected.Columns} columns, two destinations and single-step undo/redo.");
    }

    private async Task HtmlOnlySpreadsheetPreservesCellTags()
    {
        var editor = this.ClipboardEditor();
        var s = editor.Session;
        const string htmlTable = "<table><tr><th>Head</th><th>Other</th></tr><tr><td id='a'>old</td><td>keep</td></tr>"
                                 + "<tr><td>next</td><td>also keep</td></tr></table>";
        editor.LoadSource(htmlTable);
        var cell = s.Document.Parts.Single(p => p.Text == "old");
        s.Select(cell.Start, cell.Start);
        var htmlSelection = s.Selection;
        await editor.PasteAsync(Browser("<table><tr><td>&lt;first&gt;</td></tr><tr><td>a<br>b</td></tr></table>").GetView());
        Check(editor.Text == htmlTable.Replace("'a'>old", "'a'>&lt;first&gt;").Replace(">next<", ">a<br />b<"), editor.Text);
        CheckPasteUndo(editor, htmlTable, htmlSelection);
        Console.WriteLine("PASS HtmlOnlySpreadsheetPreservesCellTags");
    }

    private async Task SpreadsheetBoundsAndQuotedFields()
    {
        var editor = this.ClipboardEditor();
        var s = editor.Session;
        await WaitFor(() => editor.IsLoaded && editor.Layout is not null, () => "The table editor did not load.");
        var excel = new DataPackage();
        excel.SetText("a\tb\nc\td");
        foreach (var table in new[]
                 {
                     "<table><tr><td>x</td><td colspan='2'>merged</td></tr><tr><td>y</td><td>z</td></tr></table>",
                     "<table><tr><td>a</td><td>x</td></tr></table>", "| H | I | J |\n| --- | --- | --- |\n| a | x |\n| b | c | d |",
                 })
        {
            editor.LoadSource(table);
            var cell = s.Document.Parts.Single(p => p.Text == "x");
            s.Select(cell.Start, cell.Start);
            var position = s.Selection;
            Check(!await editor.PasteAsync(excel.GetView()), "A partially fitting range reported an edit.");
            Check(
                editor.Text == table && !s.CanUndo && s.Selection == position && Visuals<InfoBar>(editor).Any(b => b.IsOpen),
                "A partially fitting range was written or ignored without feedback: " + editor.Text);
        }

        editor.Configuration!.PasteOptions = MarkdownPasteOptions.TableRanges;
        const string fixedTable = "| H | I |\n| --- | --- |\n| a | x |";
        editor.LoadSource(fixedTable);
        var fixedCell = s.Document.Parts[^1];
        s.Select(fixedCell.Start, fixedCell.Start);
        await editor.PasteAsync(excel.GetView());
        Check(
            editor.Text == fixedTable && !s.CanUndo && Visuals<InfoBar>(editor).Any(b => b.IsOpen), "Expanded a table with fixed bounds.");
        Check(
            MarkdownPasteGrid.FromText("\"a\tb\"\t\"say \"\"hi\"\"\"\r\n")?.Rows.Single() is ["a\tb", "say \"hi\""]
            && MarkdownPasteGrid.FromText("one\ttwo\nthree") is null, "TSV field boundaries were lost.");
        Console.WriteLine("PASS SpreadsheetBoundsAndQuotedFields");
    }

    private async Task DelayedClipboardHonorsDocumentReplacement()
    {
        var editor = this.ClipboardEditor();
        var s = editor.Session;
        editor.LoadSource("old");
        s.Select(3, 0);
        var delayed = new DataPackage();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var resume = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        delayed.SetDataProvider(
            StandardDataFormats.Html, async request =>
            {
                var deferral = request.GetDeferral();
                try
                {
                    started.SetResult();
                    await resume.Task;
                    request.SetData(HtmlFormatHelper.CreateHtmlFormat("<b>late</b>"));
                }
                finally
                {
                    deferral.Complete();
                }
            });
        var pending = editor.PasteAsync(delayed.GetView());
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        editor.LoadSource("another document");
        resume.SetResult();
        await pending.WaitAsync(TimeSpan.FromSeconds(5));
        Check(editor.Text == "another document" && !s.CanUndo, editor.Text);
        Console.WriteLine("PASS DelayedClipboardHonorsDocumentReplacement");
    }

    private async Task MarkdownFileEditing()
    {
        using var resource = new StreamReader(typeof(App).Assembly.GetManifestResourceStream("MarkdownReadme.ReleaseGuide.md")!);
        var documents = new List<(string Name, string Source)> { ("ReleaseGuide.md", await resource.ReadToEndAsync()) };
        foreach (var path in this._roundTripFiles)
        {
            documents.Add((path, await File.ReadAllTextAsync(path)));
        }

        var directory = Directory.CreateTempSubdirectory("markdown-file-edit-");
        try
        {
            var sample = new Samples.MarkdownEditorExample();
            this._window.Content = sample;
            var editor = (MarkdownEditor)sample.FindName("Editor");
            var status = (TextBlock)sample.FindName("FileStatus");
            var s = editor.Session;
            var copy = Path.Combine(directory.FullName, "working-copy.md");
            await File.WriteAllTextAsync(copy, "");
            var file = await StorageFile.GetFileFromPathAsync(copy);
            foreach (var (name, original) in documents)
            {
                sample.ShowDocument(new Uri(Path.GetFullPath(name)), original);
                await CheckFileStructures(editor, original);
                var prose = s.Document.Parts.First(p =>
                    !p.IsHtml
                    && p.Kind == CanvasParagraphKind.Paragraph
                    && p.Runs.Any(r =>
                        r.Style == MarkdownStyle.Plain && r.Text.Length > 4 && char.IsLetter(r.Text[1]) && char.IsLetter(r.Text[2])));
                var run = prose.Runs.First(r =>
                    r.Style == MarkdownStyle.Plain && r.Text.Length > 4 && char.IsLetter(r.Text[1]) && char.IsLetter(r.Text[2]));
                var offset = run.Start + 2;
                var expected = original.Insert(prose.SourceAt(offset), "sample");
                s.Select(prose.Start + offset, prose.Start + offset);
                s.Replace("sample");
                Check(editor.Text == expected && status.Text.EndsWith("(modified)"), "File edit changed unrelated Markdown: " + name);
                var revision = editor.Document;
                editor.Undo();
                Check(editor.Text == original && status.Text == Path.GetFileName(name), "Undo retained file changes: " + name);
                await sample.SaveDocumentCopyAsync(file, revision);
                sample.ShowDocument(new Uri(copy), await File.ReadAllTextAsync(copy));
                Check(
                    editor.Text == expected && !s.CanUndo && status.Text == "working-copy.md",
                    "Saved copy did not reopen cleanly: " + name);
                Console.WriteLine($"Round-tripped {name} ({original.Length} characters).");
            }

            Console.WriteLine("PASS MarkdownFileSnapshotRoundTrip");
        }
        finally
        {
            File.Delete(Path.Combine(directory.FullName, "working-copy.md"));
            directory.Delete();
        }
    }
}
