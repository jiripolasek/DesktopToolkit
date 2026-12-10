// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;
using Windows.Storage.Streams;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

public partial class App
{
    private async Task ReadmeSectionsAndMetadata()
    {
        const string title = "<h1>Editor Bar<br /><span style=\"font-weight: 300\">for Visual Studio</span></h1>";
        const string tag = "<a name=\"test spot\"></a>";
        var filler = string.Concat(Enumerable.Repeat("A paragraph to scroll past.\r\n\r\n", 16));
        var source = "<div align=\"center\">\r\n\r\n"
                     + title
                     + "\r\n\r\n</div>\r\n\r\n## Repeat\r\n\r\n<h2>Repeat</h2>\r\n\r\n"
                     + "~~~html\r\n<h1 id='ignored'>Example</h1>\r\n~~~\r\n\r\n"
                     + filler
                     + "<details><summary>Deep section</summary>\r\n\r\nBefore "
                     + tag
                     + "target.\r\n\r\n</details>\r\n\r\n"
                     + filler;
        var editor = new MarkdownEditor { Text = source, Width = 420, Height = 150 };
        var viewer = new MarkdownViewer { Document = editor.Document, Width = 420, Height = 150 };
        this._window.Content = new StackPanel { Children = { editor, viewer } };
        await WaitFor(() => editor.Layout is not null && viewer.IsLoaded, () => "Section controls did not load.");
        var document = editor.Document;
        var root = document.Outline.Single();
        Check(
            root.Title == "Editor Bar for Visual Studio"
            && root.Level == 1
            && root.SourceBlock.Kind == MarkdownBlockKind.Html
            && source.Substring(root.SourceStart, root.SourceLength) == title
            && root.Children.Select(h => h.Id).SequenceEqual(new[] { "repeat", "repeat-1" }),
            "The mixed heading outline lost its title, source ownership or duplicate order.");
        Check(
            !document.TryResolveFragment("#ignored", out _)
            && document.TryResolveFragment("#test%20spot", out var offset)
            && offset == source.IndexOf(tag, StringComparison.Ordinal), "A named anchor resolved to the wrong source position.");
        Check(
            editor.ScrollToHeading(root) && editor.Selection.ActiveSourceOffset == source.IndexOf("Editor Bar", StringComparison.Ordinal),
            "HTML title caret missed its text.");
        Check(
            viewer.ScrollToHeading(root.Children[1])
            && editor.NavigateToFragment("#test%20spot")
            && viewer.NavigateToFragment("#test%20spot"), "The native controls failed to follow a target inside details.");
        var caret = source.IndexOf(tag, StringComparison.Ordinal);
        Check(
            editor.Session.Document.Disclosures.Single().Expanded
            && editor.Selection.ActiveSourceOffset >= caret
            && editor.Selection.ActiveSourceOffset <= caret + tag.Length
            && editor.Text == source
            && viewer.Text == source, "Revealing a named anchor moved the caret or rewrote the file.");
        var scroll = Visuals<ScrollViewer>(viewer).First();
        await WaitFor(() => scroll.VerticalOffset > 240, () => "The viewer did not scroll to the named anchor.");
        var reader = await WaitForReader(viewer);
        var target = reader.Layout!.Boxes.Single(b => b.Part.Text.Contains("target.", StringComparison.Ordinal));
        var targetY = target.Bounds.Y - scroll.VerticalOffset;
        Check(Math.Abs(targetY) < 4, $"The named anchor landed at {targetY}.");
        editor.Text = viewer.Text = "A new document";
        Check(!editor.ScrollToHeading(root) && !viewer.ScrollToHeading(root), "A stale HTML heading navigated a new revision.");
        Console.WriteLine("PASS MixedReadmeHeadingsAndNamedAnchors");

        await this.CheckFrontMatter(editor, viewer);
        Console.WriteLine("PASS EditableYamlFrontMatterAndViewerFields");
    }

