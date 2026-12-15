// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Windows.System;

namespace JPSoftworks.DesktopToolkit.Controls;

/// <summary>Displays a keyboard shortcut as a row of keycaps.</summary>
[TemplatePart(Name = "PART_Keys", Type = typeof(Panel))]
public sealed partial class ShortcutPresenter : Control
{
    private Panel? _keys;
    private (VirtualKey Key, VirtualKeyModifiers Modifiers, KeyVisualState State)? _capturePreview;

    /// <summary>Identifies the <see cref="Shortcut"/> dependency property.</summary>
    public static DependencyProperty ShortcutProperty { get; } = DependencyProperty.Register(
        nameof(Shortcut), typeof(KeyboardShortcut), typeof(ShortcutPresenter), new PropertyMetadata(null, OnShortcutChanged));

    /// <summary>Identifies the <see cref="KeycapStyle"/> dependency property.</summary>
    public static DependencyProperty KeycapStyleProperty { get; } = DependencyProperty.Register(
        nameof(KeycapStyle), typeof(Style), typeof(ShortcutPresenter), new PropertyMetadata(null, OnKeycapStyleChanged));

    /// <summary>Identifies the <see cref="KeySpacing"/> dependency property.</summary>
    public static DependencyProperty KeySpacingProperty { get; } = DependencyProperty.Register(
        nameof(KeySpacing), typeof(double), typeof(ShortcutPresenter), new PropertyMetadata(4d));

    /// <summary>Gets or sets the gap between adjacent keycaps in device-independent pixels. The default is 4.</summary>
    public double KeySpacing
    {
        get => (double)this.GetValue(KeySpacingProperty);
        set => this.SetValue(KeySpacingProperty, value);
    }

    /// <summary>Gets or sets the shortcut to display. Null clears the presenter.</summary>
    public KeyboardShortcut? Shortcut
    {
        get => (KeyboardShortcut?)this.GetValue(ShortcutProperty);
        set => this.SetValue(ShortcutProperty, value);
    }

    /// <summary>Gets or sets one style for all keycaps in the chord. Null uses the implicit KeyVisual style in scope.</summary>
    public Style? KeycapStyle
    {
        [WinRT.DynamicWindowsRuntimeCast(typeof(Style))]
        get => (Style?)this.GetValue(KeycapStyleProperty);
        set => this.SetValue(KeycapStyleProperty, value);
    }

    /// <summary>Creates a display-only shortcut presenter.</summary>
    public ShortcutPresenter()
    {
        this.DefaultStyleKey = typeof(ShortcutPresenter);
    }

    /// <inheritdoc />
    [WinRT.DynamicWindowsRuntimeCast(typeof(Panel))]
    protected override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        this._keys = this.GetTemplateChild("PART_Keys") as Panel;
        this.UpdateKeys();
    }

    internal void SetCapturePreview(VirtualKey key, VirtualKeyModifiers modifiers, KeyVisualState state)
    {
        var preview = (key, modifiers, state);
        if (this._capturePreview != preview)
        {
            this._capturePreview = preview;
            this.UpdateKeys();
        }
    }

    /// <inheritdoc />
    protected override AutomationPeer OnCreateAutomationPeer()
    {
        return new ShortcutPresenterAutomationPeer(this);
    }

    private static void OnShortcutChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        var presenter = (ShortcutPresenter)sender;
        presenter.UpdateKeys();
        if (string.IsNullOrEmpty(AutomationProperties.GetName(presenter))
            && FrameworkElementAutomationPeer.FromElement(presenter) is AutomationPeer peer)
        {
            var previousName = (args.OldValue as KeyboardShortcut)?.ToString() ?? string.Empty;
            var newName = presenter.Shortcut?.ToString() ?? string.Empty;
            if (previousName != newName)
            {
                peer.RaisePropertyChangedEvent(AutomationElementIdentifiers.NameProperty, previousName, newName);
            }
        }
    }

    private static void OnKeycapStyleChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        var presenter = (ShortcutPresenter)sender;
        if (presenter._keys is not { } keys)
        {
            return;
        }

        var style = presenter.KeycapStyle;
        foreach (var keycap in keys.Children.OfType<KeyVisual>())
        {
            if (style is not null)
            {
                keycap.Style = style;
            }
            else
            {
                keycap.ClearValue(StyleProperty);
            }
        }
    }

    private void UpdateKeys()
    {
        if (this._keys is null)
        {
            return;
        }

        var shortcut = this.Shortcut;
        var (key, modifiers, state) = this._capturePreview
                                      ?? (shortcut?.Key ?? VirtualKey.None, shortcut?.Modifiers ?? VirtualKeyModifiers.None,
                                          KeyVisualState.Normal);
        var children = this._keys.Children;
        var index = 0;
        foreach (var displayKey in KeyboardShortcut.GetKeys(key, modifiers))
        {
            if (index < children.Count && children[index] is KeyVisual existing)
            {
                if (!Equals(existing.Content, displayKey))
                {
                    existing.Content = displayKey;
                }

                if (existing.State != state)
                {
                    existing.State = state;
                }
            }
            else
            {
                var keycap = new KeyVisual { Content = displayKey, RenderKeyAsGlyph = true, State = state };
                if (this.KeycapStyle is { } style)
                {
                    keycap.Style = style;
                }

                AutomationProperties.SetAccessibilityView(keycap, AccessibilityView.Raw);
                children.Insert(index, keycap);
            }

            index++;
        }

        while (children.Count > index)
        {
            children.RemoveAt(children.Count - 1);
        }
    }

    private sealed partial class ShortcutPresenterAutomationPeer(ShortcutPresenter owner) : FrameworkElementAutomationPeer(owner)
    {
        protected override string GetNameCore()
        {
            var name = base.GetNameCore();
            return string.IsNullOrEmpty(name) ? owner.Shortcut?.ToString() ?? string.Empty : name;
        }

        protected override AutomationControlType GetAutomationControlTypeCore()
        {
            return AutomationControlType.Text;
        }

        protected override string GetClassNameCore()
        {
            return nameof(ShortcutPresenter);
        }
    }
}
