// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Documents;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

public partial class App
{
    private async Task PublicSourceContracts()
    {
        var host = new TextBlock { Text = "first" };
        var editor = new MarkdownEditor { DataContext = host, Height = 140 };
        this._window.Content = editor;
        editor.SetBinding(MarkdownEditor.TextProperty, new Binding { Path = new(nameof(TextBlock.Text)), Mode = BindingMode.OneWay });
        await WaitFor(() => editor.IsLoaded && editor.Document.Text == "first", () => "The one-way source did not load.");
        editor.ReplaceSource("local");
        Check(
            editor.Text == "local" && Equals(editor.GetValue(MarkdownEditor.TextProperty), "local") && host.Text == "first",
            "Local editing violated one-way binding.");
        editor.Undo();
        editor.Redo();
        host.Text = "second";
        Check(
            editor.Text == "second" && editor.Document.Text == "second" && !editor.Formatting.CanUndo,
            "The next bound file did not reset the edit session.");
        var replacement = new TextBlock { Text = "third" };
        editor.DataContext = replacement;
        Check(editor.Text == "third", "Changing data context did not switch the one-way source.");
        editor.Text = "detached";
        replacement.Text = "obsolete";
        Check(editor.Text == "detached", "An explicitly replaced binding retained its old source.");
        editor.SetBinding(
            MarkdownEditor.TextProperty,
            new Binding
            {
                Mode = BindingMode.TwoWay,
                Source = replacement,
                Path = new(nameof(TextBlock.Text)),
                UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged,
            });
        editor.ReplaceSource("two way");
        Check(replacement.Text == "two way" && editor.Document.Text == replacement.Text, "Two-way editing did not write back.");
        editor.ClearValue(MarkdownEditor.TextProperty);

        var options = new MarkdownConfiguration();
        editor.Configuration = options;
        var supplied = MarkdownDocumentSnapshot.Parse("# Loaded", MarkdownFeatures.None);
        editor.SetValue(MarkdownEditor.DocumentProperty, supplied);
        Check(
            editor.Document == supplied
            && editor.Text == supplied.Text
            && !editor.Formatting.CanUndo
            && editor.FindAll("Loaded").Count == 1
            && editor.NavigateToFragment("#loaded"), "Assigning a snapshot split navigation, search and editing.");
        options.WriteFeatures = MarkdownFeatures.None;
        Check(editor.Document == supplied, "An authoring-only change replaced the supplied snapshot.");
        editor.ReplaceSource("## Changed");
        Check(editor.Document.ReadFeatures == MarkdownFeatures.None, "The edit changed the supplied dialect.");
        editor.ClearValue(MarkdownEditor.DocumentProperty);
        Check(
            editor.Text.Length == 0 && !editor.Formatting.CanUndo && !editor.NavigateToFragment("#loaded"),
            "Clearing the snapshot retained the prior session.");

        var documentHost = new ContentControl { Content = supplied };
        editor.SetBinding(
            MarkdownEditor.DocumentProperty,
            new Binding { Mode = BindingMode.OneWay, Source = documentHost, Path = new(nameof(ContentControl.Content)) });
        editor.ReplaceSource("edited");
        Check(editor.Document.Text == "edited" && documentHost.Content == supplied, "Editing a bound snapshot changed its source.");
        var next = MarkdownDocumentSnapshot.Parse("replacement", MarkdownFeatures.All);
        documentHost.Content = next;
        Check(
            editor.Document == next && editor.Text == next.Text && !editor.Formatting.CanUndo,
            "The editor missed the next bound snapshot.");
        editor.ClearValue(MarkdownEditor.DocumentProperty);

        editor.LoadSource("alpha");
        var events = new List<(string Source, string Style, bool Undo, bool Redo)>();
        _ = editor.Formatting;
        editor.DocumentChanged += (_, _) =>
            events.Add((editor.Text, editor.Formatting.ParagraphStyleName, editor.Formatting.CanUndo, editor.Formatting.CanRedo));
        editor.ReplaceSource("# beta");
        editor.Undo();
        Check(
            events.Count == 2
            && events[0] == ("# beta", WinUIResourceStrings.FormatDefault("HeadingFormat", 1), true, false)
            && events[1] == ("alpha", WinUIResourceStrings.Get("Paragraph"), false, true),
            "DocumentChanged published stale formatting or history.");

        var editorToken = editor.RegisterPropertyChangedCallback(
            MarkdownEditor.TextProperty, (_, _) =>
            {
                if (editor.Text == "HELLO!")
                {
                    editor.Text = "hello!";
                }
            });
        events.Clear();
        editor.ReplaceSource("HELLO!");
        editor.UnregisterPropertyChangedCallback(MarkdownEditor.TextProperty, editorToken);
        Check(
            editor.Text == "hello!"
            && editor.Document.Text == editor.Text
            && editor.FindAll("hello!", MarkdownSearchOptions.MatchCase).Count == 1
            && events.Count == 1
            && events[0].Source == "hello!", "Host normalization published an obsolete editor revision.");
        var viewer = new MarkdownViewer();
        viewer.RegisterPropertyChangedCallback(
            MarkdownViewer.TextProperty, (_, _) =>
            {
                if (viewer.Text == "TITLE")
                {
                    viewer.Text = "title";
                }
            });
        viewer.Document = MarkdownDocumentSnapshot.Parse("TITLE");
        Check(
            viewer.Text == "title"
            && viewer.Document.Text == viewer.Text
            && viewer.FindAll("title", MarkdownSearchOptions.MatchCase).Count == 1,
            "Host normalization published an obsolete viewer revision.");
        var exact = MarkdownDocumentSnapshot.Parse("final", MarkdownFeatures.None);
        viewer.RegisterPropertyChangedCallback(
            MarkdownViewer.DocumentProperty, (_, _) =>
            {
                if (viewer.Document.Text == "intermediate")
                {
                    viewer.Document = exact;
                }
            });
        viewer.Text = "intermediate";
        viewer.Configuration = new() { ReadFeatures = MarkdownFeatures.All };
        Check(viewer.Document == exact && viewer.Text == "final", "A nested host snapshot lost ownership of its dialect.");
    }

