// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml.Controls;
using Windows.ApplicationModel.DataTransfer;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

public partial class App
{
    [WinRT.DynamicWindowsRuntimeCast(typeof(ControlTemplate))]
    private async Task EditorTemplateContract()
    {
        var editor = this.ClipboardEditor();
        editor.LoadSource("first");
        await WaitFor(() => editor.Layout is not null, () => "The default editor template did not display the surface.");
        var originalTemplate = editor.Template;
        editor.ReplaceSource("second");
        var document = editor.Document;
        var selection = new MarkdownSelection(document, 5, 1);
        Check(editor.TrySetSelection(selection), "Could not set the reverse selection.");
        editor.Template = (ControlTemplate)this.Resources["DocumentOnlyTemplate"];
        editor.ApplyTemplate();
        await WaitFor(
            () => Visuals<ContentPresenter>(editor).Any(p => p.Name == "PART_DocumentPresenter" && p.Content is Grid)
                  && editor.Layout is not null, () => "The replacement template did not attach the surface.");
        Check(
            editor.Document == document
            && editor.Selection.IsBackward
            && editor.Selection.SourceStart == 1
            && editor.Selection.SourceLength == 4, "Restyling changed the selection or snapshot.");
        editor.Template = (ControlTemplate)this.Resources["EmptyEditorTemplate"];
        editor.ApplyTemplate();
        editor.Template = originalTemplate;
        editor.ApplyTemplate();
        await WaitFor(
            () => Visuals<ContentPresenter>(editor).Any(p => p.Name == "PART_OverlayPresenter") && editor.Layout is not null,
            () => "The default template did not recover after an incomplete template.");
        Check(
            editor.Document == document
            && editor.Selection.IsBackward
            && editor.Undo()
            && editor.Text == "first"
            && editor.Redo()
            && editor.Text == "second", "Replacing the editor template lost its edit history.");
    }

    private async Task EditorCommandResults()
    {
        var editor = this.ClipboardEditor();
        editor.LoadSource("");
        await WaitFor(() => editor.IsLoaded, () => "The command test editor did not load.");
        Check(!editor.SelectAll() && !editor.Undo() && !editor.Redo(), "An empty document reported a change.");
        editor.LoadSource("body");
        Check(
            editor.SetHeadingLevel(2) && !editor.SetHeadingLevel(2) && editor.Text == "## body",
            "Heading results disagreed with the document.");
        Check(editor.Undo() && !editor.Undo() && editor.Redo() && !editor.Redo(), "History results disagreed with the available edits.");
        Check(
            editor.SetCaretFromSourceOffset(editor.Text.Length) && !editor.SetCaretFromSourceOffset(editor.Text.Length),
            "Caret results disagreed with the selection.");
        Check(editor.SelectAll() && !editor.SelectAll(), "Select All did not distinguish an existing selection.");
        Func<bool>[] formats =
        [
            editor.ToggleBold, editor.ToggleItalic, editor.ToggleUnderline, editor.ToggleInlineCode,
            editor.ToggleStrikethrough, editor.ToggleSubscript, editor.ToggleSuperscript
        ];
        foreach (var toggle in formats)
        {
            editor.LoadSource("word");
            Check(editor.ToggleBold() && editor.ToggleBold() && editor.Text == "word", "Typing format did not toggle at a caret.");
            editor.SelectAll();
            Check(
                toggle() && editor.Text != "word" && editor.Undo() && editor.Text == "word",
                "An inline format did not report its undoable edit.");
        }

        Func<bool>[] insert =
        [
            editor.InsertTable, () => editor.InsertTable(3, 2), editor.InsertFootnote, editor.InsertDefinitionList,
            editor.InsertCollapsibleSection
        ];
        foreach (var command in insert)
        {
            editor.LoadSource("");
            Check(
                command() && editor.Text.Length > 0 && editor.Undo() && editor.Text.Length == 0,
                "Insertion did not report its undoable edit.");
        }

        var empty = new DataPackage();
        Check(!await editor.PasteAsync(empty.GetView()), "An empty clipboard reported an edit.");
        var fragment = Browser("<b>bold</b>", "bold").GetView();
        Check(
            await editor.PasteAsync(fragment) && editor.Text.Contains("**bold**", StringComparison.Ordinal) && editor.Undo(),
            "Rich paste did not report its edit.");
        Check(
            await editor.PasteAsync(fragment, plainText: true) && editor.Text == "bold" && editor.Undo(),
            "Literal paste did not report its edit.");
        editor.IsReadOnly = true;
        Check(
            !formats.Any(command => command())
            && !insert.Any(command => command())
            && !editor.SetHeadingLevel(1)
            && !editor.Undo()
            && !editor.Redo()
            && !await editor.PasteAsync()
            && !await editor.PastePlainTextAsync(), "A read-only command reported an edit.");
    }

