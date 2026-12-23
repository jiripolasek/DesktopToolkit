// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Windows.Foundation;
using Windows.System;

namespace JPSoftworks.DesktopToolkit.Controls;

public sealed partial class MarkdownEditor
{
    private readonly List<ScrollBar> _codeScrollBars = [];
    private bool _positioningCodeScrollBars;

    internal IEnumerable<ScrollBar> CodeScrollBars => this._codeScrollBars;

    private void PositionCodeScrollBars()
    {
        var boxes = this._layout?.CodeScrollBars;
        var count = boxes?.Count ?? 0;
        while (this._codeScrollBars.Count > count)
        {
            var stale = this._codeScrollBars[^1];
            stale.ValueChanged -= this.CodeScrollBarChanged;
            this._extent.Children.Remove(stale);
            this._codeScrollBars.RemoveAt(this._codeScrollBars.Count - 1);
        }

        // Changing Maximum can coerce Value before a recycled bar has its new offset.
        this._positioningCodeScrollBars = true;
        try
        {
            for (var i = 0; i < count; i++)
            {
                if (i == this._codeScrollBars.Count)
                {
                    var added = new ScrollBar
                    {
                        Orientation = Orientation.Horizontal,
                        IndicatorMode = ScrollingIndicatorMode.MouseIndicator,
                        AllowFocusOnInteraction = false,
                        IsTabStop = false,
                    };
                    AutomationProperties.SetAutomationId(added, "MarkdownCodeScrollBar");
                    AutomationProperties.SetName(added, WinUIResourceStrings.Get("CodeHorizontalScroll"));
                    added.ValueChanged += this.CodeScrollBarChanged;
                    added.PointerPressed += static (_, args) => args.Handled = true;
                    added.DoubleTapped += static (_, args) => args.Handled = true;
                    added.RightTapped += static (_, args) => args.Handled = true;
                    this._codeScrollBars.Add(added);
                    this._extent.Children.Add(added);
                }

                var bar = this._codeScrollBars[i];
                var box = boxes![i];
                var bounds = box.CodeScrollBounds;
                bar.Maximum = box.CodeMaximum;
                bar.ViewportSize = bar.LargeChange = box.CodeViewport.Width;
                bar.SmallChange = this._bodyFontSize;
                bar.Value = box.CodeOffset;
                bar.Width = bounds.Width;
                bar.Height = bounds.Height;
                Canvas.SetLeft(bar, bounds.Left);
                Canvas.SetTop(bar, bounds.Top);
            }
        }
        finally
        {
            this._positioningCodeScrollBars = false;
        }
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(ScrollBar))]
    private void CodeScrollBarChanged(object sender, RangeBaseValueChangedEventArgs args)
    {
        if (this._positioningCodeScrollBars || this._layout is not { } layout || this._arranged != this.Session.Document)
        {
            return;
        }

        var index = this._codeScrollBars.IndexOf((ScrollBar)sender);
        if (index >= 0 && index < layout.CodeScrollBars.Count)
        {
            this.SetCodeOffset(layout.CodeScrollBars[index], args.NewValue);
        }
    }

    private void CodePointerWheelChanged(object sender, PointerRoutedEventArgs args)
    {
        if (args.Handled
            || args.KeyModifiers is not (VirtualKeyModifiers.None or VirtualKeyModifiers.Shift)
            || this._layout?.CodeScrollBars is not { Count: > 0 } boxes
            || this._arranged != this.Session.Document)
        {
            return;
        }

        var point = args.GetCurrentPoint(this._extent);
        var horizontal = point.Properties.IsHorizontalMouseWheel;
        if (!horizontal && args.KeyModifiers != VirtualKeyModifiers.Shift)
        {
            return;
        }

        foreach (var box in boxes)
        {
            if (box.CodeViewport.Contains(point.Position)
                || box.CodeScrollBounds.Contains(point.Position)
                || box.CodeGutterWidth > 0 && box.CodeGutter.Contains(point.Position))
            {
                var before = box.CodeOffset;
                var steps = point.Properties.MouseWheelDelta / 120d;
                this.SetCodeOffset(box, before + (horizontal ? steps : -steps) * 3 * this._bodyFontSize);
                args.Handled = before != box.CodeOffset;
                return;
            }
        }
    }

    private void RevealCodePosition(MarkdownCanvasLayout.Box box, Rect caret)
    {
        var viewport = box.CodeViewport;
        if (caret.Left < viewport.Left)
        {
            this.SetCodeOffset(box, box.CodeOffset + caret.Left - viewport.Left - this._bodyFontSize);
        }
        else if (caret.Right > viewport.Right)
        {
            this.SetCodeOffset(box, box.CodeOffset + caret.Right - viewport.Right + this._bodyFontSize);
        }
    }

    private void SetCodeOffset(MarkdownCanvasLayout.Box box, double offset)
    {
        var before = box.CodeOffset;
        box.CodeOffset = offset;
        if (box.CodeOffset == before)
        {
            return;
        }

        var index = this._layout?.CodeScrollBars.IndexOf(box) ?? -1;
        if (index >= 0 && index < this._codeScrollBars.Count)
        {
            this._codeScrollBars[index].Value = box.CodeOffset;
        }

        this.PositionInput();
        this._canvas?.Invalidate();
    }
}