    private static void PublicConfigurationReplacement()
    {
        var visit = new MarkdownBlockExtension("visit", MarkdownBlockSyntax.SingleLine("::visit ").WithoutResources());
        var emoji = new StarEmojiProvider();
        var supplied = MarkdownDocumentSnapshot.Parse(
            "::visit North\n\nNotes",
            new MarkdownConfiguration { ReadFeatures = MarkdownFeatures.None, EmojiProvider = emoji, BlockExtensions = new[] { visit }, });
        var original = new MarkdownConfiguration();
        var editor = new MarkdownEditor { Configuration = original, Document = supplied };
        var viewer = new MarkdownViewer { Configuration = original, Document = supplied };
        Check(editor.TrySetSelection(new(supplied, supplied.Text.Length, supplied.Text.Length - 5)), "Cannot select notes.");
        var selection = editor.Selection;
        original.WriteFeatures = MarkdownFeatures.None;
        var replacement = new MarkdownConfiguration { WriteFeatures = MarkdownFeatures.None };
        editor.Configuration = viewer.Configuration = replacement;
        original.ReadFeatures = MarkdownFeatures.All;
        Check(
            editor.Document == supplied
            && viewer.Document == supplied
            && editor.Document.Blocks[0].ExtensionId == "visit"
            && editor.TrySetSelection(selection)
            && editor.Selection.AnchorSourceOffset > editor.Selection.ActiveSourceOffset,
            "An equivalent configuration or a detached observer changed the supplied snapshot or directed selection.");
        var reverse = new MarkdownEditor { Document = supplied, Configuration = new() { Theme = new() } };
        Check(reverse.Document == supplied, "A theme-only configuration overrode a document assigned first.");
        editor.ReplaceSource(supplied.Text + " updated");
        Check(
            editor.Document.Blocks[0].ExtensionId == "visit"
            && editor.Document.ReadFeatures == MarkdownFeatures.None
            && editor.Document.EmojiProvider == emoji
            && editor.Formatting.CanUndo, "The next edit discarded the supplied dialect.");
        var edited = editor.Document;
        editor.Configuration = new() { IsFindBarEnabled = false };
        Check(editor.Document == edited && editor.Formatting.CanUndo, "Replacing presentation settings changed the revision or history.");
        editor.Undo();
        Check(editor.Text == supplied.Text && editor.Document.Blocks[0].ExtensionId == "visit", "Undo lost the supplied grammar.");
        editor.Configuration = viewer.Configuration = new() { ReadFeatures = MarkdownFeatures.All };
        Check(
            editor.Document.ReadFeatures == MarkdownFeatures.All
            && editor.Document.Blocks[0].Kind == MarkdownBlockKind.Paragraph
            && viewer.Document == supplied, "An explicit dialect change did not respect editor and viewer source ownership.");
        editor.Configuration = new() { ReadFeatures = MarkdownFeatures.All, BlockExtensions = new[] { visit } };
        var registered = editor.Document;
        editor.Configuration = new() { ReadFeatures = MarkdownFeatures.All, BlockExtensions = new[] { visit } };
        Check(
            registered.Blocks[0].ExtensionId == "visit" && editor.Document == registered,
            "Equivalent registrations replaced the revision.");
        editor.Configuration.BlockExtensions = Array.Empty<MarkdownBlockExtension>();
        Check(editor.Document.Blocks[0].Kind == MarkdownBlockKind.Paragraph, "Removing an extension did not update the editor.");
        editor.Configuration.BlockExtensions = new[] { visit };
        Check(editor.Document.Blocks[0].ExtensionId == "visit", "Replacing extensions did not reparse the document.");
        var textViewer = new MarkdownViewer { Text = "$x$", Configuration = editor.Configuration };
        var math = new MarkdownMathRenderer();
        editor.Configuration.MathRenderer = math;
        Check(textViewer.Document.Registry?.MathRenderer == math && editor.Document.Registry?.MathRenderer == math,
            "Changing the math renderer did not update the reading dialect.");
        editor.Configuration.MathRenderer = null;
        Check(textViewer.Document.Registry?.MathRenderer is null && editor.Document.Blocks[0].ExtensionId == "visit",
            "Clearing the renderer dropped another extension.");
        var beforeEmoji = editor.Document;
        editor.Configuration.EmojiProvider = emoji;
        Check(editor.Document != beforeEmoji && editor.Document.EmojiProvider == emoji, "Changing the shortcode reader did not reparse.");
    }

