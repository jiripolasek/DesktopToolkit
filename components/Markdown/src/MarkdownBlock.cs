// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Markdig.Extensions.Alerts;
using Markdig.Extensions.DefinitionLists;
using Markdig.Extensions.Footnotes;
using Markdig.Extensions.Tables;
using Markdig.Extensions.TaskLists;
using Markdig.Extensions.Yaml;
using Markdig.Syntax;

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>A block in a Markdown snapshot, also used by the viewer's rendering hooks.</summary>
public sealed class MarkdownBlock : MarkdownNode
{
    private readonly Block? _syntax;
    private readonly Lazy<MarkdownBlockExtension?>? _extension;
    private IReadOnlyList<MarkdownBlock>? _children;
    private IReadOnlyList<MarkdownInline>? _inlines;
    private string? _codeBody;

    /// <summary>Gets the matching host registration id, or null for an ordinary block.</summary>
    public string? ExtensionId => this.Extension?.Id;

    /// <summary>Gets whether the block can own Markdown child blocks, even when empty.</summary>
    public bool IsContainer => this._syntax is ContainerBlock;

    internal MarkdownBlockExtension? Extension => this._extension?.Value;

    /// <summary>Gets the recognized payload or container arguments. Returns null for ordinary blocks.</summary>
    public string? ExtensionContent => this.Extension is null
        ? null
        : this._syntax switch
        {
            ExtensionLeaf { Extension.Syntax.Close: not null } leaf => MarkdownCodeLine.Body(this.Document.Text, leaf),
            IExtensionSyntax custom => custom.Payload,
            _ => this.CodeBody ?? this.GetSourceText(),
        };

    /// <summary>Gets the structural kind of this block.</summary>
    public MarkdownBlockKind Kind { get; }

    /// <summary>Gets the direct child blocks of a container.</summary>
    public IReadOnlyList<MarkdownBlock> Children => this._syntax is ContainerBlock container
        ? this._children ?? LazyInitializer.EnsureInitialized(ref this._children, () => this.Document.DescribeChildren(container))
        : [];

    /// <summary>Gets the direct inline children of a text block.</summary>
    public IReadOnlyList<MarkdownInline> Inlines => this._syntax is LeafBlock { Inline: { } inline }
        ? this._inlines ?? LazyInitializer.EnsureInitialized(ref this._inlines, () => MarkdownInline.ReadChildren(this.Document, inline))
        : [];

    /// <summary>Gets the heading level from one through six, or zero for another block.</summary>
    public int HeadingLevel => this._syntax is HeadingBlock heading ? heading.Level : 0;

    /// <summary>Gets the ordered or bulleted list style. Individual checkbox items have the Task style.</summary>
    public MarkdownListStyle ListStyle => this._syntax switch
    {
        ListItemBlock item => StyleOf(item),
        ListBlock list => list.IsOrdered ? MarkdownListStyle.Ordered : MarkdownListStyle.Unordered,
        _ => MarkdownListStyle.None,
    };

    /// <summary>Gets the recognized GitHub alert type, if any.</summary>
    public MarkdownAlertKind? AlertKind => this._syntax is AlertBlock alert ? MarkdownBlockFormat.AlertKind(alert.Kind.ToString()) : null;

    /// <summary>Gets whether the author used a Markdown code fence.</summary>
    public bool IsFencedCode => this.Kind == MarkdownBlockKind.CodeBlock && this._syntax is FencedCodeBlock;

    /// <summary>Gets the language identifier from a code fence, or null when absent.</summary>
    public string? CodeLanguage => this.IsFencedCode && this._syntax is FencedCodeBlock { Info.Length: > 0 } fence ? fence.Info : null;

    /// <summary>Gets the arguments after the code fence's language identifier, or null when absent.</summary>
    public string? CodeArguments =>
        this.IsFencedCode && this._syntax is FencedCodeBlock { Arguments.Length: > 0 } fence ? fence.Arguments : null;

