// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Windows.System;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

public partial class App
{
    private static IExpandCollapseProvider DisclosureControl(FrameworkElement root, string title)
    {
        var button = Visuals<MarkdownDisclosureButton>(root).Single(b => AutomationProperties.GetName(b) == title);
        return (IExpandCollapseProvider)FrameworkElementAutomationPeer.CreatePeerForElement(button)
            .GetPattern(PatternInterface.ExpandCollapse);
    }

    private async Task DisclosureLayout()
    {
        const string source = "Outside\n\n- Before\n  - Before child\n\n<details open>\n<summary>More</summary>\n\n"
                              + "Inside\n\n- After\n  - After child\n\n> - Quoted\n\n</details>";
        var editor = new MarkdownEditor { Text = source, Width = 430, Height = 400 };
        this._window.Content = editor;
        await WaitFor(() => editor.Layout?.Boxes.Count > 0 && editor.DisclosureButtons.Any(), () => "Missing editor disclosure.");
        CheckLayout(editor.Layout!);

        var viewer = new MarkdownViewer
        {
            Document = editor.Document, Width = 430, Height = 400,
            RenderResources = new() { ["ListBulletIndent"] = 0d, ["ListIndent"] = 28d },
        };
        this._window.Content = viewer;
        var reader = await WaitForReader(viewer);
        DisclosureControl(viewer, "More").Collapse();
        DisclosureControl(viewer, "More").Expand();
        CheckLayout(reader.Layout!);
        Console.WriteLine("PASS DisclosureLayout");

        static void CheckLayout(MarkdownCanvasLayout layout)
        {
            MarkdownCanvasLayout.Box Box(string text) => layout.Boxes.Single(b => b.Part.Text == text);

            var before = Box("Before");
            var after = Box("After");
            Check(
                after.Marker.Left == before.Marker.Left && after.Origin.X == before.Origin.X && after.Bounds.Width == before.Bounds.Width,
                $"List text moved from {before.Origin.X} to {after.Origin.X} inside details.");
            Check(
                Box("After child").Origin.X == Box("Before child").Origin.X
                && Box("After child").Origin.X == after.Origin.X + layout.Metrics.ListIndent,
                "A nested list lost its own indentation.");
            var left = Box("Outside").Origin.X;
            Check(
                Box("Inside").Origin.X == left && layout.BlockBounds(Box("Quoted").Part.Quote!).Left == left
                && Box("More").Origin.X == left + MarkdownCanvasLayout.DisclosureIndent,
                "Only the summary should reserve space for the disclosure button.");
        }
    }

