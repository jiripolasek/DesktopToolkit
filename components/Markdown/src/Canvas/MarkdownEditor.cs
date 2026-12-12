// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.ComponentModel;
using Markdig.Syntax;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.UI.Xaml;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using Windows.UI;
using Windows.UI.ViewManagement;

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>A Win2D surface for direct editing and reading of a Markdown document.</summary>
[TemplatePart(Name = "PART_DocumentPresenter", Type = typeof(ContentPresenter))]
[TemplatePart(Name = "PART_OverlayPresenter", Type = typeof(ContentPresenter))]
public sealed partial class MarkdownEditor : Control, INotifyPropertyChanged
{
    /// <summary>Occurs after a committed edit, undo, redo or a new source assignment.</summary>
    public event EventHandler? DocumentChanged;

    private static readonly MarkdownSourceProperty TextSource = new(
        nameof(Text), typeof(string), typeof(MarkdownEditor), string.Empty, (o, _) => ((MarkdownEditor)o).ReadSource());

    private static readonly MarkdownSourceProperty SnapshotSource = new(
        nameof(Document), typeof(MarkdownDocumentSnapshot), typeof(MarkdownEditor), null, (o, _) => ((MarkdownEditor)o).ReadDocument());

    /// <summary>Identifies the Text dependency property.</summary>
    public static readonly DependencyProperty TextProperty = TextSource.Property;

    /// <summary>Identifies the Document dependency property.</summary>
    public static readonly DependencyProperty DocumentProperty = SnapshotSource.Property;

    /// <summary>Identifies the Configuration dependency property.</summary>
    public static readonly DependencyProperty ConfigurationProperty = DependencyProperty.Register(
        nameof(Configuration), typeof(MarkdownConfiguration), typeof(MarkdownEditor),
        new PropertyMetadata(null, (o, e) => MarkdownConfiguration.Connect(e, o, ((MarkdownEditor)o).ApplyConfiguration)));

    /// <summary>Identifies the IsCompact dependency property.</summary>
    public static readonly DependencyProperty IsCompactProperty = DependencyProperty.Register(
        nameof(IsCompact), typeof(bool), typeof(MarkdownEditor),
        new PropertyMetadata(false, (o, _) => ((MarkdownEditor)o).UpdateCompactPresentation()));

    /// <summary>Identifies the IsReadOnly dependency property.</summary>
    public static readonly DependencyProperty IsReadOnlyProperty = DependencyProperty.Register(
        nameof(IsReadOnly), typeof(bool), typeof(MarkdownEditor),
        new PropertyMetadata(false, (o, e) => ((MarkdownEditor)o).SetReadOnly((bool)e.NewValue)));

    /// <summary>Identifies the RenderResources dependency property.</summary>
    public static readonly DependencyProperty RenderResourcesProperty = DependencyProperty.Register(
        nameof(RenderResources), typeof(ResourceDictionary), typeof(MarkdownEditor),
        new PropertyMetadata(null, (o, _) => ((MarkdownEditor)o).ResetLayout()));

    /// <summary>Identifies the MaxContentWidth dependency property.</summary>
    public static readonly DependencyProperty MaxContentWidthProperty = DependencyProperty.Register(
        nameof(MaxContentWidth), typeof(double), typeof(MarkdownEditor),
        new PropertyMetadata(double.PositiveInfinity, (o, _) => ((MarkdownEditor)o).ResetLayout()));

    /// <summary>Identifies the DocumentUri dependency property.</summary>
    public static readonly DependencyProperty DocumentUriProperty = DependencyProperty.Register(
        nameof(DocumentUri), typeof(Uri), typeof(MarkdownEditor), new PropertyMetadata(
            null, (o, _) =>
            {
                var editor = (MarkdownEditor)o;
                editor.InvalidateTransfers();
                editor.ResetGraphics();
            }));

    private readonly DocumentCanvas _extent = new() { Background = new SolidColorBrush(Colors.Transparent) };

    private readonly ScrollViewer _scroll = new()
    {
        HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        HorizontalContentAlignment = HorizontalAlignment.Stretch,
        VerticalContentAlignment = VerticalAlignment.Top,
        IsTabStop = false
    };

    private readonly DocumentInput _input = new()
    {
        Opacity = 0,
        Width = 2,
        MinWidth = 0,
        MinHeight = 0,
        Height = 20,
        Padding = new(0),
        BorderThickness = new(0),
        AcceptsReturn = true,
        TextWrapping = TextWrapping.NoWrap,
        IsSpellCheckEnabled = false,
        IsTextPredictionEnabled = false,
        IsHitTestVisible = false
    };

    private readonly Dictionary<MarkdownImageSource, CanvasImage> _images = [];
    private readonly HashSet<MarkdownImageSource> _resizedPictures = [];
    private readonly DispatcherTimer _blink = new() { Interval = TimeSpan.FromMilliseconds(530) };
    private readonly AccessibilitySettings _accessibilitySettings = new();
    private readonly UISettings _themeColors = new();

    private readonly Microsoft.UI.Dispatching.DispatcherQueue _contrastQueue
        = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();

    private int _viewerThreshold;
    private Thickness? _viewerPadding;
    private double _viewerMeasureWidth;
    private (MarkdownCanvasDocument Document, int Position, bool AlignTop)? _pendingReveal;
    private CanvasControl? _canvas;
    private MarkdownCanvasLayout? _layout;
    private MarkdownCanvasDocument? _arranged;
    private double _width;
    private MarkdownDocumentSnapshot _committed = MarkdownDocumentSnapshot.Empty;
    private bool _caret = true;
    private bool _trailing;
    private bool _highContrast;

    private bool _elementDialogOpen;

