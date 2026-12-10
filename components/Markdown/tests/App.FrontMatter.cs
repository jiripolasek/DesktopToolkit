// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;
using Windows.System;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

public partial class App
{
    private async Task CheckFrontMatter(MarkdownEditor editor, MarkdownViewer viewer)
    {
        const string yaml = "---\r\ntitle: \"Guide: now\" # keep\r\ntags: [one, two]\r\noptions:\r\n  enabled: true\r\n"
                            + "owner: &owner 'they''re here'\r\nalias: *owner\r\nnote: |-\r\n  first line\r\n  second line\r\n...";
        const string body = "\r\n\r\n# Start";
        var session = editor.Session;
        editor.Text = yaml + body;
        viewer.Document = editor.Document;
        viewer.UpdateLayout();

        CanvasParagraph Field(string name)
        {
            return session.Document.Parts.Single(p => p.Text == name);
        }

        void Edit(string name, int left, int right, string replacement)
        {
            var part = Field(name);
            session.Select(part.Start + left, part.Start + right);
            session.Replace(replacement);
        }

        var title = Field("Guide: now");
        var grid = title.TableRoot!;
        Check(
            grid.IsFrontMatter
            && !grid.HasHeaderRow
            && grid.CellAt(0, 0)!.FirstPart is { HeaderCell: true, Text: "title" }
            && title.Row == 0
            && title.Column == 1
            && Field("two").Table!.ParentCell == grid.CellAt(1, 1)
            && Field("enabled").HeaderCell
            && Field("true").Row == 1
            && Field("enabled").Table == Field("true").Table,
            "Metadata keys, sequence elements or nested mapping values lost their cell ownership.");
        Check(
            editor.Document.Outline.Single().Title == "Start"
            && !session.Document.Text.Contains("---")
            && editor.Document.UsedFeatures.HasFlag(MarkdownFeatures.FrontMatter),
            "Metadata delimiters or headings leaked into the formatted document.");
        var reader = await WaitForReader(viewer);

        CanvasParagraph Cell(string value)
        {
            return reader.Layout!.Boxes.Single(b => b.Part.Text == value).Part;
        }

        Check(
            Cell("title").Column == 0
            && Cell("Guide: now").Column == 1
            && Cell("enabled").Row == 0
            && Cell("true").Row == 1
            && Cell("one").Column == 0
            && Cell("two").Column == 1, "The viewer lost the geometry of nested metadata cells.");

        editor.SetCaretFromSourceOffset(yaml.IndexOf("now", StringComparison.Ordinal));
        Check(
            session.Selection.Active == title.Start + 7 && editor.Formatting.ParagraphStyleName == "Metadata",
            "The caret or toolbar did not identify the YAML value.");
        Edit("Guide: now", 7, 10, "later");
        Check(
            editor.Text == yaml.Replace("Guide: now", "Guide: later") + body && session.Selection.Active == Field("Guide: later").End,
            "Editing a quoted value changed the comment, YAML spelling, or the caret.");
        editor.Undo();
        Check(editor.Text == yaml + body && session.Selection.Start == title.Start + 7, "Undo lost the original metadata or selection.");
        Edit("two", 0, 3, "x, y");
        Check(
            editor.Text == yaml.Replace("[one, two]", "[one, \"x, y\"]") + body && Field("x, y").Column == 1,
            "A punctuation edit changed the sequence structure.");
        editor.Undo();
        Edit("they're here", 8, 12, "home");
        Check(editor.Text == yaml.Replace("'they''re here'", "'they''re home'") + body, "The anchor or original quote style was lost.");
        editor.Undo();
        Edit("first line\nsecond line", 11, 17, "final");
        Check(
            editor.Text == yaml.Replace("  second line", "  final line") + body,
            "A simple block-scalar edit discarded its literal style or indentation.");
        editor.Undo();
        var label = Field("title");
        session.Select(label.Start, label.End);
        session.Replace("name");
        Check(editor.Text == yaml.Replace("title:", "name:") + body, "Renaming a field rewrote its value.");
        editor.Undo();

        Check(
            session.ChangeMetadataField(Field("two"), false) && editor.Text == yaml.Replace("tags: [one, two]\r\n", "") + body,
            "Removing the tags field modified another field.");
        editor.Undo();
        Check(
            session.ChangeMetadataField(Field("enabled"), true)
            && editor.Text == yaml.Replace("\r\n...", "\r\nfield: \r\n...") + body
            && session.Selection == new CanvasSelection(Field("field").Start, Field("field").End),
            "The new field name was not ready to type.");
        editor.Undo();
        const string flow = "---\n{first: '1', second: [alpha, beta]}\n---\n\n# Start";
        editor.Text = flow;
        Check(
            session.ChangeMetadataField(Field("beta"), false) && editor.Text == flow.Replace(", second: [alpha, beta]", ""),
            "Removing a flow-mapping field left a stray comma or erased the next block.");
        editor.Undo();
        Check(
            session.ChangeMetadataField(Field("first"), true) && editor.Text == flow.Replace("]}", "], field: ''}"),
            "Appending a flow-mapping field lost its braces.");
        editor.Text = yaml + body;
        title = Field("Guide: now");
        session.Select(title.Start, title.Start);
        var menu = editor.ContextMenuAt(default, keyboard: true)!;
        Check(
            menu.Items.OfType<MenuFlyoutItem>().Any(i => AutomationProperties.GetAutomationId(i) == "EditMetadataSource")
            && !menu.Items.OfType<MenuFlyoutSubItem>().Any(i => i.Text.Contains("column", StringComparison.OrdinalIgnoreCase))
            && !session.AddCellParagraph(title.Cell!)
            && !session.ChangeTable(title, TablePart.Row, TableChange.Delete, 0), "Markdown table commands were offered on YAML.");
        var applied = editor.EditFrontMatterAsync();

        ContentDialog? Dialog()
        {
            return VisualTreeHelper.GetOpenPopupsForXamlRoot(editor.XamlRoot).SelectMany(p => Visuals<ContentDialog>(p.Child))
                .FirstOrDefault();
        }

        await WaitFor(
            () => Dialog() is { } d && Visuals<Button>(d).Any(b => b.Name == "PrimaryButton"), () => "The YAML editor did not open.");
        var dialog = Dialog()!;
        var input = Visuals<TextBox>(dialog).First(t => AutomationProperties.GetName(t) == "YAML fields");
        var originalBody = input.Text;
        Check(
            originalBody.ReplaceLineEndings("\n") == yaml[5..^3].ReplaceLineEndings("\n"),
            "The YAML dialog dropped part of the mapping on open.");
        input.Text = "tags: [";
        Invoke(Visuals<Button>(dialog).Single(b => b.Name == "PrimaryButton"));
        await WaitFor(
            () => Visuals<TextBlock>(dialog).Any(t =>
                t.Text.Contains("Enter a YAML mapping", StringComparison.Ordinal) && t.Visibility == Visibility.Visible),
            () => "Invalid YAML was silently committed: " + editor.Text);
        Check(Dialog() == dialog && editor.Text == yaml + body, "Invalid YAML changed the document.");
        input.Text = originalBody.Replace("title:", "heading:");
        Invoke(Visuals<Button>(dialog).Single(b => b.Name == "PrimaryButton"));
        await WaitFor(
            () => editor.Text == yaml.Replace("title:", "heading:") + body,
            () => "The YAML editor changed a delimiter, comment or following block: "
                  + editor.Text.Replace("\r", "<CR>").Replace("\n", "<LF>"));
        await applied;
        editor.Undo();
        Check(editor.Text == yaml + body, "Undo did not restore the bulk edit.");
        session.Select(Field("title").Start, Field("title").Start);
        Check(editor.HandleKey(VirtualKey.F2, false, false), "The metadata keyboard command was unavailable.");
        await WaitFor(
            () => Dialog() is { } open && Visuals<Button>(open).Any(b => Equals(b.Content, open.CloseButtonText)),
            () => "Could not reopen the YAML editor.");
        var cancelDialog = Dialog()!;
        Visuals<TextBox>(cancelDialog).First(t => AutomationProperties.GetName(t) == "YAML fields").Text = "discard: change";
        Invoke(Visuals<Button>(cancelDialog).Single(b => Equals(b.Content, cancelDialog.CloseButtonText)));
        await WaitFor(() => Dialog() is null, () => "Cancel did not close the YAML editor.");
        Check(editor.Text == yaml + body, "Cancel applied the edited YAML.");
        Console.WriteLine("PASS StructuredYamlEditingAndSourceDialog");

        const string escaped = "---\ntitle: \"\\u0047uide: now\" # keep\nempty: # comment\n---\n\n# Body";
        editor.Text = escaped;
        Edit("Guide: now", 7, 10, "later");
        Check(editor.Text == escaped.Replace("now", "later"), "An unrelated escape inside the same scalar was rewritten.");
        Edit("", 0, 0, "text");
        Check(
            editor.Text.Contains("empty: text # comment", StringComparison.Ordinal),
            "Editing the empty value swallowed its inline comment.");
        editor.Text = yaml + body;
        grid = Field("Guide: now").TableRoot!;
        session.Select(grid.FirstPart.Start, grid.LastPart.End);
        Check(session.Copy()?.Markdown == yaml, "Copy as Markdown dropped YAML comments, anchors or delimiters.");
        session.Delete(true);
        Check(editor.Text == "# Start", "Removing selected metadata damaged the next heading.");
        editor.Undo();
        Check(
            editor.Text == yaml + body
            && !session.MoveBlock(session.Document.Blocks[0], 1)
            && !session.MoveBlock(session.Document.Blocks[1], 0), "Metadata could move away from the start of the file.");
        var options = new MarkdownConfiguration { WriteFeatures = MarkdownFeatures.GitHub & ~MarkdownFeatures.FrontMatter };
        editor.Configuration = options;
        Edit("Guide: now", 0, 5, "Other");
        Check(editor.Text == yaml + body && !session.ReplaceFrontMatter("hidden: true"), "Read-existing metadata was editable.");
        editor.Text = "# Guide";
        Check(!editor.InsertFrontMatter("owner: team"), "The editor authored disabled metadata.");
        options.WriteFeatures |= MarkdownFeatures.FrontMatter;
        Check(
            editor.InsertFrontMatter()
            && !editor.InsertFrontMatter()
            && session.Document.PartAt(session.Selection.Active).MetadataScalar?.Text == "",
            "Insert did not select the first empty value.");
        session.Replace("Release notes");
        Check(
            Field("Release notes").Column == 1 && editor.Text.EndsWith("---\n\n# Guide", StringComparison.Ordinal),
            "Typing the first value damaged the header.");
        editor.Undo();
        editor.Undo();
        Check(editor.Text == "# Guide", "Undo did not remove the inserted metadata.");
        foreach (var ordinary in new[] { "---\nTitle\n---", "---\n\n# Title", "First\n\n---\nx: one\n---", "---\ntitle: one\n\n# Later" })
        {
            Check(
                !MarkdownDocumentSnapshot.Parse(ordinary).UsedFeatures.HasFlag(MarkdownFeatures.FrontMatter),
                "Ordinary Markdown was consumed as front matter.");
        }

        Check(
            !MarkdownDocumentSnapshot.Parse(yaml, MarkdownFeatures.GitHub & ~MarkdownFeatures.FrontMatter).UsedFeatures
                .HasFlag(MarkdownFeatures.FrontMatter), "The front matter reading opt-out was ignored.");
        const string invalid = "---\ntags: [unfinished\n---";
        editor.Text = invalid + "\n\n# Other";
        viewer.Document = editor.Document;
        Check(
            session.Document.Parts.First() is { Kind: CanvasParagraphKind.Source, Text: invalid }
            && editor.Document.Outline.Single().Title == "Other", "An unfinished value changed the surrounding document structure.");
        await WaitFor(
            () => reader.Layout?.Boxes.Any(b => b.Part.Text == invalid) == true,
            () => "The viewer hid the incomplete YAML or its delimiters.");
        await this.CheckFrontMatterVisibility(editor, viewer);
    }

