// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>Associates a template with an editor key.</summary>
public sealed partial class PropertyEditorDefinition : DependencyObject
{
    internal event EventHandler? Changed;

    /// <summary>Identifies the <see cref="Key"/> dependency property.</summary>
    public static readonly DependencyProperty KeyProperty = DependencyProperty.Register(
        nameof(Key), typeof(string), typeof(PropertyEditorDefinition), new PropertyMetadata(string.Empty, OnChanged));

    /// <summary>Identifies the <see cref="EditorTemplate"/> dependency property.</summary>
    public static readonly DependencyProperty EditorTemplateProperty = DependencyProperty.Register(
        nameof(EditorTemplate), typeof(DataTemplate), typeof(PropertyEditorDefinition), new PropertyMetadata(null, OnChanged));

    /// <summary>Gets or sets the key matched against a property's EditorKey.</summary>
    public string Key { get => (string)this.GetValue(KeyProperty); set => this.SetValue(KeyProperty, value); }

    /// <summary>Gets or sets the template that receives the entry as its data context.</summary>
    public DataTemplate? EditorTemplate
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(DataTemplate))]
        get => (DataTemplate?)this.GetValue(EditorTemplateProperty);
        set => this.SetValue(EditorTemplateProperty, value);
    }

    private static void OnChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        ((PropertyEditorDefinition)sender).Changed?.Invoke(sender, EventArgs.Empty);
    }
}
