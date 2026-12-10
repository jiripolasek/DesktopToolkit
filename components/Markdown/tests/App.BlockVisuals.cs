// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Markdig.Extensions.Tables;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

public partial class App
{
    private async Task EditAlertTypes(MarkdownEditor editor)
    {
        const string source
            = "Before\r\n\r\n  >  [!tIp]  \r\n  > First **word** and [link](guide.md).\r\n  >\r\n  > - nested\r\n\r\n> [!CAUTION]\r\n> Another";
        editor.Text = source;
        var session = editor.Session;
        var nested = session.Document.Parts.Single(p => p.Text == "nested");
        session.Select(nested.End, nested.Start + 1);
        var selected = session.Selection;
        var menu = editor.ContextMenuAt(default, keyboard: true)!;
        var types = menu.Items.OfType<MenuFlyoutSubItem>().Single(i => AutomationProperties.GetAutomationId(i) == "AlertType");
        var choices = types.Items.OfType<RadioMenuFlyoutItem>().ToArray();
        Check(
            choices.Length == 6 && choices.Single(i => i.IsChecked).Text == "Tip", "The context menu did not identify the enclosing Tip.");
        choices.Single(i => i.Text == "Warning").IsChecked = true;
        Check(
            editor.Text == source.Replace("[!tIp]", "[!WARNING]", StringComparison.Ordinal)
            && session.Selection == selected
            && editor.Formatting.AlertKind == MarkdownAlertKind.Warning
            && editor.Layout!.AlertTitles[0].Kind == "Warning",
            "Changing the alert from a list edited its body, sibling, selection, or presentation.");
        editor.Undo();
        Check(editor.Text == source && session.Selection == selected, "Undo did not restore the original alert marker and selection.");
        editor.Redo();
        var title = editor.Layout!.AlertTitles[0].Bounds;
        var titleMenu = editor.ContextMenuAt(new Point(title.Left + 2, title.Top + 2))!;
        Check(
            titleMenu.Items.OfType<MenuFlyoutSubItem>().Any(i => AutomationProperties.GetAutomationId(i) == "AlertType")
            && editor.Formatting is { ParagraphStyleName: "Warning", CanChangeParagraphStyle: true },
            "Right-clicking the alert title lost its style picker.");
        var picker = editor.CreateParagraphStyleFlyout(includeLists: false);
        picker.ShowAt(editor);
        await WaitFor(() => picker.IsOpen, () => "The alert style picker did not open.");
        var options = picker.Items.OfType<RadioMenuFlyoutItem>().ToArray();
        Check(options.Single(i => i.IsChecked).Text == "Warning", "The toolbar selected the wrong alert type.");
        options.Single(i => i.Text == "Block quote").IsChecked = true;
        picker.Hide();
        await WaitFor(() => !picker.IsOpen, () => "The alert style picker did not close.");
        var input = Visuals<TextBox>(editor).Single();
        await WaitFor(
            () => Equals(FocusManager.GetFocusedElement(editor.XamlRoot), input),
            () => "The alert picker did not return typing focus to the document.");
        Check(
            editor.Text == source.Replace("  >  [!tIp]  \r\n", "", StringComparison.Ordinal), "Demoting an alert stripped its quote body.");
        foreach (var kind in Enum.GetValues<MarkdownAlertKind>())
        {
            Check(editor.SetAlertKind(kind) && editor.Formatting.AlertKind == kind, "Could not choose " + kind + " from a quote.");
            Check(!editor.SetAlertKind(kind), "Choosing the current type created another edit.");
        }

        editor.Text = "[**Keep**](guide)  \r\nthis line";
        session.Select(3, 1);
        Check(
            editor.SetAlertKind(MarkdownAlertKind.Note)
            && editor.Text == "> [!NOTE]\r\n> [**Keep**](guide)  \r\n> this line"
            && session.Selection == new CanvasSelection(3, 1), "Promoting a paragraph lost its markup, break, or selection.");
        editor.Text = "plain\n> Existing quote";
        Check(
            editor.SetAlertKind(MarkdownAlertKind.Tip) && editor.Text == "> [!TIP]\n> plain\n\n> Existing quote",
            "Promoting a paragraph absorbed the following quote.");
        editor.Text = "> [!TIP] is literal here.\n>\n> [!TIP]\n> Body";
        Check(
            editor.SetAlertKind(MarkdownAlertKind.Warning) && editor.Text == "> [!TIP] is literal here.\n>\n> [!WARNING]\n> Body",
            "An alert marker in prose was mistaken for the header.");
        editor.Text = "> [!TIP]\n> A **formatted** line.";
        editor.SetHeadingLevel(2);
        Check(editor.Text == "## A **formatted** line.", "The heading command could not restyle a single-paragraph alert.");
        editor.Undo();
        Check(editor.Text == "> [!TIP]\n> A **formatted** line.", "Restyling an alert required multiple undo steps.");
        editor.Text = "> [!custom]";
        Check(editor.SetAlertKind(MarkdownAlertKind.Caution), "An imported alert type could not be changed.");
        session.Replace("Body", typing: true);
        Check(editor.Text == "> [!CAUTION]" + session.Document.Newline + "> Body", "Typing into an empty alert overwrote its marker.");
        editor.IsReadOnly = true;
        Check(
            !editor.SetAlertKind(MarkdownAlertKind.Note) && !editor.Formatting.CanChangeAlertKind, "Read-only mode allowed an alert edit.");
        editor.IsReadOnly = false;
        editor.Configuration = new() { WriteFeatures = MarkdownFeatures.GitHub & ~MarkdownFeatures.Alerts };
        Check(
            !editor.SetAlertKind(MarkdownAlertKind.Note)
            && editor.Formatting.AlertKind == MarkdownAlertKind.Caution
            && !editor.Formatting.CanChangeAlertKind, "The alert picker ignored the feature policy.");
        Check(editor.SetAlertKind(null) && editor.Text == "> Body", "Disabling alert creation prevented removing an existing marker.");
        editor.Configuration = null;
        editor.Text = "";
        Check(editor.SetAlertKind(MarkdownAlertKind.Tip), "An empty body paragraph could not become an alert.");
        session.Replace("Start here", typing: true);
        Check(editor.Text == "> [!TIP]" + session.Document.Newline + "> Start here", "A new alert did not accept typing in its body.");
        Console.WriteLine("PASS CanvasAlertTypeMenusAndEditing");
    }