    private async Task DisclosureSections(MarkdownEditor editor)
    {
        const string source = "Before\r\n\r\n<details open='false'><summary><strong>Install</strong></summary>Visible</details>\r\n\r\n"
                              + "<DETAILS data-tip='a > b'>\r\n<summary>More</summary>\r\n<br/>\r\nFollow [a link](https://example.org).\r\n\r\n"
                              + "<details>\r\n<summary>Nested</summary>\r\n\r\n## Hidden heading\r\n\r\n```html\r\n</details>\r\n```\r\n\r\n</details>\r\n\r\n</DETAILS>\r\n\r\nAfter";
        this._window.Content = editor;
        editor.Configuration = null;
        editor.IsReadOnly = false;
        editor.Text = source;
        await WaitFor(() => editor.DisclosureButtons.Count() == 2, () => "Editor did not arrange the disclosures.");
        var session = editor.Session;
        var snapshot = editor.Document;
        var heading = snapshot.Outline.Single();
        Check(
            session.Document.Text == "Before\nInstall\nVisible\nMore\nAfter"
            && session.Document.Disclosures.Count == 2
            && session.Document.Disclosures[0].Summary!.Runs[0].Style.HasFlag(MarkdownStyle.Bold),
            "Incorrect initial disclosure projection: " + session.Document.Text);
        var more = DisclosureControl(editor, "More");
        more.Expand();
        Check(
            more.ExpandCollapseState == ExpandCollapseState.Expanded
            && session.Document.Text.Contains("Follow a link.")
            && !session.Document.Text.Contains("Hidden heading")
            && editor.Document == snapshot
            && !session.CanUndo, "Opening changed the source or revealed a nested body.");
        Check(
            editor.ScrollToHeading(heading)
            && session.Document.Text.Contains("</details>")
            && editor.Selection.ActiveSourceOffset == source.IndexOf("Hidden heading", StringComparison.Ordinal),
            "Navigation failed to open the nested section or the code fence closed it.");
        var nested = session.Document.Disclosures.Single(g => g.SummaryLabel == "Nested");
        session.Select(nested.Summary!.End, nested.Summary.End);
        session.Replace(" title", typing: true);
        Check(
            editor.Text == source.Replace("Nested</summary>", "Nested title</summary>") && session.Document.Text.Contains("Hidden heading"),
            "Editing a title lost markup or fold state.");
        editor.Undo();
        Check(editor.Text == source, "Undo did not preserve the original source.");
        editor.SetCaretFromSourceOffset(source.IndexOf("Follow", StringComparison.Ordinal));
        session.Replace("Please ");
        Check(editor.Text == source.Replace("Follow", "Please Follow"), "Typing in the body changed its surrounding HTML.");
        editor.Undo();
        more = DisclosureControl(editor, "More");
        more.Collapse();
        Check(
            !session.Document.Text.Contains("Follow") && session.Document.PartAt(session.Selection.Active).Text == "More",
            "Collapsing left a hidden caret.");
        var after = session.Document.Parts.Single(p => p.Text == "After");
        session.Select(after.Start, after.Start);
        session.Delete(false);
        Check(editor.Text == source, "Backspace across a folded body deleted hidden source.");
        editor.Text = "<details></details>";
        Check(
            session.Document.Text.Length == 0 && session.Document.Disclosures.Single().SummaryLabel == "Details", "Missing default label.");
        session.Replace("Options");
        Check(editor.Text == "<details><summary>Options</summary></details>", "Typing a missing summary changed the wrapper.");
        editor.HandleKey(VirtualKey.Enter, false, false);
        session.Replace("Body");
        Check(
            editor.Text == "<details><summary>Options</summary>Body</details>" && session.Document.Text == "Options\nBody",
            "Cannot write into an empty body.");
        editor.HandleKey(VirtualKey.Enter, false, false);
        session.Replace("Second");
        Check(
            editor.Text == "<details><summary>Options</summary>Body\n\nSecond</details>"
            && session.Document.Text == "Options\nBody\nSecond",
            "Enter did not create an editable paragraph inside the disclosure: " + session.Document.Text);
        editor.HandleKey(VirtualKey.Enter, true, false);
        session.Replace("Outside");
        Check(editor.Text.EndsWith("</details>\n\nOutside", StringComparison.Ordinal), "Ctrl+Enter did not leave the disclosure.");
        editor.Text = "Existing";
        editor.InsertCollapsibleSection();
        Check(session.Document.Disclosures.Single().Expanded && !session.Selection.Empty, "Inserting a section did not select its title.");
        session.Replace("Instructions");
        Check(
            editor.Text == "Existing\n\n<details>\n<summary>Instructions</summary>\n\n</details>",
            "Inserting or naming a section damaged its source.");
        editor.Undo();
        editor.Undo();
        Check(editor.Text == "Existing", "Undo failed to remove the inserted section.");
        editor.Text = string.Concat(Enumerable.Repeat("Above\n\n", 35))
                      + "<details><summary>Toggle here</summary>Body</details>\n\n"
                      + string.Concat(Enumerable.Repeat("Below\n\n", 20));
        editor.FocusDocument();
        var scroll = Visuals<ScrollViewer>(editor.ViewportElement).First();
        var summary = editor.Layout!.Bounds(session.Document.Disclosures.Single().Summary!);
        var target = summary.Top - 30;
        await WaitFor(
            () =>
            {
                var top = editor.ScrollOffset;
                if (top > 0 && summary.Top >= top && summary.Bottom <= top + scroll.ViewportHeight)
                {
                    return true;
                }

                // A pending focus or layout update can supersede the scroll request.
                if (scroll.ScrollableHeight >= target)
                {
                    scroll.ChangeView(null, target, null, true);
                }

                return false;
            }, () => $"Disclosure at {summary.Top} is outside the viewport. Offset {editor.ScrollOffset}, limit {scroll.ScrollableHeight}.");

        var offset = editor.ScrollOffset;
        var extent = scroll.ExtentHeight;
        var toggle = DisclosureControl(editor, "Toggle here");
        toggle.Expand();
        await WaitFor(() => scroll.ExtentHeight > extent, () => "The expanded disclosure did not increase the scroll extent.");
        Check(toggle.ExpandCollapseState == ExpandCollapseState.Expanded, "The disclosure stayed collapsed.");
        Check(
            Math.Abs(editor.ScrollOffset - offset) < 2 && session.Selection.Active == 0,
            $"Toggling moved the viewport from {offset} to {editor.ScrollOffset} with caret {session.Selection.Active}.");
        editor.Text = "```html\n<details open><summary>Example</summary></details>\n```";
        Check(
            session.Document.Disclosures.Count == 0 && session.Document.Text.Contains("<details open>"),
            "A fenced example became interactive.");
        editor.Configuration = new() { ReadFeatures = MarkdownFeatures.GitHub & ~MarkdownFeatures.Html };
        editor.Text = source;
        Check(session.Document.Disclosures.Count == 0, "HTML opt-out still creates disclosures.");
        Console.WriteLine("PASS EditableDisclosureSections");

        var viewer = new MarkdownViewer { Document = snapshot, Width = 450, Height = 330 };
        this._window.Content = viewer;
        await WaitFor(() => Visuals<MarkdownDisclosureButton>(viewer).Count() == 2, () => "Viewer did not create disclosure controls.");
        Check(
            DisclosureControl(viewer, "Install").ExpandCollapseState == ExpandCollapseState.Expanded
            && DisclosureControl(viewer, "More").ExpandCollapseState == ExpandCollapseState.Collapsed,
            "Viewer initial states disagree with the source.");
        Check(
            viewer.ScrollToHeading(heading) && DisclosureControl(viewer, "Nested").ExpandCollapseState == ExpandCollapseState.Expanded,
            "Viewer navigation did not open both ancestors.");
        var surface = await WaitForReader(viewer);
        Check(
            surface.Layout!.Boxes.Any(b => b.Part.Markup.Any(m => m.Address?.Contains("example.org") == true)),
            "A disclosure body link was displayed as plain text.");
        DisclosureControl(viewer, "More").Collapse();
        Check(
            !Visuals<MarkdownDisclosureButton>(viewer).Any(b => AutomationProperties.GetName(b) == "Nested") && viewer.Text == source,
            "Closing a section left its body exposed or changed its source.");
        Console.WriteLine("PASS ViewerDisclosureNavigationAndLinks");
    }
}
