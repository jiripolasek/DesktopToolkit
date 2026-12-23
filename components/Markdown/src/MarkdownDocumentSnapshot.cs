// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Runtime.CompilerServices;
using Markdig.Extensions.Alerts;
using Markdig.Extensions.DefinitionLists;
using Markdig.Extensions.Footnotes;
using Markdig.Extensions.Tables;
using Markdig.Extensions.TaskLists;
using Markdig.Renderers.Html;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>A Markdown source revision with read-only blocks, inlines, and a navigable heading outline.</summary>
public sealed partial class MarkdownDocumentSnapshot
{
    private readonly Lazy<MarkdownDocument?> _tree;
    private readonly Lazy<MarkdownDocumentNavigation> _navigation;
    private readonly Lazy<string> _referenceDefinitions;
    private readonly Lazy<MarkdownFeatures> _usedFeatures;
    private readonly Lazy<Dictionary<TableCell, MarkdownPipeCellBlocks>> _pipeCells;
    private readonly Lazy<bool>? _hasExtensions;
    private ConditionalWeakTable<Block, MarkdownBlock>? _blockViews;
    private IReadOnlyList<MarkdownBlock>? _blocks;
    private Dictionary<ContainerBlock, List<Block>>? _definitions;

    internal string? ParseError { get; private set; }

    internal string? EmojiError => (this.ReadEmojiProvider as EmojiReader)?.Error;

    internal IMarkdownEmojiProvider? ReadEmojiProvider { get; }

    internal IReadOnlyDictionary<TableCell, MarkdownPipeCellBlocks> PipeCells => this._pipeCells.Value;

    internal static MarkdownDocumentSnapshot Empty { get; } = new(string.Empty, MarkdownFeatures.GitHub);

    internal string ReferenceDefinitions => this._referenceDefinitions.Value;

    /// <summary>Gets the exact Markdown source, including its original line endings.</summary>
    public string Text { get; }

    /// <summary>Gets the optional syntax recognized by this revision.</summary>
    public MarkdownFeatures ReadFeatures { get; }

    /// <summary>Gets the shortcode provider captured when this revision was created.</summary>
    public IMarkdownEmojiProvider? EmojiProvider { get; }

    /// <summary>Gets the optional constructs actually recognized in this revision's syntax tree.</summary>
    public MarkdownFeatures UsedFeatures => this._usedFeatures.Value;

    internal MarkdownDocument? SyntaxTree => this._tree.Value;

    /// <summary>Gets the authored top-level blocks in source order.</summary>
    public IReadOnlyList<MarkdownBlock> Blocks => this._blocks ?? LazyInitializer.EnsureInitialized(ref this._blocks, this.ReadBlocks);

    /// <summary>Gets the top-level headings in reading order. Each heading exposes its child headings.</summary>
    public IReadOnlyList<MarkdownHeading> Outline => this._navigation.Value.Outline;

    internal MarkdownExtensionRegistry? Registry { get; }

    internal object? EditGroup { get; }

    internal bool HasExtensions => this._hasExtensions?.Value == true;

    private MarkdownDocumentSnapshot(
        string text,
        MarkdownFeatures features,
        IMarkdownEmojiProvider? emojiProvider = null,
        MarkdownExtensionRegistry? registry = null,
        object? editGroup = null,
        int mathEnd = -1)
    {
        this.Text = text;
        this.ReadFeatures = features;
        this.EmojiProvider = emojiProvider;
        this.Registry = registry;
        this.EditGroup = registry is null ? null : editGroup ?? new object();
        this.ReadEmojiProvider = emojiProvider is null ? null : new EmojiReader(emojiProvider);
        this._resources = new(() => MarkdownResourceDiscovery.Read(this));
        this._tree = new(() => MarkdownSyntax.Parse(
            text, features, this.ReadEmojiProvider, registry, error => this.ParseError = error.GetType().Name, mathEnd: mathEnd));
        if (registry is { Entries.Count: > 0 })
        {
            this._hasExtensions = new(() =>
                this.SyntaxTree?.Descendants<Block>().Any(b => registry.CanMatch(b) && this.Describe(b).Extension is not null) == true);
        }

        this._pipeCells = new(() => MarkdownPipeCellBlocks.Find(this));
        this._usedFeatures = new(this.FindUsedFeatures);
        this._navigation = new(() => new(this));
        this._referenceDefinitions = new(() => this.SyntaxTree is { } tree
            ? string.Concat(tree.Descendants<LinkReferenceDefinition>().Select(d => "\n\n" + text.Substring(d.Span.Start, d.Span.Length)))
            : string.Empty);
    }

