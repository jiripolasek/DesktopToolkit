// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Diagnostics.CodeAnalysis;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

public partial class App : Application
{
    private Window _window = null!;

    public App()
    {
        this.UnhandledException += (_, args) => Console.Error.WriteLine(args.Exception);
        this.InitializeComponent();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        if (Environment.GetCommandLineArgs() is [_, "--list"])
        {
            foreach (var suite in Suites())
            {
                Console.WriteLine($"{suite.Name,-22} {string.Join(", ", suite.Groups)}");
            }

            this.Exit();
            return;
        }

        if (Environment.GetCommandLineArgs() is [_, var mode, var path] && mode is "--edit" or "--viewer")
        {
            try
            {
                var file = new FileInfo(path);
                var source = File.ReadAllText(file.FullName);
                var uri = new Uri(file.FullName);
                FrameworkElement surface;
                if (mode == "--viewer")
                {
                    surface = new MarkdownViewer { Text = source, DocumentUri = uri };
                }
                else
                {
                    var example = new Samples.MarkdownEditorExample();
                    example.ShowDocument(uri, source);
                    surface = new ScrollViewer { Content = example, Padding = new Thickness(16) };
                }

                this._window = new Window
                {
                    Title = $"{file.Name} - Markdown {(mode == "--viewer" ? "viewer" : "editor")}", Content = surface,
                };
                this._window.Activate();
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            {
                Console.Error.WriteLine(error.Message);
                Environment.ExitCode = 1;
                this.Exit();
            }

            return;
        }

        var host = new Grid();
        host.Loaded += this.RunTests;
        this._window = new Window { Content = host };
        try
        {
            this._window.AppWindow.IsShownInSwitchers = false;
        }
        catch (NotImplementedException)
        {
        } // An isolated test desktop can have no task switcher.

        this._window.AppWindow.Show(false);
    }

    private async void RunTests(object sender, RoutedEventArgs args)
    {
        ((FrameworkElement)sender).Loaded -= this.RunTests;
        try
        {
            var apartment = Thread.CurrentThread.GetApartmentState();
            Check(apartment == ApartmentState.STA, $"WinUI automation requires an STA UI thread. The test host started in {apartment}.");
            Console.WriteLine("PASS WinUIAutomationThreadIsSta");
            var arguments = Environment.GetCommandLineArgs();
            if (arguments is [_, "--link-hover-keyboard"])
            {
                await this.EditorStylesLinkHoverWithSiblingFocus(routed: true);
                return;
            }

            if (arguments is [_, "--close-configured-viewer", var configuration])
            {
                await this.LoadViewerForClose(configuration);
                return;
            }

            if (arguments is [_, "--excel-clipboard"] or [_, "--excel-clipboard", _])
            {
                await this.LiveExcelClipboard(arguments.Length == 3 ? arguments[2] : null);
                return;
            }

            if (arguments is [_, "--export-table", var file, var destination])
            {
                var editor = this.ClipboardEditor();
                editor.LoadSource(await File.ReadAllTextAsync(file));
                var table = editor.Session.Document.Parts.First(p => p.Table is not null).Table!;
                editor.Session.Select(table.FirstPart.Start, table.LastPart.End);
                if (destination == "clipboard")
                {
                    Check(editor.CopySelection(), "The editor did not copy the table selection.");
                    for (var attempt = 1;; attempt++)
                    {
                        try
                        {
                            Windows.ApplicationModel.DataTransfer.Clipboard.Flush();
                            break;
                        }
                        catch (System.Runtime.InteropServices.COMException ex) when (ex.HResult == unchecked((int)0x800401D0)
                                                                                     && attempt < 10)
                        {
                            // A clipboard listener can still be reading the new offer.
                            await Task.Delay(50);
                        }
                    }

                    Console.WriteLine("PASS editor Copy command to Windows clipboard");
                }
                else
                {
                    var html = await editor.Session.Copy()!.Package(new Uri(Path.GetFullPath(file))).GetView().GetHtmlFormatAsync();
                    var start = html.IndexOf("<html", StringComparison.OrdinalIgnoreCase);
                    Check(start >= 0, "Clipboard HTML lacks its document.");
                    await File.WriteAllTextAsync(destination, html[start..].TrimEnd('\0'), System.Text.Encoding.UTF8);
                }

                return;
            }

            if (arguments.Length > 2 && arguments[1] is "--measure-readme" or "--measure-large" or "--measure-structures")
            {
                var page = new Samples.MarkdownEditorExample();
                this._window.Content = new ScrollViewer { Content = page };
                for (var i = 2; i < arguments.Length; i++)
                {
                    if (arguments[1] == "--measure-large")
                    {
                        await ReadmeResponsiveness.RunGenerated(
                            page, int.Parse(arguments[i], System.Globalization.CultureInfo.InvariantCulture), i % 2 != 0,
                            Console.WriteLine);
                    }
                    else if (arguments[1] == "--measure-structures")
                    {
                        await ReadmeResponsiveness.RunStructure(page, arguments[i], i % 2 != 0, Console.WriteLine);
                    }
                    else
                    {
                        await ReadmeResponsiveness.Run(page, arguments[i], i % 2 != 0, Console.WriteLine);
                    }
                }

                return;
            }

            if (arguments.Length == 2 && arguments[1] == "--measure-image-memory")
            {
                await this.MeasureStagedImageMemory();
                return;
            }

            if (arguments.Length == 2 && arguments[1] == "--measure-memory")
            {
                var page = new Samples.MarkdownEditorExample();
                this._window.Content = new ScrollViewer { Content = page };
                await ReadmeResponsiveness.MeasureMemory(page, Console.WriteLine);
                return;
            }

            var capture = Array.IndexOf(arguments, "--screenshots");
            if (capture >= 0 && capture + 1 < arguments.Length)
            {
                await this.CaptureCanvas(arguments[capture + 1]);
                return;
            }

            await this.RunSuites(arguments[1..]);
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error);
            Environment.ExitCode = 1;
        }
        finally
        {
            this._window.Close();
        }
    }

