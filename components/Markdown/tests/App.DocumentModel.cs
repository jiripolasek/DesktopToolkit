// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

public partial class App
{
    private async Task PublicDocumentModel()
    {
        const string heading = "# Field \U0001F331";
        const string linkSource = "[**guide**](guide.md?p=1&q=2)";
        const string htmlImage = "<img src=\"map.svg\" alt=\"Map\" data-scale=\"2\">";
        const string code = "flowchart LR\r\n  A --> B";
        const string fenceSource = "~~~mermaid sample\r\n>   flowchart LR\r\n>     A --> B\r\n>   ~~~";
        const string htmlHeading = "<h2>Appendix</h2>";
        const string source = heading
                              + "\r\n\r\nSee "
                              + linkSource
                              + ", `x` &amp; "
                              + htmlImage
                              + ".\r\n\r\n"
                              + "> - [x] Diagram\r\n>\r\n>   "
                              + fenceSource
                              + "\r\n\r\n"
                              + "| A | B |\r\n| --- | --- |\r\n| 1 | 2 |\r\n\r\n<div>"
                              + htmlHeading
                              + "</div>\r\n\r\n    literal";
        var doc = MarkdownDocumentSnapshot.Parse(source);
        var root = doc.Outline.Single();
        Check(
            root.SourceBlock == doc.Blocks[0]
            && root.SourceBlock.HeadingLevel == 1
            && root.SourceBlock.GetSourceText() == heading
            && root.Title == "Field \U0001F331", "The Markdown heading and its source block disagree.");
        var html = root.Children.Single();
        Check(
            html.SourceBlock.Kind == MarkdownBlockKind.Html
            && doc.Blocks.Contains(html.SourceBlock)
            && source.Substring(html.SourceStart, html.SourceLength) == htmlHeading, "The HTML heading lost its exact source or owner.");
        var inlines = doc.Blocks[1].Inlines;
        var link = inlines.Single(i => i.Kind == MarkdownInlineKind.Link);
        var bold = link.Children.Single();
        Check(
            link.Destination == "guide.md?p=1&q=2"
            && link.GetSourceText() == linkSource
            && bold.Format == MarkdownTextFormat.Bold
            && bold.Children.Single().Text == "guide"
            && bold.GetSourceText() == "**guide**", "Link and emphasis structure or offsets were lost.");
        Check(
            inlines.Any(i => i.Kind == MarkdownInlineKind.Code && i.Text == "x" && i.Format == MarkdownTextFormat.InlineCode)
            && inlines.Any(i => i.Text == "&" && i.GetSourceText() == "&amp;"), "Inline code or decoded text disagreed with the source.");
        var image = inlines.Single(i => i.Kind == MarkdownInlineKind.Image);
        Check(
            image.Destination == "map.svg"
            && image.GetSourceText() == htmlImage
            && image.Image is { Label: "Map" } descriptor
            && descriptor.Attributes["data-scale"] == "2", "The image descriptor omitted its tag or host attributes.");
        var list = doc.Blocks.Single(b => b.Kind == MarkdownBlockKind.BlockQuote).Children.Single();
        var item = list.Children.Single();
        Check(
            list.ListStyle == MarkdownListStyle.Unordered
            && item.ListStyle == MarkdownListStyle.Task
            && item.Children[0].Inlines.First().IsChecked == true, "The nested task lost its list style or checkbox.");
        var fence = item.Children.Single(b => b.IsFencedCode);
        Check(
            fence.Document == doc
            && fence.GetSourceText() == fenceSource
            && fence.CodeLanguage == "mermaid"
            && fence.CodeArguments == "sample"
            && fence.CodeBody == code, "Nested fence metadata, body or source coordinates changed.");
        Check(
            doc.Blocks.Last() is { IsFencedCode: false, Kind: MarkdownBlockKind.CodeBlock, CodeBody: "literal", CodeLanguage: null }
            && doc.Blocks.Single(b => b.Kind == MarkdownBlockKind.Table).Children.Last().Children.Last().Children.Single().Inlines.Single()
                .Text
            == "2", "Indented code or the table hierarchy was lost.");
        Check(
            doc.Blocks is IList<MarkdownBlock> { IsReadOnly: true }
            && list.Children is IList<MarkdownBlock> { IsReadOnly: true }
            && link.Children is IList<MarkdownInline> { IsReadOnly: true }, "A caller can mutate the shared document lists.");

        var viewer = new MarkdownViewer { Document = doc };
        MarkdownBlock? fromEvent = null;
        viewer.BlockRendering += (_, args) =>
        {
            if (!args.Block.IsFencedCode)
            {
                return;
            }

            fromEvent = args.Block;
            args.Element = new TextBlock { Text = args.Block.CodeBody };
        };
        this._window.Content = viewer;
        await WaitFor(
            () => Visuals<TextBlock>(viewer).Any(t => t.Text == code), () => "The host fence renderer did not display the nested diagram.");
        Check(fromEvent == fence, "Rendering and traversal returned different nodes for the same fence.");
        viewer.BlockRendering += (_, args) =>
        {
            if (args.Block == fence)
            {
                args.Element = new TextBlock { Text = "Local diagram" };
            }
        };
        viewer.RefreshRendering();
        await WaitFor(
            () => Visuals<TextBlock>(viewer).Any(t => t.Text == "Local diagram"), () => "The viewer's block override did not render.");
        viewer.Text = "# Next";
        Check(
            viewer.Document.Blocks.Single() != root.SourceBlock
            && fence.Document == doc
            && fence.CodeBody == code
            && link.GetSourceText() == linkSource, "Replacing the viewer's document changed a retained revision.");

        const string notes = "[^unused]: Unused\n\n[guide]: guide.md\n\nSee [^used].\n\n[^used]: Used";
        var definitions = MarkdownDocumentSnapshot.Parse(notes).Blocks;
        Check(
            definitions.Select(b => b.Kind).SequenceEqual(
                new[]
                {
                    MarkdownBlockKind.Footnote, MarkdownBlockKind.LinkDefinition, MarkdownBlockKind.Paragraph,
                    MarkdownBlockKind.Footnote
                })
            && definitions[0].GetSourceText() == "[^unused]: Unused"
            && definitions[^1].GetSourceText() == "[^used]: Used",
            "Reference or unused footnote definitions were duplicated, lost or reordered.");
        Check(
            definitions[2].Inlines.Single(i => i.Kind == MarkdownInlineKind.FootnoteReference).GetSourceText() == "[^used]"
            && definitions[^1].Children.Single().Inlines.All(i => i.Kind != MarkdownInlineKind.FootnoteReference),
            "An authored footnote reference or generated backlink was attributed to the wrong span.");
        var nested = MarkdownDocumentSnapshot.Parse("> - Label\n>\n>   [guide]: there\n>\n>   [open][guide]\n\nAfter");
        var nestedItem = nested.Blocks[0].Children.Single().Children.Single();
        Check(
            nested.Blocks.Count == 2
            && nestedItem.Children.Count == 3
            && nestedItem.Children[1] is { Kind: MarkdownBlockKind.LinkDefinition } definition
            && definition.GetSourceText() == "[guide]: there"
            && nestedItem.Children[2].Inlines.Single().Destination == "there",
            "A document-wide link definition lost its authored list or quote position.");
    }

    private static void PublicXmlDocumentation()
    {
        InspectPublicAssemblies((api, name) => api.VerifyXml(Path.Combine(AppContext.BaseDirectory, name + ".xml")));
    }

    private static void PublicParserBoundary()
    {
        InspectPublicAssemblies((api, _) => api.VerifyParserBoundary());
    }

    private static void InspectPublicAssemblies(Action<PublicApiMetadata, string> inspect)
    {
        var apiDirectory = Path.Combine(AppContext.BaseDirectory, "ApiContracts");
        var directory = Directory.Exists(apiDirectory) ? apiDirectory : AppContext.BaseDirectory;
        foreach (var assembly in new[]
                 {
                     typeof(MarkdownEditor).Assembly, typeof(GEmojiSharpProvider).Assembly, typeof(LexillaCodeHighlighter).Assembly,
                     typeof(MarkdownMathRenderer).Assembly, typeof(MermaidBlockExtension).Assembly, typeof(SkiaSvgRenderer).Assembly
                 })
        {
            var name = assembly.GetName().Name!;
            using var stream = File.OpenRead(Path.Combine(directory, name + ".dll"));
            using var portable = new PEReader(stream);
            inspect(new PublicApiMetadata(portable.GetMetadataReader()), name);
        }
    }
}