    /// <summary>Gets the code body with its original line endings and container prefixes removed, or null outside code.</summary>
    public string? CodeBody => this.Kind == MarkdownBlockKind.CodeBlock && this._syntax is CodeBlock code
        ? this._codeBody ?? LazyInitializer.EnsureInitialized(ref this._codeBody, () => MarkdownCodeLine.Body(this.Document.Text, code))
        : null;

    internal MarkdownBlock(MarkdownDocumentSnapshot document, Block? block)
        : base(
            document, block is FootnoteGroup ? 0 : block?.Span.Start ?? 0,
            block is FootnoteGroup ? 0 : block?.Span.Length ?? document.Text.Length)
    {
        this._syntax = block;
        if (document.Registry is { Entries.Count: > 0 } registry && block is not null)
        {
            this._extension = new(() => registry.Recognize(this, block));
        }

        this.Kind = block switch
        {
            IExtensionSyntax => MarkdownBlockKind.Custom,
            HeadingBlock => MarkdownBlockKind.Heading,
            ParagraphBlock { Parent: DefinitionItem } => MarkdownBlockKind.DefinitionDescription,
            ParagraphBlock => MarkdownBlockKind.Paragraph,
            YamlFrontMatterBlock => MarkdownBlockKind.FrontMatter,
            CodeBlock => MarkdownBlockKind.CodeBlock,
            AlertBlock => MarkdownBlockKind.Alert,
            QuoteBlock => MarkdownBlockKind.BlockQuote,
            ListBlock => MarkdownBlockKind.List,
            ListItemBlock => MarkdownBlockKind.ListItem,
            Table => MarkdownBlockKind.Table,
            TableRow => MarkdownBlockKind.TableRow,
            TableCell => MarkdownBlockKind.TableCell,
            DefinitionList => MarkdownBlockKind.DefinitionList,
            DefinitionItem => MarkdownBlockKind.DefinitionItem,
            DefinitionTerm => MarkdownBlockKind.DefinitionTerm,
            FootnoteGroup => MarkdownBlockKind.FootnoteSection,
            Footnote => MarkdownBlockKind.Footnote,
            LinkReferenceDefinition => MarkdownBlockKind.LinkDefinition,
            ThematicBreakBlock => MarkdownBlockKind.ThematicBreak,
            HtmlBlock when document.ReadFeatures.HasFlag(MarkdownFeatures.Html)
                           && OpensCollapsibleSection(document.Text.AsSpan(this.SourceStart, this.SourceLength)) => MarkdownBlockKind
                .CollapsibleSection,
            HtmlBlock => MarkdownBlockKind.Html,
            _ => MarkdownBlockKind.Source,
        };
    }

    private static bool OpensCollapsibleSection(ReadOnlySpan<char> source)
    {
        var tag = source.TrimStart();
        return tag.StartsWith("<details", StringComparison.OrdinalIgnoreCase) && MarkdownInlineHtml.Name(tag) == "details";
    }

    internal string OpeningLine()
    {
        var source = this.Document.Text.AsSpan(this.SourceStart, this.SourceLength);
        var end = source.IndexOfAny('\r', '\n');
        return (end < 0 ? source : source[..end]).ToString();
    }

    internal Microsoft.UI.Xaml.FrameworkElement? CreatePreview(bool editor, MarkdownRecoveryLog? recovery = null)
    {
        try
        {
            var element = this.Extension?.CreateElement(new(this, editor));
            return element?.Parent is null ? element : null;
        }
        catch (Exception error) when (MarkdownRecoveryLog.CanRecover(error))
        {
            recovery?.Report(
                MarkdownFailureStage.Host, "CreatePreview", MarkdownRecovery.Skipped, error, this.SourceStart, this.SourceLength);
            return null;
        }
    }

    internal static MarkdownListStyle StyleOf(ListItemBlock item)
    {
        return item.Count > 0 && item[0] is ParagraphBlock { Inline.FirstChild: TaskList } ? MarkdownListStyle.Task :
            item.Parent is ListBlock { IsOrdered: true } ? MarkdownListStyle.Ordered : MarkdownListStyle.Unordered;
    }
}
