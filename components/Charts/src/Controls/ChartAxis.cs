// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Charts;

/// <summary>Controls the visibility of chart grid lines or overrides it for one axis.</summary>
public enum ChartGridLineVisibility
{
    /// <summary>Inherit the chart setting on an axis, or use the default visible grid on a chart.</summary>
    Auto,

    /// <summary>Show the grid when the chart's axis presentation permits it.</summary>
    Visible,

    /// <summary>Hide the grid.</summary>
    Collapsed,
}

/// <summary>Immutable reference marks for a bindable axis.</summary>
public sealed class ChartAxisReferences
{
    /// <summary>Gets the reference lines in the supplied order.</summary>
    public IReadOnlyList<ChartReferenceLine> Lines { get; }

    /// <summary>Gets the reference bands in the supplied order.</summary>
    public IReadOnlyList<ChartReferenceBand> Bands { get; }

    /// <summary>Copies the supplied reference lines and bands.</summary>
    public ChartAxisReferences(IEnumerable<ChartReferenceLine>? lines = null, IEnumerable<ChartReferenceBand>? bands = null)
    {
        this.Lines = Copy(lines, nameof(lines));
        this.Bands = Copy(bands, nameof(bands));
    }

    private static IReadOnlyList<T> Copy<T>(IEnumerable<T>? source, string parameter)
        where T : class
    {
        var items = source?.ToArray() ?? [];
        if (Array.IndexOf(items, null) >= 0)
        {
            throw new ArgumentException("Supply non-null reference marks.", parameter);
        }

        return Array.AsReadOnly(items);
    }
}

/// <summary>Bindable settings for one axis. Assign the same instance to share updates between charts.</summary>
public sealed partial class ChartAxis : DependencyObject
{
    /// <summary>Identifies the <see cref="Minimum"/> dependency property.</summary>
    public static readonly DependencyProperty MinimumProperty = DependencyProperty.Register(
        nameof(Minimum), typeof(double), typeof(ChartAxis), new PropertyMetadata(double.NaN, OnChanged));

    /// <summary>Identifies the <see cref="Maximum"/> dependency property.</summary>
    public static readonly DependencyProperty MaximumProperty = DependencyProperty.Register(
        nameof(Maximum), typeof(double), typeof(ChartAxis), new PropertyMetadata(double.NaN, OnChanged));

    /// <summary>Identifies the <see cref="BoundsMode"/> dependency property.</summary>
    public static readonly DependencyProperty BoundsModeProperty = DependencyProperty.Register(
        nameof(BoundsMode), typeof(ChartAxisBoundsMode), typeof(ChartAxis), new PropertyMetadata(ChartAxisBoundsMode.Automatic, OnChanged));

    /// <summary>Identifies the <see cref="LabelFormat"/> dependency property.</summary>
    public static readonly DependencyProperty LabelFormatProperty = DependencyProperty.Register(
        nameof(LabelFormat), typeof(string), typeof(ChartAxis), new PropertyMetadata(null, OnChanged));

    /// <summary>Identifies the <see cref="LabelOpacity"/> dependency property.</summary>
    public static readonly DependencyProperty LabelOpacityProperty = DependencyProperty.Register(
        nameof(LabelOpacity), typeof(double), typeof(ChartAxis), new PropertyMetadata(1d, OnChanged));

    /// <summary>Identifies the <see cref="LabelVisibility"/> dependency property.</summary>
    public static readonly DependencyProperty LabelVisibilityProperty = DependencyProperty.Register(
        nameof(LabelVisibility), typeof(Visibility), typeof(ChartAxis), new PropertyMetadata(Visibility.Visible, OnChanged));

    /// <summary>Identifies the <see cref="AxisLineVisibility"/> dependency property.</summary>
    public static readonly DependencyProperty AxisLineVisibilityProperty = DependencyProperty.Register(
        nameof(AxisLineVisibility), typeof(Visibility), typeof(ChartAxis), new PropertyMetadata(Visibility.Visible, OnChanged));

    /// <summary>Identifies the <see cref="GridLineVisibility"/> dependency property.</summary>
    public static readonly DependencyProperty GridLineVisibilityProperty = DependencyProperty.Register(
        nameof(GridLineVisibility), typeof(ChartGridLineVisibility), typeof(ChartAxis),
        new PropertyMetadata(ChartGridLineVisibility.Auto, OnChanged));

    /// <summary>Identifies the <see cref="References"/> dependency property.</summary>
    public static readonly DependencyProperty ReferencesProperty = DependencyProperty.Register(
        nameof(References), typeof(ChartAxisReferences), typeof(ChartAxis), new PropertyMetadata(null, OnChanged));

    /// <summary>Identifies the <see cref="TickFormatter"/> dependency property.</summary>
    public static readonly DependencyProperty TickFormatterProperty = DependencyProperty.Register(
        nameof(TickFormatter), typeof(Func<double, string>), typeof(ChartAxis), new PropertyMetadata(null, OnChanged));

    /// <summary>Identifies the <see cref="TimeTickFormatter"/> dependency property.</summary>
    public static readonly DependencyProperty TimeTickFormatterProperty = DependencyProperty.Register(
        nameof(TimeTickFormatter), typeof(Func<DateTimeOffset, string>), typeof(ChartAxis), new PropertyMetadata(null, OnChanged));

    private readonly List<Subscription> _subscriptions = [];
    private ChartAxisOptions? _snapshot;

