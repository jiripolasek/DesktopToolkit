// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using JPSoftworks.DesktopToolkit.Controls.Samples;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using Microsoft.Graphics.Canvas.UI.Xaml;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

internal static partial class ReadmeResponsiveness
{
    internal static async Task Run(MarkdownEditorExample page, string path, bool previewFirst, Action<string> log)
    {
        await Measure(
            page, await File.ReadAllTextAsync(path), new Uri(Path.GetFullPath(path)), new FileInfo(path).Directory!.Name, previewFirst,
            log);
    }

    internal static Task RunGenerated(MarkdownEditorExample page, int kib, bool previewFirst, Action<string> log)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(kib);
        var target = checked(kib * 1024);
        var sample = new System.Text.StringBuilder(target);
        for (var i = 1; sample.Length < target; i++)
        {
            sample
                .Append(
                    FormattableString.Invariant(
                        $"## Station {i:D4}\r\n\r\nThe field team recorded observations at station {i:D4} before the afternoon survey. "))
                .Append(
                    FormattableString.Invariant(
                        $"Check the **sample count** against record {10000 + i} and note any differences in the field log. "))
                .Append("The previous measurement provides a reference for the next visit to this location.\r\n\r\n").Append(
                    FormattableString.Invariant(
                        $"The next group should review entry {i:D4} and update the status with the date, weather conditions and time of the observation. "))
                .Append("Record the result in the local log before returning to the site.\r\n\r\n");
            if (i % 8 == 0)
            {
                sample.Append(FormattableString.Invariant($"- Check the entry for station {i:D4}.\r\n- Record the final count.\r\n\r\n"));
            }

            if (i % 16 == 0)
            {
                sample.Append(FormattableString.Invariant($"~~~text\r\nstation = {i:D4}\r\nstatus = reviewed\r\n~~~\r\n\r\n"));
            }
        }