    private async Task ReadmeRepositoryResources()
    {
        var doc = new Uri("https://example.org/repo/blob/topic/docs/nested/README.md");
        var config = new MarkdownConfiguration { RepositoryRoot = new Uri("https://example.org/repo/blob/topic") };
        const string address = "../Guide%20A.md?q=x#setup";
        MarkdownResourceRequest? clicked = null;
        config.HandleLink = request =>
        {
            clicked = request;
            return true;
        };
        var editor = new MarkdownEditor { DocumentUri = doc, Configuration = config, Width = 420, Height = 150 };
        editor.OpenLink(address);
        Check(
            clicked is { Address: address, Kind: MarkdownResourceKind.Link }
            && clicked.Value.ResolvedUri?.AbsoluteUri == "https://example.org/repo/blob/topic/docs/Guide%20A.md?q=x#setup",
            "The link host lost the relative path, query or fragment.");
        const string image = "/assets/site%20logo.png";
        var requests = new List<MarkdownImageRequest>();
        config.ResolveResource = request => request.Kind == MarkdownResourceKind.Image && request.ResolvedUri is { } proposed
            ? new Uri(proposed.AbsoluteUri.Replace("/blob/", "/raw/", StringComparison.Ordinal))
            : request.ResolvedUri;
        config.OpenImageAsync = (request, _) =>
        {
            requests.Add(request);
            return Task.FromResult(typeof(App).Assembly.GetManifestResourceStream("MarkdownToolkit.Helpers.png"));
        };
        editor.Text = "![](" + image + ")";
        var viewer = new MarkdownViewer { DocumentUri = doc, Configuration = config, Document = editor.Document, Height = 120 };
        this._window.Content = new StackPanel { Children = { editor, viewer } };
        await WaitFor(() => requests.Count >= 2, () => "Both controls did not request the repository image.");
        Check(
            requests.All(r =>
                r.Address == image
                && r.DocumentUri == doc
                && r.ResolvedUri?.AbsoluteUri == "https://example.org/repo/raw/topic/assets/site%20logo.png"),
            "The host's raw image base was lost.");
        requests.Clear();
        config.RepositoryRoot = new Uri("https://example.org/other/blob/dev/");
        await WaitFor(
            () => requests.Count(r => r.ResolvedUri?.AbsolutePath.Contains("/other/raw/dev/") == true) >= 2,
            () => "A different repository reused the old image.");
        Check(
            MarkdownMedia.Request("//images.example/a", doc, config).ResolvedUri?.Host == "images.example"
            && MarkdownMedia.Request("/assets/icon.png", doc).ResolvedUri == new Uri("https://example.org/assets/icon.png"),
            "Repository resolution changed a network-path or unconfigured URI.");
        string? fragment = null;
        config.HandleLink = null;
        config.ResolveResource = _ => null;
        await MarkdownMedia.ActivateLinkAsync("#setup", doc, config, id => fragment = id);
        Check(fragment is null, "The fragment navigated after the resolver declined it.");
        config.ResolveResource = _ => new Uri(doc, "#installation");
        await MarkdownMedia.ActivateLinkAsync("#setup", doc, config, id => fragment = id);
        Check(fragment == "#installation", "The fragment ignored the host's replacement anchor.");
        await MarkdownMedia.ActivateLinkAsync("#local", null, null, id => fragment = id);
        Check(fragment == "#local", "A standalone fragment required a base URI.");
        var sample = new Samples.MarkdownEditorExample();
        var opened = (MarkdownEditor)sample.FindName("Editor");
        sample.ShowDocument(new Uri("file:///C:/docs/one.md"), "# Original");
        opened.ReplaceSource("# Current");
        Check(opened.Session.CanUndo, "Editing the first file did not create an undo step.");
        sample.ShowDocument(new Uri("file:///C:/docs/two.md"), "# Current");
        opened.Undo();
        Check(
            !opened.Session.CanUndo && opened.Text == "# Current",
            "The second file inherited undo history from a different README with the same text.");
        Console.WriteLine("PASS RepositoryRelativeResourcesAndHostOverrides");
    }

