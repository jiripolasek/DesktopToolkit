// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using System.Reflection;
using JPSoftworks.DesktopToolkit.Controls;
using JPSoftworks.DesktopToolkit.Localization;
using Microsoft.UI.Input;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Media;
using Windows.UI.Text;
using ByteEditor = JPSoftworks.DesktopToolkit.Controls.HexEditor;
using SelectionPath = Microsoft.UI.Xaml.Shapes.Path;

namespace JPSoftworks.DesktopToolkit.Controls.HexEditorDevApp;

public partial class App
{
    private static async Task CheckModesAndNavigationAsync(Grid host, ByteEditor editor)
    {
        var document = editor.Document!;
        editor.IsReadOnly = false;
        editor.IsFixedLength = true;
        var last = document.Length - 1;
        editor.Highlight(last, 1);
        var value = (IValueProvider)FrameworkElementAutomationPeer.CreatePeerForElement(editor)!.GetPattern(PatternInterface.Value);
        var revision = document.Revision;
        value.SetValue("3C");
        if (value.IsReadOnly || value.Value != "3C" || document.Length != last + 1 || document.Revision != revision + 1)
        {
            throw new InvalidOperationException("Automation should overwrite the last byte in fixed-length mode.");
        }

        var bands = (Canvas)editor.GetTemplatePart("PART_ColumnBands");
        var header = (Grid)editor.GetTemplatePart("PART_ColumnLabels");
        await NextFrameAsync();
        host.UpdateLayout();
        var row = ((StackPanel)editor.GetTemplatePart("PART_Rows")).Children.OfType<RichTextBlock>().First();
        var layout = new HexEditorRow(last > uint.MaxValue ? 16 : 8, editor.BytesPerRow);
        var firstBandedDigit = layout.HexStart + 4 * 3;
        var expected = ByteEditor.RowTextPosition(row, firstBandedDigit, LogicalDirection.Forward)!
            .GetCharacterRect(LogicalDirection.Forward).X;
        var gap = ByteEditor.RowTextPosition(row, firstBandedDigit - 1, LogicalDirection.Forward)!
            .GetCharacterRect(LogicalDirection.Forward).X;
        var label = header.Children.OfType<TextBlock>().Single(b => b.Text == "04");
        var headerX = label.TransformToVisual(row).TransformPoint(default).X;
        var bandStart = bands.Children.Count == 4 ? Canvas.GetLeft((Border)bands.Children[0]) : double.PositiveInfinity;
        if (Math.Abs(headerX - expected) > 1 || Math.Abs(bandStart - (gap + expected) / 2) > 1)
        {
            throw new InvalidOperationException(
                $"Header or bands are misaligned at {last:X}. Byte {expected}, header {headerX} (margin {label.Margin.Left}, width {label.ActualWidth}), band {bandStart}, count {bands.Children.Count}.");
        }

        editor.ColumnBandSize = 1;
        if (bands.Children.Count != 16)
        {
            throw new InvalidOperationException("Single-byte banding should shade eight columns in each pane.");
        }

        var highlights = row.TextHighlighters[ByteEditor.BandHighlight];
        var color = new SolidColorBrush(Microsoft.UI.Colors.Teal);
        editor.ColumnBandForeground = color;
        var rowBytes = Math.Min(layout.BytesPerRow, document.Length - (long)row.Tag);
        if (highlights.Foreground != color
            || highlights.Ranges.Count != rowBytes / 2 * 2
            || (rowBytes >= 2
                && (!highlights.Ranges.Any(r => r.StartIndex == layout.HexStart + 3 && r.Length == 2)
                    || !highlights.Ranges.Any(r => r.StartIndex == layout.AsciiStart + 1 && r.Length == 1))))
        {
            throw new InvalidOperationException("The host foreground should tint alternating bytes in both panes.");
        }

        editor.ColumnBandForeground = null;
        if (highlights.Ranges.Count != 0 || bands.Children.Count != 16)
        {
            throw new InvalidOperationException("Background-only bands lost their fill.");
        }

        editor.ClearValue(ByteEditor.ColumnBandForegroundProperty);
        editor.ColumnBandSize = 0;
        if (bands.Children.Count != 0 || highlights.Ranges.Count != 0)
        {
            throw new InvalidOperationException("Disabling banding should remove all bands.");
        }

        editor.OffsetPromptAsync = (current, maximum) => current == last && maximum == last
            ? Task.FromResult<long?>(0)
            : throw new InvalidOperationException("Incorrect offset range.");
        await editor.GoToOffsetAsync();
        if (editor.SelectionStart != 0)
        {
            throw new InvalidOperationException("Host offset prompt did not navigate.");
        }

        editor.OffsetPromptAsync = (_, _) => Task.FromResult<long?>(last);
        await editor.GoToOffsetAsync();
        editor.OffsetPromptAsync = (_, _) => Task.FromResult<long?>(null);
        await editor.GoToOffsetAsync();
        editor.OffsetPromptAsync = (_, _) => Task.FromResult<long?>(-1);
        await editor.GoToOffsetAsync();
        if (editor.SelectionStart != last)
        {
            throw new InvalidOperationException("An invalid or canceled host prompt moved the selection.");
        }

        var delayed = new TaskCompletionSource<long?>();
        editor.OffsetPromptAsync = (_, _) => delayed.Task;
        var pending = editor.GoToOffsetAsync();
        editor.Document = new HexDocument(Stream.Null, isFixedLength: true);
        delayed.SetResult(last);
        await pending;
        if (!value.IsReadOnly || editor.SelectionLength != 0 || editor.Document.Length != 0)
        {
            throw new InvalidOperationException("A stale host prompt or empty fixed-length document exposed an editable byte.");
        }

        editor.Document = document;
        editor.IsFixedLength = false;
        editor.OffsetPromptAsync = (_, maximum) => Task.FromResult<long?>(maximum);
        await editor.GoToOffsetAsync();
        await NextFrameAsync();
        host.UpdateLayout();
        var rows = (StackPanel)editor.GetTemplatePart("PART_Rows");
        var endRow = rows.Children.OfType<RichTextBlock>().Last();
        var endText = ByteEditor.RowText(endRow);
        var caret = (Border)editor.GetTemplatePart("PART_EditCaret");
        if (value.Value != ""
            || editor.SelectionLength != 0
            || endText.Length != layout.AsciiStart + layout.Column(document.Length)
            || endRow.TextHighlighters[ByteEditor.ActiveHighlight].Ranges.Count != 0
            || ((SelectionPath)editor.GetTemplatePart("PART_SelectionOutline")).Data is not null
            || caret.Visibility != Visibility.Visible
            || caret.Background != editor.Foreground
            || !AutomationProperties.GetItemStatus(editor).Contains("type to append"))
        {
            throw new InvalidOperationException(
                "The insertion position should have a visible caret and status, with no byte or mirrored selection.");
        }

        editor.MaxLength = document.Length;
        if (!value.IsReadOnly || caret.Visibility != Visibility.Collapsed)
        {
            throw new InvalidOperationException("An append caret was offered at MaxLength.");
        }

        var beforeAppend = document.Revision;
        try
        {
            value.SetValue("FF");
        }
        catch (InvalidOperationException)
        {
        }

        if (document.Revision != beforeAppend)
        {
            throw new InvalidOperationException("Automation appended past MaxLength.");
        }

        editor.MaxLength = 1;
        editor.Highlight(last, 1);
        if (value.IsReadOnly || document.Length != last + 1)
        {
            throw new InvalidOperationException("Lowering MaxLength changed existing bytes or blocked overwrite.");
        }

        editor.ClearValue(ByteEditor.MaxLengthProperty);
        editor.IsReadOnly = true;
        var readOnlyRevision = document.Revision;
        try
        {
            value.SetValue("FF");
        }
        catch (InvalidOperationException)
        {
        }

        if (!value.IsReadOnly || document.Revision != readOnlyRevision)
        {
            throw new InvalidOperationException("The viewer accepted an automation edit.");
        }

        editor.Document = new HexDocument(Stream.Null);
        editor.IsReadOnly = false;
        await editor.GoToOffsetAsync();
        await NextFrameAsync();
        if (value.IsReadOnly
            || value.Value.Length != 0
            || editor.SelectionLength != 0
            || caret.Visibility != Visibility.Visible
            || rows.Children.Count != 1
            || ((SelectionPath)editor.GetTemplatePart("PART_SelectionOutline")).Data is not null
            || ((SelectionPath)editor.GetTemplatePart("PART_SelectionFill")).Data is not null)
        {
            throw new InvalidOperationException("An empty editable document should start with just the insertion caret.");
        }

        editor.Document = document;
    }

    private static async Task CheckSelectionChangedAsync(Grid host)
    {
        using var source = new MemoryStream(Enumerable.Range(0, 256).Select(value => (byte)value).ToArray());
        var document = new HexDocument(source);
        var viewer = new ByteEditor();
        var changes = new List<(long Start, long Length)>();
        viewer.SelectionChanged += (_, _) => changes.Add((viewer.SelectionStart, viewer.SelectionLength));
        var draftChanges = new List<(long Offset, long Removed, long Inserted, long Selection)>();
        var userEdits = 0;
        document.Changed += (_, args) => draftChanges.Add((args.Offset, args.RemovedLength, args.InsertedLength, viewer.SelectionStart));
        viewer.Edited += (_, _) => userEdits++;
        viewer.Document = document;
        viewer.Highlight(17, 5);
        viewer.Highlight(17, 5);
        Grid.SetRow(viewer, 1);
        host.Children.Add(viewer);
        try
        {
            await NextFrameAsync(() => viewer.IsLoaded);
            viewer.OffsetPromptAsync = (_, _) => Task.FromResult<long?>(21);
            await viewer.GoToOffsetAsync();
            var value = (IValueProvider)FrameworkElementAutomationPeer.CreatePeerForElement(viewer)!.GetPattern(PatternInterface.Value);
            value.SetValue("AB");
            document.Replace(0, 0, [0xFF]);
            viewer.Document = new HexDocument(Stream.Null);

            (long Start, long Length)[] expected = [(0, 1), (17, 5), (21, 1), (22, 1), (0, 0)];
            if (!changes.SequenceEqual(expected))
            {
                throw new InvalidOperationException($"Unexpected selection events: {string.Join(", ", changes)}.");
            }

            (long Offset, long Removed, long Inserted, long Selection)[] expectedDraftChanges = [(21, 1, 1, 21), (0, 0, 1, 22)];
            if (!draftChanges.SequenceEqual(expectedDraftChanges) || userEdits != 1)
            {
                throw new InvalidOperationException(
                    "The document should notify after shared views update, while the control only reports its own edits.");
            }
        }
        finally
        {
            viewer.Document = null;
            host.Children.Remove(viewer);
        }
    }