    private async Task CheckFrontMatterVisibility(MarkdownEditor editor, MarkdownViewer viewer)
    {
        const string header = "---\r\ntitle: 'Private heading' # keep\r\n...\r\n\r\n";
        const string body = "# Guide\r\n\r\nFirst paragraph";
        var config = new MarkdownConfiguration();
        var renderCalls = 0;
        viewer.BlockRendering += (_, args) =>
        {
            if (args.Block.Kind == MarkdownBlockKind.FrontMatter)
            {
                renderCalls++;
            }
        };
        editor.Configuration = viewer.Configuration = config;
        editor.Text = header + body;
        viewer.Document = editor.Document;
        var snapshot = editor.Document;
        var session = editor.Session;
        var heading = snapshot.Outline.Single();
        var peer = (MarkdownCanvasAutomationPeer)FrameworkElementAutomationPeer.CreatePeerForElement(editor)!;
        var reader = await WaitForReader(viewer);

        int CountTables()
        {
            return reader.Session.Document.Parts.Select(p => p.TableRoot).Distinct().Count(t => t?.IsFrontMatter == true);
        }

        editor.SetCaretFromSourceOffset(editor.Text.IndexOf("paragraph", StringComparison.Ordinal));
        var caret = editor.Selection.ActiveSourceOffset;
        var sourceChanges = 0;
        editor.DocumentChanged += CountChange;

        void CountChange(object? sender, EventArgs e)
        {
            sourceChanges++;
        }

        try
        {
            Check(CountTables() == 1 && peer.DocumentRange.GetText(-1).Contains("Private heading"), "YAML should be visible by default.");
            var initialCalls = renderCalls;
            config.FrontMatterVisibility = MarkdownFrontMatterVisibility.Editor;
            Check(
                CountTables() == 0
                && reader.Session.Document.Parts.Count == 2
                && renderCalls == initialCalls
                && peer.DocumentRange.GetText(-1).Contains("Private heading"),
                "Hiding viewer metadata left a paragraph, factory call, or changed the editor.");
            config.FrontMatterVisibility = MarkdownFrontMatterVisibility.Viewer;
            Check(
                CountTables() == 1
                && peer.DocumentRange.GetText(-1) == "Guide\nFirst paragraph"
                && !peer.Nodes.Any(n => n.Kind == AutomationControlType.Table)
                && session.Document.Parts[0].Heading == 1
                && editor.Selection.ActiveSourceOffset == caret,
                "Hiding editor metadata changed the caret, accessibility or first paragraph.");
            config.FrontMatterVisibility = MarkdownFrontMatterVisibility.None;
            Check(
                CountTables() == 0
                && sourceChanges == 0
                && editor.Document == snapshot
                && viewer.Document == snapshot
                && editor.Text == header + body
                && editor.NavigateToFragment("#guide")
                && viewer.ScrollToHeading(heading), "A display change replaced the shared revision or broke heading navigation.");
            Check(
                !editor.InsertFrontMatter()
                && !editor.HandleKey(VirtualKey.F2, false, false)
                && !editor.ContextMenuAt(default, keyboard: true)!.Items.OfType<MenuFlyoutSubItem>().SelectMany(i => i.Items)
                    .Any(i => AutomationProperties.GetAutomationId(i) == "FrontMatter"), "The hidden editor offered metadata authoring.");
            editor.SetCaretFromSourceOffset(0);
            session.Delete(false);
            Check(
                session.Selection.Active == 0 && editor.Text == header + body, "Backspace at the visible start reached the hidden header.");
            editor.IsReadOnly = true;
            Check(session.Document.Text == "Guide\nFirst paragraph", "Read-only mode revealed the hidden metadata.");
            editor.IsReadOnly = false;
            Check(
                editor.HandleKey(VirtualKey.A, true, false) && session.Copy() is { Markdown: body, Text: "Guide\r\nFirst paragraph" },
                "Select All included hidden YAML on the clipboard.");
            session.Delete(true);
            Check(
                editor.Text == header && session.Document.Text == "" && session.Document.Parts.Count == 1,
                "Deleting the visible body changed hidden YAML.");
            config.FrontMatterVisibility = MarkdownFrontMatterVisibility.Both;
            editor.Undo();
            Check(
                editor.Text == header + body
                && session.Selection.Start == session.Document.Parts.Single(p => p.Heading == 1).Start
                && session.Selection.End == session.Document.Text.Length, "Undo across a visibility change selected hidden source.");
            editor.Redo();
            config.FrontMatterVisibility = MarkdownFrontMatterVisibility.None;
            session.Paste("Body", markdown: false);
            Check(editor.Text == header + "Body", "New text did not follow the closing delimiter.");
            editor.Undo();
            editor.Text = header + body;
            editor.HandleKey(VirtualKey.A, true, false);
            session.Paste("## New body", markdown: true);
            Check(
                editor.Text == header + "## New body" && session.Document.Parts.Single().Heading == 2,
                "Select All and paste erased the preamble.");
            foreach (var newline in new[] { "\n", "\r\n" })
            {
                var yaml = "---" + newline + "title: Header" + newline + "---";
                foreach (var ending in new[] { "", newline, newline + newline })
                {
                    editor.Text = yaml + ending;
                    viewer.Document = editor.Document;
                    Check(
                        reader.Session.Document.Text.Length == 0 && session.Document.Parts.Count == 1 && session.Document.Text == "",
                        "A metadata-only file reserved visible space.");
                    session.Replace("First");
                    Check(
                        editor.Text == yaml + newline + newline + "First" && session.Document.Text == "First",
                        "Typing broke the delimiter in a metadata-only file.");
                    editor.Undo();
                    session.BreakText(false);
                    session.Replace("Second");
                    Check(
                        editor.Text == yaml + newline + newline + newline + newline + "Second" && session.Document.Text == "\nSecond",
                        "Enter in an empty formatted body did not leave a first empty paragraph.");
                }
            }

            const string padded = "---\ntitle: Header\n---\n\n\n\n# Body";
            editor.LoadSource(padded);
            Check(session.Document.Text == "\nBody", "Hiding YAML consumed an extra authored paragraph.");
            session.Select(0, 0);
            session.Delete(true);
            Check(
                editor.Text == padded.Replace("\n\n\n\n", "\n\n"), "Deleting the first empty body paragraph touched the protected header.");
            editor.Undo();
            config.FrontMatterVisibility = MarkdownFrontMatterVisibility.Both;
            var headerTable = session.Document.Parts[0].TableRoot!;
            session.Select(headerTable.FirstPart.Start, headerTable.LastPart.End);
            session.Delete(true);
            Check(editor.Text == "\n\n# Body", "Deleting the visible metadata swallowed the following authored blank paragraph.");
            config.FrontMatterVisibility = MarkdownFrontMatterVisibility.None;
            editor.Text = "---\ntags: [unfinished\n---\n\n# Body";
            viewer.Document = editor.Document;
            Check(
                session.Document.Text == "Body" && reader.Session.Document.Parts.Count == 1,
                "The incomplete-YAML fallback was still visible.");
            editor.Text = "---\nTitle\n---";
            Check(
                !editor.Document.UsedFeatures.HasFlag(MarkdownFeatures.FrontMatter) && session.Document.Text.Contains("Title"),
                "The visibility setting hid ordinary Markdown.");
            config.ReadFeatures &= ~MarkdownFeatures.FrontMatter;
            editor.Text = header + body;
            Check(session.Document.Text.Contains("Private heading"), "Hiding metadata changed the host's reading dialect.");
        }
        finally
        {
            editor.DocumentChanged -= CountChange;
        }

        Console.WriteLine("PASS IndependentFrontMatterVisibilityAndPreservedEditing");
    }
}
