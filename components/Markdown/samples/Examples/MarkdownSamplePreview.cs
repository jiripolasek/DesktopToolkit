// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System;
using System.Diagnostics;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.Samples;

internal static class MarkdownSamplePreview
{
    internal static MarkdownBlockExtension Mermaid { get; } = MermaidBlockExtension.Create();

    internal static void Connect(MarkdownEditor editor, Expander preview, MarkdownViewer reader)
    {
        // A collapsed preview does not inherit theme changes.
        editor.Loaded += (_, _) => reader.RequestedTheme = editor.ActualTheme;
        editor.ActualThemeChanged += (_, _) => reader.RequestedTheme = editor.ActualTheme;

        DispatcherQueueTimer? timer = null;
        var typingPause = TimeSpan.FromMilliseconds(150);
        var lastRefresh = 0L;
        var refreshSpacing = TimeSpan.Zero;

        void OnTick(DispatcherQueueTimer sender, object args)
        {
            var pending = editor.Document;
            editor.DispatcherQueue.TryEnqueue(
                DispatcherQueuePriority.Low, () =>
                {
                    if (preview.IsExpanded && editor.IsLoaded && editor.Document == pending)
                    {
                        Refresh();
                    }
                });
        }

        editor.DocumentChanged += (_, _) =>
        {
            if (!preview.IsExpanded || !editor.IsLoaded)
            {
                return;
            }

            if (timer is null)
            {
                timer = editor.DispatcherQueue.CreateTimer();
                timer.IsRepeating = false;
                timer.Tick += OnTick;
            }

            timer.Stop();
            var remaining = lastRefresh == 0 ? TimeSpan.Zero : refreshSpacing - Stopwatch.GetElapsedTime(lastRefresh);
            timer.Interval = remaining > typingPause ? remaining : typingPause;
            timer.Start();
        };
        preview.Expanding += (_, _) =>
        {
            editor.ShowCodePreviews = false;
            Refresh();
        };
        preview.Collapsed += (_, _) =>
        {
            timer?.Stop();
            reader.ClearValue(MarkdownViewer.DocumentProperty);
            editor.ShowCodePreviews = true;
        };
        editor.Unloaded += (_, _) =>
        {
            // Reparenting can deliver the previous Unloaded after the next Loaded.
            if (editor.IsLoaded || timer is null)
            {
                return;
            }

            timer.Stop();
            timer.Tick -= OnTick;
            timer = null;
        };
        editor.Loaded += (_, _) =>
        {
            editor.ShowCodePreviews = !preview.IsExpanded;
            if (preview.IsExpanded)
            {
                Refresh();
            }
        };

        void Refresh()
        {
            if (reader.Document == editor.Document && reader.DocumentUri == editor.DocumentUri)
            {
                return;
            }

            var started = Stopwatch.GetTimestamp();
            if (reader.DocumentUri != editor.DocumentUri)
            {
                reader.ClearValue(MarkdownViewer.DocumentProperty);
                reader.DocumentUri = editor.DocumentUri;
            }

            reader.Document = editor.Document;
            lastRefresh = Stopwatch.GetTimestamp();
            var renderTime = Stopwatch.GetElapsedTime(started, lastRefresh).TotalMilliseconds;
            // Allow time for the previous render cost when deciding whether typing has paused.
            typingPause = TimeSpan.FromMilliseconds(Math.Clamp(150 + renderTime, 150, 250));
            refreshSpacing = TimeSpan.FromMilliseconds(Math.Clamp(150 + 3 * renderTime, 150, 500));
        }
    }
}
