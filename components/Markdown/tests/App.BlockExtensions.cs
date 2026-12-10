// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

public partial class App
{
    private static MarkdownBlockExtension[] ExampleExtensions()
    {
        static FrameworkElement Preview(MarkdownBlockContext context)
        {
            return new TextBlock
            {
                Text = (context.IsEditor ? "edit-" : "view-") + context.Block.ExtensionId + "=" + context.Content, Height = 32,
            };
        }

        return
        [
            new("issue", MarkdownBlockSyntax.SingleLine("::issue "), Preview) { InsertionTemplate = "::issue 42" },
            new("math", MarkdownBlockSyntax.Delimited("$$", "$$"), Preview),
            new("box", MarkdownBlockSyntax.Container(":::box", ":::"), Preview) { InsertionTemplate = ":::box Sample\n**First**\n:::" },
            new("widget", MarkdownBlockSyntax.HtmlElement("my-widget"), Preview),
            new("diagram", MarkdownBlockSyntax.CodeFence("mermaid"), Preview),
            new(
                "card",
                MarkdownBlockSyntax.ExistingBlock(b =>
                    b.Kind == MarkdownBlockKind.Paragraph && b.Inlines is [{ Kind: MarkdownInlineKind.Link }]), Preview),
            new(
                "quote",
                MarkdownBlockSyntax.ExistingBlock(b =>
                    b.Kind == MarkdownBlockKind.BlockQuote && b.GetSourceText().StartsWith("> Survey", StringComparison.Ordinal)), Preview),
        ];
    }

    private static void BlockExtensionGrammar()
    {
        var entries = ExampleExtensions();
        var configuration = new MarkdownConfiguration { BlockExtensions = entries };
        entries[0] = entries[1];
        Check(configuration.BlockExtensions[0].Id == "issue", "The registration list remained mutable.");
        try
        {
            _ = new MarkdownConfiguration { BlockExtensions = entries };
            Check(false, "A duplicate extension id was accepted.");
        }
        catch (ArgumentException)
        {
        }

        MarkdownDocumentSnapshot Parse(string text)
        {
            return MarkdownDocumentSnapshot.Parse(text, configuration);
        }

        const string source
            = ":::box title\r\n## Nested\r\n\r\n::issue 42\r\n:::box\r\n$$\r\n**literal**\r\n::issue X\r\n$$\r\n:::\r\n:::\r\n\r\nAfter";
        var doc = Parse(source);
        var box = doc.Blocks[0];
        Check(
            box is { ExtensionId: "box", Kind: MarkdownBlockKind.Custom, IsContainer: true }
            && box.GetSourceText() == source[..source.IndexOf("\r\n\r\nAfter", StringComparison.Ordinal)]
            && doc.Blocks.Count == 2, $"The container span crossed its closing marker or lost siblings: {box.GetSourceText()}.");
        Check(
            box.Children is [{ HeadingLevel: 2 }, { ExtensionId: "issue" }, { ExtensionId: "box" }]
            && doc.Outline.Single().SourceBlock == box.Children[0], "A nested heading, directive or container lost its owner.");
        var literal = box.Children[2].Children.Single();
        Check(
            !literal.IsContainer
            && literal.ExtensionId == "math"
            && literal.Children.Count == 0
            && literal.Inlines.Count == 0
            && literal.ExtensionContent == "**literal**\r\n::issue X", "A literal leaf was parsed as Markdown or lost line endings.");
        Check(
            !MarkdownDocumentSnapshot.Parse(source).HasExtensions
            && Parse(":::box\nText\n\n# Later").Blocks.Last().HeadingLevel == 1
            && !Parse("$$\nUnfinished\n\n# Later").HasExtensions
            && Parse("$$\nUnfinished\n\n# Later").Outline.Count == 1, "Unregistered or incomplete syntax swallowed a following block.");
        var fenced = Parse(":::box\n~~~text\n:::\n::issue abc\n~~~\n:::\n\n    ::issue indented");
        Check(
            fenced.Blocks is [{ ExtensionId: "box" }, { Kind: MarkdownBlockKind.CodeBlock, ExtensionId: null }]
            && fenced.Blocks[0].Children.Single().CodeBody == ":::\n::issue abc", "Markers inside code changed the block structure.");
        var nested = Parse("> - :::box\n>   ::issue 23\n>   :::\n\nAfter");
        var nestedBox = nested.Blocks[0].Children.Single().Children.Single().Children.Single();
        Check(
            nestedBox.ExtensionId == "box"
            && nestedBox.Children.Single().GetSourceText() == "::issue 23"
            && nested.Blocks.Last().GetSourceText() == "After", "List or quote prefixes became directive content.");
        Check(
            Parse("<my-widget id=\"42\" />").Blocks.Single().ExtensionId == "widget"
            && !Parse("<my-widget-other />").HasExtensions
            && !Parse(":::boxer\nother\n:::").HasExtensions, "Tag or opening marker boundaries were ignored.");
        var withoutHtml = new MarkdownConfiguration { BlockExtensions = ExampleExtensions(), ReadFeatures = MarkdownFeatures.None };
        Check(
            !MarkdownDocumentSnapshot.Parse("<my-widget />", withoutHtml).HasExtensions, "An HTML extension ignored the reading dialect.");
        var matched = Parse("[one](a)\n\nProse [two](b)\n\n> Survey\n\n~~~Mermaid config\nA --> B\n~~~");
        Check(
            matched.Blocks is
            [
                { ExtensionId: "card" }, { ExtensionId: null }, { ExtensionId: "quote", IsContainer: true },
                { ExtensionId: "diagram", CodeArguments: "config", CodeBody: "A --> B" }
            ], "Structural rules changed the original Markdown meaning.");
        var other = new MarkdownConfiguration
        {
            BlockExtensions = new MarkdownBlockExtension[] { new("other", MarkdownBlockSyntax.SingleLine("::issue "), _ => null) }
        };
        Check(
            MarkdownDocumentSnapshot.Parse("::issue 1", other).Blocks.Single().ExtensionId == "other"
            && Parse("::issue 1").Blocks.Single().ExtensionId == "issue", "Parser configuration leaked between hosts.");
        configuration.FormattingPolicy = new(MarkdownTextFormat.None, MarkdownBlockFormatOptions.All);
        Check(
            MarkdownFormatting.StripDisallowed(":::box\n**text**\n\n$$\n**raw**\n$$\n:::", configuration)
            == ":::box\ntext\n\n$$\n**raw**\n$$\n:::", "Formatting cleanup did not distinguish a container from an opaque leaf.");
    }

