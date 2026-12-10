// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.ApplicationModel.DataTransfer;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

public partial class App
{
    private async Task GitHubReadmeEditing()
    {
        var options = new MarkdownConfiguration();
        var editor = new MarkdownEditor { Configuration = options, Height = 160 };
        var viewer = new MarkdownViewer { Configuration = options, Height = 160 };
        this._window.Content = new StackPanel { Children = { editor, viewer } };
        await WaitFor(() => editor.Layout is not null && viewer.IsLoaded, () => "The README editor and viewer did not load.");
        viewer.ApplyTemplate();
        var reader = await WaitForReader(viewer);
        var session = editor.Session;

        void Compare(string source, string expected)
        {
            editor.Text = source;
            viewer.Document = editor.Document;
            Check(CompareInlineExample(session.Document, expected) && CompareInlineExample(reader.Session.Document, expected), source);
            Check(editor.Text == source, "Displaying inline content rewrote its source.");
        }

        CanvasSelection Select(string label)
        {
            var start = session.Document.Text.IndexOf(label, StringComparison.Ordinal);
            Check(start >= 0, "Missing projected label " + label);
            session.Select(start + label.Length, start);
            return session.Selection;
        }

        Compare("~~Hi~~ Hello, ~there~ world!", "<p><del>Hi</del> Hello, <del>there</del> world!</p>");
        Compare("This will ~~~not~~~ strike.", "<p>This will ~~~not~~~ strike.</p>");
        Compare("A ~word~~.", "<p>A ~word~~.</p>");
        Compare("A ~~word~.", "<p>A ~~word~.</p>");
        Compare("Before ~one ~~two~ after.", "<p>Before ~one ~~two~ after.</p>");
        Compare("Before ~one ~~two~ three~ after.", "<p>Before <del>one ~~two~ three</del> after.</p>");
        Compare("Before ~~dangling", "<p>Before ~~dangling</p>");
        Compare(@"A \~old\~ and ~**bold**~.", "<p>A ~old~ and <del><strong>bold</strong></del>.</p>");
        Check(
            MarkdownSyntax.ClipboardHtml("~gone~", null).Contains("<del>gone</del>", StringComparison.Ordinal),
            "Clipboard lost single-tilde strikethrough.");
        editor.Text = "A ~word~.";
        var selection = Select("word");
        session.ToggleStyle(MarkdownStyle.Strike);
        Check(editor.Text == "A word.", "Removing single-tilde formatting left delimiters.");
        editor.Undo();
        Check(editor.Text == "A ~word~." && session.Selection == selection, "Undo lost the single-tilde spelling or selection.");
        options.ReadFeatures &= ~MarkdownFeatures.Strikethrough;
        Compare("~old~ and ~~old~~", "<p>~old~ and ~~old~~</p>");
        options.ReadFeatures = MarkdownFeatures.GitHub;
        editor.Text = "`&copy;`";
        Select("&copy;");
        session.ToggleStyle(MarkdownStyle.Code);
        Check(
            editor.Text == @"\&copy;" && session.Document.Text == "&copy;",
            "Removing inline code changed an entity into a symbol or left it as code.");
        Console.WriteLine("PASS GitHubTildeStrikethrough");

        const string rocket = "\U0001F680";
        Compare("A :rocket: :shipit: \\:rocket: `:rocket:`.", $"<p>A {rocket} :shipit: :rocket: <code>:rocket:</code>.</p>");
        Check(editor.Document.UsedFeatures == MarkdownFeatures.EmojiShortcodes, "A GitHub emoji was classified as a Toolkit extension.");
        editor.Text = "Press <kbd>:rocket:</kbd> or use <code>:rocket:</code>.";
        Check(
            session.Document.Text == "Press :rocket: or use :rocket:." && editor.Document.UsedFeatures == MarkdownFeatures.Html,
            "An alias inside an HTML key or code span became emoji.");
        editor.Text = "| Icon |\r\n| --- |\r\n| :rocket: |";
        selection = Select(rocket);
        Check(session.Copy() is { Text: rocket, Markdown: ":rocket:" }, "Copying the emoji lost its glyph or alias.");
        session.Delete(false);
        Check(
            !editor.Text.Contains(":rocket:", StringComparison.Ordinal) && session.Document.Parts.Count(p => p.Table is not null) == 2,
            "Deleting the emoji changed its table.");
        editor.Undo();
        Check(
            editor.Text.EndsWith("| :rocket: |", StringComparison.Ordinal) && session.Selection == selection, "Undo lost the emoji alias.");
        editor.Text = "Launch ";
        session.Select(7, 7);
        foreach (var c in ":rocket:")
        {
            session.Replace(c.ToString(), typing: true);
        }

        Check(
            session.Document.Text == "Launch " + rocket && session.Selection.Active == session.Document.Text.Length,
            "Typing an alias misplaced the caret.");
        options.WriteFeatures &= ~MarkdownFeatures.EmojiShortcodes;
        session.Replace(" :rocket:", typing: true);
        Check(editor.Text == @"Launch :rocket: \:rocket:" && session.Document.Text == "Launch " + rocket + " :rocket:", editor.Text);
        Select(":rocket:");
        Check(session.Copy() is { Text: ":rocket:", Markdown: @"\:rocket:" }, "A literal alias became active when copied as Markdown.");
        options.ReadFeatures &= ~MarkdownFeatures.EmojiShortcodes;
        Compare(":rocket:", "<p>:rocket:</p>");
        options.ReadFeatures = MarkdownFeatures.All & ~MarkdownFeatures.EmojiShortcodes;
        Compare(":rocket:", "<p>:rocket:</p>");
        Check(editor.Document.UsedFeatures == MarkdownFeatures.None, "Toolkit extensions re-enabled disabled emoji.");
        editor.Text = "<div>:rocket:</div>";
        Check(session.Document.Text == ":rocket:", "HTML ignored the emoji reading setting.");
        options.ReadFeatures = MarkdownFeatures.ToolkitExtensions | MarkdownFeatures.EmojiShortcodes;
        options.WriteFeatures = MarkdownFeatures.ToolkitExtensions;
        Compare(":rocket:", $"<p>{rocket}</p>");
        Check(editor.Document.UsedFeatures == MarkdownFeatures.EmojiShortcodes, "The shortcode reported the wrong feature.");
        session.Select(session.Document.Text.Length, session.Document.Text.Length);
        session.Replace(" :rocket:", typing: true);
        Check(
            editor.Text == @":rocket: \:rocket:" && session.Document.Text == rocket + " :rocket:",
            "Toolkit authoring re-enabled emoji input.");
        options.ReadFeatures = options.WriteFeatures = MarkdownFeatures.GitHub;
        Console.WriteLine("PASS GitHubEmojiShortcodes");

        const string url = "https://example.org/guide";

        async Task Paste(string source, string label, string expected, string value = url, bool plain = false)
        {
            editor.Text = source;
            var before = Select(label);
            var data = new DataPackage();
            data.SetText(value);
            await editor.PasteAsync(data.GetView(), plainText: plain);
            Check(editor.Text == expected, $"Expected [{expected}], got [{editor.Text}].");
            editor.Undo();
            Check(editor.Text == source && session.Selection == before, "Paste undo lost source or selection direction.");
        }

        await Paste("Read the guide.", "guide", "Read the [guide](" + url + ").");
        await Paste("Read **the guide** today", "the guide", "Read [**the guide**](" + url + ") today");
        await Paste("**one two** and *three four*", "two and three", "**one** [**two** and *three*](" + url + ") *four*");
        await Paste("| Title |\r\n| --- |\r\n| a guide |", "guide", "| Title |\r\n| --- |\r\n| a [guide](" + url + ") |");
        await Paste("Take [one", "[one", @"Take [\[one](" + url + ")");
        await Paste("<p>A <b>nice guide</b>.</p>", "guide", "<p>A <b>nice <a href=\"" + url + "\">guide</a></b>.</p>");
        await Paste("[guide](old \"Title\")", "guide", "[guide](" + url + " \"Title\")");
        await Paste("<p><a data-x='keep' href='old'>guide</a></p>", "guide", "<p><a data-x='keep' href='" + url + "'>guide</a></p>");
        await Paste("Read guide.", "guide", "Read " + url + ".", plain: true);
        await Paste("Use `guide` here.", "guide", "Use `" + url + "` here.");
        await Paste("Visit guide.", "guide", "Visit https://example.org and more.", "https://example.org and more");
        editor.Text = "**one two** and three";
        var mixed = Select("two and three");
        session.Paste(url, markdown: false);
        Check(
            session.Document.Text == "one two and three"
            && session.Document.Parts[0].Runs.Single(r => r.Text == "two").Style.HasFlag(MarkdownStyle.Bold)
            && session.Document.Snapshot.SyntaxTree!.Descendants<LinkInline>().Single().Url == url,
            "Linking across a bold boundary lost the label or its formatting.");
        editor.Undo();
        Check(
            editor.Text == "**one two** and three" && session.Selection == mixed, "Linking across a format boundary took multiple edits.");
        editor.Text = "Read the guide.";
        Select("guide");
        var webLink = new DataPackage();
        webLink.SetWebLink(new Uri(url));
        await editor.PasteAsync(webLink.GetView());
        Check(editor.Text == "Read the [guide](" + url + ").", "The Windows web-link clipboard format lost the selection.");
        Console.WriteLine("PASS PasteUrlOverSelection");
        editor.DocumentUri = new Uri("https://example.org/docs/README.md");
        MarkdownResourceRequest? proposed = null;
        options.ShouldLinkOnPaste = request =>
        {
            proposed = request;
            return request.Address.EndsWith(".md", StringComparison.Ordinal);
        };
        await Paste("Read guide.", "guide", "Read [guide](../guide.md).", "../guide.md");
        Check(
            proposed is { Kind: MarkdownResourceKind.Link, Address: "../guide.md" }
            && proposed.Value.ResolvedUri == new Uri("https://example.org/guide.md")
            && proposed.Value.DocumentUri == editor.DocumentUri, "The pasted address did not use the document's link resolution.");
        await Paste("Read guide.", "guide", "Read " + url + ".");
        proposed = null;
        await Paste("Read guide.", "guide", "Read ../guide.md.", "../guide.md", plain: true);
        Check(proposed is null, "Paste as plain text consulted the link policy.");
        options.ShouldLinkOnPaste = null;
        Console.WriteLine("PASS HostControlsLinkPaste");
    }

