// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Markdig.Extensions.Emoji;
using Markdig.Extensions.Footnotes;
using Markdig.Extensions.TaskLists;
using Markdig.Syntax.Inlines;

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>The kind of inline content in a Markdown document.</summary>
public enum MarkdownInlineKind
{
    /// <summary>Literal text or a decoded character reference.</summary>
    Text,

    /// <summary>Text with emphasis, strong emphasis, strikethrough, or superscript.</summary>
    Emphasis,

    /// <summary>Inline code.</summary>
    Code,

    /// <summary>A link, including an automatic link.</summary>
    Link,

    /// <summary>An image.</summary>
    Image,

    /// <summary>A soft line break.</summary>
    SoftBreak,

    /// <summary>An explicit line break.</summary>
    HardBreak,

    /// <summary>An inline HTML tag.</summary>
    Html,

    /// <summary>A task list checkbox.</summary>
    TaskMarker,

    /// <summary>A reference to a footnote.</summary>
    FootnoteReference,

    /// <summary>An emoji shortcode.</summary>
    Emoji,

    /// <summary>Other inline content available through its source span.</summary>
    Source,

    /// <summary>A registered host-defined inline token.</summary>
    Token,

    /// <summary>A dollar-delimited mathematical expression.</summary>
    Math,
}

/// <summary>Read-only inline content, including nested formatting and link labels.</summary>
public sealed class MarkdownInline : MarkdownNode
{
    private readonly Inline _syntax;
    private IReadOnlyList<MarkdownInline>? _children;

    /// <summary>Gets the kind of inline content.</summary>
    public MarkdownInlineKind Kind { get; }

    /// <summary>Gets the direct child inlines, including the contents of a link label.</summary>
    public IReadOnlyList<MarkdownInline> Children => this._syntax is ContainerInline container
        ? this._children ?? LazyInitializer.EnsureInitialized(ref this._children, () => ReadChildren(this.Document, container))
        : [];

    /// <summary>Gets decoded text for literal text, code, emoji, tokens, math, or an automatic link.</summary>
    public string? Text => this._syntax switch
    {
        MarkdownMathInline math => math.Expression,
        LiteralInline literal => literal.Content.ToString(),
        HtmlEntityInline entity => entity.Transcoded.ToString(),
        CodeInline code => code.Content,
        AutolinkInline link => link.Url,
        _ => null,
    };

    /// <summary>Gets the captured token descriptor, or null for other inlines.</summary>
    public MarkdownInlineToken? Token => (this._syntax as MarkdownTokenInline)?.Token;

    /// <summary>Gets the formatting introduced by this inline.</summary>
    public MarkdownTextFormat Format => this._syntax switch
    {
        EmphasisInline emphasis => (MarkdownTextFormat)MarkdownSyntax.EmphasisStyle(emphasis),
        CodeInline => MarkdownTextFormat.InlineCode,
        _ => MarkdownTextFormat.None,
    };

    /// <summary>Gets the link or image destination before host URI resolution.</summary>
    public string? Destination => this._syntax switch
    {
        LinkInline link => link.Url,
        AutolinkInline link => link.IsEmail ? "mailto:" + link.Url : link.Url,
        HtmlInline when this.Kind == MarkdownInlineKind.Image => this.Image?.Url,
        _ => null,
    };

    /// <summary>Gets the image descriptor, including attributes on an HTML image.</summary>
    public MarkdownImageSource? Image => this._syntax switch
    {
        LinkInline { IsImage: true } image => MarkdownImageSource.FromMarkdown(image),
        HtmlInline html when this.Kind == MarkdownInlineKind.Image => MarkdownImageSource.FromInline(html),
        MarkdownArtworkInline emoji => emoji.Artwork,
        _ => null,
    };

    /// <summary>Gets the checkbox state for a task marker, or null for other inlines.</summary>
    public bool? IsChecked => this._syntax is TaskList task ? task.Checked : null;

    private MarkdownInline(MarkdownDocumentSnapshot document, Inline inline)
        : base(document, inline.Span.Start, inline.Span.Length)
    {
        this._syntax = inline;
        this.Kind = inline switch
        {
            EmojiInline => MarkdownInlineKind.Emoji,
            MarkdownTokenInline => MarkdownInlineKind.Token,
            MarkdownMathInline => MarkdownInlineKind.Math,
            LiteralInline or HtmlEntityInline => MarkdownInlineKind.Text,
            EmphasisInline => MarkdownInlineKind.Emphasis,
            CodeInline => MarkdownInlineKind.Code,
            LinkInline { IsImage: true } => MarkdownInlineKind.Image,
            LinkInline or AutolinkInline => MarkdownInlineKind.Link,
            LineBreakInline { IsHard: true } => MarkdownInlineKind.HardBreak,
            LineBreakInline => MarkdownInlineKind.SoftBreak,
            HtmlInline html when MarkdownImageSource.IsTag(html.Tag) => MarkdownInlineKind.Image,
            HtmlInline html when MarkdownTable.IsBreakTag(html.Tag) => MarkdownInlineKind.HardBreak,
            HtmlInline => MarkdownInlineKind.Html,
            TaskList => MarkdownInlineKind.TaskMarker,
            FootnoteLink => MarkdownInlineKind.FootnoteReference,
            _ => MarkdownInlineKind.Source,
        };
    }

    internal static IReadOnlyList<MarkdownInline> ReadChildren(MarkdownDocumentSnapshot document, ContainerInline container)
    {
        return Array.AsReadOnly(
            container.Where(child => child is not FootnoteLink { IsBackLink: true }).Select(child => new MarkdownInline(document, child))
                .ToArray());
    }
}
