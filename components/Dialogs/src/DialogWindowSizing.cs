// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>Fits the in-place surface to an owned window and limits manual resizing.</summary>
internal sealed partial class DialogWindowSizing : IDisposable
{
    private readonly List<Action> _restore = [];

    [WinRT.DynamicWindowsRuntimeCast(typeof(OverlappedPresenter))]
    internal void LimitResize(XamlRoot root, AppWindow window, double captionHeight, DialogSizing size)
    {
        if ((double.IsFinite(size.ResizeMaxWidth) || double.IsFinite(size.ResizeMaxHeight))
            && window.Presenter is OverlappedPresenter presenter)
        {
            var scale = 0d;
            UpdateLimits(root, null);
            root.Changed += UpdateLimits;
            this._restore.Add(() => root.Changed -= UpdateLimits);

            void UpdateLimits(XamlRoot sender, XamlRootChangedEventArgs? args)
            {
                if (scale == sender.RasterizationScale)
                {
                    return;
                }

                scale = sender.RasterizationScale;
                var frame = window.Size;
                var client = window.ClientSize;
                if (double.IsFinite(size.ResizeMaxWidth))
                {
                    presenter.PreferredMaximumWidth = ToPixels(size.ResizeMaxWidth, frame.Width - client.Width);
                }

                if (double.IsFinite(size.ResizeMaxHeight))
                {
                    presenter.PreferredMaximumHeight = ToPixels(size.ResizeMaxHeight + captionHeight, frame.Height - client.Height);
                }
            }

            int ToPixels(double dips, int border) => (int)Math.Clamp(Math.Ceiling(dips * scale) + border, 1, int.MaxValue);
        }
    }

    internal void StretchSurface(Border surface)
    {
        this.Override(surface, FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Stretch);
        this.Override(surface, FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Stretch);
        this.Override(surface, FrameworkElement.MinWidthProperty, 0d);
        this.Override(surface, FrameworkElement.MinHeightProperty, 0d);
        this.Override(surface, FrameworkElement.MaxWidthProperty, double.PositiveInfinity);
        this.Override(surface, FrameworkElement.MaxHeightProperty, double.PositiveInfinity);
    }

    internal void IgnoreInheritedSizes(Dialog dialog)
    {
        // The window uses the dialog size properties. The outer control must fill its host.
        Reset(FrameworkElement.WidthProperty, double.NaN);
        Reset(FrameworkElement.HeightProperty, double.NaN);
        Reset(FrameworkElement.MinWidthProperty, 0d);
        Reset(FrameworkElement.MinHeightProperty, 0d);
        Reset(FrameworkElement.MaxWidthProperty, double.PositiveInfinity);
        Reset(FrameworkElement.MaxHeightProperty, double.PositiveInfinity);

        void Reset(DependencyProperty property, double value)
        {
            if (!value.Equals(dialog.GetValue(property)))
            {
                this.Override(dialog, property, value);
            }
        }
    }

    internal void FitNativeDialog(ContentDialog dialog, FrameworkElement container, FrameworkElement body, DialogSizing size)
    {
        // A stock ContentDialog carries its constraints on the outer control even after a manual resize.
        this.Override(dialog, FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Left);
        if (!size.AutoHeight)
        {
            this.Override(dialog, FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Top);
        }

        this.Override(container, FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Left);
        this.Override(container, FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Top);
        this.Override(container, FrameworkElement.WidthProperty, double.NaN);
        this.Override(container, FrameworkElement.HeightProperty, double.NaN);
        this.Override(container, FrameworkElement.MarginProperty, new Thickness(0));
        body.SizeChanged += FitContainer;
        this._restore.Add(() => body.SizeChanged -= FitContainer);
        FitContainer(body, null);

        void FitContainer(object sender, SizeChangedEventArgs? args)
        {
            var autoHeight = size.AutoHeight && body.ActualHeight >= size.MinHeight;
            container.Width = body.ActualWidth;
            container.VerticalAlignment = autoHeight ? VerticalAlignment.Stretch : VerticalAlignment.Top;
            container.Height = autoHeight ? double.NaN : body.ActualHeight;
            container.Margin = new Thickness(0, 0,
                ExtraSpace(dialog.Width, dialog.MaxWidth, container.Width),
                ExtraSpace(dialog.Height, dialog.MaxHeight, container.Height));
        }

        static double ExtraSpace(double requested, double maximum, double available) =>
            double.IsNaN(available) ? 0 : Math.Min(0, Math.Min(double.IsNaN(requested) ? maximum : requested, maximum) - available);
    }

    private void Override(FrameworkElement control, DependencyProperty property, object value)
    {
        var binding = control.GetBindingExpression(property)?.ParentBinding;
        var local = control.ReadLocalValue(property);
        if (binding is not null)
        {
            // Do not write host dimensions back through a two-way binding.
            control.ClearValue(property);
        }

        this._restore.Add(() =>
        {
            if (binding is not null)
            {
                control.SetBinding(property, binding);
            }
            else if (local == DependencyProperty.UnsetValue)
            {
                control.ClearValue(property);
            }
            else
            {
                control.SetValue(property, local);
            }
        });
        control.SetValue(property, value);
    }

    public void Dispose()
    {
        foreach (var restore in this._restore)
        {
            restore();
        }
    }
}
