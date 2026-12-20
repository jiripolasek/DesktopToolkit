// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Input;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Text;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;
using Windows.System;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

public partial class App
{
    private const string TokenMarker = "{{registry:contoso}}";
    private const string TokenLabel = "Contoso settings";
    private const string TokenAddress = "regedit2://HKCU/Software/Contoso";

    private static Dictionary<string, MarkdownInlineToken> TokenMap()
    {
        return new() { ["registry:contoso"] = new(TokenLabel) { Glyph = "\uE713", Target = TokenAddress }, ["ready"] = new("Ready"), };
    }

    private static async Task InlineTokenEditing()
    {
        const string source = "A " + TokenMarker + " B";
        var map = TokenMap();
        var options = new MarkdownConfiguration { InlineTokens = map };
        var snapshot = MarkdownDocumentSnapshot.Parse(source, options);
        map.Clear();
        Check(
            new MarkdownCanvasDocument(MarkdownDocumentSnapshot.Parse(source)).Text == source,
            "The default Markdown dialect replaced a token marker.");
        var inline = snapshot.Blocks.Single().Inlines.Single(i => i.Kind == MarkdownInlineKind.Token);
        Check(
            inline.GetSourceText() == TokenMarker && inline.Text == TokenLabel && inline.Token?.Target == TokenAddress,
            "The snapshot lost the authored marker or its captured descriptor.");
        var editor = new MarkdownEditor { Configuration = options, Text = source };
        var session = editor.Session;
        const int start = 2;
        var end = start + TokenLabel.Length;
        Check(
            session.Document.Text == "A " + TokenLabel + " B"
            && session.Step(start, true) == end
            && session.Step(end, false) == start
            && editor.TrySetSelection(new(editor.Document, start + 3, start + 3))
            && session.Selection.Active == start, "Token movement or a source offset allowed an interior caret.");
        session.Select(end, start);
        Check(
            editor.Selection.IsBackward
            && editor.Selection.SourceLength == TokenMarker.Length
            && session.Copy() is { Text: TokenLabel, Markdown: TokenMarker },
            "A reversed selection did not map the label to the entire marker.");
        var data = session.Copy()!.Package(null, editor.Document.ReadFeatures, configuration: options).GetView();
        Check(
            await data.GetTextAsync() == TokenLabel
            && await MarkdownClipboard.ReadMarkdownAsync(data) == TokenMarker
            && (await data.GetHtmlFormatAsync()).Contains(TokenLabel, StringComparison.Ordinal),
            "A clipboard format lost the token source or the visible label.");
        foreach (var forward in new[] { false, true })
        {
            var position = forward ? start : end;
            session.Select(position, position);
            session.Delete(forward);
            Check(editor.Text == "A  B" && session.Selection.Active == start, "Deleting a token damaged surrounding prose.");
            editor.Undo();
            Check(editor.Text == source && session.Selection.Active == position, "Undo lost the marker or caret.");
        }

        session.Select(end, start);
        session.Replace("updated");
        Check(editor.Text == "A updated B", "Replacement left part of the marker behind.");
        options.InlineTokens = new Dictionary<string, MarkdownInlineToken> { ["registry:contoso"] = new("New") };
        editor.Undo();
        Check(
            editor.Text == source
            && session.Copy() is { Text: "New", Markdown: TokenMarker }
            && new MarkdownCanvasDocument(snapshot).Text == "A " + TokenLabel + " B",
            "Changing registrations mutated a snapshot or lost the undo selection.");
        options.InlineTokens = TokenMap();
        editor.Text = @"\{{ready}} `{{ready}}` <kbd>{{ready}}</kbd> {{_other_}} {{READY}} {{ready}}";
        Check(
            session.Document.Text == "{{ready}} {{ready}} {{ready}} {{_other_}} {{READY}} Ready",
            "Escaped, code, unknown or differently cased markers were recognized.");
        session.Select(0, 9);
        Check(session.Copy() is { Markdown: @"\{{ready}}" }, "Markdown copy unescaped a literal token marker.");
        editor.Text = "{{ready}}{{ready}}";
        Check(
            session.Step(0, true) == 5
            && session.Step(5, true) == 10
            && session.Step(10, false) == 5
            && session.Step(0, true, word: true) == 5
            && session.Step(10, false, word: true) == 5, "Adjacent tokens merged into a single unit.");
        editor.Text = "x{{ready}}\u0301y";
        Check(session.Step(1, true) == 6 && session.Step(6, false) == 1, "A combining mark joined its neighboring token.");
        editor.Text = "Before ";
        session.Select(7, 7);
        foreach (var c in "{{ready}}")
        {
            session.Replace(c.ToString(), typing: true);
        }

        Check(
            editor.Text == "Before {{ready}}" && session.Document.Text == "Before Ready" && session.Selection.Active == 12,
            "Completing a marker lost the authored text or misplaced the caret.");
        editor.Text = "| Key |\r\n| --- |\r\n| " + TokenMarker + " |";
        var cell = session.Document.Parts.Last();
        session.Select(cell.Start, cell.End);
        Check(session.Copy() is { Text: TokenLabel, Markdown: TokenMarker }, "A pipe cell lost the marker.");
        session.Delete(false);
        Check(editor.Text == "| Key |\r\n| --- |\r\n|  |", "Removing a token damaged the pipe table.");
        editor.Text = "<table><tr><td>{{ready}}</td><td><code>{{ready}}</code></td></tr></table>";
        Check(session.Document.Text == "Ready\t{{ready}}", "HTML cells ignored token or code boundaries.");
        editor.Text = "<table><tr><td>{{ready}}</td><td>Keep</td><td>Skip</td></tr></table>";
        session.Select(0, session.Document.Parts[1].End);
        Check(
            session.Copy() is { Text: "Ready\tKeep" } cells && cells.Markdown.Contains("{{ready}}", StringComparison.Ordinal),
            "Copying part of an HTML table lost the token marker.");
    }