    private async Task ReadmeImageImport()
    {
        var config = new MarkdownConfiguration();
        var editor = new MarkdownEditor { Text = "Left right", Configuration = config, DocumentUri = new Uri("file:///C:/demo/README.md") };
        this._window.Content = editor;
        await WaitFor(() => editor.Layout is not null, () => "Image import editor was not ready.");
        var file = await StorageFile.GetFileFromPathAsync(Path.Combine(AppContext.BaseDirectory, "Assets", "StoreLogo.png"));
        var data = new DataPackage();
        data.SetStorageItems(new StorageFile[] { file });
        config.ImportImageAsync = (request, token) =>
        {
            token.ThrowIfCancellationRequested();
            Check(
                request.FileName == file.Name
                && request.SourceUri?.LocalPath == file.Path
                && request.DocumentUri == editor.DocumentUri
                && request.Content.ReadByte() == 0x89, "The file import request lost its bytes or context.");
            return Task.FromResult<MarkdownImageSource?>(new("assets/My logo.png", "Logo"));
        };
        editor.Session.Select(4, 1);
        Check(
            await editor.ImportImageAsync(data.GetView(), 5)
            && editor.Text == "Left ![Logo](<assets/My logo.png>)right"
            && editor.Session.Selection == new CanvasSelection(6, 6), "The dropped file or its caret missed the drop position.");
        editor.Undo();
        Check(
            editor.Text == "Left right" && editor.Session.Selection == new CanvasSelection(4, 1) && !editor.Session.CanUndo,
            "Undo did not restore the selection preceding the drop.");
        editor.Redo();
        Check(
            editor.Text == "Left ![Logo](<assets/My logo.png>)right" && editor.Session.Selection == new CanvasSelection(6, 6),
            "Redo did not restore the dropped file and caret.");
        const string html = "<table><tr><td><p>Before</p><p>After</p></td></tr></table>";
        editor.Text = html;
        var child = editor.Session.Document.Parts.Single(part => part.Text == "After");
        Check(
            await editor.ImportImageAsync(data.GetView(), child.Start + 2)
            && editor.Session.Document.Parts.Single(part => part.Runs.Any(r => r.Image?.Label == "Logo")).Cell is not null
            && editor.Text.Contains("<p>Before</p><p>Af<img")
            && editor.Text.EndsWith("ter</p></td></tr></table>"), "An image drop escaped the HTML cell paragraph.");
        editor.Undo();
        Check(editor.Text == html, "Undo did not restore the rich cell.");
        editor.Text = "Left right";
        var bitmap = new DataPackage();
        bitmap.SetBitmap(RandomAccessStreamReference.CreateFromFile(file));
        var imports = 0;
        config.ImportImageAsync = (request, _) =>
        {
            Check(
                request.SourceUri is null && request.ContentType == "image/png" && request.Content.ReadByte() == 0x89,
                "A pasted screenshot was not PNG.");
            imports++;
            return Task.FromResult<MarkdownImageSource?>(new("images/capture.png", "Screenshot"));
        };
        editor.Session.Select(10, 5);
        await editor.PasteAsync(bitmap.GetView());
        Check(imports == 1 && editor.Text == "Left ![Screenshot](images/capture.png)", "Screenshot paste failed to replace the selection.");
        editor.Undo();
        Check(
            editor.Text == "Left right" && editor.Session.Selection == new CanvasSelection(10, 5),
            "Undo lost the screenshot paste selection.");
        var started = new TaskCompletionSource();
        var finish = new TaskCompletionSource<MarkdownImageSource?>();
        config.ImportImageAsync = (_, _) =>
        {
            started.SetResult();
            return finish.Task;
        };
        var pending = editor.PasteAsync(bitmap.GetView());
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        editor.Text = "Another document";
        finish.SetResult(new("late.png", "Late"));
        await pending;
        Check(editor.Text == "Another document", "A late asset import edited a different revision.");
        config.ImportImageAsync = (_, _) => Task.FromResult<MarkdownImageSource?>(null);
        await editor.PasteAsync(bitmap.GetView());
        Check(editor.Text == "Another document", "A canceled import changed the document.");
        editor.Text = "Use <code>example</code> here.";
        var middle = editor.Session.Document.Text.IndexOf("example", StringComparison.Ordinal) + 3;
        config.ImportImageAsync = (_, _) =>
        {
            imports++;
            return Task.FromResult<MarkdownImageSource?>(new("capture.png", "Screenshot"));
        };
        var prior = imports;
        Check(
            !await editor.ImportImageAsync(bitmap.GetView(), middle) && imports == prior && editor.Text == "Use <code>example</code> here.",
            "Dropping into inline code imported an asset as literal markup.");
        editor.Text = "Use " + (char)96 + "example" + (char)96 + " here.";
        editor.Session.Select(8, 6);
        await editor.PasteAsync(bitmap.GetView());
        Check(
            imports == prior && editor.Session.Selection == new CanvasSelection(8, 6) && !editor.Session.CanUndo,
            "Pasting over code invoked the host or moved the selection.");
        editor.Text = "See <https://example.org> now.";
        Check(
            !await editor.ImportImageAsync(data.GetView(), 12) && imports == prior && editor.Text == "See <https://example.org> now.",
            "A drop rewrote the address inside an autolink.");

        config.ImportImageAsync = (_, _) =>
        {
            imports++;
            return Task.FromResult<MarkdownImageSource?>(new("assets/a|b.png", "_draft_ :rocket:"));
        };
        editor.Text = "See [**docs**](guide.md) next";
        Check(
            await editor.ImportImageAsync(data.GetView(), 6)
            && editor.Text == "See [**do![\\_draft\\_ \\:rocket\\:](assets/a|b.png)cs**](guide.md) next"
            && editor.Session.Document.Parts.Single().Runs.Single(r => r.Image is not null) is
                { Image.Label: "_draft_ :rocket:", Style: var style }
            && style.HasFlag(MarkdownStyle.Bold | MarkdownStyle.LinkLabel),
            "The imported image lost its literal label, formatting or link.");
        const string pipe = "| L | R |\n| --- | --- |\n| before | after |";
        editor.Text = pipe;
        var cell = editor.Session.Document.Parts.Single(p => p.Text == "before");
        Check(
            await editor.ImportImageAsync(data.GetView(), cell.Start + 2)
            && editor.Text.Contains("be![\\_draft\\_ \\:rocket\\:](assets/a\\|b.png)fore")
            && editor.Session.Document.Parts.Single(p => p.Runs.Any(r => r.Image?.Url == "assets/a|b.png")).Column == 0
            && editor.Session.Document.Parts.Single(p => p.Text == "after").Column == 1, "An imported address split the pipe table.");
        editor.Text = @"Left \";
        Check(
            await editor.ImportImageAsync(data.GetView(), 6) && editor.Session.Document.Text == "Left \\\uFFFC",
            "A literal backslash swallowed the image marker.");

        var nonImage = await StorageFile.GetFileFromPathAsync(Path.Combine(AppContext.BaseDirectory, "Assets", "ReleaseGuide.md"));
        var withText = new DataPackage();
        withText.SetStorageItems(new StorageFile[] { nonImage });
        withText.SetText("https://example.org/");
        editor.Text = "Guide";
        editor.Session.Select(5, 0);
        prior = imports;
        await editor.PasteAsync(withText.GetView());
        Check(imports == prior && editor.Text == "[Guide](https://example.org/)", "An unsupported file swallowed the available text.");

        var withBitmap = new DataPackage();
        withBitmap.SetStorageItems(new StorageFile[] { nonImage });
        withBitmap.SetBitmap(RandomAccessStreamReference.CreateFromFile(file));
        withBitmap.SetText("Plain form");
        config.ImportImageAsync = (request, _) =>
        {
            imports++;
            Check(request.SourceUri is null && request.ContentType == "image/png", "An unsupported file took precedence over the bitmap.");
            return Task.FromResult<MarkdownImageSource?>(null);
        };
        editor.Text = "Keep";
        editor.Session.Select(4, 0);
        await editor.PasteAsync(withBitmap.GetView());
        Check(
            imports == prior + 1 && editor.Text == "Keep" && editor.Session.Selection == new CanvasSelection(4, 0),
            "Canceling an offered bitmap fell through to text.");
        await editor.PasteAsync(withBitmap.GetView(), plainText: true);
        Check(imports == prior + 1 && editor.Text == "Plain form", "Paste as plain text invoked the image host.");
        var rich = new DataPackage();
        rich.SetBitmap(RandomAccessStreamReference.CreateFromFile(file));
        rich.SetData(MarkdownClipboard.MarkdownFormat, "**Markdown**");
        rich.SetText("Plain form");
        editor.Session.Select(10, 0);
        await editor.PasteAsync(rich.GetView());
        Check(imports == prior + 1 && editor.Text == "**Markdown**", "Import shadowed the native Markdown clipboard format.");

        var entered = new TaskCompletionSource<CancellationToken>();
        var delayed = new TaskCompletionSource<MarkdownImageSource?>();
        config.ImportImageAsync = (_, token) =>
        {
            entered.SetResult(token);
            return delayed.Task;
        };
        editor.Text = "Left right";
        editor.Session.Select(10, 5);
        pending = editor.PasteAsync(bitmap.GetView());
        var cancellation = await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        editor.Session.Select(0, 0);
        editor.Session.Select(10, 5);
        delayed.SetResult(new("late.png", "Late"));
        await pending;
        Check(
            cancellation.IsCancellationRequested
            && editor.Text == "Left right"
            && editor.Session.Selection == new CanvasSelection(10, 5)
            && !editor.Session.CanUndo, "Restoring a selection revived an obsolete import.");
        Console.WriteLine("PASS PasteBitmapAndDropImageWithHostImport");
    }
}
