// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Markdig.Syntax;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Windows.System;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

public partial class App
{
    private static async Task CheckFileStructures(MarkdownEditor editor, string source)
    {
        var session = editor.Session;
        var cell = session.Document.Parts.FirstOrDefault(p =>
            p.Cell is not null
            && p.Runs.Any(r => r.Image is not null)
            && p.Runs.Any(r => r.Image is null && r.Text.Trim().Length >= 6 && r.Style.HasFlag(MarkdownStyle.LinkLabel)));
        if (cell is not null)
        {
            var run = cell.Runs.First(r => r.Image is null && r.Text.Trim().Length >= 6 && r.Style.HasFlag(MarkdownStyle.LinkLabel));
            var local = run.Start + run.Text.Length - run.Text.TrimStart().Length + 1;
            var at = cell.SourceAt(local);
            var expected = source.Remove(at, 3).Insert(at, "tag");
            var url = cell.Markup.First(m => m.Address is not null && m.Start <= local && local + 3 <= m.End).Address;
            session.Select(cell.Start + local + 3, cell.Start + local);
            var directed = session.Selection;
            editor.Input.Text = "tag";
            await WaitFor(() => editor.Text != source, () => "The linked cell did not receive the edit.");
            var edited = session.Document.PartAt(session.Selection.Active);
            Check(
                editor.Text == expected
                && edited.Row == cell.Row
                && edited.Column == cell.Column
                && edited.Runs.Any(r => r.Image is not null)
                && edited.Markup.Any(m => m.Address == url), "Editing a linked label changed the image, URL or surrounding Markdown.");
            editor.Undo();
            Check(editor.Text == source && session.Selection == directed, "Undo lost the linked cell selection.");
            editor.Redo();
            Check(editor.Text == expected, "Redo lost the linked cell edit.");
            editor.Undo();
            var restored = session.Document.PartAt(session.Selection.Start);
            session.Select(restored.End, restored.End);
            if (restored.Table!.CellAt(restored.Row, restored.Column + restored.ColumnSpan) is { } next)
            {
                editor.HandleKey(VirtualKey.Tab, false, false);
                Check(session.Document.PartAt(session.Selection.Active).Cell == next, "Tab left the linked table row.");
                editor.HandleKey(VirtualKey.Tab, false, true);
                Check(
                    session.Document.PartAt(session.Selection.Active).Cell == restored.Cell,
                    "Shift+Tab did not return to the original cell.");
            }

            Console.WriteLine("PASS editing a linked image cell, Tab, directed undo and redo");
        }

        var nested = session.Document.Parts.FirstOrDefault(p =>
            p.Item?.Parent is ListBlock { Parent: ListItemBlock } list
            && list.IndexOf(p.Item) > 0
            && !p.Item.Any(b => b is ListBlock)
            && p.Length > 0);
        if (nested is null)
        {
            return;
        }

        session.Select(nested.End, nested.End);
        var caret = session.Selection;
        var line = session.Document.LineStart(nested.From);
        editor.HandleKey(VirtualKey.Tab, false, false);
        var moved = session.Document.PartAt(session.Selection.Active);
        var padding = editor.Text.Length - source.Length;
        Check(
            padding > 0
            && editor.Text == source.Insert(line, new string(' ', padding))
            && moved.Depth == nested.Depth + 1
            && moved.Text == nested.Text
            && session.Selection.Active == moved.End, "Indent changed a neighboring list item or moved the caret.");
        editor.HandleKey(VirtualKey.Tab, false, true);
        Check(editor.Text == source && session.Selection == caret, "Outdent lost the authored list indentation or caret.");
        editor.HandleKey(VirtualKey.Enter, false, false);
        var empty = session.Document.PartAt(session.Selection.Active);
        Check(
            empty.Length == 0 && empty.Item is not null && empty.Depth == nested.Depth, "Enter did not create an empty sibling list item.");
        editor.Undo();
        Check(editor.Text == source && session.Selection == caret, "Undo did not remove the inserted item exactly.");
        Console.WriteLine("PASS nested list indent, outdent, Enter and undo");
    }

