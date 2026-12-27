// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Collections.Frozen;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>Optional Markdown syntax supported by the native controls.</summary>
[Flags]
public enum MarkdownFeatures
{
    /// <summary>Uses the base Markdown grammar with raw HTML disabled.</summary>
    None = 0,

    /// <summary>GitHub-style pipe tables.</summary>
    PipeTables = 1,

    /// <summary>Checkboxes in list items.</summary>
    TaskLists = 2,

    /// <summary>GitHub alert blockquotes.</summary>
    Alerts = 4,

    /// <summary>Strikethrough delimited by matching runs of one or two tildes.</summary>
    Strikethrough = 8,

    /// <summary>Numbered footnote references and definitions.</summary>
    Footnotes = 16,

    /// <summary>Recognition of bare URLs and email addresses in prose.</summary>
    AutomaticLinks = 32,

    /// <summary>Inline HTML and HTML blocks, including HTML definition lists.</summary>
    Html = 64,

    /// <summary>Markdown definition lists written with a term and a colon or tilde marker.</summary>
    DefinitionLists = 128,

    /// <summary>Recognizes sized images, caret superscripts and custom URI schemes in the Toolkit sample.</summary>
    ToolkitExtensions = 256,

    /// <summary>Honors or authors HTML alignment on divs, paragraphs and headings.</summary>
    BlockAlignment = 512,

    /// <summary>Unicode emoji and provider artwork written as colon-delimited shortcodes, such as :rocket:.</summary>
    EmojiShortcodes = 1024,

    /// <summary>Recognizes a leading, delimited YAML metadata mapping.</summary>
    FrontMatter = 2048,

    /// <summary>Recognizes or authors HTML paragraphs, headings, quotes and lists inside pipe-table cells. Requires PipeTables and Html.</summary>
    HtmlBlocksInPipeTableCells = 4096,

    /// <summary>The default feature set for GitHub READMEs.</summary>
    GitHub = PipeTables
             | TaskLists
             | Alerts
             | Strikethrough
             | Footnotes
             | AutomaticLinks
             | Html
             | BlockAlignment
             | EmojiShortcodes
             | FrontMatter
             | HtmlBlocksInPipeTableCells,

    /// <summary>All supported optional syntax.</summary>
    All = GitHub | DefinitionLists | ToolkitExtensions,
}

/// <summary>Chooses which formatted surfaces display a recognized YAML front matter block.</summary>
[Flags]
public enum MarkdownFrontMatterVisibility
{
    /// <summary>Hides the metadata on both surfaces.</summary>
    None = 0,

    /// <summary>Displays the metadata in the editor, including read-only mode.</summary>
    Editor = 1,

    /// <summary>Displays the metadata in the viewer.</summary>
    Viewer = 2,

    /// <summary>Displays the metadata on both surfaces.</summary>
    Both = Editor | Viewer,
}

/// <summary>Chooses the structured clipboard formats imported from other applications.</summary>
[Flags]
public enum MarkdownPasteOptions
{
    /// <summary>Uses the offered text for browser selections and spreadsheet ranges.</summary>
    None = 0,

    /// <summary>Preserves supported formatting from an HTML clipboard fragment.</summary>
    BrowserFormatting = 1,

    /// <summary>Overwrites a rectangle of existing table cells with spreadsheet values.</summary>
    TableRanges = 2,

    /// <summary>Allows a range paste to extend a rectangular Markdown pipe table at its bottom or right edge.</summary>
    ExpandPipeTables = 4,

    /// <summary>Creates a Markdown pipe table when a spreadsheet range is pasted into prose.</summary>
    CreatePipeTables = 8,

    /// <summary>Enables browser formatting, range paste, and creation and expansion of pipe tables.</summary>
    All = BrowserFormatting | TableRanges | ExpandPipeTables | CreatePipeTables,
}

