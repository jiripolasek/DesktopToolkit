// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation.Metadata;

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>Specifies the content of data labels.</summary>
public enum ChartLabelMode
{
    /// <summary>Hide data labels.</summary>
    None,

    /// <summary>Show the formatted value.</summary>
    Value,

    /// <summary>Show the name or category, when available.</summary>
    Label,

    /// <summary>Show the name and formatted value, or just the value when unnamed.</summary>
    LabelAndValue,
}

/// <summary>Configures data labels independently of axes, legends and inspection.</summary>
[CreateFromString(MethodName = nameof(Parse))]
public sealed partial class ChartLabel : DependencyObject
{
    /// <summary>Identifies the <see cref="IsVisible"/> dependency property.</summary>
    public static readonly DependencyProperty IsVisibleProperty = DependencyProperty.Register(
        nameof(IsVisible), typeof(bool), typeof(ChartLabel), new PropertyMetadata(true, OnChanged));

    /// <summary>Identifies the <see cref="Mode"/> dependency property.</summary>
    public static readonly DependencyProperty ModeProperty = DependencyProperty.Register(
        nameof(Mode), typeof(ChartLabelMode), typeof(ChartLabel), new PropertyMetadata(ChartLabelMode.Value, OnChanged));

    /// <summary>Identifies the <see cref="Position"/> dependency property.</summary>
    public static readonly DependencyProperty PositionProperty = DependencyProperty.Register(
        nameof(Position), typeof(ChartLabelPosition), typeof(ChartLabel), new PropertyMetadata(ChartLabelPosition.Auto, OnChanged));

    /// <summary>Identifies the <see cref="Formatter"/> dependency property.</summary>
    public static readonly DependencyProperty FormatterProperty = DependencyProperty.Register(
        nameof(Formatter), typeof(ChartValueFormatter), typeof(ChartLabel), new PropertyMetadata(null, OnChanged));

    /// <summary>Identifies the <see cref="ValueFormat"/> dependency property.</summary>
    public static readonly DependencyProperty ValueFormatProperty = DependencyProperty.Register(
        nameof(ValueFormat), typeof(string), typeof(ChartLabel), new PropertyMetadata(null, OnChanged));

    /// <summary>Identifies the <see cref="FontSize"/> dependency property.</summary>
    public static readonly DependencyProperty FontSizeProperty = DependencyProperty.Register(
        nameof(FontSize), typeof(double), typeof(ChartLabel), new PropertyMetadata(double.NaN, OnChanged));

    /// <summary>Identifies the <see cref="ContrastMode"/> dependency property.</summary>
    public static readonly DependencyProperty ContrastModeProperty = DependencyProperty.Register(
        nameof(ContrastMode), typeof(ChartLabelContrastMode), typeof(ChartLabel),
        new PropertyMetadata(ChartLabelContrastMode.Auto, OnChanged));

    internal static readonly DependencyProperty RevisionProperty = DependencyProperty.RegisterAttached(
        "LabelRevision", typeof(int), typeof(ChartLabel), new PropertyMetadata(0));

    private readonly List<WeakReference<Control>> _owners = [];

    /// <summary>Gets or sets whether to show labels without changing their mode or position. Defaults to true.</summary>
    /// <remarks>A mode or position of None always hides the labels.</remarks>
    public bool IsVisible
    {
        get => (bool)this.GetValue(IsVisibleProperty);
        set => this.SetValue(IsVisibleProperty, value);
    }

    /// <summary>Gets or sets the text shown on each mark. The default is Value.</summary>
    public ChartLabelMode Mode
    {
        get => (ChartLabelMode)this.GetValue(ModeProperty);
        set => this.SetValue(ModeProperty, value);
    }

    /// <summary>Gets or sets placement relative to the mark. Auto chooses a position that fits.</summary>
    public ChartLabelPosition Position
    {
        get => (ChartLabelPosition)this.GetValue(PositionProperty);
        set => this.SetValue(PositionProperty, value);
    }

    /// <summary>Gets or sets the caption formatter. Return null to retain the default text.</summary>
    public ChartValueFormatter? Formatter
    {
        get => (ChartValueFormatter?)this.GetValue(FormatterProperty);
        set => this.SetValue(FormatterProperty, value);
    }

    /// <summary>Gets or sets the numeric format. Null uses the chart's value format.</summary>
    public string? ValueFormat
    {
        get => (string?)this.GetValue(ValueFormatProperty);
        set => this.SetValue(ValueFormatProperty, value);
    }

