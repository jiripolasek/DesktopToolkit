// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>Resolves the requested surface dimensions at opening.</summary>
internal readonly struct DialogSizing
{
    internal double MinWidth { get; }
    internal double MaxWidth { get; }
    internal double MinHeight { get; }
    internal double MaxHeight { get; }
    internal double ResizeMaxWidth { get; }
    internal double ResizeMaxHeight { get; }
    internal bool AutoHeight { get; }
    internal double InitialHeight => this.AutoHeight ? Math.Min(520, this.MaxHeight) : this.MaxHeight;

    internal DialogSizing(ContentDialog dialog)
    {
        var toolkit = dialog as Dialog;
        var width = Dimension(toolkit?.DialogWidth ?? dialog.Width, double.NaN);
        var height = Dimension(toolkit?.DialogHeight ?? dialog.Height, double.NaN);
        var minWidth = Dimension(toolkit?.MinDialogWidth ?? dialog.MinWidth, 0);
        var minHeight = Dimension(toolkit?.MinDialogHeight ?? dialog.MinHeight, 0);
        var maxWidth = Dimension(toolkit?.MaxDialogWidth ?? dialog.MaxWidth, double.PositiveInfinity);
        var maxHeight = Dimension(toolkit?.MaxDialogHeight ?? dialog.MaxHeight, double.PositiveInfinity);

        // Only explicit maxima limit manual resizing.
        this.ResizeMaxWidth = Math.Max(minWidth, maxWidth);
        this.ResizeMaxHeight = Math.Max(minHeight, maxHeight);
        var autoWidth = double.IsNaN(width);
        this.AutoHeight = double.IsNaN(height);
        var defaultWidth = toolkit is { IsForm: true } ? 400 : 320;
        var limit = autoWidth && !double.IsFinite(maxWidth) ? DefaultMaxWidth(dialog) : maxWidth;
        this.MaxWidth = Math.Max(minWidth, autoWidth ? limit : Math.Min(width, limit));
        this.MinWidth = autoWidth ? Math.Min(Math.Max(minWidth, defaultWidth), this.MaxWidth) : this.MaxWidth;
        this.MaxHeight = Math.Max(minHeight, this.AutoHeight ? maxHeight : Math.Min(height, maxHeight));
        this.MinHeight = this.AutoHeight ? minHeight : this.MaxHeight;

        static double Dimension(double value, double fallback) => value >= 0 && double.IsFinite(value) ? value : fallback;
    }

    private static double DefaultMaxWidth(Control control)
    {
        const string key = "ContentDialogMaxWidth";
        if ((control.Resources.TryGetValue(key, out var value) || Application.Current.Resources.TryGetValue(key, out value))
            && value is double width && double.IsFinite(width) && width > 0)
        {
            return width;
        }

        return 548;
    }

    internal void FitPopup(Border surface, Size bounds)
    {
        surface.MaxWidth = Math.Min(this.MaxWidth, Math.Max(0, bounds.Width - 32));
        surface.MaxHeight = Math.Min(this.MaxHeight, Math.Max(0, bounds.Height - 32));
        surface.MinWidth = Math.Min(this.MinWidth, surface.MaxWidth);
        surface.MinHeight = Math.Min(this.MinHeight, surface.MaxHeight);
    }
}
