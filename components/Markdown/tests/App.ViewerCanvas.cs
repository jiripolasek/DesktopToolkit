// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Windows.Foundation;
using Windows.System;

namespace JPSoftworks.DesktopToolkit.Controls.MarkdownControlTests;

public partial class App
{
    private static MarkdownEditor ReaderCanvas(MarkdownViewer viewer)
    {
        return Visuals<MarkdownEditor>(viewer).Single(surface => surface.IsViewerSurface);
    }

    private static MarkdownCanvasLayout.Picture[] ReaderPictures(MarkdownEditor reader)
    {
        return reader.Layout?.Boxes.SelectMany(b => b.Pictures).ToArray() ?? [];
    }

    private static MarkdownCanvasAutomationPeer ReaderPeer(MarkdownEditor reader)
    {
        return (MarkdownCanvasAutomationPeer)FrameworkElementAutomationPeer.CreatePeerForElement(reader)!;
    }

    private static async Task<MarkdownEditor> WaitForReader(MarkdownViewer viewer)
    {
        await WaitFor(
            () => viewer.IsLoaded
                  && Visuals<MarkdownEditor>(viewer).Any(surface =>
                      surface.IsViewerSurface
                      && surface.Document == viewer.Document
                      && surface.Layout?.Boxes.FirstOrDefault()?.Part == surface.Session.Document.Parts[0]),
            () => "The viewer did not draw the current document on its canvas.");
        return ReaderCanvas(viewer);
    }

    private async Task MarkdownSurfacesUnload(bool livePreview)
    {
        var (editor, viewer) = await LoadAndRemove();
        for (var attempt = 0; attempt < 8 && (editor.IsAlive || viewer.IsAlive); attempt++)
        {
            // Let the dispatcher close unloaded canvases and process finalizer releases.
            await Task.Delay(50);
            await Task.Run(() =>
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
                GC.Collect();
            });
        }

        Check(!editor.IsAlive && !viewer.IsAlive, $"Survived unload: editor={editor.IsAlive}, viewer={viewer.IsAlive}.");

