// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Collections.Concurrent;
using Markdig;
using Markdig.Syntax;
using Microsoft.UI.Xaml;

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>Describes how a host recognizes a block. Markers are literal and case sensitive.</summary>
public sealed class MarkdownBlockSyntax
{
    internal Func<MarkdownResourceSlice, IEnumerable<MarkdownResourceToken>>? ScanResources { get; private init; }

    internal Form Type { get; }

    internal string Marker { get; }

    internal string? Close { get; }

    internal Func<MarkdownBlock, bool>? Match { get; }

    private MarkdownBlockSyntax(Form form, string marker, string? close = null, Func<MarkdownBlock, bool>? match = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(marker);
        if (marker.Contains('\n')
            || marker.Contains('\r')
            || char.IsWhiteSpace(marker[0])
            || close is not null
            && (string.IsNullOrWhiteSpace(close) || close.Trim() != close || close.Contains('\n') || close.Contains('\r')))
        {
            throw new ArgumentException("Use single-line markers without leading whitespace.");
        }

        if (marker.AsSpan().StartsWith("```") || marker.AsSpan().StartsWith("~~~"))
        {
            throw new ArgumentException("Use CodeFence to recognize a fenced language.", nameof(marker));
        }

        this.Type = form;
        this.Marker = marker;
        this.Close = close;
        this.Match = match;
    }

    /// <summary>Returns a syntax with a pure, thread-safe scanner for its custom payload.</summary>
    /// <param name="scan">Thread-safe scanner returning address tokens with UTF-16 offsets relative to the supplied slice.</param>
    /// <returns>A copy of this syntax that uses the supplied scanner during resource discovery.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="scan"/> is null.</exception>
    public MarkdownBlockSyntax WithResources(Func<MarkdownResourceSlice, IEnumerable<MarkdownResourceToken>> scan)
    {
        return new(this.Type, this.Marker, this.Close, this.Match)
        {
            ScanResources = scan ?? throw new ArgumentNullException(nameof(scan))
        };
    }

    /// <summary>Declares that the custom payload contains no resources.</summary>
    /// <returns>A copy that skips scanning the custom payload. Markdown children are still inspected.</returns>
    public MarkdownBlockSyntax WithoutResources()
    {
        return this.WithResources(static _ => []);
    }

    /// <summary>Recognizes a parsed block. The predicate must be pure and safe to call on any thread.</summary>
    /// <param name="match">Predicate on a parsed block. Return true to attach this extension.</param>
    /// <returns>A rule that preserves the existing block kind and source.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="match"/> is null.</exception>
    public static MarkdownBlockSyntax ExistingBlock(Func<MarkdownBlock, bool> match)
    {
        return new(Form.Existing, "existing", match: match ?? throw new ArgumentNullException(nameof(match)));
    }

    /// <summary>Recognizes a fenced code language, ignoring case.</summary>
    /// <param name="language">Fenced language identifier to match without regard to case.</param>
    /// <returns>A rule for code fences with the specified language.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="language"/> is null.</exception>
    /// <exception cref="ArgumentException">The language is empty or only whitespace.</exception>
    public static MarkdownBlockSyntax CodeFence(string language)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(language);
        return ExistingBlock(block =>
            block.IsFencedCode && string.Equals(block.CodeLanguage, language, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Matches a literal prefix at a block boundary. Remaining text is the payload.</summary>
    /// <param name="prefix">Single-line prefix without leading whitespace. Include a trailing space to require one.</param>
    /// <returns>A rule that treats the rest of the line as an opaque payload.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="prefix"/> is null.</exception>
    /// <exception cref="ArgumentException">The prefix is empty, starts with whitespace or a code fence, or contains a line break.</exception>
    public static MarkdownBlockSyntax SingleLine(string prefix)
    {
        return new(Form.Line, prefix);
    }

    /// <summary>Recognizes an opaque body between two marker lines.</summary>
    /// <param name="opening">Single-line opening marker without leading whitespace. Text after the marker supplies the block argument.</param>
    /// <param name="closing">Closing marker on its own line, without surrounding whitespace.</param>
    /// <returns>A leaf rule that keeps the body as text.</returns>
    /// <exception cref="ArgumentNullException">The opening marker is null.</exception>
    /// <exception cref="ArgumentException">A marker is empty or malformed, or the opening marker begins a standard code fence.</exception>
    public static MarkdownBlockSyntax Delimited(string opening, string closing)
    {
        return new(Form.Leaf, opening, closing);
    }

    /// <summary>Recognizes Markdown children between two marker lines.</summary>
    /// <param name="opening">Single-line opening marker without leading whitespace. Text after the marker supplies the block argument.</param>
    /// <param name="closing">Closing marker on its own line, without surrounding whitespace.</param>
    /// <returns>A container rule that parses the body as nested Markdown.</returns>
    /// <exception cref="ArgumentNullException">The opening marker is null.</exception>
    /// <exception cref="ArgumentException">A marker is empty or malformed, or the opening marker begins a standard code fence.</exception>
    public static MarkdownBlockSyntax Container(string opening, string closing)
    {
        return new(Form.Container, opening, closing);
    }

    /// <summary>Recognizes a standalone self-closing HTML element by its tag name.</summary>
    /// <param name="name">Tag name without angle brackets, starting with an ASCII letter.</param>
    /// <returns>A rule for a self-closing element with that name.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="name"/> is null.</exception>
    /// <exception cref="ArgumentException">The name is empty, starts with a nonletter or includes characters other than ASCII letters, digits and hyphens.</exception>
    public static MarkdownBlockSyntax HtmlElement(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (!char.IsAsciiLetter(name[0]) || name.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '-'))
        {
            throw new ArgumentException("Expected an HTML tag name.", nameof(name));
        }

        return new(Form.Element, "<" + name);
    }

    internal enum Form { Existing, Line, Leaf, Container, Element }
}

/// <summary>Registers a named block and a native preview factory for both controls.</summary>
public sealed class MarkdownBlockExtension
{
    /// <summary>Gets the identifier unique within the configuration.</summary>
    public string Id { get; }

