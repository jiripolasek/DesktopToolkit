// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>Displays selectable Markdown with the same Win2D document layout as the editor.</summary>
[TemplatePart(Name = "PART_Surface", Type = typeof(Panel))]
[TemplatePart(Name = "PART_FindHost", Type = typeof(Panel))]
public sealed partial class MarkdownViewer : Control
{
    /// <summary>Occurs before a Markdown block is rendered. Set the event's Element to supply a native replacement.</summary>
    public event EventHandler<MarkdownBlockRenderingEventArgs>? BlockRendering
    {
        add
        {
            this._blockRendering += value;
            this.UpdateBlockRenderer();
        }
        remove
        {
            this._blockRendering -= value;
            this.UpdateBlockRenderer();
        }
    }

    private static readonly MarkdownSourceProperty TextSource = new(
        nameof(Text), typeof(string), typeof(MarkdownViewer), string.Empty, OnTextChanged);

    private static readonly MarkdownSourceProperty SnapshotSource = new(
        nameof(Document), typeof(MarkdownDocumentSnapshot), typeof(MarkdownViewer), null, OnDocumentChanged);

    /// <summary>Identifies the <see cref="Text"/> dependency property.</summary>
    public static readonly DependencyProperty TextProperty = TextSource.Property;

    /// <summary>Identifies the <see cref="Document"/> dependency property.</summary>
    public static readonly DependencyProperty DocumentProperty = SnapshotSource.Property;

    /// <summary>Identifies the <see cref="DocumentUri"/> dependency property.</summary>
    public static readonly DependencyProperty DocumentUriProperty = DependencyProperty.Register(
        nameof(DocumentUri), typeof(Uri), typeof(MarkdownViewer), new PropertyMetadata(null, OnContentChanged));

    /// <summary>Identifies the <see cref="RenderResources"/> dependency property.</summary>
    public static readonly DependencyProperty RenderResourcesProperty = DependencyProperty.Register(
        nameof(RenderResources), typeof(ResourceDictionary), typeof(MarkdownViewer), new PropertyMetadata(null, OnContentChanged));

    /// <summary>Identifies the <see cref="MaxContentWidth"/> dependency property.</summary>
    public static readonly DependencyProperty MaxContentWidthProperty = DependencyProperty.Register(
        nameof(MaxContentWidth), typeof(double), typeof(MarkdownViewer),
        new PropertyMetadata(double.PositiveInfinity, (o, _) => ((MarkdownViewer)o).Render()));

    /// <summary>Identifies the ShowCodeLineNumbers dependency property.</summary>
    public static readonly DependencyProperty ShowCodeLineNumbersProperty = DependencyProperty.Register(
        nameof(ShowCodeLineNumbers), typeof(bool), typeof(MarkdownViewer), new PropertyMetadata(false, OnContentChanged));

    /// <summary>Identifies the CanToggleCodeLineNumbers dependency property.</summary>
    public static readonly DependencyProperty CanToggleCodeLineNumbersProperty = DependencyProperty.Register(
        nameof(CanToggleCodeLineNumbers), typeof(bool), typeof(MarkdownViewer), new PropertyMetadata(false, OnContentChanged));

    /// <summary>Identifies the Configuration dependency property.</summary>
    public static readonly DependencyProperty ConfigurationProperty = DependencyProperty.Register(
        nameof(Configuration), typeof(MarkdownConfiguration), typeof(MarkdownViewer),
        new PropertyMetadata(null, (o, e) => MarkdownConfiguration.Connect(e, o, ((MarkdownViewer)o).ApplyConfiguration)));

    private EventHandler<MarkdownBlockRenderingEventArgs>? _blockRendering;

    private MarkdownDocumentSnapshot? _parsedText;
    private bool _suppliedDocument;
    private bool _rendering;
    private bool _renderPending;

    /// <summary>Gets or sets the widest text column in DIPs; wider viewers center the column. Infinity, the default, fills the width.</summary>
    public double MaxContentWidth
    {
        get => (double)this.GetValue(MaxContentWidthProperty);
        set => this.SetValue(MaxContentWidthProperty, value);
    }

    private double ContentWidthLimit => this.MaxContentWidth is > 0 and var width ? width : double.PositiveInfinity;

