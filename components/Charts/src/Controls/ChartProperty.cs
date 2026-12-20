// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;

namespace JPSoftworks.DesktopToolkit.Charts;

// WinUI resolves style setters and binding paths by the registered owner and property name.
internal static class ChartProperty
{
    [WinRT.DynamicWindowsRuntimeCast(typeof(FrameworkElement))]
    internal static PropertyMetadata Metadata(
        object? defaultValue,
        Func<DependencyObject, DependencyProperty?> counterpart,
        PropertyChangedCallback? changed = null)
    {
        return new(
            defaultValue, (target, args) =>
            {
                if (counterpart(target) is { } other && !Equals(target.GetValue(other), args.NewValue))
                {
                    Synchronize((FrameworkElement)target, args, other, defaultValue);
                }

                changed?.Invoke(target, args);
            });
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(FrameworkElement))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(Setter))]
    internal static void OnStyleChanged(DependencyObject target, DependencyProperty property)
    {
        var chart = (FrameworkElement)target;
        var mirrors = GetMirrors(chart);
        for (var style = chart.Style; style is not null && mirrors.Count != 0; style = style.BasedOn)
        {
            foreach (var item in style.Setters)
            {
                if (item is Setter { Property: { } key }
                    && mirrors.TryGetValue(key, out var source)
                    && chart.ReadLocalValue(source) == DependencyProperty.UnsetValue
                    && chart.GetBindingExpression(key) is null)
                {
                    // Release a copied default so WinUI can apply the new style on either spelling.
                    mirrors.Remove(key);
                    chart.ClearValue(key);
                }
            }
        }
    }

    private static Dictionary<DependencyProperty, DependencyProperty> GetMirrors(FrameworkElement chart)
    {
        return chart is ChartBase control ? control.PropertyMirrors : ((ChartRangeBase)chart).PropertyMirrors;
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(Setter))]
    internal static bool HasSetter(Style? style, DependencyProperty property)
    {
        for (; style is not null; style = style.BasedOn)
        {
            foreach (var item in style.Setters)
            {
                if (item is Setter setter && setter.Property == property)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static void Synchronize(
        FrameworkElement chart,
        DependencyPropertyChangedEventArgs args,
        DependencyProperty other,
        object? defaultValue)
    {
        var mirrors = GetMirrors(chart);
        var wasMirror = mirrors.Remove(args.Property);
        if (chart.ReadLocalValue(args.Property) == DependencyProperty.UnsetValue)
        {
            // An app style can explicitly choose the metadata default over the theme default.
            var styled = HasSetter(chart.Style, args.Property);
            var otherOverrides = !wasMirror
                                 && !mirrors.ContainsKey(other)
                                 && (chart.ReadLocalValue(other) != DependencyProperty.UnsetValue
                                     || (!styled && HasSetter(chart.Style, other)));
            if (chart.GetBindingExpression(other) is not null || otherOverrides)
            {
                mirrors[args.Property] = other;
                chart.SetValue(args.Property, chart.GetValue(other));
                return;
            }

            if (!styled && Equals(args.NewValue, defaultValue))
            {
                mirrors.Remove(other);
                chart.ClearValue(other);
                // Clearing a mirror may reveal a style without changing the styled property.
                if (!Equals(chart.GetValue(args.Property), chart.GetValue(other)))
                {
                    mirrors[args.Property] = other;
                    chart.SetValue(args.Property, chart.GetValue(other));
                }

                return;
            }
        }

        mirrors[other] = args.Property;
        chart.SetValue(other, args.NewValue);
    }
}