    private static async Task CheckSharedHistoryAsync(Grid host)
    {
        using var source = new MemoryStream(new byte[256], writable: false);
        var document = new HexDocument(source);
        var first = new ByteEditor { Document = document };
        var second = new ByteEditor { Document = document };
        Grid.SetRow(first, 1);
        Grid.SetRow(second, 1);
        host.Children.Add(first);
        host.Children.Add(second);
        try
        {
            await NextFrameAsync(() => first.IsLoaded && second.IsLoaded);
            first.Highlight(17, 1);
            second.Highlight(45, 1);
            var viewFailure = new InvalidOperationException("Selection handler failed.");
            EventHandler throwingHandler = (_, _) => throw viewFailure;
            first.SelectionChanged += throwingHandler;
            var peerSelections = new List<long>();
            document.Changed += (_, _) => peerSelections.Add(second.SelectionStart);
            var viewEdits = 0;
            second.Edited += (_, _) => viewEdits++;
            Exception? failure = null;
            try
            {
                document.Replace(0, 0, [0xAA]);
            }
            catch (InvalidOperationException ex)
            {
                failure = ex;
            }
            finally
            {
                first.SelectionChanged -= throwingHandler;
            }

            if (!ReferenceEquals(failure, viewFailure)
                || first.SelectionStart != 18
                || second.SelectionStart != 46
                || !peerSelections.SequenceEqual(new[] { 46L }))
            {
                throw new InvalidOperationException("A failing view must not prevent a peer's rebase or the document event.");
            }

            second.IsReadOnly = true;
            if (second.CanUndo || second.Undo() || !document.CanUndo)
            {
                throw new InvalidOperationException("A read-only view must reject undo without consuming shared history.");
            }

            second.IsReadOnly = false;
            second.IsFixedLength = true;
            if (second.CanUndo || second.Undo())
            {
                throw new InvalidOperationException("A fixed-length view must reject an undo that changes length.");
            }

            second.IsFixedLength = false;
            if (!second.CanUndo || !second.Undo() || !second.CanRedo || document.IsModified || first.SelectionStart != 17)
            {
                throw new InvalidOperationException("Host undo through a view must update shared history and remap peers.");
            }

            second.MaxLength = 256;
            if (second.CanRedo || second.Redo() || !document.CanRedo)
            {
                throw new InvalidOperationException("A view's length limit must apply to host redo.");
            }

            second.MaxLength = 0;
            if (!second.Redo() || second.CanRedo || !document.IsModified || first.SelectionStart != 18 || viewEdits != 2)
            {
                throw new InvalidOperationException("Host redo through a view must update both views and raise its edit event.");
            }

            second.Highlight(45, 2);
            var documentFailure = new InvalidOperationException("Document handler failed.");
            var selectionFailure = new InvalidOperationException("Origin selection handler failed.");
            var editFailure = new InvalidOperationException("Origin edit handler failed.");
            var laterSelections = 0;
            var laterEdits = 0;
            EventHandler<HexDocumentChangedEventArgs> failDocument = (_, _) => throw documentFailure;
            EventHandler failSelection = (_, _) => throw selectionFailure;
            EventHandler failEdit = (_, _) => throw editFailure;
            document.Changed += failDocument;
            second.SelectionChanged += failSelection;
            second.SelectionChanged += (_, _) => laterSelections++;
            second.Edited += failEdit;
            second.Edited += (_, _) => laterEdits++;
            AggregateException? notificationFailure = null;
            try
            {
                second.Undo();
            }
            catch (AggregateException ex)
            {
                notificationFailure = ex;
            }
            finally
            {
                document.Changed -= failDocument;
                second.SelectionChanged -= failSelection;
                second.Edited -= failEdit;
            }

            if (notificationFailure?.InnerExceptions.SequenceEqual(new[] { documentFailure, selectionFailure, editFailure }) != true
                || document.IsModified
                || first.SelectionStart != 17
                || second.SelectionStart != 0
                || viewEdits != 3
                || laterSelections != 1
                || laterEdits != 1)
            {
                throw new InvalidOperationException("The committed undo must deliver all notifications and report each handler failure.");
            }
        }
        finally
        {
            first.Document = second.Document = null;
            host.Children.Remove(first);
            host.Children.Remove(second);
        }
    }

    private static async Task CheckPasteNotificationFailuresAsync(Grid host)
    {
        using var source = new MemoryStream([0x10, 0x20], writable: false);
        var document = new HexDocument(source);
        var editor = new ByteEditor { Document = document };
        Grid.SetRow(editor, 1);
        host.Children.Add(editor);
        try
        {
            await NextFrameAsync(() => editor.IsLoaded);
            var observerFailure = new IOException("Paste observer failed.");
            var documentEvents = 0;
            var editEvents = 0;
            document.Changed += (_, _) => throw observerFailure;
            document.Changed += (_, _) => documentEvents++;
            editor.Edited += (_, _) => editEvents++;
            IOException? failure = null;
            try
            {
                await editor.PasteAsync(() => Task.FromResult<string?>("AB"), overwrite: true);
            }
            catch (IOException ex)
            {
                failure = ex;
            }

            var bytes = new byte[2];
            if (!ReferenceEquals(failure, observerFailure)
                || document.Read(0, bytes) != 2
                || bytes[0] != 0xAB
                || bytes[1] != 0x20
                || documentEvents != 1
                || editEvents != 1)
            {
                throw new InvalidOperationException("Paste must commit and notify before propagating an observer failure.");
            }

            var status = (TextBlock)editor.GetTemplatePart("PART_Status");
            await editor.PasteFromInputAsync(() => Task.FromResult<string?>("CD"), overwrite: true);
            if (status.Text != observerFailure.Message
                || document.Read(0, bytes) != 2
                || bytes[0] != 0xAB
                || bytes[1] != 0xCD
                || documentEvents != 2
                || editEvents != 2)
            {
                throw new InvalidOperationException("The UI paste command must report an observer failure after committing the edit.");
            }

            var clipboardFailure = new IOException("Clipboard read failed.");
            await editor.PasteAsync(() => Task.FromException<string?>(clipboardFailure), overwrite: true);
            if (status.Text != clipboardFailure.Message || documentEvents != 2 || editEvents != 2)
            {
                throw new InvalidOperationException("A clipboard read failure must be shown as status without changing the draft.");
            }
        }
        finally
        {
            editor.Document = null;
            host.Children.Remove(editor);
        }
    }

    private static async Task CheckDragAutoscrollAsync(Grid host)
    {
        const long anchor = 256 + 3;
        using var source = new MemoryStream(new byte[4096], writable: false);
        var viewer = new ByteEditor { Document = new HexDocument(source), Height = 160 };
        Grid.SetRow(viewer, 1);
        host.Children.Add(viewer);
        try
        {
            await NextFrameAsync(() => viewer.IsLoaded);
            viewer.Highlight(anchor, 1);
            viewer.ScrollToOffset(anchor);
            var rows = (StackPanel)viewer.GetTemplatePart("PART_Rows");
            var scroll = (ScrollBar)viewer.GetTemplatePart("PART_RowScroll");
            await NextFrameAsync(() => rows.ActualHeight > 0 && scroll.Maximum > 30);

            viewer.UpdateDragSelection(new Windows.Foundation.Point(0, rows.ActualHeight + 20));
            var firstScrollDown = scroll.Value;
            var firstSelectionLength = viewer.SelectionLength;
            await NextFrameAsync(() => scroll.Value >= firstScrollDown + 2);
            if (viewer.SelectionStart != anchor || viewer.SelectionLength <= firstSelectionLength)
            {
                throw new InvalidOperationException("A stationary drag below the viewport should keep extending the selection.");
            }

            viewer.UpdateDragSelection(new Windows.Foundation.Point(0, -20));
            var firstScrollUp = scroll.Value;
            await NextFrameAsync(() => scroll.Value <= firstScrollUp - 2 && scroll.Value < anchor / HexEditorRow.DefaultBytesPerRow);
            if (viewer.SelectionStart >= anchor)
            {
                throw new InvalidOperationException("A stationary drag above the viewport should select backwards from the same anchor.");
            }

            viewer.IsEnabled = false;
            var stoppedAt = scroll.Value;
            await Task.Delay(TimeSpan.FromMilliseconds(175));
            if (scroll.Value != stoppedAt)
            {
                throw new InvalidOperationException("Disabling a view should stop drag autoscroll.");
            }
        }
        finally
        {
            viewer.Document = null;
            host.Children.Remove(viewer);
        }
    }

    private static async Task CheckScrollToOffsetAsync(Grid host)
    {
        const int length = 1024;
        using var source = new MemoryStream(Enumerable.Range(0, length).Select(value => (byte)value).ToArray());
        var viewer = new ByteEditor { Document = new HexDocument(source), Width = 280, Height = 145 };
        viewer.Highlight(13, 5);
        viewer.ScrollToOffset(99);
        var changes = 0;
        viewer.SelectionChanged += (_, _) => changes++;
        Grid.SetRow(viewer, 1);
        host.Children.Add(viewer);
        try
        {
            await NextFrameAsync(() => viewer.IsLoaded);
            var rows = (StackPanel)viewer.GetTemplatePart("PART_Rows");
            var scroll = (ScrollBar)viewer.GetTemplatePart("PART_RowScroll");
            var viewport = (ScrollViewer)viewer.GetTemplatePart("PART_Viewport");
            var value = (IValueProvider)FrameworkElementAutomationPeer.CreatePeerForElement(viewer)!.GetPattern(PatternInterface.Value);
            if ((long)((RichTextBlock)rows.Children[0]).Tag != 96)
            {
                throw new InvalidOperationException("A scroll requested before loading should place the containing row at the top.");
            }

            viewport.ChangeView(50, null, null, disableAnimation: true);
            await NextFrameAsync(() => viewport.HorizontalOffset > 0);
            var horizontalOffset = viewport.HorizontalOffset;
            var focus = viewer.FocusState;
            viewer.ScrollToOffset(257);
            await NextFrameAsync();
            if ((long)((RichTextBlock)rows.Children[0]).Tag != 256
                || viewer.SelectionStart != 13
                || viewer.SelectionLength != 5
                || value.Value != "0D"
                || changes != 0
                || viewport.HorizontalOffset != horizontalOffset
                || viewer.FocusState != focus)
            {
                throw new InvalidOperationException(
                    "Scrolling to the containing row should preserve the caret, selection, focus and horizontal position.");
            }

            viewer.IsReadOnly = true;
            viewer.IsFixedLength = true;
            await NextFrameAsync();
            if ((long)((RichTextBlock)rows.Children[0]).Tag != 256
                || viewer.SelectionStart != 13
                || viewer.SelectionLength != 5
                || changes != 0
                || viewport.HorizontalOffset != horizontalOffset)
            {
                throw new InvalidOperationException("Changing editing modes should preserve a viewport scrolled away from the caret.");
            }

            viewer.IsReadOnly = viewer.IsFixedLength = false;
            viewer.ScrollToOffset(length);
            await NextFrameAsync();
            if (scroll.Value != scroll.Maximum || (long)((RichTextBlock)rows.Children[^1]).Tag != length)
            {
                throw new InvalidOperationException("Scrolling to the append offset should show the last page.");
            }

            viewer.ScrollToOffset(-1);
            viewer.ScrollToOffset(length + 1);
            if (scroll.Value != scroll.Maximum || changes != 0 || value.Value != "0D")
            {
                throw new InvalidOperationException("An invalid scroll request should leave the viewport and selection unchanged.");
            }

            viewer.ScrollToOffset(0);
            await NextFrameAsync();
            if ((long)((RichTextBlock)rows.Children[0]).Tag != 0 || changes != 0)
            {
                throw new InvalidOperationException("Scrolling back to the first row should not raise a selection event.");
            }
        }
        finally
        {
            viewer.Document = null;
            host.Children.Remove(viewer);
        }
    }