    /// <summary>Finds a heading or HTML anchor by URL fragment and returns its UTF-16 source offset.</summary>
    /// <param name="fragment">Identifier with or without a leading #. Percent escapes are decoded.</param>
    /// <param name="sourceOffset">On success, the zero-based UTF-16 offset of the target in the source.</param>
    /// <returns>True if a heading or named anchor matches the fragment.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="fragment"/> is null.</exception>
    public bool TryResolveFragment(string fragment, out int sourceOffset)
    {
        ArgumentNullException.ThrowIfNull(fragment);
        var id = fragment.StartsWith('#') ? fragment[1..] : fragment;
        return this._navigation.Value.Targets.TryGetValue(Uri.UnescapeDataString(id), out sourceOffset);
    }

    internal IEnumerable<int> NavigationOffsets(int start, int end)
    {
        return this._navigation.Value.Targets.Values.Where(p => p >= start && p <= end);
    }

    internal MarkdownBlock Describe(Block block)
    {
        return LazyInitializer.EnsureInitialized(ref this._blockViews).GetValue(block, node => new(this, node));
    }

    private IReadOnlyList<MarkdownBlock> ReadBlocks()
    {
        return this.SyntaxTree is { } tree ? this.DescribeChildren(tree) :
            this.Text.Length == 0 ? [] : Array.AsReadOnly(new[] { new MarkdownBlock(this, null) });
    }

    internal IReadOnlyList<MarkdownBlock> DescribeChildren(ContainerBlock parent)
    {
        var definitions = LazyInitializer.EnsureInitialized(ref this._definitions, this.IndexDefinitions);
        IEnumerable<Block> children = parent.Where(block => block is not (LinkReferenceDefinitionGroup or FootnoteGroup));
        if (definitions.TryGetValue(parent, out var authored))
        {
            children = children.Concat(authored).OrderBy(block => block.Span.Start);
        }

        return Array.AsReadOnly(children.Select(this.Describe).ToArray());
    }

    private Dictionary<ContainerBlock, List<Block>> IndexDefinitions()
    {
        var byOwner = new Dictionary<ContainerBlock, List<Block>>();
        if (this.SyntaxTree is not { } tree)
        {
            return byOwner;
        }

        // The parser collects references globally. Restore their authored quote or list nesting.
        var definitions = tree.Where(block => block is LinkReferenceDefinitionGroup or FootnoteGroup).Cast<ContainerBlock>()
            .SelectMany(group => group).Select(block => block is FootnoteLinkReferenceDefinition reference ? reference.Footnote : block)
            .Distinct().OrderBy(block => block.Span.Start).ToArray();
        var next = 0;
        if (definitions.Length > 0)
        {
            Visit(tree, this.Text.Length);
        }

        return byOwner;

        void Visit(ContainerBlock parent, int end)
        {
            foreach (var block in parent)
            {
                if (next == definitions.Length || definitions[next].Span.Start > end)
                {
                    break;
                }

                if (block is ContainerBlock child and not (LinkReferenceDefinitionGroup or FootnoteGroup))
                {
                    TakeThrough(parent, child.Span.Start - 1);
                    if (next < definitions.Length && definitions[next].Span.End <= child.Span.End)
                    {
                        Visit(child, child.Span.End);
                    }
                }
            }

            TakeThrough(parent, end);
        }

        void TakeThrough(ContainerBlock parent, int end)
        {
            while (next < definitions.Length && definitions[next].Span.Start <= end)
            {
                var definition = definitions[next++];
                if (!byOwner.TryGetValue(parent, out var children))
                {
                    byOwner.Add(parent, children = []);
                }

                children.Add(definition);
                if (definition is ContainerBlock nested)
                {
                    Visit(nested, nested.Span.End);
                }
            }
        }
    }

    /// <summary>Creates a snapshot with the library's default GitHub Markdown dialect.</summary>
    /// <param name="text">Complete Markdown source, including any metadata.</param>
    /// <returns>An immutable GitHub Markdown revision.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is null.</exception>
    public static MarkdownDocumentSnapshot Parse(string text)
    {
        return Parse(text, MarkdownFeatures.GitHub);
    }

    /// <summary>Creates a snapshot with the specified reading dialect.</summary>
    /// <param name="text">Complete Markdown source. Original line endings are preserved.</param>
    /// <param name="readFeatures">Optional syntax to recognize in addition to the base Markdown grammar.</param>
    /// <returns>An immutable revision that retains the selected reading dialect.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The feature set contains unknown flags.</exception>
    public static MarkdownDocumentSnapshot Parse(string text, MarkdownFeatures readFeatures)
    {
        return Parse(text, readFeatures, null);
    }