    /// <summary>Gets the recognition rule.</summary>
    public MarkdownBlockSyntax Syntax { get; }

    /// <summary>Gets or initializes one complete example block for TryInsertBlock. Null disables insertion by command.</summary>
    public string? InsertionTemplate { get; init; }

    internal Func<MarkdownBlockContext, FrameworkElement?> CreateElement { get; }

    /// <summary>Registers syntax without a native presentation.</summary>
    /// <param name="id">Nonblank identifier, unique within the configuration ignoring case.</param>
    /// <param name="syntax">The rule used to recognize the block.</param>
    /// <exception cref="ArgumentNullException">A required argument is null.</exception>
    /// <exception cref="ArgumentException">The identifier is empty or only whitespace.</exception>
    public MarkdownBlockExtension(string id, MarkdownBlockSyntax syntax)
        : this(id, syntax, static _ => null)
    {
    }

    /// <summary>Creates a registration. Return a fresh element per call, or null to use the built-in presentation.</summary>
    /// <param name="id">Nonblank identifier, unique within the configuration ignoring case.</param>
    /// <param name="syntax">The rule used to recognize the block.</param>
    /// <param name="createElement">Creates a fresh native preview per call. Return null to keep the default presentation.</param>
    /// <exception cref="ArgumentNullException">A required argument is null.</exception>
    /// <exception cref="ArgumentException">The identifier is empty or only whitespace.</exception>
    public MarkdownBlockExtension(string id, MarkdownBlockSyntax syntax, Func<MarkdownBlockContext, FrameworkElement?> createElement)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        this.Id = id;
        this.Syntax = syntax ?? throw new ArgumentNullException(nameof(syntax));
        this.CreateElement = createElement ?? throw new ArgumentNullException(nameof(createElement));
    }
}

/// <summary>Implemented by a fenced code element that can update in place as the user edits its source.</summary>
public interface IMarkdownCodePreview
{
    /// <summary>Raised when the preview becomes available or the viewer should show the source again.</summary>
    event EventHandler? PreviewChanged;

    /// <summary>Gets whether the viewer should show this preview in place of the code, keeping its header.</summary>
    bool HasPreview { get; }

    /// <summary>Updates the element for a new revision of the same fence.</summary>
    /// <param name="context">The edited block and its current source.</param>
    void Update(MarkdownBlockContext context);
}

/// <summary>One native presentation of a recognized block. Containers retain their Markdown children below the element.</summary>
public sealed class MarkdownBlockContext
{
    /// <summary>Gets the original block and its source range in this revision.</summary>
    public MarkdownBlock Block { get; }

    /// <summary>Gets whether the element appears alongside the editable block in the editor.</summary>
    public bool IsEditor { get; }

    /// <summary>Gets the directive payload, literal body, container opening arguments, or original block text.</summary>
    public string Content => this.Block.ExtensionContent ?? string.Empty;

    internal MarkdownBlockContext(MarkdownBlock block, bool editor)
    {
        (this.Block, this.IsEditor) = (block, editor);
    }
}

public sealed partial class MarkdownConfiguration
{
    internal MarkdownExtensionRegistry? Registry { get; private set; }

