// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System;
using System.Threading;
using System.Threading.Tasks;
using JPSoftworks.DesktopToolkit.Notifications;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.UI.ViewManagement;

namespace JPSoftworks.DesktopToolkit.Controls.Samples;

public sealed partial class NotificationProgressExample : Page
{
    private const string ExportKey = "sample-export";
    private const int ReportCount = 6;
    private NotificationSession? _session;
    private CancellationTokenSource? _export;
    private NotificationProgressHandle? _progressCard;
    private NotificationProgress _latestProgress = NotificationProgress.Indeterminate;

    public NotificationProgressExample()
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
        this._session ??= new NotificationSession(TimeSpan.FromSeconds(new UISettings().MessageDuration));
        this.Host.Session = this._session;
        this.ExportStatus.Text = "Ready to export";
    }

    private void OnUnloaded(object sender, RoutedEventArgs args)
    {
        var export = this._export;
        this._export = null;
        this._progressCard = null;
        export?.Cancel();
        this.Host.Session = null;
        this._session?.Dispose();
        this._session = null;
        this.SetExportRunning(false);
    }

    private async void OnStartExport(object sender, RoutedEventArgs args)
    {
        if (this._session is not { } session || this._export is not null)
        {
            return;
        }

        using var export = new CancellationTokenSource();
        this._export = export;
        this.SetExportRunning(true);
        this.ExportStatus.Text = "Preparing the export";
        this._latestProgress = NotificationProgress.Indeterminate;
        this.ShowProgress(session, export);
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(1), export.Token);
            export.Token.ThrowIfCancellationRequested();
            for (var completed = 1; completed <= ReportCount; completed++)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(1600), export.Token);
                export.Token.ThrowIfCancellationRequested();
                this.ExportStatus.Text = $"{completed} of {ReportCount} reports exported";
                this._latestProgress = new NotificationProgress((double)completed / ReportCount);
                this._progressCard?.Progress.Report(this._latestProgress);
            }

            export.Token.ThrowIfCancellationRequested();
            this.ShowResult(session, "Export complete", $"{ReportCount} sample reports exported.", NotificationSeverity.Success);
        }
        catch (OperationCanceledException) when (export.IsCancellationRequested)
        {
            if (ReferenceEquals(this._session, session))
            {
                this.ShowResult(session, "Export canceled", "Start a new export when you are ready.", NotificationSeverity.Informational);
            }
        }
        finally
        {
            if (ReferenceEquals(this._export, export))
            {
                this._export = null;
                this._progressCard = null;
                this.SetExportRunning(false);
            }
        }
    }

    private Visibility GetRestoreVisibility(int activeCount, bool canCancel)
    {
        return canCancel && activeCount == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnShowProgress(object sender, RoutedEventArgs args)
    {
        if (this._session is { } session
            && this._export is { IsCancellationRequested: false } export
            && this.Host.TemplateSettings.ActiveCount == 0)
        {
            this.ShowProgress(session, export);
        }
    }

    private void ShowProgress(NotificationSession session, CancellationTokenSource export)
    {
        // Dismissal retires the reporter. Reconnect at the current value without restarting the export.
        this._progressCard = session.ShowProgress(
            new Notification
            {
                Key = ExportKey,
                Title = "Exporting reports",
                Progress = this._latestProgress,
                DismissLabel = "Hide progress",
                Actions = new[]
                {
                    new NotificationAction(
                        "Cancel", _ =>
                        {
                            if (ReferenceEquals(this._export, export))
                            {
                                this.CancelExport();
                            }

                            return Task.CompletedTask;
                        }),
                },
            });
    }

    private void OnCancelExport(object sender, RoutedEventArgs args)
    {
        this.CancelExport();
    }

    private void CancelExport()
    {
        if (this._export is not { IsCancellationRequested: false } export)
        {
            return;
        }

        this.CancelButton.IsEnabled = false;
        this.ExportStatus.Text = "Canceling export";
        this._progressCard?.Update(
            new Notification
            {
                Key = ExportKey,
                Title = "Canceling export",
                Progress = NotificationProgress.Indeterminate,
                DismissLabel = "Hide progress",
            });
        export.Cancel();
    }

    private void ShowResult(NotificationSession session, string title, string message, NotificationSeverity severity)
    {
        this.ExportStatus.Text = title;
        session.Show(new Notification { Key = ExportKey, Title = title, Message = message, Severity = severity });
    }

    private void SetExportRunning(bool isRunning)
    {
        this.StartButton.IsEnabled = !isRunning;
        this.CancelButton.IsEnabled = isRunning;
    }
}