    private async Task PublicRenderContracts()
    {
        var viewer = new MarkdownViewer { Width = 400, Height = 210 };
        this._window.Content = viewer;
        await WaitFor(() => viewer.IsLoaded, () => "Viewer did not load.");
        var calls = new List<string>();

        FrameworkElement? Replace(MarkdownBlock block)
        {
            Check(
                block.Document == viewer.Document && viewer.Document.Blocks.Contains(block),
                "The host received a block from another revision.");
            var text = block.GetSourceText();
            calls.Add(text);
            if (text == "old")
            {
                viewer.Text = "new";
                return new TextBlock { Text = "obsolete replacement" };
            }

            return null;
        }

        viewer.BlockRendering += (_, e) => e.Element = Replace(e.Block);
        viewer.Text = "old\n\nsecond";
        await WaitFor(() => calls.Count >= 2 && viewer.Text == "new", () => "A reentrant host replacement never finished.");
        var current = await WaitForReader(viewer);
        Check(
            calls is ["old", "new"] && current.Layout!.Boxes.Single().Part.Text == "new" && !current.PreviewElements.Any(),
            "A stale replacement survived a reentrant render.");

        this._window.Content = null;
        viewer.Height = double.NaN;
        viewer.ViewportRenderingThreshold = 1;
        viewer.Text = string.Concat(Enumerable.Repeat("Reply.\n\n", 400)) + "old";
        var conversation = new ScrollViewer { Width = 400, Height = 210, Content = new StackPanel { Children = { viewer } } };
        this._window.Content = conversation;
        await WaitForReader(viewer);
        await WaitFor(() => conversation.ScrollableHeight > 5000, () => "The page did not take ownership of the long reply.");
        var lastSourceOffset = viewer.Text.Length - "old".Length;
        Check(
            !viewer.ScrollToAnchor(new(lastSourceOffset, 0, false)) && viewer.Text == "new",
            "Navigation completed against a document replaced by its block renderer.");

        var metrics = new ResourceDictionary { ["Heading1Scale"] = 1d, ["ParagraphSpacing"] = 4d };
        var page = new MarkdownViewer
        {
            FontSize = 14,
            Width = 420,
            Height = 300,
            RenderResources = metrics,
            Text = "# Heading\n\nfirst\n\nsecond"
        };
        this._window.Content = page;
        var initial = await WaitForReader(page);
        Check(initial.Layout!.Boxes[0].Layout.GetFontSize(0) == 14, "The initial heading scale was ignored.");
        page.ViewportRenderingThreshold = 1;
        await WaitFor(
            () => Visuals<MarkdownEditor>(page).Any(v => v.Layout?.Boxes.Count == 3), () => "Viewport did not lay out the document.");
        var surface = Visuals<MarkdownEditor>(page).Single();

        double HeadingWidth()
        {
            return surface.Layout!.Boxes[0].Layout.LayoutBounds.Width;
        }

        double Gap()
        {
            return surface.Layout!.Boxes[2].Bounds.Top - surface.Layout.Boxes[1].Bounds.Top;
        }

        var width = HeadingWidth();
        var gap = Gap();
        metrics["Heading1Scale"] = 3d;
        metrics["ParagraphSpacing"] = 42d;
        page.RefreshRendering();
        await WaitFor(
            () => surface.Layout?.Boxes.Count == 3 && HeadingWidth() > 2.5 * width && Gap() > gap + 32,
            () => "Refreshing in-place resources did not remeasure the viewport.");
        page.RenderResources = new() { ["Heading1Scale"] = 1.5d };
        await WaitFor(
            () => surface.Layout?.Boxes.Count == 3 && HeadingWidth() < 2 * width && HeadingWidth() > 1.25 * width,
            () => "Replacing resources did not remeasure the heading.");
        page.ViewportRenderingThreshold = 0;
        await WaitForReader(page);
        Check(surface.Layout!.Boxes[0].Layout.GetFontSize(0) == 21, "Automatic virtualization lost the heading override.");

        foreach (var (source, threshold, word) in new[]
                 {
                     ("main prose", 0, "prose"), ("| Label |\n| --- |\n| cell text |", 0, "cell"), ("viewport text", 1, "viewport")
                 })
        {
            page.Text = source;
            page.ViewportRenderingThreshold = threshold;
            await WaitFor(
                () => threshold == 0 || Visuals<MarkdownEditor>(page).Any(v => v.Layout is not null),
                () => "Search viewport did not load.");
            Check(
                page.RevealMatch(page.FindAll(word).Single()) && page.ShowFindBar() && FindField(page, "MarkdownFindQuery").Text == word,
                $"Find did not open with the selection in '{source}'.");
        }

        page.ViewportRenderingThreshold = 0;
        page.Text = "| First | Second |\n| --- | --- |\n| apple | pear |";
        await WaitForReader(page);
        var cell = surface.Session.Document.Parts.Single(p => p.Text == "pear");
        surface.Session.Select(cell.Start, cell.End);
        Check(page.ShowFindBar(), "The viewer Find bar did not open.");
        var query = FindField(page, "MarkdownFindQuery").Text;
        Check(query == "pear", $"Find used '{query}' after selecting a canvas table cell.");
    }

