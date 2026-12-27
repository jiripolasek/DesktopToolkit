// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Graphics;

namespace JPSoftworks.DesktopToolkit.Controls;

internal sealed partial class DialogWindowHeight : IDisposable
{
    private readonly AppWindow _window;
    private readonly DispatcherQueue _dispatcher;
    private readonly nint _handle;
    private readonly DisplayAreaWatcher _displays = DisplayArea.CreateWatcher();
    private readonly Func<AppWindow, RectInt32> _getWorkArea;
    private readonly RowDefinition _row;
    private readonly Border _body;
    private readonly XamlRoot _root;
    private readonly double _minimum;
    private readonly double _maximum;
    private readonly double _caption;
    private double _scale;
    private int _expectedHeight;
    private AppWindow? _initialOwner;
    private bool _inMoveSize;
    private bool _queued;
    private bool _stopped;

    internal DialogWindowHeight(
        AppWindow window,
        AppWindow owner,
        RowDefinition row,
        Border body,
        double minimum,
        double maximum,
        double caption,
        Func<AppWindow, RectInt32>? getWorkArea = null)
    {
        this._window = window;
        this._initialOwner = owner;
        this._dispatcher = body.DispatcherQueue;
        this._getWorkArea = getWorkArea ?? GetWorkArea;
        this._row = row;
        this._body = body;
        this._root = body.XamlRoot;
        this._minimum = minimum;
        this._maximum = maximum;
        this._caption = caption;
        this._displays.Updated += this.OnDisplayUpdated;
        this._displays.Start();
        this._handle = Win32Interop.GetWindowFromWindowId(window.Id);
        DialogWindowNative.WatchMoveSize(this._handle, this.OnMoveSize);
        this._window.Changed += this.OnWindowChanged;
        this._root.Changed += this.OnRootChanged;
        this._body.SizeChanged += this.OnBodySizeChanged;
        // Measure up to the limit even when the current window is shorter.
        this._row.Height = GridLength.Auto;
        this.UpdateLimit();
    }

    public void Dispose()
    {
        if (this._stopped)
        {
            return;
        }

        this._stopped = true;
        this._displays.Updated -= this.OnDisplayUpdated;
        this._displays.Stop();
        DialogWindowNative.UnwatchMoveSize(this._handle);
        this._window.Changed -= this.OnWindowChanged;
        this._root.Changed -= this.OnRootChanged;
        this._body.SizeChanged -= this.OnBodySizeChanged;
        this._row.ClearValue(RowDefinition.HeightProperty);
        this._body.ClearValue(FrameworkElement.MinHeightProperty);
        this._body.ClearValue(FrameworkElement.MaxHeightProperty);
    }

    private void UpdateLimit()
    {
        this._scale = this._root.RasterizationScale;
        this._expectedHeight = this._window.Size.Height;
        this.UpdateBodyLimit(this._getWorkArea(this._window).Height, this._expectedHeight - this._window.ClientSize.Height);
        this.QueueResize();
    }

    private static RectInt32 GetWorkArea(AppWindow window)
    {
        var display = DisplayArea.GetFromWindowId(window.Id, DisplayAreaFallback.Nearest);
        var work = display.WorkArea;
        var bounds = display.OuterBounds;
        return new RectInt32(bounds.X + work.X, bounds.Y + work.Y, work.Width, work.Height);
    }

    private bool UpdateBodyLimit(int workHeight, int frame)
    {
        var available = (workHeight - frame) / this._scale - this._caption;
        var height = Math.Clamp(available, 0, this._maximum);
        if (this._body.MaxHeight == height)
        {
            return false;
        }

        this._body.MinHeight = Math.Min(this._minimum, height);
        this._body.MaxHeight = height;
        return true;
    }

    private void OnMoveSize(bool active)
    {
        // Windows keeps its own sizing rectangle until the drag ends.
        this._inMoveSize = active;
        if (!active)
        {
            this.QueueResize();
        }
    }

    private void OnWindowChanged(AppWindow sender, AppWindowChangedEventArgs args)
    {
        if (args.DidPositionChange)
        {
            this.QueueResize();
        }
    }

    private void OnDisplayUpdated(DisplayAreaWatcher sender, object args)
    {
        this._dispatcher.TryEnqueue(this.QueueResize);
    }

    private void OnRootChanged(XamlRoot sender, XamlRootChangedEventArgs args)
    {
        if (!this._body.IsLoaded)
        {
            return;
        }

        if (sender.RasterizationScale != this._scale)
        {
            this.UpdateLimit();
        }
        else if (!this._inMoveSize && this._window.Size.Height != this._expectedHeight)
        {
            // An external height change takes precedence for the rest of this presentation.
            this.Dispose();
        }
    }

    private void OnBodySizeChanged(object sender, SizeChangedEventArgs args)
    {
        this.QueueResize();
    }

    private void QueueResize()
    {
        if (!this._stopped && !this._queued)
        {
            this._queued = this._dispatcher.TryEnqueue(() =>
            {
                this._queued = false;
                this.FitContent();
            });
        }
    }

    internal bool FitContent()
    {
        if (this._stopped || this._inMoveSize || !this._body.IsLoaded)
        {
            return false;
        }

        var size = this._window.Size;
        if (size.Height != this._expectedHeight)
        {
            this.Dispose();
            return false;
        }

        // A monitor change can alter the work area without changing the scale.
        var work = this._getWorkArea(this._window);
        var frame = size.Height - this._window.ClientSize.Height;
        if (this.UpdateBodyLimit(work.Height, frame) || this._initialOwner is not null)
        {
            this._body.UpdateLayout();
        }

        if (this._stopped || this._body.ActualHeight <= 0)
        {
            return false;
        }

        var height = Math.Min(work.Height, frame + (int)Math.Ceiling((this._body.ActualHeight + this._caption) * this._scale));
        // Center the first fit on the owner without carrying over rounding from the estimate.
        var owner = this._initialOwner;
        this._initialOwner = null;
        if (owner is null && height == size.Height)
        {
            return false;
        }

        var position = this._window.Position;
        var top = owner is null ? position.Y : owner.Position.Y + (owner.Size.Height - height) / 2;
        var y = Math.Clamp(top, work.Y, work.Y + work.Height - height);
        if (height == size.Height && y == position.Y)
        {
            return false;
        }

        this._expectedHeight = height;
        this._window.MoveAndResize(new RectInt32(position.X, y, size.Width, height));
        return true;
    }
}
