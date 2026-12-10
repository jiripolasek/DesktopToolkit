// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Windows.Foundation;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

public partial class App
{
    private async Task BlockContainerDrag()
    {
        const string original = "Above\n\n:::visit Visit checklist\nInside\n:::\n\nBelow";
        var view = new MarkdownEditor
        {
            Width = 580,
            Height = 540,
            Text = original,
            Configuration = new() { BlockExtensions = Samples.MarkdownPreviewExample.SampleBlocks() },
        };
        this._window.Content = view;
        await WaitFor(
            () => view.Layout?.BlockPreviews.Count == 1 && view.PreviewElements.All(e => e.IsLoaded),
            () => "The drag target was not realized.");
        var session = view.Session;
        var grip = view.BlockHandle;

        Point At(string text, double slice = .5)
        {
            var rect = view.Layout!.Bounds(session.Document.Parts.Single(p => p.Text == text));
            return new(rect.Left + 35, rect.Top + rect.Height * slice);
        }

        Point Header()
        {
            var rect = view.Layout!.BlockPreviews.Single().Bounds;
            return new(rect.Left + 60, rect.Top + rect.Height / 2);
        }

        void Drag(string part, Point to, string expected)
        {
            var before = view.Text;
            view.HoverDocument(At(part));
            Check(grip.Visibility == Visibility.Visible && view.BeginHandleDrag(grip), "Missing grip on " + part);
            view.UpdateHandleDrag(new(to.X, to.Y - view.ScrollOffset));
            Check(view.HandleDropMark is not null && view.Text == before, "No valid drop preview for " + part + " in " + before);
            Check(
                view.FinishHandleDrag(to, true) && view.Text == expected && view.HandleDropMark is null,
                "Wrong drop for " + part + ": " + view.Text);
            view.Undo();
            Check(view.Text == before && !session.CanUndo, "The drop did not undo in a single step.");
            view.Redo();
            Check(view.Text == expected, "The drop did not redo.");
        }

        Drag("Above", Header(), ":::visit Visit checklist\nAbove\n\nInside\n:::\n\nBelow");
        view.LoadSource(original);
        view.HoverDocument(At("Inside"));
        Check(AutomationProperties.GetName(grip).Contains("Paragraph"), "An only child cannot leave the preview.");
        Drag("Inside", At("Below", .7), "Above\n\n:::visit Visit checklist\n:::\n\nBelow\n\nInside");
        view.LoadSource(view.Text);
        Drag("Inside", Header(), original);

        view.LoadSource(":::visit A\nAlpha\n:::\n\n:::visit B\nBeta\n:::\n\nMove");
        view.HoverDocument(At("Move"));
        Check(view.BeginHandleDrag(grip), "Could not begin container transfer.");
        view.UpdateHandleDrag(At("Alpha", .7));
        Check(view.HandleDropMark is not null, "First container did not accept the drop.");
        view.UpdateHandleDrag(At("Beta", .7));
        Check(
            view.FinishHandleDrag(At("Beta", .7), true) && view.Text == ":::visit A\nAlpha\n:::\n\n:::visit B\nBeta\n\nMove\n:::",
            "Drop cache reused an index in another container.");
        view.Undo();
        Drag("Alpha", At("Beta", .7), ":::visit A\n:::\n\n:::visit B\nBeta\n\nAlpha\n:::\n\nMove");

        var sample = Samples.MarkdownPreviewExample.VisitExample.ReplaceLineEndings("\n");
        view.LoadSource(sample + "\n\nTail");
        var progress = view.Layout!.BlockPreviews.Single(p => p.Preview.Block.ExtensionId == "checklist").Bounds;
        var press = new Point(progress.Left + 20, progress.Top + progress.Height / 2);
        var to = At("Tail", .7);
        view.BeginSelectionGesture(press, false);
        view.UpdateSelectionGesture(to);
        view.EndSelectionGesture(to, false);
        var tasks = sample[sample.IndexOf("- [x]", StringComparison.Ordinal)..^4];
        Check(
            view.Text == ":::visit Visit checklist\nCheck the **south wall** at midday.\n:::\n\nTail\n\n" + tasks
            && session.Copy()?.Markdown == tasks, "Dragging the progress header lost the task list or the Visit delimiters.");
        progress = view.Layout!.BlockPreviews.Single(p => p.Preview.Block.ExtensionId == "checklist").Bounds;
        press = new(progress.Left + 20, progress.Top + progress.Height / 2);
        to = At("Check the south wall at midday.", .7);
        view.BeginSelectionGesture(press, false);
        view.UpdateSelectionGesture(to);
        view.EndSelectionGesture(to, false);
        Check(view.Text == sample + "\n\nTail" && session.Copy()?.Markdown == tasks, "Returning the task list changed the sample.");

        view.LoadSource(":::visit A\nOuter\n\n:::visit B\nInner\n:::\n:::\n\nTail");
        var outer = session.Document.Blocks[0];
        var inner = outer.Children[1];
        Check(
            view.BlockDropAt(outer, At("Inner")) is null && session.PrepareBlockMove(outer, inner, 0) is null && !session.CanUndo,
            "A container accepted its own ancestor.");
        Drag("Tail", At("Inner", .7), ":::visit A\nOuter\n\n:::visit B\nInner\n\nTail\n:::\n:::");
        view.LoadSource("Plain\n\n> Quote\n\nAfter");
        Drag("Plain", At("Quote", .75), "> Quote\n>\n> Plain\n\nAfter");
        view.LoadSource("Plain\n\n> Quote\n\nAfter");
        SelectQuotedParagraph(view, At("Quote"));
        Drag("Quote", At("After", .75), "Plain\n\n>\n\nAfter\n\nQuote");
        view.LoadSource("Plain\n\n> Quote\n\nAfter");
        view.IsReadOnly = true;
        Check(view.BlockDropAt(session.Document.Blocks[0], At("Quote")) is null, "Read-only editor offered a move.");
    }

