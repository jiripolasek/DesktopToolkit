// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

public partial class App
{
    private async Task CaptureCanvas(string directory)
    {
        Directory.CreateDirectory(directory);
        var page = new Samples.MarkdownEditorExample { RequestedTheme = ElementTheme.Dark, Width = 660 };
        this._window.Content = page;
        var view = (MarkdownEditor)page.FindName("Editor");
        var frame = (Border)page.FindName("Paper");
        frame.Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 59, 59, 59));
        view.Width = 640;
        view.Height = 365;
        await WaitFor(() => view.Layout?.Boxes.Count > 0, () => "The Gallery sample did not draw.");
        var session = view.Session;

        int Find(string text)
        {
            return session.Document.Text.IndexOf(text, StringComparison.Ordinal);
        }

        void Hover(string text)
        {
            var bounds = view.Layout!.Bounds(session.Document.PartAt(Find(text)));
            view.HoverDocument(new(bounds.Left + bounds.Width / 2, bounds.Top + 4));
        }

        var arguments = Environment.GetCommandLineArgs();
        if (arguments.Contains("--image-placeholders", StringComparer.Ordinal))
        {
            var pending = new TaskCompletionSource<Stream?>(TaskCreationOptions.RunContinuationsAsynchronously);
            var viewer = new MarkdownViewer
            {
                Width = 440,
                Height = 388,
                Padding = new(20),
                Text = "## Field notes\n\n![Pine forest at dawn](forest.png)\n\n"
                       + "Look for the <img src='map.png' alt='Map' height='20'> symbol along the trail.\n\n"
                       + "<img src='coast.jpg' alt='Northern coast' width='190' height='92'> "
                       + "<img src='missing.jpg' alt='Harbor at dusk' width='190' height='92'>",
                Configuration = new()
                {
                    OpenImageAsync = (request, token) => request.Address == "missing.jpg"
                        ? throw new FileNotFoundException()
                        : pending.Task.WaitAsync(token),
                },
            };
            this._window.Content = viewer;
            foreach (var theme in new[] { ElementTheme.Light, ElementTheme.Dark })
            {
                viewer.RequestedTheme = theme;
                viewer.Background = new SolidColorBrush(theme == ElementTheme.Light
                    ? Microsoft.UI.Colors.White : Windows.UI.Color.FromArgb(255, 32, 32, 32));
                await WaitForReader(viewer);
                await WaitFor(() => Visuals<MarkdownImageFallback>(viewer).Any(marker => marker.ActualWidth > 0),
                    () => "The failed image did not show alongside the pending images.");
                await Save($"image-placeholders-{theme}.png", viewer, 660);
            }

            pending.TrySetCanceled();
            return;
        }

        if (arguments.Contains("--canvas-parity", StringComparer.Ordinal))
        {
            const string text
                = "# Field notes\n\nThe **first flowers** are open. See the [survey guide](https://example.org) for the next observation.\n\n"
                  + "> [!TIP]\n> Compare the same spot each week.\n\n| Location | Count |\n| --- | ---: |\n| South wall | 12 |\n| North hedge | 3 |\n\n"
                  + "~~~cs\nreturn count;\n~~~";
            var preview = (Expander)page.FindName("Preview");
            var previewReader = (MarkdownViewer)page.FindName("Reader");
            view.LoadSource(text);
            ((Panel)preview.Parent).Children.Remove(preview);
            var card = new Border
            {
                Width = 660,
                Padding = new(8),
                VerticalAlignment = VerticalAlignment.Top,
                RequestedTheme = ElementTheme.Dark,
                Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 32, 32, 32)),
                Child = preview,
            };
            preview.Margin = default;
            preview.IsExpanded = true;
            this._window.Content = card;
            await WaitFor(() => previewReader.Document == view.Document, () => "The sample preview did not open.");
            await CheckPreviewInset(preview, previewReader);
            await Task.Delay(600); // Let the expander finish its slide before the capture.
            await Save("markdown-gallery-preview.png", card, 660);

            var settings = new MarkdownConfiguration
            {
                EditorCodeBlockHeader = MarkdownCodeBlockHeaderOptions.Language,
                ViewerCodeBlockHeader = MarkdownCodeBlockHeaderOptions.Language
            };
            var editor = new MarkdownEditor { Text = text, Configuration = settings, Width = 370, Height = 535 };
            var viewer = new MarkdownViewer { Document = editor.Document, Configuration = settings, Width = 370, Height = 535 };
            var ink = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 31, 35, 40));
            var paper = new SolidColorBrush(Microsoft.UI.Colors.White);
            editor.Foreground = viewer.Foreground = ink;
            editor.Background = viewer.Background = paper;
            var pair = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 1,
                RequestedTheme = ElementTheme.Light,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top,
                Background = new SolidColorBrush(Microsoft.UI.Colors.LightGray)
            };
            foreach (var (label, control) in new (string, Control)[] { ("Editor", editor), ("Viewer", viewer) })
            {
                var column = new StackPanel { Background = paper };
                column.Children.Add(
                    new TextBlock
                    {
                        Text = label,
                        Foreground = ink,
                        Margin = new Thickness(0, 10, 0, 0),
                        FontSize = 14,
                        HorizontalAlignment = HorizontalAlignment.Center,
                    });
                column.Children.Add(control);
                pair.Children.Add(column);
            }

            this._window.Content = pair;
            await WaitForReader(viewer);
            var scale = pair.XamlRoot.RasterizationScale;
            this._window.AppWindow.Resize(new((int)(760 * scale), (int)(660 * scale)));
            await WaitForReader(viewer);
            await WaitFor(
                () => editor.Layout?.Boxes.LastOrDefault()?.Part.Kind == CanvasParagraphKind.Code, () => "The editor did not draw.");
            await Save("markdown-canvas-parity.png", pair, 1000);
            return;
        }

        if (arguments.Contains("--field-guide", StringComparer.Ordinal))
        {
            view.Width = double.NaN;
            ((Grid)view.Parent).Height = view.Height = 700;
            await WaitFor(
                () => view.Layout?.Boxes.Any(b => b.Pictures.Any(p => p.Size.Width > 500)) == true,
                () => "The field guide photo did not fill the editor.");
            Check(
                view.Layout!.Boxes.Skip(1).Take(2).All(b => b.Pictures.Count == 0)
                && view.Layout.Boxes.SelectMany(b => b.Pictures).Any(p => p.Size.Height <= view.FontSize && p.Size.Width > 0),
                "The field guide needs two prose paragraphs and a text-sized inline icon.");
            await Save("field-guide-editor.png", frame, 660);
            var viewer = new MarkdownViewer
            {
                Configuration = view.Configuration,
                Document = view.Document,
                FontSize = 16,
                Height = 700,
                Padding = new Thickness(16)
            };
            frame.Child = viewer;
            var readSurface = await WaitForReader(viewer);
            await WaitFor(
                () => ReaderPictures(readSurface).Any(p => readSurface.LoadedImage(p.Image) is not null && p.Size.Width > 500),
                () => "The field guide photo did not fill the viewer.");
            await Save("field-guide-viewer.png", frame, 660);
            return;
        }

        if (arguments.Contains("--list-rails", StringComparer.Ordinal))
        {
            var editor = new MarkdownEditor
            {
                Text = "## Before the survey\n\n- Review the field notes\n- Pack the equipment\n"
                       + "  - [x] Camera and tripod\n  - [ ] Spare batteries\n  - [ ] Field notebook\n- Check the weather\n\n> Meet at the south gate at nine.",
                Width = 490,
                Height = 310,
                FontSize = 16,
            };
            var paper = new Border
            {
                Child = editor,
                Padding = new(12),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Top,
                RequestedTheme = ElementTheme.Dark,
                Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 32, 32, 32)),
            };
            this._window.Content = paper;
            await WaitFor(() => editor.Layout?.Boxes.Count == 8, () => "The list sample did not load.");
            var spare = editor.Layout!.Boxes[4].Bounds;
            var field = editor.Layout!.Boxes[5].Bounds;
            editor.HoverDocument(new(spare.Left + 85, spare.Top + 10));
            await Save("list-idle.png", paper, 514);
            // Rest in the grip column to open the breadcrumb, then pick the outer list.
            editor.HoverDocument(new(editor.Layout!.RailLeft + 9, spare.Top + spare.Height / 2));
            await WaitFor(() => editor.CrumbsShown, () => "The breadcrumb did not open.");
            await Save("list-crumbs.png", paper, 514);
            editor.PickScope(editor.Layout!.Boxes[4].Part.Block!.Scopes[0]);
            await Task.Delay(100);
            await Save("list-picked.png", paper, 514);
            return;
        }

        if (arguments.Contains("--table-cells", StringComparer.Ordinal))
        {
            var editor = new MarkdownEditor
            {
                Text
                    = "| Site | Count | Notes |\n| --- | ---: | --- |\n| North | 12 | Dry |\n| South | 7 | Shaded |\n| East | 3 | Windy |\n\nAfter the table.",
                Width = 520,
                Height = 260,
                FontSize = 16,
            };
            var paper = new Border
            {
                Child = editor,
                Padding = new(12),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Top,
                RequestedTheme = ElementTheme.Dark,
                Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 32, 32, 32)),
            };
            this._window.Content = paper;
            await WaitFor(() => editor.Layout?.Boxes.Any(b => b.Part.Text == "Windy") == true, () => "The table sample did not load.");
            var doc = editor.Session.Document;
            var dry = doc.Parts.First(p => p.Text == "Dry");
            editor.FocusDocument();
            editor.Session.Select(dry.Start + 1, dry.Start + 1);
            await Task.Delay(200);
            await Save("table-active.png", paper, 544);
            var south = doc.Parts.First(p => p.Text == "South");
            var shaded = doc.Parts.First(p => p.Text == "Shaded");
            editor.Session.Select(shaded.End, south.Start);
            await Task.Delay(200);
            await Save("table-range.png", paper, 544);
            editor.Session.Select(dry.Start + 1, dry.Start + 1);
            var cell = editor.Layout!.CellBounds(dry);
            editor.HoverDocument(new(cell.Left + 6, cell.Bottom - 4));
            editor.ShowInsertMark(TablePart.Row);
            await Task.Delay(200);
            await Save("table-insert.png", paper, 544);
            return;
        }

        if (arguments.Contains("--quote-grips", StringComparer.Ordinal))
        {
            var editor = new MarkdownEditor
            {
                Text = "## Journal excerpts\n\n> The **first flowers** appeared where the wall catches the morning sun.\n\n"
                       + "> [!TIP]\n> Use the same viewpoint each time so the photographs are easy to compare.\n\nRecord the date of each visit.",
                Width = 575,
                Height = 360,
                FontSize = 16,
            };
            var paper = new Border
            {
                Child = editor,
                Padding = new(12),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Top,
                RequestedTheme = ElementTheme.Dark,
                Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 32, 32, 32)),
            };
            this._window.Content = paper;
            await WaitFor(() => editor.Layout?.Boxes.Count == 4, () => "The quote sample did not load.");
            var body = editor.Layout!.Boxes[2].Bounds;
            var point = new Windows.Foundation.Point(body.Left + 40, body.Top + 10);
            editor.HoverDocument(point);
            await Save("quote-hover.png", paper, 640);
            foreach (var whole in new[] { true, false })
            {
                if (!whole)
                {
                    SelectQuotedParagraph(editor, point);
                }

                Check(editor.BeginHandleDrag(editor.BlockHandle), "Missing gutter grip.");
                var target = editor.Layout.Boxes[^1].Bounds;
                editor.UpdateHandleDrag(new(target.Left + 30, target.Bottom - 3));
                await Save(whole ? "quote-grips.png" : "quote-content-grip.png", paper, 640);
                editor.FinishHandleDrag(default, false);
            }

            return;
        }

        if (arguments.Contains("--container-drag", StringComparer.Ordinal))
        {
            var editor = new MarkdownEditor
            {
                Configuration = new() { BlockExtensions = Samples.MarkdownPreviewExample.SampleBlocks() },
                Text = "Bring a **camera** and a notebook.\n\n"
                       + Samples.MarkdownPreviewExample.VisitExample
                       + "\n\n## Journal excerpts",
                Width = 550,
                Height = 380,
                FontSize = 16,
            };
            var paper = new Border
            {
                Child = editor,
                Padding = new(12),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Top,
                RequestedTheme = ElementTheme.Dark,
                Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 32, 32, 32)),
            };
            this._window.Content = paper;
            await WaitFor(
                () => editor.Layout?.BlockPreviews.Count == 2 && editor.PreviewElements.All(e => e.IsLoaded),
                () => "The Visit checklist did not load.");
            var grip = editor.BlockHandle;
            foreach (var entering in new[] { true, false })
            {
                var boxes = editor.Layout!.Boxes;
                var from = boxes.Single(b => b.Part.Text.StartsWith("Bring a", StringComparison.Ordinal)).Bounds;
                var target = entering
                    ? boxes.Single(b => b.Part.Text.StartsWith("Check the", StringComparison.Ordinal)).Bounds
                    : boxes[^1].Bounds;
                var point = new Windows.Foundation.Point(target.Left + 40, target.Bottom - 5);
                editor.HoverDocument(new(from.Left + 20, from.Top + 8));
                Check(editor.BeginHandleDrag(grip), "No paragraph handle.");
                editor.UpdateHandleDrag(point);
                Check(editor.HandleDropMark is not null, "The container drop was not available.");
                await Save(entering ? "visit-drop-in.png" : "visit-drop-out.png", paper, 860);
                Check(editor.FinishHandleDrag(point, true), "The container drop did not commit.");
            }

            return;
        }

        if (arguments.Contains("--extensions", StringComparer.Ordinal))
        {
            var config = new MarkdownConfiguration { BlockExtensions = Samples.MarkdownPreviewExample.SampleBlocks() };
            var editor = new MarkdownEditor
            {
                Configuration = config, Text = Samples.MarkdownPreviewExample.VisitExample, Height = 292, FontSize = 16
            };
            var reader = new MarkdownViewer { Document = editor.Document, Padding = new Thickness(20), FontSize = 16 };
            var viewport = arguments.Contains("--virtualized", StringComparer.Ordinal);
            if (viewport)
            {
                reader.Height = 292;
                reader.ViewportRenderingThreshold = 1;
            }

            var example = new StackPanel
            {
                Width = 580,
                Spacing = 8,
                Padding = new(16),
                RequestedTheme = ElementTheme.Dark,
                VerticalAlignment = VerticalAlignment.Top,
                Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 32, 32, 32)),
                Children =
                {
                    new TextBlock { Text = "Editor", FontSize = 14, Opacity = .8 },
                    editor,
                    new TextBlock
                    {
                        Text = viewport ? "Virtualized viewer" : "Viewer", FontSize = 14, Margin = new(0, 8, 0, 0), Opacity = .8
                    },
                    reader,
                },
            };
            this._window.Content = example;
            await WaitFor(
                () => Visuals<ProgressBar>(editor).Any(p => p.ActualWidth > 0) && Visuals<ProgressBar>(reader).Any(p => p.ActualWidth > 0),
                () => "The native extension examples did not load.");
            await Save(viewport ? "block-extensions-viewport.png" : "block-extensions.png", example, width: 500);
            return;
        }

        if (arguments.Contains("--inline-tokens", StringComparer.Ordinal))
        {
            var sample = new Samples.MarkdownLinkActionsExample { Width = 480 };
            var card = new Border
            {
                Padding = new(20),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Child = sample,
            };
            this._window.Content = card;
            var viewer = (MarkdownViewer)sample.FindName("Viewer");
            foreach (var theme in new[] { ElementTheme.Light, ElementTheme.Dark })
            {
                sample.RequestedTheme = theme;
                var shade = theme == ElementTheme.Light ? (byte)255 : (byte)32;
                card.Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255, shade, shade, shade));
                var reader = await WaitForReader(viewer);
                await WaitFor(
                    () => reader.Layout?.RealizedLinkIconImages.Distinct().Count(image => reader.LoadedLinkIcon(image) is not null) == 2,
                    () => "The sample's bitmap and SVG icons did not load.");
                await Save($"inline-tokens-{theme}.png", card, 780);
            }

            return;
        }

        if (arguments.Contains("--chat", StringComparer.Ordinal))
        {
            var chat = new Samples.MarkdownChatExample { Width = 620, RequestedTheme = ElementTheme.Dark };
            var background = new Border
            {
                Padding = new(16),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 32, 32, 32)),
                Child = chat,
            };
            this._window.Content = background;
            var draft = (MarkdownEditor)chat.FindName("Composer");
            await WaitFor(() => draft.IsLoaded, () => "The composer did not load.");
            draft.LoadSource("The build passed. I will check the **paste** tests next.");
            Invoke((Button)chat.FindName("Send"));
            await WaitFor(() => draft.Text.Length == 0, () => "The draft was not sent.");
            draft.LoadSource("Can you explain the failing test?");
            await WaitFor(
                () => Visuals<MarkdownViewer>(chat).Any(v => v.Text.StartsWith("The build passed") && v.ActualHeight > 0),
                () => "The sent message did not lay out.");
            await WaitFor(() => draft.Layout?.Boxes.Count == 1, () => "The chat draft did not reach layout.");
            draft.SetCaretFromSourceOffset(draft.Text.Length);
            var prompt = draft.Layout!.Boxes[0];
            draft.HoverDocument(new(prompt.Origin.X + 2, prompt.Origin.Y + 5));
            await Task.Delay(450);
            await Save("markdown-chat.png", background, width: 640);
            return;
        }

        if (arguments.Contains("--selection-drag", StringComparer.Ordinal))
        {
            view.Text = "# Release notes\n\nThe **preview build** is ready to install.\n\nDownload the package from the releases page.";
            view.FocusDocument();
            var from = Find("preview build");
            var to = Find("package");
            session.Select(from, from + "preview build".Length);
            var selectedGlyph = view.Layout!.Rectangles(from, from + 1).Single();
            var target = view.Layout.Rectangles(to, to + 1).Single();
            view.BeginSelectionGesture(new(selectedGlyph.Left + 1, selectedGlyph.Top + selectedGlyph.Height / 2), false);
            view.UpdateSelectionGesture(new(target.Left + 1, target.Top + target.Height / 2));
            await Save("selection-move.png", frame, 760);
            view.RefreshPointerCursor(true);
            await Save("selection-copy.png", frame, 760);
            view.HandleKey(Windows.System.VirtualKey.Escape, false, false);
            return;
        }

        if (arguments.Contains("--code-highlighting", StringComparer.Ordinal))
        {
            frame.RequestedTheme = ElementTheme.Dark;
            view.Configuration = new() { CodeHighlighter = new LexillaCodeHighlighter() };
            view.Text = "## Count open flowers\n\nUpdate the comment as the survey instructions change.\n\n"
                        + "~~~csharp\n// Count only flowers that have opened.\nreturn observations.Count(flower => flower.IsOpen);\n~~~";
            view.SetCaretFromSourceOffset(view.Text.IndexOf("Count only", StringComparison.Ordinal));
            await WaitFor(() => view.Layout?.Boxes.Any(b => b.CodeSpans.Length > 0) == true, () => "Code colors did not reach the canvas.");
            await Save("highlighted-code-editor.png", frame, 760);
            var viewer = new MarkdownViewer
            {
                Configuration = view.Configuration,
                Document = view.Document,
                Padding = new Thickness(18),
                FontSize = 16,
                Height = 280
            };
            frame.Child = viewer;
            await WaitFor(
                () => Visuals<MarkdownCodeBlockHeader>(viewer).Any(h => h.ActualWidth > 100),
                () => "The highlighted viewer did not reach layout.");
            await Save("highlighted-code-viewer.png", frame, 760);
            return;
        }

        if (arguments.Contains("--code-block-headers", StringComparer.Ordinal))
        {
            const string markdown = "## Build the project\n\nRun these commands from the repository root.\n\n~~~powershell\n"
                                    + "dotnet restore\ndotnet build --no-restore\n~~~\n\nThe build output appears in the project directory.";
            view.Text = markdown;
            session.Select(0, 0);
            await Save("code-block-editor.png", frame, 760);
            var reader = new MarkdownViewer
            {
                Configuration = view.Configuration,
                Document = view.Document,
                Padding = new Thickness(18),
                FontSize = 16,
                Height = 280
            };
            frame.Child = reader;
            await WaitFor(
                () => Visuals<MarkdownCodeBlockHeader>(reader).Any(h => h.ActualWidth > 100),
                () => "The viewer code header did not reach layout.");
            await Save("code-block-viewer.png", frame, 760);
            return;
        }

        if (arguments.Contains("--readme-milestone", StringComparer.Ordinal))
        {
            using var releaseGuide = new StreamReader(typeof(App).Assembly.GetManifestResourceStream("MarkdownReadme.ReleaseGuide.md")!);
            var readme = releaseGuide.ReadToEnd();
            var scale = page.XamlRoot.RasterizationScale;
            this._window.AppWindow.Resize(new((int)(850 * scale), (int)(800 * scale)));
            view.Height = ((Grid)view.Parent).Height = 550;
            view.Text = readme;
            view.SetCaretFromSourceOffset(readme.IndexOf("signed package", StringComparison.Ordinal));
            await Save("readme-editor.png", frame, 900);
            view.Configuration!.FrontMatterVisibility = MarkdownFrontMatterVisibility.Viewer;
            view.SetCaretFromSourceOffset(0);
            await Save("readme-editor-hidden-metadata.png", frame, 900);
            var reader = new MarkdownViewer
            {
                Document = view.Document,
                Configuration = view.Configuration,
                Padding = new Thickness(22),
                FontSize = 16,
                Height = 525
            };
            frame.Child = reader;
            var surface = await WaitForReader(reader);
            Check(
                surface.Layout!.Boxes.Any(b => b.Part.MetadataScalar is not null)
                && surface.Layout.Boxes.Any(b => b.Part.Table is not null), "The metadata or table was missing.");
            await Save("readme-viewer.png", frame, 900);
            reader.Configuration!.FrontMatterVisibility = MarkdownFrontMatterVisibility.None;
            await Save("readme-viewer-hidden-metadata.png", frame, 900);
            return;
        }

        if (arguments.Contains("--emoji-provider", StringComparer.Ordinal))
        {
            var source = "# :shipit: Release notes\n\n:rocket: Ready to ship. Reviewed by :woman_technologist:.\n\n"
                         + "| Shortcode | Appearance |\n| --- | --- |\n| `:shipit:` | :shipit: |\n| `:octocat:` | :octocat: |\n| `:saluting_face:` | :saluting_face: |";
            var reader = new MarkdownViewer
            {
                Configuration = view.Configuration,
                Text = source,
                Padding = new Thickness(20),
                FontSize = 16,
                Height = 310
            };
            frame.Child = reader;
            var surface = await WaitForReader(reader);
            await WaitFor(
                () => ReaderPictures(surface).Count(p => surface.LoadedImage(p.Image) is not null) == 3,
                () => "The GitHub artwork has not loaded in the viewer.");
            await Save("github-emoji-viewer.png", frame, 800);
            return;
        }

        if (arguments.Contains("--readme-inline", StringComparer.Ordinal))
        {
            ((Grid)view.Parent).Height = view.Height = 275;
            view.Text = "# :rocket: Release notes\n\nThe ~preview~ **stable build** is ready. Read the release guide.\n\n"
                        + "| Package | Availability |\n| --- | --- |\n| Editor | :white_check_mark: Available |\n| Viewer | ~Preview~ Stable |";
            var label = Find("release guide");
            session.Select(label, label + "release guide".Length);
            session.Paste("https://example.org/releases", markdown: false);
            view.FocusDocument();
            await Save("readme-inline-editing.png", frame, 800);
            return;
        }

        if (arguments.Contains("--review", StringComparer.Ordinal))
        {
            view.Text
                = "## Review notes\n\n> Release checklist\n>\n> > Confirm the migration instructions.\n> >\n> > Keep the previous version available.\n\n"
                  + "The nested quotation can be edited in place.";
            view.FocusDocument();
            view.SetCaretFromSourceOffset(view.Text.IndexOf("migration", StringComparison.Ordinal));
            await Save("nested-quotes.png", frame, 880);
            var documentMenu = view.ContextMenuAt(default, keyboard: true)!;
            documentMenu.ShowAt(view);
            await WaitFor(() => MenuPresenter() is { ActualWidth: > 0 }, () => "Document context menu did not open.");
            var documentPresenter = MenuPresenter()!;
            documentPresenter.Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 44, 44, 44));
            await Save("document-menu.png", documentPresenter, 340);
            documentMenu.Hide();
            return;
        }

        if (arguments.Contains("--block-visuals", StringComparer.Ordinal))
        {
            var scale = page.XamlRoot.RasterizationScale;
            this._window.AppWindow.Resize(new((int)(960 * scale), (int)(920 * scale)));
            page.Width = 900;
            view.Width = 880;
            ((Grid)view.Parent).Height = view.Height = 625;
            view.FocusDocument();
            view.SetCaretFromSourceOffset(view.Text.IndexOf("Read the", StringComparison.Ordinal));
            view.Reveal(0);
            Hover("South wall");
            await Save("field-guide.png", frame, 1080);
            this._window.AppWindow.Resize(new((int)(730 * scale), (int)(930 * scale)));
            page.Width = 660;
            view.Width = 640;
            ((Grid)view.Parent).Height = view.Height = 730;
            view.Text = "# Release notes\n\nA short overview of the changes in this release.\n\n"
                        + "| Component | Status |\n| --- | --- |\n| Editor | Ready |\n| Viewer | Ready |\n\n"
                        + "> A quotation from the release review.\n\n> [!NOTE]\n> Keep the original release notes.\n\n"
                        + "## Checklist\n\n- Review the changes\n  - Check the editor\n    - Verify table editing\n    - Verify keyboard navigation\n  - Check the viewer\n- Publish the release\n\n"
                        + "<div>\n\nFirst paragraph in the container.\n\nSecond paragraph in the container.\n\n</div>";
            view.FocusDocument();
            view.SetCaretFromSourceOffset(view.Text.IndexOf("First paragraph", StringComparison.Ordinal));
            view.Reveal(0);
            Hover("Editor");
            await Save("block-layout.png", frame, 820);
            Hover("Verify table editing");
            await Save("nested-grips.png", frame, 820);
            var readme = Array.IndexOf(arguments, "--quote-readme");
            if (readme >= 0 && readme + 1 < arguments.Length)
            {
                var source = await File.ReadAllTextAsync(arguments[readme + 1]);
                var tree = MarkdownDocumentSnapshot.Parse(source).SyntaxTree!;
                var block = tree.OfType<Markdig.Extensions.Alerts.AlertBlock>()
                    .First(a => a.Kind.ToString().Equals("warning", StringComparison.OrdinalIgnoreCase));
                var index = tree.IndexOf(block);
                var excerpt = source[tree[Math.Max(0, index - 1)].Span.Start..(tree[Math.Min(tree.Count - 1, index + 1)].Span.End + 1)];
                ((Grid)view.Parent).Height = view.Height = 280;
                view.Text = excerpt;
                view.SetCaretFromSourceOffset(0);
                view.Reveal(0);
                view.HoverDocument(null);
                await WaitFor(() => view.Layout?.AlertTitles is [{ Kind: "Warning" }], () => "The README warning did not arrange.");
                await Save("warning-editor.png", frame, 820);
                var viewer = new MarkdownViewer
                {
                    Configuration = view.Configuration,
                    Text = excerpt,
                    FontSize = view.FontSize,
                    Height = 292,
                    Padding = new(20)
                };
                frame.Child = viewer;
                await WaitFor(() => Visuals<PathIcon>(viewer).Any(), () => "The README warning icon did not appear in the viewer.");
                await Save("warning-viewer.png", frame, 820);
            }

            return;
        }

        if (arguments.Contains("--editor-focus", StringComparer.Ordinal))
        {
            await CompareEditorFocus(page, view, frame, name => Save(name, frame, 800));
            return;
        }

        var header = Array.IndexOf(arguments, "--readme-header");
        if (header >= 0)
        {
            await AlignedHeaderAndBadgeLabels();
            var path = Path.GetFullPath(arguments[header + 1]);
            var source = await File.ReadAllTextAsync(path);
            var scale = page.XamlRoot.RasterizationScale;
            this._window.AppWindow.Resize(new((int)(920 * scale), (int)(800 * scale)));
            page.Width = 880;
            view.Width = 860;
            ((Grid)view.Parent).Height = double.NaN;
            view.Height = 510;
            view.DocumentUri = new Uri(path);
            view.Text = source;
            var title = session.Document.Parts.First(p => p.Heading == 1);
            var badges = session.Document.Parts.First(p => p.Runs.Count(r => r.Image is not null) == 3);
            await WaitForImages(() =>
                view.Layout?.Boxes.FirstOrDefault(b => b.Part == badges)?.Pictures is { Count: 3 } pictures
                && pictures.All(p => p.Size.Width > 100));
            var box = view.Layout!.Boxes.Single(b => b.Part == badges);
            var first = view.Layout.ImageBounds(badges, box.Pictures[0].Start)!.Value;
            var last = view.Layout.ImageBounds(badges, box.Pictures[^1].Start)!.Value;
            Check(
                Math.Abs(first.Left + last.Right - box.Bounds.Left - box.Bounds.Right) < 3
                && title.Heading == 1
                && title.Text.Contains('\n')
                && view.Text == source, "The header badge row did not center within the editing area.");
            view.HoverDocument(null);
            await Save("editorbar-editor.png", frame, 1400);
            var viewer = new MarkdownViewer
            {
                Configuration = view.Configuration,
                Text = source,
                DocumentUri = view.DocumentUri,
                FontSize = 16,
                Height = 510,
                Padding = new Thickness(16)
            };
            frame.Child = viewer;
            var surface = await WaitForReader(viewer);
            await WaitForImages(() =>
                ReaderPictures(surface).Count(p => p.Size.Width > 100 && surface.LoadedImage(p.Image) is not null) >= 3);
            var heading = surface.Layout!.Boxes.Single(b => b.Part.Heading == 1 && b.Part.Text.Contains('\n'));
            Check(
                heading.Part.Alignment == Markdig.Extensions.Tables.TableColumnAlign.Center
                && surface.Layout.Boxes.SelectMany(b => b.Part.Markup)
                    .Count(m => m.Address?.Contains("marketplace.visualstudio.com") == true)
                >= 3, "The viewer lost the multiline heading, alignment, or badge links.");
            await Save("editorbar-viewer.png", frame, 1400);
            await this.ViewerRendersQuotesAlertsAndDivs();
            Console.WriteLine("PASS EditorBarReadmeHeader");
            return;

            static async Task WaitForImages(Func<bool> loaded)
            {
                for (var i = 0; i < 120 && !loaded(); i++)
                {
                    await Task.Delay(125);
                }

                Check(loaded(), "The three remote badge images did not load at their intrinsic size.");
            }
        }

        var details = Array.IndexOf(arguments, "--readme-details");
        if (details >= 0)
        {
            var path = Path.GetFullPath(arguments[details + 1]);
            var source = await File.ReadAllTextAsync(path);
            var headings = MarkdownDocumentSnapshot.Parse(source).SyntaxTree!.OfType<HeadingBlock>().ToList();
            var index = headings.FindIndex(h =>
                source.AsSpan(h.Span.Start, h.Span.Length).Contains("Installation", StringComparison.Ordinal));
            var section = source[headings[index].Span.Start..headings[index + 1].Span.Start].TrimEnd();
            var scale = page.XamlRoot.RasterizationScale;
            this._window.AppWindow.Resize(new((int)(920 * scale), (int)(790 * scale)));
            page.Width = 880;
            view.Width = 860;
            ((Grid)view.Parent).Height = double.NaN;
            view.Height = 490;
            view.DocumentUri = new Uri(path);
            view.Text = section;
            await WaitFor(
                () => Visuals<MarkdownDisclosureButton>(view).Count(b => b.ActualWidth > 0) == 4,
                () => "Missing installation summaries in the editor.");
            Check(
                session.Document.Disclosures.Select(d => d.Expanded).SequenceEqual(new[] { true, false, false, false }),
                "Installation defaults differ from the README.");
            view.HoverDocument(null);
            await Save("installation-editor.png", frame);
            DisclosureControl(view, "Download the .exe file from GitHub").Collapse();
            DisclosureControl(view, "WinGet").Expand();
            Check(
                session.Document.Parts.Count(p => p.FenceInfo == "powershell") == 2 && view.Text == section,
                "WinGet lost its fenced commands.");
            view.Height = 640;
            await WaitFor(
                () => Visuals<MarkdownDisclosureButton>(view).All(button =>
                {
                    var group = session.Document.Disclosures.Single(d =>
                        d.SummaryLabel == Microsoft.UI.Xaml.Automation.AutomationProperties.GetName(button));
                    var top = button.TransformToVisual(view).TransformPoint(default).Y + view.ScrollOffset;
                    return Math.Abs(top - view.Layout!.Bounds(group.Summary!).Top) < 4;
                }), () => "Disclosure chevrons are detached from their titles after resize.");
            await Save("winget-editor.png", frame);
            var viewer = new MarkdownViewer
            {
                Text = section,
                DocumentUri = view.DocumentUri,
                FontSize = 16,
                Height = 590,
                Padding = new Thickness(16)
            };
            frame.Child = viewer;
            await WaitFor(
                () => Visuals<MarkdownDisclosureButton>(viewer).Count(b => b.ActualWidth > 0) == 4,
                () => "Missing installation summaries in the viewer.");
            DisclosureControl(viewer, "Microsoft Store").Expand();
            var readSurface = await WaitForReader(viewer);
            await WaitFor(
                () => ReaderPictures(readSurface).Any(p => readSurface.LoadedImage(p.Image) is not null && p.Size.Width > 50),
                () => "Store badge did not load.");
            await Save("store-viewer.png", frame);
            Console.WriteLine("PASS PowerToysInstallationDisclosures");
            return;
        }

        var icons = Array.IndexOf(arguments, "--readme-icons");
        if (icons >= 0)
        {
            var path = Path.GetFullPath(arguments[icons + 1]);
            var source = await File.ReadAllTextAsync(path);
            var table = MarkdownDocumentSnapshot.Parse(source).SyntaxTree!.Descendants<Markdig.Extensions.Tables.Table>()
                .First(t => t.Descendants<HtmlInline>().Any(tag => MarkdownImageSource.IsTag(tag.Tag)));
            var addresses = table.Descendants<HtmlInline>().Where(tag => MarkdownImageSource.IsTag(tag.Tag))
                .Select(tag => MarkdownImageSource.FromInline(tag).Url!).ToHashSet();
            var tableText = source.Substring(table.Span.Start, table.Span.Length);
            var decoded = new HashSet<string>();
            var scale = page.XamlRoot.RasterizationScale;
            this._window.AppWindow.Resize(new((int)(920 * scale), (int)(775 * scale)));
            page.Width = 880;
            view.Width = 860;
            ((Grid)view.Parent).Height = double.NaN;
            view.Height = 560;
            view.DocumentUri = new Uri(path);
            view.Configuration = new()
            {
                MeasureImage = item =>
                {
                    if (item.IntrinsicSize is { Width: > 0 } && item.Image.Url is { } url)
                    {
                        decoded.Add(url);
                    }

                    return item.DefaultSize;
                }
            };
            view.Text = tableText;
            await WaitFor(
                () => decoded.IsSupersetOf(addresses), () => "Undecoded editor icons: " + string.Join(", ", addresses.Except(decoded)));
            await Save("tool-icons-editor.png", frame, 1100);
            view.Text = MissingImagesSample;
            view.Height = 225;
            await WaitFor(
                () => Visuals<MarkdownImageFallback>(view).Count(m => m.ActualWidth > 0) == 2, () => "Missing editor indicators.");
            await Save("unavailable-editor.png", frame, 900);

            var viewer = new MarkdownViewer
            {
                Text = tableText,
                DocumentUri = view.DocumentUri,
                FontSize = 16,
                Height = 600,
                Padding = new Thickness(12)
            };
            frame.Child = viewer;
            var readSurface = await WaitForReader(viewer);
            await WaitFor(
                () => ReaderPictures(readSurface).Where(p => readSurface.LoadedImage(p.Image) is not null).Select(p => p.Image.Url)
                          .Distinct().Count()
                      == addresses.Count, () => "Some viewer icons did not decode.");
            Console.WriteLine($"Decoded {addresses.Count} README icons in both controls.");
            await Save("tool-icons-viewer.png", frame, 1100);
            viewer.Text = MissingImagesSample;
            viewer.Height = 210;
            await WaitFor(
                () => Visuals<MarkdownImageFallback>(viewer).Count(m => m.ActualWidth > 0) == 2, () => "Missing viewer indicators.");
            await Save("unavailable-viewer.png", frame, 900);
            return;
        }

        var hero = Array.IndexOf(arguments, "--readme-hero");
        if (hero >= 0)
        {
            var path = Path.GetFullPath(arguments[hero + 1]);
            var source = await File.ReadAllTextAsync(path);
            var blocks = MarkdownDocumentSnapshot.Parse(source).SyntaxTree!.ToArray();
            var opening = blocks[0].Span;
            var heroText = source.Substring(opening.Start, opening.Length);
            view.DocumentUri = new Uri(path);
            view.Text = heroText;
            await WaitFor(
                () => view.Layout?.Boxes[0].Pictures.FirstOrDefault()?.Size.Width > 300, () => "The README hero did not fill the editor.");
            var image = view.Layout!.Boxes[0].Pictures[0].Image;
            await Save("readme-hero-editor.png", frame, 960);
            SetTheme(ElementTheme.Light);
            await WaitFor(
                () => view.ActualTheme == ElementTheme.Light && view.Layout?.Boxes[0].Pictures.FirstOrDefault()?.Size.Width > 300,
                () => "The editor did not switch to the light theme.");
            await Save("readme-hero-editor-light.png", frame, 960);

            SetTheme(ElementTheme.Dark);
            var release = Array.FindIndex(
                blocks,
                b => b is ParagraphBlock { Inline: { } content }
                     && content.Descendants<LinkInline>().Any(link =>
                         link.IsImage && link.Url?.EndsWith("Release-Banner.png", StringComparison.OrdinalIgnoreCase) == true));
            if (release > 0 && release + 1 < blocks.Length)
            {
                view.Text = source[blocks[release - 1].Span.Start..(blocks[release + 1].Span.End + 1)];
                var slot = session.Document.Text.IndexOf('\uFFFC');
                session.Select(slot, slot + 1);
                view.FocusDocument();
                await WaitFor(
                    () => view.SelectedImageBounds() is { Width: > 300 } && view.ImagePropertiesButton.Visibility == Visibility.Visible,
                    () => "The selected release banner did not draw.");
                await Save("readme-release-banner.png", frame, 960);
            }

            var viewer = new MarkdownViewer
            {
                Text = heroText,
                DocumentUri = view.DocumentUri,
                FontSize = 16,
                Height = 395,
                Padding = new Thickness(16)
            };
            frame.Child = viewer;
            foreach (var theme in new[] { ElementTheme.Dark, ElementTheme.Light })
            {
                SetTheme(theme);
                var expected = new Uri(viewer.DocumentUri!, image.AddressFor(theme)!);
                var readSurface = await WaitForReader(viewer);
                await WaitFor(
                    () => ReaderPictures(readSurface).Any(p =>
                        readSurface.LoadedImage(p.Image) is not null
                        && new Uri(viewer.DocumentUri!, p.Image.AddressFor(theme)!) == expected
                        && p.Size.Width > 300), () => $"The viewer did not display {expected.LocalPath}.");
                await Save(theme == ElementTheme.Dark ? "readme-hero-viewer.png" : "readme-hero-viewer-light.png", frame, 960);
            }

            return;

            void SetTheme(ElementTheme theme)
            {
                page.RequestedTheme = theme;
                frame.Background = new SolidColorBrush(
                    theme == ElementTheme.Light ? Microsoft.UI.Colors.White : Windows.UI.Color.FromArgb(255, 59, 59, 59));
            }
        }

        if (Environment.GetCommandLineArgs().Contains("--emoji", StringComparer.Ordinal))
        {
            view.Text = EmojiReadme;
            await Save("emoji-editor.png", frame, 900);
            var viewer = new MarkdownViewer { Text = EmojiReadme, FontSize = 16, Padding = new Thickness(16) };
            frame.Child = viewer;
            await WaitFor(() => viewer.IsLoaded && viewer.ActualHeight > 0, () => "The emoji viewer did not arrange.");
            await Save("emoji-viewer.png", frame, 900);
            return;
        }

        if (Environment.GetCommandLineArgs().Contains("--inline-formatting", StringComparer.Ordinal))
        {
            view.Text = NotationSample;
            await Save("notation-editor.png", frame, 800);
            var viewer = new MarkdownViewer { Text = NotationSample, FontSize = 16, Height = 365, Padding = new Thickness(16) };
            frame.Child = viewer;
            var surface = await WaitForReader(viewer);
            Check(surface.Layout!.Boxes.Any(b => b.Scripts?.Count > 0), "Notation lost its script text.");
            await Save("notation-viewer.png", frame, 800);
            return;
        }

        if (Environment.GetCommandLineArgs().Contains("--definitions", StringComparer.Ordinal))
        {
            view.Text = GlossaryHtml;
            var at = Find("Quadrat");
            session.Select(at, at + "Quadrat".Length);
            Hover("Quadrat");
            await Save("definition-editor.png", frame, 800);
            var viewer = new MarkdownViewer
            {
                Document = MarkdownDocumentSnapshot.Parse(GlossaryMarkdown, MarkdownFeatures.GitHub | MarkdownFeatures.DefinitionLists),
                FontSize = 16,
                Height = 365
            };
            frame.Child = viewer;
            await WaitFor(() => viewer.IsLoaded && viewer.ActualHeight > 0, () => "Definition viewer did not arrange.");
            await Save("definition-viewer.png", frame, 800);
            return;
        }

        if (Environment.GetCommandLineArgs().Contains("--html-lists", StringComparer.Ordinal))
        {
            view.Text = HtmlListSample;
            var at = Find("Photograph");
            session.Select(at, at + "Photograph".Length);
            Hover("Photograph");
            await Save("html-list-editor.png", frame, 800);
            var viewer = new MarkdownViewer { Text = HtmlListSample, FontSize = 16, Height = 365 };
            frame.Child = viewer;
            await WaitFor(() => viewer.IsLoaded && viewer.ActualHeight > 0, () => "List viewer did not arrange.");
            await Save("html-list-viewer.png", frame, 800);
            return;
        }

        if (Environment.GetCommandLineArgs().Contains("--adorners", StringComparer.Ordinal))
        {
            view.Text = "# Release checklist\n\nThe build is ready for review.\n\n"
                        + "| Package | Status | Owner |\n| :--- | :--- | :--- |\n| Editor | **Ready** | Alex |\n| Gallery | In review | Sam |\n\n"
                        + "- [x] Build the editor\n- [ ] Review the changes\n- [ ] Publish the notes";
            session.Select(5, 5);
            view.FocusDocument();
            Hover("Release checklist");
            await Save("heading-hover.png", frame, 800);
            Hover("The build is ready");
            await Save("paragraph-hover.png", frame, 800);
            Hover("In review");
            await Save("table-hover.png", frame, 800);
            var heading = view.Layout!.Bounds(session.Document.PartAt(0));
            var corner = view.Handles.Single(h => Microsoft.UI.Xaml.Automation.AutomationProperties.GetName(h) == "Move table");
            Check(view.BeginHandleDrag(corner), "Table grip could not start the preview.");
            view.UpdateHandleDrag(new(heading.Left + 10, heading.Bottom - view.ScrollOffset - 2));
            Check(view.HandleDropMark is not null, "Table drop line did not appear.");
            await Save("table-drag-preview.png", frame, 800);
            view.HandleKey(Windows.System.VirtualKey.Escape, false, false);
            Hover("Review the changes");
            await Save("list-item-hover.png", frame, 800);
            var task = Find("Review the changes");
            session.Select(task, task);
            Check(view.HandleKey(Windows.System.VirtualKey.Tab, false, false), "The task item did not accept Tab.");
            view.HoverDocument(null);
            await Save("task-indent.png", frame, 800);
            return;
        }

        if (Environment.GetCommandLineArgs().Contains("--writing", StringComparer.Ordinal))
        {
            page.Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 34, 34, 34));
            var inside = Find("first flowers");
            session.Select(inside, inside);
            view.FocusDocument();
            view.Reveal(inside, alignToTop: true);
            await WaitFor(() => view.ScrollOffset > 0, () => "The sample table did not scroll into view.");
            Hover("first flowers");
            await WaitFor(() => view.RowHandle.Visibility == Visibility.Visible, () => "Table handles did not appear.");
            await Save("table-editing.png", page, 800);
            var source = Visuals<AppBarButton>(page)
                .Single(b => Microsoft.UI.Xaml.Automation.AutomationProperties.GetAutomationId(b) == "CanvasEditSource");
            Invoke(source);
            var box = (TextBox)page.FindName("SourceEditor");
            await WaitFor(() => box.Visibility == Visibility.Visible && box.ActualHeight > 300, () => "Source editor did not appear.");
            await Save("markdown-source.png", page, 800);
            return;
        }

        session.Select(Find("confirmed"), Find("first flowers") + "first flowers".Length);
        view.Reveal(Find("confirmed"), alignToTop: true);
        await Save("markdown-canvas-table-selection.png");
        view.FocusDocument();
        session.Select(session.Document.Text.Length, session.Document.Text.Length);
        view.Reveal(session.Selection.Active);
        await WaitFor(() => view.ScrollOffset > 0, () => "The code block did not scroll into view.");
        await Save("markdown-canvas-alert-and-fence.png");
        view.Text = "# Survey results\n\n<table><tr><th rowspan='2'>Garden</th><th colspan='2'>Visits</th></tr>"
                    + "<tr><td>March</td><td>April</td></tr><tr><td>South wall</td><td><b>In bloom</b></td><td>In leaf<br />Photographed</td></tr></table>";
        session.Select(0, 0);
        await Save("markdown-canvas-merged-cells.png");

        view.Text = "# Desktop Toolkit\n\nNative controls for Windows apps.\n\n"
                    + "<img src=\"ms-appx:///Assets/StoreLogo.png\" alt=\"Desktop Toolkit\" width=\"104\" title=\"Toolkit logo\">\n\n"
                    + "| Package | Icon |\n| --- | --- |\n| Desktop Toolkit | <img src=\"ms-appx:///Assets/StoreLogo.png\" alt=\"Package icon\" width=\"48\"> |";
        var firstImage = session.Document.Text.IndexOf('\uFFFC');
        session.Select(firstImage, firstImage + 1);
        await WaitFor(
            () => view.ImagePropertiesButton.Visibility == Visibility.Visible && view.SelectedImageBounds() is { Width: 104 },
            () => "Image properties adorner did not appear.");
        await Save("markdown-image-adorner.png");
        var cellImage = session.Document.Text.LastIndexOf('\uFFFC');
        session.Select(cellImage, cellImage + 1);
        await Save("markdown-image-in-cell.png");
        var bounds = view.SelectedImageBounds()!.Value;
        var menu = view.ContextMenuAt(new(bounds.X + 2, bounds.Y + 2))!;
        menu.ShowAt(view);

        MenuFlyoutPresenter? MenuPresenter()
        {
            return VisualTreeHelper.GetOpenPopupsForXamlRoot(view.XamlRoot).SelectMany(p => Visuals<MenuFlyoutPresenter>(p.Child))
                .FirstOrDefault();
        }

        await WaitFor(() => MenuPresenter() is { ActualWidth: > 0 }, () => "Image menu did not open.");
        var presenter = MenuPresenter()!;
        // RenderTargetBitmap cannot capture the popup's desktop acrylic layer.
        presenter.Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 44, 44, 44));
        await Save("markdown-image-menu.png", presenter, 360);
        menu.Hide();
        await WaitFor(() => MenuPresenter() is null, () => "Image menu did not close.");
        session.Select(firstImage, firstImage + 1);
        var interaction = view.EditImageAsync();

        ContentDialog? Dialog()
        {
            return VisualTreeHelper.GetOpenPopupsForXamlRoot(view.XamlRoot).SelectMany(p => Visuals<ContentDialog>(p.Child))
                .FirstOrDefault();
        }

        await WaitFor(
            () => Dialog() is { } d && Visuals<Button>(d).Any(b => b.Name == "PrimaryButton"), () => "Image properties did not open.");
        var dialog = Dialog()!;
        var panel = Visuals<Border>(dialog).FirstOrDefault(b => b.Name == "BackgroundElement");
        await Save("markdown-image-properties.png", (UIElement?)panel ?? dialog, 650);
        dialog.Hide();
        await interaction;

        async Task Save(string name, UIElement? element = null, int width = 960)
        {
            await Task.Delay(160);
            var bitmap = new RenderTargetBitmap();
            await bitmap.RenderAsync(element ?? frame, width, 0);
            var pixels = await bitmap.GetPixelsAsync();
            using var stream = new InMemoryRandomAccessStream();
            var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, stream);
            encoder.SetPixelData(
                BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied, (uint)bitmap.PixelWidth, (uint)bitmap.PixelHeight, 96, 96,
                System.Runtime.InteropServices.WindowsRuntime.WindowsRuntimeBufferExtensions.ToArray(pixels));
            await encoder.FlushAsync();
            stream.Seek(0);
            using var output = File.Create(Path.Combine(directory, name));
            await stream.AsStreamForRead().CopyToAsync(output);
            Console.WriteLine($"Captured {name}, {bitmap.PixelWidth} x {bitmap.PixelHeight}.");
        }
    }

    private static async Task CompareEditorFocus(
        Samples.MarkdownEditorExample page,
        MarkdownEditor editor,
        Border frame,
        Func<string, Task> save)
    {
        // Compare the unstyled editor with the native source box.
        editor.ClearValue(FrameworkElement.StyleProperty);
        editor.ApplyTemplate();
        var surface = (Grid)VisualTreeHelper.GetChild(editor, 0);
        var toolbar = (DropDownButton)page.FindName("ParagraphStyles");
        var open = Visuals<AppBarButton>(page)
            .Single(b => Microsoft.UI.Xaml.Automation.AutomationProperties.GetAutomationId(b) == "CanvasEditSource");
        var host = (Grid)editor.Parent;
        editor.Width = editor.Height = double.NaN;
        host.Height = 255;

        toolbar.Focus(FocusState.Keyboard);
        await WaitFor(
            () => toolbar.FocusState != FocusState.Unfocused && surface.Background is null,
            () => "The idle editor inherited a focused fill.");
        await save("editor-idle.png");
        Check(editor.Input.Focus(FocusState.Pointer), "Pointer focus did not reach the editing surface.");
        foreach (var theme in new[] { ElementTheme.Dark, ElementTheme.Light })
        {
            page.RequestedTheme = theme;
            if (theme == ElementTheme.Light)
            {
                frame.Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 243, 243, 243));
            }

            await WaitFor(
                () => editor.ActualTheme == theme && surface.Background is SolidColorBrush,
                () => "The editor did not show its focused fill.");
            await save($"editor-focused-{theme}.png");
            var focused = (SolidColorBrush)surface.Background;
            Invoke(open);
            var source = (TextBox)page.FindName("SourceEditor");
            await WaitFor(
                () => source.FocusState != FocusState.Unfocused && surface.Background is null,
                () => "Focus did not move to the source TextBox.");
            var border = Visuals<Border>(source).Single(b => b.Name == "BorderElement");
            await WaitFor(
                () => border.Background is SolidColorBrush native && native.Color == focused.Color && native.Opacity == focused.Opacity,
                () => $"Focused {theme} editor fill {focused.Color}, native TextBox fill {(border.Background as SolidColorBrush)?.Color}.");
            await save($"textbox-focused-{theme}.png");
            Invoke((AppBarButton)page.FindName("CloseSourceButton"));
            await WaitFor(
                () => editor.Input.FocusState != FocusState.Unfocused && surface.Background is SolidColorBrush,
                () => "The focus fill did not return.");
        }

        var custom = new MarkdownEditor();
        var customFill = new SolidColorBrush(Microsoft.UI.Colors.DarkSlateBlue);
        custom.Resources["TextControlBackgroundFocused"] = customFill;
        host.Children.Add(custom);
        await WaitFor(() => custom.IsLoaded, () => "The editor with a local brush did not load.");
        Check(custom.Input.Focus(FocusState.Keyboard), "Keyboard focus did not reach the editing surface.");
        await WaitFor(
            () => ((Grid)VisualTreeHelper.GetChild(custom, 0)).Background is SolidColorBrush fill
                  && fill.Color == customFill.Color
                  && surface.Background is null, () => "The local focused brush or the previous editor's idle fill was lost.");
        Console.WriteLine("PASS EditorFocusMatchesNativeTextBox");
    }
}
