// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Runtime.InteropServices;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Media;
using Windows.ApplicationModel.DataTransfer;
#if SMOKE_TESTS
// WinUIEdit stops a XAML timer on the finalizer thread during smoke cleanup.
using SourceViewer = Microsoft.UI.Xaml.Controls.TextBlock;
#else
using SourceViewer = WinUIEditor.CodeEditorControl;
#endif

namespace JPSoftworks.DesktopToolkit.Gallery.UI;

[ContentProperty(Name = nameof(Example))]
public sealed partial class ExampleCard : UserControl
{
    private const double SidebarBreakpoint = 740;
    private const double SidebarWidth = 248;

    public static readonly DependencyProperty HeaderProperty = DependencyProperty.Register(
        nameof(Header), typeof(string), typeof(ExampleCard), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty DescriptionProperty = DependencyProperty.Register(
        nameof(Description), typeof(string), typeof(ExampleCard), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty SetupCommandProperty = DependencyProperty.Register(
        nameof(SetupCommand), typeof(string), typeof(ExampleCard), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty ExampleProperty = DependencyProperty.Register(
        nameof(Example), typeof(object), typeof(ExampleCard), new PropertyMetadata(null));

    public static readonly DependencyProperty SampleControlsProperty = DependencyProperty.Register(
        nameof(SampleControls), typeof(object), typeof(ExampleCard), new PropertyMetadata(null, OnSidebarContentChanged));

    public static readonly DependencyProperty OptionsProperty = DependencyProperty.Register(
        nameof(Options), typeof(object), typeof(ExampleCard), new PropertyMetadata(null, OnSidebarContentChanged));

    public static readonly DependencyProperty PreviewVerticalAlignmentProperty = DependencyProperty.Register(
        nameof(PreviewVerticalAlignment), typeof(VerticalAlignment), typeof(ExampleCard), new PropertyMetadata(VerticalAlignment.Center));

    public static readonly DependencyProperty XamlProperty = DependencyProperty.Register(
        nameof(Xaml), typeof(string), typeof(ExampleCard), new PropertyMetadata(string.Empty, OnSourceChanged));

    public static readonly DependencyProperty CSharpProperty = DependencyProperty.Register(
        nameof(CSharp), typeof(string), typeof(ExampleCard), new PropertyMetadata(string.Empty, OnSourceChanged));

    private Type? _embeddedSourceType;
    private string[]? _sourceFiles;
    private string? _displayedSource;
    private bool _sourceTabsInView;
    private SourceViewer? _sourceEditor;
    private string? _embeddedXaml;
    private string? _embeddedCSharp;

    public string Header { get => (string?)this.GetValue(HeaderProperty) ?? string.Empty; set => this.SetValue(HeaderProperty, value); }

    public string Description
    {
        get => (string?)this.GetValue(DescriptionProperty) ?? string.Empty;
        set => this.SetValue(DescriptionProperty, value);
    }

    public string SetupCommand
    {
        get => (string?)this.GetValue(SetupCommandProperty) ?? string.Empty;
        set => this.SetValue(SetupCommandProperty, value);
    }

    public object? Example { get => this.GetValue(ExampleProperty); set => this.SetValue(ExampleProperty, value); }

    public object? SampleControls { get => this.GetValue(SampleControlsProperty); set => this.SetValue(SampleControlsProperty, value); }

    public object? Options { get => this.GetValue(OptionsProperty); set => this.SetValue(OptionsProperty, value); }

    public VerticalAlignment PreviewVerticalAlignment
    {
        get => (VerticalAlignment)this.GetValue(PreviewVerticalAlignmentProperty);
        set => this.SetValue(PreviewVerticalAlignmentProperty, value);
    }

    public string Xaml { get => (string?)this.GetValue(XamlProperty) ?? string.Empty; set => this.SetValue(XamlProperty, value); }

    public string CSharp { get => (string?)this.GetValue(CSharpProperty) ?? string.Empty; set => this.SetValue(CSharpProperty, value); }

    private bool IsCSharpSelected => ReferenceEquals(this.SourceLanguage.SelectedItem, this.CSharpSourceItem);

    private string? XamlSource => string.IsNullOrWhiteSpace(this.Xaml) ? this._embeddedXaml : this.Xaml;

    private string? CSharpSource => string.IsNullOrWhiteSpace(this.CSharp) ? this._embeddedCSharp : this.CSharp;

    private string? SelectedSource => this.IsCSharpSelected ? this.CSharpSource : this.XamlSource;

    public ExampleCard()
    {
        this.InitializeComponent();
    }

    public void UseEmbeddedSource(Type previewType) => this.UseEmbeddedSource(previewType, null);

    public void UseEmbeddedSource(Type previewType, string[]? files)
    {
        this._embeddedSourceType = previewType;
        this._sourceFiles = files is { Length: > 0 } ? files : null;
        this.UpdateSource();
    }

    public void ShowSource()
    {
        if (this.SourceExpander.Visibility == Visibility.Visible)
        {
            this.SourceExpander.IsExpanded = true;
            this.SourceExpander.StartBringIntoView();
        }
    }

    public void SetPreviewTheme(ElementTheme theme)
    {
        this.PreviewBorder.RequestedTheme = theme;
        this.AlternateThemeSurface.Visibility = theme == ElementTheme.Default ? Visibility.Collapsed : Visibility.Visible;
    }

    private string GetOptionsName(string title)
    {
        return GalleryStrings.Shared.Format("OptionsName", title);
    }

    private string GetSourceName(string title)
    {
        return GalleryStrings.Shared.Format("SourceName", title);
    }

    private Visibility GetTextVisibility(string text)
    {
        return string.IsNullOrWhiteSpace(text) ? Visibility.Collapsed : Visibility.Visible;
    }

    private bool HasSetupCommand(string text)
    {
        return !string.IsNullOrWhiteSpace(text);
    }

    private static void OnSidebarContentChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        ((ExampleCard)sender).UpdateSidebarContent();
    }

    private void UpdateSidebarContent()
    {
        var hasControls = this.SampleControls is not null;
        var hasOptions = this.Options is not null;
        this.SampleControlsHost.Visibility = hasControls ? Visibility.Visible : Visibility.Collapsed;
        this.OptionsButton.Visibility = hasOptions ? Visibility.Visible : Visibility.Collapsed;
        this.SampleSidebar.Visibility = hasControls || hasOptions ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnCardSizeChanged(object sender, SizeChangedEventArgs args)
    {
        var stacked = args.NewSize.Width < SidebarBreakpoint;
        Grid.SetColumn(this.SampleSidebar, stacked ? 0 : 1);
        Grid.SetRow(this.SampleSidebar, stacked ? 1 : 0);
        this.SampleSidebar.Width = stacked ? double.NaN : SidebarWidth;
        this.SampleSidebar.BorderThickness = stacked ? new Thickness(0, 1, 0, 0) : new Thickness(1, 0, 0, 0);
    }

    private static void OnSourceChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        ((ExampleCard)sender).UpdateSource();
    }

    private void OnSourceExpanding(Expander sender, ExpanderExpandingEventArgs args)
    {
        if (this._sourceEditor is not null)
        {
            return;
        }

        if (this._sourceFiles is { } files)
        {
            AutomationProperties.SetName(this.SourceLanguage, GalleryStrings.Shared.Get("SourceCode"));
            this.SourceLanguage.Items.Clear();
            foreach (var file in files)
            {
                this.SourceLanguage.Items.Add(new SelectorBarItem { Text = file });
            }

            this.SourceLanguage.SelectedItem = this.SourceLanguage.Items[0];
        }
        else if (this._embeddedSourceType is { } sourceType)
        {
            this._embeddedXaml = ReadEmbeddedSource(sourceType, sourceType.Name + ".xaml");
            this._embeddedCSharp = ReadEmbeddedSource(sourceType, sourceType.Name + ".xaml.cs");
        }

        // Bringing a tab into view also scrolls the page if this card is offscreen.
        this.SourceTabs.EffectiveViewportChanged += (row, viewport) =>
        {
            var bounds = viewport.EffectiveViewport;
            this._sourceTabsInView = bounds.Top <= 0 && bounds.Bottom >= row.ActualHeight;
        };

        this._sourceEditor = new SourceViewer();
#if SMOKE_TESTS
        this._sourceEditor.IsTextSelectionEnabled = true;
        this._sourceEditor.MaxHeight = 360;
#endif
        AutomationProperties.SetName(this._sourceEditor, GalleryStrings.Shared.Get("SampleSource"));
        this.SourceHost.Content = this._sourceEditor;
        this.UpdateSource();
    }

    private static string? ReadEmbeddedSource(Type sourceType, string file)
    {
        using var stream = sourceType.Assembly.GetManifestResourceStream($"ExampleSource.{file}");
        if (stream is null)
        {
            return null;
        }

        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    private void UpdateSource()
    {
        var hasSource = this._embeddedSourceType is not null || this.XamlSource is not null || this.CSharpSource is not null;
        this.SourceExpander.Visibility = hasSource ? Visibility.Visible : Visibility.Collapsed;
        this.PreviewBorder.CornerRadius = hasSource ? new CornerRadius(8, 8, 0, 0) : new CornerRadius(8);
        this.PreviewBorder.BorderThickness = hasSource ? new Thickness(1, 1, 1, 0) : new Thickness(1);

        if (this._sourceEditor is null)
        {
            return;
        }

        if (this._sourceFiles is null)
        {
            this.XamlSourceItem.Visibility = this.XamlSource is null ? Visibility.Collapsed : Visibility.Visible;
            this.CSharpSourceItem.Visibility = this.CSharpSource is null ? Visibility.Collapsed : Visibility.Visible;
            if (this.SourceLanguage.SelectedItem is null || this.SelectedSource is null)
            {
                this.SourceLanguage.SelectedItem = this.XamlSource is not null ? this.XamlSourceItem : this.CSharpSourceItem;
            }
        }

        this.DisplaySource();
    }

    private void OnSourceTabsSizeChanged(object sender, SizeChangedEventArgs args)
    {
        // Compare with the whole row so the overflow button never keeps itself visible.
        this.SourceOverflow.Visibility = this.SourceLanguage.ActualWidth > this.SourceTabs.ActualWidth
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    private void OnSourceMenuOpening(object sender, object args)
    {
        this.SourceMenu.Items.Clear();
        foreach (var tab in this.SourceLanguage.Items)
        {
            if (tab.Visibility != Visibility.Visible)
            {
                continue;
            }

            var item = new ToggleMenuFlyoutItem { Text = tab.Text, IsChecked = tab == this.SourceLanguage.SelectedItem };
            item.Click += (_, _) =>
            {
                if (tab == this.SourceLanguage.SelectedItem)
                {
                    this.RevealSourceTab();
                }
                else
                {
                    this.SourceLanguage.SelectedItem = tab;
                }
            };
            this.SourceMenu.Items.Add(item);
        }
    }

    private void OnSourceLanguageChanged(SelectorBar sender, SelectorBarSelectionChangedEventArgs args)
    {
        this.DisplaySource();
        this.RevealSourceTab();
    }

    private void OnSourceScrollSizeChanged(object sender, SizeChangedEventArgs args)
    {
        if (this._sourceTabsInView && args.NewSize.Width < args.PreviousSize.Width)
        {
            this.RevealSourceTab();
        }
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(FrameworkElement))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(ItemsView))]
    private void RevealSourceTab()
    {
        var tabs = this.SourceLanguage;
        if (tabs.SelectedItem is not { } tab || this.SourceScroll.ScrollableWidth <= 0)
        {
            return;
        }

        // SelectorBar can virtualize an offscreen tab. Bring it into view by index.
        if (VisualTreeHelper.GetChildrenCount(tabs) > 0
            && VisualTreeHelper.GetChild(tabs, 0) is FrameworkElement root
            && root.FindName("PART_ItemsView") is ItemsView view)
        {
            view.StartBringItemIntoView(tabs.Items.IndexOf(tab), new BringIntoViewOptions { AnimationDesired = false });
        }
        else
        {
            tab.StartBringIntoView();
        }
    }

    private void DisplaySource()
    {
        if (this._sourceEditor is null)
        {
            return;
        }

        var source = this.SelectedSource;
        var isCSharp = this.IsCSharpSelected;
        if (this._sourceFiles is not null && this.SourceLanguage.SelectedItem is { Text: var file } && this._embeddedSourceType is { } sourceType)
        {
            source = ReadEmbeddedSource(sourceType, file);
            isCSharp = file.EndsWith(".cs", StringComparison.Ordinal);
        }

        this._displayedSource = source;
        var text = source ?? GalleryStrings.Shared.Get("SourceUnavailable");
#if SMOKE_TESTS
        this._sourceEditor.Text = text;
#else
        var editor = this._sourceEditor.Editor;
        this._sourceEditor.HighlightingLanguage = source is null ? string.Empty : isCSharp ? "csharp" : "xml";
        editor.ReadOnly = false;
        editor.SetText(text);
        editor.EmptyUndoBuffer();
        editor.ReadOnly = true;
        editor.FirstVisibleLine = 0;
        this._sourceEditor.Height = Math.Clamp(editor.LineCount * 18 + 16, 88, 360);
#endif

        this.CopySource.IsEnabled = source is not null;
        this.CopySource.Content = GalleryStrings.Shared.Get("Copy");
    }

    private void OnCopySource(object sender, RoutedEventArgs args)
    {
        if (this._displayedSource is { } source)
        {
            CopyText(source, this.CopySource);
        }
    }

    private void OnCopyCommand(object sender, RoutedEventArgs args)
    {
        CopyText(this.SetupCommand, (Button)sender);
    }

    private static void CopyText(string text, Button button)
    {
        var data = new DataPackage();
        data.SetText(text);
        try
        {
            Clipboard.SetContent(data);
            button.Content = GalleryStrings.Shared.Get("Copied");
        }
        catch (COMException)
        {
            button.Content = GalleryStrings.Shared.Get("CopyFailed");
        }
    }
}