    private async Task EditorMenuCommands()
    {
        var editor = this.ClipboardEditor();
        const string source = "Plain ***bold*** text";
        editor.LoadSource(source);
        await WaitFor(() => editor.IsLoaded, () => "The editor did not load.");
        var s = editor.Session;
        s.Select(6, 10);
        Check(editor.ClearFormatting() && editor.Text == "Plain bold text", "Clear formatting kept inline styles: " + editor.Text);
        Check(!editor.ClearFormatting(), "Clearing plain text reported a change.");
        editor.Undo();
        Check(editor.Text == source, "Clearing several formats was not one undoable step: " + editor.Text);

        editor.SelectAll();
        Check(editor.Selection.IsEntireDocument, "Select all did not select the whole document.");
        await WaitFor(editor.Cut, () => "Cut could not acquire the clipboard.");
        Check(editor.Text.Length == 0, "Cut did not remove the selection.");
        Check(!editor.Copy() && !editor.Cut(), "Copy or cut of an empty selection reported success.");
        for (var attempt = 0; !await editor.PasteAsync() && attempt < 20; attempt++)
        {
            await Task.Delay(50);
        }

        await WaitFor(() => editor.Text == source, () => "Paste did not restore the cut Markdown: " + editor.Text);
        editor.IsReadOnly = true;
        editor.SelectAll();
        await WaitFor(editor.Copy, () => "Copy could not acquire the clipboard.");
        Check(!editor.Cut() && !editor.ClearFormatting() && editor.Text == source, "A read-only editor changed through menu commands.");
        editor.IsReadOnly = false;

        // Sized tables count the header row.
        editor.LoadSource("Intro");
        await WaitFor(() => editor.Text == "Intro", () => "The table document did not load.");
        editor.Session.Select(5, 5);
        editor.InsertTable(3, 4);
        var rows = editor.Text.Split('\n').Where(line => line.StartsWith('|')).ToArray();
        Check(
            rows.Length == 5 && rows[0].Contains("Column 3", StringComparison.Ordinal) && rows[1] == "| --- | --- | --- |",
            "A 3 x 4 table was not inserted: " + editor.Text);

        // The open attribute of a collapsible section is editable and undoable.
        const string details = "<details>\n<summary>More</summary>\n\nBody\n\n</details>";
        editor.LoadSource(details);
        await WaitFor(() => editor.Text == details, () => "The details document did not load.");
        editor.Session.Select(1, 1);
        Check(
            editor.Document.Blocks[0].Kind == MarkdownBlockKind.CollapsibleSection
            && editor.Formatting.BlockKind == MarkdownBlockKind.CollapsibleSection,
            "The snapshot and editor disagreed about the section kind.");
        Check(editor.Formatting.CollapsibleSectionOpenByDefault == false, "The caret was not reported inside a closed section.");
        Check(
            editor.SetCollapsibleSectionOpenByDefault(true) && editor.Text.StartsWith("<details open>", StringComparison.Ordinal),
            "The open attribute was not added: " + editor.Text);
        Check(
            editor.Formatting.CollapsibleSectionOpenByDefault == true && !editor.SetCollapsibleSectionOpenByDefault(true),
            "Setting open twice changed the source.");
        Check(
            editor.SetCollapsibleSectionOpenByDefault(false) && editor.Text == details,
            "The open attribute was not removed: " + editor.Text);
        editor.Undo();
        Check(
            editor.Text.StartsWith("<details open>", StringComparison.Ordinal), "Undo did not restore the open attribute: " + editor.Text);
        Console.WriteLine("PASS EditorMenuCommands");
    }
}
