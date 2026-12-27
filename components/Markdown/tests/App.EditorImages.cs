// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.Foundation;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

public partial class App
{
    private const string EditorPhoto = "![Photo](demo.jpg)\n\nCaption";

    private static FileStream OpenEditorPhoto() => File.OpenRead(Path.Combine(AppContext.BaseDirectory, "Assets", "Markdown", "RedSquirrel.jpg"));

    private async Task EditorImageCaret()
    {
        foreach (var mode in new[] { "type", "compose", "scroll" })
        {
            var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var requests = new List<MarkdownImageRequest>();
            var lookups = 0;
            var editor = new MarkdownEditor
            {
                Width = 380,
                Height = 195,
                Padding = new(0),
                Text = EditorPhoto + string.Concat(Enumerable.Repeat("\n\nMore text", 24)),
                Configuration = new()
                {
                    GetImageMetadata = _ =>
                    {
                        lookups++;
                        return new(new Size(10, 10));
                    },
                    ViewerImageLoading = new() { Timeout = TimeSpan.FromMilliseconds(20), OffscreenBitmapLimitInBytes = 0 },
                    OpenImageAsync = async (request, token) =>
                    {
                        requests.Add(request);
                        await gate.Task.WaitAsync(token);
                        return OpenEditorPhoto();
                    },
                },
            };
            var beforeEditor = new Button();
            this._window.Content = new StackPanel { Children = { beforeEditor, editor } };
            var session = editor.Session;
            double Y() => editor.Layout!.Caret(session.Document, session.Selection.Active).Y - editor.ScrollOffset;
            string State() => $"{mode}, caret {Y()}, offset {editor.ScrollOffset}, focus {editor.Input.FocusState}, requests {requests.Count}";
            await WaitFor(() => requests.Count == 1, () => "Missing editor photo request.");
            var image = requests[0].Image;
            var original = editor.Text;
            var caption = session.Document.Text.IndexOf("Caption", StringComparison.Ordinal);
            // Make focus enter the document and finish the caret reveal before scrolling away.
            Check(beforeEditor.Focus(FocusState.Keyboard), State());
            await WaitFor(() => Equals(FocusManager.GetFocusedElement(editor.XamlRoot), beforeEditor), State);
            var focused = false;
            editor.Input.GotFocus += (_, _) => focused = true;
            Check(editor.FocusDocument(), State());
            await WaitFor(() => focused && Equals(FocusManager.GetFocusedElement(editor.XamlRoot), editor.Input), State);
            session.Select(caption, caption + 3);
            var selection = session.Selection;
            if (mode == "compose")
            {
                session.BeginComposition();
                session.Compose("\u306B", false);
            }
            else
            {
                session.Replace("New", typing: true);
            }

            await WaitFor(() => editor.Layout?.Boxes[1].Part == session.Document.Parts[1] && Y() is > 0 and < 175, State);
            if (mode == "scroll")
            {
                editor.Reveal(session.Document.Parts[12].Start, alignToTop: true);
                await WaitFor(() => Y() < -200, State);
            }

            var before = Y();
            var text = editor.Text;
            var caret = session.Selection;
            gate.SetResult();
            await WaitFor(() => editor.LoadedImage(image) is not null && editor.Layout!.Boxes[0].Bounds.Height > 240, State);
            await WaitFor(() => Math.Abs(Y() - before) <= 2, State);
            Check(session.Selection == caret && editor.Text == text && lookups == 0
                  && requests is [{ DesiredPixelWidth: 0, DesiredPixelHeight: 0, IsPreload: false }], State());
            if (mode == "compose")
            {
                Check(session.IsComposing && text == original, "Loading a photo committed the composition.");
                session.Compose("\u65E5\u672C", true);
            }

            Check(editor.Text != original && editor.Undo() && editor.Text == original && session.Selection == selection,
                "Loading a photo changed undo or the replacement selection.");
        }
    }

    private async Task EditorImageResize()
    {
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var editor = new MarkdownEditor
        {
            Width = 380,
            Height = 510,
            Text = EditorPhoto,
            Configuration = new()
            {
                OpenImageAsync = async (_, token) =>
                {
                    await gate.Task.WaitAsync(token);
                    return OpenEditorPhoto();
                },
            },
        };
        this._window.Content = editor;
        var session = editor.Session;
        session.Select(1, 0);
        var selection = session.Selection;
        await WaitFor(() => editor.SelectedImageBounds() is { Width: 34 }, () => $"Pending bounds {editor.SelectedImageBounds()}");
        Check(editor.StartImageResize(), "Cannot start a drag on a pending image.");
        editor.PreviewImageResize(16, 0);
        gate.SetResult();
        await WaitFor(() => editor.SelectedImageBounds() is { Width: > 240 }, () => $"Loaded bounds {editor.SelectedImageBounds()}");
        editor.PreviewImageResize(20, 0);
        editor.EndImageResize(true);
        Check(editor.Text == EditorPhoto && session.Selection == selection && !editor.Undo(), "A stale drag edited the photo: " + editor.Text);
        Check(editor.StartImageResize(), "A fresh drag failed after the image loaded.");
        editor.PreviewImageResize(-16, 0);
        editor.EndImageResize(true);
        Check(editor.Text != EditorPhoto && editor.Undo() && editor.Text == EditorPhoto && session.Selection == selection,
            "A fresh resize did not undo in one operation.");
    }

