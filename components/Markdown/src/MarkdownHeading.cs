// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Text;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>A heading and its descendants in one Markdown document snapshot.</summary>
public sealed class MarkdownHeading
{
    private readonly List<MarkdownHeading> _children = [];
    private readonly Block _sourceBlock;

    /// <summary>Gets the heading title as plain text, including link labels and inline code.</summary>
    public string Title { get; }

    /// <summary>Gets the Markdown heading level from 1 through 6.</summary>
    public int Level { get; }

    /// <summary>Gets the zero-based UTF-16 offset of the heading in the source.</summary>
    public int SourceStart { get; }

    /// <summary>Gets the length of the heading's Markdown source in UTF-16 code units.</summary>
    public int SourceLength { get; }

    /// <summary>Gets the headings nested under this heading, in reading order.</summary>
    public IReadOnlyList<MarkdownHeading> Children { get; }

    /// <summary>Gets the owning heading or HTML block in this snapshot's block tree.</summary>
    public MarkdownBlock SourceBlock => this.Document.Describe(this._sourceBlock);

    /// <summary>Gets the generated section identifier, without a leading hash.</summary>
    public string Id { get; internal set; } = string.Empty;

    internal MarkdownDocumentSnapshot Document { get; }

    internal MarkdownHeading(MarkdownDocumentSnapshot document, Block block, int level, string title, int start, int length)
    {
        this.Document = document;
        this._sourceBlock = block;
        this.Level = level;
        this.SourceStart = start;
        this.SourceLength = length;
        this.Title = title;
        this.Children = this._children.AsReadOnly();
    }

    internal static string PlainText(ContainerInline content)
    {
        var title = new StringBuilder();
        foreach (var leaf in content.Descendants<LeafInline>())
        {
            title.Append(
                leaf switch
                {
                    LiteralInline literal => literal.Content.ToString(),
                    CodeInline code => code.Content,
                    AutolinkInline link => link.Url,
                    HtmlEntityInline entity => entity.Transcoded.ToString(),
                    LineBreakInline => " ",
                    _ => string.Empty,
                });
        }

        return title.ToString();
    }

    internal void AddChild(MarkdownHeading child)
    {
        this._children.Add(child);
    }
}