    /// <summary>The numeric lower bound, or NaN to calculate it automatically.</summary>
    public double Minimum
    {
        get => (double)this.GetValue(MinimumProperty);
        set => this.SetValue(MinimumProperty, value);
    }

    /// <summary>The numeric upper bound, or NaN to calculate it automatically.</summary>
    public double Maximum
    {
        get => (double)this.GetValue(MaximumProperty);
        set => this.SetValue(MaximumProperty, value);
    }

    /// <summary>The policy for automatic numeric bounds.</summary>
    public ChartAxisBoundsMode BoundsMode
    {
        get => (ChartAxisBoundsMode)this.GetValue(BoundsModeProperty);
        set => this.SetValue(BoundsModeProperty, value);
    }

    /// <summary>The axis tick format. Null follows the chart format.</summary>
    public string? LabelFormat
    {
        get => (string?)this.GetValue(LabelFormatProperty);
        set => this.SetValue(LabelFormatProperty, value);
    }

    /// <summary>Tick label opacity from zero to one.</summary>
    public double LabelOpacity
    {
        get => (double)this.GetValue(LabelOpacityProperty);
        set => this.SetValue(LabelOpacityProperty, value);
    }

    /// <summary>Whether the axis displays tick labels.</summary>
    public Visibility LabelVisibility
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(Visibility))]
        get => (Visibility)this.GetValue(LabelVisibilityProperty);
        set => this.SetValue(LabelVisibilityProperty, value);
    }

    /// <summary>Whether the axis displays its baseline.</summary>
    public Visibility AxisLineVisibility
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(Visibility))]
        get => (Visibility)this.GetValue(AxisLineVisibilityProperty);
        set => this.SetValue(AxisLineVisibilityProperty, value);
    }

    /// <summary>The grid line override. Auto follows the chart setting.</summary>
    public ChartGridLineVisibility GridLineVisibility
    {
        get => (ChartGridLineVisibility)this.GetValue(GridLineVisibilityProperty);
        set => this.SetValue(GridLineVisibilityProperty, value);
    }

    /// <summary>Gets or sets the reference lines and bands for this axis.</summary>
    public ChartAxisReferences? References
    {
        get => (ChartAxisReferences?)this.GetValue(ReferencesProperty);
        set => this.SetValue(ReferencesProperty, value);
    }

    /// <summary>The numeric tick formatter. Null uses the label format.</summary>
    public Func<double, string>? TickFormatter
    {
        get => (Func<double, string>?)this.GetValue(TickFormatterProperty);
        set => this.SetValue(TickFormatterProperty, value);
    }

    /// <summary>The time tick formatter, which receives absolute UTC timestamps.</summary>
    public Func<DateTimeOffset, string>? TimeTickFormatter
    {
        get => (Func<DateTimeOffset, string>?)this.GetValue(TimeTickFormatterProperty);
        set => this.SetValue(TimeTickFormatterProperty, value);
    }

    internal ChartAxisOptions Snapshot => this._snapshot ??= this.CreateSnapshot();

    private ChartAxisOptions CreateSnapshot()
    {
        double? min = double.IsFinite(this.Minimum) && this.Minimum < double.MaxValue ? this.Minimum : null;
        double? max = double.IsFinite(this.Maximum) && this.Maximum > double.MinValue ? this.Maximum : null;
        // A pair of bindings can update in either order. Never render an inverted range.
        if (min >= max)
        {
            min = max = null;
        }

        bool? grid = this.GridLineVisibility switch
        {
            ChartGridLineVisibility.Visible => true,
            ChartGridLineVisibility.Collapsed => false,
            _ => null,
        };
        return new ChartAxisOptions(min, max, this.LabelFormat, grid, this.LabelVisibility == Visibility.Visible)
        {
            BoundsMode = this.BoundsMode,
            ShowAxisLine = this.AxisLineVisibility == Visibility.Visible,
            LabelOpacity = double.IsFinite(this.LabelOpacity) ? Math.Clamp(this.LabelOpacity, 0, 1) : 1,
            ReferenceLines = this.References?.Lines ?? [],
            ReferenceBands = this.References?.Bands ?? [],
            TickFormatter = this.TickFormatter,
            TimeTickFormatter = this.TimeTickFormatter,
        };
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(Control))]
    internal static PropertyMetadata Metadata(Action<Control, DependencyProperty> refresh)
    {
        return new(
            null, (sender, args) =>
            {
                var owner = (Control)sender;
                if (args.OldValue is ChartAxis previous)
                {
                    previous._subscriptions.RemoveAll(s => !s.Owner.TryGetTarget(out var target)
                                                           || (target == owner && s.Property == args.Property));
                }

                if (args.NewValue is ChartAxis current)
                {
                    current._subscriptions.Add(new(new(owner), args.Property, refresh));
                }

                refresh(owner, args.Property);
            });
    }

    private static void OnChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        var axis = (ChartAxis)sender;
        axis._snapshot = null;
        foreach (var subscription in axis._subscriptions.ToArray())
        {
            if (!subscription.Owner.TryGetTarget(out var owner))
            {
                axis._subscriptions.Remove(subscription);
            }
            else if (ReferenceEquals(owner.GetValue(subscription.Property), axis))
            {
                subscription.Refresh(owner, subscription.Property);
            }
        }
    }

    private sealed record Subscription(
        WeakReference<Control> Owner,
        DependencyProperty Property,
        Action<Control, DependencyProperty> Refresh);
}