    private static Task LinkTokenMatching()
    {
        const string link = "[**Maya** Chen](person:maya)";
        const string source = "By " + link + " and [Sam](person:sam).";
        var calls = 0;
        var options = new MarkdownConfiguration
        {
            LinkTokenPatterns = new[]
            {
                MarkdownLinkTokenPattern.FromCallback(
                    "PERSON:*", (request, label) =>
                    {
                        calls++;
                        return request.Address == "person:maya" ? new MarkdownInlineToken("@" + label) : null;
                    }),
            },
        };
        var snapshot = MarkdownDocumentSnapshot.Parse(source, options);
        Check(
            snapshot.Blocks.Single().Inlines[1].Kind == MarkdownInlineKind.Link && calls == 0,
            "Parsing invoked a selector or replaced the authored link.");
        var editor = new MarkdownEditor { Configuration = options, Document = snapshot };
        var session = editor.Session;
        const int start = 3;
        var end = start + "@Maya Chen".Length;
        Check(
            session.Document.Text == "By @Maya Chen and Sam."
            && session.Step(start, true) == end
            && session.Document.Parts[0].Markup.Any(mark => mark.Address == "person:sam"),
            "A mapped link lost its label, atomic movement or regular link fallback.");
        Check(
            new MarkdownCanvasDocument(snapshot).Text == session.Document.Text && calls == 2,
            "The snapshot did not cache both successful and unsuccessful matches.");
        session.Select(start, end);
        Check(session.Copy() is { Text: "@Maya Chen", Markdown: link }, "Copy lost the authored link or badge label.");
        session.Delete(false);
        Check(editor.Text == "By  and [Sam](person:sam).", "Deleting the badge left part of the link behind.");
        editor.Undo();
        Check(editor.Text == source, "Undo did not restore the authored link.");
        options.LinkTokenPatterns = new[]
        {
            MarkdownLinkTokenPattern.FromCallback("person:*", (_, _) => null),
            new MarkdownLinkTokenPattern("person:s?m", new MarkdownInlineToken("Samantha") { Target = "profile:sam" }),
        };
        Check(
            session.Document.Text == "By Maya Chen and Samantha."
            && session.Document.Parts[0].Markup.Any(mark => mark.TokenTarget == "profile:sam"),
            "The next matching rule did not supply the badge and its activation target.");
        return Task.CompletedTask;
    }