    private async Task PreviewRetainsUnchangedBlocks()
    {
        const string source
            = "# First\n\nBefore **strong** after.\n\nUse `color`.\n\n<details>\n<summary>More</summary>\n\n## Hidden\n\n</details>\n\n# Last";
        var viewer = new MarkdownViewer { Text = source };
        this._window.Content = viewer;
        await WaitFor(() => Visuals<MarkdownDisclosureButton>(viewer).Any(), () => "Preview did not lay out its disclosure.");
        var reader = await WaitForReader(viewer);

        MarkdownCanvasLayout.Box Code()
        {
            return reader.Layout!.Boxes.Single(b => b.Part.Text == "Use color.");
        }

        var originalStart = Code().Part.Start;
        var original = Code().Layout;
        var expanded = source.Replace("Before", "Before sunrise", StringComparison.Ordinal);
        viewer.Document = MarkdownDocumentSnapshot.Parse(expanded);
        await WaitForReader(viewer);
        Check(
            reader.Layout!.Boxes[1].Part.Text == "Before sunrise strong after."
            && Code().InlineCode?.Count == 1
            && Code().Part.Start == originalStart + 8
            && Code().Layout == original, "Editing a paragraph discarded the layout of unchanged code.");
        viewer.Text = source;
        await WaitForReader(viewer);
        Check(Code().Part.Start == originalStart && Code().InlineCode?.Count == 1, "Undo lost the inline code range.");
        viewer.Text = expanded;
        await WaitForReader(viewer);
        DisclosureControl(viewer, "More").Expand();
        Check(
            DisclosureControl(viewer, "More").ExpandCollapseState == ExpandCollapseState.Expanded && viewer.NavigateToFragment("#hidden"),
            "A disclosure or heading used the source positions from before the prose edit.");
        viewer.Text = expanded.Replace("Before sunrise", "[Guide](https://example.org)", StringComparison.Ordinal);
        await WaitForReader(viewer);
        Check(
            reader.Layout!.Boxes.Any(b => b.Part.Markup.Any(m => m.Address == "https://example.org")),
            "Typing link markup did not rebuild the changed structure.");
        MarkdownDocumentSnapshot? observed = null;
        viewer.BlockRendering += (_, args) => observed = args.Block.Document;
        viewer.Text = source;
        viewer.Text = expanded;
        await WaitFor(() => ReferenceEquals(observed, viewer.Document), () => "A custom block renderer was skipped for a new revision.");
    }

    private async Task FilePreviewAndNavigation()
    {
        var sample = new Samples.MarkdownEditorExample();
        this._window.Content = sample;
        var editor = (MarkdownEditor)sample.FindName("Editor");
        var preview = (Expander)sample.FindName("Preview");
        var reader = (MarkdownViewer)sample.FindName("Reader");
        const string structures
            = "| Tool | Notes |\n| --- | --- |\n| [![Icon](icon.png) Command Palette](https://example.org) | Notes |\n\n- Languages\n  - CSharp\n  - Visual Basic\n";
        editor.LoadSource(structures);
        await CheckFileStructures(editor, structures);
        var rows = string.Concat(Enumerable.Repeat("Another paragraph.\n\n", 18));
        var source = "# First\n\n" + rows + "## Target\n\n" + rows;
        var uri = new Uri(Path.Combine(Path.GetTempPath(), "example", "README.md"));
        sample.ShowDocument(uri, source);
        await WaitFor(() => editor.Layout is not null && editor.IsLoaded, () => "The file editor did not lay out the document.");
        var heading = editor.Document.Outline.Single().Children.Single();
        Check(editor.ScrollToHeading(heading), "Heading from the opened file was not navigable.");
        var at = editor.Session.Selection.Active;
        var top = editor.Layout!.Caret(editor.Session.Document, at).Top;
        await WaitFor(
            () => Math.Abs(top - editor.ScrollOffset - 6) < 2, () => $"Heading appeared {top - editor.ScrollOffset} DIPs from the top.");
        var peer = (ITextProvider)FrameworkElementAutomationPeer.CreatePeerForElement(editor);
        var selection = peer.DocumentRange.FindText("Target", false, false)!;
        selection.ScrollIntoView(false);
        var bottom = editor.Layout.Caret(editor.Session.Document, at).Bottom;
        await WaitFor(
            () => Math.Abs(bottom - editor.ScrollOffset - editor.ActualHeight + 6) < 3,
            () => "Automation scroll-to-bottom aligned the target incorrectly.");
        selection.ScrollIntoView(true);
        await WaitFor(() => Math.Abs(top - editor.ScrollOffset - 6) < 2, () => "Automation scroll-to-top lost the requested alignment.");

        preview.IsExpanded = true;
        await WaitFor(
            () => reader.Document == editor.Document && reader.DocumentUri == uri,
            () => "Opened preview did not use the file and its base URI.");
        await CheckPreviewInset(preview, reader);
        await CheckFilePreviewStyle(sample, editor, reader);

        editor.SetCaretFromSourceOffset(source.IndexOf("Target", StringComparison.Ordinal) + 2);
        editor.Input.Text = "x";
        await WaitFor(
            () => editor.Text.Contains("Taxrget") && reader.Document == editor.Document, () => "The preview lost the edited heading.");
        preview.IsExpanded = false;
        editor.Undo();
        await Task.Delay(250);
        Check(
            editor.Text == source && reader.Document.Text.Length == 0,
            "A collapsed preview retained a document or undo changed the input file.");
        var other = new Uri(uri, "../other/README.md");
        sample.ShowDocument(other, "# Other");
        preview.IsExpanded = true;
        await WaitFor(
            () => reader.Document == editor.Document && reader.DocumentUri == other, () => "Reopening preview kept the previous file.");
        sample.Width = 1000;
        await WaitFor(
            () => Grid.GetColumn(preview) == 1 && Grid.GetRow(preview) == Grid.GetRow((Border)sample.FindName("Paper")),
            () => "Wide preview did not share the editor row.");
        sample.Width = 640;
        await WaitFor(
            () => Grid.GetColumn(preview) == 0 && Grid.GetRow(preview) > Grid.GetRow((Border)sample.FindName("Paper")),
            () => "Narrow preview did not move below the editor.");
        var liveSample = new Samples.MarkdownPreviewExample();
        this._window.Content = liveSample;
        var liveEditor = (MarkdownEditor)liveSample.FindName("Editor");
        var livePreview = (Expander)liveSample.FindName("Preview");
        var liveReader = (MarkdownViewer)liveSample.FindName("Reader");
        livePreview.IsExpanded = true;
        await WaitFor(
            () => liveEditor.Document.Outline.Count > 0 && liveReader.Document == liveEditor.Document,
            () => "The live sample did not open its preview.");
        await CheckPreviewInset(livePreview, liveReader);
        await this.PreviewRetainsUnchangedBlocks();
        Console.WriteLine("PASS FilePreviewAndNavigation");
    }