    private void SnapshotExposesNavigableStructure()
    {
        const string first = "## **Birds** &amp; [bees](guide.md)";
        const string nested = "##### Nest";
        const string fenced = "~~~md\r\n# Sample\r\n~~~";
        var source = $"Notes \U0001f331\r\n\r\n{first}\r\n\r\n> {nested}\r\n\r\n### Nest\r\n\r\n{fenced}\r\n\r\nOther\r\n=====";
        var editor = new MarkdownEditor { Text = source };
        var snapshot = editor.Document;
        Check(snapshot.Outline.Count == 2 && snapshot.Outline[1].Title == "Other", "Setext or fenced headings were misclassified.");
        var branch = snapshot.Outline[0];
        Check(branch.Title == "Birds & bees" && branch.Level == 2, "Heading title includes Markdown delimiters.");
        Check(
            branch.Children.Count == 2 && branch.Children[0].Level == 5 && branch.Children[1].Level == 3,
            "Skipped levels introduced phantom parents.");
        Check(
            source.Substring(branch.SourceStart, branch.SourceLength) == first
            && branch.Children[0].SourceStart == source.IndexOf(nested, StringComparison.Ordinal),
            "Source offsets did not address the original UTF-16 Markdown.");
        Check(
            branch.SourceBlock.Kind == MarkdownBlockKind.Heading && snapshot.Blocks.Contains(branch.SourceBlock),
            "The outline and block tree do not share heading nodes.");
        editor.Text = "Body";
        Check(editor.Document.Outline.Count == 0 && snapshot.Outline.Count == 2, "An edit mutated an earlier document snapshot.");
    }

