// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System;
using System.Threading.Tasks;
using JPSoftworks.DesktopToolkit.Notifications;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.Samples;

public sealed partial class NotificationAppearanceExample : Page
{
    private NotificationSession? _session;

    public NotificationAppearanceExample()
    {
        this.InitializeComponent();
    }

    public FrameworkElement TakeSampleControls()
    {
        this.SampleLayout.Children.Remove(this.SampleOptions);
        return this.SampleOptions;
    }

    private void OnLoaded(object sender, RoutedEventArgs args)
    {
        this._session ??= new NotificationSession();
        this.Host.Session = this._session;
        this.UpdateAppearance();
    }

    private void OnUnloaded(object sender, RoutedEventArgs args)
    {
        this.Host.Session = null;
        this._session?.Dispose();
        this._session = null;
    }

    private void OnAppearanceChanged(object sender, SelectionChangedEventArgs args)
    {
        if (this._session is not null)
        {
            this.UpdateAppearance();
        }
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(ComboBoxItem))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(Style))]
    private void UpdateAppearance()
    {
        if (this.PresetPicker.SelectedItem is ComboBoxItem { Tag: Style style })
        {
            this.Host.Style = style;
        }

        if (this.PositionPicker.SelectedItem is ComboBoxItem { Tag: string positionName }
            && Enum.TryParse<NotificationPosition>(positionName, out var position))
        {
            this.Host.Position = position;
        }
    }

    private void OnShowPreview(object sender, RoutedEventArgs args)
    {
        this._session?.Show(
            new Notification
            {
                Key = "review",
                Title = "Draft ready for review",
                Message = "The latest edits are ready to check.",
                Severity = NotificationSeverity.Success,
                Duration = null,
                Actions = new[]
                {
                    new NotificationAction(
                        "Mark reviewed", _ =>
                        {
                            this.ReviewStatus.Text = "Draft marked as reviewed.";
                            this.ReviewStatus.Visibility = Visibility.Visible;
                            return Task.CompletedTask;
                        }) { IsDefault = true },
                },
            });
    }
}