    /// <summary>Gets or sets whether to number lines in code blocks outside tables. The default is false.</summary>
    public bool ShowCodeLineNumbers
    {
        get => (bool)this.GetValue(ShowCodeLineNumbersProperty);
        set => this.SetValue(ShowCodeLineNumbersProperty, value);
    }

    /// <summary>Gets or sets whether readers can toggle line numbers from code block headers. The default is false.</summary>
    public bool CanToggleCodeLineNumbers
    {
        get => (bool)this.GetValue(CanToggleCodeLineNumbersProperty);
        set => this.SetValue(CanToggleCodeLineNumbersProperty, value);
    }

    /// <summary>Gets or sets the reading dialect for Text and the shared theme. A supplied Document owns its reading dialect.</summary>
    public MarkdownConfiguration? Configuration
    {
        get => (MarkdownConfiguration?)this.GetValue(ConfigurationProperty);
        set => this.SetValue(ConfigurationProperty, value);
    }

    /// <summary>Gets or sets the Markdown source to display.</summary>
    public string Text
    {
        get => (string?)this.GetValue(TextProperty) ?? string.Empty;
        set => this.SetValue(TextProperty, value);
    }

    /// <summary>Gets or sets the parsed source revision shared with an editor or a table of contents.</summary>
    public MarkdownDocumentSnapshot Document
    {
        get => (MarkdownDocumentSnapshot?)this.GetValue(DocumentProperty) ?? MarkdownDocumentSnapshot.Empty;
        set => this.SetValue(DocumentProperty, value);
    }

    /// <summary>Gets or sets the document address used to resolve relative links and images.</summary>
    public Uri? DocumentUri
    {
        get => (Uri?)this.GetValue(DocumentUriProperty);
        set => this.SetValue(DocumentUriProperty, value);
    }