    private async Task ViewerRendersNativeTextAndLinks()
    {
        var viewer = new MarkdownViewer
        {
            Text = "# Heading\n\nA **bold** [link](guide.md \"Chapter\").\n\n- Item\n\n~~~txt\n**literal**\n~~~",
            DocumentUri = new Uri("https://example.org/docs/"),
        };
        this._window.Content = viewer;
        await WaitFor(() => viewer.IsLoaded, () => "Viewer was not loaded");
        viewer.ApplyTemplate();
        var reader = await WaitForReader(viewer);
        var boxes = reader.Layout!.Boxes;
        Check(
            reader.IsReadOnly
            && boxes.Count == 4
            && boxes[0].Layout.GetFontSize(0) == reader.FontSize * 2
            && boxes[1].Part.Runs.Any(r => r.Style.HasFlag(MarkdownStyle.Bold)), "Heading or inline emphasis was lost.");
        var link = boxes[1].Part.Markup.Single(m => m.Address is not null);
        Check(
            new Uri(viewer.DocumentUri!, link.Address!) == new Uri("https://example.org/docs/guide.md")
            && viewer.Document.Blocks[1].Inlines.Any(i =>
                i.Kind == MarkdownInlineKind.Link && i.GetSourceText().Contains("Chapter", StringComparison.Ordinal)),
            "The relative link or its title was lost.");
        Check(boxes[3].Part.Text == "**literal**", "The viewer interpreted literal code.");
        MarkdownResourceRequest? visited = null;
        viewer.Configuration = new()
        {
            HandleLink = request =>
            {
                visited = request;
                return true;
            }
        };
        await WaitForReader(viewer);
        Check(
            reader.HandleKey(Windows.System.VirtualKey.Tab, false, false)
            && reader.FindSelection() == "link"
            && reader.HandleKey(Windows.System.VirtualKey.Enter, false, false)
            && visited?.Address == "guide.md"
            && !reader.HandleKey(Windows.System.VirtualKey.Tab, false, false),
            "Keyboard link navigation trapped focus or skipped the host.");

        viewer.Text = string.Empty;
        Check(reader.Session.Document.Text.Length == 0, "Clearing the viewer retained old content.");
    }

    private async Task ViewerNavigatesDuplicateHeadings()
    {
        var filler = string.Concat(Enumerable.Repeat("Paragraph for scrolling.\n\n", 15));
        var source = $"# Guide\n\n## Repeat\n\n{filler}## Repeat\n\n{filler}";
        var snapshot = MarkdownDocumentSnapshot.Parse(source);
        var viewer = new MarkdownViewer { Document = snapshot, Height = 140, Width = 360, Padding = new Thickness(8) };
        this._window.Content = viewer;
        await WaitFor(() => viewer.IsLoaded, () => "Viewer was not loaded");
        viewer.ApplyTemplate();
        viewer.UpdateLayout();
        var scroll = ViewerScroll(viewer);
        await WaitFor(() => scroll.ScrollableHeight > 250, () => $"Scrollable height {scroll.ScrollableHeight}");
        var choices = snapshot.Outline.Single().Children;
        Check(viewer.Text == source && ReferenceEquals(viewer.Document, snapshot), "The viewer reparsed the supplied snapshot.");
        Check(viewer.ScrollToHeading(choices[1]), "The viewer rejected a heading in its own document.");
        await WaitFor(() => scroll.VerticalOffset > 200, () => $"Second heading offset {scroll.VerticalOffset}");
        var target = ReaderCanvas(viewer).Layout!.Boxes.Last(b => b.Part.Text == "Repeat");
        Check(
            Math.Abs(scroll.VerticalOffset - target.Bounds.Y) < 4,
            $"Second heading landed at {scroll.VerticalOffset}, expected {target.Bounds.Y}.");
        Check(viewer.ScrollToHeading(choices[0]), "The viewer rejected the first duplicate.");
        await WaitFor(() => scroll.VerticalOffset < 100, () => $"First heading offset {scroll.VerticalOffset}");
        viewer.Text = "# Other";
        Check(
            !viewer.ScrollToHeading(choices[0]) && viewer.Document.Outline.Single().Title == "Other",
            "A stale heading navigated the new document.");
    }

    private static async Task CheckReadingBackground(MarkdownViewer viewer, bool fluent, MarkdownEditor? editor = null)
    {
        var dark = (editor?.ActualTheme ?? viewer.ActualTheme) == ElementTheme.Dark;
        var github = dark ? ColorsFromRgb(13, 17, 23) : Microsoft.UI.Colors.White;
        var native = dark ? ColorsFromRgb(32, 32, 32) : ColorsFromRgb(243, 243, 243);
        var expected = fluent ? native : github;
        var highContrast = new Windows.UI.ViewManagement.AccessibilitySettings().HighContrast;
        var chrome = editor is null ? null : (Grid)VisualTreeHelper.GetChild(editor, 0);
        await WaitFor(
            () => viewer.FontSize == (fluent ? 14 : 16)
                  && viewer.Background is SolidColorBrush surface && (highContrast || surface.Color == expected)
                  && (editor is null || chrome?.Background is SolidColorBrush paper && paper.Color == surface.Color
                      && editor.FontSize == viewer.FontSize && ReferenceEquals(editor.RenderResources, viewer.RenderResources)),
            () => $"Expected {expected}, viewer {(viewer.Background as SolidColorBrush)?.Color}, editor {(chrome?.Background as SolidColorBrush)?.Color}.");
    }

