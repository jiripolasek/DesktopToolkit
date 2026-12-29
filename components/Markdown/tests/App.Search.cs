// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using JPSoftworks.DesktopToolkit.Localization;
using Microsoft.Graphics.Canvas;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Windows.Foundation;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

public partial class App
{
    private const string SearchExample = "# Co**lo**r\r\n\r\nColorful [COLOR](https://example.org/COLOR) and color.\r\n\r\n"
                                         + "| Name | Value |\r\n| --- | --- |\r\n| Rose | **Color** |\r\n\r\n"
                                         + "<details><summary>More</summary><p>Color inside.</p></details>";

    private Task FindReplaceTransactions(MarkdownEditor view)
    {
        view.LoadSource(SearchExample);
        var original = view.Document;
        const MarkdownSearchOptions whole = MarkdownSearchOptions.WholeWord;
        var matches = view.FindAll("color", whole);
        Check(
            SearchExample.Substring(matches[0].SourceStart, matches[0].SourceLength) == "Co**lo**r",
            "The source range omitted inline Markdown.");
        Check(
            matches.Select(m => m.Text).SequenceEqual(new[] { "Color", "COLOR", "color", "Color", "Color" }),
            "Search lost formatting, case, a cell, or a folded hit.");
        Check(
            matches.All(m => m.Document == original)
            && view.FindAll("Color", whole | MarkdownSearchOptions.MatchCase).Count == 3
            && view.FindAll("color").Count == 6
            && view.FindAll("example.org").Count == 0
            && view.FindAll("Rose Color").Count == 0, "Incorrect search scope.");
        Check(
            view.FindPrevious("color", matches[0], whole)?.SourceStart == matches[^1].SourceStart
            && view.FindNext("color", matches[^1], whole, wrap: false) is null, "Previous or non-wrapping next escaped the result set.");
        Check(
            view.RevealMatch(matches[^1]) && view.Session.Document.Disclosures.Single().Expanded, "Reveal did not expand the folded hit.");
        var doc = view.Session.Document;
        view.Session.Select(doc.Text.Length, 0);
        var selection = view.Session.Selection;
        var changes = 0;
        view.DocumentChanged += OnChange;
        try
        {
            Check(view.ReplaceAll("color", "tone", whole) == 5 && changes == 1, "Replace All was not one notification.");
            var expected = SearchExample.Replace("Co**lo**r", "tone").Replace("[COLOR]", "[tone]").Replace("and color.", "and tone.")
                .Replace("**Color**", "**tone**").Replace("Color inside", "tone inside");
            Check(view.Text == expected, "Replace All rewrote surrounding Markdown: " + view.Text);
            Check(!view.RevealMatch(matches[0]) && !view.ReplaceMatch(matches[0], "stale"), "A stale result was accepted.");
            view.Undo();
            Check(
                view.Text == SearchExample && view.Session.Selection == selection && !view.Formatting.CanUndo,
                "Undo lost source or selection direction.");
            view.Redo();
            Check(view.Text == expected, "Redo did not reproduce the replacement.");
        }
        finally
        {
            view.DocumentChanged -= OnChange;
        }

        view.LoadSource("| A |\n| --- |\n| word |\n\n> ~~~\n> word word\n> ~~~\n\nText \U0001F680 and e\u0301. ![word](image.png)");
        Check(
            view.FindAll("word").Count == 3
            && view.FindAll("\uD83D").Count == 0
            && view.FindAll("e\u0301").Count == 1
            && view.FindAll("\u0301").Count == 0, "Search split an object or grapheme.");
        Check(
            view.ReplaceAll("word", "|x|") == 3
            && view.Text.Contains("| \\|x\\| |")
            && view.Text.Contains("> |x| |x|")
            && view.Text.Contains("![word](image.png)"), view.Text);
        view.Undo();
        var result = view.FindAll("word")[0];
        view.IsReadOnly = true;
        Check(
            view.RevealMatch(result) && !view.ReplaceMatch(result, "bad") && view.ReplaceAll("word", "bad") == 0,
            "Read-only policy failed.");
        view.IsReadOnly = false;
        view.LoadSource("**blue**berry and `red`");
        Check(view.ReplaceMatch(view.FindAll("uebe").Single(), "oom") && view.Session.Document.Text == "bloomrry and red", view.Text);
        view.Undo();
        Check(view.ReplaceMatch(view.FindAll("red").Single(), "a`b") && view.Session.Document.Text == "blueberry and a`b", view.Text);
        view.LoadSource("one one");
        Check(
            view.ReplaceAll("one", "one") == 0 && view.ReplaceAll("", "x") == 0 && !view.Formatting.CanUndo,
            "No-op edits entered history.");
        view.LoadSource("---\ntitle: Secret\n---\n\nSecret in prose.");
        var configuration = new MarkdownConfiguration();
        view.Configuration = configuration;
        Check(view.FindAll("Secret").Count == 2, "Visible YAML value was not searchable.");
        configuration.WriteFeatures &= ~MarkdownFeatures.FrontMatter;
        Check(
            view.ReplaceAll("Secret", "New") == 0 && view.Text.EndsWith("Secret in prose."),
            "A protected result allowed a partial replacement.");
        configuration.FrontMatterVisibility = MarkdownFrontMatterVisibility.Viewer;
        Check(
            view.FindAll("Secret").Count == 1 && view.ReplaceAll("Secret", "New") == 1 && view.Text.Contains("title: Secret"),
            "Hidden metadata was searched or overwritten.");
        return Task.CompletedTask;

        void OnChange(object? sender, EventArgs args)
        {
            changes++;
        }
    }