    private static void BlockExtensionEditing()
    {
        var configuration = new MarkdownConfiguration { BlockExtensions = ExampleExtensions() };
        var session = new MarkdownCanvasSession();

        void Load(string text)
        {
            session.Load(MarkdownDocumentSnapshot.Parse(text, configuration));
        }

        const string initial = ":::box caption\r\n**hello**\r\n\r\n$$\r\nx + y\r\n$$\r\n:::\r\n\r\nTail";
        Load(initial);
        Check(session.Document.Text == "hello\nx + y\nTail", "The editable projection flattened a child or exposed container markers.");
        session.Select(4, 1);
        session.Replace("i");
        Check(
            session.Document.Source == initial.Replace("hello", "hio")
            && session.Document.Snapshot.Blocks[0].Children[1].ExtensionId == "math", "A child edit lost formatting or registration.");
        session.Undo(false);
        Check(
            session.Document.Source == initial && session.Selection == new CanvasSelection(4, 1),
            "Undo lost source or selection direction.");
        session.Undo(true);
        Check(session.Document.Source == initial.Replace("hello", "hio"), "Redo lost a child edit.");
        var part = session.Document.Parts[1];
        session.Select(part.End, part.Start);
        session.Replace("**x** & y");
        Check(
            session.Document.Source.Contains("$$\r\n**x** & y\r\n$$") && session.Document.Text.Contains("**x** & y"),
            "A leaf payload was escaped.");
        session.Undo(false);
        Check(session.Document.Parts[1].Text == "x + y", "Leaf undo failed.");
        foreach (var pair in new[] { (":::box", ":::"), ("$$", "$$") })
        {
            Load(pair.Item1 + "\n" + pair.Item2);
            session.Replace("inside");
            Check(session.Document.Source == pair.Item1 + "\ninside\n" + pair.Item2, "Typing in an empty block replaced its closer.");
        }

        const string boundaries = "Before\n\n:::box\nFirst\n:::\n\nAfter";
        Load(boundaries);
        var inner = session.Document.Parts[1];
        session.Select(inner.Start, inner.Start);
        session.Delete(false);
        Check(
            session.Document.Source == boundaries && session.Selection.Active == session.Document.Parts[0].End,
            "Backspace removed the container opener.");
        session.Select(inner.End, inner.End);
        session.Delete(true);
        Check(
            session.Document.Source == boundaries && session.Selection.Active == session.Document.Parts[2].Start,
            "Delete removed the container closer.");
        session.Select(inner.Start, inner.End);
        session.Replace("Changed");
        session.SetFeatures(MarkdownFeatures.GitHub, MarkdownFeatures.GitHub);
        session.Undo(false);
        Check(
            session.Document.Source == boundaries
            && !session.Document.Snapshot.HasExtensions
            && session.Document.Text[session.Selection.Start..session.Selection.End] == "First",
            "Undo after switching configurations lost the selection or restored the old grammar.");
        Load(":::box\nFirst\n:::\n\nAfter");
        session.Select(5, 5);
        session.BreakText(false);
        session.Replace("Second");
        Check(
            session.Document.Source == ":::box\nFirst\n\nSecond\n:::\n\nAfter" && session.Document.Snapshot.Blocks[0].Children.Count == 2,
            $"Enter left the container: {session.Document.Source}.");
        Load("> - :::box\r\n>   First\r\n>   :::");
        session.Select(5, 5);
        session.BreakText(false);
        session.Replace("Second");
        Check(
            session.Document.Source == "> - :::box\r\n>   First\r\n>\r\n>   Second\r\n>   :::",
            $"The new paragraph escaped a quoted list: {session.Document.Source}.");
        Load("> - :::box\r\n>   $$\r\n>   a\r\n>   $$\r\n>   :::");
        session.Select(1, 1);
        session.Replace("\nb");
        Check(session.Document.Source.Contains(">   a\r\n>   b\r\n>   $$"), "A multiline edit broke a nested leaf.");
        Load("- Keep\n\n  :::box\n  :::\n\nAfter");
        session.Select(session.Document.Parts[1].Start, session.Document.Parts[1].Start);
        session.Delete(false);
        Check(
            !session.Document.Source.Contains(":::")
            && session.Document.Source.StartsWith("- Keep")
            && session.Document.Source.EndsWith("After"), "Deleting an empty block damaged its neighbors.");
    }

