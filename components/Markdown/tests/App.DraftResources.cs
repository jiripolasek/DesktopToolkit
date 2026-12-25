// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

public partial class App
{
    private async Task StagedImageSave()
    {
        var sample = new Samples.MarkdownEditorExample { Width = 960 };
        var editor = (MarkdownEditor)sample.FindName("Editor");
        var reader = (MarkdownViewer)sample.FindName("Reader");
        var preview = (Expander)sample.FindName("Preview");
        var status = (TextBlock)sample.FindName("FileStatus");

        // Keep the preview in view even on a short test desktop.
        this._window.Content = new Viewbox { Child = sample };
        preview.IsExpanded = true;
        await WaitFor(() => editor.Layout is not null && reader.IsLoaded, () => "The staging sample did not load.");
        var folder = Directory.CreateTempSubdirectory("markdown-staging-");
        var original = Path.Combine(folder.FullName, "Original image.png");
        var target = Path.Combine(folder.FullName, "My copy.md");
        var assets = Path.Combine(folder.FullName, "assets");
        try
        {
            var bytes = await File.ReadAllBytesAsync(Path.Combine(AppContext.BaseDirectory, "Assets", "StoreLogo.png"));
            await File.WriteAllBytesAsync(original, bytes);
            await File.WriteAllTextAsync(target, "previous");
            var file = await StorageFile.GetFileFromPathAsync(target);
            var data = new DataPackage();
            data.SetStorageItems(new[] { await StorageFile.GetFileFromPathAsync(original) });
            var before = editor.Text;
            editor.Session.Select(1, 1);
            await editor.PasteAsync(data.GetView());
            var address = editor.Document.Resources.Destinations.Single(d => d.Address.StartsWith("draft-asset:", StringComparison.Ordinal))
                .Address;
            var staged = editor.Text;
            Check(
                !Directory.Exists(assets)
                && status.Text.Contains("1 image to save")
                && !staged.Contains(folder.FullName)
                && staged != before, "Import leaked the file path or persisted an image.");

            bool Visible(string url)
            {
                return reader.Document == editor.Document
                       && reader.ResourceOwnerId == editor.ResourceOwnerId
                       && editor.Layout?.Boxes.SelectMany(b => b.Pictures)
                           .Any(p => p.Image.Url == url && !editor.IsImageUnavailable(p.Image))
                       == true
                       && Visuals<MarkdownEditor>(reader).Any(canvas =>
                           ReaderPictures(canvas).Any(p => p.Image.Label == "Original image" && canvas.LoadedImage(p.Image) is not null));
            }

            await WaitFor(() => Visible(address), () => "The staged image did not reach the editor and preview.");
            File.Delete(original);
            editor.Undo();
            Check(editor.Text == before && status.Text.Contains("0 images to save"), "Undo retained a live image.");
            Check(
                await sample.SaveDocumentCopyAsync(file, editor.Document) == 0
                && !Directory.Exists(assets)
                && await File.ReadAllTextAsync(target) == before, "Saving the undone revision wrote image bytes.");
            await WaitFor(() => reader.Document == editor.Document, () => "Undo did not update the preview.");
            editor.Redo();
            await WaitFor(() => Visible(address), () => "Redo lost the image after the original was deleted.");
            Check(editor.Text == staged, "Saving discarded redo history.");
            var run = editor.Session.Document.Parts.Single(p => p.Runs.Any(r => r.Image?.Url == address));
            var position = run.Start + run.Runs.Single(r => r.Image?.Url == address).Start;
            editor.Session.Select(position, position + 1);
            await EditResourceDialog(
                editor, editor.EditImageAsync,
                dialog =>
                {
                    Check(
                        ImageName(dialog)?.Text == "Original image.png"
                        && FindField(dialog, "AltText").Text == "Original image"
                        && FindField(dialog, "Address").Text == "", "Image properties lost the original filename after redo.");
                }, preview: true);
            Check(
                editor.Text == staged && sample.Draft.ByteCount == bytes.Length,
                "Reading the name changed the draft or duplicated the buffer.");
            var request = new MarkdownImageRequest(new(address, ""), address, null, null, editor.ResourceOwnerId);
            var open = editor.Configuration!.OpenImageAsync!;
            using var first = await open(request, default);
            using var second = await open(request, default);
            Check(
                first is not null
                && second is not null
                && !ReferenceEquals(first, second)
                && first.ReadByte() == bytes[0]
                && second.Position == 0
                && await open(request with { ResourceOwnerId = Guid.NewGuid() }, default) is null,
                "The store shared a stream or granted access to another owner.");
            editor.ReplaceSource(staged + "\n\n![duplicate](" + address + ")");
            var captured = editor.Document;
            editor.Session.Select(2, 0);
            var selection = editor.Session.Selection;
            Check(
                await sample.SaveDocumentCopyAsync(file, captured) == 1
                && captured == editor.Document
                && selection == editor.Session.Selection, "Save mutated the draft or selection, or wrote a duplicate.");
            var image = Directory.GetFiles(assets).Single();
            var path = "assets/" + Path.GetFileName(image);
            var saved = await File.ReadAllTextAsync(target);
            Check(
                saved == captured.Text.Replace(address, path) && (await File.ReadAllBytesAsync(image)).AsSpan().SequenceEqual(bytes),
                "Export changed non-address text or image bytes.");
            var edit = Visuals<AppBarButton>(sample).Single(b => AutomationProperties.GetAutomationId(b) == "CanvasEditSource");
            editor.SetCaretFromSourceOffset(editor.Text.Length);
            Invoke(edit);
            var source = (TextBox)sample.FindName("SourceEditor");
            await WaitFor(() => source.IsLoaded && source.Visibility == Microsoft.UI.Xaml.Visibility.Visible, () => "Source did not open.");
            Check(
                source.Text == saved.ReplaceLineEndings("\r")
                && source.SelectionStart == source.Text.Length
                && !source.Text.Contains(address["draft-asset:".Length..])
                && path.StartsWith("assets/Original-image-", StringComparison.Ordinal),
                "Source exposed the private ID, lost the caret or differed from the saved file.");
            source.SelectedText = "\r\rLiteral " + path;
            source.Select(source.Text.Length, 0);
            Invoke((AppBarButton)sample.FindName("ApplySourceButton"));
            await WaitFor(() => editor.Visibility == Microsoft.UI.Xaml.Visibility.Visible, () => "The source edit did not apply.");
            Check(
                editor.Text.ReplaceLineEndings("\n") == captured.Text.ReplaceLineEndings("\n") + "\n\nLiteral " + path,
                "A source edit changed an image binding or a literal path.");
            Check(
                editor.Selection.ActiveSourceOffset == editor.Text.Length,
                $"The source caret landed at {editor.Selection.ActiveSourceOffset}, expected {editor.Text.Length}.");
            editor.Undo();
            Check(editor.Text == captured.Text, "The projected source edit was not one undo.");
            var stamp = File.GetLastWriteTimeUtc(image);
            await sample.SaveDocumentCopyAsync(file, captured);
            Check(stamp == File.GetLastWriteTimeUtc(image), "Repeated save replaced the immutable asset.");
            editor.Undo();
            Check(editor.Text == staged, "Save consumed an undo entry.");
            try
            {
                await sample.SaveDocumentCopyAsync(file, MarkdownDocumentSnapshot.Parse("![foreign](draft-asset:missing)"));
                Check(false, "A missing asset was published.");
            }
            catch (IOException)
            {
            }

            Check(
                await File.ReadAllTextAsync(target) == saved && Directory.GetFiles(assets).Length == 1,
                "A failed plan modified the target.");
            await File.WriteAllTextAsync(image, "unrelated");
            try
            {
                await sample.SaveDocumentCopyAsync(file, editor.Document);
                Check(false, "A changed asset was overwritten.");
            }
            catch (IOException)
            {
            }

            Check(
                await File.ReadAllTextAsync(image) == "unrelated" && await File.ReadAllTextAsync(target) == saved,
                "A collision modified the existing files.");
            await File.WriteAllBytesAsync(image, bytes);
            var mixed = $"![public]({path})\r\n\r\n<img src='{address}'>\n\n![shared][key]\n\n[key]: {address}";
            editor.ReplaceSource(mixed);
            Invoke(edit);
            await WaitFor(() => source.Visibility == Microsoft.UI.Xaml.Visibility.Visible, () => "Mixed source did not open.");
            Check(
                !source.Text.Contains(address) && source.Text.StartsWith($"![public]({path})", StringComparison.Ordinal),
                "Source mode changed a matching public link or exposed a private address.");
            source.Text = source.Text.Replace("![shared]", "![changed]");
            Invoke((AppBarButton)sample.FindName("ApplySourceButton"));
            await WaitFor(() => editor.Visibility == Microsoft.UI.Xaml.Visibility.Visible, () => "Mixed source did not close.");
            Check(editor.Text == mixed.Replace("![shared]", "![changed]"), "A public destination was rebound to a staged image.");
            var owner = editor.ResourceOwnerId;
            sample.ShowDocument(new Uri(target), saved);
            await WaitFor(() => Visible(path), () => "Reopening the exported document failed to load its relative image.");
            Check(owner != editor.ResourceOwnerId && !editor.Session.CanUndo, "Reopening retained the previous draft identity or history.");
            Console.WriteLine("PASS StagedImageSave");
        }
        finally
        {
            if (Directory.Exists(assets))
            {
                foreach (var name in Directory.GetFiles(assets))
                {
                    File.Delete(name);
                }

                Directory.Delete(assets);
            }

            File.Delete(original);
            File.Delete(target);
            folder.Delete();
        }
    }