    private static async Task CheckBytesPerRowAsync(Grid host)
    {
        using var source = new MemoryStream(Enumerable.Range(0, 515).Select(i => (byte)i).ToArray());
        var document = new HexDocument(source);
        var editor = new ByteEditor { Document = document, Height = 210, ColumnBandSize = 4, ByteSeparatorInterval = 4 };
        var other = new ByteEditor { Document = document, BytesPerRow = 8 };
        editor.Highlight(30, 5);
        editor.ScrollToOffset(0);
        editor.Highlights.Add(new HexEditorHighlight(30, 5));
        var changes = 0;
        editor.SelectionChanged += (_, _) => changes++;
        Grid.SetRow(editor, 1);
        Grid.SetRow(other, 1);
        host.Children.Add(other);
        host.Children.Add(editor);
        try
        {
            await NextFrameAsync(() => editor.IsLoaded && other.IsLoaded);
            var rows = (StackPanel)editor.GetTemplatePart("PART_Rows");
            var otherRows = (StackPanel)other.GetTemplatePart("PART_Rows");
            var labels = (Grid)editor.GetTemplatePart("PART_ColumnLabels");
            var bands = (Canvas)editor.GetTemplatePart("PART_ColumnBands");
            var separators = (Canvas)editor.GetTemplatePart("PART_ByteSeparators");
            var marks = (Canvas)editor.GetTemplatePart("PART_RangeHighlightsLayer");
            var ruler = (TextBlock)editor.GetTemplatePart("PART_ColumnRuler");
            var value = (IValueProvider)FrameworkElementAutomationPeer.CreatePeerForElement(editor)!.GetPattern(PatternInterface.Value);
            if (editor.BytesPerRow != 16 || (long)((RichTextBlock)rows.Children[1]).Tag != 16)
            {
                throw new InvalidOperationException("The default editor should display 16 bytes per row.");
            }

            async Task CheckReflowAsync(int width)
            {
                if (width == 16)
                {
                    editor.ClearValue(ByteEditor.BytesPerRowProperty);
                }
                else
                {
                    editor.BytesPerRow = width;
                }

                await NextFrameAsync();
                var first = rows.Children.OfType<RichTextBlock>().Single(row => (long)row.Tag == 32 - width);
                var next = rows.Children.OfType<RichTextBlock>().Single(row => (long)row.Tag == 32);
                var lastLabel = labels.Children.OfType<TextBlock>().Single(label => label.Text == (width - 1).ToString("X2"));
                var lastHex = 11 + (width - 1) * 3;
                var lastX = ByteEditor.RowTextPosition(first, lastHex, LogicalDirection.Forward)!.GetCharacterRect(LogicalDirection.Forward)
                    .X;
                var headerX = lastLabel.TransformToVisual(first).TransformPoint(default).X;
                var labelCount = labels.Children.OfType<TextBlock>().Count(label => label.Text.Length == 2);
                var ascii = 13 + width * 3;
                if (editor.BytesPerRow != width
                    || ruler.Text.Length != ascii + width
                    || ByteEditor.RowText(first).Length != ruler.Text.Length
                    || Math.Abs(headerX - lastX) > 1
                    || labelCount != width
                    || bands.Children.Count != width / 4
                    || separators.Children.Count != width / 4 - 1)
                {
                    throw new InvalidOperationException(
                        $"Expected {width} columns. Got {editor.BytesPerRow} bytes, {labelCount} labels, {bands.Children.Count} bands, "
                        + $"{separators.Children.Count} separators, row/ruler lengths {ByteEditor.RowText(first).Length}/{ruler.Text.Length}, "
                        + $"last header at {headerX}, digit at {lastX}, scale {editor.XamlRoot.RasterizationScale}.");
                }

                var hexRange = first.TextHighlighters[ByteEditor.ActiveHighlight].Ranges.Single();
                var asciiRange = next.TextHighlighters[ByteEditor.InactiveHighlight].Ranges.Single();
                if (editor.SelectionStart != 30
                    || editor.SelectionLength != 5
                    || value.Value != "1E"
                    || changes != 0
                    || (hexRange.StartIndex, hexRange.Length) != (lastHex - 3, 5)
                    || (asciiRange.StartIndex, asciiRange.Length) != (ascii, 3)
                    || marks.Children.Count != 4
                    || document.Revision != 0
                    || other.BytesPerRow != 8
                    || (long)((RichTextBlock)otherRows.Children[1]).Tag != 8)
                {
                    throw new InvalidOperationException($"Changing to {width} columns moved a byte range or affected the other view.");
                }
            }

            await CheckReflowAsync(32);
            await CheckReflowAsync(8);
            await CheckReflowAsync(16);
            editor.CharacterSpacing = 300;
            await CheckReflowAsync(16);
            editor.ClearValue(Control.CharacterSpacingProperty);

            editor.BytesPerRow = 12;
            await NextFrameAsync();
            if (marks.Children.Count != 2 || changes != 0)
            {
                throw new InvalidOperationException("The selected and highlighted bytes should now fit on one row.");
            }

            editor.BytesPerRow = 8;
            editor.BytesPerRow = 12;
            await NextFrameAsync();
            if (labels.Children.OfType<TextBlock>().Single(label => label.Text == "0B").Margin.Left <= 0)
            {
                throw new InvalidOperationException("Restoring a width before layout should still position the new labels.");
            }

            editor.ScrollToOffset(273);
            editor.BytesPerRow = 32;
            await NextFrameAsync();
            if ((long)((RichTextBlock)rows.Children[0]).Tag != 256 || changes != 0)
            {
                throw new InvalidOperationException("Reflow should retain the top byte when scrolled away from the caret.");
            }

            editor.ScrollToOffset(514);
            await NextFrameAsync();
            var last = (RichTextBlock)rows.Children[^1];
            if ((long)last.Tag != 512 || ByteEditor.RowText(last)[109..] != "...")
            {
                throw new InvalidOperationException("A short final row should have three ASCII bytes aligned under the full header.");
            }

            foreach (var invalid in new[] { 0, 257 })
            {
                try
                {
                    if (invalid == 0)
                    {
                        editor.BytesPerRow = invalid;
                    }
                    else
                    {
                        editor.SetValue(ByteEditor.BytesPerRowProperty, invalid);
                    }

                    throw new InvalidOperationException("The editor accepted an invalid row width.");
                }
                catch (ArgumentOutOfRangeException) when (editor.BytesPerRow == 32)
                {
                }
            }
        }
        finally
        {
            editor.Document = other.Document = null;
            host.Children.Remove(editor);
            host.Children.Remove(other);
        }
    }

    private static async Task CheckAutoRowWidthAsync(Grid host)
    {
        using var source = new MemoryStream(new byte[4096]);
        var editor = new ByteEditor
        {
            Document = new HexDocument(source),
            Width = 620,
            Height = 210,
            BytesPerRow = 12,
            BytesPerRowMode = HexEditorBytesPerRowMode.Auto
        };
        editor.Highlight(29, 5);
        editor.Highlights.Add(new HexEditorHighlight(29, 5));
        var changes = 0;
        editor.SelectionChanged += (_, _) => changes++;
        Grid.SetRow(editor, 1);
        host.Children.Add(editor);
        try
        {
            await NextFrameAsync(() => editor.IsLoaded);
            var viewport = (ScrollViewer)editor.GetTemplatePart("PART_Viewport");
            var ruler = (TextBlock)editor.GetTemplatePart("PART_ColumnRuler");
            var rows = (StackPanel)editor.GetTemplatePart("PART_Rows");

            async Task CheckWidthAsync(int expected)
            {
                await NextFrameAsync();
                host.UpdateLayout();
                if (editor.ActualBytesPerRow != expected
                    || ruler.Text.Length != 13 + 4 * expected
                    || (long)((RichTextBlock)rows.Children[1]).Tag - (long)((RichTextBlock)rows.Children[0]).Tag != expected
                    || editor.SelectionStart != 29
                    || editor.SelectionLength != 5
                    || changes != 0)
                {
                    throw new InvalidOperationException(
                        $"Expected {expected} columns for {editor.BytesPerRowMode}, got {editor.ActualBytesPerRow}.");
                }
            }

            double WidthFor(int columns)
            {
                return editor.ActualWidth
                       - viewport.ActualWidth
                       + editor.Padding.Left
                       + editor.Padding.Right
                       + (13 + 4 * columns + 2) * ruler.ActualWidth / ruler.Text.Length;
            }

            editor.Width = WidthFor(13);
            await CheckWidthAsync(13);
            editor.ScrollToOffset(729);
            editor.Width = WidthFor(17);
            await CheckWidthAsync(17);
            editor.Width = WidthFor(13);
            await CheckWidthAsync(13);
            if ((long)((RichTextBlock)rows.Children[0]).Tag != 728)
            {
                throw new InvalidOperationException("Resizing back and forth should keep the requested byte in the first row.");
            }

            editor.BytesPerRowMode = HexEditorBytesPerRowMode.PowerOfTwo;
            await CheckWidthAsync(8);
            editor.IsReadOnly = true;
            var scroll = (ScrollBar)editor.GetTemplatePart("PART_RowScroll");
            var anchor = source.Length - 16 * (long)scroll.ViewportSize;
            editor.ScrollToOffset(anchor);
            editor.Width = WidthFor(33);
            await CheckWidthAsync(32);
            if (scroll.Value != scroll.Maximum || (long)((RichTextBlock)rows.Children[0]).Tag >= anchor)
            {
                throw new InvalidOperationException("Wider rows should move the first row back to fill the last page.");
            }

            editor.Width = WidthFor(9);
            await CheckWidthAsync(8);
            if ((long)((RichTextBlock)rows.Children[0]).Tag != anchor)
            {
                throw new InvalidOperationException("Narrowing the last page should restore the requested top byte.");
            }

            editor.Width = WidthFor(7);
            await CheckWidthAsync(4);
            editor.BytesPerRowMode = HexEditorBytesPerRowMode.MultipleOfEight;
            await CheckWidthAsync(8);
            if (viewport.ScrollableWidth <= 0 || editor.BytesPerRow != 12)
            {
                throw new InvalidOperationException("A narrow viewport should scroll the minimum group and retain the fixed setting.");
            }

            editor.BytesPerRowMode = HexEditorBytesPerRowMode.Auto;
            await CheckWidthAsync(7);
            editor.Padding = new Thickness(
                editor.Padding.Left + ruler.ActualWidth / ruler.Text.Length * 4, 3,
                editor.Padding.Right + ruler.ActualWidth / ruler.Text.Length * 4, 3);
            await CheckWidthAsync(5);
            editor.CharacterSpacing = 300;
            await NextFrameAsync();
            if (editor.ActualBytesPerRow >= 5 || viewport.ScrollableWidth > 1)
            {
                throw new InvalidOperationException("Increasing character spacing should fit fewer complete bytes.");
            }

            editor.ClearValue(ByteEditor.BytesPerRowModeProperty);
            await CheckWidthAsync(12);
        }
        finally
        {
            editor.Document = null;
            host.Children.Remove(editor);
        }
    }