    private static async Task PublicResourceCallbacks()
    {
        var location = new Uri("https://example.org/readme.md");
        var custom = new Uri("sample:asset");
        var image = new MarkdownImageSource(custom.AbsoluteUri, "photo");
        var request = MarkdownMedia.ImageRequest(image, location, null);
        Check(
            request.ResolvedUri == custom && MarkdownMedia.Resolve(image.Url, location, image: true) is null,
            "URI resolution and built-in image loading must be independent.");
        Uri? offered = null;
        using var data = await MarkdownMedia.OpenImageDataAsync(
            request, (args, _) =>
            {
                offered = args.ResolvedUri;
                return Task.FromResult<Stream?>(null);
            }, default);
        Check(offered == custom && data is null, "The host must see the custom URI and be able to decline it.");
        offered = null;
        await MarkdownMedia.ActivateLinkAsync(
            custom.AbsoluteUri, location, new()
            {
                HandleLink = args =>
                {
                    offered = args.ResolvedUri;
                    return true;
                },
            }, _ => throw new InvalidOperationException());
        Check(offered == custom, "Host link handling did not precede built-in launch filtering.");
    }

    private async Task PublicImageRetry()
    {
        const string source = "![Good](sample:good)\n\n![Retry](sample:retry)\n\n![Pending](sample:pending)";
        var bytes = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Assets", "StoreLogo.png"));
        foreach (var mode in new[] { "editor", "viewer", "viewport" })
        {
            var pending = new TaskCompletionSource<Stream?>(TaskCreationOptions.RunContinuationsAsynchronously);
            var calls = new Dictionary<string, int>();
            var repaired = false;
            var options = new MarkdownConfiguration
            {
                OpenImageAsync = (request, token) =>
                {
                    var label = request.Image.Label;
                    calls[label] = calls.GetValueOrDefault(label) + 1;
                    if (label == "Pending")
                    {
                        return pending.Task.WaitAsync(token);
                    }

                    if (label == "Retry" && !repaired)
                    {
                        throw new IOException();
                    }

                    return Task.FromResult<Stream?>(new MemoryStream(bytes));
                },
            };
            var editor = mode == "editor" ? new MarkdownEditor { Configuration = options, Text = "Before" } : null;
            var viewer = editor is null
                ? new MarkdownViewer { Configuration = options, ViewportRenderingThreshold = mode == "viewport" ? 1 : 0, Text = source }
                : null;
            editor?.ReplaceSource(source);
            var revision = editor?.Document ?? viewer!.Document;
            FrameworkElement root = editor as FrameworkElement ?? viewer!;
            root.Height = 400;
            root.Width = 420;
            this._window.Content = root;

            void Refresh()
            {
                if (editor is not null)
                {
                    editor.RefreshRendering();
                }
                else
                {
                    viewer!.RefreshRendering();
                }
            }

            int Errors()
            {
                return (editor?.Diagnostics ?? viewer!.Diagnostics).Count(d => d.Operation == "OpenImageAsync");
            }

            int Loaded()
            {
                var canvas = editor ?? Visuals<MarkdownEditor>(root).FirstOrDefault();
                return canvas is null
                    ? 0
                    : ReaderPictures(canvas).Count(p => canvas.LoadedImage(p.Image) is not null && p.Size.Width == 50);
            }

            string State()
            {
                return $"{mode}: {string.Join(", ", calls.AsEnumerable())}, loaded {Loaded()}, errors {Errors()}.";
            }

            try
            {
                await WaitFor(
                    () => calls.Count == 3 && Loaded() == 1 && Errors() == 1 && Visuals<MarkdownImageFallback>(root).Any(), State);
                Refresh();
                await WaitFor(() => calls["Retry"] == 2 && Errors() == 1 && Visuals<MarkdownImageFallback>(root).Any(), State);
                repaired = true;
                Refresh();
                await WaitFor(
                    () => calls["Retry"] == 3 && Loaded() == 2 && Errors() == 0 && !Visuals<MarkdownImageFallback>(root).Any(), State);
                pending.SetResult(new MemoryStream(bytes));
                await WaitFor(() => Loaded() == 3, State);
                Check(calls["Good"] == 1 && calls["Pending"] == 1 && (editor?.Document ?? viewer!.Document) == revision, State());
                if (editor is not null)
                {
                    editor.Undo();
                    Check(editor.Text == "Before", "Refreshing a failed image changed the undo stack.");
                }
            }
            finally
            {
                pending.TrySetCanceled();
            }
        }
    }