    private async Task InlineTokenControls()
    {
        var opened = new List<string>();
        var options = new MarkdownConfiguration
        {
            InlineTokens = TokenMap(),
            HandleLink = request =>
            {
                opened.Add(request.Address);
                return true;
            },
        };
        const string source = "Use " + TokenMarker + " or {{ready}}.";
        var editor = new MarkdownEditor { Configuration = options, Text = source, Width = 440, Height = 110 };
        var viewer = new MarkdownViewer { Configuration = options, Text = source, Width = 440, Height = 110 };
        this._window.Content = new StackPanel { Children = { editor, viewer } };
        var reader = await WaitForReader(viewer);
        await WaitFor(() => editor.Layout?.Boxes.Count == 1, () => "The editor did not lay out the token.");
        const int start = 4;
        var end = start + TokenLabel.Length;
        foreach (var surface in new[] { reader, editor })
        {
            var layout = surface.Layout!;
            var box = layout.Boxes.Single();
            var region = layout.Rectangles(start, end).Single();
            var middle = region.Top + region.Height / 2;
            var point = new Point(region.Left + 4, middle);
            Check(
                box.Layout.GetInlineObject(start) is not null
                && layout.Hit(point).Position == start
                && layout.Hit(new(region.Right - 4, middle)).Position == end
                && surface.CursorAt(point, followLinks: true) == InputSystemCursorShape.Hand,
                "The visual or hit target split an inline token.");
            using var pixels = RenderLinkSample(surface, _ => null);
            var y = (int)region.Top + 3;
            var height = (int)region.Height - 6;
            Check(
                pixels.GetPixelColors((int)region.Left + 4, y, 14, height).Any(pixel => pixel.A > 128)
                && pixels.GetPixelColors((int)region.Left + 30, y, (int)region.Width - 36, height).Any(pixel => pixel.A > 128),
                "The token did not paint both its glyph and its label.");
            var peer = ReaderPeer(surface);
            var range = peer.Range(start, start);
            range.ExpandToEnclosingUnit(TextUnit.Character);
            Check(
                range.GetText(-1) == TokenLabel
                && peer.Nodes.Single(n => n.Kind == AutomationControlType.Hyperlink).GetName() == TokenLabel,
                "Automation did not expose a single named token.");
        }

        Check(
            opened.Count == 0
            && reader.HandleKey(VirtualKey.Tab, false, false)
            && reader.Session.Selection == new CanvasSelection(start, end)
            && reader.HandleKey(VirtualKey.Enter, false, false)
            && opened.SequenceEqual(new[] { TokenAddress })
            && !reader.HandleKey(VirtualKey.Tab, false, false),
            "Tab or Enter skipped the interactive token or invoked the passive status.");
        var target = editor.Layout!.Rectangles(start, end).Single();
        var item = editor.ContextMenuAt(new Point(target.Left + 5, target.Top + 6))!.Items.OfType<MenuFlyoutItem>()
            .Single(i => AutomationProperties.GetAutomationId(i) == "CanvasOpenLink");
        Invoke(item);
        Check(opened.Count == 2 && opened[1] == TokenAddress, "The editor did not invoke the configured target.");
        ReaderPeer(reader).Nodes.Single(n => n.Kind == AutomationControlType.Hyperlink).Invoke();
        await WaitFor(() => opened.Count == 3, () => "UI Automation could not invoke the token.");

        var oldWidth = reader.Layout!.Rectangles(start, end).Single().Width;
        var replacement = TokenMap();
        replacement["registry:contoso"] = new(TokenLabel);
        viewer.Document = MarkdownDocumentSnapshot.Parse(source, new MarkdownConfiguration { InlineTokens = replacement });
        reader = await WaitForReader(viewer);
        Check(
            reader.Layout!.Rectangles(start, end).Single().Width < oldWidth
            && ReaderPeer(reader).Nodes.All(n => n.Kind != AutomationControlType.Hyperlink),
            "A new snapshot with the same label retained the old glyph or target.");

        var fill = Microsoft.UI.Colors.Green;
        var people = new MarkdownConfiguration
        {
            LinkTokenPatterns = new[]
            {
                MarkdownLinkTokenPattern.FromCallback("person:*", (_, name) => new MarkdownInlineToken(name) { Background = fill }),
            },
        };
        foreach (var color in new[] { Microsoft.UI.Colors.Green, Microsoft.UI.Colors.Purple })
        {
            fill = color;
            viewer.Document = MarkdownDocumentSnapshot.Parse("By [Maya Chen](person:maya)", people);
            reader = await WaitForReader(viewer);
            using var pixels = RenderLinkSample(reader, _ => null);
            Check(
                pixels.GetPixelColors().Contains(color) != reader.Layout!.Ink.IsHighContrast,
                $"The refreshed badge did not respect the requested color {color} or high contrast.");
        }
    }

    private async Task InlineTokenViewport()
    {
        var calls = 0;
        var matches = 0;
        var options = new MarkdownConfiguration
        {
            InlineTokens = TokenMap(),
            LinkTokenPatterns = new[]
            {
                MarkdownLinkTokenPattern.FromCallback(
                    "person:*", (_, label) =>
                    {
                        matches++;
                        return new MarkdownInlineToken(label);
                    }),
            },
            ResolveResource = request =>
            {
                calls++;
                return request.ResolvedUri;
            },
            LinkIconPatterns = new[]
            {
                MarkdownLinkIconPattern.FromCallback(
                    "*", (_, _) =>
                    {
                        calls++;
                        return null;
                    })
            },
        };
        var rows = Enumerable.Range(0, 360).Select(i => $"| {i:D3} {TokenMarker} | [Maya Chen](person:maya) |");
        var viewer = new MarkdownViewer
        {
            Configuration = options, Width = 380, Height = 190, Text = "| Item | Reviewer |\n| --- | --- |\n" + string.Join('\n', rows),
        };
        this._window.Content = viewer;
        var reader = await WaitForReader(viewer);
        var parts = reader.Session.Document.Parts;
        var first = parts[2];
        var last = parts[^2];
        var layout = reader.Layout!;
        var bounds = layout.CellBounds(last);
        Check(
            layout.BoxFor(first).Layout.GetInlineObject(4) is not null && layout.RealizedShapeCount < 80 && calls == 0 && matches == 1,
            "Measuring the table realized all rows or called the host.");
        reader.Reveal(last.Start);
        await WaitFor(() => reader.Layout!.Covers(bounds.Top, bounds.Height), () => "The last token was not revealed.");
        Check(
            reader.Layout!.BoxFor(last).Layout.GetInlineObject(4) is not null
            && reader.Layout.BoxFor(parts[^1]).Layout.GetInlineObject(0) is not null
            && reader.Layout.CellBounds(last) == bounds
            && reader.Layout.RealizedShapeCount < 80
            && calls == 0
            && matches == 1, "Scrolling tokens shifted table geometry, retained distant rows or called a link callback.");
    }
}