    private async Task ContentsTreeNavigatesViewer()
    {
        var example = new Samples.MarkdownViewerExample { Width = 720, Height = 320, RequestedTheme = ElementTheme.Dark };
        this._window.Content = example;
        await WaitFor(() => example.IsLoaded, () => "Viewer sample did not load");
        var tree = (TreeView)example.FindName("Outline");
        var viewer = (MarkdownViewer)example.FindName("Viewer");
        var target = example.Document.Outline[0].Children[^1];
        var style = Visuals<ComboBox>(example).Single();
        await CheckReadingBackground(viewer, false);
        style.SelectedIndex = 1;
        Check(
            viewer.RenderResources is not null && ReferenceEquals(viewer.Document, example.Document),
            "The compact preset replaced the README snapshot.");
        var reader = await WaitForReader(viewer);
        await WaitFor(
            () => reader.Layout?.Boxes.Any(b => b.Part.Text == "Count open flowers." && b.Marker.Symbol == "\u2013") == true
                  && reader.Layout.Boxes.Any(b => b.Part.Heading == 3
                     && b.Layout.GetFontWeight(0).Weight == Microsoft.UI.Text.FontWeights.Medium.Weight),
            () => "The compact preset did not style nested bullets and level 3 headings.");
        var date = reader.Layout!.Boxes.Single(b => b.Part.Text.Contains("YYYY-MM-DD"));
        Check(
            date.InlineCode?.Count > 0 && date.Layout.GetFontSize(date.Part.Text.IndexOf("YYYY-MM-DD", StringComparison.Ordinal)) == 14
            && reader.Layout.Metrics.InlineCode.CornerRadius == new CornerRadius(2)
            && reader.Layout.Metrics.InlineCode.BorderThickness == new Thickness(1),
            "The compact preset lost its inline code resources.");
        await CheckReadingBackground(viewer, false);
        style.SelectedIndex = 2;
        await WaitFor(
            () => reader.Layout?.Metrics.CodeRadius == 8 && reader.Layout.Metrics.InlineCode.CornerRadius == new CornerRadius(4),
            () => "The Gallery did not apply the Fluent reading style.");
        await CheckReadingBackground(viewer, true);
        example.RequestedTheme = ElementTheme.Light;
        await CheckReadingBackground(viewer, true);
        style.SelectedIndex = 0;
        await CheckReadingBackground(viewer, false);
        Check(viewer.RenderResources is null, "The GitHub preset did not restore the built-in presentation.");
        await WaitFor(
            () => reader.Layout?.Metrics.CodeRadius == 6 && reader.Layout.Metrics.InlineCode.CornerRadius == new CornerRadius(6),
            () => "The Gallery did not restore GitHub code corners.");
        await WaitFor(() => tree.ContainerFromItem(target) is not null, () => $"The tree did not show {target.Title}");
        var item = (TreeViewItem)tree.ContainerFromItem(target);
        var scroll = ViewerScroll(viewer);
        Check(
            item.Content as string == target.Title && ReferenceEquals(example.Document, viewer.Document),
            "The tree and viewer were bound to different data.");
        await WaitFor(() => scroll.ScrollableHeight > 0, () => "Viewer sample has no scrollable content");
        var peer = FrameworkElementAutomationPeer.CreatePeerForElement(item)!;
        Check(peer.GetPattern(PatternInterface.Invoke) is IInvokeProvider, $"Tree item has no invoke pattern ({peer.GetClassName()}).");
        ((IInvokeProvider)peer.GetPattern(PatternInterface.Invoke)).Invoke();
        await WaitFor(() => scroll.VerticalOffset > 0, () => "Invoking the table of contents left the document at the top");
    }