    private static void PublicDialectContracts()
    {
        var dialect = new MarkdownConfiguration { ReadFeatures = MarkdownFeatures.GitHub | MarkdownFeatures.DefinitionLists };
        var glossary = new MarkdownEditor { Configuration = dialect, Text = "Term\n: body" };
        Check(
            glossary.Document.Blocks.Single().Kind == MarkdownBlockKind.DefinitionList
            && !dialect.CanAuthor(MarkdownFeatures.DefinitionLists), "Reading Markdown definitions also enabled their authoring.");
        glossary.LoadSource("Word");
        glossary.InsertDefinitionList();
        Check(glossary.Text.StartsWith("<dl>", StringComparison.Ordinal), "Read-only definition syntax replaced the HTML writer.");
        glossary.Undo();
        var source = glossary.Document;
        dialect.WriteFeatures |= MarkdownFeatures.DefinitionLists;
        Check(glossary.Document == source, "Enabling the Markdown writer replaced the reading snapshot.");
        glossary.InsertDefinitionList();
        Check(glossary.Text.StartsWith("Word\n:", StringComparison.Ordinal), "Opting into Markdown definitions kept the HTML writer.");
        glossary.Configuration = null;
        glossary.LoadSource("Term\n: body");
        Check(
            glossary.Document.ReadFeatures == MarkdownFeatures.GitHub
            && glossary.Document.Blocks.Single().Kind == MarkdownBlockKind.Paragraph,
            "A removed configuration leaked its definition-list setting into the next file.");

        var config = new MarkdownConfiguration
        {
            ReadFeatures = MarkdownFeatures.BlockAlignment, WriteFeatures = MarkdownFeatures.BlockAlignment
        };
        var editor = new MarkdownEditor { Text = "paragraph", Configuration = config };
        Check(
            !config.CanAuthor(MarkdownFeatures.BlockAlignment) && !editor.SetBlockAlignment(TextAlignment.Center),
            "Alignment was advertised without HTML.");
        config.ReadFeatures = config.WriteFeatures = MarkdownFeatures.All;
        Check(
            config.CanAuthor(MarkdownFeatures.BlockAlignment) && editor.SetBlockAlignment(TextAlignment.Center),
            "Permitted alignment was rejected.");
        config.FormattingPolicy = new(MarkdownTextFormat.None, MarkdownBlockFormatOptions.None);
        Check(
            !config.CanAuthor(MarkdownFeatures.Alerts)
            && !config.CanAuthor(MarkdownFeatures.TaskLists)
            && !config.CanAuthor(MarkdownFeatures.Strikethrough)
            && !editor.SetAlertKind(MarkdownAlertKind.Tip)
            && config.CanAuthor(MarkdownFeatures.PipeTables), "The formatting policy and capability query disagree.");
        config.WriteFeatures &= ~MarkdownFeatures.PipeTables;
        Check(!config.CanAuthor(MarkdownFeatures.HtmlBlocksInPipeTableCells), "Rich pipe cells were advertised without tables.");
        foreach (var read in new[]
                 {
                     MarkdownFeatures.None, MarkdownFeatures.ToolkitExtensions, MarkdownFeatures.AutomaticLinks,
                     MarkdownFeatures.ToolkitExtensions | MarkdownFeatures.AutomaticLinks
                 })
        {
            var custom = MarkdownDocumentSnapshot.Parse("example://something", read);
            Check(
                custom.UsedFeatures == (read & MarkdownFeatures.ToolkitExtensions)
                && custom.Blocks.Single().Inlines.Any(i => i.Kind == MarkdownInlineKind.Link)
                == read.HasFlag(MarkdownFeatures.ToolkitExtensions), "A custom scheme reported the wrong dialect.");
            var standard = MarkdownDocumentSnapshot.Parse("https://example.org", read);
            Check(standard.UsedFeatures == (read & MarkdownFeatures.AutomaticLinks), "A bare HTTPS link reported the wrong dialect.");
            Check(
                MarkdownDocumentSnapshot.Parse("<https://example.org>", read).UsedFeatures == MarkdownFeatures.None,
                "A CommonMark angle link claimed an extension.");
        }
    }

