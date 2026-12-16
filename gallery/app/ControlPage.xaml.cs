// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using JPSoftworks.DesktopToolkit.Gallery.UI;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Navigation;
using Windows.Foundation;

namespace JPSoftworks.DesktopToolkit.Gallery;

public sealed partial class ControlPage : Page
{
    private const double PreloadDistance = 300;
    private Rect _viewport;
    private bool _queued;
    private int _remaining;
    private int _selectedExample = -1;

    internal GalleryComponent Component { get; private set; } = null!;

    public ControlPage()
    {
        this.InitializeComponent();
        // Collapsing content can uncover an example without scrolling.
        this.ExampleList.SizeChanged += (_, _) => this.QueueExample();
    }

    protected override void OnNavigatedTo(NavigationEventArgs args)
    {
        base.OnNavigatedTo(args);
        this.Component = GalleryCatalog.Current.Components.Single(component => component.Id == (string)args.Parameter);
        this.PageHeader.Title = this.Component.Destination.Title;
        this.PageHeader.IsExperimental = this.Component.IsExperimental;
        this.Description.Text = this.Component.Destination.Description;
        this.PageHeader.Glyph = this.Component.Glyph;
        this.PageHeader.ApiNamespace = this.Component.ApiNamespace;
        this.PageHeader.ApiNotes = this.Component.ApiNotes;
        this.PageHeader.SetLinks(this.Component.Links);
        var titles = this.Component.Examples.Select(example => example.Title).ToArray();
        if (this.Component.UseExamplePicker && titles.Length > 0)
        {
            this.PageHeader.SetExamples(titles, () => this._selectedExample, this.SelectExample);
            this.SelectExample(0);
            return;
        }

        foreach (var example in this.Component.Examples)
        {
            if (this.ExampleList.Children.Count == 0)
            {
                this.ExampleList.Children.Add(this.CreateCard(example));
                continue;
            }

            this._remaining++;
            var pending = new DeferredExample(example);
            pending.Requested += this.OnExampleRequested;
            this.ExampleList.Children.Add(pending);
        }

        if (this._remaining != 0)
        {
            this.ExampleList.EffectiveViewportChanged += this.OnViewportChanged;
        }

        this.PageHeader.SetExampleList(this.PageScroll, titles, index => this.ExampleList.Children[index], this.PrepareExample);
    }

    protected override void OnNavigatedFrom(NavigationEventArgs args)
    {
        base.OnNavigatedFrom(args);
        this.PageHeader.ClearExamples();
        this.ClearExamples();
    }

    private void OnPageSizeChanged(object sender, SizeChangedEventArgs args)
    {
        var inset = args.NewSize.Width < 640 ? 16 : 32;
        this.PageHeader.Margin = new Thickness(inset, 8, inset, 0);
        this.PageBody.Padding = new Thickness(inset, 0, inset, 40);
    }

    private void OnDescriptionSizeChanged(object sender, SizeChangedEventArgs args) => this.UpdateHeader();

    private void OnPageScrollChanged(object sender, ScrollViewerViewChangedEventArgs args) => this.UpdateHeader();

    private void UpdateHeader()
    {
        this.PageHeader.SetCompact(this.PageScroll.VerticalOffset >= Math.Max(1, this.Description.ActualHeight));
    }

    private void PrepareExample(int index)
    {
        if (this.ExampleList.Children[index] is DeferredExample pending)
        {
            this.LoadExample(pending);
            // Replace the estimated height before computing the scroll position.
            this.ExampleList.UpdateLayout();
        }
    }

    private void SelectExample(int index)
    {
        if (this._selectedExample != index)
        {
            this.ClearExamples();
            this._selectedExample = index;
            this.ExampleList.Children.Add(this.CreateCard(this.Component.Examples[index]));
        }

        this.PageScroll.ChangeView(null, 0, null, disableAnimation: true);
    }

    private void ClearExamples()
    {
        this.ExampleList.EffectiveViewportChanged -= this.OnViewportChanged;
        this._remaining = 0;
        this._selectedExample = -1;
        this._viewport = default;
        foreach (var element in this.ExampleList.Children)
        {
            if (element is DeferredExample pending)
            {
                pending.Requested -= this.OnExampleRequested;
            }
            else if (element is ExampleCard { Example: IDisposable previous })
            {
                previous.Dispose();
            }
        }

        this.ExampleList.Children.Clear();
    }

    private void OnViewportChanged(FrameworkElement sender, EffectiveViewportChangedEventArgs args)
    {
        this._viewport = args.EffectiveViewport;
        this.QueueExample();
    }

    private void QueueExample()
    {
        if (this._remaining != 0 && !this._queued && this._viewport.Height > 0)
        {
            this._queued = this.DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, this.LoadNextExample);
        }
    }

    private void LoadNextExample()
    {
        this._queued = false;
        if (!this.IsLoaded || this._viewport.Height <= 0)
        {
            return;
        }

        // Fill the visible area first. Start looking ahead only after scrolling.
        DeferredExample? next = null;
        var bottom = this._viewport.Bottom;
        foreach (var child in this.ExampleList.Children)
        {
            if (child is not DeferredExample pending)
            {
                continue;
            }

            var top = pending.ActualOffset.Y;
            if (top + pending.ActualHeight <= this._viewport.Top)
            {
                continue;
            }

            if (top < bottom || (this.PageScroll.VerticalOffset > 0 && top < bottom + PreloadDistance))
            {
                next = pending;
            }

            break;
        }

        if (next is not null)
        {
            this.LoadExample(next);
        }
    }

    private void OnExampleRequested(object? sender, EventArgs args)
    {
        if (sender is DeferredExample pending)
        {
            this.LoadExample(pending);
        }
    }

    private void LoadExample(DeferredExample pending)
    {
        var index = this.ExampleList.Children.IndexOf(pending);
        if (index < 0)
        {
            return;
        }

        pending.Requested -= this.OnExampleRequested;
        if (--this._remaining == 0)
        {
            this.ExampleList.EffectiveViewportChanged -= this.OnViewportChanged;
        }

        var example = pending.Example;
        var card = this.CreateCard(example);
        var focus = pending.ButtonFocusState;
        var backward = pending.Backward;
        card.Loaded += OnLoaded;
        this.ExampleList.Children[index] = card;

        void OnLoaded(object sender, RoutedEventArgs args)
        {
            card.Loaded -= OnLoaded;
            example.LastSize = new Size(card.ActualWidth, card.ActualHeight);
            if (focus != FocusState.Unfocused)
            {
                FocusCard(card, backward, focus);
            }

            // Wait for this card's layout before deciding which one to load next.
            this.QueueExample();
        }
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(UIElement))]
    private static void FocusCard(ExampleCard card, bool backward, FocusState focus)
    {
        var target = backward ? FocusManager.FindLastFocusableElement(card) : FocusManager.FindFirstFocusableElement(card);
        var state = focus == FocusState.Pointer ? FocusState.Programmatic : focus;
        if (target is UIElement element && element.Focus(state))
        {
            return;
        }

        AutomationProperties.SetName(card, card.Header);
        card.IsTabStop = true;
        card.Focus(state);
    }

    private ExampleCard CreateCard(GalleryExample example)
    {
        var preview = example.CreatePreview();
        var card = new ExampleCard
        {
            CanBeScrollAnchor = true,
            Header = example.Title,
            Description = example.Description,
            Example = preview,
            SampleControls = example.TakeSampleControls?.Invoke(preview),
        };
        card.SetPreviewTheme(this.PageHeader.PreviewTheme);
        card.UseEmbeddedSource(preview.GetType());
        return card;
    }
}
