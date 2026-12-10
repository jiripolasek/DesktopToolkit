// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Diagnostics;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

public partial class App
{
    private async Task MeasureStagedImageMemory()
    {
        var page = new Samples.MarkdownEditorExample();
        var editor = (MarkdownEditor)page.FindName("Editor");
        var preview = (Expander)page.FindName("Preview");
        var reader = (MarkdownViewer)page.FindName("Reader");
        this._window.Content = new ScrollViewer { Content = page };
        var folder = Directory.CreateTempSubdirectory("markdown-image-memory-");
        var path = Path.Combine(folder.FullName, "Landscape.bmp");
        var location = new Uri(Path.Combine(folder.FullName, "Document.md"));
        using var process = Process.GetCurrentProcess();
        try
        {
            WriteBitmap(path);
            var length = new FileInfo(path).Length;
            var data = new DataPackage();
            data.SetStorageItems(new[] { await StorageFile.GetFileFromPathAsync(path) });
            await WaitFor(() => editor.Layout is not null, () => "The Gallery editor did not load.");
            foreach (var expanded in new[] { false, true })
            {
                preview.IsExpanded = expanded;
                page.ShowDocument(location, "");
                await editor.PasteAsync(data.GetView());
                await Settle(true);
                page.ShowDocument(location, "");
                await Settle(false);
                await Sample("baseline");
                var previous = new WeakReference(page.Draft);
                var allocated = GC.GetTotalAllocatedBytes(true);
                await editor.PasteAsync(data.GetView());
                var pasteBytes = GC.GetTotalAllocatedBytes(true) - allocated;
                await Settle(true);
                var source = editor.Text;
                Console.WriteLine($"IMAGE preview={expanded} fileBytes={length} pasteAllocated={pasteBytes}");
                await Sample("paste");
                for (var i = 1; i <= 100; i++)
                {
                    editor.Undo();
                    await Settle(false);
                    Check(editor.Text.Length == 0 && editor.Session.CanRedo, "Undo did not restore the empty document.");
                    if (i == 1 || i % 20 == 0)
                    {
                        await Sample($"undo-{i}");
                    }

                    editor.Redo();
                    await Settle(true);
                    Check(
                        editor.Text == source && page.Draft.Count == 1 && page.Draft.ByteCount == length,
                        "Redo failed to reuse the staged buffer.");
                    if (i == 1 || i % 20 == 0)
                    {
                        await Sample($"redo-{i}");
                    }
                }

                editor.Undo();
                editor.ReplaceSource("New branch");
                Check(!editor.Session.CanRedo, "The new edit did not discard redo.");
                await Settle(false);
                await Sample("branch");
                page.ShowDocument(location, "");
                await Settle(false);
                await Sample("replace");
                Console.WriteLine($"IMAGE preview={expanded} previousDraftAlive={previous.IsAlive}");
                Check(page.Draft.ByteCount == 0, "The new document inherited the old store.");

                async Task Sample(string phase)
                {
                    await Task.Delay(100);
                    await Task.Run(() =>
                    {
                        GC.Collect();
                        GC.WaitForPendingFinalizers();
                        GC.Collect();
                    });
                    await Task.Delay(100);
                    process.Refresh();
                    Console.WriteLine(
                        $"IMAGE preview={expanded} phase={phase} staged={page.Draft.ByteCount} managed={GC.GetTotalMemory(false)} private={process.PrivateMemorySize64} working={process.WorkingSet64}");
                }
            }

            Task Settle(bool visible)
            {
                return WaitFor(
                    () => editor.Layout is { } layout
                          && (visible
                              ? layout.Boxes.SelectMany(b => b.Pictures).Any(p => p.Size.Width > 240)
                              : layout.Boxes.All(b => b.Pictures.Count == 0))
                          && (!preview.IsExpanded
                              || reader.Document == editor.Document
                              && Visuals<MarkdownEditor>(reader).Any(canvas =>
                                  ReaderPictures(canvas).Any(p => canvas.LoadedImage(p.Image)?.SizeInPixels.Width == 2048))
                              == visible),
                    () => $"Image rendering did not settle. Expected image: {visible}, preview: {preview.IsExpanded}.");
            }
        }
        finally
        {
            File.Delete(path);
            folder.Delete();
        }

        Console.WriteLine("PASS MeasureStagedImageMemory");
    }

    // Write a 6 MiB uncompressed image without a fixture-sized managed allocation.
    private static void WriteBitmap(string path)
    {
        const int width = 2048, height = 1024, bytes = width * height * 3;
        using var writer = new BinaryWriter(File.Create(path));
        writer.Write((ushort)0x4d42);
        writer.Write(54 + bytes);
        writer.Write(0);
        writer.Write(54);
        writer.Write(40);
        writer.Write(width);
        writer.Write(height);
        writer.Write((ushort)1);
        writer.Write((ushort)24);
        writer.Write(0);
        writer.Write(bytes);
        for (var i = 0; i < 4; i++)
        {
            writer.Write(0);
        }

        var row = new byte[width * 3];
        new Random(42).NextBytes(row);
        for (var y = 0; y < height; y++)
        {
            writer.Write(row);
        }
    }
}