    private static void ContainerMoveSource()
    {
        var view = new MarkdownEditor { Configuration = new() { BlockExtensions = Samples.MarkdownPreviewExample.SampleBlocks() } };
        var session = view.Session;

        void Move(string source, string expected, int[] path, int[] target, int index)
        {
            view.LoadSource(source);

            CanvasBlock Resolve(int[] keys)
            {
                var block = session.Document.Blocks[keys[0]];
                foreach (var key in keys.Skip(1))
                {
                    block = block.Children[key];
                }

                return block;
            }

            var block = Resolve(path);
            var selection = block.Selection;
            session.Select(selection.Active, selection.Anchor);
            var before = session.Selection;
            var move = session.PrepareBlockMove(block, target.Length == 0 ? null : Resolve(target), index);
            Check(move is not null, "Rejected transfer from " + source + " to " + expected);
            Check(session.ApplyBlockMove(move) && view.Text == expected, "Expected " + expected + " but moved to " + view.Text);
            Check(session.Selection.Anchor >= session.Selection.Active, "Lost directed selection.");
            Check(!session.ApplyBlockMove(move), "Committed a stale transfer.");
            view.Undo();
            Check(view.Text == source && !session.CanUndo && session.Selection == before, "Move damaged source or selection after undo.");
        }

        Move("Move **this**\r\n\r\n> [!TIP]\r\n> Existing", "> [!TIP]\r\n> Existing\r\n>\r\n> Move **this**", [0], [1], 1);
        Move("> [!TIP]\n> A\n>\n> B\n\nEnd", "> [!TIP]\n> B\n\nEnd\n\nA", [0, 0], [], 2);
        Move("> [!TIP]\n> Only\n\nEnd", "> [!TIP]\n\nEnd\n\nOnly", [0, 0], [], 2);
        Move("Plain\n\n> Outer\n>\n> > Inner", "> Outer\n>\n> > Inner\n> >\n> > Plain", [0], [1, 1], 1);
        Move("> Outer\n>\n> > Inner\n> >\n> > Plain", "Plain\n\n> Outer\n>\n> > Inner", [0, 1, 1], [], 0);
        Move("~~~cs\n  x();\n\ny();\n~~~\n\n> Body", "> Body\n>\n> ~~~cs\n>   x();\n>\n> y();\n> ~~~", [0], [1], 1);
        Move("Body\n\n>", "> Body", [0], [1], 0);
        Move("Body\n\n> [!TIP]", "> [!TIP]\n> Body", [0], [1], 0);
        Move("Body\n\n- [ ] Task\n- Next", "- [ ] Task\n\n  Body\n- Next", [0], [1, 0], 1);
        Move("- [ ] Task\n\n  Body\n- Next", "- [ ] Task\n- Next\n\nBody", [0, 0, 1], [], 1);
        Move("One\n\n<div align=\"center\">\n\nTwo\n\n</div>", "<div align=\"center\">\n\nTwo\n\nOne\n\n</div>", [0], [1], 1);
        Move("<div>\n\nFirst\n\nSecond\n\n</div>\n\nEnd", "<div>\n\nFirst\n\n</div>\n\nEnd\n\nSecond", [0, 1], [], 2);
        Move("<div>\n\nOnly\n\n</div>\n\nEnd", "<div>\n\n</div>\n\nEnd\n\nOnly", [0, 0], [], 2);
        Move("Only\n\n<div>\n\n</div>", "<div>\n\nOnly\n\n</div>", [0], [1], 0);
        Move(
            "One\n\n<details open>\n<summary>More</summary>\n\nTwo\n\n</details>",
            "<details open>\n<summary>More</summary>\n\nTwo\n\nOne\n\n</details>", [0], [1], 1);
        Move(
            "<details open>\n<summary>More</summary>\n\nOnly\n\n</details>\n\nEnd",
            "<details open>\n<summary>More</summary>\n\n</details>\n\nEnd\n\nOnly", [0, 0], [], 2);
        Move(":::visit A\nAlpha\n:::\n\n> Quote", "> Quote\n>\n> :::visit A\n> Alpha\n> :::", [0], [1], 1);
        Move("# Title\n\n:::visit A\nIntro\n:::", ":::visit A\nIntro\n\n# Title\n:::", [0], [1], 1);
        Move("| A | B |\n|---|---|\n| 1 | 2 |\n\n:::visit A\n:::", ":::visit A\n| A | B |\n|---|---|\n| 1 | 2 |\n:::", [0], [1], 0);
        Move("> First\n>\n> Last\n\n:::visit A\n:::", "> Last\n\n:::visit A\nFirst\n:::", [0, 0], [1], 0);
        Move("> Quote\n>\n> :::visit A\n> Alpha\n> :::", ":::visit A\nAlpha\n:::\n\n> Quote", [0, 1], [], 0);
        Move("- [x] First\n- [ ] Other\n\n:::visit A\nText\n:::", "- [ ] Other\n\n:::visit A\nText\n\n- [x] First\n:::", [0, 0], [1], 1);
        Move("- One\n- Two\n\n> - Three\n> - Four", "- Two\n\n> - Three\n> - One\n> - Four", [0, 0], [1, 0], 1);

        Move("- One\n  - Child\n- Two\n\n> 9. Nine", "- Two\n\n> 9. Nine\n> 10. One\n>     - Child", [0, 0], [1, 0], 1);
        Move("Start[^a]\n\nBody\n\n[^a]: Label", "Start[^a]\n\n[^a]: Label\n\n    Body", [1], [2], 0);
        Move("Start[^a]\n\n[^a]: Label\n\n    Body", "Body\n\nStart[^a]\n\n[^a]: Label", [1, 0], [], 0);
        Move(
            "<ul><li>One</li><li>Two</li></ul>\n\n<ol><li>Three</li></ol>", "<ul><li>Two</li></ul>\n\n<ol><li>Three</li><li>One</li></ol>",
            [0, 0], [1], 1);

        // Sibling HTML elements written without blank lines, like a README hero, are separate blocks.
        const string hero = "<p align=\"center\">\n  <img src=\"hero.png\" />\n</p>\n<h1 align=\"center\">\n  <span>Title</span>\n</h1>\n"
                            + "<p align=\"center\">\n  <span>Summary.</span>\n</p>\n<h3 align=\"center\">\n  <a href=\"#a\">A</a>\n</h3>\n\n## Next";
        view.LoadSource(hero);

        string Tag(CanvasBlock b)
        {
            return session.Document.Source[b.From..b.To].TrimStart()[..3];
        }

        Check(
            session.Document.Blocks.Count == 5 && string.Join(",", session.Document.Blocks.Take(4).Select(Tag)) == "<p ,<h1,<p ,<h3",
            "The README hero stayed one block: " + string.Join(" | ", session.Document.Blocks.Select(Tag)));
        var links = session.Document.Blocks[3];
        session.Select(links.Selection.Active, links.Selection.Anchor);
        var lift = session.PrepareBlockMove(links, null, 0);
        Check(
            lift is not null
            && session.ApplyBlockMove(lift)
            && Tag(session.Document.Blocks[0]) == "<h3"
            && session.Document.Blocks.Count == 5
            && view.Text.Contains("<h1 align=\"center\">\n  <span>Title</span>\n</h1>"),
            "A hero element did not move on its own: " + view.Text);
        view.Undo();
        Check(view.Text == hero, "Moving a hero element did not undo.");

        view.LoadSource("One\n\n<details>\n<summary>More</summary>\n\nTwo\n\n</details>");
        Check(
            session.PrepareBlockMove(session.Document.Blocks[0], session.Document.Blocks[1], 0) is null && !session.CanUndo,
            "A collapsed disclosure accepted an invisible drop.");
    }
}
