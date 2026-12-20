// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;

namespace JPSoftworks.DesktopToolkit.Controls.Primitives;

/// <summary>Provides the focusable grip used to resize a column.</summary>
[TemplatePart(Name = GripPart, Type = typeof(Thumb))]
public sealed partial class ResizeThumb : Control
{
    /// <summary>Occurs as the user drags the grip.</summary>
    public event DragDeltaEventHandler? DragDelta;

    /// <summary>Occurs when the drag finishes.</summary>
    public event DragCompletedEventHandler? DragCompleted;

    private const string GripPart = "PART_Grip";
    private Thumb? _grip;
    private Orientation _direction;

    /// <summary>Gets or sets the direction indicated by the resize cursor.</summary>
    public Orientation ResizeDirection
    {
        get => this._direction;
        set
        {
            this._direction = value;
            this.ProtectedCursor = InputSystemCursor.Create(
                value == Orientation.Vertical ? InputSystemCursorShape.SizeNorthSouth : InputSystemCursorShape.SizeWestEast);
        }
    }

    /// <summary>Initializes a resize grip.</summary>
    public ResizeThumb()
    {
        this.DefaultStyleKey = typeof(ResizeThumb);
        this.ResizeDirection = Orientation.Horizontal;
        AutomationProperties.SetAccessibilityView(this, AccessibilityView.Raw);
        this.RegisterPropertyChangedCallback(AutomationProperties.AutomationIdProperty, this.UpdateGripAutomation);
        this.RegisterPropertyChangedCallback(AutomationProperties.NameProperty, this.UpdateGripAutomation);
    }

    /// <inheritdoc />
    [WinRT.DynamicWindowsRuntimeCast(typeof(Thumb))]
    protected override void OnApplyTemplate()
    {
        if (this._grip is { } oldGrip)
        {
            oldGrip.DragDelta -= this.GripDragDelta;
            oldGrip.DragCompleted -= this.GripDragCompleted;
        }

        base.OnApplyTemplate();
        this._grip = this.GetTemplateChild(GripPart) as Thumb;
        if (this._grip is { } grip)
        {
            grip.DragDelta += this.GripDragDelta;
            grip.DragCompleted += this.GripDragCompleted;
            this.UpdateGripAutomation(this, AutomationProperties.NameProperty);
        }
    }

    internal void SetAutomationName(string name)
    {
        AutomationProperties.SetName(this, name);
    }

    private void GripDragDelta(object sender, DragDeltaEventArgs args)
    {
        this.DragDelta?.Invoke(sender, args);
    }

    private void GripDragCompleted(object sender, DragCompletedEventArgs args)
    {
        this.DragCompleted?.Invoke(sender, args);
    }

    private void UpdateGripAutomation(DependencyObject sender, DependencyProperty property)
    {
        if (this._grip is { } grip)
        {
            AutomationProperties.SetAutomationId(grip, AutomationProperties.GetAutomationId(this));
            AutomationProperties.SetName(grip, AutomationProperties.GetName(this));
        }
    }
}
