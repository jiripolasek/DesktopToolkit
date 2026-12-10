// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using JPSoftworks.DesktopToolkit.PropertyEditing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls;

public sealed partial class PropertyGridRow
{
    private DropDownButton CreateFlagsEditor()
    {
        var options = new StackPanel { Spacing = 2 };
        var flyout = new Flyout
        {
            Content = new ScrollViewer { Content = options, MaxHeight = 320, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }
        };
        var picker = new DropDownButton
        {
            Content = new TextBlock { TextTrimming = TextTrimming.CharacterEllipsis, FontSize = 13 },
            MinWidth = 0,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Left,
            Flyout = flyout
        };
        flyout.Opening += (_, _) =>
        {
            if (options.Children.Count == 0)
            {
                this.AddFlagOptions(options, picker);
            }

            this.SyncFlagsEditor(picker);
        };
        return picker;
    }

    private void AddFlagOptions(StackPanel options, DropDownButton picker)
    {
        bool CanEdit()
        {
            return !this._updating
                   && !this._detached
                   && ReferenceEquals(picker, this._editor)
                   && !this._readOnly
                   && !this._entry.IsReadOnly
                   && this._entry.IsEnabled;
        }

        // The first choice is the zero value, exposed as an explicit clear command.
        for (var i = 1; i < this._entry.Choices.Count; i++)
        {
            var flag = this._entry.Choices[i];
            var check = new CheckBox { Content = flag.DisplayName, Tag = flag };
            AutomationProperties.SetAutomationId(check, $"PropertyFlag_{this._entry.Id}_{i}");
            check.Click += (_, _) =>
            {
                if (CanEdit())
                {
                    this._entry.TrySetFlag(flag.Value!, this._entry.GetFlagState(flag.Value!) != true);
                }

                this.SyncFlagsEditor(picker);
            };
            options.Children.Add(check);
        }

        if (this._entry.Choices.Count > 0)
        {
            var zero = this._entry.Choices[0];
            AddCommand(
                () => WinUIResourceStrings.FormatDefault("SetToValue", ChoiceLabel(zero)), $"PropertyFlag_{this._entry.Id}_0", zero.Value);
        }

        if (this._entry.AllowsNull)
        {
            AddCommand(() => WinUIResourceStrings.Get("SetToNull"), $"PropertyFlagNull_{this._entry.Id}", null);
        }

        void AddCommand(Func<string> label, string id, object? value)
        {
            var button = new Button { HorizontalAlignment = HorizontalAlignment.Stretch };
            this.AddEditorLabel(() => button.Content = label());
            AutomationProperties.SetAutomationId(button, id);
            button.Click += (_, _) =>
            {
                if (CanEdit() && this._entry.TrySetValue(value))
                {
                    picker.Flyout.Hide();
                }
            };
            options.Children.Add(button);
        }
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(StackPanel))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(TextBlock))]
    private void SyncFlagsEditor(DropDownButton picker)
    {
        var summary = this._entry.Value is null && !this._entry.HasMixedValue ? WinUIResourceStrings.Get("NotSet") : this.DisplayText;
        ((TextBlock)picker.Content).Text = summary;
        AutomationProperties.SetItemStatus(picker, summary);
        if (picker.Flyout is not Flyout { Content: ScrollViewer { Content: StackPanel options } })
        {
            return;
        }

        foreach (var option in options.Children.OfType<CheckBox>())
        {
            if (option.Tag is PropertyChoice flag)
            {
                option.IsChecked = this._entry.GetFlagState(flag.Value!);
            }
        }
    }
}