    private async Task ViewerSearchAndBar()
    {
        var viewer = new MarkdownViewer { Text = SearchExample, Height = 190, Width = 480 };
        this._window.Content = viewer;
        await WaitFor(() => viewer.IsLoaded && ViewerScroll(viewer).ViewportHeight > 0, () => "Search viewer did not load.");
        var results = viewer.FindAll("color", MarkdownSearchOptions.WholeWord);
        Check(results.Count == 5, "Viewer did not search the complete revision.");
        foreach (var index in new[] { 0, 3, 4, 2 })
        {
            var found = viewer.RevealMatch(results[index]);
            var selected = ReaderCanvas(viewer).FindSelection();
            Check(found && selected == results[index].Text, $"Viewer result {index} selected '{selected}'.");
        }

        Check(viewer.ShowFindBar(), "The viewer Find bar did not open.");
        FindField(viewer, "MarkdownFindQuery").Text = "Rose";
        await WaitFor(() => ReaderCanvas(viewer).FindSelection() == "Rose", () => "Viewer Find bar missed the nested cell.");
        CheckFindBarWidth(viewer);
        viewer.Configuration = new() { IsFindBarEnabled = false };
        Check(!viewer.ShowFindBar() && viewer.FindNext("Rose")?.Text == "Rose", "Disabling the UI disabled host search.");

        var editor = new MarkdownEditor { Text = "needle needle", Width = 460, Height = 230 };
        this._window.Content = editor;
        await WaitFor(() => editor.Layout is not null, () => "Search editor did not load.");
        var peer = Microsoft.UI.Xaml.Automation.Peers.FrameworkElementAutomationPeer.CreatePeerForElement(editor);
        Check(peer.IsKeyboardFocusable(), "The document peer cannot receive keyboard focus.");
        peer.SetFocus();
        Check(editor.Input.FocusState != FocusState.Unfocused, "Automation focus did not reach the document input.");
        Check(editor.ShowFindBar(replace: true), "The editor Replace bar did not open.");
        FindField(editor, "MarkdownFindQuery").Text = "needle";
        FindField(editor, "MarkdownReplacement").Text = "done";
        var all = Visuals<Button>(editor).Single(b => AutomationProperties.GetAutomationId(b) == "MarkdownReplaceAll");
        await WaitFor(() => all.IsEnabled, () => "Search did not enable Replace all.");
        CheckFindBarWidth(editor);
        await CheckFindTranslation(editor, all);
        Invoke(all);
        await WaitFor(() => editor.Text == "done done", () => "The Replace all button did not update the document.");
        editor.Undo();
        Check(editor.Text == "needle needle" && !editor.Formatting.CanUndo, "Bar replacements did not undo together.");
    }

