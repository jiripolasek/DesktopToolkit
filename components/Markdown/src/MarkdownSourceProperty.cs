// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Data;

namespace JPSoftworks.DesktopToolkit.Controls;

// WinUI removes a one-way binding when SetValue publishes a local edit.
internal sealed class MarkdownSourceProperty
{
    private readonly DependencyProperty _input;

    internal DependencyProperty Property { get; }

    [WinRT.DynamicWindowsRuntimeCast(typeof(FrameworkElement))]
    internal MarkdownSourceProperty(string name, Type type, Type owner, object? initial, PropertyChangedCallback changed)
    {
        this._input = DependencyProperty.Register(name + "BindingInput", type, owner, new PropertyMetadata(initial, this.InputChanged));
        this.Property = DependencyProperty.Register(
            name, type, owner, new PropertyMetadata(
                initial, (sender, args) =>
                {
                    var control = (FrameworkElement)sender;
                    if (control.GetBindingExpression(this._input) is not null && this.Output(control) is null)
                    {
                        control.ClearValue(this._input);
                    }

                    changed(sender, args);
                }));
    }

    internal void Publish(FrameworkElement control, object value)
    {
        var binding = control.GetBindingExpression(this.Property)?.ParentBinding;
        if (binding?.Source is MarkdownPublishedValue output)
        {
            output.Update(value);
            return;
        }

        if (binding is null || binding.Mode == BindingMode.TwoWay)
        {
            control.SetValue(this.Property, value);
            return;
        }

        // Keep the host binding in the same data context and namescope.
        control.SetBinding(this._input, binding);
        if (control.GetBindingExpression(this.Property)?.ParentBinding == binding)
        {
            control.SetBinding(
                this.Property,
                new Binding
                {
                    Source = new MarkdownPublishedValue(value),
                    Path = new(nameof(MarkdownPublishedValue.Value)),
                    Mode = BindingMode.OneWay,
                });
        }
    }

    private MarkdownPublishedValue? Output(FrameworkElement control)
    {
        return control.GetBindingExpression(this.Property)?.ParentBinding.Source as MarkdownPublishedValue;
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(FrameworkElement))]
    private void InputChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        var control = (FrameworkElement)sender;
        this.Output(control)?.Update(control.GetValue(this._input));
    }
}

[WinRT.GeneratedBindableCustomProperty]
internal sealed partial class MarkdownPublishedValue(object? value) : INotifyPropertyChanged
{
    public object? Value { get; private set; } = value;

    public event PropertyChangedEventHandler? PropertyChanged;

    internal void Update(object? value)
    {
        if (Equals(this.Value, value))
        {
            return;
        }

        this.Value = value;
        this.PropertyChanged?.Invoke(this, new(nameof(this.Value)));
    }
}
