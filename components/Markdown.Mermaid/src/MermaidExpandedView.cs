// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Input;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Windows.Foundation;
using Windows.System;
using Windows.UI;

namespace JPSoftworks.DesktopToolkit.Controls;

internal sealed class MermaidExpandedView
{
    private readonly FrameworkElement _owner;
    private readonly Image _preview;
    private readonly Size _size;
    private readonly XamlRoot _root;
    private readonly Popup _popup;
    private readonly Grid _surface = new() { TabFocusNavigation = KeyboardNavigationMode.Cycle };

    private readonly Border _panel = new()
    {
        CornerRadius = new(8),
        BorderThickness = new(1),
        Shadow = new ThemeShadow(),
        Translation = new(0, 0, 32),
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center,
    };

    private readonly Grid _header = new() { Padding = new(12, 8, 8, 8), BorderThickness = new(0, 0, 0, 1) };
    private readonly StackPanel _zoomTools = new() { Orientation = Orientation.Horizontal, Spacing = 2 };
    private readonly Border _separator = new() { Width = 1, Height = 18, Margin = new(8, 0, 8, 0) };
    private readonly List<(Button Button, string Resource)> _actions = [];
    private readonly TextBlock _closeLabel = new();
    private readonly TextBlock _fitLabel = new();

    private readonly TextBlock _title = new()
    {
        FontWeight = FontWeights.SemiBold,
        Margin = new(6, 0, 12, 0),
        VerticalAlignment = VerticalAlignment.Center,
        TextTrimming = TextTrimming.CharacterEllipsis,
    };

    private readonly string? _diagramTitle;
    private readonly Image _diagram = new() { Stretch = Stretch.Uniform };
    private readonly TextBlock _percentage = new();

    private readonly ScrollViewer _viewport = new()
    {
        ZoomMode = ZoomMode.Enabled,
        HorizontalScrollMode = ScrollMode.Enabled,
        VerticalScrollMode = ScrollMode.Enabled,
        HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        HorizontalContentAlignment = HorizontalAlignment.Center,
        VerticalContentAlignment = VerticalAlignment.Center,
        IsTabStop = true,
        Margin = new(16),
    };

    private long? _sourceToken;
    private float? _fitZoom;
    private Point? _panOrigin;

    private double Scale => this._viewport.ZoomFactor * this._diagram.Width / this._size.Width;

    private double FitScale => Math.Min(this._viewport.ActualWidth / this._size.Width, this._viewport.ActualHeight / this._size.Height);

    private MermaidExpandedView(FrameworkElement owner, Image preview, Size size, string? title)
    {
        this._owner = owner;
        this._preview = preview;
        this._diagramTitle = title;
        this._size = size;
        this._root = owner.XamlRoot;
        this._popup = new()
        {
            XamlRoot = this._root,
            Child = this._surface,
            ChildTransitions
                = new TransitionCollection { new PopupThemeTransition { FromVerticalOffset = 0, FromHorizontalOffset = 0 } },
        };
        this.CreateHeader();
        Grid.SetRow(this._viewport, 1);
        this._panel.Child = new Grid
        {
            RowDefinitions = { new() { Height = GridLength.Auto }, new() }, Children = { this._header, this._viewport },
        };
        this._surface.Children.Add(this._panel);
        this._surface.Tapped += (_, args) =>
        {
            if (this._surface.Equals(args.OriginalSource))
            {
                args.Handled = true;
                this.Close();
            }
        };
        this._diagram.Width = size.Width;
        this._diagram.Height = size.Height;
        this._diagram.Source = preview.Source;
        this._viewport.Content = this._diagram;
        AutomationProperties.SetAutomationId(this._surface, "MarkdownMermaidExpandedView");
        AutomationProperties.SetAutomationId(this._panel, "MarkdownMermaidPanel");
        AutomationProperties.SetAutomationId(this._viewport, "MarkdownMermaidViewport");
        AutomationProperties.SetAutomationId(this._diagram, "MarkdownMermaidExpandedDiagram");
        this.RefreshStrings();
        WinUIResourceStrings.ObserveChanges(this._surface, this.RefreshStrings);
        AutomationProperties.SetHelpText(this._diagram, AutomationProperties.GetHelpText(preview));
        this._surface.PreviewKeyDown += this.OnKeyDown;
        this._viewport.Loaded += this.OnLoaded;
        this._popup.Closed += this.OnClosed;
        this._viewport.SizeChanged += (_, _) =>
        {
            if (this._fitZoom.HasValue)
            {
                this.Fit();
            }
        };
        this._viewport.RegisterPropertyChangedCallback(
            ScrollViewer.ZoomFactorProperty, (_, _) =>
            {
                if (this._fitZoom is float fit && Math.Abs(this._viewport.ZoomFactor - fit) > 0.001)
                {
                    this._fitZoom = null;
                }

                this.UpdatePercentage();
            });
        this._diagram.PointerPressed += this.StartPan;
        this._diagram.PointerMoved += this.Pan;
        this._diagram.PointerCaptureLost += (_, _) => this._panOrigin = null;
    }