/// <summary>Chooses the delimiter used when the editor creates a fenced Markdown code block.</summary>
public enum MarkdownCodeFenceStyle
{
    /// <summary>Uses a run of at least three tildes.</summary>
    Tilde,

    /// <summary>Uses a run of at least three backticks.</summary>
    Backtick,
}

/// <summary>Chooses the elements above the body of a code block.</summary>
[Flags]
public enum MarkdownCodeBlockHeaderOptions
{
    /// <summary>Displays the code body without a header.</summary>
    None = 0,

    /// <summary>Shows the authored language when the block declares one.</summary>
    Language = 1,

    /// <summary>Shows a button on the right that copies the code body as plain text.</summary>
    CopyButton = 2,
}

/// <summary>Shares the reading dialect, formatted authoring options, and rendering resources across Markdown controls.</summary>
/// <remarks>Change a configuration on the UI thread of the controls using it. Snapshots capture the reading dialect by value.</remarks>
public sealed partial class MarkdownConfiguration : INotifyPropertyChanged
{
    internal const MarkdownFeatures DefaultWriteFeatures
        = MarkdownFeatures.GitHub & ~(MarkdownFeatures.BlockAlignment | MarkdownFeatures.HtmlBlocksInPipeTableCells);

    internal const MarkdownCodeBlockHeaderOptions DefaultViewerCodeBlockHeader
        = MarkdownCodeBlockHeaderOptions.Language | MarkdownCodeBlockHeaderOptions.CopyButton;

    internal const MarkdownCodeFenceStyle DefaultCodeFenceStyle = MarkdownCodeFenceStyle.Tilde;
    internal const int DefaultCodeTabSize = 4;
    private readonly ConditionalWeakTable<object, Action<string, bool>> _controls = new();
    private bool _showRecoveryNotifications = true;
    private MarkdownFormattingPolicy _formattingPolicy = MarkdownFormattingPolicy.Default;
    private MarkdownFeatures _readFeatures = MarkdownFeatures.GitHub;
    private MarkdownFeatures _writeFeatures = DefaultWriteFeatures;
    private MarkdownFrontMatterVisibility _frontMatterVisibility = MarkdownFrontMatterVisibility.Both;
    private MarkdownCodeBlockHeaderOptions _viewerCodeBlockHeader = DefaultViewerCodeBlockHeader;
    private MarkdownCodeFenceStyle _codeFenceStyle = DefaultCodeFenceStyle;
    private int _editorCodeTabSize = DefaultCodeTabSize;
    private MarkdownCodeBlockHeaderOptions _editorCodeBlockHeader = MarkdownCodeBlockHeaderOptions.Language;
    private ResourceDictionary? _theme;
    private Uri? _repositoryRoot;
    private Func<MarkdownResourceRequest, Uri?>? _resolveResource;
    private Func<MarkdownResourceRequest, bool>? _handleLink;
    private Action<MarkdownResourceRequest, string, IList<MenuFlyoutItemBase>>? _addLinkContextMenuItems;
    private IReadOnlyDictionary<string, MarkdownLinkIcon> _linkIcons = FrozenDictionary<string, MarkdownLinkIcon>.Empty;
    private IReadOnlyList<MarkdownLinkIconPattern> _linkIconPatterns = [];
    private MarkdownLinkStyle _linkStyle;
    private IReadOnlyList<MarkdownLinkStylePattern> _linkStylePatterns = [];
    private bool _showLinkUnderlinesAtRest = true;
    private Func<MarkdownResourceRequest, bool>? _shouldLinkOnPaste;
    private MarkdownPasteOptions _pasteOptions = MarkdownPasteOptions.All;
    private Func<string, bool>? _copyCode;
    private MarkdownImageLoadingOptions? _viewerImageLoading;
    private Func<MarkdownImageSource, MarkdownImageMetadata?>? _getImageMetadata;
    private Func<MarkdownImageRequest, CancellationToken, Task<Stream?>>? _openImage;
    private Func<MarkdownImageImportRequest, CancellationToken, Task<MarkdownImageSource?>>? _importImage;
    private IMarkdownSvgRenderer? _svgRenderer;
    private IMarkdownEmojiProvider? _emojiProvider;
    private Func<MarkdownImageLayout, Size>? _measureImage;