    private async Task BlockVisualsAndAlignment(MarkdownEditor editor)
    {
        this._window.Content = editor;
        await WaitFor(() => editor.IsLoaded && editor.Layout is not null, () => "The editor did not reattach after viewer scenarios.");
        await this.EditAlertTypes(editor);
        const string blocks
            = "# Heading\n\nProse\n\n| Column |\n| --- |\n| Cell |\n\n> Quote\n\n> [!NOTE]\n> Alert\n>\n> Another paragraph\n\n"
              + "- Root\n  - Middle\n    - Leaf\n    - Sibling\n- Next\n\n<div>\n\nFirst\n\nLast\n\n</div>\n\nAfter";
        editor.Configuration = null;
        editor.IsReadOnly = false;
        editor.RenderResources = null;
        editor.Text = blocks;
        editor.Height = 720;
        var session = editor.Session;

        CanvasParagraph Part(string text)
        {
            return session.Document.Parts.Single(p => p.Text == text);
        }

        Rect Bounds(string text)
        {
            return editor.Layout!.Bounds(Part(text));
        }

        await WaitFor(
            () => editor.Layout?.Boxes.Count == session.Document.Parts.Count && editor.ActualHeight >= 710,
            () => "The mixed document did not arrange.");
        var left = Bounds("Heading").Left;
        Check(
            new[] { "Prose", "Column", "Quote", "Alert", "Root" }.All(text => Bounds(text).Left == left), "Top-level block edges differ.");
        var alert = editor.Layout!.AlertTitles.Single();
        var rail = editor.Layout.BlockBounds(Part("Alert").Block!.Parent!);
        var first = editor.Layout.Boxes.Single(b => b.Part == Part("Alert"));
        Check(
            alert.Kind == "Note"
            && rail.Left == left
            && Math.Abs(alert.Bounds.Top - rail.Top - 8) < .01
            && Math.Abs(rail.Bottom - Bounds("Another paragraph").Bottom - 8) < .01
            && alert.Bounds.Left == first.Origin.X
            && first.Origin.X - left == editor.FontSize * 1.25
            && Math.Abs(first.Origin.Y - alert.Bounds.Bottom - 16) < .01,
            $"Alert {alert.Kind}: rail {rail}, title {alert.Bounds}, body {first.Origin}, bottom {Bounds("Another paragraph").Bottom}, left {left}, em {editor.FontSize}.");
        Check(
            editor.Layout.Hit(new(alert.Bounds.Left, alert.Bounds.Top)).Part == first.Part && Visuals<PathIcon>(editor).Any(),
            "The alert title lost its icon or intercepted editing its body.");
        Check(Bounds("Middle").Left - left == 16 && Bounds("Leaf").Left - Bounds("Middle").Left == 16, "List nesting drifted.");
        Check(
            Math.Abs(Bounds("Column").Top - Bounds("Prose").Bottom - 16) < .01
            && Math.Abs(Bounds("Quote").Top - Bounds("Cell").Bottom - 16) < .01
            && Math.Abs(Bounds("First").Top - Bounds("Next").Bottom - 16) < .01
            && Math.Abs(Bounds("Middle").Top - Bounds("Root").Bottom - 4) < .01, "Inconsistent block gaps.");
        var leaf = Bounds("Leaf");
        editor.HoverDocument(new(leaf.Left + 25, leaf.Top + 6));
        var grips = editor.Handles.Where(h => h.Visibility == Visibility.Visible).ToArray();
        Check(
            grips.Length == 1 && AutomationProperties.GetName(grips[0]).Contains("List item"),
            "The nested item must expose a single item grip.");
        var div = session.Document.HtmlBlockAt(new(Part("First").Start, Part("Last").End), divOnly: true)!;
        Check(
            editor.Layout!.ContainerBounds(session.Document, div).Contains(new Point(left, Bounds("Last").Bottom))
            && session.Document.HtmlBlockAt(new(Part("Last").Start, Part("After").End), divOnly: true) is null,
            "The active div outline did not follow its whole range.");
        var ruled = Bounds("Heading").Height;
        editor.RenderResources = new()
        {
            ["HeadingRuleThickness"] = 0d,
            ["ParagraphSpacing"] = 9d,
            ["AlertVerticalPadding"] = 12d,
            ["QuoteInset"] = 24d,
            ["AlertTitleSpacing"] = 6d,
            ["CodeBlockBackground"] = new SolidColorBrush(Colors.Red),
            ["TableAlternateRowBackground"] = new SolidColorBrush(Colors.Green),
            ["NoteForeground"] = new SolidColorBrush(Colors.Blue),
        };
        await WaitFor(
            () => editor.Layout?.Boxes.Count > 0 && Bounds("Heading").Height < ruled,
            () => "Disabling the heading rule did not release its padding.");
        Check(Math.Abs(Bounds("Prose").Top - Bounds("Heading").Bottom - 9) < .01, "Paragraph spacing override was ignored.");
        var changedTitle = editor.Layout!.AlertTitles.Single();
        var ink = editor.Layout.Ink;
        Check(
            ink.CodeBackground == Colors.Red && ink.TableBackground == Colors.Green && ink.Alerts["note"] == Colors.Blue,
            "The editor conflated code, table and alert colors.");
        Check(
            changedTitle.Bounds.Left - left == 24 + editor.FontSize / 4
            && Math.Abs(changedTitle.Bounds.Top - editor.Layout.BlockBounds(Part("Alert").Block!.Parent!).Top - 12) < .01
            && Math.Abs(Bounds("Alert").Top - changedTitle.Bounds.Bottom - 6) < .01, "The editor ignored quote or alert metrics.");
        editor.RenderResources = null;
        Console.WriteLine("PASS BlockAlignmentSpacingGripsAndHeadingMetrics");

        var config = new MarkdownConfiguration();
        editor.Configuration = config;
        const string html = "<DIV class='lead' data-tip='align=left' ALIGN = 'center'>\r\n\r\n## **Title**\r\n\r\nFollow up.\r\n\r\n</DIV>";
        editor.Text = html;
        var title = Part("Title");
        session.Select(title.End, title.Start + 1);
        var selection = session.Selection;
        Check(
            title.Alignment == TableColumnAlign.Center && !editor.SetBlockAlignment(TextAlignment.Right),
            "Default policy should read existing alignment.");
        config.WriteFeatures |= MarkdownFeatures.BlockAlignment;
        Check(
            editor.SetBlockAlignment(TextAlignment.Right)
            && editor.Text == html.Replace("'center'", "'right'", StringComparison.Ordinal)
            && session.Selection == selection
            && Part("Follow up.").Alignment == TableColumnAlign.Right, "Changing an existing div lost source or the selection.");
        editor.Undo();
        Check(editor.Text == html && session.Selection == selection, "Undo did not restore the exact original tag and selection.");
        Check(
            editor.SetBlockAlignment(null) && editor.Text == html.Replace(" ALIGN = 'center'", "", StringComparison.Ordinal),
            "Default alignment removed more than the authored attribute.");
        editor.Undo();
        editor.IsReadOnly = true;
        Check(!editor.SetBlockAlignment(TextAlignment.Left), "The read-only editor wrote an alignment.");
        editor.IsReadOnly = false;
        config.ReadFeatures &= ~MarkdownFeatures.BlockAlignment;
        Check(
            Part("Title").Alignment is null
            && !editor.Document.UsedFeatures.HasFlag(MarkdownFeatures.BlockAlignment)
            && !editor.SetBlockAlignment(TextAlignment.Left)
            && editor.Text == html, "Disabling reads changed source or allowed an invisible edit.");
        config.ReadFeatures |= MarkdownFeatures.BlockAlignment;
        Check(editor.Document.UsedFeatures.HasFlag(MarkdownFeatures.BlockAlignment), "The DOM lost the alignment feature.");

        const string plain = "# Before\r\nText **here**.\r\n## After";
        editor.Text = plain;
        title = Part("Text here.");
        session.Select(title.End, title.Start + 2);
        selection = session.Selection;
        Check(
            editor.SetBlockAlignment(TextAlignment.Center)
            && editor.Text.Contains("<div align=\"center\">\r\n\r\nText **here**.\r\n\r\n</div>", StringComparison.Ordinal)
            && Part("Text here.").Alignment == TableColumnAlign.Center
            && session.Selection == selection, "Wrapping Markdown changed its formatting or selection.");
        editor.Undo();
        Check(editor.Text == plain, "Undo did not restore the unwrapped paragraph.");

        const string nested = "<ul><li><div align='left'><p align='center'>Label</p></div></li><li>Sibling</li></ul>";
        editor.Text = nested;
        session.Select(Part("Label").Start, Part("Label").End);
        Check(
            editor.SetBlockAlignment(TextAlignment.Right)
            && editor.Text == nested.Replace("'center'", "'right'", StringComparison.Ordinal)
            && Part("Label").Alignment == TableColumnAlign.Right
            && Part("Sibling").Alignment is null, "An alignment edit escaped its list paragraph.");
        Check(
            editor.SetBlockAlignment(null) && Part("Label").Alignment == TableColumnAlign.Left,
            "The paragraph did not inherit the surrounding div alignment.");

        var viewer = new MarkdownViewer { Text = "<p align='right'>Label</p>", Configuration = config };
        this._window.Content = viewer;
        var reader = await WaitForReader(viewer);

        CanvasParagraph First()
        {
            return reader.Session.Document.Parts[0];
        }

        Check(First().Alignment == TableColumnAlign.Right, "Viewer ignored authored alignment.");
        config.ReadFeatures &= ~MarkdownFeatures.BlockAlignment;
        Check(First().Alignment != TableColumnAlign.Right && First().Text == "Label", "Disabling alignment lost the content.");
        viewer.Text = "<p>Plain</p>";
        Check(First().Text == "Plain", "The viewer exposed raw HTML.");
        config.ReadFeatures |= MarkdownFeatures.BlockAlignment;
        viewer.Text = nested;
        Check(First().Alignment == TableColumnAlign.Center, "The viewer lost alignment in an HTML list.");
        this._window.Content = editor;
        Console.WriteLine("PASS BlockAlignmentReadWriteUndoAndViewer");
    }
}