    /// <summary>Gets or sets the text size in effective pixels. The default, NaN, inherits the chart font size.</summary>
    public double FontSize
    {
        get => (double)this.GetValue(FontSizeProperty);
        set => this.SetValue(FontSizeProperty, value);
    }

    /// <summary>Gets or sets the label contrast strategy. High contrast takes precedence.</summary>
    public ChartLabelContrastMode ContrastMode
    {
        get => (ChartLabelContrastMode)this.GetValue(ContrastModeProperty);
        set => this.SetValue(ContrastModeProperty, value);
    }

    internal Windows.UI.Color? TextColor => this.ContrastMode switch
    {
        ChartLabelContrastMode.Light => Microsoft.UI.Colors.White,
        ChartLabelContrastMode.Dark => Microsoft.UI.Colors.Black,
        _ => null,
    };

    internal bool Visible => this.IsVisible && this.Mode != ChartLabelMode.None && this.Position != ChartLabelPosition.None;

    /// <summary>Parses a label mode on the UI thread. Names are case-insensitive.</summary>
    /// <param name="text">Value, Label, LabelAndValue or None.</param>
    /// <returns>A new label with the requested mode.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is null.</exception>
    /// <exception cref="FormatException">The name is unknown.</exception>
    public static ChartLabel Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return ChartValueParser.EnumName<ChartLabelMode>(text) is { } mode
            ? new ChartLabel { Mode = mode }
            : throw new FormatException($"Unknown chart label mode '{text}'. Use Value, Label, LabelAndValue or None.");
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(Control))]
    internal static void OnDataLabelChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        var owner = (Control)sender;
        // A Sankey chart can still reference the same label through another property.
        if (args.OldValue is ChartLabel previous && !previous.IsUsedBy(owner))
        {
            previous._owners.RemoveAll(item => !item.TryGetTarget(out var target) || target == owner);
        }

        if (args.NewValue is ChartLabel current)
        {
            current._owners.RemoveAll(item => !item.TryGetTarget(out var target) || target == owner);
            current._owners.Add(new(owner));
        }

        Invalidate(owner);
    }

    private bool IsUsedBy(Control owner)
    {
        return owner is SankeyChart chart && (chart.DataLabel == this || chart.NodeLabel == this || chart.LinkLabel == this);
    }

    private static void OnChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        var label = (ChartLabel)sender;
        if (label._owners.Count == 0)
        {
            return;
        }

        // A redraw can replace a shared label during a callback.
        foreach (var item in label._owners.ToArray())
        {
            if (item.TryGetTarget(out var owner))
            {
                Invalidate(owner);
            }
            else
            {
                label._owners.Remove(item);
            }
        }
    }

    private static void Invalidate(Control owner)
    {
        owner.SetValue(RevisionProperty, (int)owner.GetValue(RevisionProperty) + 1);
    }

    internal static bool IsValidFontSize(double size)
    {
        return size is > 0 and <= 4096;
    }

    internal double Size(Control owner)
    {
        return IsValidFontSize(this.FontSize) ? this.FontSize : owner.FontSize;
    }

    internal static ChartLabelMode AutomaticMode(ChartLabel? labels, ChartLabelMode fallback)
    {
        return labels switch
        {
            null => fallback,
            { IsVisible: true, Position: ChartLabelPosition.Auto } => labels.Mode,
            _ => ChartLabelMode.None,
        };
    }

    internal string? Format(string? name, double value, string? format, ChartDataPoint? point = null)
    {
        return this.Caption(name, ChartInspectorPresenter.FormatValue(value, this.ValueFormat ?? format), point);
    }

    internal string? Caption(string? name, string value, ChartDataPoint? point)
    {
        var text = Compose(this.Mode, name, value);
        return point is not null && this.Visible ? this.Formatter?.Invoke(point, text ?? string.Empty) ?? text : text;
    }

    internal static string? Compose(ChartLabelMode mode, string? name, string value)
    {
        var label = string.IsNullOrWhiteSpace(name) ? null : name.ReplaceLineEndings(" ");
        return mode switch
        {
            ChartLabelMode.Label => label,
            ChartLabelMode.LabelAndValue when label is not null => label + "\n" + value,
            ChartLabelMode.Value or ChartLabelMode.LabelAndValue => value,
            _ => null,
        };
    }
}
