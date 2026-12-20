// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Numerics;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using Windows.UI;
using Windows.UI.ViewManagement;

namespace JPSoftworks.DesktopToolkit.Charts;

// LiveAreaGraph draws on a worker thread. Keep all XAML objects out of its render snapshot.
internal sealed record ChartCanvasLabelStyle(
    ChartLabelMode Mode,
    ChartLabelPosition Position,
    string? Format,
    string Suffix,
    string Family,
    float FontSize,
    string Language,
    bool Mirror,
    Color Text,
    Color? Backdrop)
{
    internal string?[]? Captions { get; init; }

    internal string? Caption(string name, double value)
    {
        return ChartLabel.Compose(this.Mode, name, ChartInspectorPresenter.FormatValue(value, this.Format) + this.Suffix);
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(SolidColorBrush))]
    internal static ChartCanvasLabelStyle? Capture(
        ChartBase owner,
        UISettings settings,
        bool highContrast,
        string? valueFormat,
        string suffix = "")
    {
        if (owner.DataLabel is not { Visible: true } labels)
        {
            return null;
        }

        var family = owner.FontFamily.Source;
        var dark = owner.ActualTheme == ElementTheme.Dark;
        var foreground = dark ? Microsoft.UI.Colors.White : Microsoft.UI.Colors.Black;
        if (highContrast)
        {
            foreground = settings.UIElementColor(UIElementType.WindowText);
        }
        else if (labels.TextColor is { } explicitColor)
        {
            foreground = explicitColor;
        }
        else if (labels.ContrastMode == ChartLabelContrastMode.Foreground && owner.Foreground is SolidColorBrush brush)
        {
            foreground = ChartColorSet.Fade(brush.Color, brush.Opacity);
        }

        Color? background = highContrast ? settings.UIElementColor(UIElementType.Window) :
            labels.ContrastMode == ChartLabelContrastMode.Auto ? HierarchyChartPalette.Surface(owner.ActualTheme) : null;
        return new(
            labels.Mode, labels.Position, labels.ValueFormat ?? valueFormat, labels.ValueFormat is null ? suffix : "",
            family == "XamlAutoFontFamily" ? "Segoe UI" : family, (float)(labels.Size(owner) * settings.TextScaleFactor), owner.Language,
            owner.FlowDirection == FlowDirection.RightToLeft, foreground, background);
    }
}

internal sealed partial class ChartCanvasLabels(ChartCanvasLabelStyle style, Rect bounds) : IDisposable
{
    private readonly ChartLabelLayout _labels = new();

    private readonly CanvasTextFormat _format = new()
    {
        FontFamily = style.Family,
        FontSize = style.FontSize,
        LocaleName = style.Language,
        Direction = style.Mirror ? CanvasTextDirection.RightToLeftThenTopToBottom : CanvasTextDirection.LeftToRightThenTopToBottom,
        WordWrapping = CanvasWordWrapping.NoWrap,
        HorizontalAlignment = CanvasHorizontalAlignment.Center,
        VerticalAlignment = CanvasVerticalAlignment.Center,
    };

    public void Dispose()
    {
        this._format.Dispose();
    }

    public void Draw(
        CanvasDrawingSession session,
        Vector2 point,
        string name,
        double value,
        ChartLabelPosition preferred,
        string? customText = null)
    {
        var caption = customText ?? style.Caption(name, value);
        if (string.IsNullOrEmpty(caption) || bounds.Width <= 0 || bounds.Height < style.FontSize)
        {
            return;
        }

        using var layout = new CanvasTextLayout(session, caption, this._format, (float)bounds.Width, (float)bounds.Height);
        var ink = layout.DrawBounds;
        var size = new Size(Math.Ceiling(ink.Width) + 8, Math.Ceiling(ink.Height) + 6);
        var mark = new Rect(point.X, point.Y, 0, 0);
        if (this._labels.Place(mark, bounds, size, style.Position, preferred) is not { } area)
        {
            return;
        }

        if (style.Backdrop is { } color)
        {
            session.FillRoundedRectangle(area, 3, 3, color);
        }

        var transform = session.Transform;
        try
        {
            if (style.Mirror)
            {
                session.Transform = Matrix3x2.CreateScale(-1, 1, new Vector2((float)(area.X + area.Width / 2), 0)) * transform;
            }

            session.DrawTextLayout(layout, (float)(area.X + 4 - ink.Left), (float)(area.Y + 3 - ink.Top), style.Text);
        }
        finally
        {
            session.Transform = transform;
        }
    }
}