    private static void CheckFindBarWidth(FrameworkElement host)
    {
        var width = host.Width;
        host.Width = 320;
        host.UpdateLayout();
        var query = FindField(host, "MarkdownFindQuery");
        var left = query.TransformToVisual(host).TransformPoint(default).X;
        Check(left >= 0 && query.ActualWidth >= 80 && left + query.ActualWidth <= host.ActualWidth,
            "The query field must fit inside a narrow document.");
        host.Width = width;
        host.UpdateLayout();
    }

    private static async Task CheckFindTranslation(MarkdownEditor editor, Button all)
    {
        var query = FindField(editor, "MarkdownFindQuery");
        var replacement = FindField(editor, "MarkdownReplacement");
        var toggle = Visuals<Button>(editor).Single(b => AutomationProperties.GetAutomationId(b) == "MarkdownShowReplacement");
        var close = Visuals<Button>(editor).Single(b => AutomationProperties.GetAutomationId(b) == "MarkdownCloseFind");
        AutomationProperties.SetName(close, "Dismiss search");
        var original = ToolkitLocalization.StringResourceLoader;
        var strings = new FindStrings();
        var selection = editor.Selection;
        var placeholder = query.PlaceholderText;
        try
        {
            ToolkitLocalization.StringResourceLoader = strings;
            Check(query.PlaceholderText == "Query" && AutomationProperties.GetName(query) == "Query"
                && replacement.PlaceholderText == "Substitute" && AutomationProperties.GetName(replacement) == "Substitute"
                && AutomationProperties.GetItemStatus(toggle) == "Open", "The active Find bar kept stale field names or state.");
            strings.Query = "Search here";
            ToolkitLocalization.InvalidateStringResources();
            Check(query.PlaceholderText == strings.Query && AutomationProperties.GetName(query) == strings.Query
                && AutomationProperties.GetName(all) == "Change every match" && ToolTipService.GetToolTip(all) is "Change every match"
                && AutomationProperties.GetName(close) == "Dismiss search"
                && Visuals<TextBlock>(editor).Any(block => block.Text == "Result 1/2"),
                "The active Find bar did not refresh its query, action labels and current match.");
            Check(query.Text == "needle" && replacement.Text == "done" && editor.Selection.Equals(selection),
                "Refreshing Find strings changed the search or selection.");
            strings.ResultFormat = "Current search result number {0} out of {1} matching items";
            ToolkitLocalization.InvalidateStringResources();
            CheckFindBarWidth(editor);
            Invoke(toggle);
            await WaitFor(() => AutomationProperties.GetItemStatus(toggle) == "Closed", () => "Missing collapsed replacement status.");
            Invoke(toggle);
            await WaitFor(() => AutomationProperties.GetItemStatus(toggle) == "Open", () => "Missing expanded replacement status.");
        }
        finally
        {
            ToolkitLocalization.StringResourceLoader = original;
        }

        Check(query.PlaceholderText == placeholder, "Restoring the loader did not restore the query hint.");
    }

    private sealed class FindStrings : IStringResourceLoader
    {
        public string Query { get; set; } = "Query";

        public string ResultFormat { get; set; } = "Result {0}/{1}";

        public string? GetString(string catalogName, string key) => key switch
        {
            "FindText" => this.Query,
            "ReplacementText" => "Substitute",
            "ReplaceAll" => "Change every match",
            "ReplacementExpanded" => "Open",
            "ReplacementCollapsed" => "Closed",
            "MatchNumber" => this.ResultFormat,
            _ => null,
        };
    }