        var name = FormattableString.Invariant($"{kib}KiB");
        log($"{name} generated {sample.Length} ASCII bytes");
        var source = sample.ToString();
        MeasureModel(source, name, log);
        return Measure(page, source, new Uri("ms-appx:///Generated.md"), name, previewFirst, log);
    }

    private static void MeasureModel(string source, string name, Action<string> log)
    {
        var phases = new List<(double Parse, double Project)>();
        for (var pass = 0; pass < 6; pass++)
        {
            var start = Stopwatch.GetTimestamp();
            var snapshot = MarkdownDocumentSnapshot.Parse(source);
            _ = snapshot.SyntaxTree;
            var parsed = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            start = Stopwatch.GetTimestamp();
            _ = new MarkdownCanvasDocument(snapshot, editing: true);
            if (pass > 0)
            {
                phases.Add((parsed, Stopwatch.GetElapsedTime(start).TotalMilliseconds));
            }
        }

        log(
            FormattableString.Invariant(
                $"{name} model medians (n=5): parse {phases.OrderBy(p => p.Parse).ElementAt(2).Parse:F1} ms, projection {phases.OrderBy(p => p.Project).ElementAt(2).Project:F1} ms"));
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(Expander))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(OverlappedPresenter))]
    private static async Task Measure(
        MarkdownEditorExample page,
        string original,
        Uri uri,
        string name,
        bool previewFirst,
        Action<string> log,
        int? editOffset = null)
    {
        var editor = (MarkdownEditor)page.FindName("Editor");
        var preview = (Expander)page.FindName("Preview");
        var reader = (MarkdownViewer)page.FindName("Reader");
        var previousWidth = editor.Width;
        var previouslyExpanded = preview.IsExpanded;
        page.ShowDocument(uri, original);
        try
        {
            await Wait(() => page.IsLoaded && page.XamlRoot is not null);
            var presenter = AppWindow.GetFromWindowId(page.XamlRoot.ContentIslandEnvironment.AppWindowId).Presenter as OverlappedPresenter;
            presenter?.Maximize();
            await Task.Delay(250);
            var usable = page.ActualWidth >= 900 ? .6 * page.ActualWidth : page.ActualWidth;
            var narrow = Math.Max(180, Math.Min(720, Math.Floor(usable) - 48));
            editor.Width = narrow;
            await Wait(() => Child<CanvasControl>(editor) is { ReadyToDraw: true, ActualWidth: > 0 });
            var canvas = Child<CanvasControl>(editor)!;
            var input = Child<TextBox>(editor)!;
            var scroll = Child<ScrollViewer>(editor)!;
            foreach (var expanded in new[] { previewFirst, !previewFirst })
            {
                log($"BEGIN {name} preview={expanded}");
                preview.IsExpanded = expanded;
                editor.FocusDocument();
                var offset = editOffset
                             ?? (editor.Document.SyntaxTree!.Descendants<ParagraphBlock>()
                                     .SelectMany(p => p.Inline?.OfType<LiteralInline>() ?? Enumerable.Empty<LiteralInline>())
                                     .First(run => run.Content.Length > 20 && char.IsLetter(original[run.Span.Start + 3])).Span.Start
                                 + 3);
                editor.SetCaretFromSourceOffset(offset);
                await Task.Delay(650);
                if (expanded && Grid.GetColumn(preview) == 1)
                {
                    var editorRight = editor.TransformToVisual(null).TransformPoint(new(editor.ActualWidth, 0)).X;
                    var previewTop = reader.TransformToVisual(null).TransformPoint(default);
                    if (reader.ActualWidth <= 0
                        || reader.ActualHeight <= 0
                        || previewTop.X < editorRight - 1
                        || previewTop.Y >= page.XamlRoot.Size.Height)
                    {
                        throw new InvalidOperationException(
                            $"Live preview {reader.ActualWidth} x {reader.ActualHeight} at {previewTop} outside the visible editing area after x={editorRight}.");
                    }
                }

                log($"{name} editor-width={narrow} preview-column={Grid.GetColumn(preview)}");
                var expected = editor.Text;
                var at = editor.Selection.ActiveSourceOffset;
                var type = new List<double>();
                var refresh = new List<double>();
                var queued = new List<double>();
                var scrolling = new List<double>();
                var resize = new List<double>();
                for (var i = 0; i < 24; i++)
                {
                    expected = expected.Insert(at + i, "x");
                    var startTime = Stopwatch.GetTimestamp();
                    var elapsed = await Frame(canvas, () => input.Text = "x", () => editor.Text == expected);
                    type.Add(elapsed);
                    if (i % 6 == 5 && expanded)
                    {
                        await Wait(() => reader.Document == editor.Document);
                        reader.UpdateLayout();
                        refresh.Add(Stopwatch.GetElapsedTime(startTime).TotalMilliseconds);
                    }

                    await Task.Delay(i % 6 == 5 ? 210 : 45);
                }

                if (editor.Selection.ActiveSourceOffset != at + 24)
                {
                    throw new InvalidOperationException("Typing lost the caret.");
                }

                Report("typing", type);
                if (expanded)
                {
                    Report("preview-layout", refresh);
                }

                var pauses = new List<double>();
                for (var i = 0; i < 28; i++)
                {
                    expected = expected.Insert(at + 24 + i, "y");
                    var interval = i < 16 ? 140 + i % 4 * 8 : 175 + (i - 16) * 35;
                    var elapsed = await QueuedFrame(canvas, () => input.Text = "y", () => editor.Text == expected, interval);
                    (i < 16 ? queued : pauses).Add(elapsed);
                }

                if (editor.Selection.ActiveSourceOffset != at + 52)
                {
                    throw new InvalidOperationException("Queued typing lost the caret.");
                }

                Report("queued-typing", queued);
                Report("typing-after-pause", pauses);
                if (editOffset.HasValue)
                {
                    var deletes = new List<double>();
                    for (var i = 0; i < 12; i++)
                    {
                        expected = expected.Remove(at + 51 - i, 1);
                        deletes.Add(
                            await QueuedFrame(
                                canvas, () => editor.HandleKey(Windows.System.VirtualKey.Back, false, false), () => editor.Text == expected,
                                145));
                    }

                    if (editor.Selection.ActiveSourceOffset != at + 40)
                    {
                        throw new InvalidOperationException("Backspace lost the caret.");
                    }

                    Report("queued-backspace", deletes);
                }

                while (editor.Text != original && editor.Formatting.CanUndo)
                {
                    editor.Undo();
                }

                if (editor.Text != original)
                {
                    throw new InvalidOperationException("Undo did not restore the README.");
                }

                await Task.Delay(350);
                for (var i = 0; i < 16; i++)
                {
                    var y = Math.Min(scroll.ScrollableHeight, 100 + i * 55);
                    scrolling.Add(
                        await Frame(canvas, () => scroll.ChangeView(null, y, null, true), () => Math.Abs(scroll.VerticalOffset - y) < 1));
                }

                Report("scroll", scrolling);
                for (var i = 0; i < 16; i++)
                {
                    var width = i % 2 == 0 ? narrow + 40 : narrow;
                    resize.Add(await Frame(canvas, () => editor.Width = width, () => Math.Abs(canvas.ActualWidth - width) < 1));
                }

                Report("resize", resize);
                if (editOffset.HasValue)
                {
                    await VerifyStructureSearch(editor, expanded ? reader : null, original);
                    if (name == "table")
                    {
                        var retained = editor.Layout!.RealizedShapeCount;
                        log(
                            $"{name} preview={expanded} retained layouts={retained} for {editor.Session.Document.Parts.Count} cell paragraphs");
                        if (retained >= 200)
                        {
                            throw new InvalidOperationException("The editor retained distant table layouts.");
                        }
                    }

                    log($"{name} preview={expanded} PASS Find, Reveal, Replace, Replace All and directed undo");
                }

                void Report(string action, List<double> samples)
                {
                    samples.Sort();

                    double Percentile(double p)
                    {
                        return samples[(int)Math.Ceiling(p * samples.Count) - 1];
                    }

                    log(
                        FormattableString.Invariant(
                            $"{name} preview={expanded} {action} n={samples.Count} median={Percentile(.5):F1} p95={Percentile(.95):F1} max={samples[^1]:F1} ms"));
                }
            }
        }
        finally
        {
            editor.Width = previousWidth;
            preview.IsExpanded = previouslyExpanded;
        }
    }

    private static async Task<double> QueuedFrame(CanvasControl canvas, Action change, Func<bool> applied, int delay)
    {
        var queue = canvas.DispatcherQueue;
        var frame = new TaskCompletionSource<double>(TaskCreationOptions.RunContinuationsAsynchronously);
        await Task.Delay(delay).ConfigureAwait(false);
        var issued = Stopwatch.GetTimestamp();
        if (!queue.TryEnqueue(async () =>
            {
                try
                {
                    frame.TrySetResult(await Frame(canvas, change, applied, issued));
                }
                catch (Exception error)
                {
                    frame.TrySetException(error);
                }
            }))
        {
            throw new InvalidOperationException("The editor dispatcher closed.");
        }

        return await frame.Task.WaitAsync(TimeSpan.FromSeconds(6)).ConfigureAwait(false);
    }

    private static async Task<double> Frame(CanvasControl canvas, Action change, Func<bool> applied, long? issued = null)
    {
        var completion = new TaskCompletionSource<double>(TaskCreationOptions.RunContinuationsAsynchronously);
        long start = 0;

        void Draw(CanvasControl sender, CanvasDrawEventArgs args)
        {
            if (applied())
            {
                completion.TrySetResult(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
            }
        }

        canvas.Draw += Draw;
        try
        {
            start = issued ?? Stopwatch.GetTimestamp();
            change();
            return await completion.Task.WaitAsync(TimeSpan.FromSeconds(6));
        }
        finally
        {
            canvas.Draw -= Draw;
        }
    }

    private static async Task Wait(Func<bool> ready)
    {
        var timer = Stopwatch.StartNew();
        while (!ready())
        {
            if (timer.Elapsed > TimeSpan.FromSeconds(6))
            {
                throw new TimeoutException("The sample did not finish updating.");
            }

            await Task.Delay(8);
        }
    }

    private static T? Child<T>(DependencyObject node)
        where T : DependencyObject
    {
        if (node is T match)
        {
            return match;
        }

        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++)
        {
            if (Child<T>(VisualTreeHelper.GetChild(node, i)) is { } child)
            {
                return child;
            }
        }

        return null;
    }
}