    /// <summary>Gets or sets the block registrations. The list is copied on assignment.</summary>
    /// <exception cref="ArgumentNullException">The list is null.</exception>
    /// <exception cref="ArgumentException">An entry is null or multiple entries have the same identifier ignoring case.</exception>
    public IReadOnlyList<MarkdownBlockExtension> BlockExtensions
    {
        get => this.Registry?.ConfiguredEntries ?? [];
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            if (this.BlockExtensions.SequenceEqual(value))
            {
                return;
            }

            this.Registry = MarkdownExtensionRegistry.Create(value, this.InlineTokens, this.LinkTokenPatterns, this.MathRenderer);
            this.Changed(nameof(this.BlockExtensions));
        }
    }
}

internal sealed class MarkdownExtensionRegistry
{
    private readonly ConcurrentDictionary<MarkdownFeatures, MarkdownPipeline> _pipelines = new();
    private readonly MarkdownBlockExtension[] _structural;

    internal IMarkdownMathRenderer? MathRenderer { get; }

    internal IReadOnlyList<MarkdownBlockExtension> ConfiguredEntries { get; }

    internal IReadOnlyList<MarkdownBlockExtension> Entries { get; }

    internal MarkdownBlockExtension[] Grammar { get; }

    internal IReadOnlyDictionary<string, MarkdownInlineToken> Tokens { get; }

    internal IReadOnlyList<MarkdownLinkTokenPattern> LinkTokenPatterns { get; }

    private MarkdownExtensionRegistry(
        IReadOnlyList<MarkdownBlockExtension> extensions,
        IReadOnlyDictionary<string, MarkdownInlineToken> tokens,
        IReadOnlyList<MarkdownLinkTokenPattern> patterns,
        IMarkdownMathRenderer? mathRenderer)
    {
        this.Tokens = tokens;
        this.LinkTokenPatterns = patterns;
        this.MathRenderer = mathRenderer;
        var entries = extensions.ToArray();
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in entries)
        {
            if (entry is null || !ids.Add(entry.Id))
            {
                throw new ArgumentException("Each extension needs a unique id.", nameof(extensions));
            }
        }

        this.ConfiguredEntries = Array.AsReadOnly(entries);
        if (mathRenderer is not null)
        {
            // Explicit host registrations take precedence over the built-in previews.
            var combined = new List<MarkdownBlockExtension>(entries);
            if (!ids.Contains("math"))
            {
                combined.Add(new("math", MarkdownBlockSyntax.CodeFence("math").WithoutResources(), mathRenderer.CreatePreview)
                {
                    InsertionTemplate = "```math\nE=mc^2\n```"
                });
            }

            if (!ids.Contains("math-display"))
            {
                combined.Add(new("math-display", MarkdownBlockSyntax.Delimited("$$", "$$").WithoutResources(), mathRenderer.CreatePreview));
            }

            entries = combined.ToArray();
        }

        this.Entries = mathRenderer is null ? this.ConfiguredEntries : Array.AsReadOnly(entries);
        this._structural = entries.Where(e => e.Syntax.Match is not null).ToArray();
        this.Grammar = entries.Where(e => e.Syntax.Match is null).OrderByDescending(e => e.Syntax.Marker.Length).ToArray();
    }

    internal static MarkdownExtensionRegistry? Create(
        IReadOnlyList<MarkdownBlockExtension> extensions,
        IReadOnlyDictionary<string, MarkdownInlineToken> tokens,
        IReadOnlyList<MarkdownLinkTokenPattern> patterns,
        IMarkdownMathRenderer? mathRenderer)
    {
        return extensions.Count == 0 && tokens.Count == 0 && patterns.Count == 0 && mathRenderer is null
            ? null : new(extensions, tokens, patterns, mathRenderer);
    }

    internal MarkdownPipeline Pipeline(MarkdownFeatures features)
    {
        return this._pipelines.GetOrAdd(features, key =>
            MarkdownSyntax.Build(key, false, this.Grammar, this.Tokens.Count > 0, this.MathRenderer is not null));
    }

    internal bool CanMatch(Block block)
    {
        return block is IExtensionSyntax || this._structural.Length > 0;
    }

    internal MarkdownBlockExtension? Recognize(MarkdownBlock node, Block block)
    {
        if (block is IExtensionSyntax custom)
        {
            return custom.Extension;
        }

        foreach (var extension in this._structural)
        {
            try
            {
                if (extension.Syntax.Match!(node))
                {
                    return extension;
                }
            }
            catch (Exception error) when (error is not OutOfMemoryException)
            {
            }
        }

        return null;
    }
}
