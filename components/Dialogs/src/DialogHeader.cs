// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Windows.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;

namespace JPSoftworks.DesktopToolkit.Controls;

internal static class DialogHeader
{
    internal static string? GetSeverityName(DialogSeverity severity, string? customLabel)
    {
        return severity switch
        {
            DialogSeverity.Informational => WinUIResourceStrings.Get("InformationSeverityLabel"),
            DialogSeverity.Success => WinUIResourceStrings.Get("SuccessSeverityLabel"),
            DialogSeverity.Warning => WinUIResourceStrings.Get("WarningSeverityLabel"),
            DialogSeverity.Error => WinUIResourceStrings.Get("ErrorSeverityLabel"),
            DialogSeverity.Custom => customLabel,
            _ => null,
        };
    }

    internal static string? FormatAccessibleName(string? title, string? severityName)
    {
        if (string.IsNullOrWhiteSpace(severityName))
        {
            return string.IsNullOrWhiteSpace(title) ? null : title;
        }

        return string.IsNullOrWhiteSpace(title)
            ? severityName
            : WinUIResourceStrings.FormatDefault("SeverityTitleFormat", severityName, title);
    }

    internal static void UpdateHelp(ButtonBase button, ICommand? command, object? parameter, string? label)
    {
        if (command is null)
        {
            ClearHelp(button);
            return;
        }

        button.CommandParameter = parameter;
        button.Command = command;
        button.Visibility = Visibility.Visible;
        var accessibleName = WinUIResourceStrings.GetOverride(label, "Help");
        WinUIResourceStrings.SetDefaultAutomationName(button, accessibleName);
        ToolTipService.SetToolTip(button, accessibleName);
    }

    internal static void ClearHelp(ButtonBase? button)
    {
        if (button is not null)
        {
            button.Command = null;
            button.CommandParameter = null;
            button.Visibility = Visibility.Collapsed;
        }
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(Style))]
    internal static Button CreateHelpButton()
    {
        var resources = new ResourceDictionary
        {
            Source = new Uri("ms-appx:///JPSoftworks.DesktopToolkit.Controls.Dialogs/Themes/DialogHeader.xaml")
        };
        var button = new Button
        {
            Content = "?",
            Style = (Style)resources["DialogHeaderHelpButtonStyle"],
            VerticalAlignment = VerticalAlignment.Center,
            Visibility = Visibility.Collapsed,
        };
        button.Resources.MergedDictionaries.Add(resources);
        AutomationProperties.SetAutomationId(button, "DialogHeaderHelpButton");
        return button;
    }
}