    private bool _isFindBarEnabled = true;

    /// <summary>Gets or sets whether the controls offer the built-in Find bar and its keyboard shortcuts.</summary>
    public bool IsFindBarEnabled
    {
        get => this._isFindBarEnabled;
        set
        {
            if (value == this._isFindBarEnabled)
            {
                return;
            }

            this._isFindBarEnabled = value;
            this.Changed(nameof(this.IsFindBarEnabled));
        }
    }

    /// <summary>Gets or sets the repository directory used for addresses beginning with a single slash.</summary>
    /// <exception cref="ArgumentException">The repository root is a relative URI.</exception>
    public Uri? RepositoryRoot
    {
        get => this._repositoryRoot;
        set
        {
            if (value is { IsAbsoluteUri: false })
            {
                throw new ArgumentException("The repository root must be absolute.", nameof(value));
            }

            if (this._repositoryRoot == value)
            {
                return;
            }

            this._repositoryRoot = value;
            this.Changed(nameof(this.RepositoryRoot));
        }
    }

    /// <summary>Overrides URI resolution for both controls. Return the proposed URI to accept it or null to leave it unresolved.</summary>
    /// <remarks>
    /// The proposed URI is derived from untrusted source. Resolution does not authorize loading or navigation.
    /// A host callback may still receive an unresolved request. Reserved private addresses bypass this resolver.
    /// </remarks>
    public Func<MarkdownResourceRequest, Uri?>? ResolveResource
    {
        get => this._resolveResource;
        set => this.SetCallback(ref this._resolveResource, value);
    }

    /// <summary>Gets or sets a callback for viewer links and canvas link commands. Return true to consume the activation.</summary>
    /// <remarks>
    /// Runs before built-in navigation checks. Validate the destination before opening it yourself.
    /// Return true to block a link, or false to let the control apply its navigation policy.
    /// </remarks>
    public Func<MarkdownResourceRequest, bool>? HandleLink
    {
        get => this._handleLink;
        set => this.SetCallback(ref this._handleLink, value);
    }

    /// <summary>Appends host items to ordinary link context menus in both controls.</summary>
    /// <remarks>
    /// The callback receives the resolved resource request and display text. Add fresh menu items on each call.
    /// The destination is derived from untrusted source and may be unresolved.
    /// </remarks>
    public Action<MarkdownResourceRequest, string, IList<MenuFlyoutItemBase>>? AddLinkContextMenuItems
    {
        get => this._addLinkContextMenuItems;
        set => this.SetCallback(ref this._addLinkContextMenuItems, value);
    }