    private async Task LongTextSelection()
    {
        var editor = new MarkdownEditor { Width = 480, Height = 180 };
        var viewer = new MarkdownViewer { Width = 480, Height = 180 };
        this._window.Content = new StackPanel { Children = { editor, viewer } };
        foreach (var source in new[] { new string('A', 32_001) + "Z", Convert.ToBase64String(new byte[80_000]) })
        {
            editor.LoadSource(source);
            viewer.Text = source;
            var reader = await WaitForReader(viewer);
            await WaitFor(
                () => editor.Layout?.Boxes.FirstOrDefault()?.Part == editor.Session.Document.Parts[0],
                () => "The editor did not lay out the long paragraph.");
            var tail = source[^1..];
            var match = editor.FindNext(tail)!;
            Check(editor.RevealMatch(match) && viewer.RevealMatch(viewer.FindNext(tail)!), "Could not reveal the final character.");
            foreach (var surface in new[] { editor, reader })
            {
                var layout = surface.Layout!;
                var session = surface.Session;
                Check(session.Document.Text == source && surface.FindSelection() == tail, "The long paragraph or selection was truncated.");
                using var target = new CanvasRenderTarget(layout.Boxes[0].Layout.Device, 480, 180, 96);
                // Win2D can report a failed draw only when the drawing session closes.
                using var drawing = target.CreateDrawingSession();
                layout.Draw(drawing, session.Document, session.Selection, layout.Height - 180, 180, false, false, false, _ => null);
            }

            Check(
                editor.ReplaceMatch(match, "Q") && editor.Text == source[..^1] + "Q" && editor.Undo() && editor.Text == source,
                "Editing the final character or undoing the edit changed the rest of the paragraph.");
        }
    }

    private async Task DistantTableGeometry(MarkdownEditor view)
    {
        var rows = Enumerable.Range(1, 320).Select(i => $"| Station {i} | Reading {i} |");
        const string wrapped = "Observe the north hedge and compare the previous measurement. ";
        view.LoadSource(
            "| Station | Observation |\n| --- | --- |\n"
            + string.Join("\n", rows)
            + "\n| Last | "
            + string.Concat(Enumerable.Repeat(wrapped, 8))
            + "**final reading** |");
        var part = view.Session.Document.Parts[^1];
        var layout = view.Layout!;
        var cell = layout.CellBounds(part);
        var box = layout.Boxes[^1];
        Check(
            cell.Top > 5000 && cell.Height > 100 && layout.RealizedShapeCount < 160,
            "The cold table must keep exact distant row bounds and release offscreen layouts.");
        Check(
            Math.Abs(cell.Bottom - (box.Origin.Y + box.Layout.LayoutBounds.Height + 7)) < 1,
            "The distant wrapped cell was clipped or its measured height was estimated.");
        Check(view.RevealMatch(view.FindNext("final reading")!), "Cannot reveal a distant table cell.");
        await WaitFor(
            () => view.ScrollOffset > 5000
                  && view.Layout!.VisibleBoxes(view.ScrollOffset, view.ScrollOffset + view.ActualHeight).Any(b => b.Part == part),
            () => "The distant cell did not enter the viewport.");
        Check(
            view.Layout!.CellBounds(part) == cell && view.Layout.RealizedShapeCount < 160,
            "Realizing a distant row changed its bounds or retained the rest of the table.");
    }

