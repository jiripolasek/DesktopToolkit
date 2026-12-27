// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.ComponentModel;
using Markdig.Syntax;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.UI;
using Microsoft.Graphics.Canvas.UI.Xaml;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using Windows.Graphics.Imaging;
using Windows.UI;
using Windows.UI.Text;
using Windows.UI.ViewManagement;
using FontWeights = Microsoft.UI.Text.FontWeights;

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>A Win2D surface for direct editing and reading of a Markdown document.</summary>
[TemplatePart(Name = "PART_FieldChrome", Type = typeof(Border))]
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

    /// <summary>Identifies the WrapCodeLines dependency property.</summary>
    public static readonly DependencyProperty WrapCodeLinesProperty = DependencyProperty.Register(
        nameof(WrapCodeLines), typeof(bool), typeof(MarkdownEditor),
        new PropertyMetadata(true, (o, _) => ((MarkdownEditor)o).ChangeCodeDisplay()));

    /// <summary>Identifies the ShowCodeLineNumbers dependency property.</summary>
    public static readonly DependencyProperty ShowCodeLineNumbersProperty = DependencyProperty.Register(
        nameof(ShowCodeLineNumbers), typeof(bool), typeof(MarkdownEditor),
        new PropertyMetadata(false, (o, _) => ((MarkdownEditor)o).ChangeCodeDisplay()));

    /// <summary>Identifies the CanToggleCodeLineNumbers dependency property.</summary>
    public static readonly DependencyProperty CanToggleCodeLineNumbersProperty = DependencyProperty.Register(
        nameof(CanToggleCodeLineNumbers), typeof(bool), typeof(MarkdownEditor),
        new PropertyMetadata(true, (o, _) => ((MarkdownEditor)o).PositionCodeHeaders()));

    /// <summary>Identifies the RenderResources dependency property.</summary>
    public static readonly DependencyProperty RenderResourcesProperty = DependencyProperty.Register(
        nameof(RenderResources), typeof(ResourceDictionary), typeof(MarkdownEditor),
        new PropertyMetadata(null, (o, _) => ((MarkdownEditor)o).ResetLayout()));

    /// <summary>Identifies the <see cref="UseImageMetadataForLayout"/> dependency property.</summary>
    public static readonly DependencyProperty UseImageMetadataForLayoutProperty = DependencyProperty.Register(
        nameof(UseImageMetadataForLayout), typeof(bool), typeof(MarkdownEditor),
        new PropertyMetadata(false, (o, _) => ((MarkdownEditor)o).ResetLayout()));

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
    private readonly Dictionary<MarkdownImageSource, CanvasImage> _linkIconImages = [];
    private readonly HashSet<MarkdownImageSource> _resizedPictures = [];
    private readonly DispatcherTimer _blink = new() { Interval = TimeSpan.FromMilliseconds(530) };
    private readonly AccessibilitySettings _accessibilitySettings = new();
    private readonly UISettings _themeColors = new();

    private readonly Microsoft.UI.Dispatching.DispatcherQueue _contrastQueue
        = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();

    private int _viewerThreshold;
    private Thickness? _viewerPadding;
    private bool _viewerHasLocalFontSize;
    private float _bodyFontSize;
    private double _viewerMeasureWidth;
    private double _viewerWidthLimit = double.PositiveInfinity;
    private (MarkdownCanvasDocument Document, int Position, bool? AlignTop)? _pendingReveal;
    private CanvasControl? _canvas;
    private MarkdownCanvasLayout? _layout;
    private MarkdownCanvasLayout? _arrangingLayout;
    private bool _arranging;
    private MarkdownCanvasDocument? _arranged;
    private TaskCompletionSource? _imageLayoutReady;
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

    /// <summary>Gets or sets whether to reserve space for images using known dimensions. The default is false.</summary>
    /// <remarks>
    /// Uses <see cref="MarkdownConfiguration.GetImageMetadata"/> during layout until the actual dimensions are available.
    /// This does not enable preloading, change the Markdown source or request smaller images.
    /// </remarks>
    public bool UseImageMetadataForLayout
    {
        get => (bool)this.GetValue(UseImageMetadataForLayoutProperty);
        set => this.SetValue(UseImageMetadataForLayoutProperty, value);
    }

    /// <summary>Gets or sets the shared reading, authoring, and theme configuration.</summary>
    /// <remarks>
    /// Replacing the configuration keeps the current revision when its reading settings are equivalent.
    /// Changing reading flags, the emoji provider, inline tokens or block registrations reparses the same text.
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

    internal Action<bool>? ViewerLineNumbersChanged { get; set; }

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

    /// <summary>Gets or sets whether code blocks outside tables wrap long lines. The default is true.</summary>
    public bool WrapCodeLines { get => (bool)this.GetValue(WrapCodeLinesProperty); set => this.SetValue(WrapCodeLinesProperty, value); }

    /// <summary>Gets or sets whether to number lines in code blocks outside tables. The default is false.</summary>
    public bool ShowCodeLineNumbers
    {
        get => (bool)this.GetValue(ShowCodeLineNumbersProperty);
        set => this.SetValue(ShowCodeLineNumbersProperty, value);
    }

    /// <summary>Gets or sets whether users can toggle line numbers from code block headers. The default is true.</summary>
    public bool CanToggleCodeLineNumbers
    {
        get => (bool)this.GetValue(CanToggleCodeLineNumbersProperty);
        set => this.SetValue(CanToggleCodeLineNumbersProperty, value);
    }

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

    private bool HasImageViewport =>
        this._sourceSurface is null
        && (!this.IsViewerSurface || this.IsLoaded && !this._imagesHidden)
        && this._canvas is { ReadyToDraw: true, ActualWidth: >= 1, ActualHeight: >= 1 }
        && (this._viewerScrollHost is null || this._viewerVisibleInParent)
        && (this._viewerImageClip is null || this.ViewerImageViewport.Height >= 1);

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
            if (this._arranged is { } arranged && arranged.Snapshot.Registry != snapshot.Registry)
            {
                // New registrations can change the token appearance without changing its label.
                this.ResetLayout();
            }

            if (!this.Session.IsComposing && this._committed != snapshot)
            {
                this._committed = snapshot;
                this._imageScroll = default;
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

                if (this.HasViewerImageStates)
                {
                    var present = this.Session.Document.Parts.SelectMany(p => p.Runs).Select(r => r.Image ?? r.EmojiArtwork)
                        .OfType<MarkdownImageSource>().ToHashSet();
                    this.PruneViewerImageDemand(present);
                    foreach (var key in this._images.Keys.Where(key => !present.Contains(key)).ToArray())
                    {
                        this.RemoveImage(this._images, key);
                        if (this._committed != snapshot)
                        {
                            return;
                        }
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
            this.StopObservingImageVisibility();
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
            if (!this.IsLoaded)
            {
                this.StopObservingImageVisibility();
            }
        };
        ElementLifetime.OnDetached(
            this, () =>
            {
                this._mouseViewport = null;
                this.ObserveModifierKeys(null);
                this.HideInlineHint();
                this.SetHoveredLink(null);
                this._pointerOver = false;
                this._openMenus.Clear();
                this._returnFocusAfterMenu = false;
                this.ShowDocumentFocus(false);
                this.DispatcherQueue.TryEnqueue(() =>
                {
                    if (!ElementLifetime.IsConnected(this))
                    {
                        this.CloseCanvas();
                    }
                });
            });
        this.ActualThemeChanged += (_, _) =>
        {
            this.ResetLayout();
            if (this.IsViewerSurface && (this._viewerImages.Keys.Any(image => image.PictureSources != default)
                                         || this._images.Keys.Any(image => image.PictureSources != default)))
            {
                this.QueueImageAutomation();
                this.ViewerImageStatesChanged?.Invoke();
            }
        };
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
        RetryImages(this._images);
        foreach (var entry in this._images.Values)
        {
            entry.FailedUpgradePixels = null;
        }

        RetryImages(this._linkIconImages);
        foreach (var entry in this._linkIconImages.Values)
        {
            entry.FailedIconPixels = 0;
        }

        this.ResetLayout();

        void RetryImages(Dictionary<MarkdownImageSource, CanvasImage> images)
        {
            foreach (var image in images.Where(pair => pair.Value is { Unavailable: true, Loading: null }).Select(pair => pair.Key)
                         .ToArray())
            {
                this.RemoveImage(images, image);
            }
        }
    }

    internal void SetViewerFontSize(double size, bool isLocal)
    {
        if (this._viewerHasLocalFontSize != isLocal)
        {
            this._viewerHasLocalFontSize = isLocal;
            this.ResetLayout();
        }

        this.FontSize = size;
    }

    internal void SetViewerPadding(Thickness padding)
    {
        if (this._viewerPadding != padding)
        {
            this._viewerPadding = padding;
            this.ResetLayout();
        }
    }

    internal void SetViewerMeasureWidth(double width, double widthLimit)
    {
        this._viewerWidthLimit = widthLimit;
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

        if (property == nameof(MarkdownConfiguration.ViewerImageLoading))
        {
            if (this.IsViewerSurface)
            {
                this.TrimImageCache();
                this._viewerImageWindow = null;
                this._canvas?.Invalidate();
            }

            return;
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
            or nameof(MarkdownConfiguration.RepositoryRoot) or nameof(MarkdownConfiguration.ResolveResource)
            || this.IsViewerSurface && property == nameof(MarkdownConfiguration.GetImageMetadata))
        {
            this.ResetGraphics();
        }
        else if (property is nameof(MarkdownConfiguration.SvgRenderer) or nameof(MarkdownConfiguration.MeasureImage)
                 or nameof(MarkdownConfiguration.Theme))
        {
            if (this.IsViewerSurface && property == nameof(MarkdownConfiguration.MeasureImage))
            {
                foreach (var entry in this._images.Values)
                {
                    entry.SizeOverrides = null;
                }
            }

            foreach (var (image, entry) in this._images.Where(pair => pair.Value.IsSvg).ToArray())
            {
                if (this.IsViewerSurface)
                {
                    // Render again through the viewport queue, including after a renderer change.
                    var vector = entry.VectorDocument;
                    this.ReleaseImage(entry);
                    entry.Unavailable = false;
                    entry.TimedOut = false;
                    entry.VectorDocument = this._viewerImages.ContainsKey(image) ? vector : null;
                    this.QueueImageAutomation(image);
                    this.ViewerImageStatesChanged?.Invoke();
                }
                else
                {
                    this.RequestBitmap(image, entry);
                }
            }

            if (property == nameof(MarkdownConfiguration.SvgRenderer))
            {
                foreach (var entry in this._linkIconImages.Values.Where(entry => entry.IsSvg).ToArray())
                {
                    entry.RenderedIconPixels = 0;
                    entry.FailedIconPixels = 0;
                    entry.Unavailable = false;
                    var loading = entry.Loading;
                    entry.Loading = null;
                    this.CancelImageLoad(loading);
                }
            }

            this.ResetLayout();
        }
        else if (property is nameof(MarkdownConfiguration.LinkIcons) or nameof(MarkdownConfiguration.LinkIconPatterns)
                 or nameof(MarkdownConfiguration.InlineTokenStyle)
                 || property == nameof(MarkdownConfiguration.GetImageMetadata) && this.UseImageMetadataForLayout)
        {
            this.ResetLayout();
        }
        else if (property is nameof(MarkdownConfiguration.LinkStyle) or nameof(MarkdownConfiguration.LinkStylePatterns)
                 or nameof(MarkdownConfiguration.ShowLinkUnderlinesAtRest))
        {
            this._layout?.UpdateLinkStyles();
            this.RefreshPointerCursor();
            this._canvas?.Invalidate();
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
        this._layout?.ClearCodeOffsets();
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
        this._layout?.ClearCodeOffsets();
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
        canvas.CreateResources += this.OnCanvasCreateResources;
        canvas.SizeChanged += this.OnCanvasSizeChanged;
        canvas.Draw += this.OnCanvasDraw;
        this.DocumentSurface.Children.Insert(0, canvas);
    }

    private void OnCanvasCreateResources(CanvasControl canvas, CanvasCreateResourcesEventArgs args)
    {
        if (this._canvas == canvas)
        {
            this.ResetGraphics();
        }
    }

    private void OnCanvasSizeChanged(object sender, SizeChangedEventArgs args)
    {
        if (ReferenceEquals(this._canvas, sender) && (args.NewSize.Width < 1 || args.NewSize.Height < 1))
        {
            this.ClearLinkIconImages();
            this.CancelViewerImages();
        }
    }

    private void OnCanvasDraw(CanvasControl canvas, CanvasDrawEventArgs e)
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

            if (this.IsViewerSurface)
            {
                this.QueueViewerImages();
            }

            this._layout?.Draw(
                e.DrawingSession, this.Session.Document, this.Session.Selection, this.ScrollOffset, canvas.ActualHeight,
                this._input.FocusState != FocusState.Unfocused && this._caret, this._trailing,
                this._input.FocusState != FocusState.Unfocused && !this.IsReadOnly, this.IsViewerSurface ? this.LoadedImage : this.Bitmap,
                this.LinkIconBitmap, this.HoveredLink);
            if (this._selectionDrop is { } drop && this._dragDocument == this.Session.Document && this._layout is { } layout)
            {
                var rect = layout.VisibleCaret(this.Session.Document, drop.Position, drop.Trailing);
                if (rect.Width > 0)
                {
                    rect.Y -= this.ScrollOffset;
                    rect.Width = 3;
                    e.DrawingSession.FillRectangle(rect, layout.Ink.Link);
                }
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

        this._highContrast = this._accessibilitySettings.HighContrast;
        this.ResetGraphics();
    }

    private void CloseCanvas()
    {
        this._hoverViewport = null;
        this._mouseViewport = null;
        this.HideInlineHint();
        this.HoveredLink = null;
        this.ObserveModifierKeys(null);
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
            canvas.CreateResources -= this.OnCanvasCreateResources;
            canvas.SizeChanged -= this.OnCanvasSizeChanged;
            canvas.Draw -= this.OnCanvasDraw;
            this.DocumentSurface.Children.Remove(canvas);
            canvas.RemoveFromVisualTree();
        }
    }

    private void ResetGraphics()
    {
        this._imageLayoutReady = null;
        this.ScheduleImageUpgrades(null);
        this._previousPreloadRange = null;
        if (this.HasViewerImageStates)
        {
            this._viewerImages = [];
            this.QueueImageAutomation();
            this.ViewerImageStatesChanged?.Invoke();
        }

        this.ClearImages(this._images);
        this.ClearLinkIconImages();
        this.ResetLayout();
    }

    private void ResetLayout()
    {
        this._codeLanguagePicker?.Hide();
        var oldLayout = this._layout;
        this._layout = null;
        this._viewerImageWindow = null;
        this._arranged = null;
        if (oldLayout != this._arrangingLayout)
        {
            oldLayout?.Dispose();
        }

        this.ClearPreviews();
        this._resizedPictures.Clear();
        this.PositionCodeHeaders();
        this.PositionAlertTitles();
        this.PositionImageFallbacks();
        this.PositionImageAdorner();
        this.RefreshHandles(true);
        this.RefreshPointerCursor();
        this._canvas?.Invalidate();
    }

    private void ArrangeDocument(ScrollDestination? destination = null, bool changeScrollOffset = true)
    {
        if (this._sourceSurface is not null || this._repairPending)
        {
            return;
        }

        if (this._arranging)
        {
            this._canvas?.Invalidate();
            return;
        }

        this._arranging = true;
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
        finally
        {
            this._arranging = false;
            if (this._arranged == this.Session.Document && this._layout is not null && this._imageLayoutReady is { } ready)
            {
                this._imageLayoutReady = null;
                ready.TrySetResult();
            }
        }

        if (this._arranged == this.Session.Document && this._pendingReveal is { } pending)
        {
            this._pendingReveal = null;
            if (pending.Document == this._arranged)
            {
                this.Reveal(pending.Position, pending.AlignTop);
            }
        }
    }

    private void ArrangeCore(ScrollDestination? destination, bool changeScrollOffset)
    {
        if (this._canvas is not { ReadyToDraw: true } canvas || canvas.ActualWidth < 1 || canvas.ActualHeight < 1)
        {
            return;
        }

        if (this._layout is null)
        {
            this.ResolveImageTemplates();
            this._bodyFontSize = this.ResolveBodyFontSize();
            this._layout = new(
                canvas.Device, this.ColorsForTheme(), this.BlockMetrics(), this._bodyFontSize, this.FontFamily?.Source ?? "Segoe UI",
                this.MeasureImage, this.CodeHeaderOptions, this.CodeTabSize, this.Configuration, this.CodeColor, this.CanPickCodeLanguage,
                this.DocumentUri, this.ResourceOwnerId, this.RenderBrushColor)
            {
                Recovery = this.Recovery,
                ShowImagePlaceholder = this.ShowImagePlaceholder,
            };
        }

        var editingMath = this.ActiveMathRun();
        var mathChanged = !ReferenceEquals(this._layout.EditingMath, editingMath);
        this._layout.EditingMath = editingMath;
        var picturesResized = this._resizedPictures.Count != 0;
        var width = this._scroll.ViewportWidth > 0 ? Math.Min(canvas.ActualWidth, this._scroll.ViewportWidth) : canvas.ActualWidth;
        var wrap = this.IsViewerSurface || this.WrapCodeLines;
        var lineNumbers = this.ShowCodeLineNumbers;
        var codeDisplayChanged = this._layout.WrapCodeLines != wrap || this._layout.ShowCodeLineNumbers != lineNumbers;
        if (destination is null
            && !codeDisplayChanged
            && !mathChanged
            && !picturesResized
            && !this._previewMeasureDirty
            && this._arranged == this.Session.Document
            && Math.Abs(this._width - width) < .1
            && (!this.IsViewerSurface || this._layout.HasMeasuredWidth(this._viewerMeasureWidth))
            && this._layout.Covers(this.ScrollOffset, canvas.ActualHeight))
        {
            this._extent.Height = Math.Max(this._layout.Height, canvas.ActualHeight);
            if (this._imageFallbackViewport != this.ImageFallbackViewport)
            {
                this.PositionImageFallbacks();
            }

            return;
        }

        var top = this.ScrollOffset;
        var doc = this.Session.Document;
        var layout = this._layout;
        var caret = doc.PartAt(this.Session.Selection.Active);
        var focusedCode = !this.IsViewerSurface && caret.Kind == CanvasParagraphKind.Code && this._input.FocusState != FocusState.Unfocused;
        var freshCode = focusedCode && this._arranged is null && !wrap;
        var revealCode = false;
        if (focusedCode && this._arranged == doc && (codeDisplayChanged || !wrap && Math.Abs(this._width - width) >= .1))
        {
            var oldCaret = layout.Caret(doc, this.Session.Selection.Active, this._trailing);
            revealCode = oldCaret.Bottom > top && oldCaret.Top < top + canvas.ActualHeight;
        }

        // Keep a visible insertion point steady without pulling a scrolled-away caret back into view.
        if (picturesResized && destination is null && changeScrollOffset && this._arranged == doc
            && !this.IsReadOnly && !this.IsViewerSurface && !this._suppressCaretReveal && this._pointer is null
            && this.Session.Selection.Empty && this._input.FocusState != FocusState.Unfocused)
        {
            var position = this.Session.Selection.Active;
            var bounds = layout.VisibleCaret(doc, position, this._trailing);
            if (bounds.Height > 0 && bounds.Top >= top && bounds.Bottom <= top + canvas.ActualHeight)
            {
                destination = new(top, top - bounds.Top, Position: position, Trailing: this._trailing);
            }
        }

        var keepAnchor = this._viewerScrollHost is null
            ? codeDisplayChanged || picturesResized || doc.UseViewport || this._viewerThreshold > 0 || layout.HasWindowedLinkIcons
            : this._viewerVisibleInParent
              && (codeDisplayChanged || picturesResized || this._previewMeasureDirty || layout.HasWindowedLinkIcons);
        if (destination is null
            && this._arranged == doc
            && top > 0
            && keepAnchor
            && layout.HoverAt(new(40, top + 1), includeBlockGaps: true) is { } anchor)
        {
            if (layout.BoxFor(anchor) is { HasPartialLinkCoverage: true } box && top >= box.Origin.Y)
            {
                var (position, trailing, _) = layout.Hit(new(box.Origin.X, top + 1));
                destination = new(top, top - layout.Caret(doc, position, trailing).Top, Position: position, Trailing: trailing);
            }
            else
            {
                destination = new(top, top - layout.Bounds(anchor).Top, Part: anchor);
            }
        }

        if (picturesResized)
        {
            layout.InvalidatePictures(this._resizedPictures);
            this._resizedPictures.Clear();
        }

        this._width = width;
        if (this.IsViewerSurface)
        {
            doc.ConfigureViewerBlocks(this._viewerBlockRenderer is not null);
        }

        layout.WrapCodeLines = wrap;
        layout.ShowCodeLineNumbers = lineNumbers;
        layout.ShowCodePreviews = this.ShowCodePreviews;
        var adjusted = destination is { } target ? Math.Clamp(target.Top, 0, Math.Max(0, layout.Height - canvas.ActualHeight)) : top;
        // A new measurement can move the window to a different set of previews.
        for (var pass = 0;; pass++)
        {
            this.Recovery.Probe?.Invoke("LayoutDocument", null);
            this._arrangingLayout = layout;
            try
            {
                layout.Arrange(
                    doc, width, adjusted, canvas.ActualHeight, caret, viewer: this.IsViewerSurface,
                    forceViewport: this._viewerThreshold > 0 && doc.Source.Length >= this._viewerThreshold,
                    measureWidth: this.IsViewerSurface && this._viewerMeasureWidth > 0 ? this._viewerMeasureWidth : null,
                    isCurrent: () => this._layout == layout && this.Session.Document == doc);
            }
            catch (MarkdownCanvasLayout.LinkSelectionInvalidatedException)
            {
                if (this._layout == layout)
                {
                    this.ResetLayout();
                }

                return;
            }
            finally
            {
                this._arrangingLayout = null;
                if (this._layout != layout)
                {
                    layout.Dispose();
                }
            }

            if (this._layout != layout || this.Session.Document != doc)
            {
                return;
            }

            layout.ActivePart = null;
            if (destination is { } reveal)
            {
                var anchorTop = reveal.Part is { } part ? layout.Bounds(part).Top : layout.Caret(doc, reveal.Position, reveal.Trailing).Top;
                adjusted = Math.Clamp(anchorTop + reveal.Offset, 0, Math.Max(0, layout.Height - canvas.ActualHeight));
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

        this.PruneLinkIconImages(layout, doc);
        if (this._layout != layout || this.Session.Document != doc)
        {
            return;
        }

        this._arranged = doc;
        if (this.IsViewerSurface
            && (this.ViewerContentSize.Width != layout.DesiredWidth || Math.Abs(this.ViewerContentSize.Height - layout.Height) >= .5))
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

        this.PositionCodeHeaders();
        if (revealCode)
        {
            this.Reveal(this.Session.Selection.Active);
        }
        else if (freshCode && layout.ScrolledCode(caret) is { } code)
        {
            this.RevealCodePosition(code, layout.Caret(doc, this.Session.Selection.Active, this._trailing));
        }

        this.PositionAlertTitles();
        this.PositionDisclosureButtons();
        this.PositionImageFallbacks();
        this.PositionInput();
        this.PositionImageAdorner();
        this.RefreshHandles(true);
        this.RefreshPointerCursor();
    }

    private void ChangeCodeDisplay()
    {
        this._preferredX = null;
        this.ArrangeDocument();
        this._canvas?.Invalidate();
    }

    private void PositionCodeHeaders()
    {
        this.PositionCodeScrollBars();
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
                added.WrapItem.RegisterPropertyChangedCallback(
                    ToggleMenuFlyoutItem.IsCheckedProperty,
                    (_, _) => this.CodeOptionToggled(WrapCodeLinesProperty, added.WrapItem.IsChecked));
                added.LineNumbersItem.RegisterPropertyChangedCallback(
                    ToggleMenuFlyoutItem.IsCheckedProperty,
                    (_, _) => this.CodeOptionToggled(ShowCodeLineNumbersProperty, added.LineNumbersItem.IsChecked));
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
            header.OverflowButton.IsTabStop = !this.IsCompact;
            var showWrap = !this.IsViewerSurface && part.Table is null && options.HasFlag(MarkdownCodeBlockHeaderOptions.Language);
            var showNumbersOption = this.CanToggleCodeLineNumbers && part.Table is null && !this._layout!.BoxFor(part).IsReplacement;
            header.Update(
                options, part.FenceInfo, options.HasFlag(MarkdownCodeBlockHeaderOptions.CopyButton) ? part.CodeBody : "", this._bodyFontSize,
                this.Configuration, showWrap ? this.WrapCodeLines : null, showNumbersOption ? this.ShowCodeLineNumbers : null, editable,
                this.Recovery);
            header.Width = bounds.Width;
            header.Height = bounds.Height;
            Canvas.SetLeft(header, bounds.X);
            Canvas.SetTop(header, bounds.Y);
        }
    }

    private void CodeOptionToggled(DependencyProperty property, bool enabled)
    {
        if (enabled == (bool)this.GetValue(property))
        {
            return;
        }

        if (property == ShowCodeLineNumbersProperty)
        {
            if (!this.CanToggleCodeLineNumbers)
            {
                return;
            }

            if (this.IsViewerSurface)
            {
                this.ViewerLineNumbersChanged?.Invoke(enabled);
                return;
            }
        }

        this.SetValue(property, enabled);
    }

    private object? RenderValue(string key)
    {
        var theme = this._highContrast ? "HighContrast" : this.ActualTheme.ToString();
        return MarkdownConfiguration.FindResource(this.RenderResources, key, theme)
               ?? MarkdownConfiguration.FindResource(this.Configuration?.Theme, key, theme);
    }

    private float ResolveBodyFontSize()
    {
        // Only replace the 16-DIP default from the control styles.
        var local = this.IsViewerSurface ? this._viewerHasLocalFontSize : this.ReadLocalValue(FontSizeProperty) != DependencyProperty.UnsetValue;
        return !local && this.FontSize == 16 && this.RenderValue("BodyFontSize") is double size and > 0 and <= 32768
            ? (float)size : (float)this.FontSize;
    }

    private (string? Symbol, Color? Foreground) BulletStyle(int level)
    {
        static string? Symbol(object? value)
        {
            return value is string text && !string.IsNullOrWhiteSpace(text)
                   && !text.Any(c => char.IsControl(c) || c is '\u2028' or '\u2029') ? text : null;
        }

        var symbol = Symbol(this.RenderValue($"List{level}BulletSymbol")) ?? Symbol(this.RenderValue("ListBulletSymbol"));
        var foreground = this._highContrast ? null :
            this.RenderBrushColor($"List{level}BulletForeground") ?? this.RenderBrushColor("ListBulletForeground");
        return (symbol, foreground);
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(FontFamily))]
    private CanvasBlockMetrics BlockMetrics()
    {
        float? OptionalMetric(string key)
        {
            return this.RenderValue(key) is double n and >= 0 and <= float.MaxValue ? (float)n : null;
        }

        float Metric(string key, float fallback) => OptionalMetric(key) ?? fallback;

        FontWeight Weight(string key, FontWeight fallback)
        {
            return this.RenderValue(key) is FontWeight { Weight: > 0 and <= 999 } weight ? weight : fallback;
        }

        static bool Valid(double value) => value is >= 0 and <= 32768;

        Thickness Edges(string key, Thickness fallback = default)
        {
            return this.RenderValue(key) switch
            {
                Thickness t when Valid(t.Left) && Valid(t.Top) && Valid(t.Right) && Valid(t.Bottom) => t,
                double n when Valid(n) => new(n),
                _ => fallback,
            };
        }

        var radius = this.RenderValue("InlineCodeCornerRadius") switch
        {
            CornerRadius r when Valid(r.TopLeft) && Valid(r.TopRight) && Valid(r.BottomLeft) && Valid(r.BottomRight) => r,
            double n when Valid(n) => new CornerRadius(n),
            _ => new CornerRadius(CanvasBlockMetrics.DefaultCodeRadius),
        };
        var border = this.RenderBrushColor("InlineCodeBorderBrush");
        var inlineWeight = Weight("InlineCodeFontWeight", default);
        var paragraphGap = Metric("ParagraphSpacing", this.IsCompact ? 4 : 16);
        var headingGap = Metric("HeadingSpacing", this.IsCompact ? 8 : 24);
        var headingGapAfter = Metric("HeadingSpacingAfter", paragraphGap);
        var headingWeight = Weight("HeadingFontWeight", FontWeights.SemiBold);
        var headingLineHeight = Metric("HeadingLineHeight", 0);
        var headingForeground = this._highContrast ? null : this.RenderBrushColor("HeadingForeground");
        var headings = new CanvasHeadingStyle[7];
        headings[0] = new(1, FontWeights.Normal, 0, 0, 0);
        for (var level = 1; level < headings.Length; level++)
        {
            headings[level] = new(
                MarkdownSyntax.HeadingScale(level, this.RenderValue($"Heading{level}Scale")),
                Weight($"Heading{level}FontWeight", headingWeight),
                Metric($"Heading{level}Spacing", headingGap),
                Metric($"Heading{level}SpacingAfter", headingGapAfter),
                Metric($"Heading{level}LineHeight", headingLineHeight),
                this._highContrast ? null : this.RenderBrushColor($"Heading{level}Foreground") ?? headingForeground);
        }

        return
            new(
                paragraphGap, headingGap, Metric("ListItemSpacing", this.IsCompact ? 2 : 4),
                Metric("HeadingRuleThickness", 1), Metric("HeadingRulePaddingScale", .3f), Metric("QuoteInset", this._bodyFontSize),
                Metric("QuoteRailWidth", this._bodyFontSize / 4), Metric("AlertVerticalPadding", 8),
                Metric("AlertTitleSpacing", paragraphGap), Metric("AlertIconSize", this._bodyFontSize), Metric("AlertIconSpacing", 8),
                Metric("BodyLineHeight", 1.5f), this.IsCompact, headings, Math.Clamp(Metric("LineSpacingScale", 1), .5f, 4),
                this.MaxContentWidth is > 0 and var width ? width : double.PositiveInfinity)
            {
                ViewerPadding = this._viewerPadding,
                CodePadding = this.RenderValue("CodePadding") is Thickness codePadding ? codePadding : new(10),
                CellPadding = this.RenderValue("TableCellPadding") is Thickness cellPadding ? cellPadding : new(8, 7, 8, 7),
                CodeFont = (this.RenderValue("CodeFontFamily") as FontFamily)?.Source ?? "Consolas",
                BoldFontWeight = Weight("BoldFontWeight", FontWeights.SemiBold),
                HasBodyLineHeight = this.RenderValue("BodyLineHeight") is double,
                CodeScale = Metric("CodeFontScale", 1),
                CodeLineHeight = Metric("CodeLineHeight", 0),
                CodeRadius = Metric("CodeCornerRadius", CanvasBlockMetrics.DefaultCodeRadius),
                InlineCode = new(
                    OptionalMetric("InlineCodeFontSize") is > 0 and <= 32768 and var size ? size : null,
                    inlineWeight.Weight > 0 ? inlineWeight : null,
                    this._highContrast ? null : this.RenderBrushColor("InlineCodeForeground"),
                    Edges("InlineCodePadding"), radius, Edges("InlineCodeBorderThickness", new(border is null ? 0 : 1)),
                    this._highContrast ? null : border),
                TaskSize = Metric("TaskCheckBoxSize", Math.Min(16, this._bodyFontSize)),
                ListIndent = Metric("ListIndent", MarkdownCanvasLayout.NestingIndent),
                BulletIndent = Metric("ListBulletIndent", this.IsCompact ? 0 : this._bodyFontSize),
                BulletSpacing = OptionalMetric("ListBulletSpacing"),
                BulletStyle = this.RenderResources is null && this.Configuration?.Theme is null ? null : this.BulletStyle,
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
    private Color? RenderBrushColor(string key)
    {
        if (this.RenderValue(key) is not SolidColorBrush brush)
        {
            return null;
        }

        var color = brush.Color;
        color.A = (byte)Math.Round(color.A * brush.Opacity);
        return color;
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

        Color Paint(string key, Color fallback)
        {
            return this.RenderBrushColor(key) ?? fallback;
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
                Paint(
                    "SelectionBackground",
                    high
                        ? this._themeColors.UIElementColor(UIElementType.Highlight)
                        : this._input.SelectionHighlightColor?.Color ?? this._themeColors.GetColorValue(UIColorType.Accent)),
                Paint(
                    "SelectionForeground",
                    high
                        ? this._themeColors.UIElementColor(UIElementType.HighlightText)
                        : Brush("TextOnAccentFillColorSelectedTextBrush", Colors.White)),
                high ? normal : Brush("TextFillColorSecondaryBrush", normal), alerts)
            {
                SecondaryForeground = muted,
                LinkHoverForeground = high ? null : Paint("LinkHoverForeground", dark ? Colors.LightSkyBlue : Colors.DarkBlue),
                IsHighContrast = high,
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

    private MarkdownImageMetadata? ImageMetadata(MarkdownImageSource image)
    {
        if (image.EmojiShortcode is not null || this.Configuration?.GetImageMetadata is not { } metadata
            || !this.IsViewerSurface && !this.UseImageMetadataForLayout)
        {
            return null;
        }

        try
        {
            return metadata(image);
        }
        catch (Exception error) when (MarkdownRecoveryLog.CanRecover(error))
        {
            this.Recovery.Report(MarkdownFailureStage.Host, "GetImageMetadata", MarkdownRecovery.Skipped, error);
            return new(canPreload: false);
        }
    }

    private (Size Size, Size? HostSize) MeasureImage(
        MarkdownImageSource image, double width, double thumbnail, MarkdownImagePlacement placement)
    {
        var entry = this.CurrentImage(image);
        var intrinsic = entry?.NaturalSize ?? this.ImageMetadata(image)?.OriginalSize;
        var measure = this.Configuration?.MeasureImage;
        var measured = image.MeasureLayout(intrinsic, width, thumbnail, placement, measure,
            entry?.Unavailable == true, this.Recovery, reservePlaceholder: this.IsViewerSurface);
        if (measured.UsesHostSize || measured.RequestedSize is null || entry?.SizeOverrides is not { } overrides)
        {
            return (measured.Size, measured.ResolveHostSize());
        }

        foreach (var previous in overrides)
        {
            if (previous.Placement != placement)
            {
                continue;
            }

            Size? target = previous.HostSize;
            if (previous.AvailableWidth != width && entry.RequestedPixels != default && this.ImageMetadata(image)?.OriginalSize is null)
            {
                // Replay the callback without the server thumbnail at the new width.
                var pending = image.MeasureLayout(null, width, thumbnail, placement, measure, recovery: this.Recovery, reservePlaceholder: true);
                target = pending.ResolveHostSize(previous.HostSize);
            }

            if (measured.ResolveHostSize(target) is { } hostSize)
            {
                return (measured.Size, hostSize);
            }
        }

        return (measured.Size, null);
    }

    private CanvasImage? CurrentImage(MarkdownImageSource image)
    {
        var entry = this._images.GetValueOrDefault(image);
        // A queued theme change can still have the previous source cached.
        return this.IsViewerSurface && image.PictureSources != default && entry?.Address != image.AddressFor(this.ActualTheme)
            ? null
            : entry;
    }

    internal CanvasBitmap? LoadedImage(MarkdownImageSource image) => this.CurrentImage(image)?.Bitmap;

    internal (CanvasBitmap Bitmap, Size Intrinsic)? LoadedLinkIcon(MarkdownImageSource image)
    {
        return IconArtwork(this._linkIconImages.GetValueOrDefault(image));
    }

    private static (CanvasBitmap Bitmap, Size Intrinsic)? IconArtwork(CanvasImage? entry)
    {
        return entry?.Bitmap is { } bitmap ? (bitmap, entry.NaturalSize ?? bitmap.Size) : null;
    }

    private void ClearLinkIconImages()
    {
        this.ClearImages(this._linkIconImages);
    }

    private void ClearImages(Dictionary<MarkdownImageSource, CanvasImage> images)
    {
        var removed = images.Values.ToArray();
        images.Clear();
        foreach (var entry in removed)
        {
            this.ReleaseImage(entry);
        }
    }

    private void RemoveImage(Dictionary<MarkdownImageSource, CanvasImage> images, MarkdownImageSource image)
    {
        if (images.Remove(image, out var entry))
        {
            if (!entry.IsLinkIcon)
            {
                this.QueueImageAutomation(image);
                this.ViewerImageStatesChanged?.Invoke();
            }

            this.ReleaseImage(entry);
        }
    }

    private void ReleaseImage(CanvasImage entry)
    {
        this.RemoveFromImageCache(entry);
        var bitmap = entry.Bitmap;
        var loading = entry.Loading;
        entry.Bitmap = null;
        entry.VectorDocument = null;
        entry.Loading = null;
        try
        {
            this.CancelImageLoad(loading);
        }
        finally
        {
            bitmap?.Dispose();
        }
    }

    private void CancelImageLoad(CancellationTokenSource? loading)
    {
        try
        {
            loading?.Cancel();
        }
        catch (AggregateException error) when (error.Flatten().InnerExceptions.All(MarkdownRecoveryLog.CanRecover))
        {
            this.Recovery.Report(MarkdownFailureStage.Host, "CancelImageLoad", MarkdownRecovery.Skipped, error);
        }
    }

    private void PruneLinkIconImages(MarkdownCanvasLayout layout, MarkdownCanvasDocument document)
    {
        if (this._linkIconImages.Count == 0)
        {
            return;
        }

        var realized = layout.RealizedLinkIconImages.ToHashSet();
        foreach (var image in this._linkIconImages.Keys.Where(image => !realized.Contains(image)).ToArray())
        {
            this.RemoveImage(this._linkIconImages, image);
            if (this._layout != layout || this.Session.Document != document)
            {
                break;
            }
        }
    }

    private Dictionary<MarkdownImageSource, CanvasImage> ImageCache(bool linkIcon)
    {
        return linkIcon ? this._linkIconImages : this._images;
    }

    private CanvasBitmap? Bitmap(MarkdownImageSource image)
    {
        return this.GetImage(image, 0).Bitmap;
    }

    private (CanvasBitmap Bitmap, Size Intrinsic)? LinkIconBitmap(MarkdownImageSource image, Rect bounds)
    {
        if (!this.HasImageViewport)
        {
            return null;
        }

        if (this.IsViewerSurface && this._viewerImageClip is not null)
        {
            var viewport = this.ViewerImageViewport;
            var top = viewport.Top - this.ScrollOffset;
            if (bounds.Bottom <= top || bounds.Top >= top + viewport.Height || bounds.Right <= viewport.Left || bounds.Left >= viewport.Right)
            {
                return null;
            }
        }

        var displayScale = this.XamlRoot?.RasterizationScale ?? 1;
        var pixels = (uint)Math.Clamp(Math.Ceiling(bounds.Width * displayScale), 1, MarkdownSvgRenderOptions.MaximumSide);
        return IconArtwork(this.GetImage(image, pixels));
    }

    private CanvasImage GetImage(MarkdownImageSource image, uint iconPixels)
    {
        var images = this.ImageCache(iconPixels > 0);
        var address = image.AddressFor(this.ActualTheme);
        if (images.TryGetValue(image, out var entry))
        {
            entry.IconPixels = Math.Max(entry.IconPixels, iconPixels);
            if (entry.Address == address)
            {
                if (this.IsViewerSurface && !entry.IsLinkIcon && entry.Loading is null
                    && this._viewerImages.TryGetValue(image, out var demand) && entry.NeedsBitmap(demand))
                {
                    if (entry.Unavailable)
                    {
                        entry.Unavailable = false;
                        this.InvalidateImage(image, entry, true);
                    }

                    this.RequestBitmap(image, entry);
                }
                else if (entry.IsLinkIcon
                    && entry.Loading is null
                    && !entry.Unavailable
                    && Math.Max(entry.RenderedIconPixels, entry.FailedIconPixels) < entry.IconPixels)
                {
                    this.RequestBitmap(image, entry);
                }

                return entry;
            }

            if (this.IsViewerSurface && !entry.IsLinkIcon)
            {
                entry.Bitmap?.Dispose();
                entry.Bitmap = null;
                entry.NaturalSize = null;
                entry.SizeOverrides = null;
            }

            if (entry.Unavailable)
            {
                entry.Unavailable = false;
                this.InvalidateImage(image, entry, !entry.IsLinkIcon);
            }
        }
        else
        {
            images.Add(image, entry = new() { IconPixels = iconPixels });
        }

        entry.VectorDocument = null;
        entry.Address = address;
        entry.IsSvg = false;
        entry.RenderedIconPixels = 0;
        entry.FailedIconPixels = 0;
        this.RequestBitmap(image, entry);
        return entry;
    }

    private void RequestBitmap(MarkdownImageSource image, CanvasImage entry)
    {
        if (this._canvas is not { } canvas || this.ImageCache(entry.IsLinkIcon).GetValueOrDefault(image) != entry)
        {
            return;
        }

        var attempt = new CancellationTokenSource();
        var previous = entry.Loading;
        entry.Loading = attempt;
        entry.Evicted = false;
        entry.RetryOnReveal = false;
        entry.TimedOut = false;
        var address = entry.Address;
        this.CancelImageLoad(previous);
        if (entry.Loading != attempt || this._canvas != canvas)
        {
            AbandonImageLoad(entry, attempt);
            return;
        }

        var device = canvas.Device;

        void Load()
        {
            _ = MarkdownMedia.StartOnUI(this.DispatcherQueue, () => this.IsViewerSurface && !entry.IsLinkIcon
                ? this.LoadViewerBitmap(device, image, entry, address, attempt)
                : this.LoadBitmap(device, image, entry, address, attempt));
        }

        // A host image provider can change the viewer. Run it outside the icon draw pass.
        if (!entry.IsLinkIcon)
        {
            this.QueueImageAutomation(image);
            Load();
            return;
        }

        var layout = this._layout;
        var revision = layout?.ArrangementVersion;
        var document = this._arranged;
        var scroll = this.ScrollOffset;
        var height = canvas.ActualHeight;
        var viewport = this.ViewerImageViewport;
        if (!this.DispatcherQueue.TryEnqueue(() =>
            {
                if (entry.Loading != attempt
                    || !this.HasImageViewport
                    || this._layout != layout
                    || layout?.ArrangementVersion != revision
                    || this.Session.Document != document
                    || this.ViewerImageViewport != viewport
                    || this.ScrollOffset != scroll
                    || canvas.ActualHeight != height)
                {
                    AbandonImageLoad(entry, attempt);
                    this._canvas?.Invalidate();
                    return;
                }

                Load();
            }))
        {
            AbandonImageLoad(entry, attempt);
        }
    }

    private static void AbandonImageLoad(CanvasImage entry, CancellationTokenSource attempt)
    {
        if (entry.Loading == attempt)
        {
            entry.Loading = null;
        }

        attempt.Dispose();
    }

    private Task WaitForNextImageLayoutAsync(CancellationToken token)
    {
        var ready = this._imageLayoutReady ??= new(TaskCreationOptions.RunContinuationsAsynchronously);
        return ready.Task.WaitAsync(token);
    }

    private async Task LoadBitmap(
        CanvasDevice device,
        MarkdownImageSource image,
        CanvasImage entry,
        string? address,
        CancellationTokenSource attempt,
        (int Width, int Height)? upgrade = null)
    {
        using var lifetime = attempt;
        var token = attempt.Token;
        CanvasBitmap? bitmap = null;
        Size? intrinsic = null;
        var renderedIconPixels = entry.IconPixels;
        (int Width, int Height) requestedPixels = default;
        HashSet<MarkdownCanvasLayout.ImageSizeOverride>? overrides = null;
        var measure = this.IsViewerSurface && !entry.IsLinkIcon ? this.Configuration?.MeasureImage : null;
        var reduced = false;
        var layout = this._layout;
        var revision = layout?.ArrangementVersion;
        var abandoned = false;
        var canRead = false;
        var decoding = false;
        var retry = false;
        var preload = this._viewerImages.GetValueOrDefault(image) == ImageDemand.Preload && !entry.IsLinkIcon;
        bool isCurrent;

        async ValueTask<bool> StillNeeded()
        {
            if (!entry.IsLinkIcon)
            {
                return true;
            }

            while (!abandoned && entry.Loading == attempt && !token.IsCancellationRequested && this.HasImageViewport)
            {
                if (!this._arranging && this._arranged == this.Session.Document && this._layout is { } active)
                {
                    if (active == layout && active.ArrangementVersion == revision || active.RealizedLinkIconImages.Contains(image))
                    {
                        layout = active;
                        revision = active.ArrangementVersion;
                        return true;
                    }

                    break;
                }

                try
                {
                    await this.WaitForNextImageLayoutAsync(token);
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested)
                {
                    break;
                }
            }

            abandoned = true;
            return false;
        }

        try
        {
            token.ThrowIfCancellationRequested();
            var configuration = this.Configuration;
            var request = MarkdownMedia.ImageRequest(image, this.DocumentUri, address, configuration, this.Recovery, this.ResourceOwnerId);
            token.ThrowIfCancellationRequested();
            if (!await StillNeeded())
            {
                return;
            }

            canRead = MarkdownMedia.CanReadImage(request, configuration?.ResourceTransfer, token);
            var vector = canRead ? entry.VectorDocument : null;
            var provider = configuration?.OpenImageAsync;
            if (canRead && vector is null && (measure is not null || provider is not null && (this.IsViewerSurface || entry.IsLinkIcon)))
            {
                overrides = measure is null ? null : [];
                requestedPixels = this.ImageRequestPixels(image, entry, overrides);
            }

            var opened = canRead && vector is null
                ? await MarkdownMedia.OpenAuthorizedImageDataAsync(
                    request with { IsPreload = preload, DesiredPixelWidth = requestedPixels.Width, DesiredPixelHeight = requestedPixels.Height },
                    provider, token, this.Recovery, entry.IsLinkIcon ? StillNeeded : null)
                : default;
            using var stream = opened.Stream;
            if (!opened.FromProvider)
            {
                requestedPixels = default;
            }

            decoding = true;
            token.ThrowIfCancellationRequested();
            if (canRead && await StillNeeded() && (stream is not null || vector is not null))
            {
                if (vector is not null || await MarkdownMedia.IsSvgAsync(stream!, token))
                {
                    token.ThrowIfCancellationRequested();
                    if (!await StillNeeded())
                    {
                        return;
                    }

                    entry.IsSvg = true;
                    var parsed = vector ?? await MarkdownSvgDocument.ReadAsync(stream!, token);
                    token.ThrowIfCancellationRequested();
                    if (!await StillNeeded())
                    {
                        return;
                    }

                    entry.VectorDocument = parsed;
                    renderedIconPixels = entry.IconPixels;
                    var displayScale = this.XamlRoot?.RasterizationScale ?? 1;
                    var iconSize = renderedIconPixels / displayScale;
                    var originalSize = this.IsViewerSurface && !entry.IsLinkIcon ? this.ImageMetadata(image)?.OriginalSize : null;
                    token.ThrowIfCancellationRequested();
                    requestedPixels = default;
                    Size? renderSize = null;
                    if (vector is not null && upgrade is { } pixels)
                    {
                        requestedPixels = pixels;
                        renderSize = new(requestedPixels.Width / displayScale, requestedPixels.Height / displayScale);
                    }
                    else if (this.IsViewerSurface && !entry.IsLinkIcon && image.EmojiShortcode is null
                             && this.Configuration?.MeasureImage is { } measureSvg)
                    {
                        // A shared SVG can start with a hidden occurrence outside the measured text window.
                        while (renderSize is null)
                        {
                            if (this._arranging || this._arranged != this.Session.Document || this._layout is not { } current)
                            {
                                await this.WaitForNextImageLayoutAsync(token);
                                continue;
                            }

                            var version = current.ArrangementVersion;
                            renderSize = current.InitialSvgSize(image, originalSize ?? parsed.Viewport, measureSvg,
                                () => this._layout == current && current.ArrangementVersion == version);
                            token.ThrowIfCancellationRequested();
                        }
                    }

                    var box = entry.IsLinkIcon || renderSize is not null ? null
                        : this._layout?.Boxes.FirstOrDefault(b => b.Part.Runs.Any(r => r.Image == image));
                    var placement = box?.Part.ImagePlacement ?? MarkdownImagePlacement.Standalone;
                    var svg = await parsed.RenderAsync(
                        this.Configuration?.SvgRenderer, request, displayScale, box?.LayoutWidth ?? this.ActualWidth, token,
                        this.Configuration?.MeasureImage, placement,
                        placement == MarkdownImagePlacement.TableCell ? MarkdownMedia.CellImageSize : MarkdownMedia.InlineImageSize,
                        this.Recovery, entry.IsLinkIcon ? new Size(iconSize, iconSize) : null, originalSize, renderSize);
                    token.ThrowIfCancellationRequested();
                    intrinsic = originalSize ?? svg.IntrinsicSize;
                    bitmap = svg.ToCanvasBitmap(device);
                }
                else
                {
                    if (!await StillNeeded())
                    {
                        return;
                    }

                    var decoder = await MarkdownContentLimits.ReadBitmapHeaderAsync(stream!, token);
                    if (entry.IsLinkIcon)
                    {
                        renderedIconPixels = entry.IconPixels;
                        intrinsic = new(decoder.OrientedPixelWidth, decoder.OrientedPixelHeight);
                        var scale = (double)renderedIconPixels / Math.Max(decoder.PixelWidth, decoder.PixelHeight);
                        bitmap = await LoadScaledBitmap(device, decoder, scale, token);
                        if (Math.Max(decoder.PixelWidth, decoder.PixelHeight) <= renderedIconPixels)
                        {
                            // A provider may have returned a thumbnail for the previous icon slot.
                            renderedIconPixels = requestedPixels.Width > 0 ? (uint)requestedPixels.Width : uint.MaxValue;
                        }
                    }
                    else
                    {
                        var scale = 1d;
                        if (this.IsViewerSurface && image.EmojiShortcode is null)
                        {
                            // A theme or style change can reset the layout while the header is being read.
                            while (this._arranging || this._arranged != this.Session.Document || this._layout is null)
                            {
                                await this.WaitForNextImageLayoutAsync(token);
                            }

                            var current = this._layout;
                            var source = new Size(decoder.OrientedPixelWidth, decoder.OrientedPixelHeight);
                            intrinsic = this.ImageMetadata(image)?.OriginalSize;
                            token.ThrowIfCancellationRequested();
                            scale = current.ImageDecodeScale(image, intrinsic ?? source, source, this._viewerWidthLimit,
                                this.XamlRoot?.RasterizationScale ?? 1, this.Configuration?.MeasureImage);
                            token.ThrowIfCancellationRequested();
                            var original = intrinsic is { } known
                                ? source.Width >= known.Width && source.Height >= known.Height
                                : source.Width > requestedPixels.Width && requestedPixels.Width > 0
                                  || source.Height > requestedPixels.Height && requestedPixels.Height > 0;
                            // A local downsample does not change the bounds requested from the server.
                            if (original)
                            {
                                requestedPixels = default;
                            }

                            if (scale < 1)
                            {
                                intrinsic ??= source;
                                reduced = true;
                            }
                        }

                        bitmap = reduced
                            ? await LoadScaledBitmap(device, decoder, scale, token)
                            : await CanvasBitmap.LoadAsync(device, stream!).AsTask(token);
                    }
                }
            }

            _ = await StillNeeded();
        }
        catch (Exception error) when (MarkdownRecoveryLog.CanRecover(error))
        {
            retry = preload && canRead && !decoding && IsTransientImageFailure(error);
            _ = await StillNeeded();
        }
        finally
        {
            isCurrent = ReferenceEquals(entry.Loading, attempt);
            if (isCurrent)
            {
                entry.Loading = null;
                if (abandoned)
                {
                    this.InvalidateImage(image, entry, false);
                }
            }
        }

        if (!isCurrent
            || token.IsCancellationRequested
            || abandoned && canRead
            || this.ImageCache(entry.IsLinkIcon).GetValueOrDefault(image) != entry)
        {
            bitmap?.Dispose();
            return;
        }

        if (!canRead)
        {
            entry.VectorDocument = null;
        }
        else if (this.KeepReducedBitmap(image, entry, upgrade, bitmap))
        {
            bitmap?.Dispose();
            return;
        }
        else if (bitmap is null && entry.IsLinkIcon && entry.Bitmap is not null && entry.RenderedIconPixels > 0)
        {
            // A failed size upgrade can keep the smaller authorized thumbnail.
            entry.FailedIconPixels = renderedIconPixels;
            this.InvalidateImage(image, entry, false);
            return;
        }

        var size = bitmap is null ? (Size?)null : intrinsic ?? bitmap.Size;
        var unavailable = bitmap is null;
        var reflow = !entry.IsLinkIcon && (size != entry.NaturalSize || unavailable != entry.Unavailable);
        entry.Bitmap?.Dispose();
        entry.Bitmap = bitmap;
        entry.RequestedPixels = unavailable || entry.IsLinkIcon ? default : requestedPixels;
        entry.Downsampled = !unavailable && reduced;
        entry.SizeOverrides = overrides is { Count: > 0 } && measure == this.Configuration?.MeasureImage ? overrides : null;
        var scalable = this.IsViewerSurface && !entry.IsLinkIcon && !unavailable && entry.VectorDocument is not null;
        entry.Resolution = scalable || reduced || entry.RequestedPixels != default ? ImageResolution.Reduced : ImageResolution.Original;
        entry.RetryOnReveal = retry;
        if (this.IsViewerSurface && !entry.IsLinkIcon)
        {
            this._viewerImageWindow = null;
            if (unavailable)
            {
                entry.VectorDocument = null;
            }
        }

        entry.NaturalSize = size;
        entry.Unavailable = unavailable;
        entry.RenderedIconPixels = renderedIconPixels;
        entry.FailedIconPixels = 0;
        this.InvalidateImage(image, entry, reflow);
    }

    private static async Task<CanvasBitmap> LoadScaledBitmap(CanvasDevice device, BitmapDecoder decoder, double scale, CancellationToken token)
    {
        var transform = new BitmapTransform { InterpolationMode = BitmapInterpolationMode.Fant };
        if (scale < 1)
        {
            // BitmapTransform scales in source coordinates before applying EXIF rotation.
            transform.ScaledWidth = (uint)Math.Max(1, Math.Round(decoder.PixelWidth * scale));
            transform.ScaledHeight = (uint)Math.Max(1, Math.Round(decoder.PixelHeight * scale));
        }

        using var thumbnail = await decoder.GetSoftwareBitmapAsync(
            BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied, transform, ExifOrientationMode.RespectExifOrientation,
            ColorManagementMode.ColorManageToSRgb).AsTask(token);
        token.ThrowIfCancellationRequested();
        return CanvasBitmap.CreateFromSoftwareBitmap(device, thumbnail);
    }

    private void InvalidateImage(MarkdownImageSource image, CanvasImage entry, bool reflow)
    {
        this.DispatcherQueue.TryEnqueue(() =>
        {
            if (this.ImageCache(entry.IsLinkIcon).GetValueOrDefault(image) != entry)
            {
                return;
            }

            if (!entry.IsLinkIcon)
            {
                this.QueueImageAutomation(image);
                this.ViewerImageStatesChanged?.Invoke();
            }

            if (reflow)
            {
                this._resizedPictures.Add(image);
            }
            else if (!entry.IsLinkIcon && this._imageLoadingTemplate is not null)
            {
                // A cached image can reload at its previous size without arranging again.
                this.PositionImageFallbacks();
            }

            this._canvas?.Invalidate();
        });
    }

    private CanvasTextRun? ActiveMathRun()
    {
        if (this.IsReadOnly || this.IsViewerSurface || this.Session.Document.Snapshot.Registry?.MathRenderer is null
            || this._input.FocusState == FocusState.Unfocused)
        {
            return null;
        }

        var selection = this.Session.Selection;
        var part = this.Session.Document.PartAt(selection.Start);
        return part.HasMath ? part.Runs.FirstOrDefault(r => r.Math is not null
            && part.Start + r.Start <= selection.Start && part.Start + r.Start + r.Text.Length >= selection.End) : null;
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

        if (this._layout is { } layout && !ReferenceEquals(layout.EditingMath, this.ActiveMathRun()))
        {
            this.ArrangeDocument();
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
        if (this._arranging)
        {
            if (alignToTop.HasValue || this._pendingReveal is null)
            {
                this._pendingReveal = (this.Session.Document, position, alignToTop);
            }

            return;
        }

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
        var trailing = alignToTop is null ? this._trailing : !alignToTop.Value;
        var rect = this._layout.Caret(this.Session.Document, position, trailing);
        if (!this._layout.WrapCodeLines && this._layout.ScrolledCode(this.Session.Document.PartAt(position)) is { } code)
        {
            this.RevealCodePosition(code, rect);
        }

        var top = this.ScrollOffset;
        var height = this._scroll.ViewportHeight;
        if (this._viewerScrollHost is not null)
        {
            if (alignToTop.HasValue || !this._viewerVisibleInParent || rect.Top < top || rect.Bottom > top + height)
            {
                var layout = this._layout;
                var destination = new ScrollDestination(rect.Top, 0, Position: position, Trailing: trailing);
                if (this.RealizeScrollTarget(layout, destination, rect.Height))
                {
                    rect = layout.Caret(this.Session.Document, position, trailing);
                    this.BringDocumentRectIntoView(
                        rect, alignToTop switch { true => 0, false => 1, null => double.NaN }, alignToTop.HasValue);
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
            // Keep the requested text as the anchor even when its estimated position changes.
            this.ArrangeDocument(new(offset, offset - rect.Top, Position: position, Trailing: trailing));
            if (this._arranged == this.Session.Document
                && this._layout is { WrapCodeLines: false } layout
                && layout.ScrolledCode(this.Session.Document.PartAt(position)) is { } realized)
            {
                this.RevealCodePosition(realized, layout.Caret(this.Session.Document, position, trailing));
            }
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

    private readonly record struct ScrollDestination(
        double Top,
        double Offset,
        CanvasParagraph? Part = null,
        int Position = 0,
        bool Trailing = false);

    private sealed class CanvasImage
    {
        internal string? Address;
        internal CancellationTokenSource? Loading;
        internal CanvasBitmap? Bitmap;
        internal ImageResolution Resolution;
        internal (int Width, int Height) RequestedPixels;
        internal bool Downsampled;
        internal (int Width, int Height)? FailedUpgradePixels;
        internal HashSet<MarkdownCanvasLayout.ImageSizeOverride>? SizeOverrides;
        internal LinkedListNode<CanvasImage>? CacheNode;
        internal long CachedBytes;
        internal bool RetryOnReveal;
        internal bool TimedOut;
        internal Size? NaturalSize;
        internal bool Unavailable;
        internal bool Evicted;
        internal bool IsSvg;
        internal MarkdownSvgDocument? VectorDocument;
        internal uint IconPixels;
        internal uint RenderedIconPixels;
        internal uint FailedIconPixels;

        // A failed preload will retry when visible, even if it has to wait for a slot.
        internal bool ShowFailure => this.Unavailable && !this.RetryOnReveal;

        internal bool IsLinkIcon => this.IconPixels > 0;

        internal bool NeedsBitmap(ImageDemand demand)
        {
            return this.Bitmap is null
                ? !this.Unavailable || demand == ImageDemand.Visible && this.RetryOnReveal
                : demand == ImageDemand.Visible && this.Resolution == ImageResolution.UpgradeRequested;
        }
    }
}