    /// <summary>Gets or sets local overrides for Markdown layout, fonts, colors, and alert icons.</summary>
    public ResourceDictionary? RenderResources
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(ResourceDictionary))]
        get => this.GetValue(RenderResourcesProperty) as ResourceDictionary;
        set => this.SetValue(RenderResourcesProperty, value);
    }

    /// <summary>Gets or sets the widest text column in DIPs; wider editors center the column. Infinity, the default, fills the width.</summary>
    /// <remarks>The scroll bar and the empty margins stay part of the editor, so the whole width still scrolls.</remarks>
    public double MaxContentWidth
    {
        get => (double)this.GetValue(MaxContentWidthProperty);
        set => this.SetValue(MaxContentWidthProperty, value);
    }

    /// <summary>Gets or sets the shared reading, authoring, and theme configuration.</summary>
    /// <remarks>
    /// Replacing the configuration keeps the current revision when its reading settings are equivalent.
    /// Changing reading flags, the emoji provider or the ordered block registrations reparses the same text.
    /// </remarks>
    public MarkdownConfiguration? Configuration
    {
        get => (MarkdownConfiguration?)this.GetValue(ConfigurationProperty);
        set => this.SetValue(ConfigurationProperty, value);
    }

    /// <summary>Gets or sets the compact text-field presentation for message drafts and short inputs.</summary>
    /// <remarks>Removes the block gutter and structural handles. Tab and Shift+Tab follow the host's focus order.</remarks>
    public bool IsCompact
    {
        get => (bool)this.GetValue(IsCompactProperty);
        set => this.SetValue(IsCompactProperty, value);
    }

    internal bool IsViewerSurface { get; init; }

    internal Size ViewerContentSize { get; private set; }

    internal Action? ViewerContentSizeChanged { get; set; }

    private int CodeTabSize => this.Configuration?.EditorCodeTabSize ?? MarkdownConfiguration.DefaultCodeTabSize;

    private MarkdownCodeBlockHeaderOptions CodeHeaderOptions => this.IsViewerSurface
        ? this.Configuration?.ViewerCodeBlockHeader ?? MarkdownConfiguration.DefaultViewerCodeBlockHeader
        : this.Configuration?.EditorCodeBlockHeader ?? MarkdownCodeBlockHeaderOptions.Language;

    internal List<MarkdownCodeBlockHeader> CodeHeaders { get; } = [];

    private bool ShowFrontMatter => this.Configuration?.FrontMatterVisibility.HasFlag(
                                        this.IsViewerSurface ? MarkdownFrontMatterVisibility.Viewer : MarkdownFrontMatterVisibility.Editor)
                                    ?? true;

    /// <summary>Gets or sets the original Markdown source.</summary>
    public string Text { get => (string?)this.GetValue(TextProperty) ?? string.Empty; set => this.SetValue(TextProperty, value); }

    /// <summary>Gets or sets whether text can be changed. Reading and selection are available in either mode.</summary>
    public bool IsReadOnly { get => (bool)this.GetValue(IsReadOnlyProperty); set => this.SetValue(IsReadOnlyProperty, value); }

    /// <summary>Gets or sets the document URI used to resolve relative links and images.</summary>
    public Uri? DocumentUri { get => (Uri?)this.GetValue(DocumentUriProperty); set => this.SetValue(DocumentUriProperty, value); }

    /// <summary>Gets the committed revision or loads a snapshot with its reading dialect, resetting selection and undo history.</summary>
    public MarkdownDocumentSnapshot Document
    {
        get => (MarkdownDocumentSnapshot?)this.GetValue(DocumentProperty) ?? MarkdownDocumentSnapshot.Empty;
        set => this.SetValue(DocumentProperty, value);
    }

    internal MarkdownCanvasSession Session { get; } = new();

    internal MarkdownCanvasLayout? Layout => this._layout;

    internal FrameworkElement ViewportElement => this.DocumentSurface;

    internal double ScrollOffset => this._scroll.VerticalOffset;

    internal TextBox Input => this._input;

    /// <summary>Creates a Markdown canvas editor.</summary>
    public MarkdownEditor()
    {
        this.DefaultStyleKey = typeof(MarkdownEditor);
        this.InitializeSurface();
        this.ConnectRecovery();
        this._reportedSelection = this.Session.CommittedSelection;
        this.PreviewKeyDown += (_, e) =>
        {
            if (!this.IsViewerSurface && !this.Session.IsComposing)
            {
                this.SearchBarShortcut(e);
            }
        };
        this.RowHandle = this.CreateHandle(TablePart.Row, "CanvasRowHandle");
        this.ColumnHandle = this.CreateHandle(TablePart.Column, "CanvasColumnHandle");
        this._blockHandle = this.CreateHandle(TablePart.Table, "CanvasBlockHandle");
        this.Handles = [this._blockHandle, this.RowHandle, this.ColumnHandle];
        this.RowInsertHandle = this.CreateInsertHandle(TablePart.Row, "CanvasRowInsert");
        this.ColumnInsertHandle = this.CreateInsertHandle(TablePart.Column, "CanvasColumnInsert");
        this.InsertHandles = [this.RowInsertHandle, this.ColumnInsertHandle];
        this.CreateCrumbBar();
        this._scroll.Content = this._extent;
        this.DocumentSurface.Children.Insert(0, this._scroll);
        var inputLayer = new Canvas { IsHitTestVisible = false };
        inputLayer.Children.Add(this._input);
        this.DocumentSurface.Children.Add(inputLayer);
        this.GotFocus += (_, _) => this.ShowDocumentFocus(true);
        this.LostFocus += (_, _) => this.DispatcherQueue.TryEnqueue(this.UpdateDocumentFocus);
        AutomationProperties.SetAccessibilityView(this._input, AccessibilityView.Raw);
        AutomationProperties.SetAccessibilityView(this._scroll, AccessibilityView.Raw);
        this._scroll.ViewChanged += (_, _) =>
        {
            this.PositionInput();
            this.PositionImageFallbacks();
            if (this._dragViewport is { } point)
            {
                this.UpdateHandleDrag(point);
            }
            else
            {
                // A selection drag held at an edge keeps extending as the content scrolls under it.
                if (this._edgePointer is { } edge && this._selectionPress is not null)
                {
                    this.UpdateSelectionGesture(new(edge.X, edge.Y + this.ScrollOffset), Down(Windows.System.VirtualKey.Control));
                }

                this.RefreshHandles(true);
            }

            this.RefreshPointerCursor();
            this._canvas?.Invalidate();
            this.NotifyViewportChanged();
        };
        this.Session.Changed += (_, _) =>
        {
            this.UpdateSourceSurface();
            if (!this.Session.IsComposing)
            {
                this._selection = null;
            }

            var previousFormatting = this._formatting;
            this._formatting = null;
            this._codeLanguagePicker?.Hide();
            this._search.Clear();
            this._findBar?.InvalidateMatches();
            if (this._pasteNotice is not null)
            {
                this._pasteNotice.IsOpen = false;
            }

            var folded = this._arranged is { } previous
                         && previous.Snapshot == this.Session.Document.Snapshot
                         && previous.DetailsState != this.Session.Document.DetailsState;
            if (this._handleDocument is not null && this._handleDocument != this.Session.Document)
            {
                this._heldHandle?.Cancel();
            }

            if (this._arranged != this.Session.Document)
            {
                this._openHandle?.Flyout.Hide();
            }

            var snapshot = this.Session.Document.Snapshot;
            if (!this.Session.IsComposing && this._committed != snapshot)
            {
                this._committed = snapshot;
                if (this.Document != snapshot)
                {
                    SnapshotSource.Publish(this, snapshot);
                }

                if (this._committed != snapshot)
                {
                    return;
                }

                if (this.Document != snapshot)
                {
                    this.ReadDocument();
                    return;
                }

                if (this._images.Count > 0)
                {
                    var present = this.Session.Document.Parts.SelectMany(p => p.Runs).Select(r => r.Image ?? r.EmojiArtwork)
                        .OfType<MarkdownImageSource>().ToHashSet();
                    foreach (var key in this._images.Keys.Where(key => !present.Contains(key)).ToArray())
                    {
                        this._images[key].Release();
                        this._images.Remove(key);
                    }
                }

                if (this.Text != snapshot.Text)
                {
                    TextSource.Publish(this, snapshot.Text);
                }

                if (this._committed != snapshot)
                {
                    return;
                }

                if (this.Text != snapshot.Text)
                {
                    this.ReadSource();
                    return;
                }

                this.Recovery.Observe(this.PropertyChanged, h => h(this, new(nameof(this.Document))), nameof(this.PropertyChanged));
                if (this._committed != snapshot)
                {
                    return;
                }

                this.Recovery.Observe(this.DocumentChanged, h => h(this, EventArgs.Empty), nameof(this.DocumentChanged));
                if (this._committed != snapshot)
                {
                    return;
                }
            }

            this.ArrangeDocument();
            this.OnSelectionChanged(!folded, previousFormatting);
            this.RaiseTextAutomation(true);
        };
        this.Session.SelectionChanged += (_, _) =>
        {
            if (!this.Session.IsComposing)
            {
                this._selection = null;
            }

            this.OnSelectionChanged();
        };
        this._blink.Tick += (_, _) =>
        {
            this._caret = !this._caret;
            this._canvas?.Invalidate();
        };
        this.Loaded += (_, _) =>
        {
            this.OpenCanvas();
            AutomationProperties.SetName(
                this._input,
                AutomationProperties.GetName(this) is { Length: > 0 } name ? name : WinUIResourceStrings.Get("CanvasEditorName"));
            if (FrameworkElementAutomationPeer.CreatePeerForElement(this._input) is DocumentInputPeer inputPeer)
            {
                inputPeer.DocumentPeer = FrameworkElementAutomationPeer.CreatePeerForElement(this) as MarkdownCanvasAutomationPeer;
                inputPeer.EventsSource = inputPeer.DocumentPeer;
            }

            this._canvas?.Invalidate();
        };
        this.Unloaded += (_, _) =>
        {
            this._openMenus.Clear();
            this._returnFocusAfterMenu = false;
            this.ShowDocumentFocus(false);
            this.DispatcherQueue.TryEnqueue(() =>
            {
                if (!this.IsLoaded)
                {
                    this.CloseCanvas();
                }
            });
        };
        this.ActualThemeChanged += (_, _) => this.ResetLayout();
        this.SizeChanged += (_, _) =>
        {
            this.ArrangeDocument();
            this._canvas?.Invalidate();
        };
        this.RegisterPropertyChangedCallback(ForegroundProperty, (_, _) => this.ResetLayout());
        this.RegisterPropertyChangedCallback(FontSizeProperty, (_, _) => this.ResetLayout());
        this.RegisterPropertyChangedCallback(FontFamilyProperty, (_, _) => this.ResetLayout());
        this.ConnectImageAdorner();
        this.ConnectHandles();
        this.ConnectInput();
    }

    /// <summary>Occurs when the committed document, selection, or formatting state changes.</summary>
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Rebuilds the presentation and retries failed images without editing the document.</summary>
    /// <remarks>Call after changing rendering resources in place. Loaded images and pending requests are retained.</remarks>
    public void RefreshRendering()
    {
        this.RetryPresentation();
        foreach (var (image, entry) in this._images.Where(pair => pair.Value is { Unavailable: true, Loading: null }).ToArray())
        {
            entry.Release();
            this._images.Remove(image);
        }

        this.ResetLayout();
    }

    internal void SetViewerPadding(Thickness padding)
    {
        if (this._viewerPadding != padding)
        {
            this._viewerPadding = padding;
            this.ResetLayout();
        }
    }

    internal void SetViewerMeasureWidth(double width)
    {
        if (this._viewerMeasureWidth != width)
        {
            this._viewerMeasureWidth = width;
            this._canvas?.Invalidate();
        }
    }

    internal void SetViewerThreshold(int threshold)
    {
        if (this._viewerThreshold == threshold)
        {
            return;
        }

        this._viewerThreshold = threshold;
        this.ResetLayout();
    }

    private void ApplyConfiguration(string property, bool readingChanged)
    {
        if (this.Configuration?.ShowRecoveryNotifications == false && this._recoveryNotice is not null)
        {
            this._recoveryNotice.IsOpen = false;
        }

        if (property == nameof(MarkdownConfiguration.ShowRecoveryNotifications))
        {
            return;
        }

        if (this.Configuration?.IsFindBarEnabled == false)
        {
            this._findBar?.Close(false);
        }

        if (property == nameof(MarkdownConfiguration.IsFindBarEnabled))
        {
            return;
        }

        if (property == nameof(MarkdownConfiguration.FrontMatterVisibility)
            && this.Session.Document.ShowFrontMatter == this.ShowFrontMatter)
        {
            return;
        }

        if (property is "" or nameof(MarkdownConfiguration.CodeFenceStyle))
        {
            this.Session.CodeFenceStyle = this.Configuration?.CodeFenceStyle ?? MarkdownConfiguration.DefaultCodeFenceStyle;
        }

        if (property is "" or nameof(MarkdownConfiguration.ImportImageAsync) or nameof(MarkdownConfiguration.RepositoryRoot)
            or nameof(MarkdownConfiguration.ResourceTransfer) or nameof(MarkdownConfiguration.PasteOptions)
            or nameof(MarkdownConfiguration.ResolveResource) or nameof(MarkdownConfiguration.WriteFeatures)
            or nameof(MarkdownConfiguration.FormattingPolicy))
        {
            this.InvalidateTransfers();
        }

        if (readingChanged
            || property is "" or nameof(MarkdownConfiguration.WriteFeatures) or nameof(MarkdownConfiguration.FormattingPolicy)
                or nameof(MarkdownConfiguration.FrontMatterVisibility))
        {
            this.ApplyFeatures(keepDialect: !readingChanged);
        }

        if (property is "" or nameof(MarkdownConfiguration.ResourceTransfer) or nameof(MarkdownConfiguration.OpenImageAsync)
            or nameof(MarkdownConfiguration.RepositoryRoot) or nameof(MarkdownConfiguration.ResolveResource))
        {
            this.ResetGraphics();
        }
        else if (property is nameof(MarkdownConfiguration.SvgRenderer) or nameof(MarkdownConfiguration.MeasureImage)
                 or nameof(MarkdownConfiguration.Theme))
        {
            foreach (var (image, entry) in this._images.Where(pair => pair.Value.IsSvg).ToArray())
            {
                entry.Loading?.Cancel();
                if (this._canvas is { } canvas)
                {
                    _ = MarkdownMedia.StartOnUI(this.DispatcherQueue, () => this.LoadBitmap(canvas.Device, image, entry, entry.Address));
                }
            }

            this.ResetLayout();
        }
        else if (this.IsViewerSurface && property == nameof(MarkdownConfiguration.ViewerCodeBlockHeader)
                 || property is nameof(MarkdownConfiguration.CodeHighlighter) or nameof(MarkdownConfiguration.EditorCodeTabSize)
                     or nameof(MarkdownConfiguration.FormattingPolicy) or nameof(MarkdownConfiguration.WriteFeatures)
                     or nameof(MarkdownConfiguration.EditorCodeBlockHeader) or nameof(MarkdownConfiguration.EmojiProvider)
                     or nameof(MarkdownConfiguration.ReadFeatures))
        {
            this.ResetLayout();
        }
    }

    private void ApplyFeatures(bool keepDialect)
    {
        this.FlushInput();
        if (this.IsViewerSurface)
        {
            return;
        }

        var current = this.Session.Document.Snapshot;
        this.Session.SetFeatures(
            keepDialect ? current.ReadFeatures : this.Configuration?.ReadFeatures ?? MarkdownFeatures.GitHub,
            this.Configuration?.WriteFeatures ?? MarkdownConfiguration.DefaultWriteFeatures,
            keepDialect ? current.EmojiProvider : this.Configuration?.EmojiProvider, this.ShowFrontMatter,
            this.Configuration?.FormattingPolicy, keepDialect ? current.Registry : this.Configuration?.Registry);
        this.PositionImageAdorner();
        this.NotifyFormattingChanged();
    }

    /// <summary>Loads a document and resets selection and undo history, even if the source matches the previous document.</summary>
    /// <param name="source">Complete Markdown to parse using the current configuration.</param>
    /// <exception cref="ArgumentNullException"><paramref name="source"/> is null.</exception>
    public void LoadSource(string source)
    {
        ArgumentNullException.ThrowIfNull(source);
        this.CloseSourceSurface();
        this.ResetInput();
        var dialect = this.Configuration?.ReadFeatures ?? MarkdownFeatures.GitHub;
        this.Session.Load(MarkdownDocumentSnapshot.Parse(source, dialect, this.Configuration?.EmojiProvider, this.Configuration?.Registry));
    }

    /// <summary>Replaces the Markdown source as one undoable edit.</summary>
    /// <param name="source">Complete replacement Markdown in the current document dialect. A read-only editor ignores the edit.</param>
    /// <exception cref="ArgumentNullException"><paramref name="source"/> is null.</exception>
    public void ReplaceSource(string source)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (this.IsReadOnly)
        {
            return;
        }

        this.FlushInput();
        this.Session.ReplaceSource(source);
    }

    /// <summary>Inserts an initial YAML mapping as one edit. Returns false if unavailable, invalid, or already present.</summary>
    /// <param name="yaml">YAML mapping without the surrounding Markdown delimiters.</param>
    /// <returns>True if a new metadata block was inserted.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="yaml"/> is null.</exception>
    public bool InsertFrontMatter(string yaml = "title: ")
    {
        ArgumentNullException.ThrowIfNull(yaml);
        if (this.IsReadOnly)
        {
            return false;
        }

        this.FlushInput();
        if (!this.Session.InsertFrontMatter(yaml))
        {
            return false;
        }

        if (this.IsLoaded)
        {
            this.FocusDocument();
        }

        return true;
    }

    /// <summary>Opens the link editor for the current selection.</summary>
    /// <returns>A task that completes when the dialog closes, or immediately if editing is unavailable.</returns>
    public Task EditLinkAsync()
    {
        return this.EditElementAsync(MarkdownElementKind.Link);
    }

    /// <summary>Opens the image editor for the current selection.</summary>
    /// <returns>A task that completes when the dialog closes, or immediately if editing is unavailable.</returns>
    public Task EditImageAsync()
    {
        return this.EditElementAsync(MarkdownElementKind.Image);
    }

    /// <summary>Inserts a two-column table after the current block and selects its first header.</summary>
    /// <remarks>An unfinished code fence stays intact, with the new table immediately before it.</remarks>
    /// <returns>True if the table was inserted.</returns>
    public bool InsertTable()
    {
        return this.InsertTable(2, 2);
    }

    /// <summary>Inserts a table with the given columns and rows (header row included) after the current block.</summary>
    /// <param name="columns">Column count, 1 to 64.</param>
    /// <param name="rows">Row count including the header row, 1 to 1000.</param>
    /// <exception cref="ArgumentOutOfRangeException">The column count is outside 1 to 64 or the row count is outside 1 to 1000.</exception>
    /// <returns>True if the table was inserted.</returns>
    public bool InsertTable(int columns, int rows)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(columns, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(columns, 64);
        ArgumentOutOfRangeException.ThrowIfLessThan(rows, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(rows, 1000);
        if (this.IsReadOnly)
        {
            return false;
        }

        this.FlushInput();
        if (!this.Session.InsertTable(columns, rows))
        {
            return false;
        }

        this.FocusDocument();
        return true;
    }

    private async Task EditElementAsync(MarkdownElementKind kind)
    {
        if (this.IsReadOnly || this._elementDialogOpen || this.XamlRoot is null)
        {
            return;
        }

        this.FlushInput();
        var doc = this.Session.Document;
        var selection = this.Session.Selection;
        if (doc.PartAt(selection.Start).Block?.Syntax is Markdig.Extensions.Yaml.YamlFrontMatterBlock)
        {
            return;
        }

        var target = MarkdownElementEdit.ForCanvas(kind, this.Session);
        this._elementDialogOpen = true;
        try
        {
            if (await MarkdownElementDialog.ShowAsync(this, this.DocumentUri, kind, target) is { } source
                && this.IsLoaded
                && !this.IsReadOnly
                && doc == this.Session.Document
                && selection == this.Session.Selection)
            {
                this.Session.ApplyElement(target, source);
            }
        }
        finally
        {
            this._elementDialogOpen = false;
            if (this.IsLoaded)
            {
                this.FocusDocument();
            }
        }
    }

    /// <summary>Moves the caret to a heading in the current document outline.</summary>
    /// <param name="heading">A heading from the current document outline.</param>
    /// <returns>True if the heading belongs to the current revision and the caret was moved.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="heading"/> is null.</exception>
    public bool ScrollToHeading(MarkdownHeading heading)
    {
        ArgumentNullException.ThrowIfNull(heading);
        if (heading.Document != this.Document)
        {
            return false;
        }

        this.NavigateToSource(heading.SourceStart);
        return true;
    }

    /// <summary>Reveals a section or named anchor and moves the caret to its source position.</summary>
    /// <param name="fragment">A heading identifier or named HTML anchor, with or without a leading #.</param>
    /// <returns>True if the target was found in this revision.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="fragment"/> is null.</exception>
    public bool NavigateToFragment(string fragment)
    {
        if (!this.Document.TryResolveFragment(fragment, out var offset))
        {
            return false;
        }

        this.NavigateToSource(offset);
        return true;
    }

    private void NavigateToSource(int offset)
    {
        this.FlushInput();
        this.Session.RevealDisclosures(offset);
        var position = this.Session.Document.NavigationPosition(offset);
        this.Session.Select(position, position);
        this.Reveal(position, alignToTop: true);
    }

    /// <summary>Moves keyboard focus into the document at its current selection.</summary>
    /// <returns>True if the input surface received keyboard focus.</returns>
    public bool FocusDocument()
    {
        this._returnFocusAfterMenu |= this._openMenus.Count > 0;
        return this._input.Focus(FocusState.Programmatic);
    }

    /// <summary>Places the caret at the corresponding position in the formatted document.</summary>
    /// <param name="offset">Zero-based UTF-16 source offset. Values outside the document are clamped to its bounds.</param>
    /// <returns>True if the selection changed or a containing section was revealed.</returns>
    public bool SetCaretFromSourceOffset(int offset)
    {
        this.FlushInput();
        var previous = this.Session.Document;
        this.Session.RevealDisclosures(offset);
        var at = this.Session.Document.PositionAtSource(Math.Clamp(offset, 0, this.Text.Length));
        var changed = this.Session.Select(at, at);
        this.Reveal(at);
        return changed || this.Session.Document != previous;
    }

    /// <summary>Undoes one document editing operation.</summary>
    /// <returns>True if an edit was undone.</returns>
    public bool Undo()
    {
        return this.ApplyHistory(redo: false);
    }

    /// <summary>Redoes one document editing operation.</summary>
    /// <returns>True if an edit was reapplied.</returns>
    public bool Redo()
    {
        return this.ApplyHistory(redo: true);
    }

    private bool ApplyHistory(bool redo)
    {
        if (this.IsReadOnly)
        {
            return false;
        }

        this.FlushInput();
        return this.Session.Undo(redo);
    }

    /// <summary>Toggles bold on the selection or for subsequent typing at the caret.</summary>
    /// <returns>True if the selection or typing format changed.</returns>
    public bool ToggleBold()
    {
        return this.ToggleStyle(MarkdownStyle.Bold);
    }

    /// <summary>Toggles italic on the selection or for subsequent typing at the caret.</summary>
    /// <returns>True if the selection or typing format changed.</returns>
    public bool ToggleItalic()
    {
        return this.ToggleStyle(MarkdownStyle.Italic);
    }

    private void ReadSource()
    {
        if (this.Text != this._committed.Text)
        {
            this.LoadSource(this.Text);
        }
    }

    private void ReadDocument()
    {
        if (this.Document == this.Session.Document.Snapshot)
        {
            return;
        }

        this.CloseSourceSurface();
        this.ResetInput();
        this.Session.Load(this.Document);
    }

    private void SetReadOnly(bool value)
    {
        this.FlushInput(value);
        this._input.IsReadOnly = value;
        if (this._sourceSurface is not null)
        {
            this._sourceSurface.IsReadOnly = value;
        }

        this._findBar?.SetReadOnly(value);
        if (value)
        {
            this.DismissHandles();
        }

        this.Session.SetEditable(!value);
        this.RefreshHandles(true);
        this.PositionImageAdorner();
        this.RefreshPointerCursor();
        this._canvas?.Invalidate();
    }

    private void OpenCanvas()
    {
        if (this._canvas is not null || this._documentPresenter is null)
        {
            return;
        }

        var canvas = new CanvasControl { IsHitTestVisible = false };
        this._canvas = canvas;
        this._highContrast = this._accessibilitySettings.HighContrast;
        this._themeColors.ColorValuesChanged += this.CheckContrast;
        AutomationProperties.SetAccessibilityView(canvas, AccessibilityView.Raw);
        canvas.CreateResources += (_, _) =>
        {
            if (this._canvas == canvas)
            {
                this.ResetGraphics();
            }
        };
        canvas.Draw += (_, e) =>
        {
            if (this._canvas != canvas || this._sourceSurface is not null || this._repairPending)
            {
                return;
            }

            try
            {
                this.ArrangeDocument();
                if (this._repairPending)
                {
                    return;
                }

                if (this._arranged != this.Session.Document)
                {
                    canvas.Invalidate();
                    return;
                }

                this._layout?.Draw(
                    e.DrawingSession, this.Session.Document, this.Session.Selection, this.ScrollOffset, canvas.ActualHeight,
                    this._input.FocusState != FocusState.Unfocused && this._caret, this._trailing,
                    this._input.FocusState != FocusState.Unfocused && !this.IsReadOnly, this.Bitmap);
                if (this._selectionDrop is { } drop && this._dragDocument == this.Session.Document && this._layout is { } layout)
                {
                    var rect = layout.Caret(this.Session.Document, drop.Position, drop.Trailing);
                    rect.Y -= this.ScrollOffset;
                    rect.Width = 3;
                    e.DrawingSession.FillRectangle(rect, layout.Ink.Link);
                }

                // A pointed grip or breadcrumb level outlines its block; an open breadcrumb outlines the grip's block.
                var grip = this._heldHandle ?? this._pointedGrip;
                var group = this._pressedBlock
                            ?? (grip is { Visibility: Visibility.Visible } ? grip.Block : null)
                            ?? (this.CrumbsShown && this._blockHandle.Visibility == Visibility.Visible ? this._blockHandle.Block : null)
                            ?? this.Session.SelectedBlock;
                if (group is not null && group.Document == this._arranged && this._layout is { } arranged)
                {
                    var bounds = arranged.BlockHighlightBounds(group);
                    bounds.Y -= this.ScrollOffset;
                    e.DrawingSession.DrawRoundedRectangle(bounds, 3, 3, arranged.Ink.Link, 1);
                }

                if (this._handleDropMark is { } mark && this._layout is not null)
                {
                    if (this._dropParent is { } parent && parent.Document == this._arranged && parent != this._movingBlock?.Parent)
                    {
                        var target = this._layout.BlockBounds(parent);
                        target.Y -= this.ScrollOffset;
                        e.DrawingSession.DrawRoundedRectangle(target, 3, 3, this._layout.Ink.Link, 1);
                    }

                    mark.Y -= this.ScrollOffset;
                    e.DrawingSession.FillRectangle(mark, this._layout.Ink.Link);
                }

                if (this._insertMark is { } insert && this._layout is not null && this._heldHandle is null)
                {
                    insert.Y -= this.ScrollOffset;
                    e.DrawingSession.FillRectangle(insert, this._layout.Ink.Link);
                }

                if (this._layout is not null)
                {
                    this._layout.ActivePart = null;
                }
            }
            catch (Exception error) when (MarkdownRecoveryLog.CanRecover(error))
            {
                this.RecoverSurface(MarkdownFailureStage.Rendering, error);
            }
        };
        this.DocumentSurface.Children.Insert(0, canvas);
    }

    private void CheckContrast(UISettings sender, object args)
    {
        if (!this._contrastQueue.HasThreadAccess)
        {
            this._contrastQueue.TryEnqueue(() => this.CheckContrast(sender, args));
            return;
        }

        if (this._canvas is null)
        {
            return;
        }

        var high = this._accessibilitySettings.HighContrast;
        if (this._highContrast == high)
        {
            return;
        }

        this._highContrast = high;
        this.ResetGraphics();
    }

    private void CloseCanvas()
    {
        this._hoverViewport = null;
        this._mouseViewport = null;
        this.CancelSelectionGesture();
        this._heldHandle?.Cancel();
        this._openHandle?.Flyout.Hide();
        this.FlushInput();
        this._blink.Stop();
        var canvas = this._canvas;
        this._canvas = null;
        this._themeColors.ColorValuesChanged -= this.CheckContrast;
        this.ResetGraphics();
        if (canvas is not null)
        {
            this.DocumentSurface.Children.Remove(canvas);
            canvas.RemoveFromVisualTree();
        }
    }

    private void ResetGraphics()
    {
        foreach (var entry in this._images.Values)
        {
            entry.Release();
        }

        this._images.Clear();
        this.ResetLayout();
    }

    private void ResetLayout()
    {
        this._codeLanguagePicker?.Hide();
        this._layout?.Dispose();
        this.ClearPreviews();
        this._resizedPictures.Clear();
        this._layout = null;
        this._arranged = null;
        this.PositionCodeHeaders();
        this.PositionAlertTitles();
        this.PositionImageFallbacks();
        this.PositionImageAdorner();
        this.RefreshHandles(true);
        this.RefreshPointerCursor();
        this._canvas?.Invalidate();
    }

    private void ArrangeDocument((CanvasParagraph Part, double Top)? destination = null, bool changeScrollOffset = true)
    {
        if (this._sourceSurface is not null || this._repairPending)
        {
            return;
        }

        try
        {
            this.ArrangeCore(destination, changeScrollOffset);
            if (this._layout is not null)
            {
                this._layout.ActivePart = null;
            }
        }
        catch (Exception error) when (MarkdownRecoveryLog.CanRecover(error))
        {
            this.RecoverSurface(MarkdownFailureStage.Layout, error);
        }
    }

    private void ArrangeCore((CanvasParagraph Part, double Top)? destination, bool changeScrollOffset)
    {
        if (this._canvas is not { ReadyToDraw: true } canvas || canvas.ActualWidth < 1 || canvas.ActualHeight < 1)
        {
            return;
        }

        this._layout ??= new(
            canvas.Device, this.ColorsForTheme(), this.BlockMetrics(), this.FontSize, this.FontFamily?.Source ?? "Segoe UI",
            this.MeasureImage, this.CodeHeaderOptions, this.CodeTabSize, this.Configuration, this.CodeColor, this.CanPickCodeLanguage)
        {
            Recovery = this.Recovery
        };
        var picturesResized = this._resizedPictures.Count != 0;
        if (picturesResized)
        {
            this._layout.InvalidatePictures(this._resizedPictures);
            this._resizedPictures.Clear();
        }

        var width = this._scroll.ViewportWidth > 0 ? Math.Min(canvas.ActualWidth, this._scroll.ViewportWidth) : canvas.ActualWidth;
        if (destination is null
            && !picturesResized
            && !this._previewMeasureDirty
            && this._arranged == this.Session.Document
            && Math.Abs(this._width - width) < .1
            && (!this.IsViewerSurface || this._layout.HasMeasuredWidth(this._viewerMeasureWidth))
            && this._layout.Covers(this.ScrollOffset, canvas.ActualHeight))
        {
            this._extent.Height = Math.Max(this._layout.Height, canvas.ActualHeight);
            return;
        }

        var top = this.ScrollOffset;
        var anchor = destination?.Part;
        var keepAnchor = this._viewerScrollHost is null
            ? picturesResized || this._arranged?.UseViewport == true || this._viewerThreshold > 0
            : this._viewerVisibleInParent && (picturesResized || this._previewMeasureDirty);
        if (anchor is null
            && this._arranged == this.Session.Document
            && top > 0
            && keepAnchor)
        {
            anchor = this._layout.HoverAt(new(40, top + 1), includeBlockGaps: true);
        }

        var within = anchor is null ? 0 : (destination?.Top ?? top) - this._layout.Bounds(anchor).Top;
        this._width = width;
        var doc = this.Session.Document;
        var layout = this._layout;
        if (this.IsViewerSurface)
        {
            doc.ConfigureViewerBlocks(this._viewerBlockRenderer is not null);
        }

        var caret = doc.PartAt(this.Session.Selection.Active);
        var adjusted = destination is { } target ? Math.Clamp(target.Top, 0, Math.Max(0, layout.Height - canvas.ActualHeight)) : top;
        // A new measurement can move the window to a different set of previews.
        for (var pass = 0;; pass++)
        {
            this.Recovery.Probe?.Invoke("LayoutDocument", null);
            layout.Arrange(
                doc, width, adjusted, canvas.ActualHeight, caret, viewer: this.IsViewerSurface,
                forceViewport: this._viewerThreshold > 0 && doc.Source.Length >= this._viewerThreshold,
                measureWidth: this.IsViewerSurface && this._viewerMeasureWidth > 0 ? this._viewerMeasureWidth : null);
            layout.ActivePart = null;
            if (anchor is not null)
            {
                adjusted = Math.Clamp(layout.Bounds(anchor).Top + within, 0, Math.Max(0, layout.Height - canvas.ActualHeight));
            }

            var changed = this.PositionPreviews(layout, doc);
            if (this._layout != layout || this.Session.Document != doc)
            {
                return;
            }

            this._previewMeasureDirty = changed || !layout.Covers(adjusted, canvas.ActualHeight);
            if (!this._previewMeasureDirty)
            {
                break;
            }

            if (pass >= 3)
            {
                canvas.Invalidate();
                break;
            }
        }

        this._arranged = doc;
        if (this.IsViewerSurface && (this.ViewerContentSize.Width != layout.DesiredWidth
                                     || Math.Abs(this.ViewerContentSize.Height - layout.Height) >= .5))
        {
            this.ViewerContentSize = new(layout.DesiredWidth, layout.Height);
            this.ViewerContentSizeChanged?.Invoke();
        }

        this._extent.Height = Math.Max(layout.Height, canvas.ActualHeight);
        if (changeScrollOffset && Math.Abs(adjusted - top) > 1)
        {
            if (adjusted > this._scroll.ScrollableHeight)
            {
                this._scroll.UpdateLayout();
                if (this._layout != layout || this.Session.Document != doc)
                {
                    return;
                }
            }

            this.ChangeScrollOffset(adjusted);
        }

        if (this._pendingReveal is { } pending)
        {
            this._pendingReveal = null;
            if (pending.Document == doc)
            {
                this.Reveal(pending.Position, pending.AlignTop);
            }
        }

        this.PositionCodeHeaders();
        this.PositionAlertTitles();
        this.PositionDisclosureButtons();
        this.PositionImageFallbacks();
        this.PositionInput();
        this.PositionImageAdorner();
        this.RefreshHandles(true);
        this.RefreshPointerCursor();
    }

    private void PositionCodeHeaders()
    {
        var rows = this._layout?.CodeHeaders;
        var count = rows?.Count ?? 0;
        while (this.CodeHeaders.Count > count)
        {
            this._extent.Children.Remove(this.CodeHeaders[^1]);
            this.CodeHeaders.RemoveAt(this.CodeHeaders.Count - 1);
        }

        for (var i = 0; i < count; i++)
        {
            var (part, bounds) = rows![i];
            if (i == this.CodeHeaders.Count)
            {
                var added = new MarkdownCodeBlockHeader();
                added.LanguageButton.Click += (_, _) =>
                {
                    if (added.Target is { } target)
                    {
                        this.ShowCodeLanguage(target, added.LanguageButton);
                    }
                };
                this.CodeHeaders.Add(added);
                this._extent.Children.Add(added);
            }

            var header = this.CodeHeaders[i];
            var options = this.CodeHeaderOptions;
            var editable = this.CanPickCodeLanguage(part);
            if (header.Target != part && this._codeLanguagePicker?.Target == header.LanguageButton)
            {
                this._codeLanguagePicker.Hide();
            }

            header.Target = editable ? part : null;
            header.LanguageButton.IsTabStop = !this.IsCompact;
            header.Update(
                options, part.FenceInfo, options.HasFlag(MarkdownCodeBlockHeaderOptions.CopyButton) ? part.CodeBody : "", this.FontSize,
                this.Configuration, editable, this.Recovery);
            header.Width = bounds.Width;
            header.Height = bounds.Height;
            Canvas.SetLeft(header, bounds.X);
            Canvas.SetTop(header, bounds.Y);
        }
    }

    private object? RenderValue(string key)
    {
        var theme = this._highContrast ? "HighContrast" : this.ActualTheme.ToString();
        return MarkdownConfiguration.FindResource(this.RenderResources, key, theme)
               ?? MarkdownConfiguration.FindResource(this.Configuration?.Theme, key, theme);
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(FontFamily))]
    private CanvasBlockMetrics BlockMetrics()
    {
        float Metric(string key, float fallback)
        {
            return this.RenderValue(key) is double n && double.IsFinite(n) && n >= 0 ? (float)n : fallback;
        }

        var paragraphGap = Metric("ParagraphSpacing", this.IsCompact ? 4 : 16);
        var scales = new float[7];
        scales[0] = 1;
        for (var level = 1; level < scales.Length; level++)
        {
            scales[level] = MarkdownSyntax.HeadingScale(level, this.RenderValue($"Heading{level}Scale"));
        }

        return
            new(
                paragraphGap, Metric("HeadingSpacing", this.IsCompact ? 8 : 24), Metric("ListItemSpacing", this.IsCompact ? 2 : 4),
                Metric("HeadingRuleThickness", 1), Metric("HeadingRulePaddingScale", .3f), Metric("QuoteInset", (float)this.FontSize),
                Metric("QuoteRailWidth", (float)this.FontSize / 4), Metric("AlertVerticalPadding", 8),
                Metric("AlertTitleSpacing", paragraphGap), Metric("AlertIconSize", (float)this.FontSize), Metric("AlertIconSpacing", 8),
                Metric("BodyLineHeight", 1.5f), this.IsCompact, scales, Math.Clamp(Metric("LineSpacingScale", 1), .5f, 4),
                this.MaxContentWidth is > 0 and var width ? width : double.PositiveInfinity)
            {
                ViewerPadding = this._viewerPadding,
                CodePadding = this.RenderValue("CodePadding") is Thickness codePadding ? codePadding : new(10),
                CellPadding = this.RenderValue("TableCellPadding") is Thickness cellPadding ? cellPadding : new(8, 7, 8, 7),
                CodeFont = (this.RenderValue("CodeFontFamily") as FontFamily)?.Source ?? "Consolas",
                HasBodyLineHeight = this.RenderValue("BodyLineHeight") is double,
                CodeScale = Metric("CodeFontScale", 1),
                CodeLineHeight = Metric("CodeLineHeight", 0),
                HeadingLineHeight = Metric("HeadingLineHeight", 0),
                CodeRadius = Metric("CodeCornerRadius", 6),
                TaskSize = Metric("TaskCheckBoxSize", Math.Min(16, (float)this.FontSize)),
                ListIndent = Metric("ListIndent", MarkdownCanvasLayout.NestingIndent),
                RuleHeight = Metric("ThematicBreakThickness", 2),
                InlineImageSize = Metric("InlineImageMaxSize", (float)MarkdownMedia.InlineImageSize),
                CellImageSize = Metric("TableImageMaxSize", (float)MarkdownMedia.CellImageSize),
            };
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(SolidColorBrush))]
    private Color? CodeColor(MarkdownCodeStyle style)
    {
        if (this._highContrast)
        {
            return null;
        }

        return this.RenderValue(style.ResourceKey) is SolidColorBrush brush ? brush.Color :
            this.ActualTheme == ElementTheme.Dark ? style.Dark : style.Light;
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(SolidColorBrush))]
    private CanvasInk ColorsForTheme()
    {
        var dark = this.ActualTheme == ElementTheme.Dark;

        [WinRT.DynamicWindowsRuntimeCast(typeof(SolidColorBrush))]
        Color Brush(string key, Color fallback)
        {
            return this.Resources.TryGetValue(key, out var brush) && brush is SolidColorBrush local ? local.Color :
                Application.Current.Resources.TryGetValue(key, out brush) && brush is SolidColorBrush global ? global.Color : fallback;
        }

        var high = this._highContrast;

        [WinRT.DynamicWindowsRuntimeCast(typeof(SolidColorBrush))]
        Color Paint(string key, Color fallback)
        {
            if (this.RenderValue(key) is not SolidColorBrush brush)
            {
                return fallback;
            }

            var color = brush.Color;
            color.A = (byte)Math.Round(color.A * brush.Opacity);
            return color;
        }

        var normal = Paint(
            "BodyForeground", this.Foreground is SolidColorBrush foreground ? foreground.Color : dark ? Colors.White : Colors.Black);
        var link = Paint(
            "LinkForeground",
            high ? Brush("SystemControlHyperlinkTextBrush", normal) :
            dark ? Color.FromArgb(255, 68, 147, 248) : Color.FromArgb(255, 9, 105, 218));
        var alerts = new Dictionary<string, Color>(StringComparer.OrdinalIgnoreCase)
        {
            ["note"] = Paint("NoteForeground", link),
            ["tip"]
                = Paint("TipForeground", high ? normal : dark ? Color.FromArgb(255, 63, 185, 80) : Color.FromArgb(255, 26, 127, 55)),
            ["warning"]
                = Paint(
                    "WarningForeground", high ? normal : dark ? Color.FromArgb(255, 210, 153, 34) : Color.FromArgb(255, 154, 103, 0)),
            ["important"]
                = Paint(
                    "ImportantForeground",
                    high ? normal : dark ? Color.FromArgb(255, 171, 125, 248) : Color.FromArgb(255, 130, 80, 223)),
            ["caution"] = Paint(
                "CautionForeground", high ? normal : dark ? Color.FromArgb(255, 248, 81, 73) : Color.FromArgb(255, 207, 34, 46)),
        };
        var stroke = high ? normal : dark ? Color.FromArgb(255, 85, 88, 94) : Color.FromArgb(255, 194, 201, 209);
        var subtle = high ? Colors.Transparent : dark ? Color.FromArgb(255, 21, 27, 35) : Color.FromArgb(255, 246, 248, 250);
        var muted = high ? normal : dark ? Color.FromArgb(255, 145, 152, 161) : Color.FromArgb(255, 89, 99, 110);
        var task = Paint("TaskCheckedBackground", link);
        var mark = .2126 * task.R + .7152 * task.G + .0722 * task.B > 145 ? Colors.Black : Colors.White;
        return
            new(
                normal, link, stroke, Paint("CodeBlockBackground", subtle),
                Paint("SelectionBackground", Brush("TextBoxSelectionHighlightColorThemeBrush", Color.FromArgb(160, 57, 123, 185))),
                Paint("SelectionForeground", normal), high ? normal : Brush("TextFillColorSecondaryBrush", normal), alerts)
            {
                TableBorder = Paint("TableBorderBrush", stroke),
                TableBackground = Paint("TableAlternateRowBackground", subtle),
                InlineCodeBackground
                    = Paint(
                        "InlineCodeBackground",
                        high ? Colors.Transparent : dark ? Color.FromArgb(0x33, 0x65, 0x6c, 0x76) : Color.FromArgb(0x1f, 0x81, 0x8b, 0x98)),
                QuoteBorder = Paint("QuoteBorderBrush", stroke),
                QuoteForeground = Paint("QuoteForeground", muted),
                MutedHeading = Paint("MutedHeadingForeground", muted),
                TaskBackground = Paint("TaskBackground", Colors.Transparent),
                TaskChecked = task,
                TaskBorder = Paint("TaskBorderBrush", normal),
                TaskMark = Paint("TaskMarkForeground", mark),
                ThematicBreak = Paint("ThematicBreakBrush", stroke),
                HeadingRule = Paint(
                    "HeadingRuleBrush", high ? normal : dark ? Color.FromArgb(255, 61, 68, 77) : Color.FromArgb(255, 209, 217, 224)),
                ContainerOutline = Paint("ContainerOutlineBrush", high ? normal : Color.FromArgb(110, normal.R, normal.G, normal.B)),
            };
    }

    private Size MeasureImage(MarkdownImageSource image, double width, double thumbnail, MarkdownImagePlacement placement)
    {
        var entry = this._images.GetValueOrDefault(image);
        return image.Measure(
            entry?.NaturalSize, width, thumbnail, placement, this.Configuration?.MeasureImage, entry?.Unavailable == true, this.Recovery);
    }

    internal CanvasBitmap? LoadedImage(MarkdownImageSource image)
    {
        return this._images.GetValueOrDefault(image)?.Bitmap;
    }

    private CanvasBitmap? Bitmap(MarkdownImageSource image)
    {
        var address = image.AddressFor(this.ActualTheme);
        if (this._images.TryGetValue(image, out var entry))
        {
            if (entry.Address == address)
            {
                return entry.Bitmap;
            }

            entry.Loading?.Cancel();
            if (entry.Unavailable)
            {
                entry.Unavailable = false;
                this.InvalidateImage(image, entry, true);
            }
        }
        else
        {
            this._images.Add(image, entry = new());
        }

        entry.VectorDocument = null;
        entry.Address = address;
        entry.IsSvg = false;
        if (this._canvas is { } canvas)
        {
            _ = MarkdownMedia.StartOnUI(this.DispatcherQueue, () => this.LoadBitmap(canvas.Device, image, entry, address));
        }

        return entry.Bitmap;
    }

    private async Task LoadBitmap(CanvasDevice device, MarkdownImageSource image, CanvasImage entry, string? address)
    {
        using var attempt = new CancellationTokenSource();
        entry.Loading = attempt;
        var token = attempt.Token;
        CanvasBitmap? bitmap = null;
        Size? intrinsic = null;
        try
        {
            var request = MarkdownMedia.ImageRequest(
                image, this.DocumentUri, address, this.Configuration, this.Recovery, this.ResourceOwnerId);
            using var stream = entry.VectorDocument is null
                ? await MarkdownMedia.OpenImageDataAsync(
                    request, this.Configuration?.OpenImageAsync, token, this.Recovery, this.Configuration?.ResourceTransfer)
                : null;
            token.ThrowIfCancellationRequested();
            if (stream is not null || entry.VectorDocument is not null)
            {
                if (entry.VectorDocument is not null || await MarkdownMedia.IsSvgAsync(stream!, token))
                {
                    token.ThrowIfCancellationRequested();
                    entry.IsSvg = true;
                    var box = this._layout?.Boxes.FirstOrDefault(b => b.Part.Runs.Any(r => r.Image == image));
                    var placement = box?.Part.ImagePlacement ?? MarkdownImagePlacement.Standalone;
                    var parsed = entry.VectorDocument ?? await MarkdownSvgDocument.ReadAsync(stream!, token);
                    token.ThrowIfCancellationRequested();
                    entry.VectorDocument = parsed;
                    var svg = await parsed.RenderAsync(
                        this.Configuration?.SvgRenderer, request, this.XamlRoot?.RasterizationScale ?? 1,
                        box?.Layout.RequestedSize.Width ?? this.ActualWidth, token, this.Configuration?.MeasureImage, placement,
                        placement == MarkdownImagePlacement.TableCell ? MarkdownMedia.CellImageSize : MarkdownMedia.InlineImageSize,
                        this.Recovery);
                    token.ThrowIfCancellationRequested();
                    intrinsic = svg.IntrinsicSize;
                    bitmap = svg.ToCanvasBitmap(device);
                }
                else
                {
                    await MarkdownContentLimits.ReadBitmapHeaderAsync(stream!, token);
                    bitmap = await CanvasBitmap.LoadAsync(device, stream!).AsTask(token);
                }
            }
        }
        catch (Exception error) when (MarkdownRecoveryLog.CanRecover(error))
        {
        }
        finally
        {
            if (ReferenceEquals(entry.Loading, attempt))
            {
                entry.Loading = null;
            }
        }

        if (token.IsCancellationRequested || this._images.GetValueOrDefault(image) != entry)
        {
            bitmap?.Dispose();
            return;
        }

        var size = bitmap is null ? (Size?)null : intrinsic ?? bitmap.Size;
        var unavailable = bitmap is null;
        var reflow = size != entry.NaturalSize || unavailable != entry.Unavailable;
        entry.Bitmap?.Dispose();
        entry.Bitmap = bitmap;
        entry.NaturalSize = size;
        entry.Unavailable = unavailable;
        this.InvalidateImage(image, entry, reflow);
    }

    private void InvalidateImage(MarkdownImageSource image, CanvasImage entry, bool reflow)
    {
        this.DispatcherQueue.TryEnqueue(() =>
        {
            if (this._images.GetValueOrDefault(image) != entry)
            {
                return;
            }

            if (reflow)
            {
                this._resizedPictures.Add(image);
            }

            this._canvas?.Invalidate();
        });
    }

    private void OnSelectionChanged(bool revealCaret = true)
    {
        this.OnSelectionChanged(revealCaret, this._formatting);
    }

    private void OnSelectionChanged(bool revealCaret, MarkdownFormattingState? previousFormatting)
    {
        this._mouseClick = null;
        if (this._pressedBlock is { } block && (block.Document != this.Session.Document || this.IsReadOnly || this.IsCompact)
            || this._selectionUnit is { } unit && unit.Document != this.Session.Document
            || this._dragDocument is not null
            && (this._dragDocument != this.Session.Document || this._dragSelection != this.Session.Selection))
        {
            this.CancelSelectionGesture();
            this._extent.ReleasePointerCaptures();
        }

        if (this._blockHandle.Visibility == Visibility.Visible)
        {
            this.RefreshHandles(true);
        }

        this._caret = true;
        this.NotifyFormattingChanged(previousFormatting);
        this.NotifySelectionChanged();
        if (this._input.FocusState != FocusState.Unfocused)
        {
            this._blink.Stop();
            this._blink.Start();
            if (revealCaret && !this._suppressCaretReveal)
            {
                this.Reveal(this.Session.Selection.Active);
            }
        }

        this.PositionInput();
        this.PositionImageAdorner();
        this.RefreshPointerCursor();
        this._canvas?.Invalidate();
        this.RaiseTextAutomation(false);
    }

    internal void Reveal(int position, bool? alignToTop = null)
    {
        if (alignToTop.HasValue && Math.Abs(this._extent.Height - this._scroll.ExtentHeight) > 1)
        {
            this._scroll.UpdateLayout();
        }

        if (this._layout is null || this._arranged != this.Session.Document)
        {
            if (this.IsViewerSurface && alignToTop is { } align)
            {
                this._pendingReveal = (this.Session.Document, position, align);
            }

            return;
        }

        this._pendingReveal = null;
        var rect = this._layout.Caret(this.Session.Document, position, alignToTop is null ? this._trailing : !alignToTop.Value);
        var top = this.ScrollOffset;
        var height = this._scroll.ViewportHeight;
        if (this._viewerScrollHost is not null)
        {
            if (alignToTop.HasValue || !this._viewerVisibleInParent || rect.Top < top || rect.Bottom > top + height)
            {
                var layout = this._layout;
                if (this.RealizeScrollTarget(layout, this._arranged.PartAt(position), rect.Top, rect.Height))
                {
                    rect = layout.Caret(this.Session.Document, position, alignToTop is null ? this._trailing : !alignToTop.Value);
                    this.BringDocumentRectIntoView(rect, alignToTop switch { true => 0, false => 1, null => double.NaN }, alignToTop.HasValue);
                }
            }

            return;
        }

        double offset;
        if (alignToTop == true)
        {
            offset = Math.Max(0, rect.Top - (this.IsViewerSurface ? 0 : 6));
        }
        else if (alignToTop is null && rect.Top < top + 2)
        {
            offset = Math.Max(0, rect.Top - 6);
        }
        else if (alignToTop == false || rect.Bottom > top + height - 2)
        {
            offset = rect.Bottom + 6 - height;
        }
        else
        {
            return;
        }

        if (!this._layout.Covers(offset, height))
        {
            // Keep the requested block as the anchor even when its estimated position exceeds the scroll extent.
            this.ArrangeDocument((this._arranged.PartAt(position), offset));
        }
        else
        {
            this.ChangeScrollOffset(offset);
        }
    }

    private void PositionInput()
    {
        if (this._layout is null || this._arranged != this.Session.Document)
        {
            return;
        }

        var rect = this._layout.Caret(this.Session.Document, this.Session.Selection.Active, this._trailing);
        Canvas.SetLeft(this._input, rect.X);
        Canvas.SetTop(this._input, rect.Y - this.ScrollOffset);
        this._input.Height = Math.Max(1, rect.Height);
    }

    private sealed class CanvasImage
    {
        internal string? Address;
        internal CancellationTokenSource? Loading;
        internal CanvasBitmap? Bitmap;
        internal Size? NaturalSize;
        internal bool Unavailable;
        internal bool IsSvg;
        internal MarkdownSvgDocument? VectorDocument;

        internal void Release()
        {
            this.Loading?.Cancel();
            this.Bitmap?.Dispose();
        }
    }
}