    private async Task DistantSearchAndLayout(MarkdownEditor view)
    {
        var source = string.Join(
                         "\n\n",
                         Enumerable.Range(1, 1200).Select(i =>
                             "Paragraph "
                             + i
                             + " records a measurement before the afternoon survey. "
                             + "This sample wraps at narrow widths and identifies each record."))
                     + "\n\n## Distant marker";
        view.LoadSource(source);
        Check(
            view.ReplaceAll("measurement", "reading") == 1200 && view.FindAll("reading").Count == 1200,
            "Large Replace All lost occurrences.");
        view.Undo();
        Check(view.Text == source && !view.Formatting.CanUndo, "Large Replace All did not undo atomically.");
        var match = view.FindNext("Distant marker")!;
        Check(view.Layout!.RealizedShapeCount < 100 && view.RevealMatch(match), "Initial layout retained offscreen native text.");
        var part = view.Session.Document.Parts[^1];
        await WaitFor(
            () => view.ScrollOffset > 10000
                  && view.Layout!.VisibleBoxes(view.ScrollOffset, view.ScrollOffset + view.ActualHeight).Any(b => b.Part == part),
            () => "The offscreen match did not enter the viewport.");
        Check(
            view.Session.Document.Text[view.Session.Selection.Start..view.Session.Selection.End] == match.Text,
            "The distant selection disagrees with search.");
        var scroll = Visuals<ScrollViewer>(view).First();
        scroll.ChangeView(null, view.Layout.Bounds(view.Session.Document.Parts[600]).Top + 4, null, true);
        await WaitFor(
            () => view.Layout.HoverAt(new Point(42, view.ScrollOffset + 1), true) == view.Session.Document.Parts[600],
            () => "Scroll anchor drifted.");
        view.Width = 320;
        await WaitFor(
            () => view.ActualWidth == 320
                  && view.Layout.HoverAt(new Point(42, view.ScrollOffset + 1), true) == view.Session.Document.Parts[600],
            () => "Resize lost the first visible paragraph.");
        view.Session.Select(view.Session.Document.Text.Length, 0);
        Check(
            view.Session.Selection.Start == 0
            && view.Session.Selection.End == view.Session.Document.Text.Length
            && view.Layout.RealizedShapeCount < 140, "Cross-document selection forced full realization.");

        var viewer = new MarkdownViewer { Document = view.Document, ViewportRenderingThreshold = 4096, Height = 240, Width = 420 };
        this._window.Content = viewer;
        await WaitFor(
            () => Visuals<MarkdownEditor>(viewer).Any(v => v.Layout is not null), () => "Large viewer did not create its native viewport.");
        var surface = Visuals<MarkdownEditor>(viewer).Single();
        Check(
            surface.IsReadOnly && surface.Document == viewer.Document && viewer.RevealMatch(viewer.FindPrevious("Distant marker")!),
            "Viewport viewer did not share the revision or reveal the result.");
        await WaitFor(() => surface.ScrollOffset > 10000, () => "Large viewer failed to scroll.");
        viewer.ViewportRenderingThreshold = 1;
        viewer.Text = "# Custom";
        var rendered = 0;

        void RenderHeading(object? sender, MarkdownBlockRenderingEventArgs args)
        {
            rendered++;
            args.Element = new TextBlock { Text = "Host heading" };
        }

        viewer.BlockRendering += RenderHeading;
        await WaitFor(
            () => rendered > 0 && Visuals<TextBlock>(viewer).Any(t => t.Text == "Host heading"),
            () => "The host replacement did not render on the canvas.");
        Check(ReaderCanvas(viewer) == surface && viewer.RevealMatch(viewer.FindNext("Custom")!), "Host rendering broke canvas navigation.");
        viewer.ViewportRenderingThreshold = 4096;
        viewer.BlockRendering -= RenderHeading;
        viewer.Text = "Small **again**";
        await WaitForReader(viewer);
        Check(
            ReaderCanvas(viewer) == surface && surface.Session.Document.Text == "Small again",
            "The smaller revision did not replace the large canvas document.");
        viewer.Document = view.Document;
        await WaitFor(
            () => Visuals<MarkdownEditor>(viewer).Contains(surface) && surface.Document == view.Document && surface.Layout is not null,
            () => "Reopening a large document did not reuse the viewport and bind the current revision.");
    }
}
