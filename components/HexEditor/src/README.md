# WinUI hex editor

`HexEditor` displays and edits a seekable stream through a `HexDocument`. Install `JPSoftworks.DesktopToolkit.Controls.HexEditor` for WinUI apps targeting .NET 8, .NET 10, or .NET 11 on Windows 10 version 2004 or later.

## Localization

Override the [Hex Editor resource strings](https://github.com/jiripolasek/DesktopToolkit/blob/main/components/HexEditor/src/Strings/en-US/JPSoftworks.DesktopToolkit.HexEditor.resw) through `ToolkitLocalization.StringResourceLoader` or copy the catalog into your app's `Strings/<locale>/` directory. The control refreshes its labels and automation text when the Toolkit string resources change.

## Hosting

Merge the editor resources after `XamlControlsResources` in the application's resource dictionary. This makes the default template, named styles, and theme keys available to the app. Give the control a bounded viewport, such as the remaining row of a Grid.

```xml
<ResourceDictionary Source="ms-appx:///JPSoftworks.DesktopToolkit.Controls.HexEditor/Themes/HexEditorResources.xaml" />
```

```xml
<hex:HexEditor
    x:Name="Editor"
    xmlns:hex="using:JPSoftworks.DesktopToolkit.Controls"
    AutomationProperties.Name="File contents" />
```

```csharp
// Keep the stream open while its document is in use.
var document = new HexDocument(inputStream);
Editor.Document = document;
Editor.Highlight(0x1_4000_0000L, 16);
```

The caller owns the readable, seekable source and keeps its contents stable. Edits form a draft. Use `Read(long, Span<byte>)` for a range, and call `CopyTo(destination, cancellationToken)` to stream the result to a separate output. Serialize access to the document and backing stream, including during export.

The viewport uses signed 64-bit byte offsets, an 8 KiB source cache and one visual per visible row. Memory for edits grows with the changed bytes and their ranges. Opening a file, navigating, selecting all, or deleting a large range does not load the entire source. A text clipboard copy accepts up to 1 MiB of selected bytes.

### Host edits

Use `HexDocument.Replace(offset, remove, insert)` to edit the draft from host code. The range is relative to the draft, including earlier edits. The edit is part of the shared undo history and updates all views bound to the document. Apply edits on the UI thread when the document is displayed.

```csharp
document.Changed += (_, edit) => RefreshInspector(edit.Offset, edit.RemovedLength, edit.InsertedLength);
document.Replace(0x20, remove: 2, insert: [0x12, 0x34]);
```

`HexDocument.Changed` reports changes from any view or from host code, including undo and redo. Its handlers can read the committed draft. Schedule any further edits to the same draft after the notification returns. If a view or subscriber throws, the remaining notifications are delivered before the exception propagates. Multiple failures are reported in an `AggregateException`. The control's `Edited` event reports edits made through that view.

For a toolbar or menu, use `editor.CanUndo` and `editor.CanRedo` to determine availability, and call `editor.Undo()` or `editor.Redo()` to apply the edit through that view. These methods return false when the view's editing mode or length limit disallows the operation, or when history is empty. The same members on `HexDocument` let hosts work with the shared history directly, independently of any view's editing restrictions.

Read `document.IsModified` in a `Changed` handler to track whether history is at the original draft state. Undoing all the way back to that state clears the flag. The flag tracks history state, so a new edit that happens to recreate the original bytes still marks the draft modified. `CopyTo` exports the current draft and preserves its history.

### Editing modes

| Host setting | Behavior |
| --- | --- |
| Default | Overwrite bytes, append at the end, delete, or replace a selection with any number of bytes. |
| `IsFixedLength="True"` | Overwrite existing bytes. Paste starts at the first selected byte and overwrites as many bytes as the clipboard contains. A paste that would run past the end is rejected in full. Delete and Backspace leave the draft intact. |
| `IsReadOnly="True"` | Browse, select, hover, navigate and copy. The edit caret and paste command are hidden, and the UI Automation provider reports a read-only value. |

Choose `new HexDocument(inputStream, isFixedLength: true)` when every view must preserve the source length. A host can also set `IsFixedLength` on an individual editor. A read-only view can share a document with an editable view.

Views share the document's undo history. Ctrl+Z undoes an edit and Ctrl+Y or Ctrl+Shift+Z redoes it. Typing both digits of one byte normally takes one undo step. Undo and redo respect the active view's editing mode and length limit. Each history direction retains up to 128 edits within a 4 MiB budget. Source ranges use offsets, so deleting several GiB of original data can still be undone. Removing more edited data than the budget can retain clears that direction of history.

Set `MaxLength="4096"` to limit user input to 4,096 bytes. This 64-bit property defaults to zero for unlimited input. In a resizable editor, a paste uses the space freed by the selection and inserts as many whole bytes as fit. The status reports a partial paste. Loading a larger document or lowering the limit preserves existing bytes and allows overwrite and deletion. Fixed-length editing and read-only viewing retain their respective restrictions.

## Appearance

The default editor uses the WinUI TextBox background and border for normal, pointer-over, focused and disabled states. Use `Style="{StaticResource PlainHexEditorStyle}"` when the host supplies its own frame. Both styles use the same control and automation peer. The plain style uses the system keyboard focus visual.

### Bytes per row

The editor shows 16 bytes per row by default. In the development build, set `BytesPerRow` to match the size of a record. For example, show one 32-byte record per row with the following setting.

```xml
<hex:HexEditor x:Name="Editor" BytesPerRow="32" AutomationProperties.Name="File contents" />
```

Change the width while the document is open or clear the local value to restore the style or default.

```csharp
Editor.BytesPerRow = 8;
Editor.ClearValue(HexEditor.BytesPerRowProperty);
```

`BytesPerRow` accepts integers from 1 through 256. An out-of-range assignment throws `ArgumentOutOfRangeException` and leaves the previous width in place. Each view of a shared `HexDocument` can use its own width. Changing it keeps the caret, selection and highlights at their byte offsets without raising `SelectionChanged`. The last row shows only the remaining bytes. Up and Down move by one row, and Home and End use the new row boundaries.

To fit the editor to a resizable pane, set `BytesPerRowMode`. For example, keep whole eight-byte records together as the window changes size.

```xml
<hex:HexEditor BytesPerRowMode="MultipleOfEight" ByteSeparatorInterval="8" />
```

| `HexEditorBytesPerRowMode` | Row width | If 29 bytes fit |
| --- | --- | --- |
| `Fixed` (default) | Use `BytesPerRow`. | 16 by default |
| `Auto` | Fit as many whole bytes as possible. | 29 |
| `PowerOfTwo` | Round down to a power of two. | 16 |
| `MultipleOfEight` | Round down to a multiple of eight. | 24 |

Automatic sizing measures both panes and the offset column with the current font, character spacing and padding. It allows up to 256 bytes. If the minimum width of one byte (eight for `MultipleOfEight`) does not fit, scroll horizontally. Read or bind to `ActualBytesPerRow` for the current count. Before the first measurement it reports the fixed setting. Switch back to `HexEditorBytesPerRowMode.Fixed` to use the saved `BytesPerRow` value.

### Columns and spacing

The header and status divider span the field. `Padding` sets the inset for their text and the byte rows. Set `CharacterSpacing="0"` for compact data or increase it for more room. The default of `60` adds about 2.5 effective pixels between the starts of successive hex bytes at the default 14-pixel font size. WinUI measures character spacing in thousandths of an em. Header and status text keep their usual spacing.

The list-style header labels the offset, hexadecimal byte positions (`00` through `0F` by default), and ASCII. Set `ShowColumnHeaders="False"` to give that space to the data rows. Set `ColumnBandSize="4"` to tint alternating groups of four bytes in both panes, or use `1` for alternating individual bytes. Band text uses the same primary theme color as the other byte columns. The default group size of `0` turns banding off. Set `ColumnBandForeground` and `ColumnBandBrush` independently in a style or on an instance to customize the text and background. Set either to `{x:Null}` to omit that part of the band.

Use `CurrentRowBackground`, `CurrentRowForeground`, `CurrentRowFontStyle`, and `CurrentRowFontWeight` to style the caret row, including its offset. The matching `CurrentColumnBackground`, `CurrentColumnForeground`, `CurrentColumnFontStyle`, and `CurrentColumnFontWeight` follow the caret's byte column in both panes. The current column takes precedence where the guides intersect. Selection colors take precedence on selected bytes. Brushes default to null. Normal font style and weight inherit the underlying editor or row settings. Use a monospaced family whose variants share the same advance and line height.

Set `ByteSeparatorInterval="4"` to draw a line between four-byte groups in the hex pane. Set it to `0` to hide the lines, or set `ByteSeparatorBrush` to change their color. Separators and `ColumnBandSize` can be used independently.

The input column uses the WinUI text-selection fill and selected-text foreground. In the other column, the same selection color draws an outer outline and a fill at 30% opacity across adjacent rows. Contrast themes use the system highlight for the inactive outline and leave its interior clear. While the editor has focus, a caret marks the hex digit or ASCII character typing will overwrite. At the end of the data, an insertion caret appears in the active pane and the status reads “type to append” when growth is available. Both panes display only actual bytes. The caret follows the Windows width and blink settings. Read-only views show the selection alone.

Hovering over either representation underlines the same byte in both panes. The pointer uses an I-beam over writable bytes and the append slot. When the draft can grow, hovering over the first empty slot shows a circled plus icon. Click that slot and type to append. On the filled selection the underline uses the selection foreground. The tooltip shows the zero-based offset in hexadecimal and decimal. Right-click a byte in either pane and choose **Copy offset** to copy its full hexadecimal address, including the `0x` prefix. **Ctrl+Shift+C** copies the caret's offset.

The default resource dictionary follows light, dark and Windows contrast themes. Applications can override these keys in their own theme dictionaries.

| Area | Resource keys |
| --- | --- |
| Surface and text | `HexEditorBackgroundBrush`, `HexEditorForegroundBrush`, `HexEditorOffsetBrush` |
| Active selection | `HexEditorSelectionBackgroundBrush`, `HexEditorSelectionForegroundBrush` |
| Inactive selection | `HexEditorInactiveSelectionBorderBrush`, `HexEditorInactiveSelectionBackgroundBrush`, `HexEditorInactiveSelectionForegroundBrush` |
| Frame | WinUI `TextControlBackground` and `TextControlBorderBrush` resources and their `PointerOver`, `Focused` and `Disabled` variants |
| Plain style keyboard focus | `HexEditorFocusBrush` |
| Header | `HexEditorHeaderBackgroundBrush`, `HexEditorHeaderForegroundBrush`, `HexEditorHeaderDividerBrush` |
| Column bands | `HexEditorColumnBandBrush`, `HexEditorColumnBandForegroundBrush` |
| Byte separators | `HexEditorByteSeparatorBrush` |
| Byte hover | `HexEditorHoverBackgroundBrush`, `HexEditorHoverStrokeBrush` |
| Metrics | `HexEditorFontFamily`, `HexEditorFontSize`, `HexEditorPadding` |

A host can also set selection brushes per control or in a WinUI style. Set `InactiveSelectionBorderBrush` to customize the outline. Set `InactiveSelectionBackground` for a custom fill with its own opacity. It also supplies the outline brush when `InactiveSelectionBorderBrush` is unset. Use a monospaced font for column alignment. Pair selection foreground and background colors in every supported theme.

```xml
<Style x:Key="FileEditorStyle" BasedOn="{StaticResource DefaultHexEditorStyle}" TargetType="hex:HexEditor">
    <Setter Property="SelectionBackground" Value="{ThemeResource FileSelectionBackgroundBrush}" />
    <Setter Property="SelectionForeground" Value="{ThemeResource FileSelectionForegroundBrush}" />
</Style>
```

### Host highlights

Add ranges to `Highlights` on the UI thread to mark bytes in both panes. Each range starts at a zero-based byte offset and extends for the given length in bytes.

```csharp
Editor.Highlights.Add(new HexEditorHighlight(0x04, 8));
var fieldBackground = new SolidColorBrush(Colors.Goldenrod) { Opacity = 0.32 };
Editor.Highlights.Add(new HexEditorHighlight(0x1C, 16, fieldBackground));
```

Highlights appear above the column bands and beneath the selection. Later entries paint over earlier ones. Ranges stay at their supplied offsets when the document is edited, and only existing bytes are painted. Add, replace, or remove entries to refresh the view. To change the default color, set `HighlightBackground` on the editor or in its style, or override the `HexEditorHighlightBackgroundBrush` resource in the app's theme dictionaries.

### Replacing the control template

Set `HexEditor.Template` directly or in a derived style. Start from the [default template](Themes/HexEditorTemplate.xaml) to keep the built-in editing surface and any optional presentation you want to show. The template can be replaced while a document is open.

Use `ButtonBase` for `PART_SubmitOffsetButton` and `PART_CloseOffsetButton`. The editing surface uses these parts.

| Part | Type and purpose |
| --- | --- |
| `PART_Root` | `FrameworkElement` that owns the `HexEditorByteRowTemplate` resource. Keep the template's `RichTextBlock`, `PART_ByteText` run, and six text highlighters in their original order. |
| `PART_Viewport` | `ScrollViewer` that scrolls horizontally. The control virtualizes vertical rows. |
| `PART_RowSurface` | `FrameworkElement` inside the viewport that the editor clips to the visible row area. |
| `PART_Rows` | Empty `StackPanel` for the realized rows. |
| `PART_ColumnRuler` | `TextBlock` that measures the byte columns. Give it the same font and character spacing as the rows. |

Copy the corresponding parts for the header, scrollbar, status, caret, offset prompt, and highlight layers when you want those features in a custom template. The document and selection APIs also work before the visual template is applied.

### Host selection and scrolling

Subscribe to `SelectionChanged` to read `SelectionStart` and `SelectionLength` after either changes. This includes changes caused by editing a shared document. Moving the viewport alone leaves the selection event quiet.

```csharp
Editor.SelectionChanged += (_, _) => UpdateInspector(Editor.SelectionStart, Editor.SelectionLength);
Editor.ScrollToOffset(0x20);
```

`Highlight(offset, length)` sets the selection and scrolls the caret into view. Call it for a positive-length range beginning at an existing byte.

`ScrollToOffset` moves the containing row to the top when there is room, or scrolls to the last page near the end. It preserves the selection, caret, keyboard focus, and horizontal scroll position. Call it after assigning `Document`. If the control has yet to load, it applies the request when it loads. Invalid offsets have no effect.

## Keyboard and automation

Arrow keys move the caret. Shift extends the selection. Typing edits the byte at the moving end of a selection. Home and End move within a row, Ctrl+Home and Ctrl+End move across the document, and Ctrl+G accepts a hexadecimal offset. F6 switches between hexadecimal and printable ASCII input and preserves the selection. Type at the end to append. Delete removes the highlighted bytes. Ctrl+C copies the active column. Ctrl+V inserts before the current byte or replaces an explicitly selected range.

**Paste overwrite** (Ctrl+Shift+V) writes from the first selected byte and preserves the document length. A shorter paste leaves the rest of the selection intact. A longer paste continues into the following bytes. If the bytes would run past the end, the entire paste is rejected. Both paste commands interpret the clipboard in the active pane. Hosts can invoke either command with `await Editor.PasteAsync()` or `await Editor.PasteAsync(overwrite: true)`.

The editor is one tab stop. Its UI Automation Value pattern reads or sets the byte at the caret as a two-digit hex value. `IsReadOnly` applies to keyboard, clipboard and automation edits. The status bar uses the app's UI font and reports the input pane, offset, byte and selection length. Set `ShowStatusBar="False"` to give its space to the data rows. UI Automation still exposes the item status and announces changes while the editor has focus.

Hosts that accept additional clipboard formats can set `PrepareHexPasteAsync`. It receives the clipboard text for either hex paste command and returns the accepted text, or `null` to cancel. The control applies the result only if the original document and paste target are still current. To decode a custom format, set `ReadCustomHexPaste`. The reader validates the whole string and returns its byte count, or -1 for invalid input. The editor first supplies an empty destination to measure the paste, then a span sized for the bytes that fit.

**Go to offset** opens from the context menu, **Ctrl+G**, or `await Editor.GoToOffsetAsync()`. Enter a hexadecimal address and click **Go** or press Enter. The close button and Escape dismiss the input and restore focus. To use a host dialog, assign a callback that receives the current offset and the inclusive maximum and returns the destination, or `null` to cancel.

```csharp
Editor.OffsetPromptAsync = (current, maximum) => ShowAddressDialogAsync(current, maximum);
```
