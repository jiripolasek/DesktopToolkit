// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls;

public sealed partial class MarkdownEditor
{
    private bool _repairPending;
    private bool _syncingSource;
    private int _surfaceFailures;
    private MarkdownDocumentSnapshot? _repairRevision;
    private TextBox? _sourceSurface;
    private InfoBar? _recoveryNotice;

    internal bool UsingSourceSurface => this._sourceSurface is not null;

    private void RecoverSurface(MarkdownFailureStage stage, Exception error)
    {
        if (this._repairPending || this._sourceSurface is not null)
        {
            return;
        }

        var doc = this.Session.Document;
        var block = this._layout?.ActivePart?.Block;
        while (block?.Parent is { } parent)
        {
            block = parent;
        }

        if (this._repairRevision != doc.Snapshot)
        {
            this._repairRevision = doc.Snapshot;
            this._surfaceFailures = 0;
        }

        this._repairPending = this.DispatcherQueue.TryEnqueue(() =>
        {
            this._repairPending = false;
            if (this.Session.Document != doc || this._canvas is null)
            {
                this._canvas?.Invalidate();
                return;
            }

            try
            {
                this.ResetLayout();
                if (++this._surfaceFailures == 1)
                {
                    this.Recovery.Report(stage, "ResetCanvas", MarkdownRecovery.Rebuilt, error);
                    return;
                }

                if (this._surfaceFailures == 2 && block is not null && block.To > block.Syntax.Span.Start)
                {
                    var start = block.Syntax.Span.Start;
                    this.Session.RebuildPresentation((start, block.To));
                    if (this.Session.Document != doc && this.Session.Document.Snapshot == doc.Snapshot)
                    {
                        this.Recovery.Report(stage, "DisplayBlock", MarkdownRecovery.BlockSource, error, start, block.To - start);
                        return;
                    }
                }

                this.OpenSourceSurface(stage, error);
            }
            catch (Exception recoveryError) when (MarkdownRecoveryLog.CanRecover(recoveryError))
            {
                if (this._sourceSurface is null)
                {
                    try
                    {
                        this.OpenSourceSurface(stage, recoveryError);
                        return;
                    }
                    catch (Exception final) when (MarkdownRecoveryLog.CanRecover(final))
                    {
                        this._repairPending = true;
                    }
                }

                this.Recovery.Report(stage, "ResetCanvas", MarkdownRecovery.Rejected, recoveryError);
            }
        });
    }

    private void OpenSourceSurface(MarkdownFailureStage stage, Exception error)
    {
        // This surface does not depend on the Win2D layout or drawing device.
        var box = new TextBox
        {
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            IsReadOnly = this.IsReadOnly,
            IsSpellCheckEnabled = false,
            IsTextPredictionEnabled = false,
        };
        AutomationProperties.SetName(box, WinUIResourceStrings.Get("RecoverySource"));
        ScrollViewer.SetVerticalScrollBarVisibility(box, ScrollBarVisibility.Auto);
        this._sourceSurface = box;
        this.EditorFrame.Children.Add(box);
        this.DocumentSurface.Visibility = Visibility.Collapsed;
        this.UpdateSourceSurface();
        this.ViewerContentSizeChanged?.Invoke();
        box.TextChanged += (_, _) =>
        {
            if (this._syncingSource || box != this._sourceSurface || this.IsReadOnly)
            {
                return;
            }

            var doc = this.Session.Document;
            var visible = doc.Source[doc.BodyStart..];
            if (visible.ReplaceLineEndings() == box.Text.ReplaceLineEndings())
            {
                return;
            }

            this.Session.ReplaceSource(doc.Source[..doc.BodyStart] + box.Text.ReplaceLineEndings(doc.Newline));
            this.UpdateSourceSurface();
        };

        this.ClearLinkIconImages();
        this.CancelViewerImages();
        if (box == this._sourceSurface)
        {
            this.Recovery.Report(stage, "DisplayDocument", MarkdownRecovery.DocumentSource, error);
        }
    }

    private void UpdateSourceSurface()
    {
        var doc = this.Session.Document;
        if (this._repairRevision != doc.Snapshot)
        {
            this._repairRevision = null;
        }

        if (this._recoveryNotice is not null && !doc.IsSourceFallback && this._sourceSurface is null)
        {
            this._recoveryNotice.IsOpen = false;
        }

        if (this._sourceSurface is not { } box || this._syncingSource)
        {
            return;
        }

        var text = doc.Source[doc.BodyStart..];
        if (box.Text.ReplaceLineEndings() == text.ReplaceLineEndings())
        {
            return;
        }

        this._syncingSource = true;
        try
        {
            box.Text = text;
        }
        finally
        {
            this._syncingSource = false;
        }
    }

    internal void CloseSourceSurface()
    {
        this._surfaceFailures = 0;
        this._repairPending = false;
        this._repairRevision = null;
        if (this._sourceSurface is { } box)
        {
            this._sourceSurface = null;
            this.EditorFrame.Children.Remove(box);
            this.DocumentSurface.Visibility = Visibility.Visible;
            this.ViewerContentSizeChanged?.Invoke();
        }

        if (this._recoveryNotice is not null)
        {
            this._recoveryNotice.IsOpen = false;
        }
    }

    private void RetryPresentation()
    {
        var retry = this._surfaceFailures != 0 || this.Session.Document.Issues.Count != 0;
        this.CloseSourceSurface();
        this.Recovery.Begin(this.Session.Document.Snapshot, reset: true);
        if (retry)
        {
            this.Session.RebuildPresentation();
        }
    }

    internal void ShowRecoveryNotice(MarkdownDiagnostic issue)
    {
        if (this.Configuration?.ShowRecoveryNotifications == false
            || this.IsCompact
            || issue.Recovery is not (MarkdownRecovery.DocumentSource or MarkdownRecovery.Rejected))
        {
            return;
        }

        if (this._recoveryNotice is null)
        {
            this._recoveryNotice = new InfoBar { IsClosable = true, Severity = InfoBarSeverity.Warning };
            this.FindHost.Children.Add(this._recoveryNotice);
        }

        var source = issue.Recovery == MarkdownRecovery.DocumentSource;
        this._recoveryNotice.Message = WinUIResourceStrings.Get(source ? "RecoverySource" : "RecoveryRejected");
        this._recoveryNotice.ActionButton = null;
        if (source)
        {
            var retry = new Button { Content = WinUIResourceStrings.Get("RecoveryRetry") };
            retry.Click += (_, _) => this.RefreshRendering();
            this._recoveryNotice.ActionButton = retry;
        }

        this._recoveryNotice.IsOpen = true;
    }
}
