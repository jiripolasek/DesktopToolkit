// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

public partial class App
{
    private async Task BlockExtensionViewport()
    {
        var count = 0;
        var editorCalls = 0;

        FrameworkElement? Render(MarkdownBlockContext context)
        {
            count++;
            if (context.IsEditor)
            {
                editorCalls++;
            }

            if (context.Content == "failure")
            {
                throw new InvalidOperationException();
            }

            if (context.Content == "fallback")
            {
                return null;
            }

            return new TextBlock { Text = context.Content, Height = 56 };
        }

        var config = new MarkdownConfiguration
        {
            BlockExtensions = (MarkdownBlockExtension[])
            [
                new("issue", MarkdownBlockSyntax.SingleLine("::issue "), Render),
                new("box", MarkdownBlockSyntax.Container(":::box", ":::"), Render),
                new("diagram", MarkdownBlockSyntax.CodeFence("mermaid"), Render),
            ],
        };
        const string intro
            = ":::box Demo\n::issue first\n\n**Child**\n:::\n\n~~~mermaid\nchart\n~~~\n\n::issue failure\n\n::issue fallback\n\n";
        var source = intro + string.Join("\n\n", Enumerable.Range(0, 400).Select(i => $"::issue target-{i:D4}"));
        var snapshot = MarkdownDocumentSnapshot.Parse(source, config);
        var viewer = new MarkdownViewer { Document = snapshot, Width = 440, Height = 300, ViewportRenderingThreshold = 1 };
        this._window.Content = viewer;
        await WaitFor(
            () => Visuals<MarkdownEditor>(viewer).Any(v => v.Layout is not null && v.PreviewElements.Count() >= 3),
            () => $"Matched blocks did not use the native viewport. Factory calls {count}.");
        var surface = Visuals<MarkdownEditor>(viewer).Single();

        TextBlock? Label(string text)
        {
            return surface.PreviewElements.OfType<TextBlock>().SingleOrDefault(t => t.Text == text);
        }

        var first = Label("first")!;
        Check(
            surface.IsReadOnly
            && surface.Document == snapshot
            && count < 60
            && editorCalls == 0
            && first is not null
            && Label("Demo") is not null
            && Label("chart") is not null
            && Label("target-0350") is null,
            $"The viewport used the wrong context or realized distant elements. Calls {count}, editor {editorCalls}.");
        var layout = surface.Layout!;
        Console.WriteLine($"The viewport made {count} initial factory calls for 405 matches.");
        Check(
            layout.BlockPreviews[0].Bounds.Bottom <= layout.BlockPreviews[1].Bounds.Top
            && layout.Boxes[0].Bounds == layout.BlockPreviews[1].Bounds
            && layout.Boxes[1].Part.Text == "Child"
            && layout.Boxes[1].Bounds.Top >= layout.Boxes[0].Bounds.Bottom
            && surface.CodeHeaders.Count == 0, "The viewer overlapped its container, lost a child, or duplicated leaf source.");
        Check(
            layout.Boxes[0].IsReplacement
            && !layout.Boxes[1].IsReplacement
            && layout.Boxes[2].IsReplacement
            && !layout.Boxes[3].IsReplacement
            && !layout.Boxes[4].IsReplacement, "A failed factory hid native content or a leaf kept its text.");
        first!.Height = 126;
        await WaitFor(
            () => Math.Abs(surface.Layout!.Boxes[0].Bounds.Height - 126) < 1
                  && surface.Layout.Boxes[1].Bounds.Top >= surface.Layout.Boxes[0].Bounds.Bottom,
            () => "A resized leaf did not move its following paragraph.");
        Check(viewer.FindNext("target-0350") is { } match && viewer.RevealMatch(match), "Search could not reveal a custom block.");
        await WaitFor(
            () => Label("target-0350") is { IsLoaded: true } && !first.IsLoaded && surface.ScrollOffset > 5000,
            () => $"Search did not realize the target and release the old window. Offset {surface.ScrollOffset}, calls {count}.");
        var target = Label("target-0350")!;
        var position = target.TransformToVisual(surface).TransformPoint(new(0, 0));
        Check(
            position.Y >= -1 && position.Y < surface.ActualHeight && count < 120 && first.Parent is null,
            $"The target moved out of view or retained an old element. Y {position.Y}, calls {count}.");
        var originalWidth = surface.Layout!.BlockPreviews.Single(p => p.Preview.Block.ExtensionContent == "target-0350").Bounds.Width;
        viewer.Width = 310;
        await WaitFor(
            () => target.IsLoaded
                  && surface.Layout!.BlockPreviews.Any(p =>
                      p.Preview.Block.ExtensionContent == "target-0350" && p.Bounds.Width < originalWidth - 100),
            () => "A width change did not update the live preview.");
        var previous = Label("target-0349")!;

        double TargetY()
        {
            return target.TransformToVisual(surface).TransformPoint(new(0, 0)).Y;
        }

        var y = TargetY();
        var offset = surface.ScrollOffset;
        previous.Height += 75;
        await WaitFor(
            () => Math.Abs(surface.ScrollOffset - offset - 75) < 2
                  && Math.Abs(TargetY() - y) < 2
                  && surface.Layout!.BlockPreviews.Any(p =>
                      p.Preview.Block.ExtensionContent == "target-0349" && Math.Abs(p.Bounds.Height - 131) < 1),
            () => $"Unexpected resize. Result Y {y} to {TargetY()}, scroll offset {offset} to {surface.ScrollOffset}.");
        Check(viewer.RevealMatch(viewer.FindNext("target-0399")!), "Could not navigate to the last leaf.");
        await WaitFor(
            () => Label("target-0399") is { IsLoaded: true } last
                  && last.TransformToVisual(surface).TransformPoint(new(0, 0)).Y is >= 0 and < 300,
            () => $"The last leaf stayed beyond the scroll extent. Offset {surface.ScrollOffset}, height {surface.Layout!.Height}.");
        Check(viewer.RevealMatch(viewer.FindNext("first")!), "Could not return to the first leaf.");
        await WaitFor(
            () => Label("first") is { IsLoaded: true } again && first != again && !target.IsLoaded,
            () => "Scrolling back did not replace the recycled element.");
        var cards = new MarkdownConfiguration { BlockExtensions = ExampleExtensions() };
        viewer.Document = MarkdownDocumentSnapshot.Parse("[Link](file)\n\n:::box Empty\n:::\n\nAfter", cards);
        await WaitFor(
            () => Label("view-card=[Link](file)") is { IsLoaded: true } && Label("view-box=Empty") is { IsLoaded: true },
            () => "The structural replacement or empty container did not render.");
        var card = surface.Layout!.Boxes[0];
        var point = new Windows.Foundation.Point(card.Bounds.Left + 2, card.Bounds.Top + 2);
        Check(
            card.IsReplacement
            && surface.Layout.CharacterAt(card, point) is null
            && surface.ContextMenuAt(point) is null
            && surface.Layout.Boxes[1].IsReplacement
            && surface.Layout.Boxes[2].Part.Text == "After",
            "The viewport exposed a hidden link or added an editable line to an empty container.");
        viewer.Document = MarkdownDocumentSnapshot.Parse(":::box fallback\nChild\n:::", config);
        await WaitFor(
            () => surface.Layout?.ContainerCaptions.SingleOrDefault().Caption is { } caption
                  && caption.Part.Text == ":::box fallback"
                  && caption.Bounds.Bottom <= surface.Layout.Boxes[0].Bounds.Top
                  && surface.Layout.Boxes[0].Part.Text == "Child", () => "A declined container lost its opening line or body.");
        viewer.Document = MarkdownDocumentSnapshot.Parse("::issue updated", config);
        await WaitFor(
            () => !target.IsLoaded && Label("updated") is { IsLoaded: true } && surface.PreviewElements.Count() == 1,
            () => "Rebinding the viewport left stale previews.");
        viewer.ViewportRenderingThreshold = 0;
        await WaitFor(
            () => ReaderCanvas(viewer) == surface && surface.PreviewElements.Count() == 1 && Label("updated") is { IsLoaded: true },
            () => "Changing the threshold lost the canvas custom block.");
    }

