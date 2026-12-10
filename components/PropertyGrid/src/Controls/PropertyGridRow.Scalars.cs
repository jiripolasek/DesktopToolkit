// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using JPSoftworks.DesktopToolkit.PropertyEditing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Windows.System;

namespace JPSoftworks.DesktopToolkit.Controls;

public sealed partial class PropertyGridRow
{
    private Button? _clear;

    private string ScalarPlaceholder()
    {
        return this._entry.HasMixedValue ? this.DisplayText :
            this._entry.AllowsNull && this._entry.Value is null ? WinUIResourceStrings.Get("NotSet") : string.Empty;
    }

    private Grid WrapScalarEditor(TextBox input)
    {
        var panel = new Grid { ColumnSpacing = 2 };
        panel.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        panel.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        panel.Children.Add(input);
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
        var actionHost = new ContentControl { Content = actions, IsTabStop = false, VerticalContentAlignment = VerticalAlignment.Center };
        Grid.SetColumn(actionHost, 1);
        panel.Children.Add(actionHost);
        if (this._entry.AllowsNull)
        {
            var clear = new Button
            {
                Width = 28,
                Height = 28,
                MinWidth = 0,
                MinHeight = 0,
                Padding = new Thickness(0),
                AllowFocusOnInteraction = false,
                Content = new FontIcon { Glyph = "\uE711", FontSize = 11 },
            };
            this.SetScalarActionInfo(clear, "Clear", "ClearValue");
            clear.Click += (_, _) =>
            {
                if (!this.CanEditScalar(input) || !this._entry.TrySetValue(null))
                {
                    return;
                }

                this._draft = false;
                this.SyncEditor();
            };
            actions.Children.Add(clear);
            this._clear = clear;
        }

        if (this._entry.EditorKind == PropertyEditorKind.Numeric)
        {
            var spinner = new StackPanel();
            spinner.Children.Add(this.CreateStepButton(input, true));
            spinner.Children.Add(this.CreateStepButton(input, false));
            actions.Children.Add(spinner);
            input.PreviewKeyDown += (_, args) =>
            {
                if (args.Key is not (VirtualKey.Up or VirtualKey.Down) || input.IsReadOnly)
                {
                    return;
                }

                this.StepNumber(input, args.Key == VirtualKey.Up);
                args.Handled = true;
            };
        }

        return panel;
    }

    private RepeatButton CreateStepButton(TextBox input, bool increase)
    {
        var button = new RepeatButton
        {
            Width = 28,
            Height = 16,
            MinWidth = 0,
            MinHeight = 0,
            Padding = new Thickness(0),
            IsTabStop = false,
            AllowFocusOnInteraction = false,
            Content = new FontIcon { Glyph = increase ? "\uE70E" : "\uE70D", FontSize = 9 },
        };
        var verb = increase ? "Increase" : "Decrease";
        this.SetScalarActionInfo(button, verb, increase ? "IncreaseValue" : "DecreaseValue");
        button.Click += (_, _) => this.StepNumber(input, increase);
        return button;
    }

    private void SetScalarActionInfo(FrameworkElement button, string action, string resource)
    {
        AutomationProperties.SetAutomationId(button, $"Property{action}_{this._entry.Id}");
        this.AddEditorLabel(() =>
        {
            var name = WinUIResourceStrings.FormatDefault(resource, this.AccessibleName);
            AutomationProperties.SetName(button, name);
            ToolTipService.SetToolTip(button, name);
        });
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(ContentControl))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(Grid))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(TextBox))]
    private void UpdateScalarActions(bool editable)
    {
        if (this._editor is TextBox
            && this._host?.Content is Grid panel
            && panel.Children.Count == 2
            && panel.Children[1] is ContentControl actions)
        {
            actions.IsEnabled = editable;
        }
    }

    private bool CanEditScalar(TextBox input)
    {
        return ReferenceEquals(input, this._editor)
               && !this._detached
               && !this._updating
               && !this._readOnly
               && !input.IsReadOnly
               && this._entry.IsEnabled;
    }

    private void StepNumber(TextBox input, bool increase)
    {
        if (!this.CanEditScalar(input))
        {
            return;
        }

        using var edit = this._entry.BeginEdit();
        var displayed = this._entry.HasMixedValue ? string.Empty : this._entry.TextValue;
        if (this._draft || this._entry.HasErrors && input.Text != displayed)
        {
            if (!this._entry.TrySetText(input.Text))
            {
                return;
            }

            this._draft = false;
        }

        if (this._entry.TryStepNumber(increase))
        {
            this.SyncEditor();
        }
    }
}