    /// <summary>Creates a snapshot with the configuration's current reading dialect.</summary>
    /// <param name="text">Complete Markdown source, including any metadata.</param>
    /// <param name="configuration">Configuration whose reading features, emoji provider, tokens and block registrations are captured.</param>
    /// <returns>An immutable revision independent of subsequent configuration changes.</returns>
    /// <exception cref="ArgumentNullException">Either argument is null.</exception>
    public static MarkdownDocumentSnapshot Parse(string text, MarkdownConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        return Parse(text, configuration.ReadFeatures, configuration.EmojiProvider, configuration.Registry);
    }

    internal MarkdownDocumentSnapshot WithText(string source, bool edit = false, int mathEnd = -1)
    {
        return edit && this.EditGroup is not null
            ? new(source, this.ReadFeatures, this.EmojiProvider, this.Registry, this.EditGroup, mathEnd)
            : Parse(source, this.ReadFeatures, this.EmojiProvider, this.Registry);
    }

    internal static MarkdownDocumentSnapshot Parse(
        string text,
        MarkdownFeatures readFeatures,
        IMarkdownEmojiProvider? emojiProvider,
        MarkdownExtensionRegistry? registry = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        if ((readFeatures & ~MarkdownFeatures.All) != 0)
        {
            throw new ArgumentOutOfRangeException(nameof(readFeatures));
        }

        return text.Length == 0 && readFeatures == MarkdownFeatures.GitHub && emojiProvider is null && registry is null
            ? Empty
            : new(text, readFeatures, emojiProvider, registry);
    }

    private MarkdownFeatures FindUsedFeatures()
    {
        var used = MarkdownFeatures.None;
        if (this.SyntaxTree is { } tree)
        {
            Visit(tree);
        }

        return used;

        void Visit(MarkdownObject node)
        {
            if (node is HtmlBlock
                && this.ReadFeatures.HasFlag(MarkdownFeatures.BlockAlignment)
                && MarkdownBlockFormat.HasBlockAlignment(this.Text.AsSpan(node.Span.Start, node.Span.Length)))
            {
                used |= MarkdownFeatures.BlockAlignment;
            }

            used |= node switch
            {
                Markdig.Extensions.Yaml.YamlFrontMatterBlock => MarkdownFeatures.FrontMatter,
                Table => MarkdownFeatures.PipeTables,
                TableCell cell when this.PipeCells.ContainsKey(cell) => MarkdownFeatures.HtmlBlocksInPipeTableCells,
                Markdig.Extensions.Emoji.EmojiInline => MarkdownFeatures.EmojiShortcodes,
                EmphasisInline { DelimiterChar: '^' } => MarkdownFeatures.ToolkitExtensions,
                LinkInline { IsImage: true } image when image.TryGetAttributes()?.Properties?.Count > 0 => MarkdownFeatures
                    .ToolkitExtensions,
                TaskList => MarkdownFeatures.TaskLists,
                AlertBlock => MarkdownFeatures.Alerts,
                EmphasisInline { DelimiterChar: '~' } => MarkdownFeatures.Strikethrough,
                FootnoteLinkReferenceDefinition or FootnoteLink => MarkdownFeatures.Footnotes,
                LinkInline link when link.GetData(typeof(MarkdownGithubAutolinks)) is MarkdownFeatures origin => origin,
                LinkInline { IsAutoLink: true } => MarkdownFeatures.AutomaticLinks,
                HtmlBlock or HtmlInline => MarkdownFeatures.Html,
                DefinitionList => MarkdownFeatures.DefinitionLists,
                _ => MarkdownFeatures.None,
            };
            switch (node)
            {
                case ContainerBlock container:
                    foreach (var child in container)
                    {
                        Visit(child);
                    }

                    break;
                case LeafBlock { Inline: { } inlines }:
                    Visit(inlines);
                    break;
                case ContainerInline inline:
                    for (var child = inline.FirstChild; child is not null; child = child.NextSibling)
                    {
                        Visit(child);
                    }

                    break;
                case FootnoteLinkReferenceDefinition { Footnote: { Order: < 1 } unused }:
                    Visit(unused);
                    break;
            }
        }
    }

    private sealed class EmojiReader(IMarkdownEmojiProvider provider) : IMarkdownEmojiProvider
    {
        internal string? Error { get; private set; }

        public MarkdownEmoji? Resolve(string shortcode)
        {
            try
            {
                return provider.Resolve(shortcode);
            }
            catch (Exception error) when (MarkdownRecoveryLog.CanRecover(error))
            {
                this.Error = error.GetType().Name;
                return null;
            }
        }
    }
}