    /// <summary>Gets or sets per-viewer overrides for Markdown metrics, brushes, fonts, alert icons and image placeholders.</summary>
    public ResourceDictionary? RenderResources
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(ResourceDictionary))]
        get => (ResourceDictionary?)this.GetValue(RenderResourcesProperty);
        set => this.SetValue(RenderResourcesProperty, value);
    }

    private bool ShowFrontMatter => this.Configuration?.FrontMatterVisibility.HasFlag(MarkdownFrontMatterVisibility.Viewer) ?? true;

    /// <summary>Initializes a Markdown viewer.</summary>
    public MarkdownViewer()
    {
        this.ConnectRecovery();
        this.DefaultStyleKey = typeof(MarkdownViewer);
        this.Loaded += (_, _) =>
        {
            if (this._unboundedMeasure)
            {
                this.InvalidateMeasure();
            }
        };
        ElementLifetime.OnDetached(
            this, () =>
            {
                this.StopObservingScrollAncestors(0);
                this._parentScroller = null;
                if (this._unboundedMeasure)
                {
                    this.InvalidateMeasure();
                }
            });
        this.PreviewKeyDown += (_, e) =>
        {
            if (this.Configuration?.IsFindBarEnabled != false)
            {
                MarkdownFindBar.Shortcut(e, replace => !replace && this.ShowFindBar(), this._findBar);
            }
        };
        foreach (var property in new[]
                 {
                     FontSizeProperty, FontFamilyProperty, ForegroundProperty, BackgroundProperty, PaddingProperty,
                     AutomationProperties.NameProperty
                 })
        {
            this.RegisterPropertyChangedCallback(property, (_, _) => this.Render());
        }
    }

    /// <summary>Rebuilds the canvas presentation and clears failed image states for the current document.</summary>
    /// <remarks>Failed images retry when in range. Ready images and pending requests are retained.</remarks>
    public void RefreshRendering()
    {
        this._viewport?.RefreshRendering();
        this.Render();
    }

    /// <inheritdoc />
    [WinRT.DynamicWindowsRuntimeCast(typeof(Panel))]
    protected override void OnApplyTemplate()
    {
        this.DetachViewport();
        base.OnApplyTemplate();
        this._findBar = null;
        this._findHost = this.GetTemplateChild("PART_FindHost") as Panel;
        this._surface = this.GetTemplateChild("PART_Surface") as Panel;
        this.Render();
    }

    /// <summary>Reveals a heading belonging to the displayed revision.</summary>
    public bool ScrollToHeading(MarkdownHeading heading)
    {
        ArgumentNullException.ThrowIfNull(heading);
        return this.IsLoaded && this._viewport?.ScrollToHeading(heading) == true;
    }

    /// <summary>Restores a source-relative scroll position.</summary>
    public bool ScrollToAnchor(MarkdownScrollAnchor anchor)
    {
        return this.IsLoaded && this._viewport?.ScrollToAnchor(anchor) == true;
    }

    /// <summary>Expands enclosing disclosures and scrolls to a heading or named HTML anchor.</summary>
    public bool NavigateToFragment(string fragment)
    {
        ArgumentNullException.ThrowIfNull(fragment);
        return this.IsLoaded && this._viewport?.NavigateToFragment(fragment) == true;
    }

    private static void OnTextChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        var viewer = (MarkdownViewer)sender;
        if (viewer.Text == viewer.Document.Text)
        {
            return;
        }

        viewer._suppliedDocument = false;
        viewer.ParseText();
    }

    private bool ParseText()
    {
        var features = this.Configuration?.ReadFeatures ?? MarkdownFeatures.GitHub;
        var emojiProvider = this.Configuration?.EmojiProvider;
        var registry = this.Configuration?.Registry;
        if (this.Document.Text == this.Text
            && this.Document.ReadFeatures == features
            && ReferenceEquals(this.Document.EmojiProvider, emojiProvider)
            && this.Document.Registry == registry)
        {
            return false;
        }

        var previous = this._parsedText;
        var snapshot = MarkdownDocumentSnapshot.Parse(this.Text, features, emojiProvider, registry);
        this._parsedText = snapshot;
        try
        {
            SnapshotSource.Publish(this, snapshot);
        }
        finally
        {
            this._parsedText = previous;
        }

        return true;
    }

    private void ApplyConfiguration(string property, bool readingChanged)
    {
        if (this.Configuration?.IsFindBarEnabled == false)
        {
            this._findBar?.Close(false);
        }

        if (readingChanged && !this._suppliedDocument && this.ParseText())
        {
            return;
        }

        if (property is "" or nameof(MarkdownConfiguration.FrontMatterVisibility))
        {
            this._search.Clear();
            this._findBar?.InvalidateMatches();
            this.Render();
        }
    }

    private static void OnDocumentChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        var viewer = (MarkdownViewer)sender;
        var snapshot = viewer.Document;
        if ((args.NewValue as MarkdownDocumentSnapshot ?? MarkdownDocumentSnapshot.Empty) != snapshot)
        {
            return;
        }

        viewer._suppliedDocument = snapshot != viewer._parsedText && args.NewValue is MarkdownDocumentSnapshot;
        if (viewer.Text != snapshot.Text)
        {
            TextSource.Publish(viewer, snapshot.Text);
        }

        if (viewer.Document != snapshot)
        {
            return;
        }

        if (viewer.Text != snapshot.Text)
        {
            viewer._suppliedDocument = false;
            viewer.ParseText();
            return;
        }

        viewer.Recovery.Begin(snapshot, reset: true);
        if (viewer.Document != snapshot)
        {
            return;
        }

        viewer._search.Clear();
        viewer._findBar?.InvalidateMatches();
        viewer.Render();
    }

    private static void OnContentChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        ((MarkdownViewer)sender).Render();
    }

    private void Render()
    {
        this._renderPending = true;
        if (this._rendering || this._surface is null)
        {
            return;
        }

        this._rendering = true;
        try
        {
            do
            {
                this._renderPending = false;
                this.UpdateViewport();
            } while (this._renderPending);
        }
        finally
        {
            this._rendering = false;
        }
    }

    private void UpdateBlockRenderer()
    {
        this._viewport?.SetViewerBlockRenderer(this._blockRendering is null ? null : this.RenderBlock);
    }

    private FrameworkElement? RenderBlock(MarkdownBlock block)
    {
        var args = new MarkdownBlockRenderingEventArgs(block);
        try
        {
            this._blockRendering?.Invoke(this, args);
        }
        catch (Exception error) when (MarkdownRecoveryLog.CanRecover(error))
        {
            this.Recovery.Report(
                MarkdownFailureStage.Host, nameof(this.BlockRendering), MarkdownRecovery.Skipped, error, block.SourceStart,
                block.SourceLength);
            return null;
        }

        return args.Element;
    }
}