    private async Task BlockExtensionViewportEditing()
    {
        var count = 0;
        var config = new MarkdownConfiguration
        {
            BlockExtensions = new MarkdownBlockExtension[]
            {
                new(
                    "item", MarkdownBlockSyntax.SingleLine("::item "), context =>
                    {
                        count++;
                        return new TextBlock { Text = context.IsEditor ? context.Content : "viewer", Height = 96 };
                    }),
            },
        };
        var source = string.Join("\n\n", Enumerable.Range(0, 80).Select(i => $"::item note-{i:D2}"));
        var editor = new MarkdownEditor { Width = 420, Height = 230, Configuration = config, Text = source };
        this._window.Content = editor;

        TextBlock? Label(string text)
        {
            return editor.PreviewElements.OfType<TextBlock>().SingleOrDefault(t => t.Text == text);
        }

        await WaitFor(() => Label("note-00") is { IsLoaded: true }, () => "The first editable preview did not load.");
        Check(count < 25 && Label("note-60") is null, $"A short, tall document eagerly created {count} elements.");
        Check(editor.RevealMatch(editor.FindNext("note-60")!), "The editor could not reveal a distant leaf.");

        bool Visible(string text)
        {
            return editor.Layout!.VisibleBoxes(editor.ScrollOffset, editor.ScrollOffset + editor.ActualHeight)
                .Any(b => b.Part.Text == "::item " + text && !b.IsReplacement);
        }

        await WaitFor(
            () => Visible("note-60") && Label("note-60") is { IsLoaded: true } && Label("note-00") is null,
            () => $"The editable text and preview did not scroll together. Offset {editor.ScrollOffset}.");
        var before = Label("note-60")!;
        editor.Session.Replace("revised");
        await WaitFor(
            () => !before.IsLoaded && Visible("revised") && Label("revised") is { IsLoaded: true },
            () =>
                $"Editing a distant preview lost its position. Offset {editor.ScrollOffset}, labels {string.Join(",", editor.PreviewElements.OfType<TextBlock>().Select(t => t.Text))}.");
        editor.Session.Undo(false);
        await WaitFor(
            () => editor.Text == source && Visible("note-60") && Label("note-60") is { IsLoaded: true } && Label("revised") is null,
            () => "Undo failed to restore the original preview and editable text.");
    }
}