    private async Task EmojiProviders()
    {
        const string alias = ":shipit:";
        const string job = "\U0001F469\u200D\U0001F4BB";
        const string source = "# [:shipit:](https://example.org/)\r\n\r\n| Reaction |\r\n| --- |\r\n| :woman_technologist: :shipit: |";
        var provider = new GEmojiSharpProvider();
        var options = new MarkdownConfiguration { EmojiProvider = provider };
        GEmojiCatalog(provider, alias, job);
        var requests = new List<MarkdownImageRequest>();
        var imageMeasurements = 0;
        options.MeasureImage = layout =>
        {
            imageMeasurements++;
            return layout.DefaultSize;
        };
        options.OpenImageAsync = (request, _) =>
        {
            requests.Add(request);
            return Task.FromResult(typeof(App).Assembly.GetManifestResourceStream("MarkdownToolkit.Helpers.png"));
        };
        var editor = new MarkdownEditor { Width = 420, Height = 200, Configuration = options, Text = source };
        var viewer = new MarkdownViewer { Width = 420, Height = 200, Configuration = options, Text = source };
        this._window.Content = new StackPanel { Children = { editor, viewer } };
        var session = editor.Session;
        var reader = await WaitForReader(viewer);
        var peer = ReaderPeer(reader);
        await WaitFor(
            () => editor.Layout?.Boxes.Sum(b => b.Pictures.Count) == 2
                  && requests.Count >= 2
                  && ReaderPictures(reader).Count(p => p.Image.Label == alias && reader.LoadedImage(p.Image) is not null) == 2,
            () => "The viewer lost the artwork emoji.");
        Check(
            requests.All(r => r.Image.EmojiShortcode == alias && r.ResolvedUri == provider.Resolve(alias)!.ImageUri)
            && peer.Nodes.Any(n => n.Kind == Microsoft.UI.Xaml.Automation.Peers.AutomationControlType.Hyperlink),
            "The linked artwork lost its URL or shortcode.");
        var linkedRow = reader.Layout!.Boxes.Single(b => b.Part.Heading == 1);
        var imageBounds = reader.Layout.ImageBounds(linkedRow.Part, linkedRow.Pictures.Single().Start)!.Value;
        var menu = reader.ContextMenuAt(
            new(imageBounds.Left + imageBounds.Width / 2, imageBounds.Top + imageBounds.Height / 2), keyboard: false)!;
        var commands = menu.Items.Select(AutomationProperties.GetAutomationId).ToArray();
        Check(
            commands.Contains("CopyEmojiShortcode") && commands.Contains("CanvasCopyAddress"),
            "The linked emoji lost its clipboard commands.");
        var heading = editor.Layout!.Boxes.Single(b => b.Part.Heading == 1).Pictures.Single();
        var cellPicture = editor.Layout.Boxes.Single(b => b.Part.Table is not null && b.Pictures.Count > 0).Pictures.Single();
        Check(
            heading.Size.Width == heading.Size.Height
            && cellPicture.Size.Width == cellPicture.Size.Height
            && heading.Size.Width > cellPicture.Size.Width
            && cellPicture.Size.Width <= editor.FontSize * 1.1, "Emoji artwork did not follow the surrounding font size.");
        Check(imageMeasurements == 0, "A raster emoji was measured as a document image.");
        requests.Clear();
        options.OpenImageAsync = (request, _) =>
        {
            requests.Add(request);
            return Task.FromResult<Stream?>(
                new MemoryStream(
                    "<svg xmlns='http://www.w3.org/2000/svg' width='24' height='12'><rect width='24' height='12'/></svg>"u8.ToArray()));
        };
        await WaitFor(
            () => requests.Count >= 2
                  && ReaderPictures(reader).Count(p =>
                      reader.LoadedImage(p.Image) is not null && p.Size.Width > 0 && p.Size.Width == p.Size.Height)
                  == 2
                  && editor.Layout?.Boxes.Sum(b => b.Pictures.Count) == 2, () => "SVG artwork failed to load into both canvases.");
        Check(imageMeasurements == 0, "An SVG emoji was measured as a document image.");
        var cell = session.Document.Parts.Single(p => p.Text == job + " " + alias);
        var start = cell.Start + job.Length + 1;
        var end = start + alias.Length;
        Check(
            session.Step(cell.Start, true) == cell.Start + job.Length
            && session.Step(start, true) == end
            && session.Step(end, false) == start, "A caret stop split a joined Unicode emoji or its artwork equivalent.");
        session.Select(end, start);
        Check(
            session.Copy() is { Markdown: alias, Text: alias, ImageAddress: null } && editor.SelectedImageBounds() is null,
            "Copying an artwork emoji exposed a document image or lost the alias.");
        session.Delete(false);
        editor.Undo();
        Check(
            editor.Text == source && session.Selection == new CanvasSelection(end, start),
            "Undo did not restore the artwork and directed selection.");

        var snapshot = editor.Document;
        viewer.Document = snapshot;
        var lazy = MarkdownDocumentSnapshot.Parse(":saluting_face: :shipit:", options);
        session.Delete(false);
        options.EmojiProvider = new StarEmojiProvider();
        editor.Undo();
        Check(
            editor.Text == source
            && session.Copy() is { Text: "\u2605", Markdown: alias }
            && viewer.Document == snapshot
            && viewer.Document.EmojiProvider == provider
            && lazy.SyntaxTree!.Descendants<MarkdownArtworkInline>().Single().Match == alias,
            "Changing providers changed a supplied snapshot or invalidated undo selection offsets.");
        viewer.Text = "New :shipit: :rocket: :broken:";
        Check(
            viewer.Document.EmojiProvider == options.EmojiProvider
            && new MarkdownCanvasDocument(viewer.Document).Text == "New \u2605 \U0001F680 :broken:",
            "A text-bound viewer missed the provider change or the built-in fallback.");
        var clip = session.Copy()!.Package(null, editor.Document.ReadFeatures, emojiProvider: editor.Document.EmojiProvider).GetView();
        Check(
            (await clip.GetHtmlFormatAsync()).Contains("\u2605", StringComparison.Ordinal)
            && await MarkdownClipboard.ReadMarkdownAsync(clip) == alias,
            "The clipboard HTML ignored the provider or the Markdown format lost the alias.");
        editor.Text = "<p>Team name</p>";
        session.Select(5, 9);
        session.Paste(@":shipit: and \:shipit:", markdown: true);
        Check(
            editor.Text == "<p>Team :shipit: and &#58;shipit:</p>" && session.Document.Text == "Team \u2605 and :shipit:",
            "Pasting into HTML lost an active or escaped shortcode. " + editor.Text);
        Console.WriteLine("PASS EmojiProviderSnapshotsAndClipboard");

        options.EmojiProvider = provider;
        options.OpenImageAsync = (_, _) => Task.FromException<Stream?>(new IOException("Offline fixture."));
        const string html = "<p>:shipit: <code>:shipit:</code> :missing_xyz:</p>";
        editor.Text = viewer.Text = html;
        var art = session.Document.Parts.SelectMany(p => p.Runs).Single(r => r.EmojiArtwork is not null).EmojiArtwork!;
        await WaitFor(
            () => editor.IsImageUnavailable(art)
                  && editor.Layout?.Boxes.Sum(b => b.Pictures.Count) == 0
                  && reader.IsImageUnavailable(art)
                  && reader.Layout?.Boxes.Sum(b => b.Pictures.Count) == 0
                  && reader.Session.Document.Text.Contains(alias),
            () => "Offline emoji did not return to its readable alias in both controls.");
        Check(
            session.Document.Text == ":shipit: :shipit: :missing_xyz:" && editor.Text == html,
            "Offline display changed the HTML text or source.");
        options.WriteFeatures &= ~MarkdownFeatures.EmojiShortcodes;
        session.Select(session.Document.Text.Length, session.Document.Text.Length);
        session.Replace(" :shipit:", typing: true);
        Check(
            editor.Text.EndsWith(" &#58;shipit:</p>", StringComparison.Ordinal)
            && session.Document.Parts.SelectMany(p => p.Runs).Count(r => r.EmojiArtwork is not null) == 1,
            "Read-only emoji syntax created new HTML artwork.");
        options.ReadFeatures &= ~MarkdownFeatures.EmojiShortcodes;
        editor.Text = ":shipit: :rocket:";
        Check(
            session.Document.Text == editor.Text && editor.Document.UsedFeatures == MarkdownFeatures.None,
            "Disabled emoji syntax reached the provider.");
        Console.WriteLine("PASS GEmojiSharpArtworkAndOfflineFallback");
    }

    private sealed class StarEmojiProvider : IMarkdownEmojiProvider
    {
        public MarkdownEmoji? Resolve(string shortcode)
        {
            return shortcode switch
            {
                ":shipit:" => MarkdownEmoji.FromUnicode("\u2605"),
                ":broken:" => throw new InvalidOperationException("Unavailable custom entry."),
                _ => null,
            };
        }
    }
}