    private static async Task CheckLargeRowOffsetsAsync(Grid host)
    {
        using var source = new LargeByteSource();
        var editor = new ByteEditor { Document = new HexDocument(source), BytesPerRow = 32 };
        const long offset = (5L << 30) + 31;
        editor.ScrollToOffset(offset);
        Grid.SetRow(editor, 1);
        host.Children.Add(editor);
        try
        {
            await NextFrameAsync(() => editor.IsLoaded);
            var rows = (StackPanel)editor.GetTemplatePart("PART_Rows");
            if ((long)((RichTextBlock)rows.Children[0]).Tag != offset - 31)
            {
                throw new InvalidOperationException("The pending 32-byte row offset was truncated.");
            }

            editor.Highlight(offset, 2);
            editor.BytesPerRow = 8;
            await NextFrameAsync();
            var row = rows.Children.OfType<RichTextBlock>().Single(item => (long)item.Tag == offset - 7);
            if (!ByteEditor.RowText(row).StartsWith("0000000140000018", StringComparison.Ordinal)
                || row.TextHighlighters[ByteEditor.InactiveHighlight].Ranges.Single().StartIndex != 52
                || editor.SelectionStart != offset
                || editor.SelectionLength != 2)
            {
                throw new InvalidOperationException("The caret or its ASCII selection shifted above 4 GiB.");
            }

            editor.OffsetPromptAsync = (_, maximum) => Task.FromResult<long?>(maximum);
            await editor.GoToOffsetAsync();
            foreach (var width in new[] { 1, 12, 256 })
            {
                editor.BytesPerRow = width;
                await NextFrameAsync();
                var last = (RichTextBlock)rows.Children[^1];
                if ((long)last.Tag != long.MaxValue - long.MaxValue % width
                    || editor.SelectionStart != long.MaxValue
                    || editor.SelectionLength != 0)
                {
                    throw new InvalidOperationException($"The final insertion row overflowed at {width} bytes per row.");
                }
            }
        }
        finally
        {
            editor.Document = null;
            host.Children.Remove(editor);
        }
    }

    private static async Task CheckCurrentStylingAsync(Grid host)
    {
        using var source = new MemoryStream(new byte[128], writable: false);
        var rowBrush = new SolidColorBrush(Microsoft.UI.Colors.SteelBlue);
        var columnBrush = new SolidColorBrush(Microsoft.UI.Colors.Teal);
        var viewer = new ByteEditor
        {
            Document = new HexDocument(source),
            ColumnBandSize = 1,
            ByteSeparatorInterval = 4,
            CurrentRowBackground = rowBrush,
            CurrentRowForeground = rowBrush,
            CurrentRowFontWeight = FontWeights.Bold,
            CurrentColumnBackground = columnBrush,
            CurrentColumnForeground = columnBrush,
            CurrentColumnFontStyle = FontStyle.Italic,
        };
        viewer.Highlight(18, 3);
        Grid.SetRow(viewer, 1);
        host.Children.Add(viewer);
        try
        {
            await NextFrameAsync(() => viewer.IsLoaded);
            var rows = (StackPanel)viewer.GetTemplatePart("PART_Rows");
            GC.Collect();
            viewer.ScrollToOffset(0);
            await NextFrameAsync();
            var row = rows.Children.OfType<RichTextBlock>().Single(item => (long)item.Tag == 16);
            var otherRow = rows.Children.OfType<RichTextBlock>().Single(item => (long)item.Tag == 0);
            var rowFill = (Border)viewer.GetTemplatePart("PART_CurrentRowFill");
            var hexFill = (Border)viewer.GetTemplatePart("PART_CurrentHexColumnFill");
            var asciiFill = (Border)viewer.GetTemplatePart("PART_CurrentAsciiColumnFill");
            var bands = (Canvas)viewer.GetTemplatePart("PART_ColumnBands");
            var separators = (Canvas)viewer.GetTemplatePart("PART_ByteSeparators");
            var ruler = (TextBlock)viewer.GetTemplatePart("PART_ColumnRuler");
            var outline = (SelectionPath)viewer.GetTemplatePart("PART_SelectionOutline");
            var cell = ruler.ActualWidth / ruler.Text.Length;
            var layout = new HexEditorRow(8, viewer.BytesPerRow);
            var hexIndex = layout.HexStart + 6;
            var asciiIndex = layout.AsciiStart + 2;
            var inlines = ((Paragraph)row.Blocks[0]).Inlines;
            if (row.FontWeight.Weight != FontWeights.Bold.Weight
                || otherRow.FontWeight.Weight == FontWeights.Bold.Weight
                || inlines.Count != 5
                || ((Run)inlines[1]).FontStyle != FontStyle.Italic
                || ((Run)inlines[3]).FontStyle != FontStyle.Italic
                || !row.TextHighlighters.Any(layer => layer.Foreground == rowBrush && layer.Ranges[0].StartIndex == 0)
                || !otherRow.TextHighlighters.Any(layer => layer.Foreground == columnBrush && layer.Ranges[0].StartIndex == hexIndex))
            {
                throw new InvalidOperationException(
                    $"Caret styling should apply row and column font and foreground overrides independently. Row {row.Tag} weight {row.FontWeight.Weight}, other row {otherRow.Tag} weight {otherRow.FontWeight.Weight}, runs {inlines.Count}.");
            }

            var asciiX = ByteEditor.RowTextPosition(row, asciiIndex, LogicalDirection.Forward)!.GetCharacterRect(LogicalDirection.Forward)
                .X;
            if (rowFill.Background != rowBrush
                || hexFill.Background != columnBrush
                || asciiFill.Background != columnBrush
                || Math.Abs(Canvas.GetLeft(asciiFill) - asciiX) > 1
                || Math.Abs(((PathGeometry)outline.Data).Figures[0].StartPoint.X - asciiX) > 1
                || row.TextHighlighters[ByteEditor.ActiveHighlight].Ranges[0].StartIndex != hexIndex
                || bands.Children.Count != 16
                || separators.Children.Count != 3
                || Math.Abs(Canvas.GetLeft((Border)separators.Children[0]) + 0.5 - (layout.HexStart + 11.5) * cell) > 1)
            {
                throw new InvalidOperationException(
                    "Column guides and selection should align with styled glyphs and byte-group boundaries.");
            }

            viewer.Highlight(37, 1);
            viewer.ByteSeparatorInterval = 2;
            await NextFrameAsync();
            if (row.FontWeight.Weight == FontWeights.Bold.Weight
                || ((RichTextBlock)rows.Children[2]).FontWeight.Weight != FontWeights.Bold.Weight
                || separators.Children.Count != 7)
            {
                throw new InvalidOperationException("Caret styling and separators should update as their settings change.");
            }

            viewer.CurrentColumnFontStyle = FontStyle.Normal;
            viewer.ByteSeparatorInterval = 0;
            await NextFrameAsync();
            if (inlines.Count != 1 || ((Run)inlines[0]).Text != ByteEditor.RowText(row) || separators.Children.Count != 0)
            {
                throw new InvalidOperationException("Disabling column typography and separators should restore the ordinary layout.");
            }
        }
        finally
        {
            viewer.Document = null;
            host.Children.Remove(viewer);
        }
    }

    private static async Task CheckHostHighlightsAsync(Grid host)
    {
        const int length = 515;
        using var source = new MemoryStream(new byte[length], writable: false);
        var document = new HexDocument(source);
        var brush = new SolidColorBrush(Microsoft.UI.Colors.Goldenrod);
        var viewer = new ByteEditor { Document = document, ColumnBandSize = 4 };
        viewer.Highlights.Add(new HexEditorHighlight(14, 4));
        viewer.Highlights.Add(new HexEditorHighlight(15, 2, brush));
        viewer.Highlights.Add(new HexEditorHighlight(length - 1, 64, brush));
        Grid.SetRow(viewer, 1);
        host.Children.Add(viewer);
        try
        {
            await NextFrameAsync(() => viewer.IsLoaded);
            var layer = (Canvas)viewer.GetTemplatePart("PART_RangeHighlightsLayer");
            var bands = (Canvas)viewer.GetTemplatePart("PART_ColumnBands");
            var fill = (SelectionPath)viewer.GetTemplatePart("PART_SelectionFill");
            var rows = (StackPanel)viewer.GetTemplatePart("PART_Rows");
            var layers = ((Grid)layer.Parent).Children;
            if (layers.IndexOf(bands) >= layers.IndexOf(layer)
                || layers.IndexOf(layer) >= layers.IndexOf((Canvas)fill.Parent)
                || layers.IndexOf(layer) >= layers.IndexOf(rows)
                || layer.IsHitTestVisible)
            {
                throw new InvalidOperationException(
                    "Host highlights should be drawn between the banding and selection without intercepting input.");
            }

            viewer.Highlight(15, 2);
            await NextFrameAsync();
            var initial = layer.Children.OfType<Border>().ToArray();
            if (initial.Length != 8
                || viewer.HighlightBackground is null
                || initial.Take(4).Any(mark => mark.Background != viewer.HighlightBackground)
                || initial.Skip(4).Any(mark => mark.Background != brush)
                || Canvas.GetTop(initial[2]) <= Canvas.GetTop(initial[0])
                || Canvas.GetLeft(initial[0]) >= Canvas.GetLeft(initial[1]))
            {
                throw new InvalidOperationException("Overlapping ranges should paint both panes across rows in collection order.");
            }

            var replacementBackground = new SolidColorBrush(Microsoft.UI.Colors.Teal);
            viewer.HighlightBackground = replacementBackground;
            viewer.Highlights.RemoveAt(1);
            await NextFrameAsync();
            if (layer.Children.Count != 4
                || layer.Children.OfType<Border>().Any(mark => mark.Background != replacementBackground)
                || viewer.SelectionStart != 15
                || viewer.SelectionLength != 2
                || document.Revision != 0)
            {
                throw new InvalidOperationException(
                    "Changing highlights or their default brush should refresh the overlay and preserve editor state.");
            }

            var scroll = (ScrollBar)viewer.GetTemplatePart("PART_RowScroll");
            scroll.Value = scroll.Maximum;
            await NextFrameAsync();
            var endMarks = layer.Children.OfType<Border>().ToArray();
            var ruler = (TextBlock)viewer.GetTemplatePart("PART_ColumnRuler");
            var cellWidth = ruler.ActualWidth / ruler.Text.Length;
            if (endMarks.Length != 2
                || endMarks.Any(mark => mark.Background != brush)
                || Math.Abs(endMarks[0].Width - 2 * cellWidth) > 1
                || Math.Abs(endMarks[1].Width - cellWidth) > 1)
            {
                throw new InvalidOperationException(
                    "Scrolling should clip the last range to the single existing byte before the append slot.");
            }

            viewer.Highlights[1] = new HexEditorHighlight(length, 16, brush);
            await NextFrameAsync();
            if (layer.Children.Count != 0)
            {
                throw new InvalidOperationException("A range that starts at end of data should not paint the append slot.");
            }
        }
        finally
        {
            viewer.Document = null;
            host.Children.Remove(viewer);
        }
    }