        async Task<(WeakReference Editor, WeakReference Viewer)> LoadAndRemove()
        {
            var input = new MarkdownEditor { Text = "# Heading", Height = 120 };
            var output = new MarkdownViewer { Height = 120 };
            var panel = new StackPanel { Children = { input } };
            if (livePreview)
            {
                var preview = new Expander { IsExpanded = true, Content = output };
                Samples.MarkdownSamplePreview.Connect(input, preview, output);
                panel.Children.Add(preview);
            }
            else
            {
                output.Document = input.Document;
                panel.Children.Add(output);
            }

            this._window.Content = panel;
            await WaitForReader(output);
            await WaitFor(() => input.Layout is not null, () => "The editor did not draw.");
            if (livePreview)
            {
                this._window.Content = null;
                await WaitFor(() => !input.IsLoaded, () => "The editor did not unload.");
                this._window.Content = panel;
                await WaitFor(() => input.IsLoaded, () => "The editor did not reload.");
                input.Text = "# Edited";
                await WaitFor(() => output.Document == input.Document, () => "Live preview stopped updating after reload.");
                input.Text = "# Pending";
            }

            this._window.Content = null;
            return (new(input), new(output));
        }
    }

    private async Task ViewerAndEditorShareCanvasLayout()
    {
        const string body = "# Field notes\n\nRead the **bold** and [linked](https://example.org) words across a line that wraps.\n\n"
                            + "- A list item that wraps.\n\n> [!TIP]\n> A quote.\n\n| Header | Count |\n| --- | ---: |\n| Rain | 4 |";
        var editor = new MarkdownEditor { Text = body, Width = 318, Height = 190 };
        var viewer = new MarkdownViewer { Document = editor.Document, Width = 318, Height = 190 };
        this._window.Content = new StackPanel { Children = { editor, viewer } };
        var reader = await WaitForReader(viewer);
        await WaitFor(
            () => editor.Layout?.Boxes.Count == reader.Layout!.Boxes.Count && editor.Layout is not null,
            () => "The editor never drew the comparison document.");

        var viewerHeading = reader.Layout!.Boxes[0].Bounds;
        var editorGutter = editor.Layout!.Boxes[0].Bounds.Left - viewerHeading.Left;
        Check(
            viewer.Padding == new Thickness(16)
            && viewerHeading.Left == viewer.Padding.Left
            && viewer.ActualWidth - viewerHeading.Right == viewer.Padding.Right
            && editorGutter == MarkdownCanvasLayout.GripSize,
            $"At equal control widths the viewer heading was {viewerHeading} and the editor heading was {editor.Layout.Boxes[0].Bounds}.");

        bool SameDocumentBounds(Rect a, Rect b)
        {
            return a.X - editorGutter == b.X && a.Y == b.Y && a.Width == b.Width && a.Height == b.Height;
        }

        async Task CompareAtEditorWidth(double width)
        {
            editor.Width = width;
            viewer.Width = width - editorGutter;
            var contentWidth = viewer.Width - viewer.Padding.Left - viewer.Padding.Right;
            await WaitFor(
                () => editor.Layout!.Boxes[0].Bounds.Width == contentWidth && reader.Layout!.Boxes[0].Bounds.Width == contentWidth,
                () => $"The two text columns did not reflow to {contentWidth} DIPs.");
            Compare();
        }

        void Compare()
        {
            var left = editor.Layout!.Boxes;
            var right = reader.Layout!.Boxes;
            Check(left.Count == right.Count, $"Block count differs: editor {left.Count}, viewer {right.Count}.");
            foreach (var (a, b) in left.Zip(right))
            {
                var lines = a.Layout.GetLineMetrics().Select(l => l.CharacterCount);
                var otherLines = b.Layout.GetLineMetrics().Select(l => l.CharacterCount);
                Check(
                    a.Part.Text == b.Part.Text
                    && SameDocumentBounds(a.Bounds, b.Bounds)
                    && a.Origin.X - editorGutter == b.Origin.X
                    && a.Origin.Y == b.Origin.Y
                    && lines.SequenceEqual(otherLines),
                    $"Layout of '{a.Part.Text}': editor {a.Bounds} at {a.Origin}, viewer {b.Bounds} at {b.Origin}.");
            }

            Check(
                left[0].Layout.GetFontSize(0) == right[0].Layout.GetFontSize(0)
                && !Visuals<RichTextBlock>(viewer).Any()
                && !Visuals<RichEditBox>(viewer).Any(), "Unexpected rich-text surface or heading metrics.");
        }

        await CompareAtEditorWidth(318);
        await CompareAtEditorWidth(214);
        var settings = new MarkdownConfiguration
        {
            EditorCodeBlockHeader = MarkdownCodeBlockHeaderOptions.Language,
            ViewerCodeBlockHeader = MarkdownCodeBlockHeaderOptions.Language,
            Theme = new ResourceDictionary
            {
                ["Heading1Scale"] = 1.3d,
                ["Heading1FontWeight"] = Microsoft.UI.Text.FontWeights.Medium,
                ["Heading1SpacingAfter"] = 2d,
                ["HeadingSpacingAfter"] = 4d,
                ["List1BulletSymbol"] = "\u25C6",
                ["ListBulletIndent"] = 3d,
                ["ListBulletSpacing"] = 6d,
                ["BoldFontWeight"] = Microsoft.UI.Text.FontWeights.Bold,
                ["TableCellPadding"] = new Thickness(13, 5, 9, 3),
                ["InlineCodePadding"] = new Thickness(4, 2, 5, 3),
                ["InlineCodeBorderThickness"] = 1d,
                ["InlineCodeFontSize"] = 18d,
                ["CodePadding"] = new Thickness(11, 6, 9, 8),
                ["BodyLineHeight"] = 1.7d
            },
        };
        editor.Height = viewer.Height = 365;
        editor.Configuration = viewer.Configuration = settings;
        editor.Text = body + "\n\nUse `value` here.\n\n~~~cs\nreturn 1;\n~~~";
        viewer.Document = editor.Document;
        viewer.ViewportRenderingThreshold = 1;
        await WaitForReader(viewer);
        await WaitFor(
            () => editor.Layout?.Boxes.LastOrDefault()?.Part.Kind == CanvasParagraphKind.Code,
            () => "The editor did not lay out the code block.");
        Compare();
        Check(
            editor.Layout!.Metrics.CellPadding == reader.Layout!.Metrics.CellPadding
            && editor.Layout.Boxes[^2].InlineCode is [var code]
            && reader.Layout.Boxes[^2].InlineCode is [var viewerCode] && code == viewerCode
            && editor.Layout.Boxes[^2].Layout.GetFontSize(4) == 18
            && editor.Layout.Boxes[0].Layout.GetFontWeight(0).Weight == Microsoft.UI.Text.FontWeights.Medium.Weight
            && reader.Layout.Boxes[0].Layout.GetFontWeight(0).Weight == Microsoft.UI.Text.FontWeights.Medium.Weight
            && editor.Layout.Boxes[2].Marker.Symbol == "\u25C6" && reader.Layout.Boxes[2].Marker.Symbol == "\u25C6"
            && editor.Layout.Boxes[1].Layout.GetFontWeight(9).Weight == Microsoft.UI.Text.FontWeights.Bold.Weight
            && reader.Layout.Boxes[1].Layout.GetFontWeight(9).Weight == Microsoft.UI.Text.FontWeights.Bold.Weight
            && SameDocumentBounds(editor.Layout.CodeHeaders.Single().Bounds, reader.Layout.CodeHeaders.Single().Bounds),
            "The shared theme or code header geometry diverged.");
        var peer = FrameworkElementAutomationPeer.CreatePeerForElement(reader);
        Check(
            peer.GetAutomationControlType() == AutomationControlType.Document && reader.IsReadOnly,
            "The viewer was exposed as an editable document.");
        viewer.Height = double.NaN;
        viewer.Text = "One line";
        await WaitForReader(viewer);
        await WaitFor(() => viewer.ActualHeight > 15 && viewer.ActualHeight < 110, () => $"Short viewer height {viewer.ActualHeight}.");
        var oneLine = viewer.ActualHeight;
        viewer.Text = body;
        await WaitFor(() => viewer.ActualHeight > oneLine * 2, () => "Auto height did not follow new document content.");
        viewer.Height = editor.Height;
        var containers = new MarkdownConfiguration
        {
            BlockExtensions
                = new MarkdownBlockExtension[] { new("aside", MarkdownBlockSyntax.Container(":::aside", ":::"), _ => null) },
        };
        editor.Configuration = viewer.Configuration = containers;
        editor.Text = ":::aside A caption long enough to wrap across two lines\nChild text.\n:::";
        viewer.Document = editor.Document;
        await WaitForReader(viewer);
        await WaitFor(
            () => editor.Layout?.ContainerCaptions.Count == 1 && reader.Layout?.ContainerCaptions.Count == 1,
            () => "A custom container with no host visual lost its caption.");
        var editable = editor.Layout!.ContainerCaptions[0].Caption;
        var readable = reader.Layout!.ContainerCaptions[0].Caption;
        Check(
            SameDocumentBounds(editable.Bounds, readable.Bounds)
            && editable.Part.Text == readable.Part.Text
            && editable.Layout.GetLineMetrics().Length > 1
            && ReaderPeer(reader).GetChildren().Any(p => p.GetName() == readable.Part.Text),
            "The fallback caption geometry or accessible label diverged.");
        Compare();
        await this.ReaderKeepsPositionWhenAnImageLoads();
    }

    private async Task ViewerIsolatesImplicitEditorStyle()
    {
        var styles = new ResourceDictionary { Source = new("ms-appx:///Fixtures/ImplicitMarkdownStyles.xaml") };
        this.Resources.MergedDictionaries.Add(styles);
        try
        {
            var editor = new MarkdownEditor { Text = "A styled editor.", Height = 90 };
            var viewer = new MarkdownViewer
            {
                Text = "Here is a **short** reply.", Padding = new(0), HorizontalAlignment = HorizontalAlignment.Left,
            };
            this._window.Content = new StackPanel { Width = 400, Children = { editor, viewer } };
            await WaitFor(
                () => editor.IsLoaded && Visuals<MarkdownEditor>(viewer).Any(surface => surface.IsViewerSurface),
                () => "The application did not load both controls.");
            var reader = ReaderCanvas(viewer);
            Check(
                editor.IsCompact
                && editor.Padding == new Thickness(12)
                && editor.BorderThickness == new Thickness(3)
                && editor.CornerRadius == new CornerRadius(8)
                && editor.BorderBrush is not null, "The application style did not reach the standalone editor.");

            bool FitsReply()
            {
                if (reader.Layout?.Boxes.FirstOrDefault() is not { Part.Text: "Here is a short reply." } box)
                {
                    return false;
                }

                var origin = reader.ViewportElement.TransformToVisual(viewer).TransformPoint(new(box.Origin.X, box.Origin.Y));
                var width = Math.Ceiling(viewer.Padding.Left + box.Layout.LayoutBounds.Width + viewer.Padding.Right);
                return box.Layout.GetLineMetrics().Length == 1
                       && Math.Abs(viewer.ActualWidth - width) <= 1
                       && Math.Abs(origin.X - viewer.Padding.Left) < 1
                       && Math.Abs(origin.Y - viewer.Padding.Top) < 1;
            }

            await WaitFor(
                FitsReply,
                () => $"Reply layout has inner padding {reader.Padding.Left}, border {reader.BorderThickness.Left}, "
                      + $"compact {reader.IsCompact}, lines {reader.Layout?.Boxes.FirstOrDefault()?.Layout.GetLineMetrics().Length}.");
            Check(
                !reader.IsCompact
                && reader.Padding == default
                && reader.BorderThickness == default
                && reader.CornerRadius == default
                && reader.BorderBrush != editor.BorderBrush, "The viewer picked up editor chrome or compact spacing.");
            viewer.ClearValue(Control.PaddingProperty);
            await WaitFor(
                () => viewer.Padding == new Thickness(5, 3, 7, 9) && FitsReply(),
                () => "The viewer did not honor its own implicit padding and intrinsic width.");
        }
        finally
        {
            this._window.Content = null;
            this.Resources.MergedDictionaries.Remove(styles);
        }
    }

    private async Task ViewerSizesToContent()
    {
        var viewer = new MarkdownViewer
        {
            Text = "Yes.", Padding = new(0), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
        };
        var host = new Grid { Width = 480, Children = { viewer } };
        this._window.Content = host;
        var reader = await WaitForReader(viewer);

        bool Fits()
        {
            if (reader.Layout?.Boxes is not { Count: > 0 } boxes)
            {
                return false;
            }

            var lineWidth = boxes.Max(box => box.Layout.LayoutBounds.Width);
            return Math.Abs(viewer.ActualWidth - Math.Ceiling(lineWidth + viewer.Padding.Left + viewer.Padding.Right)) <= 1;
        }

        await WaitFor(() => Fits() && viewer.ActualWidth is > 5 and < 70, () => $"Short reply has width {viewer.ActualWidth}.");
        Check(reader.Layout!.Boxes[0].Origin == default, "Zero padding reserved space around the viewer text.");
        var shortWidth = viewer.ActualWidth;
        viewer.Text = "OK.\n\nHere are the **updated** field notes.";
        await WaitForReader(viewer);
        await WaitFor(
            () => Fits() && viewer.ActualWidth > shortWidth * 3 && viewer.ActualWidth < host.Width - 40,
            () => $"Replacing a short reply did not grow it to its widest line ({viewer.ActualWidth}).");
        var textWidth = viewer.ActualWidth;
        viewer.Padding = new(7.5, 5, 12.5, 9);
        await WaitFor(
            () => Fits() && Math.Abs(viewer.ActualWidth - textWidth - 20) <= 1 && reader.Layout?.Boxes[0].Origin is { X: 7.5f, Y: 5f },
            () => "Changing asymmetric padding did not move the text and resize the viewer.");
        Check(
            Math.Abs(viewer.ActualHeight - reader.Layout!.Boxes[^1].Bounds.Bottom - 9) <= 1, "The bottom padding was counted incorrectly.");

        host.Width = 125;
        await WaitFor(
            () => viewer.ActualWidth <= 125 && reader.Layout?.Boxes[^1].Layout.GetLineMetrics().Length > 1,
            () => "The reply did not wrap to the narrower host.");
        var wrappedHeight = viewer.ActualHeight;
        host.Width = 480;
        await WaitFor(
            () => Fits() && Math.Abs(viewer.ActualWidth - textWidth - 20) <= 1 && viewer.ActualHeight < wrappedHeight,
            () => "Widening the parent left the viewer wrapped at its old width.");

        viewer.Padding = new(0);
        viewer.HorizontalAlignment = HorizontalAlignment.Stretch;
        viewer.MaxContentWidth = 160;
        await WaitFor(
            () => viewer.ActualWidth == 480 && reader.Layout?.Boxes[0].Bounds is { X: 160, Width: 160 },
            () => "The stretched viewer did not center its limited text column.");
        viewer.Text = "Yes.";
        host.Children.Remove(viewer);
        this._window.Content = new StackPanel { Orientation = Orientation.Horizontal, Children = { viewer } };
        reader = await WaitForReader(viewer);
        await WaitFor(
            () => viewer.ActualWidth > 5 && Math.Abs(viewer.ActualWidth - shortWidth) <= 1,
            () => $"An unconstrained horizontal stack gave the short reply {viewer.ActualWidth} DIPs.");

        viewer.Text = "";
        await WaitForReader(viewer);
        await WaitFor(() => viewer.ActualWidth <= 1, () => "Clearing all text left the old bubble width.");
        viewer.Text = "Yes.";
        await WaitFor(() => Math.Abs(viewer.ActualWidth - shortWidth) <= 1, () => "The empty viewer did not grow again.");

        await this.ViewerMeasuresImagesAtTheOfferedWidth();
        await this.ViewerUsesParentScrollingAtUnboundedHeight();
        await this.ViewerNavigatesWithinAPartlyVisibleReply();
        await this.ReaderKeepsPositionWhenAnImageLoads(useParentScroll: true);
    }

    private async Task ViewerMeasuresImagesAtTheOfferedWidth()
    {
        var viewer = new MarkdownViewer
        {
            Padding = new(0),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            Text = "<img src='ms-appx:///Assets/StoreLogo.png' width='50%'>",
        };
        var host = new Grid { Width = 320, Children = { viewer } };
        this._window.Content = host;
        var reader = await WaitForReader(viewer);
        await WaitFor(
            () => viewer.ActualWidth == 320 && ReaderPictures(reader) is [{ Size.Width: 160 }],
            () => "A percentage image shrank its own containing column.");
        host.Width = 240;
        await WaitFor(
            () => viewer.ActualWidth == 240 && ReaderPictures(reader) is [{ Size.Width: 120 }],
            () => "The image width did not follow its resized column.");

        var pending = new TaskCompletionSource<Stream?>(TaskCreationOptions.RunContinuationsAsynchronously);
        viewer.Configuration = new()
        {
            OpenImageAsync = (_, _) => pending.Task, MeasureImage = image => image.IntrinsicSize.HasValue ? new(100, 40) : new(24, 16),
        };
        viewer.Text = "![Icon](image.png)";
        await WaitForReader(viewer);
        await WaitFor(() => viewer.ActualWidth == 24, () => "The viewer did not fit the placeholder image width.");
        pending.SetResult(File.OpenRead(Path.Combine(AppContext.BaseDirectory, "Assets", "StoreLogo.png")));
        await WaitFor(
            () => viewer.ActualWidth == 100 && ReaderPictures(reader) is [{ Size.Width: 100 }],
            () => $"Loading the image did not update its intrinsic width ({viewer.ActualWidth}).");
    }

    private async Task ViewerUsesParentScrollingAtUnboundedHeight()
    {
        var source = "```text\nfirst line\nsecond line\n```\n\n| Name | Count |\n| --- | ---: |\n"
                     + string.Concat(Enumerable.Repeat("| Sample | 42 |\n", 40))
                     + "\n"
                     + string.Concat(Enumerable.Repeat("A paragraph.\n\n", 800))
                     + "## End of reply";
        var viewer = new MarkdownViewer { Text = source };
        var messages = new StackPanel
        {
            Children = { new TextBlock { Text = "Conversation" }, viewer, new TextBlock { Text = "Next reply" } },
        };
        var pageScroll = new ScrollViewer
        {
            Width = 480, Height = 260, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = messages,
        };
        this._window.Content = pageScroll;
        var reader = await WaitForReader(viewer);
        var scroll = ViewerScroll(viewer);
        await WaitFor(
            () => viewer.ActualHeight > 16_384
                  && Math.Abs(viewer.ActualHeight - reader.ViewerContentSize.Height) <= 1
                  && pageScroll.ScrollableHeight > viewer.ActualHeight / 2
                  && reader.ViewportElement.ActualHeight <= pageScroll.ViewportHeight + 1
                  && scroll.VerticalScrollMode == ScrollMode.Disabled
                  && scroll.ComputedVerticalScrollBarVisibility == Visibility.Collapsed,
            () =>
                $"The {reader.ViewerContentSize.Height}-DIP reply occupied {viewer.ActualHeight} DIPs with {pageScroll.ScrollableHeight} DIPs of page scrolling.");

        var middle = viewer.ActualHeight / 2;
        pageScroll.ChangeView(null, middle, null, true);
        await WaitFor(
            () => Math.Abs(pageScroll.VerticalOffset - middle) <= 1
                  && reader.ScrollOffset > 0
                  && Math.Abs(reader.TransformToVisual(viewer).TransformPoint(default).Y - reader.ScrollOffset) <= 1
                  && reader.Layout!.Covers(reader.ScrollOffset, reader.ViewportElement.ActualHeight),
            () => $"Scrolling the page to {pageScroll.VerticalOffset} left the reader at {reader.ScrollOffset}.");

        pageScroll.ZoomMode = ZoomMode.Enabled;
        pageScroll.ChangeView(null, middle / 4, .25f, true);
        await WaitFor(
            () => pageScroll.ZoomFactor == .25f && reader.ViewportElement.ActualHeight >= 4 * pageScroll.ViewportHeight - 1,
            () => $"The zoomed page used a {reader.ViewportElement.ActualHeight}-DIP drawing surface.");
        pageScroll.ChangeView(null, middle, 1, true);
        await WaitFor(() => pageScroll.ZoomFactor == 1, () => "The page did not return to its original zoom.");

        messages.Margin = new Thickness(0, 320, 0, 0);
        pageScroll.BringIntoViewOnFocusChange = false;
        var heading = viewer.Document.Outline.Single();
        Check(viewer.ScrollToHeading(heading), "Heading navigation did not find the end of the reply.");
        await WaitFor(
            () => pageScroll.VerticalOffset > viewer.ActualHeight / 2
                  && reader.Layout?.Boxes[^1] is { } last
                  && reader.ViewportElement.TransformToVisual(pageScroll).TransformPoint(new(0, last.Bounds.Top - reader.ScrollOffset)).Y
                      is >= 0 and < 260, () => $"The page did not reveal the final heading at offset {pageScroll.VerticalOffset}.");
        pageScroll.BringIntoViewOnFocusChange = true;
        messages.Margin = default;

        var footer = new Border { Height = 460 };
        messages.Children.Add(footer);
        await WaitFor(() => pageScroll.ScrollableHeight > viewer.ActualHeight, () => "The page did not lay out the footer.");
        pageScroll.ChangeView(null, pageScroll.ScrollableHeight, null, true);
        await WaitFor(
            () => pageScroll.VerticalOffset > viewer.ActualHeight && reader.ViewportElement.ActualHeight <= pageScroll.ViewportHeight + 1,
            () => "The reply did not scroll fully offscreen with a viewport-sized drawing surface.");
        Check(viewer.ScrollToAnchor(new(heading.SourceStart, 0, false)), "The viewer rejected a valid source anchor.");
        await WaitFor(
            () => reader.Layout?.Boxes[^1] is { } last
                  && reader.ViewportElement.TransformToVisual(pageScroll).TransformPoint(new(0, last.Bounds.Top - reader.ScrollOffset)).Y
                      is >= 0 and < 260, () => "Restoring an anchor did not reveal the final heading from offscreen.");
        messages.Children.Remove(footer);

        viewer.MaxHeight = 120;
        await WaitFor(
            () => viewer.ActualHeight == 120
                  && pageScroll.ScrollableHeight == 0
                  && scroll.ScrollableHeight > 120
                  && scroll.ComputedVerticalScrollBarVisibility == Visibility.Visible,
            () => "The host's smaller height limit did not restore scrolling inside the viewer.");
        scroll.ChangeView(null, 500, null, true);
        await WaitFor(() => Math.Abs(scroll.VerticalOffset - 500) <= 1, () => "The bounded reply did not scroll inside the viewer.");

        viewer.ClearValue(FrameworkElement.MaxHeightProperty);
        await WaitFor(
            () => viewer.ActualHeight > 16_384
                  && pageScroll.ScrollableHeight > 16_384
                  && scroll.ComputedVerticalScrollBarVisibility == Visibility.Collapsed,
            () => "Clearing the host's height limit did not return scrolling to the page.");

        pageScroll.VerticalScrollBarVisibility = ScrollBarVisibility.Hidden;
        pageScroll.VerticalScrollMode = ScrollMode.Disabled;
        await WaitFor(
            () => viewer.ActualHeight == 260 && scroll.ComputedVerticalScrollBarVisibility == Visibility.Visible,
            () => "Disabling scrolling on the page did not restore scrolling inside the reply.");
        pageScroll.VerticalScrollMode = ScrollMode.Enabled;
        await WaitFor(
            () => viewer.ActualHeight > 16_384
                  && reader.ViewportElement.ActualHeight <= pageScroll.ViewportHeight + 1
                  && scroll.ComputedVerticalScrollBarVisibility == Visibility.Collapsed,
            () => "Enabling scrolling on the page did not return scrolling to it.");

        messages.Height = 140;
        await WaitFor(
            () => viewer.ActualHeight == 140 && scroll.ComputedVerticalScrollBarVisibility == Visibility.Visible,
            () => $"A new height limit on the stack left the reply {viewer.ActualHeight} DIPs tall.");
        messages.ClearValue(FrameworkElement.HeightProperty);
        await WaitFor(
            () => viewer.ActualHeight > 16_384 && scroll.ComputedVerticalScrollBarVisibility == Visibility.Collapsed,
            () => "Clearing the stack's height limit did not return scrolling to the page.");

        messages.Children.Remove(viewer);
        var scrollViewContent = new StackPanel { Children = { viewer } };
        var scrollView = new ScrollView { Width = 480, Height = 260, Content = scrollViewContent };
        this._window.Content = scrollView;
        await WaitFor(
            () => viewer.ActualHeight > 16_384
                  && scrollView.ScrollableHeight > 16_384
                  && ViewerScroll(viewer).ComputedVerticalScrollBarVisibility == Visibility.Collapsed,
            () => $"A ScrollView provided {scrollView.ScrollableHeight} DIPs of page scrolling.");

        scrollViewContent.Children.Remove(viewer);
        var unbounded = new ScrollViewer { Content = viewer };
        this._window.Content = new StackPanel { Children = { unbounded } };
        await WaitFor(
            () => viewer.XamlRoot is { } root
                  && Math.Abs(viewer.ActualHeight - root.Size.Height) <= 1
                  && ViewerScroll(viewer).ComputedVerticalScrollBarVisibility == Visibility.Visible,
            () => $"A reply inside an unbounded page scroller was {viewer.ActualHeight} DIPs tall.");

        unbounded.Content = null;
        var fixedStack = new StackPanel { Children = { viewer } };
        var fixedRow = new Grid { Children = { fixedStack } };
        var row = new RowDefinition { Height = GridLength.Auto };
        fixedRow.RowDefinitions.Add(row);
        var fixedPage = new ScrollViewer { Width = 480, Height = 260, Content = fixedRow };
        this._window.Content = fixedPage;
        await WaitFor(() => viewer.IsLoaded && viewer.ActualHeight > 16_384, () => "The auto row did not pass scrolling to the page.");
        row.Height = new GridLength(140);
        await WaitFor(
            () => viewer.ActualHeight == 140 && ViewerScroll(viewer).ComputedVerticalScrollBarVisibility == Visibility.Visible,
            () =>
                $"The reply was {viewer.ActualHeight} DIPs tall in a stack measured at {LayoutInformation.GetAvailableSize(fixedStack).Height} DIPs.");
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(ControlTemplate))]
    [WinRT.DynamicWindowsRuntimeCast(typeof(Canvas))]
    private async Task ViewerNavigatesWithinAPartlyVisibleReply()
    {
        const double inset = 24;
        var viewer = new MarkdownViewer
        {
            Template = (ControlTemplate)this.Resources["InsetViewerTemplate"],
            Padding = new(16, 0, 16, 16),
            Text = string.Join("\n\n", Enumerable.Range(1, 45).Select(index => $"Line {index}")),
        };
        var page = new ScrollViewer
        {
            Width = 480, Height = 260, Content = new StackPanel { Children = { new Border { Height = 190 }, viewer } },
        };
        this._window.Content = page;
        var reader = await WaitForReader(viewer);
        await WaitFor(
            () => Math.Abs(viewer.ActualHeight - reader.ViewerContentSize.Height - inset) <= 1
                  && Math.Abs(reader.ViewportElement.ActualHeight - 46) <= 1,
            () =>
                $"The inset viewer had {viewer.ActualHeight} DIPs of extent and {reader.ViewportElement.ActualHeight} DIPs of visible content.");

        reader.Session.Select(0, 0);
        Check(reader.FocusDocument(), "The reply's keyboard input could not receive focus.");
        page.ChangeView(null, 0, null, true);
        await WaitFor(
            () => page.VerticalOffset == 0 && Math.Abs(reader.ViewportElement.ActualHeight - 46) <= 1,
            () => "The page did not return to its partial view after giving the reader focus.");
        Check(reader.HandleKey(VirtualKey.PageUp, false, false), "Page Up was not handled.");
        await Task.Delay(50);
        Check(page.VerticalOffset <= 1, $"Page Up scrolled down to {page.VerticalOffset} DIPs.");
        Check(reader.HandleKey(VirtualKey.Down, false, false) && reader.HandleKey(VirtualKey.Down, false, false), "Down was not handled.");
        await WaitFor(() => page.VerticalOffset > 0, () => "Moving the caret below the fold did not scroll the page.");

        var button = new Button { Content = "Native action" };
        Canvas.SetTop(button, 350);
        ((Canvas)ViewerScroll(viewer).Content).Children.Add(button);
        await WaitFor(() => button.IsLoaded && button.ActualHeight > 0, () => "The native control did not load.");
        var before = page.VerticalOffset;
        button.StartBringIntoView(new() { AnimationDesired = false });
        await WaitFor(
            () => page.VerticalOffset > before
                  && button.TransformToVisual(page).TransformPoint(default).Y is >= 0 and < 260
                  && Math.Abs(reader.TransformToVisual(viewer).TransformPoint(default).Y - inset - reader.ScrollOffset) <= 1,
            () => "A native bring-into-view request moved the reader independently or left the control offscreen.");

        page.ChangeView(null, 550, null, true);
        await WaitFor(
            () => Math.Abs(page.VerticalOffset - 550) <= 1 && Math.Abs(reader.TransformToVisual(page).TransformPoint(default).Y) <= 1,
            () => "The template inset left a gap above the reader while scrolling.");

        Check(viewer.ShowFindBar(), "The inset viewer did not open its Find bar.");
        var bar = Visuals<MarkdownFindBar>(viewer).Single();
        await WaitFor(
            () => bar.ActualHeight > 0 && bar.TransformToVisual(page).TransformPoint(default).Y is >= 0 and <= 12,
            () => "The Find bar was clipped by the inset template while scrolling.");
    }

    private async Task ReaderKeepsPositionWhenAnImageLoads(bool useParentScroll = false)
    {
        var pending = new TaskCompletionSource<Stream?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var requested = false;
        var viewer = new MarkdownViewer
        {
            Width = 340,
            Height = useParentScroll ? double.NaN : 190,
            Text = "![Header](image.png)\n\n# Destination\n\n" + string.Concat(Enumerable.Repeat("More content.\n\n", 16)),
            Configuration = new()
            {
                OpenImageAsync = (_, _) =>
                {
                    requested = true;
                    return pending.Task;
                },
                MeasureImage = image => image.IntrinsicSize.HasValue ? new(180, 240) : new(24, 16),
            },
        };
        var page = useParentScroll
            ? new ScrollViewer { Width = 340, Height = 190, Content = new StackPanel { Children = { viewer } } }
            : null;
        this._window.Content = page is null ? viewer : page;
        var reader = await WaitForReader(viewer);
        var scroll = ViewerScroll(viewer);

        double HeadingY()
        {
            var y = reader.Layout!.Boxes[1].Bounds.Top - scroll.VerticalOffset;
            return page is null ? y : reader.ViewportElement.TransformToVisual(page).TransformPoint(new(0, y)).Y;
        }

        await WaitFor(() => requested, () => "The first image did not request its content.");
        Check(viewer.ScrollToHeading(viewer.Document.Outline.Single()), "Heading navigation failed.");
        await WaitFor(() => Math.Abs(HeadingY()) < 2, () => "The heading did not reach the viewport.");
        pending.SetResult(File.OpenRead(Path.Combine(AppContext.BaseDirectory, "Assets", "StoreLogo.png")));
        await WaitFor(
            () => ReaderPictures(reader).Single().Size.Height == 240 && Math.Abs(HeadingY()) < 2,
            () => $"Loading the image displaced the reading position by {HeadingY()} DIPs.");
    }
}
