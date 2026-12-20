// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Windows.Foundation;

namespace JPSoftworks.DesktopToolkit.Controls;

public sealed partial class MarkdownEditor
{
    private DispatcherTimer? _hintDelay;
    private ToolTip? _inlineHint;
    private (int Offset, string Text)? _hintTarget;

    internal string? VisibleInlineHint => this._inlineHint is { IsOpen: true } tip ? tip.Content as string : null;

    private void UpdateInlineHint(CanvasMarkup mark)
    {
        if (this._pointer is not null
            || this._openMenus.Count > 0
            || !this.IsLoaded
            || mark.Hint(this.Configuration) is not { Length: > 0 } text)
        {
            this.HideInlineHint();
            return;
        }

        if (this._hintTarget == (mark.From, text))
        {
            return;
        }

        this.HideInlineHint();
        this._hintTarget = (mark.From, text);
        if (this._hintDelay is null)
        {
            this._hintDelay = new DispatcherTimer();
            this._hintDelay.Tick += this.ShowInlineHint;
        }

        this._hintDelay.Interval = TimeSpan.FromMilliseconds(Math.Max(1u, this._clickSettings.MouseHoverTime));
        this._hintDelay.Start();
    }

    private void ShowInlineHint(object? sender, object args)
    {
        this._hintDelay!.Stop();
        if (this._hintTarget is not { } target
            || this._mouseViewport is not { } point
            || !this.IsLoaded
            || this._pointer is not null
            || this._openMenus.Count > 0
            || !this.InViewport(point))
        {
            return;
        }

        this._inlineHint ??= new ToolTip { Placement = PlacementMode.Bottom };
        ToolTipService.SetToolTip(this._scroll, this._inlineHint);
        this._inlineHint.PlacementRect = new Rect(point.X, point.Y, 1, 16);
        this._inlineHint.Content = target.Text;
        this._inlineHint.IsOpen = true;
    }

    private void HideInlineHint()
    {
        if (this._hintTarget is null)
        {
            return;
        }

        this._hintTarget = null;
        this._hintDelay?.Stop();
        if (this._inlineHint is { } tip)
        {
            tip.IsOpen = false;
            ToolTipService.SetToolTip(this._scroll, null);
            tip.Content = null;
        }
    }
}