    internal static void Show(FrameworkElement owner, Image image, Size intrinsicSize, string? title)
    {
        if (owner.XamlRoot is null || image.Source is null)
        {
            return;
        }

        var view = new MermaidExpandedView(owner, image, intrinsicSize, title);
        view.ApplyTheme(owner, null);
        view.Resize();
        view._popup.IsOpen = true;
    }

    private void CreateHeader()
    {
        AutomationProperties.SetAutomationId(this._title, "MarkdownMermaidTitle");
        this._header.RowDefinitions.Add(new() { Height = GridLength.Auto });
        this._header.RowDefinitions.Add(new() { Height = GridLength.Auto });
        this._header.ColumnDefinitions.Add(new());
        this._header.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        this._header.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        this._header.Children.Add(this._title);
        this._zoomTools.HorizontalAlignment = HorizontalAlignment.Center;
        this._header.Children.Add(this._zoomTools);
        this._zoomTools.Children.Add(this.ActionButton("ZoomOut", Icon("\uE738"), () => this.Zoom(this.Scale / 1.25)));
        this._percentage.MinWidth = 44;
        this._percentage.TextAlignment = TextAlignment.Center;
        this._zoomTools.Children.Add(this.ActionButton("ActualSize", this._percentage, () => this.Zoom(1)));
        this._zoomTools.Children.Add(this.ActionButton("ZoomIn", Icon("\uE710"), () => this.Zoom(this.Scale * 1.25)));
        var fit = LabelledIcon("\uE73F", this._fitLabel);
        this._zoomTools.Children.Add(this.ActionButton("Fit", fit, this.Fit));
        this._zoomTools.Children.Add(this._separator);
        var close = this.ActionButton("Close", LabelledIcon("\uE711", this._closeLabel), this.Close);
        close.KeyboardAccelerators.Add(new KeyboardAccelerator { Key = VirtualKey.Escape, ScopeOwner = this._surface });
        Grid.SetColumn(close, 2);
        this._header.Children.Add(close);

        static FontIcon Icon(string glyph)
        {
            return new() { Glyph = glyph, FontSize = 14 };
        }

        static StackPanel LabelledIcon(string glyph, TextBlock label)
        {
            return new() { Orientation = Orientation.Horizontal, Spacing = 8, Children = { Icon(glyph), label } };
        }
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(Style))]
    private Button ActionButton(string id, FrameworkElement content, Action action)
    {
        var button = new Button { Content = content, MinWidth = 32, MinHeight = 32, Padding = new(8, 4, 8, 4) };
        if (Application.Current.Resources.TryGetValue("SubtleButtonStyle", out var subtle) && subtle is Style style)
        {
            button.Style = style;
        }

        AutomationProperties.SetAutomationId(button, "MarkdownMermaid" + id);
        this._actions.Add((button, "Mermaid" + id + "Action"));
        button.Click += (_, _) => action();
        return button;
    }

    private void RefreshStrings()
    {
        this._closeLabel.Text = WinUIResourceStrings.Get("MermaidClose");
        this._fitLabel.Text = WinUIResourceStrings.Get("MermaidFit");
        var title = this._diagramTitle ?? WinUIResourceStrings.Get("MermaidDiagram");
        this._title.Text = this._preview.Opacity < 1 ? WinUIResourceStrings.FormatDefault("MermaidLastValidTitle", title) : title;
        AutomationProperties.SetName(this._diagram, title);
        WinUIResourceStrings.SetDefaultAutomationName(this._viewport, WinUIResourceStrings.Get("MermaidViewport"));
        AutomationProperties.SetHelpText(this._viewport, WinUIResourceStrings.Get("MermaidViewportHelp"));
        foreach (var (button, resource) in this._actions)
        {
            var text = WinUIResourceStrings.Get(resource);
            WinUIResourceStrings.SetDefaultAutomationName(button, text);
            ToolTipService.SetToolTip(button, text);
        }

        this.UpdatePercentage();
    }

    private void OnLoaded(object sender, RoutedEventArgs args)
    {
        this._viewport.Loaded -= this.OnLoaded;
        this._root.Changed += this.RootChanged;
        this._owner.Unloaded += this.OwnerUnloaded;
        this._owner.ActualThemeChanged += this.ApplyTheme;
        this._sourceToken = this._preview.RegisterPropertyChangedCallback(
            Image.SourceProperty, (_, _) => this._diagram.Source = this._preview.Source);
        this._viewport.Focus(FocusState.Programmatic);
        this.Fit();
    }

    private void RootChanged(XamlRoot sender, XamlRootChangedEventArgs args)
    {
        this.Resize();
    }

    private void Resize()
    {
        var window = this._root.Size;
        this._surface.Width = window.Width;
        this._surface.Height = window.Height;
        // Let the document frame the diagram, especially for very wide or tall charts.
        var width = Math.Min(window.Width - Math.Min(96, window.Width * 0.1), Math.Max(600, this._size.Width + 64));
        var height = Math.Min(window.Height - Math.Min(96, window.Height * 0.15), Math.Max(340, this._size.Height + 120));
        this._panel.Width = width;
        this._panel.Height = height;
        var stacked = width < 440;
        Grid.SetRow(this._zoomTools, stacked ? 1 : 0);
        Grid.SetColumn(this._zoomTools, stacked ? 0 : 1);
        Grid.SetColumnSpan(this._zoomTools, stacked ? 3 : 1);
        this._separator.Visibility = stacked ? Visibility.Collapsed : Visibility.Visible;
        this._closeLabel.Visibility = width < 560 ? Visibility.Collapsed : Visibility.Visible;
        this._fitLabel.Visibility = width < 560 ? Visibility.Collapsed : Visibility.Visible;
    }

    private void ApplyTheme(FrameworkElement sender, object? args)
    {
        this._surface.RequestedTheme = this._owner.ActualTheme;
        var shade = this._owner.ActualTheme == ElementTheme.Dark ? (byte)32 : (byte)255;
        this._surface.Background = Resource("SmokeFillColorDefaultBrush") ?? new SolidColorBrush(Color.FromArgb(96, 0, 0, 0));
        this._panel.Background = Resource("SolidBackgroundFillColorBaseBrush")
                                 ?? new SolidColorBrush(Color.FromArgb(255, shade, shade, shade));
        this._panel.BorderBrush = Resource("SurfaceStrokeColorFlyoutBrush");
        this._header.Background = Resource("CardBackgroundFillColorDefaultBrush");
        this._header.BorderBrush = Resource("CardStrokeColorDefaultBrush");
        this._separator.Background = Resource("DividerStrokeColorDefaultBrush");

        [WinRT.DynamicWindowsRuntimeCast(typeof(Brush))]
        static Brush? Resource(string key)
        {
            return Application.Current.Resources.TryGetValue(key, out var value) ? value as Brush : null;
        }
    }

    private void OwnerUnloaded(object sender, RoutedEventArgs args)
    {
        if (!ElementLifetime.IsConnected(this._owner) || !ReferenceEquals(this._root, this._owner.XamlRoot))
        {
            this.Close();
        }
    }

    private void Close()
    {
        if (this._owner.IsLoaded && this._owner.XamlRoot == this._root)
        {
            this._owner.Focus(FocusState.Programmatic);
        }

        this._popup.IsOpen = false;
    }

    private void OnClosed(object? sender, object args)
    {
        this._popup.Closed -= this.OnClosed;
        this._root.Changed -= this.RootChanged;
        this._owner.Unloaded -= this.OwnerUnloaded;
        this._owner.ActualThemeChanged -= this.ApplyTheme;
        if (this._sourceToken is long token)
        {
            this._preview.UnregisterPropertyChangedCallback(Image.SourceProperty, token);
        }

        this._popup.Child = null;
        this._diagram.Source = null;
    }

    private void Fit()
    {
        if (this.FitScale > 0)
        {
            this.Zoom(Math.Min(1, this.FitScale), fit: true);
        }
    }

    private void Zoom(double scale, bool fit = false)
    {
        var view = this._viewport;
        var oldScale = this.Scale;
        // ScrollViewer cannot zoom below 10%. Reduce the base size for exceptionally long diagrams.
        scale = Math.Max(scale, Math.Min(view.MinZoomFactor, this.FitScale));
        var basis = Math.Min(1, scale / view.MinZoomFactor);
        this._diagram.Width = this._size.Width * basis;
        this._diagram.Height = this._size.Height * basis;
        var zoom = Math.Clamp((float)(scale / basis), view.MinZoomFactor, view.MaxZoomFactor);
        this._fitZoom = fit ? zoom : null;
        var ratio = zoom * basis / oldScale;
        view.ChangeView(
            Offset(view.HorizontalOffset, view.ActualWidth, this._size.Width),
            Offset(view.VerticalOffset, view.ActualHeight, this._size.Height), zoom, true);
        this.UpdatePercentage();

        double Offset(double offset, double viewport, double length)
        {
            var center = offset + (Math.Min(viewport, length * oldScale) / 2);
            return Math.Max(0, (center * ratio) - (viewport / 2));
        }
    }

    private void UpdatePercentage()
    {
        this._percentage.Text
            = this.Scale < 0.01 ? WinUIResourceStrings.FormatDefault("MermaidBelowZoom", 0.01) : this.Scale.ToString("P0");
    }

    private void StartPan(object sender, PointerRoutedEventArgs args)
    {
        var point = args.GetCurrentPoint(this._viewport);
        if (args.Pointer.PointerDeviceType == PointerDeviceType.Mouse
            && point.Properties.IsLeftButtonPressed
            && this._diagram.CapturePointer(args.Pointer))
        {
            this._panOrigin = new(point.Position.X + this._viewport.HorizontalOffset, point.Position.Y + this._viewport.VerticalOffset);
            args.Handled = true;
        }
    }

    private void Pan(object sender, PointerRoutedEventArgs args)
    {
        if (this._panOrigin is { } origin && args.Pointer.PointerDeviceType == PointerDeviceType.Mouse)
        {
            var point = args.GetCurrentPoint(this._viewport).Position;
            this.PanTo(origin.X - point.X, origin.Y - point.Y);
            args.Handled = true;
        }
    }

    private void PanTo(double x, double y)
    {
        this._viewport.ChangeView(
            Math.Clamp(x, 0, this._viewport.ScrollableWidth), Math.Clamp(y, 0, this._viewport.ScrollableHeight), null, true);
    }

    private void OnKeyDown(object sender, KeyRoutedEventArgs args)
    {
        switch (args.Key)
        {
            case VirtualKey.Escape:
                this.Close();
                break;
            case VirtualKey.Add or (VirtualKey)0xBB:
                this.Zoom(this.Scale * 1.25);
                break;
            case VirtualKey.Subtract or (VirtualKey)0xBD:
                this.Zoom(this.Scale / 1.25);
                break;
            case VirtualKey.Number0 or VirtualKey.NumberPad0:
                this.Zoom(1);
                break;
            case VirtualKey.F:
                this.Fit();
                break;
            case VirtualKey.Left or VirtualKey.Right:
                this.PanTo(this._viewport.HorizontalOffset + (args.Key == VirtualKey.Left ? -48 : 48), this._viewport.VerticalOffset);
                break;
            case VirtualKey.Up or VirtualKey.Down:
                this.PanTo(this._viewport.HorizontalOffset, this._viewport.VerticalOffset + (args.Key == VirtualKey.Up ? -48 : 48));
                break;
            default:
                return;
        }

        args.Handled = true;
    }
}