    private static async Task CheckFilePreviewStyle(Samples.MarkdownEditorExample sample, MarkdownEditor editor, MarkdownViewer reader)
    {
        Check(editor.Background == reader.Background && editor.Background is not null, "The preview did not match the workspace fill.");
        var canvas = ReaderCanvas(reader);
        var journal = Visuals<CommandBar>(sample).SelectMany(bar => bar.SecondaryCommands).OfType<AppBarToggleButton>()
            .Single(button => AutomationProperties.GetAutomationId(button) == "MarkdownJournalTheme");
        var toggle = (IToggleProvider)FrameworkElementAutomationPeer.CreatePeerForElement(journal)!.GetPattern(PatternInterface.Toggle);
        var originalLink = editor.Layout!.Ink.Link;
        Check(UsesFluent(editor) && UsesFluent(canvas), "The file editor and its preview should start with Fluent typography.");
        foreach (var enabled in new[] { true, false })
        {
            toggle.Toggle();
            await WaitFor(
                () => journal.IsChecked == enabled && UsesFluent(editor) && UsesFluent(canvas)
                      && editor.Layout!.Ink.Link == canvas.Layout!.Ink.Link
                      && (editor.Layout.Ink.IsHighContrast || (editor.Layout.Ink.Link != originalLink) == enabled),
                () => $"The Journal theme did not update both palettes while preserving Fluent typography (enabled={enabled}).");
        }

        var styles = (ComboBox)sample.FindName("EditorStyle");
        styles.SelectedIndex = 2;
        await CheckReadingBackground(reader, fluent: false, editor);
        await WaitFor(
            () => UsesGitHub(editor) && UsesGitHub(canvas) && editor.Layout!.Ink.Text == canvas.Layout!.Ink.Text,
            () => "The GitHub preset did not reach both the editor and its open preview.");
        styles.SelectedIndex = 0;
        await WaitFor(() => UsesFluent(editor) && UsesFluent(canvas), () => "The Fluent preset did not return.");

        static bool UsesGitHub(MarkdownEditor view) =>
            view.Layout is { Metrics.RuleThickness: > 0, Boxes.Count: > 1 } layout && layout.Boxes[1].Layout.GetFontSize(0) == 16;

        static bool UsesFluent(MarkdownEditor view) =>
            view.Layout is { Metrics.RuleThickness: 0, Boxes.Count: > 1 } layout && layout.Boxes[1].Layout.GetFontSize(0) == 14;
    }

    private static async Task CheckPreviewInset(Expander preview, MarkdownViewer reader)
    {
        var canvas = await WaitForReader(reader);
        var expectedLeft = reader.Padding.Left + preview.Padding.Left;
        var expectedRight = reader.Padding.Right + preview.Padding.Right;
        double left = 0, right = 0;
        await WaitFor(
            () =>
            {
                var transform = canvas.ViewportElement.TransformToVisual(preview);
                var bounds = canvas.Layout!.Boxes.First(box => box.Part.Heading == 1 && box.Part.Cell is null).Bounds;
                left = transform.TransformPoint(new(bounds.Left, bounds.Top)).X;
                right = preview.ActualWidth - transform.TransformPoint(new(bounds.Right, bounds.Top)).X;
                return Math.Abs(left - expectedLeft) <= 1 && Math.Abs(right - expectedRight) <= 1;
            },
            () => $"{preview.Header} has insets {left} and {right}, expected {expectedLeft} and {expectedRight} plus its border. "
                  + $"Expander width {preview.ActualWidth}, viewer width {reader.ActualWidth}.");
        Check(preview.Padding.Left > 0 && preview.Padding.Right > 0, "The Gallery lost its preview frame padding.");
    }
}