    private async Task EditorImageMetadata()
    {
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var requests = new List<MarkdownImageRequest>();
        var editor = new MarkdownEditor
        {
            Width = 380,
            Height = 510,
            Text = EditorPhoto,
            UseImageMetadataForLayout = true,
            Configuration = new()
            {
                GetImageMetadata = _ => new(new Size(1280, 1070)),
                OpenImageAsync = async (request, token) =>
                {
                    requests.Add(request);
                    await gate.Task.WaitAsync(token);
                    return OpenEditorPhoto();
                },
            },
        };
        this._window.Content = editor;
        editor.Session.Select(0, 1);
        string State() => $"Bounds {editor.SelectedImageBounds()}, requests {requests.Count}, text {editor.Text}";
        await WaitFor(() => requests.Count == 1 && editor.SelectedImageBounds() is { Width: > 240 }, State);
        var image = requests[0].Image;
        var reserved = editor.SelectedImageBounds()!.Value;
        Check(editor.Layout!.ShowImagePlaceholder!(image, new Size(reserved.Width, reserved.Height))
              && ReaderPeer(editor).Nodes.Any(node => node.GetName() == "Photo" && node.GetItemStatus() == "Loading image")
              && !Visuals<MarkdownImageFallback>(editor).Any(), State());
        Check(editor.StartImageResize(), State());
        editor.PreviewImageResize(-16, 0);
        gate.SetResult();
        await WaitFor(() => editor.LoadedImage(image) is not null && editor.ImageItemStatus(image) == "", State);
        await Task.Delay(100);
        Check(editor.SelectedImageBounds() == reserved && editor.Text == EditorPhoto
              && requests is [{ DesiredPixelWidth: 0, DesiredPixelHeight: 0, IsPreload: false }]
              && editor.LoadedImage(image)!.SizeInPixels.Width == 1280, State());
        editor.EndImageResize(true);
        Check(editor.Text != EditorPhoto && editor.Undo() && editor.Text == EditorPhoto,
            "An unchanged photo size canceled a valid drag.");
    }

    private async Task EditorImageRetry()
    {
        var requests = 0;
        var editor = new MarkdownEditor
        {
            Width = 380,
            Height = 300,
            Text = EditorPhoto,
            Configuration = new()
            {
                OpenImageAsync = (_, _) => ++requests == 1
                    ? throw new IOException("Temporary failure")
                    : Task.FromResult<Stream?>(OpenEditorPhoto()),
            },
        };
        this._window.Content = editor;
        await WaitFor(() => Visuals<MarkdownImageFallback>(editor).Any(f => f.ActualWidth > 0),
            () => "The editor did not show a failure.");
        Check(!editor.ImageRetryButtons.Any(), "An overlay button can intercept selection or resizing.");
        var image = editor.Layout!.Boxes[0].Pictures.Single().Image;
        Check(editor.ImageItemStatus(image) == "Image unavailable", "Missing accessible error.");
        var menu = editor.ContextMenuAt(new Point(editor.Layout.Boxes[0].Origin.X + 4, editor.Layout.Boxes[0].Origin.Y + 4))!;
        var commands = menu.Items.OfType<MenuFlyoutItem>().ToDictionary(AutomationProperties.GetAutomationId);
        Check(commands.ContainsKey("ImageProperties") && commands.ContainsKey("ResetImageSize"), "Lost editor image commands.");
        var retry = commands["RecoveryRetry"];
        editor.Session.Select(0, 0);
        Invoke(retry);
        Check(editor.IsImageUnavailable(image), "A stale menu retried a different selection.");
        editor.Session.Select(0, 1);
        var selection = editor.Session.Selection;
        Invoke(retry);
        await WaitFor(() => editor.LoadedImage(image) is not null && !Visuals<MarkdownImageFallback>(editor).Any(),
            () => $"Retry did not load the photo, requests {requests}.");
        Check(requests == 2 && editor.Session.Selection == selection && editor.Text == EditorPhoto && !editor.Undo(),
            "Retry edited the document or changed the selection.");
    }

