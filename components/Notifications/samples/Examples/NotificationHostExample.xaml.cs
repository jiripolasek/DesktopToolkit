// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System;
using System.Threading.Tasks;
using JPSoftworks.DesktopToolkit.Notifications;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.UI.ViewManagement;

namespace JPSoftworks.DesktopToolkit.Controls.Samples;

public sealed partial class NotificationHostExample : Page
{
    private NotificationSession _session = null!;
    private int _filesExported;

    public NotificationHostExample()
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
        this._session = new NotificationSession(TimeSpan.FromSeconds(new UISettings().MessageDuration));
        this._filesExported = 0;
        this.Host.Session = this._session;
    }

    private void OnUnloaded(object sender, RoutedEventArgs args)
    {
        this.Host.Session = null;
        this._session.Dispose();
    }

    private void OnShowSuccess(object sender, RoutedEventArgs args)
    {
        this._session.Show(
            new Notification
            {
                Title = "Draft saved", Message = "Your changes were saved locally.", Severity = NotificationSeverity.Success,
            });
    }

    private void OnShowAlert(object sender, RoutedEventArgs args)
    {
        this._session.Show(
            new Notification
            {
                Key = "sync",
                Title = "Sync paused",
                Message = "Retry to sync your draft.",
                Severity = NotificationSeverity.Warning,
                Duration = null,
                DismissLabel = "Later",
                Actions = new[]
                {
                    new NotificationAction(
                        "Retry", _ =>
                        {
                            this._session.Show(new Notification { Title = "Draft synced", Severity = NotificationSeverity.Success, });
                            return Task.CompletedTask;
                        }) { IsDefault = true },
                    new NotificationAction(
                        "Details", async _ =>
                        {
                            var details = new ContentDialog
                            {
                                XamlRoot = this.XamlRoot,
                                Title = "Sync paused",
                                Content = "The draft is saved on this device. The last upload timed out.",
                                CloseButtonText = "Close",
                            };
                            await details.ShowAsync();
                        }) { DismissOnSuccess = false },
                },
            });
    }

    private void OnUpdateProgress(object sender, RoutedEventArgs args)
    {
        const int fileCount = 4;
        this._filesExported++;
        var isComplete = this._filesExported == fileCount;
        this._session.Show(
            new Notification
            {
                Key = "export",
                Title = isComplete ? "Export complete" : "Exporting files",
                Message = $"{this._filesExported} of {fileCount} files exported.",
                Severity = isComplete ? NotificationSeverity.Success : NotificationSeverity.Informational,
                DismissLabel = isComplete ? null : "Hide progress",
                Progress = isComplete ? null : new NotificationProgress((double)this._filesExported / fileCount),
            });

        if (isComplete)
        {
            this._filesExported = 0;
        }
    }

    private void OnShowStack(object sender, RoutedEventArgs args)
    {
        for (var index = 1; index <= 4; index++)
        {
            this._session.Show(
                new Notification
                {
                    Title = $"Report {index} is ready",
                    Message = "The generated report is available to review.",
                    Duration = TimeSpan.FromSeconds(10),
                });
        }
    }

    private void OnShowHistory(object sender, RoutedEventArgs args)
    {
        this.Host.ShowHistory(this.HistoryButton);
    }
}
