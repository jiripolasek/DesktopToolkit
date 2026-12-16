// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Windows.ApplicationModel.DataTransfer;
using Windows.System;

namespace JPSoftworks.DesktopToolkit.Gallery.UI;

public sealed partial class GalleryPageHeader : UserControl
{
    private const double NarrowWidth = 520;
    private static readonly ConditionalWeakTable<Page, FrameworkElement> PageIcons = new();
    private bool _compact;

    public event Action<GalleryLinkKind>? LocalLinkInvoked;

    public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(
        nameof(Title), typeof(string), typeof(GalleryPageHeader), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty IsExperimentalProperty = DependencyProperty.Register(
        nameof(IsExperimental), typeof(bool), typeof(GalleryPageHeader), new PropertyMetadata(false));

    public static readonly DependencyProperty DescriptionProperty = DependencyProperty.Register(
        nameof(Description), typeof(string), typeof(GalleryPageHeader), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty GlyphProperty = DependencyProperty.Register(
        nameof(Glyph), typeof(string), typeof(GalleryPageHeader), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty ApiNamespaceProperty = DependencyProperty.Register(
        nameof(ApiNamespace), typeof(string), typeof(GalleryPageHeader), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty ApiNotesProperty = DependencyProperty.Register(
        nameof(ApiNotes), typeof(string), typeof(GalleryPageHeader), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty PreviewThemeToggleVisibilityProperty = DependencyProperty.Register(
        nameof(PreviewThemeToggleVisibility), typeof(Visibility), typeof(GalleryPageHeader), new PropertyMetadata(Visibility.Visible));

    public string Title { get => (string?)this.GetValue(TitleProperty) ?? string.Empty; set => this.SetValue(TitleProperty, value); }

    public bool IsExperimental
    {
        get => (bool)this.GetValue(IsExperimentalProperty);
        set => this.SetValue(IsExperimentalProperty, value);
    }

    public string Description
    {
        get => (string?)this.GetValue(DescriptionProperty) ?? string.Empty;
        set => this.SetValue(DescriptionProperty, value);
    }

    public string Glyph { get => (string?)this.GetValue(GlyphProperty) ?? string.Empty; set => this.SetValue(GlyphProperty, value); }

    public string ApiNamespace
    {
        get => (string?)this.GetValue(ApiNamespaceProperty) ?? string.Empty;
        set => this.SetValue(ApiNamespaceProperty, value);
    }

    public string ApiNotes
    {
        get => (string?)this.GetValue(ApiNotesProperty) ?? string.Empty;
        set => this.SetValue(ApiNotesProperty, value);
    }

    public Visibility PreviewThemeToggleVisibility
    {
        get => (Visibility)this.GetValue(PreviewThemeToggleVisibilityProperty);
        set => this.SetValue(PreviewThemeToggleVisibilityProperty, value);
    }

    public ElementTheme PreviewTheme => this.PreviewThemeToggle.IsChecked != true ? ElementTheme.Default :
        this.ActualTheme == ElementTheme.Dark ? ElementTheme.Light : ElementTheme.Dark;

    // Pages without example cards can provide a single preview surface.
    public FrameworkElement? PreviewThemeTarget { get; set; }

    public GalleryPageHeader()
    {
        this.InitializeComponent();
        this.Loaded += this.OnLoaded;
        this.ActualThemeChanged += (_, _) =>
        {
            if (this.PreviewThemeToggle.IsChecked == true)
            {
                this.UpdatePreviewTheme();
            }
        };
    }

    public static void SetPageIcon(Page page, FrameworkElement icon)
    {
        PageIcons.AddOrUpdate(page, icon);
    }

    private void OnLoaded(object sender, RoutedEventArgs args)
    {
        var page = this.FindPage();
        if (page is not null && PageIcons.TryGetValue(page, out var icon))
        {
            this.HeaderIcon.Content = icon;
        }

        // Standalone sample pages declare their cards directly in the scroll content.
        if (page?.Content is ScrollViewer { Content: Panel panel } scroll)
        {
            var cards = panel.Children.OfType<ExampleCard>().ToArray();
            this.SetExampleList(scroll, cards.Select(card => card.Header).ToArray(), index => cards[index]);
        }
    }

    private static Visibility GetDescriptionVisibility(string description) =>
        string.IsNullOrWhiteSpace(description) ? Visibility.Collapsed : Visibility.Visible;

    private void OnHeaderSizeChanged(object sender, SizeChangedEventArgs args)
    {
        // Reserve room for overflow and the theme switch even with a long title.
        var width = args.NewSize.Width;
        this.Heading.MaxWidth = Math.Max(0, width - 120);
        this.IconBox.Visibility = width < 350 ? Visibility.Collapsed : Visibility.Visible;

        var narrow = width < NarrowWidth;
        this.ExamplesLabel.Visibility = narrow ? Visibility.Collapsed : Visibility.Visible;
        ToolTipService.SetToolTip(this.ExamplesButton, narrow ? this.ExamplesLabel.Text : null);

        var rows = narrow && this.IsExperimental ? 2 : 1;
        Grid.SetRowSpan(this.IconBox, rows);
        Grid.SetRowSpan(this.ExamplesButton, rows);
        Grid.SetRow(this.ExperimentalBadge, narrow ? 1 : 0);
        Grid.SetColumn(this.ExperimentalBadge, narrow ? 1 : 2);
        this.ExperimentalBadge.Margin = narrow ? new Thickness(0, 0, 0, 4) : new Thickness(6, 0, 0, 0);
        this.UpdatePresentation();
    }

    public void SetCompact(bool compact)
    {
        if (this._compact == compact)
        {
            return;
        }

        this._compact = compact;
        this.HeaderDivider.Visibility = compact ? Visibility.Visible : Visibility.Collapsed;
        this.UpdatePresentation();
    }

    private void UpdatePresentation()
    {
        var smallTitle = this._compact || this.ActualWidth < NarrowWidth;
        this.TitleText.FontSize = smallTitle ? 18 : 24;
        this.IconBox.Width = this.IconBox.Height = smallTitle ? 22 : 28;
        this.ResourceLinks.DefaultLabelPosition = this._compact || this.ActualWidth < 840
            ? CommandBarDefaultLabelPosition.Collapsed
            : CommandBarDefaultLabelPosition.Right;
    }

    public void SetLinks(GalleryLink[] links)
    {
        var buttons = this.ResourceLinks.PrimaryCommands;
        buttons.Clear();
        var apiIndex = 0;
        foreach (var link in links)
        {
            var button = new AppBarButton
            {
                Icon = new FontIcon { Glyph = GetLinkGlyph(link.Kind), FontSize = 16 },
                Label = link.Label,
            };
            AutomationProperties.SetName(button, link.Label);
            ToolTipService.SetToolTip(button, link.Label);
            if (link.PackageId is { } packageId && link.Uri is { } packageUri)
            {
                button.Flyout = this.CreateNuGetFlyout(packageId, packageUri);
            }
            else if (link.Uri is { } uri)
            {
                button.Click += async (_, _) => await Launcher.LaunchUriAsync(uri);
            }
            else
            {
                button.Click += (_, _) => this.LocalLinkInvoked?.Invoke(link.Kind);
            }

            buttons.Add(button);
            if (link.Kind is GalleryLinkKind.Documentation or GalleryLinkKind.Styling)
            {
                apiIndex = buttons.Count;
            }
        }

        buttons.Insert(apiIndex, this.ApiInformationButton);
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(Style))]
    private Flyout CreateNuGetFlyout(string packageId, Uri packageUri)
    {
        var packageName = new TextBox
        {
            Header = GalleryStrings.Shared.Get("PackageId"),
            Text = packageId,
            IsReadOnly = true,
            TextWrapping = TextWrapping.Wrap,
            FontFamily = new FontFamily("Consolas"),
        };
        var copyButton = new Button { Content = GalleryStrings.Shared.Get("Copy"), MinWidth = 72, VerticalAlignment = VerticalAlignment.Bottom };
        copyButton.Click += (_, _) =>
        {
            var data = new DataPackage();
            data.SetText(packageId);
            try
            {
                Clipboard.SetContent(data);
                copyButton.Content = GalleryStrings.Shared.Get("Copied");
            }
            catch (COMException)
            {
                copyButton.Content = GalleryStrings.Shared.Get("CopyFailed");
            }
        };
        var packageRow = new Grid { ColumnSpacing = 8 };
        packageRow.ColumnDefinitions.Add(new ColumnDefinition());
        packageRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(copyButton, 1);
        packageRow.Children.Add(packageName);
        packageRow.Children.Add(copyButton);

        var content = new StackPanel { Spacing = 8 };
        content.Children.Add(packageRow);
        content.Children.Add(new HyperlinkButton { Content = GalleryStrings.Shared.Get("ViewPackage"), NavigateUri = packageUri });

        var flyout = new Flyout
        {
            Placement = FlyoutPlacementMode.BottomEdgeAlignedRight,
            ShouldConstrainToRootBounds = false,
            FlyoutPresenterStyle = (Style)this.Resources["NuGetFlyoutPresenterStyle"],
            Content = content,
        };
        flyout.Opening += (_, _) => copyButton.Content = GalleryStrings.Shared.Get("Copy");
        return flyout;
    }

    private static string GetLinkGlyph(GalleryLinkKind kind)
    {
        return kind switch
        {
            GalleryLinkKind.SourceCode => "\uE943",
            GalleryLinkKind.Documentation => "\uE82D",
            GalleryLinkKind.NuGetPackage => "\uE7B8",
            GalleryLinkKind.Styling => "\uE790",
            _ => string.Empty,
        };
    }

    private void OnPreviewThemeToggled(object sender, RoutedEventArgs args)
    {
        this.UpdatePreviewTheme();
    }

    private void UpdatePreviewTheme()
    {
        if (this.PreviewThemeTarget is { } target)
        {
            target.RequestedTheme = this.PreviewTheme;
        }
        else if (this.FindPage() is { } page)
        {
            SetExampleTheme(page, this.PreviewTheme);
        }
    }

    private Page? FindPage()
    {
        for (DependencyObject? parent = this; parent is not null; parent = VisualTreeHelper.GetParent(parent))
        {
            if (parent is Page page)
            {
                return page;
            }
        }

        return null;
    }

    private static void SetExampleTheme(DependencyObject parent, ElementTheme theme)
    {
        if (parent is ExampleCard card)
        {
            card.SetPreviewTheme(theme);
            return;
        }

        var count = VisualTreeHelper.GetChildrenCount(parent);
        for (var index = 0; index < count; index++)
        {
            SetExampleTheme(VisualTreeHelper.GetChild(parent, index), theme);
        }
    }
}
