// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Text;
using JPSoftworks.DesktopToolkit.Controls.Samples;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

internal static partial class ReadmeResponsiveness
{
    private const string SearchWord = "checkpoint";
    private const string EditHere = "typing target";

    internal static Task RunStructure(MarkdownEditorExample page, string name, bool previewFirst, Action<string> log)
    {
        var source = name switch
        {
            "table" => LargeTable(),
            "paragraph" => LongParagraph(),
            _ => throw new ArgumentException("Expected table or paragraph.", nameof(name)),
        };
        var editOffset = source.IndexOf(EditHere, StringComparison.Ordinal) + "typing ".Length;
        log($"{name} generated {source.Length} ASCII bytes, edit at {editOffset}");
        MeasureModel(source, name, log);
        return Measure(page, source, new Uri("ms-appx:///Generated.md"), name, previewFirst, log, editOffset);
    }

    private static string LargeTable()
    {
        var text = new StringBuilder("| Site | Survey observations | Owner | Status |\r\n| --- | --- | --- | --- |");
        for (var i = 0; i < 1024; i++)
        {
            text.Append(FormattableString.Invariant($"\r\n| South wall {i:D4} | "));
            if (i % 8 == 0 || i == 1023)
            {
                text.Append("<ul><li>Count the **open** flowers.</li><li>");
                if (i == 512)
                {
                    text.Append(EditHere).Append(' ');
                }

                text.Append(i is 0 or 512 or 1023 ? "**" + SearchWord + "**" : "Check the survey notes").Append("</li></ul>");
            }
            else
            {
                text.Append("The **first flowers** are open. Compare the [previous count](#survey) before recording the next visit.");
            }

            text.Append(" | Field team | Recorded |");
        }

        return text.ToString();
    }

    private static string LongParagraph()
    {
        var text = new StringBuilder("The **" + SearchWord + "** marks the first stop. ");
        while (text.Length < 64 * 1024)
        {
            text.Append("Walk the route and record the results for the morning survey. ");
        }

        text.Append("At the midpoint, note the **").Append(SearchWord).Append("**. ");
        while (text.Length < 128 * 1024)
        {
            text.Append("Count the open flowers and compare the observations with the previous visit. ");
        }

        return text.Append(EditHere).Append(" beside the final **").Append(SearchWord).Append("** at the north hedge.").ToString();
    }

    private static async Task VerifyStructureSearch(MarkdownEditor editor, MarkdownViewer? preview, string original)
    {
        var matches = editor.FindAll(SearchWord);
        var last = matches.Last();
        if (matches.Count != 3
            || last.SourceStart != original.LastIndexOf(SearchWord, StringComparison.Ordinal)
            || !editor.RevealMatch(last))
        {
            throw new InvalidOperationException("The final formatted search result was not found.");
        }

        var session = editor.Session;
        var selected = session.Selection;
        var part = session.Document.PartAt(selected.Start);
        if (session.Document.Text[selected.Start..selected.End] != SearchWord
            || !part.Runs.Any(r =>
                r.Start <= selected.Start - part.Start
                && r.Start + r.Text.Length >= selected.End - part.Start
                && r.Style.HasFlag(MarkdownStyle.Bold))
            || original[0] == '|' && (part.Row != 1024 || part.Column != 1 || part.Kind != CanvasParagraphKind.List))
        {
            throw new InvalidOperationException("Find selected different text, formatting or cell.");
        }

        var scroll = Child<ScrollViewer>(editor)!;
        await Wait(() =>
        {
            var caret = editor.Layout!.Caret(session.Document, selected.Start);
            return scroll.VerticalOffset > 0
                   && caret.Top >= scroll.VerticalOffset - 2
                   && caret.Bottom <= scroll.VerticalOffset + scroll.ViewportHeight + 2;
        });
        if (preview is not null)
        {
            await Wait(() => preview.Document == editor.Document);
            if (preview.FindAll(SearchWord).Count != matches.Count || !preview.RevealMatch(last))
            {
                throw new InvalidOperationException("The live viewer could not reveal the editor's last result.");
            }
        }

        session.Select(selected.End, selected.Start);
        var backwards = session.Selection;
        const string replacement = "verified";
        if (!editor.ReplaceMatch(last, replacement)
            || editor.Text != original.Remove(last.SourceStart, SearchWord.Length).Insert(last.SourceStart, replacement))
        {
            throw new InvalidOperationException("Replace changed the wrong source range or removed formatting.");
        }

        Undo();
        if (editor.ReplaceAll(SearchWord, replacement) != matches.Count
            || editor.Text != original.Replace(SearchWord, replacement, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Replace All changed the wrong source ranges or removed formatting.");
        }

        if (preview is not null)
        {
            await Wait(() => preview.Document == editor.Document);
            if (preview.FindAll(replacement).Count != 3 || preview.FindAll(SearchWord).Count != 0)
            {
                throw new InvalidOperationException("Live preview missed the replacement.");
            }
        }

        Undo();
        if (preview is not null)
        {
            await Wait(() => preview.Document == editor.Document && preview.FindAll(SearchWord).Count == 3);
        }

        void Undo()
        {
            editor.Undo();
            if (editor.Text != original || session.Selection != backwards || editor.Formatting.CanUndo)
            {
                throw new InvalidOperationException("One undo did not recover the complete source and backward selection.");
            }
        }
    }
}