    private async Task EditorAndViewerShareEditedSnapshot()
    {
        var sample = new Samples.MarkdownPreviewExample { RequestedTheme = ElementTheme.Dark };
        this._window.Content = sample;
        var editor = (MarkdownEditor)sample.FindName("Editor");
        var viewer = (MarkdownViewer)sample.FindName("Reader");
        var style = (ComboBox)sample.FindName("ReadingStyle");
        await WaitFor(() => editor.IsLoaded, () => "The sample editor did not load.");
        await CheckReadingBackground(viewer, false, editor);
        Check(editor.FocusDocument(), "The live editor did not take focus.");
        style.SelectedIndex = 1;
        await CheckReadingBackground(viewer, true, editor);
        sample.RequestedTheme = ElementTheme.Light;
        await CheckReadingBackground(viewer, true, editor);
        style.SelectedIndex = 0;
        await CheckReadingBackground(viewer, false, editor);
        style.SelectedIndex = 1;
        ((Expander)sample.FindName("Preview")).IsExpanded = true;
        await WaitFor(
            () => editor.IsLoaded && ReferenceEquals(editor.Document, viewer.Document), () => "Live preview missed the initial document.");
        await CheckReadingBackground(viewer, true, editor);
        style.SelectedIndex = 0;
        await CheckReadingBackground(viewer, false, editor);
        var initial = editor.Document;
        Check(initial.Outline[0].Title == "Field notes", "The XAML editor lost its initial Markdown.");
        editor.ReplaceSource(initial.Text.Replace("Field notes", "Bird count", StringComparison.Ordinal));
        await WaitFor(
            () => ReferenceEquals(viewer.Document, editor.Document) && viewer.Document.Outline[0].Title == "Bird count",
            () => "An edit did not update the bound viewer and outline.");
        editor.Undo();
        await WaitFor(
            () => ReferenceEquals(viewer.Document, editor.Document) && viewer.Document.Text == initial.Text,
            () => "Undo did not update the bound viewer.");
        Check(initial.Outline[0].Title == "Field notes", "An edit mutated the original snapshot.");
    }

    private async Task ViewerKeepsItsDocumentSource()
    {
        var source = new TextBlock { Text = "# First" };
        var viewer = new MarkdownViewer();
        this._window.Content = viewer;
        viewer.SetBinding(
            MarkdownViewer.TextProperty,
            new Binding { Source = source, Path = new PropertyPath(nameof(TextBlock.Text)), Mode = BindingMode.OneWay });
        await WaitFor(() => viewer.Document.Text == "# First", () => "The viewer missed the initial bound text.");
        source.Text = "# Second";
        await WaitFor(() => viewer.Document.Text == "# Second", () => "Parsing detached the host's text binding.");

        var snapshot = MarkdownDocumentSnapshot.Parse("<ins>sample</ins>", MarkdownFeatures.None);
        var reader = new MarkdownViewer { Document = snapshot };
        reader.Configuration = new() { ReadFeatures = MarkdownFeatures.GitHub | MarkdownFeatures.DefinitionLists };
        Check(ReferenceEquals(reader.Document, snapshot), "A text parsing option replaced a supplied snapshot.");
        reader.Text = "Term\n: description";
        Check(
            reader.Document.ReadFeatures == reader.Configuration.ReadFeatures
            && reader.Document.UsedFeatures.HasFlag(MarkdownFeatures.DefinitionLists),
            "Changing to a text source did not honor the configured dialect.");
        reader.Configuration = null;
        Check(
            reader.Document.ReadFeatures == MarkdownFeatures.GitHub
            && !reader.Document.UsedFeatures.HasFlag(MarkdownFeatures.DefinitionLists),
            "Removing configuration retained the previous text dialect.");
        reader.Document = MarkdownDocumentSnapshot.Parse("One\n: definition", MarkdownFeatures.GitHub | MarkdownFeatures.DefinitionLists);
        reader.Text = "Two\n: description";
        Check(
            reader.Document.ReadFeatures == MarkdownFeatures.GitHub && reader.Document.Blocks.Single().Kind == MarkdownBlockKind.Paragraph,
            "A supplied snapshot leaked its dialect into the next unconfigured document.");
    }

    private static async Task WaitFor(Func<bool> condition, Func<string> describe, TimeSpan? timeout = null)
    {
        var attempts = timeout is { } limit ? (int)Math.Ceiling(limit.TotalMilliseconds / 25) : 80;
        for (var i = 0; i < attempts; i++)
        {
            if (condition())
            {
                return;
            }

            await Task.Delay(25);
        }

        if (!condition())
        {
            throw new InvalidOperationException($"Unexpected state: '{describe()}'.");
        }
    }

    private static void Check([DoesNotReturnIf(false)] bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }
}
