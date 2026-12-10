// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Diagnostics;
using JPSoftworks.DesktopToolkit.Controls.Samples;
using Microsoft.UI.Xaml.Controls;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

internal static partial class ReadmeResponsiveness
{
    [WinRT.DynamicWindowsRuntimeCast(typeof(Expander))]
    internal static async Task MeasureMemory(MarkdownEditorExample page, Action<string> log)
    {
        var editor = (MarkdownEditor)page.FindName("Editor");
        var preview = (Expander)page.FindName("Preview");
        var reader = (MarkdownViewer)page.FindName("Reader");
        var uri = new Uri("ms-appx:///Generated.md");
        var table = LargeTable();
        var paragraph = LongParagraph();
        const string small = "# Field notes\r\n\r\nA small document.";
        using var process = Process.GetCurrentProcess();
        editor.Width = 720;
        preview.IsExpanded = true;
        page.ShowDocument(uri, small);
        await Wait(() => reader.Document == editor.Document);
        preview.IsExpanded = false;
        await Sample(0, "small", true);
        for (var cycle = 1; cycle <= 3; cycle++)
        {
            foreach (var (name, source) in new[] { ("table", table), ("paragraph", paragraph) })
            {
                page.ShowDocument(uri, source);
                var offset = source.IndexOf(EditHere, StringComparison.Ordinal);
                editor.SetCaretFromSourceOffset(offset);
                await Sample(cycle, name + "-closed");
                preview.IsExpanded = true;
                await Wait(() => reader.Document == editor.Document);
                for (var i = 0; i < 12; i++)
                {
                    var input = Child<TextBox>(editor)!;
                    input.Text = "x";
                    await Wait(() => editor.Selection.ActiveSourceOffset == offset + i + 1);
                }

                await Wait(() => reader.Document == editor.Document);
                await Sample(cycle, name + "-edited-open");
                preview.IsExpanded = false;
                page.ShowDocument(uri, small);
                await Sample(cycle, "small-after-" + name, true);
            }
        }

        async Task Sample(int cycle, string phase, bool collect = false)
        {
            await Task.Delay(350);
            if (collect)
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
                GC.Collect();
                await Task.Delay(100);
            }

            process.Refresh();
            log(
                FormattableString.Invariant(
                    $"MEM cycle={cycle} phase={phase} collected={collect} private={process.PrivateMemorySize64} working={process.WorkingSet64} peakWorking={process.PeakWorkingSet64} managed={GC.GetTotalMemory(false)} heapCommitted={GC.GetGCMemoryInfo().TotalCommittedBytes} readerChars={reader.Document.Text.Length}"));
        }
    }
}