    private async Task DraftResourceTransfer()
    {
        var a = new Samples.MarkdownEditorExample();
        var b = new Samples.MarkdownEditorExample();
        var source = (MarkdownEditor)a.FindName("Editor");
        var target = (MarkdownEditor)b.FindName("Editor");
        var configuration = source.Configuration!;
        var bytes = await File.ReadAllBytesAsync(Path.Combine(AppContext.BaseDirectory, "Assets", "StoreLogo.png"));
        using var stream = new MemoryStream(bytes);
        var image = await configuration.ImportImageAsync!(
            new(stream, @"C:\private\Photo.png", "image/png", null, null, source.ResourceOwnerId), default);
        var markdown = "![x](" + image!.Url + ")";
        foreach (var item in new[] { new MarkdownClipboard("x", markdown), new MarkdownClipboard("", markdown, image.Url, image) })
        {
            var data = item.Package(null, configuration: configuration, ownerId: source.ResourceOwnerId).GetView();
            Check(
                data.Contains(MarkdownClipboard.TransferFormat)
                && !data.Contains(MarkdownClipboard.ImageSourceFormat)
                && !data.Contains(MarkdownClipboard.MarkdownFormat)
                && !(await data.GetTextAsync()).Contains("draft-asset:"), "A private transfer exposed the original address.");
            target.LoadSource("");
            await target.PasteAsync(data);
            var copy = target.Document.Resources.Destinations.Single().Address;
            Check(
                copy != image.Url && copy.StartsWith("draft-asset:", StringComparison.Ordinal), "Cross-draft paste reused the source ID.");
            target.Undo();
            Check(target.Text == "" && !target.Session.CanUndo, "A transfer was not a single edit.");
            target.Redo();
            Check(target.Text.Contains(copy), "Redo lost the imported copy.");
            var request = new MarkdownImageRequest(new(copy, ""), copy, null, null, target.ResourceOwnerId);
            using var read = await target.Configuration!.OpenImageAsync!(request, default);
            Check(read?.ReadByte() == bytes[0], "Imported image bytes are unavailable.");
            target.LoadSource("safe");
            await target.PasteAsync(new MarkdownClipboard("x", markdown).Package(null).GetView());
            Check(target.Text == "safe", "Pasted raw Markdown adopted a foreign ID.");
        }

        var last = new MarkdownClipboard("x", markdown).Package(null, configuration: configuration, ownerId: source.ResourceOwnerId)
            .GetView();
        await target.PasteAsync(last);
        var copiedAddress = target.Document.Resources.Destinations.Single().Address;
        var oldDraft = a.Draft;
        using var pendingRead = await oldDraft.OpenAsync(new(image, image.Url!, null, null, oldDraft.Id), default);
        a.ShowDocument(new Uri(Path.Combine(AppContext.BaseDirectory, "another.md")), "another");
        Check(
            oldDraft.Count == 0 && oldDraft.ByteCount == 0 && pendingRead?.ReadByte() == bytes[0],
            "Discarding a draft retained the store or broke an outstanding read.");
        target.Undo();
        target.Redo();
        var ownedRequest = new MarkdownImageRequest(new(copiedAddress, ""), copiedAddress, null, null, target.ResourceOwnerId);
        using var owned = await target.Configuration!.OpenImageAsync!(ownedRequest, default);
        Check(
            target.Configuration.ResourceTransfer!.GetImageDisplayName!(ownedRequest) == "Photo.png",
            "An authorized cross-draft paste lost the filename.");
        Check(
            target.Text.Contains(copiedAddress) && owned?.ReadByte() == bytes[0], "Discarding the source invalidated a transferred asset.");
        target.LoadSource("safe");
        await target.PasteAsync(last);
        Check(target.Text == "safe", "Discarding the source failed to revoke the handle.");
        var denied = new DataPackage();
        denied.SetData(MarkdownClipboard.TransferFormat, "invalid");
        denied.SetText("fallback");
        await target.PasteAsync(denied.GetView());
        Check(target.Text == "safe", "An invalid transfer inserted text.");
        var store = new Samples.MarkdownImageDraft();
        using var tooLarge = new OversizedImageStream();
        try
        {
            await store.StageAsync(new(tooLarge, "Large.png", "image/png", null, null, store.Id), default);
            Check(false, "An oversized input passed the staging budget.");
        }
        catch (IOException)
        {
        }

        Check(store.ByteCount == 0 && store.Count == 0, "A rejected image consumed staging capacity.");
        for (var i = 0; i <= 256; i++)
        {
            using var content = i == 0 ? new StreamingImage(bytes) : new MemoryStream(bytes);
            try
            {
                await store.StageAsync(new(content, "Photo.png", "image/png", null, null, store.Id), default);
                Check(i < 256, "The staging budget was exceeded.");
            }
            catch (IOException) when (i == 256)
            {
            }
        }

        Check(
            store.Count == 256 && store.ByteCount == 256L * bytes.Length,
            "The store miscounted image bytes or discarded existing entries.");
        Console.WriteLine("PASS DraftResourceTransfer");
    }

