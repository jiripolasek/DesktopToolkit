// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Markdig.Extensions.Alerts;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;

namespace JPSoftworks.DesktopToolkit.Controls;

public sealed partial class MarkdownEditor
{
    private readonly List<(CanvasBlock Block, FrameworkElement Element)> _alertTitles = [];

    internal IEnumerable<Button> AlertTypeButtons => this._alertTitles.Select(t => t.Element).OfType<Button>();

    /// <summary>Changes the enclosing quote or current body paragraph to a GitHub alert. Null converts an alert to an ordinary quote.</summary>
    /// <param name="kind">Alert kind to apply, or null to remove the alert label and keep the quote.</param>
    /// <returns>True if the Markdown source changed.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The specified alert kind is undefined.</exception>
    public bool SetAlertKind(MarkdownAlertKind? kind)
    {
        if (kind is { } value && !Enum.IsDefined(value))
        {
            throw new ArgumentOutOfRangeException(nameof(kind));
        }

        if (this.IsReadOnly)
        {
            return false;
        }

        this.FlushInput();
        return this.ApplyAlertKind(this.Session.Document.PartAt(this.Session.Selection.Active), kind);
    }

    private bool ApplyAlertKind(CanvasParagraph part, MarkdownAlertKind? kind, CanvasBlock? owner = null)
    {
        if (this.IsReadOnly || !this.Session.SetAlertKind(part, kind, owner))
        {
            return false;
        }

        this.FocusDocument();
        return true;
    }

    private void AddAlertTypeMenu(IList<MenuFlyoutItemBase> items, CanvasParagraph part)
    {
        if (this.IsReadOnly || part.Alert is null && !this.Session.CanSetAlertKind(part))
        {
            return;
        }

        var submenu = new MenuFlyoutSubItem { Text = WinUIResourceStrings.Get("AlertType") };
        AutomationProperties.SetAutomationId(submenu, "AlertType");
        this.AddAlertChoices(submenu.Items, part);
        items.Add(submenu);
    }