    private async Task LoadViewerForClose(string mode)
    {
        var configuration = new MarkdownConfiguration();
        if (mode == "highlighter")
        {
            configuration.CodeHighlighter = new TestHighlighter(_ => []);
        }
        else if (mode == "theme")
        {
            configuration.Theme = new();
            configuration.Theme.ThemeDictionaries["Default"] = new ResourceDictionary();
        }
        else
        {
            throw new ArgumentException("Unknown viewer close case.", nameof(mode));
        }

        var viewer = new MarkdownViewer { Configuration = configuration, Text = "# Close this window" };
        this._window.Content = viewer;
        await WaitForReader(viewer);
        Console.WriteLine("Closing with attached viewer: " + mode);
    }

    private static async Task ConfiguredViewerProcessExit()
    {
        foreach (var mode in new[] { "highlighter", "theme" })
        {
            var start = new ProcessStartInfo(Environment.ProcessPath!)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                ArgumentList = { "--close-configured-viewer", mode },
            };
            using var child = Process.Start(start)!;
            var stdout = child.StandardOutput.ReadToEndAsync();
            var stderr = child.StandardError.ReadToEndAsync();
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(45));
            try
            {
                await child.WaitForExitAsync(timeout.Token);
            }
            catch (OperationCanceledException)
            {
                child.Kill();
                throw new TimeoutException($"The {mode} viewer never exited.");
            }

            var output = await stdout;
            var errors = await stderr;
            Check(
                child.ExitCode == 0 && output.Contains("Closing with attached viewer: " + mode, StringComparison.Ordinal),
                $"Configured viewer close ({mode}) exited with 0x{child.ExitCode:X8}. {output} {errors}");
        }
    }
}