    private static async Task CheckAppendHoverAsync(Grid host)
    {
        const int length = HexEditorRow.DefaultBytesPerRow + 1;
        using var source = new MemoryStream(new byte[length], writable: false);
        var viewer = new ByteEditor { FontSize = 8, CharacterSpacing = 0, Document = new HexDocument(source), };
        Grid.SetRow(viewer, 1);
        host.Children.Add(viewer);
        try
        {
            await NextFrameAsync(() => viewer.IsLoaded);
            var rows = (StackPanel)viewer.GetTemplatePart("PART_Rows");
            var viewport = (ScrollViewer)viewer.GetTemplatePart("PART_Viewport");
            var ruler = (TextBlock)viewer.GetTemplatePart("PART_ColumnRuler");
            var append = (Border)viewer.GetTemplatePart("PART_AppendHover");
            var hex = (Border)viewer.GetTemplatePart("PART_HexHover");
            const int appendColumn = length % HexEditorRow.DefaultBytesPerRow;
            var cursorProperty = typeof(UIElement).GetProperty("ProtectedCursor", BindingFlags.Instance | BindingFlags.NonPublic)!;
            var hexStart = new HexEditorRow(8).HexStart;
            var asciiStart = new HexEditorRow(8).AsciiStart;

            void HoverLastRow(int character)
            {
                var row = (RichTextBlock)rows.Children[^1];
                var cellWidth = ruler.ActualWidth / ruler.Text.Length;
                var point = new Windows.Foundation.Point((character + 0.5) * cellWidth, row.ActualHeight / 2);
                viewer.HoverAt(row.TransformToVisual(viewport).TransformPoint(point));
            }

            void CheckMarker(bool visible, string scenario)
            {
                if ((append.Visibility == Visibility.Visible) != visible)
                {
                    throw new InvalidOperationException($"Unexpected append marker visibility for {scenario}.");
                }
            }

            void CheckCursor(bool editable, string scenario)
            {
                var cursor = cursorProperty.GetValue(viewer) as InputSystemCursor;
                if (cursor?.CursorShape != (editable ? InputSystemCursorShape.IBeam : null))
                {
                    throw new InvalidOperationException($"Unexpected cursor for {scenario}.");
                }
            }

            HoverLastRow(hexStart + appendColumn * 3);
            CheckMarker(true, "the hex append position");
            CheckCursor(true, "the hex append position");
            if (hex.Visibility != Visibility.Collapsed || viewer.GetTemplatePart("PART_AppendIcon") is not FontIcon { Glyph: "\uE710" })
            {
                throw new InvalidOperationException("The append slot should show the Add icon in place of the ordinary hover mark.");
            }

            HoverLastRow(asciiStart + appendColumn);
            CheckMarker(true, "the ASCII append position");
            CheckCursor(true, "the ASCII append position");
            HoverLastRow(asciiStart + appendColumn + 1);
            CheckMarker(false, "an empty slot beyond the append position");
            CheckCursor(false, "an empty slot beyond the append position");
            HoverLastRow(hexStart);
            CheckMarker(false, "an existing byte");
            CheckCursor(true, "an existing hex byte");
            if (hex.Visibility != Visibility.Visible)
            {
                throw new InvalidOperationException("Hovering an existing byte should still show the ordinary mark.");
            }

            HoverLastRow(asciiStart);
            CheckCursor(true, "an existing ASCII byte");
            HoverLastRow(0);
            CheckCursor(false, "the offset column");
            HoverLastRow(hexStart + appendColumn * 3);
            viewer.MaxLength = length;
            await NextFrameAsync();
            CheckMarker(false, "the maximum length");
            CheckCursor(false, "an append blocked by the maximum length");
            viewer.ClearValue(ByteEditor.MaxLengthProperty);
            await NextFrameAsync();
            CheckMarker(true, "the restored growth allowance");
            viewer.IsFixedLength = true;
            await NextFrameAsync();
            CheckMarker(false, "a fixed-length editor");
            viewer.IsFixedLength = false;
            viewer.IsReadOnly = true;
            await NextFrameAsync();
            CheckMarker(false, "a read-only editor");
            HoverLastRow(hexStart);
            CheckCursor(false, "an existing byte in a read-only editor");

            viewer.Document = new HexDocument(Stream.Null);
            viewer.IsReadOnly = false;
            await NextFrameAsync();
            HoverLastRow(hexStart);
            CheckMarker(true, "the first slot of an empty document");
        }
        finally
        {
            viewer.Document = null;
            host.Children.Remove(viewer);
        }
    }

    private static async Task CheckPartialBottomRowAsync(Grid host)
    {
        const int rowCount = 20;
        using var source = new MemoryStream(new byte[rowCount * HexEditorRow.DefaultBytesPerRow], writable: false);
        var viewer = new ByteEditor
        {
            Document = new HexDocument(source),
            IsReadOnly = true,
            ShowColumnHeaders = false,
            ShowStatusBar = false,
            Padding = new Thickness(10, 4, 10, 7),
            Height = 100,
        };
        Grid.SetRow(viewer, 1);
        host.Children.Add(viewer);
        try
        {
            await NextFrameAsync(() => viewer.IsLoaded);
            var rows = (StackPanel)viewer.GetTemplatePart("PART_Rows");
            var surface = (Grid)viewer.GetTemplatePart("PART_RowSurface");
            var viewport = (ScrollViewer)viewer.GetTemplatePart("PART_Viewport");
            var scroll = (ScrollBar)viewer.GetTemplatePart("PART_RowScroll");
            viewport.HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden;

            await NextFrameAsync(() => rows.Children.Count > 0 && ((FrameworkElement)rows.Children[0]).ActualHeight > 0);
            var rowHeight = ((FrameworkElement)rows.Children[0]).ActualHeight;
            viewer.Height = 3.5 * rowHeight + viewer.Padding.Top + viewer.Padding.Bottom;
            await NextFrameAsync(() => ((RectangleGeometry)surface.Clip).Rect.Height > 3 * rowHeight
                                       && ((RectangleGeometry)surface.Clip).Rect.Height < 4 * rowHeight);

            if (rows.Children.Count != 4
                || scroll.ViewportSize != 3
                || scroll.LargeChange != 3
                || (long)((FrameworkElement)rows.Children[3]).Tag != 3 * HexEditorRow.DefaultBytesPerRow)
            {
                throw new InvalidOperationException("The viewer should render a clipped fourth row while keeping a three-row scroll page.");
            }

            scroll.Value = scroll.Maximum;
            await NextFrameAsync();
            if (rows.Children.Count != 3
                || scroll.Maximum != rowCount - 3
                || (long)((FrameworkElement)rows.Children[2]).Tag != (rowCount - 1) * HexEditorRow.DefaultBytesPerRow)
            {
                throw new InvalidOperationException("The last page should end on a full final row.");
            }
        }
        finally
        {
            viewer.Document = null;
            host.Children.Remove(viewer);
        }
    }

    private static async Task CheckTemplateReplacementAsync(Grid host)
    {
        using var source = new MemoryStream(new byte[4096], writable: false);
        var document = new HexDocument(source);
        var editor = new ByteEditor { Document = document, Width = 280, Height = 145 };
        Grid.SetRow(editor, 1);
        host.Children.Add(editor);
        try
        {
            await NextFrameAsync(() => editor.IsLoaded);
            editor.Highlight(13, 5);
            await NextFrameAsync();
            var oldScroll = (ScrollBar)editor.GetTemplatePart("PART_RowScroll");
            var oldViewport = (ScrollViewer)editor.GetTemplatePart("PART_Viewport");
            editor.ScrollToOffset(512);
            oldViewport.ChangeView(60, null, null, disableAnimation: true);
            await NextFrameAsync(() => oldViewport.HorizontalOffset > 0);
            var horizontalOffset = oldViewport.HorizontalOffset;

            editor.Template = new ControlTemplate();
            editor.ApplyTemplate();
            oldScroll.Value = 1;
            document.Replace(0, 0, [0xFF]);
            if (editor.SelectionStart != 14 || editor.SelectionLength != 5)
            {
                throw new InvalidOperationException(
                    "Replacing a visual template must preserve the editor's document subscription and selection.");
            }

            editor.ClearValue(Control.TemplateProperty);
            editor.ApplyTemplate();
            var rows = (StackPanel)editor.GetTemplatePart("PART_Rows");
            var viewport = (ScrollViewer)editor.GetTemplatePart("PART_Viewport");
            await NextFrameAsync(() => rows.Children.Count > 0 && Math.Abs(viewport.HorizontalOffset - horizontalOffset) <= 1);
            oldScroll.Value = 0;
            if (ReferenceEquals(oldViewport, viewport)
                || (long)((RichTextBlock)rows.Children[0]).Tag != 512
                || editor.SelectionStart != 14
                || editor.SelectionLength != 5)
            {
                throw new InvalidOperationException(
                    "The new template must preserve browsing and ignore events from discarded template parts.");
            }

            viewport.ChangeView(0, null, null, disableAnimation: true);
            await NextFrameAsync(() => viewport.HorizontalOffset == 0);
            editor.Template = new ControlTemplate();
            editor.ApplyTemplate();
            editor.Highlight(15, 1);
            editor.ClearValue(Control.TemplateProperty);
            editor.ApplyTemplate();
            viewport = (ScrollViewer)editor.GetTemplatePart("PART_Viewport");
            await NextFrameAsync(() => viewport.HorizontalOffset > 0);
            if (editor.SelectionStart != 15 || editor.SelectionLength != 1)
            {
                throw new InvalidOperationException(
                    "Highlight between templates must reveal its selected byte when the new viewport is ready.");
            }
        }
        finally
        {
            editor.Document = null;
            host.Children.Remove(editor);
        }
    }

    private static async Task CheckReentrantTemplateReplacementAsync(Grid host)
    {
        using var source = new MemoryStream(new byte[64], writable: false);
        var editor = new ByteEditor { Document = new HexDocument(source) };
        Grid.SetRow(editor, 1);
        host.Children.Add(editor);
        try
        {
            await NextFrameAsync(() => editor.IsLoaded);
            var oldPrompt = (FrameworkElement)editor.GetTemplatePart("PART_OffsetPanel");
            var oldRows = (StackPanel)editor.GetTemplatePart("PART_Rows");
            var workingTemplate = editor.Template;
            oldPrompt.Visibility = Visibility.Visible;
            var replacements = 0;
            var token = oldPrompt.RegisterPropertyChangedCallback(
                UIElement.VisibilityProperty, (_, _) =>
                {
                    if (oldPrompt.Visibility == Visibility.Collapsed)
                    {
                        replacements++;
                        editor.Template = workingTemplate;
                        editor.ApplyTemplate();
                    }
                });
            try
            {
                editor.Template = new ControlTemplate();
                editor.ApplyTemplate();
            }
            finally
            {
                oldPrompt.UnregisterPropertyChangedCallback(UIElement.VisibilityProperty, token);
            }

            var rows = (StackPanel)editor.GetTemplatePart("PART_Rows");
            await NextFrameAsync(() => rows.Children.Count > 0);
            if (replacements != 1 || ReferenceEquals(rows, oldRows) || !ReferenceEquals(editor.Template, workingTemplate))
            {
                throw new InvalidOperationException("Closing a retired prompt must leave a reentrant replacement template active.");
            }
        }
        finally
        {
            editor.Document = null;
            host.Children.Remove(editor);
        }
    }

    private static async Task CheckTemplatePasteAsync(Grid host)
    {
        using var source = new MemoryStream([0x12, 0x34], writable: false);
        var document = new HexDocument(source);
        var editor = new ByteEditor { Document = document };
        Grid.SetRow(editor, 1);
        host.Children.Add(editor);
        try
        {
            await NextFrameAsync(() => editor.IsLoaded);
            var prompt = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
            editor.PrepareHexPasteAsync = _ => prompt.Task;
            var inputPaste = editor.PasteFromInputAsync(() => Task.FromResult<string?>("AB"), overwrite: true);
            editor.Template = new ControlTemplate();
            editor.ApplyTemplate();
            editor.ClearValue(Control.TemplateProperty);
            editor.ApplyTemplate();
            prompt.SetResult("AB");
            await inputPaste;
            if (document.Revision != 0)
            {
                throw new InvalidOperationException("A paste from a discarded input surface must leave the document intact.");
            }

            prompt = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
            var hostPaste = editor.PasteAsync(() => Task.FromResult<string?>("CD"), overwrite: true);
            editor.Template = new ControlTemplate();
            editor.ApplyTemplate();
            prompt.SetResult("CD");
            await hostPaste;
            var bytes = new byte[2];
            if (document.Read(0, bytes) != 2 || bytes[0] != 0xCD || document.Revision != 1)
            {
                throw new InvalidOperationException(
                    "Host paste should still edit the same document while a visual template is unavailable.");
            }
        }
        finally
        {
            editor.Document = null;
            host.Children.Remove(editor);
        }
    }