    private void AddAlertChoices(IList<MenuFlyoutItemBase> items, CanvasParagraph part, CanvasBlock? owner = null)
    {
        var doc = this.Session.Document;
        var current = owner?.Syntax as AlertBlock ?? part.Alert;
        var canAuthor = this.Session.CanSetAlertKind(part, owner);
        var group = Guid.NewGuid().ToString("N");
        if (owner is not null || part.Quote is not null)
        {
            Add(null, "Quote", current is null);
        }

        foreach (var kind in Enum.GetValues<MarkdownAlertKind>())
        {
            var name = kind.ToString();
            Add(kind, name, current is not null && MarkdownBlockFormat.AlertKind(current.Kind.ToString()) == kind);
        }

        [WinRT.DynamicWindowsRuntimeCast(typeof(IconElement))]
        void Add(MarkdownAlertKind? kind, string name, bool active)
        {
            var item = new RadioMenuFlyoutItem
            {
                Text = WinUIResourceStrings.Get(name), GroupName = group, IsChecked = active, IsEnabled = kind is null || canAuthor
            };
            AutomationProperties.SetAutomationId(item, "Alert" + name);
            if (kind is not null && this._layout is { } layout)
            {
                var key = name + "Icon";
                item.Icon = MarkdownAlertIcon.Create(
                    this.RenderValue(key), this.Resources, key, 16, new SolidColorBrush(layout.Ink.Alerts[name])) as IconElement;
            }

            item.RegisterPropertyChangedCallback(
                RadioMenuFlyoutItem.IsCheckedProperty, (_, _) =>
                {
                    if (!item.IsChecked || this.IsReadOnly)
                    {
                        return;
                    }

                    this.FlushInput();
                    if (this.Session.Document == doc)
                    {
                        this.ApplyAlertKind(part, kind, owner);
                    }
                });
            items.Add(item);
        }
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(Button))]
    private void PositionAlertTitles()
    {
        var titles = this._layout?.AlertTitles;
        var count = titles?.Count ?? 0;
        for (var i = this._alertTitles.Count - 1; i >= count; i--)
        {
            this._extent.Children.Remove(this._alertTitles[i].Element);
            this._alertTitles.RemoveAt(i);
        }

        for (var i = 0; i < count; i++)
        {
            var title = titles![i];
            if (i == this._alertTitles.Count || this._alertTitles[i].Block != title.Block)
            {
                var panel = this.CreateAlertTitle(title);
                if (i == this._alertTitles.Count)
                {
                    this._alertTitles.Add((title.Block, panel));
                }
                else
                {
                    this._extent.Children.Remove(this._alertTitles[i].Element);
                    this._alertTitles[i] = (title.Block, panel);
                }

                this._extent.Children.Add(panel);
            }

            var visual = this._alertTitles[i].Element;
            visual.MaxWidth = title.Bounds.Width;
            visual.Measure(new Size(title.Bounds.Width, double.PositiveInfinity));
            var leftInset = visual is Button button ? button.Padding.Left + button.BorderThickness.Left : 0;
            Canvas.SetLeft(visual, title.Bounds.Left - leftInset);
            Canvas.SetTop(visual, title.Bounds.Top + (title.Bounds.Height - visual.DesiredSize.Height) / 2);
        }
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(Style))]
    private FrameworkElement CreateAlertTitle(MarkdownCanvasLayout.AlertTitle title)
    {
        var layout = this._layout!;
        var ink = new SolidColorBrush(title.Kind is { } kind ? layout.Ink.Alerts[kind] : layout.Ink.QuoteForeground);
        var panel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = layout.Metrics.IconSpacing, IsHitTestVisible = false };
        AutomationProperties.SetAccessibilityView(panel, AccessibilityView.Raw);
        if (title.Kind is { } name)
        {
            var key = name + "Icon";
            if (MarkdownAlertIcon.Create(
                    this.RenderValue(key), this.Resources, key, layout.Metrics.IconSize, ink, scaleDefaultPath: true) is { } icon)
            {
                icon.VerticalAlignment = VerticalAlignment.Center;
                panel.Children.Add(icon);
            }
        }

        panel.Children.Add(
            new TextBlock
            {
                Text = title.Label,
                FontFamily = this.FontFamily,
                FontSize = this._bodyFontSize,
                Foreground = ink,
                FontWeight = title.Kind is null ? FontWeights.Normal : FontWeights.Medium,
                VerticalAlignment = VerticalAlignment.Center
            });
        var owner = title.Block;
        var part = owner.Document.Parts[owner.First];
        if (this.IsReadOnly || this.IsViewerSurface || !this.Session.CanSetAlertKind(part, owner))
        {
            return panel;
        }

        var menu = this.CreateEditorMenu();
        menu.Opening += (_, _) =>
        {
            menu.Items.Clear();
            if (owner.Document == this.Session.Document && !this.IsReadOnly && this.Session.CanSetAlertKind(part, owner))
            {
                this.AddAlertChoices(menu.Items, part, owner);
            }
        };
        panel.Children.Add(new FontIcon { Glyph = "\uE70D", FontSize = 9, Foreground = ink });
        var button = new Button
        {
            Content = panel,
            Style = (Style)Application.Current.Resources["SubtleButtonStyle"],
            Padding = new Thickness(3, 1, 4, 1),
            MinWidth = 0,
            MinHeight = 0,
            AllowFocusOnInteraction = false,
            IsTabStop = !this.IsCompact,
            Flyout = menu
        };
        var hint = WinUIResourceStrings.FormatDefault("ChangeAlertType", title.Label);
        AutomationProperties.SetAutomationId(button, "ChangeAlertType");
        AutomationProperties.SetName(button, hint);
        ToolTipService.SetToolTip(button, hint);
        return button;
    }
}