    private async Task ResourceOwnerIsolation()
    {
        foreach (var scheme in new[] { "http:", "HTTPS:", "file:", "ms-appx:", "mailto:", "c:", "images/" })
        {
            try
            {
                _ = new MarkdownResourceTransfer(new[] { scheme }, (_, _) => true);
                Check(false, "Accepted prefix " + scheme);
            }
            catch (ArgumentException)
            {
            }
        }

        var id = Guid.NewGuid();
        var other = Guid.NewGuid();
        var calls = new List<Guid?>();
        var began = new TaskCompletionSource();
        var completed = new TaskCompletionSource<string?>();
        var config = new MarkdownConfiguration
        {
            ResourceTransfer = new MarkdownResourceTransfer(new[] { "draft-asset:" }, (owner, _) => owner == id)
            {
                ImportAsync = (request, _) =>
                {
                    began.TrySetResult();
                    return completed.Task;
                },
            },
            ResolveResource = request => throw new InvalidOperationException("A private address reached the resolver."),
            HandleLink = request =>
            {
                calls.Add(request.ResourceOwnerId);
                return true;
            },
            OpenImageAsync = (request, _) =>
            {
                calls.Add(request.ResourceOwnerId);
                return Task.FromResult<Stream?>(null);
            },
        };
        const string address = "draft-asset:test";
        var request = MarkdownMedia.ImageRequest(new(address, "photo"), null, address, config, ownerId: other);
        using var blocked = await MarkdownMedia.OpenImageDataAsync(
            request, config.OpenImageAsync, default, transfer: config.ResourceTransfer);
        await MarkdownMedia.ActivateLinkAsync(address, null, config, _ => { }, ownerId: other);
        Check(blocked is null && request.ResolvedUri is null && calls.Count == 0, "Private fallback or foreign access.");
        await MarkdownMedia.ActivateLinkAsync(address, null, config, _ => { }, ownerId: id);
        Check(calls.Count == 1 && calls[0] == id, "Private link lost its owner.");
        var editor = new MarkdownEditor { ResourceOwnerId = id, Configuration = config, Text = "start" };
        this._window.Content = editor;
        await WaitFor(() => editor.Layout is not null, () => "Owner test editor did not load.");
        var data = new DataPackage();
        data.SetData(MarkdownClipboard.TransferFormat, "handle");
        var paste = editor.PasteAsync(data.GetView());
        await began.Task.WaitAsync(TimeSpan.FromSeconds(4));
        editor.ResourceOwnerId = other;
        editor.ResourceOwnerId = id;
        completed.SetResult("late");
        await paste;
        Check(editor.Text == "start" && !editor.Session.CanUndo, "An obsolete owner operation committed after A-B-A.");
        editor.LoadSource("![photo](" + address + ")");
        editor.Session.Select(editor.Session.Document.Text.Length, 0);
        var selection = editor.Session.Selection;
        Check(
            !editor.CopySelection(cut: true)
            && editor.Text.Contains(address)
            && editor.Session.Selection == selection
            && !editor.Session.CanUndo, "A denied cut changed the selection or document.");
        Console.WriteLine("PASS ResourceOwnerIsolation");
    }

    private sealed class OversizedImageStream : MemoryStream
    {
        public override long Length => long.MaxValue;
    }

    private sealed class StreamingImage(byte[] bytes) : MemoryStream(bytes, writable: false)
    {
        public override bool CanSeek => false;
    }
}