    private async Task BlockExtensionRendering()
    {
        const string source = ":::box Demo\n::issue 7\n\n**Inside**\n:::\n\n[Link](file)\n\n> Survey\n\n~~~mermaid\nExample\n~~~";
        var config = new MarkdownConfiguration { BlockExtensions = ExampleExtensions() };
        var editor = new MarkdownEditor { Configuration = config, Text = source, Width = 440, Height = 300 };
        var viewer = new MarkdownViewer { Document = editor.Document, Width = 440, Height = 300 };
        this._window.Content = new StackPanel { Children = { editor, viewer } };

        static string[] Labels(FrameworkElement root, string prefix)
        {
            return Visuals<TextBlock>(root)
                .Where(t => t.IsLoaded && t.ActualHeight > 0 && t.Text.StartsWith(prefix, StringComparison.Ordinal))
                .Select(t => t.Text[prefix.Length..]).ToArray();
        }

        string[] expected = ["box=Demo", "issue=7", "card=[Link](file)", "quote=> Survey", "diagram=Example"];
        await WaitFor(
            () => Labels(editor, "edit-").ToHashSet().SetEquals(expected) && Labels(viewer, "view-").ToHashSet().SetEquals(expected),
            () =>
                $"Unexpected native previews. Editor {string.Join(", ", Labels(editor, "edit-"))}. Viewer {string.Join(", ", Labels(viewer, "view-"))}.");
        var reader = await WaitForReader(viewer);
        var visible = reader.Layout!.Boxes.Where(b => !b.IsReplacement).Select(b => b.Part).ToArray();
        Check(
            visible.Any(p => p.Runs.Any(r => r.Text == "Inside" && r.Style.HasFlag(MarkdownStyle.Bold)))
            && visible.Any(p => p.Text == "Survey")
            && !visible.Any(p => p.Text.Contains("::issue") || p.Text == "Example"),
            "The canvas dropped a formatted child or duplicated replaced source.");
        Check(
            editor.Layout!.BlockPreviews.Count == 5
            && editor.Layout.BlockPreviews[1].Bounds.Top >= editor.Layout.BlockPreviews[0].Bounds.Bottom
            && editor.Layout.Boxes[0].Bounds.Top >= editor.Layout.BlockPreviews[1].Bounds.Bottom,
            "Stacked previews cover the editable content.");
        var firstPreview = editor.PreviewElements.OfType<TextBlock>().Single(t => t.Text == "edit-box=Demo");
        firstPreview.Height = 85;
        await WaitFor(
            () => editor.Layout?.BlockPreviews[1].Bounds.Top >= editor.Layout?.BlockPreviews[0].Bounds.Top + 85,
            () => "An asynchronous preview resize did not move the following content.");
        var old = editor.Document;
        var issue = editor.Session.Document.Parts[0];
        editor.Session.Select(issue.End, issue.End - 1);
        editor.Session.Replace("9");
        viewer.Document = editor.Document;
        await WaitFor(
            () => Labels(editor, "edit-").Contains("issue=9") && Labels(viewer, "view-").Contains("issue=9"),
            () => "A stale native preview survived a document revision.");
        Check(old.Blocks[0].Children[0].GetSourceText() == "::issue 7", "An edit changed a retained block.");
        editor.Session.Undo(false);
        Check(editor.Text == source, "The native preview edit did not undo in one step.");
        Check(
            !editor.TryInsertBlock("math") && !editor.TryInsertBlock("missing") && editor.Text == source,
            "A missing or disabled template modified the document.");
        editor.IsReadOnly = true;
        Check(!editor.TryInsertBlock("issue") && editor.Text == source, "A template bypassed read-only mode.");
        editor.IsReadOnly = false;
        editor.Configuration = new();
        await WaitFor(
            () => !editor.PreviewElements.Any() && !editor.Document.HasExtensions, () => "Removed configuration retained native elements.");
        Check(editor.Text == source && editor.Session.Document.Text.Contains(":::box"), "Removing the dialect changed the file.");

        editor.Configuration = config;
        editor.LoadSource("> Notes\r\n\r\nAfter");
        Check(
            editor.TryInsertBlock("BOX") && editor.Text == "> Notes\r\n>\r\n> :::box Sample\r\n> **First**\r\n> :::\r\n>\r\n\r\nAfter",
            $"A container template broke the quote or line endings: {editor.Text}.");
        editor.Session.Undo(false);
        Check(editor.Text == "> Notes\r\n\r\nAfter", "Insertion was not a single transaction.");
        editor.LoadSource("");
        Check(
            editor.TryInsertBlock("issue") && editor.Text == "::issue 42" && editor.Formatting.BlockKind == MarkdownBlockKind.Custom,
            "A leaf could not be inserted into an empty document.");
        editor.Session.Undo(false);
        Check(editor.Text == "", "Leaf insertion did not undo.");
        config.FormattingPolicy = new(MarkdownTextFormat.None, MarkdownBlockFormatOptions.All);
        Check(!editor.TryInsertBlock("box") && editor.Text == "", "A template bypassed the formatting policy.");

        editor.Configuration = new() { BlockExtensions = Samples.MarkdownPreviewExample.SampleBlocks() };
        editor.LoadSource(Samples.MarkdownPreviewExample.VisitExample);
        viewer.ViewportRenderingThreshold = 1;
        viewer.Document = editor.Document;

        bool Progress(int done)
        {
            return new FrameworkElement[] { editor, viewer }.All(control =>
                Visuals<ProgressBar>(control).Any(bar => bar.IsLoaded && bar.Maximum == 5 && bar.Value == done));
        }

        await WaitFor(
            () => Progress(2) && Visuals<MarkdownEditor>(viewer).Any(),
            () => "The viewport missed the structural checklist inside a registered container.");
        editor.Session.ToggleTask(editor.Session.Document.Parts.Single(part => part.Text == "North side of the hedge"));
        viewer.Document = editor.Document;
        await WaitFor(() => Progress(3), () => "The live example did not follow a nested checkbox edit.");
        editor.Undo();
        viewer.Document = editor.Document;
        await WaitFor(() => Progress(2), () => "Undo left stale progress in the example.");
    }
}
