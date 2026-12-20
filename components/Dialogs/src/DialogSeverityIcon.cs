// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using WinRT;

namespace JPSoftworks.DesktopToolkit.Controls;

internal sealed class DialogSeverityIcon
{
    private const double IconSize = 40;
    private const double HeadingHeight = 32;
    private const double IconSpacing = 16;

    private readonly TranslateTransform _offset = new();
    private readonly FontIcon _informationIcon;
    private readonly FontIcon _successIcon;
    private readonly FontIcon _warningIcon;
    private readonly FontIcon _errorIcon;
    private readonly IconSourceElement _customIcon = new();

    internal Grid View { get; }

    internal static Thickness MessageIndent => new(IconSize + IconSpacing, 0, 0, 0);

    [DynamicWindowsRuntimeCast(typeof(Style))]
    internal DialogSeverityIcon()
    {
        var resources = new ResourceDictionary
        {
            Source = new Uri("ms-appx:///JPSoftworks.DesktopToolkit.Controls.Dialogs/Themes/DialogHeader.xaml")
        };
        this._informationIcon
            = new FontIcon { Glyph = "\uE946", FontSize = IconSize, Style = (Style)resources["DialogInformationIconStyle"] };
        this._successIcon = new FontIcon { Glyph = "\uE930", FontSize = IconSize, Style = (Style)resources["DialogSuccessIconStyle"] };
        this._warningIcon = new FontIcon { Glyph = "\uE7BA", FontSize = IconSize, Style = (Style)resources["DialogWarningIconStyle"] };
        this._errorIcon = new FontIcon { Glyph = "\uEA39", FontSize = IconSize, Style = (Style)resources["DialogErrorIconStyle"] };
        var inset = (HeadingHeight - IconSize) / 2;
        this.View = new Grid
        {
            Width = IconSize,
            Height = IconSize,
            Margin = new Thickness(0, inset, IconSpacing, inset),
            RenderTransform = this._offset,
            VerticalAlignment = VerticalAlignment.Top,
            Children =
            {
                this._informationIcon,
                this._successIcon,
                this._warningIcon,
                this._errorIcon,
                new Viewbox { Child = this._customIcon },
            },
        };
        this.View.Resources.MergedDictionaries.Add(resources);
        AutomationProperties.SetAccessibilityView(this.View, AccessibilityView.Raw);
    }

    internal void Align(TextBlock? title, TextBlock? subtitle, TextBlock? message)
    {
        if (title is not { Visibility: Visibility.Visible, ActualHeight: > 0 })
        {
            this._offset.Y = 0;
            return;
        }

        var last = message is { Visibility: Visibility.Visible } ? message :
            subtitle is { Visibility: Visibility.Visible } ? subtitle : title;
        var height = last.TransformToVisual(title).TransformPoint(default).Y + last.ActualHeight;
        // Approximate the cap height of the title for this preview.
        this._offset.Y = height > IconSize ? (IconSize - title.FontSize) / 2 : (height - title.ActualHeight) / 2;
    }

    internal static bool HasIcon(DialogSeverity severity, IconSource? source)
    {
        return source is not null
               || severity is DialogSeverity.Informational or DialogSeverity.Success or DialogSeverity.Warning or DialogSeverity.Error;
    }

    internal void Update(DialogSeverity severity, IconSource? source, Brush? foreground)
    {
        this._customIcon.IconSource = source;
        var icon = source is not null
            ? this._customIcon
            : severity switch
            {
                DialogSeverity.Informational => this._informationIcon,
                DialogSeverity.Success => this._successIcon,
                DialogSeverity.Warning => this._warningIcon,
                DialogSeverity.Error => this._errorIcon,
                _ => (IconElement?)null,
            };
        UpdateIcon(this._informationIcon, icon, foreground);
        UpdateIcon(this._successIcon, icon, foreground);
        UpdateIcon(this._warningIcon, icon, foreground);
        UpdateIcon(this._errorIcon, icon, foreground);
        UpdateIcon(this._customIcon, icon, foreground);
    }

    private static void UpdateIcon(IconElement element, IconElement? visibleIcon, Brush? foreground)
    {
        element.Visibility = element == visibleIcon ? Visibility.Visible : Visibility.Collapsed;
        if (element == visibleIcon && foreground is not null)
        {
            element.Foreground = foreground;
        }
        else
        {
            element.ClearValue(IconElement.ForegroundProperty);
        }
    }
}