    private async Task GalleryEditorImageLoading()
    {
        var sample = Samples.MarkdownImageLoadingExample.ForEditor();
        sample.Width = 800;
        var scenario = (ComboBox)sample.FindName("Scenario");
        var toggle = (ToggleSwitch)sample.FindName("ShowMarkdown");
        var reserve = (ToggleSwitch)sample.FindName("ReserveSpace");
        var fail = (ToggleSwitch)sample.FindName("FailFirst");
        ((ComboBox)sample.FindName("Delay")).SelectedIndex = 0;
        this._window.Content = new StackPanel { Children = { sample, sample.TakeSampleControls() } };
        await WaitFor(() => sample.IsLoaded && sample.FindName("PhotoRequests") is TextBlock { Text: "1 request" },
            () => "The sample did not request the photo.");
        var workspace = (Grid)sample.FindName("PhotoWorkspace");
        var requests = (TextBlock)sample.FindName("PhotoRequests");
        var instructions = (TextBlock)sample.FindName("Instructions");
        var retryHint = (TextBlock)sample.FindName("PhotoRetryHint");
        var sourcePane = (StackPanel)sample.FindName("SourcePane");
        var source = (TextBlock)sample.FindName("PhotoSource");
        var editor = (MarkdownEditor)sample.FindName("Editor");
        var viewer = (MarkdownViewer)sample.FindName("Viewer");
        var image = editor.Layout!.Boxes[0].Pictures.Single().Image;
        string State() => $"{requests.Text}, {editor.ImageItemStatus(image)}, offset {editor.ScrollOffset}, "
                          + $"source {sourcePane.ActualWidth} at column {Grid.GetColumn(sourcePane)}: {source.Text}";
        Check(scenario.Visibility == Visibility.Collapsed && instructions.Visibility == Visibility.Collapsed
              && workspace.Visibility == Visibility.Visible && viewer.Visibility == Visibility.Collapsed
              && sourcePane.Visibility == Visibility.Collapsed && retryHint.Visibility == Visibility.Collapsed
              && editor.BorderThickness.Bottom > 0 && !editor.IsReadOnly && !editor.UseImageMetadataForLayout
              && editor.LoadedImage(image) is null, State());
        toggle.IsOn = true;
        await WaitFor(() => source.IsTextSelectionEnabled && source.ActualWidth > 0 && Grid.GetColumn(sourcePane) == 1
                            && source.Text == editor.Text, State);
        editor.FocusDocument();
        editor.SetCaretFromSourceOffset(editor.Text.Length);
        const string extra = " It came back for another one.";
        editor.Session.Replace(extra, typing: true);
        var text = editor.Text;
        Check(text.EndsWith(extra, StringComparison.Ordinal), text);
        await WaitFor(() => editor.LoadedImage(image) is not null && editor.ScrollOffset > 0 && source.Text == text, State);
        sample.Width = 430;
        await WaitFor(() => Grid.GetRow(sourcePane) == 1 && sourcePane.ActualWidth == editor.ActualWidth, State);
        toggle.IsOn = false;
        Check(sourcePane.Visibility == Visibility.Collapsed && requests.Text == "1 request" && editor.Text == text, State());
        reserve.IsOn = true;
        await WaitFor(() => editor.UseImageMetadataForLayout && editor.LoadedImage(image) is null
                            && editor.Layout?.Boxes[0].Bounds.Height > 240, State);
        Check(editor.Text == text, "Changing image settings discarded editor text.");
        fail.IsOn = true;
        editor.SetCaretFromSourceOffset(0);
        await WaitFor(() => editor.IsImageUnavailable(image) && retryHint.Visibility == Visibility.Visible, State);
        var box = editor.Layout!.Boxes[0];
        var menu = editor.ContextMenuAt(new Point(box.Origin.X + 4, box.Origin.Y + 4))!;
        Invoke(menu.Items.OfType<MenuFlyoutItem>().Single(item => AutomationProperties.GetAutomationId(item) == "RecoveryRetry"));
        await WaitFor(() => editor.LoadedImage(image) is not null && requests.Text == "2 requests", State);
        Check(retryHint.Visibility == Visibility.Collapsed && editor.Text == text, State());
        toggle.IsOn = true;
        Check(sourcePane.Visibility == Visibility.Visible && source.Text == text, State());

        var shared = new Samples.MarkdownImageLoadingExample();
        var selector = (ComboBox)shared.FindName("Scenario");
        var showSource = (ToggleSwitch)shared.FindName("ShowMarkdown");
        var postcards = (MarkdownViewer)shared.FindName("Viewer");
        this._window.Content = new StackPanel { Children = { shared, shared.TakeSampleControls() } };
        await WaitFor(() => shared.IsLoaded && selector.Visibility == Visibility.Visible
                            && postcards.GetImageLoadStates().Count > 0, () => "Missing viewer scenarios.");
        selector.SelectedIndex = 7;
        var panes = (Grid)shared.FindName("PhotoWorkspace");
        Check(panes.Visibility == Visibility.Visible && showSource.Visibility == Visibility.Visible
              && postcards.Visibility == Visibility.Collapsed, "The viewer sample did not switch to editing.");
        selector.SelectedIndex = 0;
        await WaitFor(() => postcards.Visibility == Visibility.Visible && panes.Visibility == Visibility.Collapsed
                            && showSource.Visibility == Visibility.Collapsed && postcards.GetImageLoadStates().Count > 0,
            () => "Editor settings remained visible in the viewer sample.");
    }
}
