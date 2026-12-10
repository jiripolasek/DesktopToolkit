// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Windows.System;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

public partial class App
{
    private async Task PipeTableCellBlocks()
    {
        const MarkdownFeatures blocks = MarkdownFeatures.HtmlBlocksInPipeTableCells;
        const string list = "<ul data-id='keep'><li>First **word**</li><li>Second</li></ul>";
        const string source = "| Notes | Owner |\r\n| --- | --- |\r\n| " + list + " | team<br />lead |";
        var config = new MarkdownConfiguration();
        var editor = new MarkdownEditor { Configuration = config, Text = source };
        this._window.Content = editor;
        var s = editor.Session;

        CanvasParagraph Part(string value)
        {
            return s.Document.Parts.Single(p => p.Text == value);
        }

        void At(CanvasParagraph p)
        {
            s.Select(p.End, p.End);
        }

        var browser = Browser("<ul><li>red</li><li><b>blue</b></li></ul>", "red\nblue").GetView();
        Check(
            config.ReadFeatures.HasFlag(blocks) && !config.WriteFeatures.HasFlag(blocks),
            "The GitHub policy should read existing cell blocks by default.");
        foreach (var mode in new[] { (false, false), (false, true), (true, false), (true, true) })
        {
            config.ReadFeatures = mode.Item1 ? config.ReadFeatures | blocks : config.ReadFeatures & ~blocks;
            config.WriteFeatures = mode.Item2 ? config.WriteFeatures | blocks : config.WriteFeatures & ~blocks;
            editor.LoadSource(source);
            var active = mode == (true, true);
            var table = Part("Notes").Table!;
            Check(
                editor.Text == source && editor.Document.UsedFeatures.HasFlag(blocks) == mode.Item1,
                $"Round trip or detected feature differed under {mode}.");
            Check(table.Cells.Count == 4 && table.CellAt(1, 0)!.Content.Count == (mode.Item1 ? 2 : 1), $"{mode}: {s.Document.Text}");
            var ordinary = Part("team\nlead");
            At(ordinary);
            Check(
                editor.Formatting.ParagraphStyleName == "Normal text" && editor.Formatting.CanChangeParagraphStyle == active,
                $"Ordinary cell had the wrong style or commands under {mode}: {editor.Formatting}");
            editor.SetHeadingLevel(2);
            Check(editor.Text == (active ? source.Replace("team<br />lead", "<h2>team<br />lead</h2>") : source), editor.Text);
            if (active)
            {
                editor.Undo();
            }

            if (mode.Item1)
            {
                var item = Part("First word");
                Check(item.Runs.Any(r => r.Text == "word" && r.Style.HasFlag(MarkdownStyle.Bold)), s.Document.Text);
                Check(item.Block!.Scopes[^1].IsTable, "A cell list replaced the whole-table drag handle.");
                s.Select(item.End, item.End - 4);
                Check(
                    editor.Formatting.ParagraphStyleName == "Bulleted list" && editor.Formatting.CanChangeParagraphStyle == active,
                    editor.Formatting.ToString());
                var before = s.Selection;
                s.Replace("note");
                Check(editor.Text == source.Replace("**word**", "**note**"), editor.Text);
                editor.Undo();
                Check(editor.Text == source && s.Selection == before, "A word correction changed markup or lost the selection.");
                At(Part("Second"));
                editor.HandleKey(VirtualKey.Enter, false, false);
                Check(
                    editor.Text == (active ? source.Replace("Second</li>", "Second</li><li></li>") : source + "\r\n\r\n")
                    || !active && editor.Text == source, $"Enter under {mode}: {editor.Text}");
                if (editor.Text != source)
                {
                    editor.Undo();
                }

                var existing = Part("Second");
                s.Select(existing.End, existing.Start);
                var selection = s.Selection;
                await editor.PasteAsync(browser);
                Check(
                    editor.Text.Contains("<li>First **word**</li>", StringComparison.Ordinal)
                    && Part("team\nlead").Cell!.Column == 1
                    && (active
                        ? Part("blue").Depth > Part("First word").Depth
                        : !editor.Text.Contains("<li>red", StringComparison.Ordinal)),
                    "Pasting into an existing item changed the wrong structure: " + editor.Text);
                CheckPasteUndo(editor, source, selection);
                editor.Undo();
            }

            var plain = Part("team\nlead");
            s.Select(plain.End, plain.Start);
            var selected = s.Selection;
            await editor.PasteAsync(browser);
            var owner = Part("Notes").Table!.CellAt(1, 1)!;
            Check(
                owner.Content.Count == (active ? 2 : 1)
                && (active
                    ? owner.Content.OfType<CanvasParagraph>().Select(p => p.Text).SequenceEqual(new[] { "red", "blue" })
                      && owner.LastPart.Runs.Any(r => r.Style.HasFlag(MarkdownStyle.Bold))
                    : owner.FirstPart.Text.Contains("red")
                      && owner.FirstPart.Text.Contains("blue")
                      && !editor.Text.Contains("<li>red", StringComparison.Ordinal)),
                $"Paste under {mode}: {editor.Text} => {s.Document.Text}");
            Check(editor.Text.Split("\r\n").Length == 3 && editor.Text.Contains(list, StringComparison.Ordinal), editor.Text);
            CheckPasteUndo(editor, source, selected);
        }

        editor.LoadSource(source);
        var second = Part("Second");
        At(second);
        editor.SetHeadingLevel(3);
        Check(
            editor.Text == source.Replace("<li>Second</li></ul>", "</ul><h3>Second</h3>")
            && editor.Formatting.ParagraphStyleName == "Heading 3", editor.Text);
        editor.Undo();
        var plainPart = Part("team\nlead");
        At(plainPart);
        s.SetParagraphStyle(plainPart, "1. ");
        Check(editor.Text == source.Replace("team<br />lead", "<ol><li>team<br />lead</li></ol>"), editor.Text);
        editor.Undo();
        At(Part("Second"));
        editor.HandleKey(VirtualKey.Tab, false, false);
        Check(s.Document.PartAt(s.Selection.Active) == Part("team\nlead"), "Tab did not leave the rich cell.");

        editor.LoadSource(source.Replace(list, "<p>before after</p>"));
        var prose = Part("before after");
        s.Select(prose.Start + 7, prose.Start + 7);
        var original = editor.Text;
        var caret = s.Selection;
        await editor.PasteAsync(Browser("<p>first</p><p><em>last</em></p>").GetView());
        Check(
            Part("before first").Cell == Part("lastafter").Cell
            && Part("lastafter").Runs[0].Style.HasFlag(MarkdownStyle.Italic)
            && s.Selection.Active == Part("lastafter").Start + 4, "Pasted paragraphs lost their boundary or caret: " + editor.Text);
        CheckPasteUndo(editor, original, caret);
        editor.LoadSource(source.Replace(list, "before after"));
        prose = Part("before after");
        s.Select(prose.Start + 7, prose.Start + 7);
        await editor.PasteAsync(Browser("<p>first</p><p>last</p>").GetView());
        Check(Part("before first").Cell == Part("lastafter").Cell && editor.Text.Split("\r\n").Length == 3, editor.Text);

        var quoted = "> "
                     + source.Replace("\r\n", "\r\n> ").Replace(
                         list, "<ol start='7'><li>one <i>two</i></li><li><code>x</code> and `a\\|b`</li></ol>");
        editor.LoadSource(quoted);
        var inline = Part("x and a|b");
        Check(inline.Marker == "8." && Part("one two").Marker == "7.", s.Document.Text);
        var pipe = inline.Text.IndexOf('|');
        s.Select(inline.Start + pipe, inline.Start + pipe + 1);
        s.Replace("z");
        Check(editor.Text == quoted.Replace("a\\|b", "azb"), editor.Text);
        editor.Undo();
        var lastItem = Part("x and a|b");
        At(lastItem);
        Check(s.ChangeTable(lastItem, TablePart.Column, TableChange.Move, 0) == false, "Moving to the same column reported a change.");
        Check(
            s.ChangeTable(lastItem, TablePart.Column, TableChange.Move, 1)
            && Part("x and a|b").Column == 1
            && s.Selection.Active == Part("x and a|b").End, "Moving a rich column lost its caret or items: " + editor.Text);
        editor.Undo();
        lastItem = Part("x and a|b");
        At(lastItem);
        Check(s.AddCellParagraph(lastItem.Cell!) && editor.Text == quoted.Replace("</ol>", "</ol><p></p>"), editor.Text);
        editor.Undo();
        config.WriteFeatures &= ~MarkdownFeatures.Html;
        Check(!config.CanAuthor(blocks) && !s.AddCellParagraph(Part("x and a|b").Cell!), "Writing HTML was disabled.");
        editor.LoadSource(source);
        var firstItem = Part("First word");
        s.Select(firstItem.Start, firstItem.Start + 5);
        editor.ToggleInlineCode();
        Check(editor.Text == source.Replace("First **word**", "`First` **word**"), editor.Text);
        editor.Undo();
        config.WriteFeatures |= MarkdownFeatures.Html;

        foreach (var prerequisite in new[] { MarkdownFeatures.Html, MarkdownFeatures.PipeTables })
        {
            config.ReadFeatures = MarkdownFeatures.GitHub & ~prerequisite;
            Check(
                !editor.Document.UsedFeatures.HasFlag(blocks) && editor.Text == source,
                $"Missing {prerequisite} still projected HTML blocks.");
        }

        config.ReadFeatures = MarkdownFeatures.GitHub;
        foreach (var literal in new[] { "`<ul><li>X</li></ul>`", "<ul><li>unclosed", "x<br />y" })
        {
            editor.LoadSource(source.Replace(list, literal));
            Check(!editor.Document.UsedFeatures.HasFlag(blocks) && Part("Notes").Table!.CellAt(1, 0)!.Content.Count == 1, editor.Text);
        }

        var viewer = new MarkdownViewer { Configuration = config, Text = source };
        this._window.Content = viewer;
        var surface = await WaitForReader(viewer);

        bool HasList()
        {
            return surface.Layout?.Boxes.Where(b => b.Part.Cell is not null && b.Part.Marker.Length > 0).Select(b => b.Part.Text)
                       .SequenceEqual(new[] { "First word", "Second" })
                   == true;
        }

        Check(HasList(), "The viewer lost the list in the pipe cell.");
        config.ReadFeatures &= ~blocks;
        await WaitForReader(viewer);
        Check(
            !HasList() && surface.Session.Document.Parts.Any(p => p.Text.Contains("Second")),
            "Disabling cell blocks lost the inline content.");
        Console.WriteLine("PASS PipeTableCellBlocks");
    }
}