    [WinRT.DynamicWindowsRuntimeCast(typeof(ControlTemplate))]
    private static async Task CheckCustomTemplateInputAsync(Grid host)
    {
        var template = (ControlTemplate)XamlReader.Load(
            """
            <ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
                             TargetType="Control">
                <Grid x:Name="PART_Root" RowDefinitions="Auto,*">
                    <Grid.Resources>
                        <DataTemplate x:Key="HexEditorByteRowTemplate">
                            <RichTextBlock>
                                <RichTextBlock.TextHighlighters>
                                    <TextHighlighter />
                                    <TextHighlighter />
                                    <TextHighlighter />
                                    <TextHighlighter />
                                    <TextHighlighter />
                                    <TextHighlighter />
                                </RichTextBlock.TextHighlighters>
                                <Paragraph><Run x:Name="PART_ByteText" /></Paragraph>
                            </RichTextBlock>
                        </DataTemplate>
                    </Grid.Resources>
                    <Button x:Name="HeaderButton" Content="Header" />
                    <ScrollViewer Grid.Row="1" x:Name="PART_Viewport"
                                  HorizontalScrollBarVisibility="Auto" VerticalScrollBarVisibility="Disabled">
                        <Grid x:Name="PART_RowSurface">
                            <TextBlock x:Name="PART_ColumnRuler" Text="0" Height="0" HorizontalAlignment="Left"
                                       CharacterSpacing="{TemplateBinding CharacterSpacing}" />
                            <StackPanel x:Name="PART_Rows" />
                        </Grid>
                    </ScrollViewer>
                </Grid>
            </ControlTemplate>
            """);
        using var source = new MemoryStream(new byte[64], writable: false);
        var editor = new ByteEditor { Document = new HexDocument(source), Template = template };
        Grid.SetRow(editor, 1);
        host.Children.Add(editor);
        try
        {
            await NextFrameAsync(() => editor.IsLoaded);
            var ruler = (TextBlock)editor.GetTemplatePart("PART_ColumnRuler");
            var header = (Button)editor.GetTemplatePart("HeaderButton");
            var expected = new string('0', new HexEditorRow(8).CharacterCount);
            if (ruler.Text != expected)
            {
                throw new InvalidOperationException("The byte ruler must be initialized even when the template supplies text.");
            }

            header.Focus(FocusState.Keyboard);
            await NextFrameAsync(() => ReferenceEquals(FocusManager.GetFocusedElement(editor.XamlRoot), header));
            if (editor.HasEditorKeyboardFocus)
            {
                throw new InvalidOperationException("A focused template child should own its own keyboard input.");
            }

            editor.Focus(FocusState.Keyboard);
            await NextFrameAsync(() => ReferenceEquals(FocusManager.GetFocusedElement(editor.XamlRoot), editor));
            if (!editor.HasEditorKeyboardFocus)
            {
                throw new InvalidOperationException("A focused Hex Editor should accept byte input and editor shortcuts.");
            }
        }
        finally
        {
            editor.Document = null;
            host.Children.Remove(editor);
        }
    }

    private static async Task CheckSharedViewportAsync(Grid host, ByteEditor editor)
    {
        var original = editor.Document;
        editor.Document = new HexDocument(new MemoryStream(new byte[4096]));
        var viewer = new ByteEditor { Document = editor.Document, IsReadOnly = true, Width = 280, Height = 145 };
        viewer.Highlight(15, 1);
        Grid.SetRow(viewer, 1);
        host.Children.Add(viewer);
        await NextFrameAsync(() => viewer.IsLoaded);
        host.UpdateLayout();
        var viewport = (ScrollViewer)viewer.GetTemplatePart("PART_Viewport");
        var rows = (StackPanel)viewer.GetTemplatePart("PART_Rows");
        await NextFrameAsync(() => viewport.HorizontalOffset > 0);
        var farColumn = viewport.HorizontalOffset;
        viewer.Highlight(0, 1);
        try
        {
            await NextFrameAsync(() => viewport.HorizontalOffset < farColumn - 1);
        }
        catch (TimeoutException error)
        {
            var firstRow = (RichTextBlock)rows.Children[0];
            var glyph = ByteEditor.RowTextPosition(firstRow, new HexEditorRow(8).HexStart, LogicalDirection.Forward)!.GetCharacterRect(
                LogicalDirection.Forward);
            throw new InvalidOperationException(
                $"Could not scroll back to the first byte. Horizontal offset {viewport.HorizontalOffset}, prior offset {farColumn}, first glyph {glyph.X}, scrollable width {viewport.ScrollableWidth}.",
                error);
        }

        viewer.Highlight(15, 1);
        var labelGrid = (Grid)viewer.GetTemplatePart("PART_ColumnLabels");

        double HeaderOffset()
        {
            return labelGrid.TransformToVisual(rows).TransformPoint(default).X;
        }

        try
        {
            await NextFrameAsync(() => viewport.HorizontalOffset >= farColumn - 1 && Math.Abs(HeaderOffset()) <= 1);
        }
        catch (TimeoutException error)
        {
            throw new InvalidOperationException(
                $"The column header should track the byte viewport after horizontal scrolling. "
                + $"Horizontal offset {viewport.HorizontalOffset}, prior offset {farColumn}, header-to-rows offset {HeaderOffset()}.",
                error);
        }

        var row = (RichTextBlock)rows.Children[0];
        var bounds = ByteEditor.RowTextPosition(row, new HexEditorRow(8).HexStart + 45, LogicalDirection.Forward)!
            .GetCharacterRect(LogicalDirection.Forward);
        var left = row.TransformToVisual(viewport).TransformBounds(bounds).X;
        if (left < -1 || left + bounds.Width > viewport.ViewportWidth + 1)
        {
            throw new InvalidOperationException("Highlight should reveal the selected byte in a narrow read-only viewer.");
        }

        var scrollBar = (ScrollBar)viewer.GetTemplatePart("PART_RowScroll");
        CheckWheelBoundaries(viewer, scrollBar);
        scrollBar.Value = 30;
        var first = (long)((RichTextBlock)rows.Children[0]).Tag;
        var value = (IValueProvider)FrameworkElementAutomationPeer.CreatePeerForElement(editor)!.GetPattern(PatternInterface.Value);
        value.SetValue("A5");
        if (first != 480 || (long)((RichTextBlock)rows.Children[0]).Tag != first)
        {
            throw new InvalidOperationException("A remote overwrite should preserve the viewer's scroll position.");
        }

        viewer.IsReadOnly = false;
        viewer.Highlight(2, 2);
        await DetachViewerAsync();
        var shared = editor.Document!;
        shared.Replace(0, 0, [0xFF]);
        if (viewer.SelectionLength != 0
            || !((IValueProvider)FrameworkElementAutomationPeer.CreatePeerForElement(viewer)!.GetPattern(PatternInterface.Value))
                .IsReadOnly)
        {
            throw new InvalidOperationException("A detached viewer should expose neither a stale selection nor an editable value.");
        }

        host.Children.Add(viewer);
        await NextFrameAsync(() => viewer.IsLoaded);
        if (viewer.SelectionStart != 0 || viewer.SelectionLength != 1)
        {
            throw new InvalidOperationException("A reattached viewer should clear a selection invalidated by edits in another view.");
        }

        viewer.Highlight(3, 2);
        await DetachViewerAsync();
        host.Children.Add(viewer);
        await NextFrameAsync(() => viewer.IsLoaded);
        if (viewer.SelectionStart != 3 || viewer.SelectionLength != 2)
        {
            throw new InvalidOperationException("Reattaching without shared edits should preserve the selection.");
        }

        host.Children.Remove(viewer);
        editor.Document = original;

        async Task DetachViewerAsync()
        {
            var unloaded = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

            void OnUnloaded(object sender, RoutedEventArgs args)
            {
                unloaded.TrySetResult();
            }

            viewer.Unloaded += OnUnloaded;
            try
            {
                host.Children.Remove(viewer);
                await unloaded.Task.WaitAsync(TimeSpan.FromSeconds(3));
            }
            finally
            {
                viewer.Unloaded -= OnUnloaded;
            }
        }
    }

    private static void CheckWheelBoundaries(ByteEditor editor, ScrollBar scrollBar)
    {
        scrollBar.Value = scrollBar.Minimum;
        if (editor.TryScrollWheel(120))
        {
            throw new InvalidOperationException("Wheel input above the first row should go to the containing scroller.");
        }

        for (var tick = 0; tick < 4; tick++)
        {
            if (!editor.TryScrollWheel(-10))
            {
                throw new InvalidOperationException("The editor should handle fine wheel input while it can scroll.");
            }
        }

        if (scrollBar.Value != 1)
        {
            throw new InvalidOperationException("Fine wheel deltas should accumulate into one row of movement.");
        }

        scrollBar.Value = scrollBar.Maximum;
        if (editor.TryScrollWheel(-120) || !editor.TryScrollWheel(120) || scrollBar.Value >= scrollBar.Maximum)
        {
            throw new InvalidOperationException("Wheel input should bubble beyond the last row and still move toward earlier rows.");
        }
    }

    private static void CheckLocalizedText(ByteEditor editor)
    {
        var previous = ToolkitLocalization.StringResourceLoader;
        var offsetLabel = (TextBlock)editor.GetTemplatePart("PART_OffsetLabel");
        var goToItem = ((MenuFlyout)editor.ContextFlyout).Items.OfType<MenuFlyoutItem>().First();
        var scrollBar = (ScrollBar)editor.GetTemplatePart("PART_RowScroll");
        var peer = FrameworkElementAutomationPeer.CreatePeerForElement(editor)!;
        var defaultHelp = peer.GetHelpText();
        if (offsetLabel.Text != "Offset"
            || AutomationProperties.GetName(editor) != "Hex editor"
            || string.IsNullOrEmpty(defaultHelp)
            || WinUIResourceStrings.Get("SampleShowHighlights") != "Show highlighted ranges")
        {
            throw new InvalidOperationException("The English resource catalog should provide the editor's default text.");
        }

        try
        {
            ToolkitLocalization.StringResourceLoader = new HexEditorTestLoader();
            if (offsetLabel.Text != "Address"
                || goToItem.Text != "Jump"
                || AutomationProperties.GetName(editor) != "Binary editor"
                || AutomationProperties.GetName(scrollBar) != "Scroll bytes"
                || peer.GetHelpText() != "Edit the binary data."
                || WinUIResourceStrings.Get("SampleShowHighlights") != "Show marked fields"
                || !AutomationProperties.GetItemStatus(editor).Contains("Location", StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    "Toolkit localization should refresh the editor's labels, menu, and automation status.");
            }

            AutomationProperties.SetName(editor, "Owner bytes");
            var helpSource = new TextBlock { Text = defaultHelp };
            editor.SetBinding(
                AutomationProperties.HelpTextProperty,
                new Binding { Mode = BindingMode.OneWay, Source = helpSource, Path = new PropertyPath(nameof(TextBlock.Text)), });
            ToolkitLocalization.InvalidateStringResources();
            if (AutomationProperties.GetName(editor) != "Owner bytes" || peer.GetHelpText() != defaultHelp)
            {
                throw new InvalidOperationException("Toolkit localization should preserve automation text supplied by the host.");
            }

            helpSource.Text = "Owner help";
            if (peer.GetHelpText() != "Owner help")
            {
                throw new InvalidOperationException("The host's help-text binding should remain active.");
            }
        }
        finally
        {
            editor.ClearValue(AutomationProperties.NameProperty);
            editor.ClearValue(AutomationProperties.HelpTextProperty);
            ToolkitLocalization.StringResourceLoader = previous;
        }
    }