    /// <summary>Gets or sets the decorative link icons keyed by destination prefix.</summary>
    /// <remarks>
    /// The map is copied. The longest case-insensitive prefix of the authored destination wins.
    /// An empty prefix matches any destination. Clear both this map and <see cref="LinkIconPatterns"/> to disable icons.
    /// </remarks>
    public IReadOnlyDictionary<string, MarkdownLinkIcon> LinkIcons
    {
        get => this._linkIcons;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            if (ReferenceEquals(this._linkIcons, value))
            {
                return;
            }

            this._linkIcons = value.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);
            this.Changed(nameof(this.LinkIcons));
        }
    }

    /// <summary>Gets or sets the ordered icon patterns checked before destination prefixes.</summary>
    /// <remarks>The list is copied. The first matching pattern to supply an icon wins.</remarks>
    public IReadOnlyList<MarkdownLinkIconPattern> LinkIconPatterns
    {
        get => this._linkIconPatterns;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            if (ReferenceEquals(this._linkIconPatterns, value))
            {
                return;
            }

            this._linkIconPatterns = Array.AsReadOnly(value.ToArray());
            this.Changed(nameof(this.LinkIconPatterns));
        }
    }

    /// <summary>Gets or sets the appearance of link labels without a matching style pattern.</summary>
    public MarkdownLinkStyle LinkStyle
    {
        get => this._linkStyle;
        set
        {
            if (this._linkStyle == value)
            {
                return;
            }

            this._linkStyle = value;
            this.Changed(nameof(this.LinkStyle));
        }
    }

    /// <summary>Gets or sets the ordered style patterns for link labels.</summary>
    /// <remarks>The list is copied. The first matching pattern supplies the style for the label.</remarks>
    public IReadOnlyList<MarkdownLinkStylePattern> LinkStylePatterns
    {
        get => this._linkStylePatterns;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            if (ReferenceEquals(this._linkStylePatterns, value))
            {
                return;
            }

            this._linkStylePatterns = Array.AsReadOnly(value.ToArray());
            this.Changed(nameof(this.LinkStylePatterns));
        }
    }

    /// <summary>Gets or sets whether link labels show their link underline while the pointer is away. Defaults to true.</summary>
    /// <remarks>The setting applies to default and patterned link styles. Hover uses their configured underline.</remarks>
    public bool ShowLinkUnderlinesAtRest
    {
        get => this._showLinkUnderlinesAtRest;
        set
        {
            if (this._showLinkUnderlinesAtRest == value)
            {
                return;
            }

            this._showLinkUnderlinesAtRest = value;
            this.Changed(nameof(this.ShowLinkUnderlinesAtRest));
        }
    }

    /// <summary>Gets or sets how the editor imports browser and spreadsheet selections. The default enables both formats.</summary>
    public MarkdownPasteOptions PasteOptions
    {
        get => this._pasteOptions;
        set
        {
            if (this._pasteOptions == value)
            {
                return;
            }

            this._pasteOptions = value;
            this.Changed(nameof(this.PasteOptions));
        }
    }

    /// <summary>Decides whether a pasted address becomes a link around selected text. Null accepts absolute HTTP and HTTPS addresses.</summary>
    /// <remarks>Return false for normal paste. Paste as plain text bypasses this callback.</remarks>
    public Func<MarkdownResourceRequest, bool>? ShouldLinkOnPaste
    {
        get => this._shouldLinkOnPaste;
        set => this.SetCallback(ref this._shouldLinkOnPaste, value);
    }

    /// <summary>Gets or sets the image loading options for each <see cref="MarkdownViewer"/> using this configuration.</summary>
    /// <remarks>
    /// Each configuration starts with its own default options. Assign a new <see cref="MarkdownImageLoadingOptions"/>
    /// to restore the defaults. The options do not apply to the editor or link icons.
    /// </remarks>
    /// <exception cref="ArgumentNullException">The value is null.</exception>
    public MarkdownImageLoadingOptions ViewerImageLoading
    {
        get => this._viewerImageLoading ??= this.AttachViewerImageLoading(new());
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            if (ReferenceEquals(value, this._viewerImageLoading))
            {
                return;
            }

            this._viewerImageLoading?.Owners.Remove(this);
            this._viewerImageLoading = this.AttachViewerImageLoading(value);
            this.Changed(nameof(this.ViewerImageLoading));
        }
    }

    private MarkdownImageLoadingOptions AttachViewerImageLoading(MarkdownImageLoadingOptions options)
    {
        options.Owners.Add(this, () => this.Changed(nameof(this.ViewerImageLoading)));
        return options;
    }

    /// <summary>Gets or sets a callback that supplies known image dimensions and viewer preload preferences.</summary>
    /// <remarks>
    /// Called synchronously on the UI thread during layout, preload selection and after a provider returns raster data.
    /// Use a fast in-memory lookup without I/O. Return null for the default behavior.
    /// Set <see cref="MarkdownImageMetadata.CanPreload"/> to false to wait until the image is visible.
    /// The editor uses dimensions only when <see cref="MarkdownEditor.UseImageMetadataForLayout"/> is true.
    /// Emoji and link icons do not use this callback.
    /// </remarks>
    public Func<MarkdownImageSource, MarkdownImageMetadata?>? GetImageMetadata
    {
        get => this._getImageMetadata;
        set => this.SetCallback(ref this._getImageMetadata, value);
    }

    /// <summary>Gets or sets a provider of encoded image bytes. Return null to use the built-in URI loader.</summary>
    /// <remarks>
    /// The request can contain an untrusted URI that the built-in loader would reject. Validate schemes, files,
    /// network targets and redirects before fetching data yourself. Returning null delegates to the built-in policy.
    /// Return a fresh readable stream per request. It may be non-seekable. The control disposes it.
    /// The viewer can request an image before it appears, cancel it on scroll or request it again after eviction.
    /// Check <see cref="MarkdownImageRequest.IsPreload"/> to prioritize visible requests.
    /// For viewer images and link icons, a provider can fit the image within the desired pixel dimensions
    /// while preserving its aspect ratio. A zero dimension is unconstrained. Both zero request the original.
    /// The app owns any cache of downloaded bytes. Honor cancellation when opening and reading the stream.
    /// </remarks>
    public Func<MarkdownImageRequest, CancellationToken, Task<Stream?>>? OpenImageAsync
    {
        get => this._openImage;
        set => this.SetCallback(ref this._openImage, value);
    }

    /// <summary>Imports a pasted bitmap or dropped image file. Return an authored image address and label, or null to cancel.</summary>
    /// <remarks>The host chooses where to persist the asset. The editor owns and closes the request stream.</remarks>
    public Func<MarkdownImageImportRequest, CancellationToken, Task<MarkdownImageSource?>>? ImportImageAsync
    {
        get => this._importImage;
        set => this.SetCallback(ref this._importImage, value);
    }

    /// <summary>Gets or sets the SVG renderer used by both controls. Null selects the Windows renderer for basic artwork.</summary>
    /// <remarks>Changing the renderer refreshes displayed SVGs. The host owns the renderer and can share it across configurations.</remarks>
    public IMarkdownSvgRenderer? SvgRenderer
    {
        get => this._svgRenderer;
        set
        {
            if (ReferenceEquals(this._svgRenderer, value))
            {
                return;
            }

            this._svgRenderer = value;
            this.Changed(nameof(this.SvgRenderer));
        }
    }

    /// <summary>Gets or sets the shortcode provider. Null uses the built-in Unicode mapping.</summary>
    /// <remarks>A new provider reparses source text. A viewer given a snapshot uses its captured provider.</remarks>
    public IMarkdownEmojiProvider? EmojiProvider
    {
        get => this._emojiProvider;
        set
        {
            if (ReferenceEquals(this._emojiProvider, value))
            {
                return;
            }

            this._emojiProvider = value;
            this.Changed(nameof(this.EmojiProvider));
        }
    }

    /// <summary>Gets or sets a display-size override for viewer and canvas images, in device-independent pixels.</summary>
    /// <remarks>
    /// The viewer can also call this when choosing a raster decode size. Use the original dimensions in
    /// <see cref="MarkdownImageLayout.IntrinsicSize"/> when available. Increasing the display size can reopen the image.
    /// Emoji artwork follows the surrounding font size and bypasses this callback.
    /// </remarks>
    public Func<MarkdownImageLayout, Size>? MeasureImage
    {
        get => this._measureImage;
        set => this.SetCallback(ref this._measureImage, value);
    }

    /// <summary>Gets or sets which optional syntax to recognize when parsing Markdown.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value contains unknown feature flags.</exception>
    public MarkdownFeatures ReadFeatures
    {
        get => this._readFeatures;
        set => this.SetFeatures(ref this._readFeatures, value);
    }

    /// <summary>Gets or sets which styles formatted commands, typing shortcuts, and rich paste may introduce.</summary>
    /// <remarks>Existing source and viewer rendering are preserved. Use MarkdownFormatting.StripDisallowed to clean a copy.</remarks>
    /// <exception cref="ArgumentNullException">The formatting policy is null.</exception>
    public MarkdownFormattingPolicy FormattingPolicy
    {
        get => this._formattingPolicy;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            if (value == this._formattingPolicy)
            {
                return;
            }

            this._formattingPolicy = value;
            this.Changed(nameof(this.FormattingPolicy));
        }
    }

    /// <summary>Gets or sets which optional constructs formatted editing commands may create.</summary>
    /// <remarks>Commands require support in both feature sets. Raw Markdown assignments and imports use the reading dialect.</remarks>
    /// <exception cref="ArgumentOutOfRangeException">The value contains unknown feature flags.</exception>
    public MarkdownFeatures WriteFeatures
    {
        get => this._writeFeatures;
        set => this.SetFeatures(ref this._writeFeatures, value);
    }

    /// <summary>Gets or sets where parsed YAML metadata is displayed. The default is <see cref="MarkdownFrontMatterVisibility.Both"/>.</summary>
    /// <remarks>Changing visibility preserves the source, document snapshot, and undo history.</remarks>
    /// <exception cref="ArgumentOutOfRangeException">The value contains unknown visibility flags.</exception>
    public MarkdownFrontMatterVisibility FrontMatterVisibility
    {
        get => this._frontMatterVisibility;
        set
        {
            if ((value & ~MarkdownFrontMatterVisibility.Both) != 0)
            {
                throw new ArgumentOutOfRangeException(nameof(value));
            }

            if (this._frontMatterVisibility == value)
            {
                return;
            }

            this._frontMatterVisibility = value;
            this.Changed(nameof(this.FrontMatterVisibility));
        }
    }

    /// <summary>Gets or sets the delimiter for newly generated code fences. The default is <see cref="MarkdownCodeFenceStyle.Tilde"/>.</summary>
    /// <remarks>Existing and explicitly authored Markdown fences retain their delimiter.</remarks>
    /// <exception cref="ArgumentOutOfRangeException">The delimiter style is undefined.</exception>
    public MarkdownCodeFenceStyle CodeFenceStyle
    {
        get => this._codeFenceStyle;
        set
        {
            if (value is not (MarkdownCodeFenceStyle.Tilde or MarkdownCodeFenceStyle.Backtick))
            {
                throw new ArgumentOutOfRangeException(nameof(value));
            }

            if (this._codeFenceStyle == value)
            {
                return;
            }

            this._codeFenceStyle = value;
            this.Changed(nameof(this.CodeFenceStyle));
        }
    }

    /// <summary>Gets or sets the width of a tab stop in the code editor, in columns. The default is four.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The tab width is outside 1 to 16 columns.</exception>
    public int EditorCodeTabSize
    {
        get => this._editorCodeTabSize;
        set
        {
            if (value is < 1 or > 16)
            {
                throw new ArgumentOutOfRangeException(nameof(value), "Use a tab size from 1 to 16.");
            }

            if (this._editorCodeTabSize == value)
            {
                return;
            }

            this._editorCodeTabSize = value;
            this.Changed(nameof(this.EditorCodeTabSize));
        }
    }

    /// <summary>Gets or sets the editor's code block header, including in read-only mode. The default shows the language.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value contains unknown header flags.</exception>
    public MarkdownCodeBlockHeaderOptions EditorCodeBlockHeader
    {
        get => this._editorCodeBlockHeader;
        set => this.SetCodeBlockHeader(ref this._editorCodeBlockHeader, value);
    }

    /// <summary>Gets or sets the viewer's code block header. The default shows the language and a Copy button.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value contains unknown header flags.</exception>
    public MarkdownCodeBlockHeaderOptions ViewerCodeBlockHeader
    {
        get => this._viewerCodeBlockHeader;
        set => this.SetCodeBlockHeader(ref this._viewerCodeBlockHeader, value);
    }

    /// <summary>Overrides copying a code block's plain text. Return true to show the copy confirmation.</summary>
    /// <remarks>When unset, the header button writes to the Windows clipboard.</remarks>
    public Func<string, bool>? CopyCode
    {
        get => this._copyCode;
        set => this.SetCallback(ref this._copyCode, value);
    }

    /// <summary>Gets or sets shared Markdown brushes and layout resources, including WinUI theme dictionaries.</summary>
    public ResourceDictionary? Theme
    {
        get => this._theme;
        set
        {
            if (ReferenceEquals(this._theme, value))
            {
                return;
            }

            this._theme = value;
            this.RefreshTheme();
        }
    }

    /// <summary>Shows built-in notices for a rejected edit or whole-document fallback. Defaults to true.</summary>
    public bool ShowRecoveryNotifications
    {
        get => this._showRecoveryNotifications;
        set
        {
            if (this._showRecoveryNotifications == value)
            {
                return;
            }

            this._showRecoveryNotifications = value;
            this.Changed(nameof(this.ShowRecoveryNotifications));
        }
    }

    /// <inheritdoc/>
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Redraws all attached controls after editing resources in the current theme dictionary.</summary>
    public void RefreshTheme()
    {
        this.Changed(nameof(this.Theme));
    }

    /// <summary>Returns whether the dialect and formatting policy allow authoring every requested feature, independent of the current selection.</summary>
    /// <param name="features">Optional syntax flags the host wants to introduce together.</param>
    /// <returns>True if all requested flags are allowed. Check the editor formatting state for selection-specific restrictions.</returns>
    public bool CanAuthor(MarkdownFeatures features)
    {
        return (AuthorableFeatures(this.ReadFeatures, this.WriteFeatures, this.FormattingPolicy) & features) == features;
    }

    internal static MarkdownFeatures AuthorableFeatures(MarkdownFeatures read, MarkdownFeatures write, MarkdownFormattingPolicy policy)
    {
        var features = read & write;
        if (!features.HasFlag(MarkdownFeatures.Html))
        {
            features &= ~MarkdownFeatures.BlockAlignment;
        }

        if (!features.HasFlag(MarkdownPipeCellBlocks.Features))
        {
            features &= ~MarkdownFeatures.HtmlBlocksInPipeTableCells;
        }

        if (!policy.Allows(MarkdownBlockFormatOptions.Blockquotes))
        {
            features &= ~MarkdownFeatures.Alerts;
        }

        if (!policy.Allows(MarkdownBlockFormatOptions.BulletedLists))
        {
            features &= ~MarkdownFeatures.TaskLists;
        }

        if (!policy.TextFormats.HasFlag(MarkdownTextFormat.Strikethrough))
        {
            features &= ~MarkdownFeatures.Strikethrough;
        }

        return features;
    }

    internal static bool MatchesLinkPattern(string? pattern, string address)
    {
        if (string.IsNullOrEmpty(pattern))
        {
            return false;
        }

        var tokenIndex = 0;
        var addressIndex = 0;
        var retryToken = -1;
        var retryAddress = 0;
        while (addressIndex < address.Length)
        {
            if (tokenIndex < pattern.Length)
            {
                var token = pattern[tokenIndex];
                if (token == '*')
                {
                    retryToken = ++tokenIndex;
                    retryAddress = addressIndex;
                    continue;
                }

                var escaped = token == '\\' && tokenIndex + 1 < pattern.Length && pattern[tokenIndex + 1] is '*' or '?' or '\\';
                token = escaped ? pattern[tokenIndex + 1] : token;
                var character = address[addressIndex];
                if ((!escaped && token == '?') || token == character || char.ToUpperInvariant(token) == char.ToUpperInvariant(character))
                {
                    tokenIndex += escaped ? 2 : 1;
                    addressIndex++;
                    continue;
                }
            }

            if (retryToken < 0)
            {
                return false;
            }

            tokenIndex = retryToken;
            addressIndex = ++retryAddress;
        }

        return pattern.AsSpan(tokenIndex).TrimStart('*').IsEmpty;
    }

    internal static void Connect(DependencyPropertyChangedEventArgs args, object owner, Action<string, bool> changed)
    {
        var previous = args.OldValue as MarkdownConfiguration;
        var next = args.NewValue as MarkdownConfiguration;
        previous?._controls.Remove(owner);
        next?._controls.AddOrUpdate(owner, changed);
        var readingChanged = (previous?.ReadFeatures ?? MarkdownFeatures.GitHub) != (next?.ReadFeatures ?? MarkdownFeatures.GitHub)
                             || !ReferenceEquals(previous?.EmojiProvider, next?.EmojiProvider)
                             || !ReferenceEquals(previous?.MathRenderer, next?.MathRenderer)
                             || !SameTokens(previous?.InlineTokens, next?.InlineTokens)
                             || !(previous?.LinkTokenPatterns ?? []).SequenceEqual(next?.LinkTokenPatterns ?? [])
                             || !(previous?.BlockExtensions ?? Array.Empty<MarkdownBlockExtension>()).SequenceEqual(
                                 next?.BlockExtensions ?? Array.Empty<MarkdownBlockExtension>());
        changed(string.Empty, readingChanged);
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(ResourceDictionary))]
    internal static object? FindResource(ResourceDictionary? dictionary, string key, string theme)
    {
        if (dictionary is null)
        {
            return null;
        }

        var themes = dictionary.ThemeDictionaries;
        var active = themes.FirstOrDefault(pair => Equals(pair.Key, theme)).Value
                     ?? themes.FirstOrDefault(pair => Equals(pair.Key, "Default")).Value;
        if (active is ResourceDictionary palette && FindResource(palette, key, theme) is { } value)
        {
            return value;
        }

        foreach (var entry in dictionary)
        {
            if (Equals(entry.Key, key))
            {
                return entry.Value;
            }
        }

        for (var i = dictionary.MergedDictionaries.Count - 1; i >= 0; i--)
        {
            if (FindResource(dictionary.MergedDictionaries[i], key, theme) is { } merged)
            {
                return merged;
            }
        }

        return null;
    }

    private void SetCallback<T>(ref T? field, T? value, [CallerMemberName] string name = "")
        where T : Delegate
    {
        if (Equals(field, value))
        {
            return;
        }

        field = value;
        this.Changed(name);
    }

    private void SetCodeBlockHeader(
        ref MarkdownCodeBlockHeaderOptions field,
        MarkdownCodeBlockHeaderOptions value,
        [CallerMemberName] string name = "")
    {
        if ((value & ~(MarkdownCodeBlockHeaderOptions.Language | MarkdownCodeBlockHeaderOptions.CopyButton)) != 0)
        {
            throw new ArgumentOutOfRangeException(nameof(value));
        }

        if (field == value)
        {
            return;
        }

        field = value;
        this.Changed(name);
    }

    private void SetFeatures(ref MarkdownFeatures field, MarkdownFeatures value, [CallerMemberName] string name = "")
    {
        if ((value & ~MarkdownFeatures.All) != 0)
        {
            throw new ArgumentOutOfRangeException(nameof(value));
        }

        if (field == value)
        {
            return;
        }

        field = value;
        this.Changed(name);
    }

    private void Changed(string name)
    {
        var readingChanged = name is nameof(this.ReadFeatures) or nameof(this.EmojiProvider) or nameof(this.InlineTokens)
            or nameof(this.LinkTokenPatterns) or nameof(this.BlockExtensions) or nameof(this.MathRenderer);
        foreach (var control in this._controls)
        {
            control.Value(name, readingChanged);
        }

        this.PropertyChanged?.Invoke(this, new(name));
    }
}