    private static async Task CheckEditorAsync(Grid host, ByteEditor editor, Brush overrideBrush)
    {
        var document = editor.Document!;
        if (document.Length == 0)
        {
            throw new InvalidOperationException("The self-test needs at least one source byte.");
        }

        var rows = (StackPanel)editor.GetTemplatePart("PART_Rows");
        var outline = (SelectionPath)editor.GetTemplatePart("PART_SelectionOutline");
        var selectionFill = (SelectionPath)editor.GetTemplatePart("PART_SelectionFill");
        var layout = new HexEditorRow(document.Length > uint.MaxValue ? 16 : 8, editor.BytesPerRow);
        if (document.Length > 16)
        {
            editor.Highlight(14, 3);
            await NextFrameAsync();
            host.UpdateLayout();
            var hex = layout.HexStart;
            var ascii = layout.AsciiStart;
            var separate = ((PathGeometry)outline.Data).Figures;
            if (separate.Count != 2)
            {
                throw new InvalidOperationException("Disconnected row ends should have separate outlines.");
            }

            var ruler = (TextBlock)editor.GetTemplatePart("PART_ColumnRuler");
            var cellWidth = ruler.ActualWidth / ruler.Text.Length;
            CheckRowSelection(rows, (RichTextBlock)rows.Children[0], separate[0], hex + 42, 5, ascii + 14, 2, cellWidth);
            CheckRowSelection(rows, (RichTextBlock)rows.Children[1], separate[1], hex, 2, ascii, 1, cellWidth);

            if (document.Length >= 24)
            {
                editor.Highlight(4, 20);
                await NextFrameAsync();
                host.UpdateLayout();
                var joined = ((PathGeometry)outline.Data).Figures.Single();
                var points = ((PolyLineSegment)joined.Segments.Single()).Points;
                var seam = ((FrameworkElement)rows.Children[1]).TransformToVisual(rows).TransformPoint(default).Y;
                var interior = ((PathGeometry)selectionFill.Data).Figures.Single();
                var interiorPoints = ((PolyLineSegment)interior.Segments.Single()).Points;
                if (!joined.IsClosed
                    || joined.IsFilled
                    || !interior.IsClosed
                    || !interior.IsFilled
                    || interior.StartPoint != joined.StartPoint
                    || !interiorPoints.SequenceEqual(points)
                    || points.Count != 7
                    || Math.Abs(points[1].Y - seam) > 1
                    || Math.Abs(points[2].Y - seam) > 1
                    || Math.Abs(points[5].Y - seam) > 1
                    || Math.Abs(points[6].Y - seam) > 1
                    || Math.Abs(points[2].X - ((ascii + 8) * cellWidth)) > 1
                    || Math.Abs(points[6].X - ((ascii + 4) * cellWidth)) > 1)
                {
                    throw new InvalidOperationException(
                        "Overlapping rows should have one stepped outline with no line through the overlap.");
                }
            }
        }

        var offset = document.Length - 1;
        editor.Highlight(offset, 1);
        host.UpdateLayout();
        var header = (Border)editor.GetTemplatePart("PART_Header");
        var status = (TextBlock)editor.GetTemplatePart("PART_Status");
        var statusBar = (Border)editor.GetTemplatePart("PART_StatusBar");
        var viewport = (ScrollViewer)editor.GetTemplatePart("PART_Viewport");
        var heightWithStatus = viewport.ActualHeight;
        if (!editor.ShowStatusBar
            || statusBar.Visibility != Visibility.Visible
            || statusBar.BorderThickness.Top <= 0
            || status.FontFamily.Source == editor.FontFamily.Source)
        {
            throw new InvalidOperationException("The default status should use the UI font.");
        }

        editor.ShowStatusBar = false;
        host.UpdateLayout();
        editor.Highlight(0, 1);
        if (statusBar.Visibility != Visibility.Collapsed
            || viewport.ActualHeight <= heightWithStatus
            || !AutomationProperties.GetItemStatus(editor).Contains("offset 0,")
            || status.Text != AutomationProperties.GetItemStatus(editor))
        {
            throw new InvalidOperationException("Hiding the status should free its space and retain the current automation status.");
        }

        editor.ClearValue(ByteEditor.ShowStatusBarProperty);
        editor.Highlight(offset, 1);
        host.UpdateLayout();
        if (statusBar.Visibility != Visibility.Visible
            || viewport.ActualHeight != heightWithStatus
            || status.Text != AutomationProperties.GetItemStatus(editor))
        {
            throw new InvalidOperationException("Showing the status again should restore the current text and layout.");
        }

        var scroll = (ScrollBar)editor.GetTemplatePart("PART_RowScroll");
        if (scroll.Visibility != Visibility.Visible || scroll.IndicatorMode != ScrollingIndicatorMode.MouseIndicator)
        {
            throw new InvalidOperationException("The scrollbar should show a draggable thumb when rows overflow.");
        }

        var headerBounds = header.TransformToVisual(editor).TransformBounds(
            new Windows.Foundation.Rect(0, 0, header.ActualWidth, header.ActualHeight));
        var scrollOrigin = scroll.TransformToVisual(editor).TransformPoint(default);
        var viewportOrigin = viewport.TransformToVisual(editor).TransformPoint(default);
        if (Math.Abs(scrollOrigin.Y - headerBounds.Bottom) > 1
            || Math.Abs(viewportOrigin.Y - headerBounds.Bottom) > 1
            || Math.Abs(scroll.ActualHeight - viewport.ActualHeight) > 1
            || Math.Abs(scrollOrigin.X + scroll.ActualWidth - headerBounds.Right) > 1
            || Math.Abs(viewportOrigin.X - headerBounds.Left) > 1)
        {
            throw new InvalidOperationException("The header should span both columns above the scrollbar and byte viewport.");
        }

        var pageWithHeaders = scroll.ViewportSize;
        var topWithHeaders = rows.TransformToVisual(editor).TransformPoint(default).Y;
        if (!editor.ShowColumnHeaders || header.Visibility != Visibility.Visible)
        {
            throw new InvalidOperationException("Column headers should be visible by default.");
        }

        editor.ShowColumnHeaders = false;
        host.UpdateLayout();
        if (header.Visibility != Visibility.Collapsed
            || scroll.ViewportSize <= pageWithHeaders
            || rows.TransformToVisual(editor).TransformPoint(default).Y >= topWithHeaders
            || editor.SelectionStart != offset)
        {
            throw new InvalidOperationException("Hiding the header should reclaim its row and preserve the selection.");
        }

        editor.ClearValue(ByteEditor.ShowColumnHeadersProperty);
        host.UpdateLayout();
        if (header.Visibility != Visibility.Visible || scroll.ViewportSize != pageWithHeaders || editor.SelectionStart != offset)
        {
            throw new InvalidOperationException("Restoring the header should restore the original page size and selection.");
        }

        var farRow = rows.Children.OfType<RichTextBlock>().Single(row => (long)row.Tag == offset - layout.Column(offset));
        if (!editor.Focus(FocusState.Programmatic))
        {
            throw new InvalidOperationException("The sample could not focus the editor.");
        }

        await NextFrameAsync();
        host.UpdateLayout();
        var caret = (Border)editor.GetTemplatePart("PART_EditCaret");
        var character = layout.HexStart + layout.Column(offset) * 3;
        var expected = ByteEditor.RowTextPosition(farRow, character, LogicalDirection.Forward)!.GetCharacterRect(LogicalDirection.Forward);
        var actual = caret.TransformToVisual(farRow).TransformPoint(default);
        if (caret.Visibility != Visibility.Visible
            || caret.ActualWidth <= 0
            || caret.ActualHeight <= 0
            || Math.Abs(actual.X - expected.X) > 1
            || Math.Abs(actual.Y - expected.Y) > 1)
        {
            throw new InvalidOperationException(
                $"The edit caret should be at the high digit of byte {offset:X}. Expected {expected}, got {actual}, {caret.Visibility}, focus {editor.FocusState}.");
        }

        var actualBrush = ((SolidColorBrush)outline.Stroke).Color;
        var expectedBrush = ((SolidColorBrush)overrideBrush).Color;
        if (editor.FontSize != 16
            || ((SolidColorBrush)farRow.TextHighlighters[ByteEditor.OffsetHighlight].Foreground).Color
            != Microsoft.UI.Colors.CornflowerBlue)
        {
            throw new InvalidOperationException("The host font style or application offset brush was not applied.");
        }

        if (rows.Children.Count > 50 || actualBrush != expectedBrush)
        {
            throw new InvalidOperationException(
                $"Realized {rows.Children.Count} rows. The host selection brush was {expectedBrush}, the row used {actualBrush}.");
        }

        var value = FrameworkElementAutomationPeer.CreatePeerForElement(editor)?.GetPattern(PatternInterface.Value) as IValueProvider;
        var original = new byte[1];
        document.Read(offset, original);
        if (value?.Value != Convert.ToHexString(original) || value.IsReadOnly)
        {
            throw new InvalidOperationException("Automation did not expose the current byte.");
        }

        editor.Width = 160;
        host.UpdateLayout();
        value.SetValue("A5");
        await NextFrameAsync(() =>
        {
            var left = caret.TransformToVisual(viewport).TransformPoint(default).X;
            return left >= -1 && left + caret.ActualWidth <= viewport.ViewportWidth + 1;
        });
        editor.ClearValue(FrameworkElement.WidthProperty);
        editor.IsReadOnly = true;
        if (caret.Visibility != Visibility.Collapsed)
        {
            throw new InvalidOperationException("A read-only editor displayed an edit caret.");
        }

        if (!value.IsReadOnly
            || value.Value != "A5"
            || !AutomationProperties.GetItemStatus(editor).Contains("A5", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Automation did not report the edited byte and read-only mode.");
        }

        editor.ClearValue(FrameworkElement.StyleProperty);
        await NextFrameAsync();
        host.RequestedTheme = ElementTheme.Light;
        await Task.Yield();
        var light = ((SolidColorBrush)editor.Foreground).Color;
        var lightBand = ((SolidColorBrush)editor.ColumnBandForeground!).Color;
        host.RequestedTheme = ElementTheme.Dark;
        await Task.Yield();
        var dark = ((SolidColorBrush)editor.Foreground).Color;
        var darkBand = ((SolidColorBrush)editor.ColumnBandForeground!).Color;
        if (lightBand != light || darkBand != dark)
        {
            throw new InvalidOperationException("The default column band text should match the editor foreground in both themes.");
        }

        if (!new Windows.UI.ViewManagement.AccessibilitySettings().HighContrast && light == dark)
        {
            throw new InvalidOperationException("The editor text should follow the host theme.");
        }
    }

    private static async Task CheckFieldStyleAsync(Grid host, ByteEditor editor)
    {
        var root = (FrameworkElement)editor.GetTemplatePart("PART_Root");
        var field = (Border)editor.GetTemplatePart("PART_FieldChrome");
        var states = VisualStateManager.GetVisualStateGroups(root).Single(group => group.Name == "CommonStates");
        var input = ((StackPanel)host.Children[0]).Children.OfType<TextBox>().Single();
        var outline = (SelectionPath)editor.GetTemplatePart("PART_SelectionOutline");
        var selectionFill = (SelectionPath)editor.GetTemplatePart("PART_SelectionFill");
        var nativeField = (Border)((FrameworkElement)VisualTreeHelper.GetChild(input, 0)).FindName("BorderElement");
        foreach (var theme in new[] { ElementTheme.Light, ElementTheme.Dark })
        {
            host.RequestedTheme = theme;
            input.Focus(FocusState.Keyboard);
            await NextFrameAsync(() => nativeField.BorderThickness.Bottom > 1);
            var fill = ((SolidColorBrush)nativeField.Background).Color;
            var stroke = nativeField.BorderThickness;
            var rows = (StackPanel)editor.GetTemplatePart("PART_Rows");
            var highlight = ((RichTextBlock)rows.Children[0]).TextHighlighters[ByteEditor.ActiveHighlight];
            if (!new Windows.UI.ViewManagement.AccessibilitySettings().HighContrast
                && (highlight.Background is not SolidColorBrush activeSelection
                    || input.SelectionHighlightColor?.Color != activeSelection.Color
                    || highlight.Foreground is not SolidColorBrush selectedText
                    || selectedText.Color != Microsoft.UI.Colors.White
                    || outline.Stroke is not SolidColorBrush inactiveStroke
                    || inactiveStroke.Color != activeSelection.Color
                    || selectionFill.Fill is not SolidColorBrush inactiveFill
                    || inactiveFill.Color != activeSelection.Color
                    || Math.Abs(selectionFill.Opacity - 0.3) > 0.001))
            {
                throw new InvalidOperationException(
                    $"The selection brushes in {theme} should match the native selection. Active {((SolidColorBrush?)highlight.Background)?.Color}, text {((SolidColorBrush?)highlight.Foreground)?.Color}, native {input.SelectionHighlightColor?.Color}, inactive border {(outline.Stroke as SolidColorBrush)?.Color}, fill {(selectionFill.Fill as SolidColorBrush)?.Color}, opacity {selectionFill.Opacity}.");
            }

            editor.Focus(FocusState.Keyboard);
            await NextFrameAsync(() => states.CurrentState?.Name == "Focused");
            if (states.CurrentState?.Name != "Focused"
                || field.BorderThickness != stroke
                || ((SolidColorBrush)field.Background).Color != fill)
            {
                throw new InvalidOperationException(
                    $"Focused {theme} TextBox: {fill}, {stroke}. Hex editor: {((SolidColorBrush)field.Background).Color}, {field.BorderThickness}.");
            }

            var menu = editor.ContextFlyout;
            menu.ShowAt(editor);
            try
            {
                await NextFrameAsync(() => menu.IsOpen && !editor.HasEditorKeyboardFocus);
                await NextFrameAsync();
                if (states.CurrentState?.Name != "Focused"
                    || field.BorderThickness != stroke
                    || ((SolidColorBrush)field.Background).Color != fill)
                {
                    throw new InvalidOperationException($"The context menu should preserve the focused {theme} field appearance.");
                }
            }
            finally
            {
                menu.Hide();
            }

            await NextFrameAsync(() => !menu.IsOpen && editor.HasEditorKeyboardFocus);
            input.Focus(FocusState.Keyboard);
            await NextFrameAsync(() => states.CurrentState?.Name is "Normal" or "PointerOver");
        }

        var activeBrush = new SolidColorBrush(Microsoft.UI.Colors.DarkCyan);
        var inactiveBrush = new SolidColorBrush(Microsoft.UI.Colors.Gold) { Opacity = 0.4 };
        var borderBrush = new SolidColorBrush(Microsoft.UI.Colors.DarkOrange);
        editor.SelectionBackground = activeBrush;
        await NextFrameAsync();
        if (outline.Stroke != activeBrush || selectionFill.Fill != activeBrush || Math.Abs(selectionFill.Opacity - 0.3) > 0.001)
        {
            throw new InvalidOperationException("The selected accent override should be shared by both panes.");
        }

        editor.InactiveSelectionBackground = inactiveBrush;
        await NextFrameAsync();
        if (outline.Stroke != inactiveBrush || selectionFill.Fill != inactiveBrush || selectionFill.Opacity != 1)
        {
            throw new InvalidOperationException("A custom inactive fill should retain its opacity and provide the fallback outline.");
        }

        editor.InactiveSelectionBorderBrush = borderBrush;
        await NextFrameAsync();
        if (outline.Stroke != borderBrush || selectionFill.Fill != inactiveBrush)
        {
            throw new InvalidOperationException("A custom outline should be independent of the inactive fill.");
        }

        editor.ClearValue(ByteEditor.InactiveSelectionBorderBrushProperty);
        editor.ClearValue(ByteEditor.InactiveSelectionBackgroundProperty);
        editor.ClearValue(ByteEditor.SelectionBackgroundProperty);
        await NextFrameAsync();
        if (selectionFill.Fill == inactiveBrush || outline.Stroke == borderBrush || Math.Abs(selectionFill.Opacity - 0.3) > 0.001)
        {
            throw new InvalidOperationException("Clearing the custom brushes should restore the themed selection.");
        }

        host.UpdateLayout();
        var header = (Border)editor.GetTemplatePart("PART_Header");
        var labels = (Grid)editor.GetTemplatePart("PART_ColumnLabels");
        var row = ((StackPanel)editor.GetTemplatePart("PART_Rows")).Children.OfType<RichTextBlock>().First();
        var statusBar = (Border)editor.GetTemplatePart("PART_StatusBar");
        var viewport = (ScrollViewer)editor.GetTemplatePart("PART_Viewport");
        var headerTop = header.TransformToVisual(field).TransformPoint(default).Y;
        var labelOffsetFromRow = labels.TransformToVisual(row).TransformPoint(default).X;
        var labelLeft = labels.TransformToVisual(header).TransformPoint(default).X;
        var innerWidth = field.ActualWidth - editor.BorderThickness.Left - editor.BorderThickness.Right;
        if (Math.Abs(headerTop - editor.BorderThickness.Top) > 1
            || Math.Abs(header.ActualWidth - innerWidth) > 1
            || Math.Abs(labelOffsetFromRow) > 1
            || Math.Abs(labelLeft - (editor.Padding.Left - viewport.HorizontalOffset)) > 1
            || Math.Abs(statusBar.ActualWidth - innerWidth) > 1)
        {
            throw new InvalidOperationException(
                $"The header and status divider should reach the frame, with labels aligned to the inset byte rows. Header top {headerTop}, width {header.ActualWidth}, status width {statusBar.ActualWidth}, inner width {innerWidth}, label left {labelLeft}, relative to row {labelOffsetFromRow}, horizontal offset {viewport.HorizontalOffset}.");
        }

        editor.IsEnabled = false;
        await NextFrameAsync(() => states.CurrentState?.Name == "Disabled");
        editor.IsEnabled = true;
        input.Focus(FocusState.Programmatic);
        await NextFrameAsync(() => states.CurrentState?.Name is "Normal" or "PointerOver");

        var ruler = (TextBlock)editor.GetTemplatePart("PART_ColumnRuler");
        var width = ruler.ActualWidth;
        editor.CharacterSpacing = 0;
        await NextFrameAsync(() => ruler.ActualWidth < width);
        if (row.CharacterSpacing != 0)
        {
            throw new InvalidOperationException("The rows did not adopt the host's compact spacing.");
        }

        editor.ClearValue(Control.CharacterSpacingProperty);
        await NextFrameAsync(() => ruler.ActualWidth == width);

        editor.Style = (Style)Current.Resources["PlainHexEditorStyle"];
        host.UpdateLayout();
        if (!editor.Focus(FocusState.Keyboard)
            || !editor.UseSystemFocusVisuals
            || field.BorderThickness != default
            || states.CurrentState?.Name != "Normal")
        {
            throw new InvalidOperationException("The plain editor should use the system focus visual without the field frame.");
        }
    }

    private static async Task NextFrameAsync(Func<bool>? ready = null)
    {
        var frame = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        void OnRendering(object? sender, object args)
        {
            if (ready?.Invoke() != false)
            {
                frame.TrySetResult();
            }
        }

        CompositionTarget.Rendering += OnRendering;
        try
        {
            await frame.Task.WaitAsync(TimeSpan.FromSeconds(3));
        }
        finally
        {
            CompositionTarget.Rendering -= OnRendering;
        }
    }

    private static void CheckRowSelection(
        StackPanel rows,
        RichTextBlock row,
        PathFigure outline,
        int hexStart,
        int hexLength,
        int asciiStart,
        int asciiLength,
        double cellWidth)
    {
        var hex = row.TextHighlighters[ByteEditor.ActiveHighlight].Ranges.Single();
        var ascii = row.TextHighlighters[ByteEditor.InactiveHighlight].Ranges.Single();
        if ((hex.StartIndex, hex.Length) != (hexStart, hexLength) || (ascii.StartIndex, ascii.Length) != (asciiStart, asciiLength))
        {
            throw new InvalidOperationException($"The hex and ASCII highlights did not cover the selected bytes in row {row.Tag:X}.");
        }

        var rowTop = row.TransformToVisual(rows).TransformPoint(default).Y;
        var points = ((PolyLineSegment)outline.Segments.Single()).Points;
        if (!outline.IsClosed
            || outline.IsFilled
            || points.Count != 3
            || ((SolidColorBrush)row.TextHighlighters[ByteEditor.InactiveHighlight].Background).Color.A != 0
            || Math.Abs(outline.StartPoint.X - (asciiStart * cellWidth)) > 1
            || Math.Abs(outline.StartPoint.Y - rowTop) > 1
            || Math.Abs(points[0].X - outline.StartPoint.X - (asciiLength * cellWidth)) > 1
            || Math.Abs(points[2].Y - rowTop - row.ActualHeight) > 1)
        {
            throw new InvalidOperationException($"The mirrored outline did not match the selected ASCII range in row {row.Tag:X}.");
        }
    }

    private sealed class LargeByteSource : MemoryStream
    {
        public override long Length => long.MaxValue;

        public override long Position { get; set; }

        public override int Read(Span<byte> buffer)
        {
            var count = (int)Math.Min(buffer.Length, this.Length - this.Position);
            buffer[..count].Clear();
            this.Position += count;
            return count;
        }
    }

    private sealed class HexEditorTestLoader : IStringResourceLoader
    {
        public string? GetString(string catalogName, string key)
        {
            return catalogName == "JPSoftworks.DesktopToolkit.HexEditor"
                ? key switch
                {
                    "OffsetColumn" => "Address",
                    "SampleShowHighlights" => "Show marked fields",
                    "GoToOffsetMenu" => "Jump",
                    "EditorName" => "Binary editor",
                    "ScrollRows" => "Scroll bytes",
                    "KeyboardHelp" => "Edit the binary data.",
                    "StatusByte" => "{0}, Location {1:X}, byte {2}",
                    _ => null,
                }
                : null;
        }
    }
}
