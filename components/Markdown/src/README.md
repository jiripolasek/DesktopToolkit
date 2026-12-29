# Markdown editor and viewer

`MarkdownEditor` lets people write directly in a formatted WinUI 3 document. `MarkdownViewer` renders the same content in a read-only view. Both controls draw with Win2D and share a read-only document model and heading outline.

## Installation

Run this command from your WinUI app project directory to install the latest compatible preview.

```powershell
dotnet add package JPSoftworks.DesktopToolkit.Controls.Markdown --prerelease
```

The controls target WinUI 3 on .NET 8, 10 and 11, starting with Windows 10 build 19041. For Native AOT, use .NET 10 or 11. On .NET 8, use a managed build because of a [WinRT lifetime issue](https://github.com/dotnet/runtime/issues/104582).

Check the version your project resolved. The [Fluent preset](#customize-the-viewer), [image loading options](#preload-images-in-the-viewer) and [optional math renderer](../../Markdown.Math/src/README.md#installation) require a build newer than preview.6. For these examples, [build the packages locally](../../../eng/README.md#build-and-run) and use a [separate package cache](../../PropertyGrid/src/README.md#try-a-local-build) until a newer preview is available.

Declare `xmlns:controls="using:JPSoftworks.DesktopToolkit.Controls"` on the XAML page that hosts `controls:MarkdownEditor` or `controls:MarkdownViewer`. Set their `Text` property to the Markdown source.

For a standalone development window, run the built `JPSoftworks.DesktopToolkit.Controls.Markdown.ControlTests.exe --edit <path-to-readme>`. It opens the Gallery editor sample with the selected file and its repository context. The [release guide](https://github.com/jiripolasek/DesktopToolkit/blob/main/components/Markdown/samples/Documents/ReleaseGuide.md) exercises metadata, table cells and navigation.

## Code block highlighting

The optional Lexilla provider highlights C#, C++, JavaScript, JSON, HTML, XML/XAML and YAML in both controls. Set `CodeHighlighter` on their shared configuration. The Gallery example includes a C# comment you can edit inline. [Provider setup and host options](https://desktoptoolkit.jiripolasek.com/components/markdown-lexilla/)

## Share a Markdown configuration

`MarkdownDocumentSnapshot.Parse(text)` uses the GitHub dialect supplied by the installed library. An explicit enum mask, including `GitHub` or a flags enum's `All` member, is compiled into the calling app. Rebuild the app to pick up newly added flags in those masks.

`OpenImageAsync` supplies a stream of encoded image bytes to the viewer and canvas editor. Both PNGs and SVGs use this callback. Inspect `request.Image.Attributes` for case-insensitive, HTML-decoded attributes such as `srcset` or `data-credit`. The request also includes the original HTML tag, authored dimensions, and document base. Return a fresh stream for a handled image or null for normal URI loading. The control takes ownership of the returned stream.

**Treat destinations as untrusted input.** `ResolveResource` proposes an address. A non-null `ResolvedUri` can identify a file, private network target or custom scheme that the built-in loader would reject. Both image and link callbacks can see these requests, including unresolved ones.

- In `OpenImageAsync`, supply a fresh stream only for an address your host authorizes. If you fetch the data yourself, restrict schemes, file roots, network destinations and every redirect. Return null to let the control apply its own loading policy.
- In `HandleLink`, return true after handling a link or to block it. Return false to let the control apply its navigation policy. Validate the target before handing it to a browser, file handler or other application.
- For private draft addresses, the control checks `ResourceTransfer` ownership before calling the provider. These addresses bypass the ordinary resolver.

If your host stages images until Save, put the private address in the image destination, for example `<img src="draft-asset:7f31" alt="Survey photo">`. Resolve `request.Address` against the owning draft. A custom attribute such as `data-asset` can carry metadata, but a placeholder `src` with an ID only in that attribute gives an exporter no image address to rewrite.

Give the editor and its preview the same `ResourceOwnerId`. Use a distinct, nonempty `Guid` for each draft, even when two drafts share a `MarkdownConfiguration` and `DocumentUri`. The owner travels with image, link and transfer requests. [Staging and exporting images](#stage-and-export-images)

Both controls use the Windows SVG renderer for basic vector artwork by default. SVGs containing text use the missing-image indicator with this renderer. For Shields badges, system-font labels and more complex artwork, install `JPSoftworks.DesktopToolkit.Controls.Markdown.Skia` and select its renderer on the shared configuration.

```csharp
using JPSoftworks.DesktopToolkit.Controls;

var configuration = new MarkdownConfiguration { SvgRenderer = new SkiaSvgRenderer() };
editor.Configuration = viewer.Configuration = configuration;
```

To supply your own renderer, implement `IMarkdownSvgRenderer` from the base Markdown package. Its `RenderAsync` method receives the stream from the normal image loader and a `MarkdownSvgRenderOptions` with the selected source URI and enclosing image attributes. Pass the intrinsic viewport as a `Windows.Foundation.Size` in logical pixels to `options.GetPixelSize(intrinsicSize)`. It applies the host's size and display scale and returns a `Windows.Graphics.SizeInt32` in physical pixels. Return both sizes and the tightly packed premultiplied BGRA8 pixels in a `MarkdownSvgRaster`. Leave the input stream open.

Changing `SvgRenderer` refreshes displayed SVGs in both controls. The Skia renderer supports static artwork with same-document and embedded resources. [Skia renderer guide](https://desktoptoolkit.jiripolasek.com/components/markdown-skia/)

Both controls follow their inherited light or dark theme when displaying an HTML `<picture>`. The first supported `<source>` matching `prefers-color-scheme` or applying to both themes supplies the image. Each `srcset` uses its first valid candidate. The nested `<img src>` supplies the fallback and owns the alt text and dimensions. `request.Address` and `request.ResolvedUri` identify the selected asset. `request.Image.Url` preserves the authored `<img src>` across theme changes.

`MeasureImage` receives the authored image, its original dimensions when available, the available width, and its default display size. An image alone in a paragraph uses its natural size up to the available width. Images alongside text or inside table cells use thumbnail sizing. Authored width and height take precedence in each case. Use `layout.Placement` to customize sizing for a particular location, such as `MarkdownImagePlacement.TableCell`. The viewer can call this callback during decoding and layout. Increasing the display size can cause another request. The [Gallery sample](https://github.com/jiripolasek/DesktopToolkit/blob/main/components/Markdown/samples/Examples/MarkdownToolkitExample.xaml.cs) shows both hooks.

`HandleLink` can consume an activated link by returning true. Returning false continues with the built-in fragment or URI handling. Handle the viewer's `BlockRendering` event to present a block, such as a fenced diagram, with a native element.

Assign the same `MarkdownConfiguration` to a `MarkdownEditor` and a `MarkdownViewer`. Each control also works with its default GitHub README settings.

**Upgrading from preview.6.** Rebuild any assembly that sets `BlockExtensions`. The accessor changed from `init` to `set` so WinUI can generate the XAML factory. Existing C# object initializers still work. If your app pins YamlDotNet below 18.1.2, update or remove the pin before restoring. Also review the [new image request limits](#preload-images-in-the-viewer) for custom providers.

```csharp
var options = new MarkdownConfiguration
{
    ReadFeatures = MarkdownFeatures.GitHub | MarkdownFeatures.DefinitionLists,
    WriteFeatures = MarkdownFeatures.GitHub & ~MarkdownFeatures.Footnotes,
    Theme = (ResourceDictionary)Resources["JournalMarkdownTheme"],
};
editor.Configuration = options;
viewer.Configuration = options;
viewer.Document = editor.Document;
editor.DocumentChanged += (_, _) => viewer.Document = editor.Document;
```

In this example the canvas editor reads existing footnotes and both forms of definition list. Its Insert footnote command is disabled. Creating a definition list writes GitHub-compatible HTML. To write a Markdown term followed by a colon-prefixed definition, include `DefinitionLists` in both feature sets.

- `ReadFeatures` selects the Markdown dialect used for source text. Optional flags cover pipe tables, task lists, alerts, strikethrough, footnotes, bare links, raw HTML, and Markdown definition lists. `None` keeps base Markdown, including ordinary links, images, lists, headings, and fenced code.
- `WriteFeatures` controls the optional syntax that formatted commands and their typing shortcuts can introduce. `options.CanAuthor(feature)` checks both dialects, feature prerequisites and the formatting policy. For a toolbar, also consult `editor.Formatting` for availability at the current selection. Edits within existing constructs preserve their source format. Opening, editing source, and saving preserve the supplied Markdown. Rich paste also applies the host formatting policy to the incoming fragment. Bare URLs in prose follow the reader's automatic-link setting.
- A snapshot captures its reading dialect. Replacing a configuration with the same reading flags, emoji provider, inline token map, link token rules and block registrations in the same order preserves the editor revision, selection and undo history. This also applies when you assign a document before setting a theme or write policy. Reuse the same extension and rule instances when rebuilding a configuration.
- Changing the reading flags, provider or registrations reparses the editor and a text-backed viewer. A viewer bound to `Document` always uses the supplied revision, including its dialect and heading identities.
- To inspect a document before export, parse it with the dialect you want to check and compare `snapshot.UsedFeatures & ~options.WriteFeatures`. For example, an imported README can retain footnotes even when the editor only authors a smaller set of features.

Bind `MarkdownEditor.Text` one way when the host chooses the file and saves explicitly. Local edits update the control's `Text` and `Document`, and the next bound value loads a fresh document. A two-way binding also writes edits to the source according to its update trigger. Assigning `editor.Document` loads that exact snapshot, uses its reading dialect for subsequent edits, and resets selection and undo history. Use `ReplaceSource` for an undoable source edit. A `DocumentChanged` handler can read the committed text, formatting and undo state together.

When a control first publishes a local value over a one-way runtime binding, it keeps the host binding on a private input in the same XAML namescope. `GetBindingExpression` on the public property then returns the forwarding binding. Hosts that inspect the original binding's converter or path should retain their `Binding` instance.

To let writers create lists, headings, quotes and paragraphs in a pipe-table cell, set `options.WriteFeatures |= MarkdownFeatures.HtmlBlocksInPipeTableCells`. The GitHub profile already displays existing cell blocks and allows text corrections. Clear the flag from `ReadFeatures` to use ordinary inline cells. Both pipe tables and HTML must be enabled for structured cells. The Gallery's **Blocks in pipe cells** setting demonstrates all three modes.

By default, the editor and viewer honor HTML `align` on divs, paragraphs, and headings. To enable the editor's **Paragraph > Block alignment** menu, set `options.WriteFeatures |= MarkdownFeatures.BlockAlignment`. To display the same source with the host's default alignment, clear `BlockAlignment` from `ReadFeatures`. Table column alignment has its own commands.

The GitHub profile recognizes single- and double-tilde strikethrough and Unicode emoji shortcodes such as `:rocket:`. Copy as Markdown preserves the original alias. Clear `EmojiShortcodes` from `WriteFeatures` to keep newly typed aliases literal while reading existing ones. The same flag controls emoji independently when `ToolkitExtensions` is enabled.

Install `JPSoftworks.DesktopToolkit.Controls.Markdown.GEmojiSharp` and set `options.EmojiProvider = new GEmojiSharpProvider()` to enable the GitHub catalog, including image-only names such as `:shipit:`. The Gallery uses this provider. Unicode uses the system font. Emoji artwork follows the surrounding font size and bypasses `MeasureImage`. It copies as its shortcode and displays the literal alias if loading fails. Handle `OpenImageAsync` to serve your own bytes. The request identifies the authored alias in `Image.EmojiShortcode`. [Provider usage](https://desktoptoolkit.jiripolasek.com/components/markdown-gemojisharp/)

Implement `IMarkdownEmojiProvider.Resolve(string shortcode)` for a custom catalog. The argument includes both colons. Return `MarkdownEmoji.FromUnicode(...)`, `MarkdownEmoji.FromImage(...)`, or null to try the built-in Unicode mapping. Keep lookups local, stable and thread-safe. Assigning a new provider reparses the editor and any viewer bound to text. A viewer given a snapshot keeps that snapshot's provider.

`editor.SetBlockAlignment(TextAlignment.Center)` updates the nearest supported HTML block. On a top-level Markdown paragraph or heading it wraps the original Markdown in a div. Left, center, and right are supported. Pass `null` to remove the explicit alignment and inherit from the containing block. Each change can be undone in one step.

`Theme` is a WinUI `ResourceDictionary`. The canvas and viewer share brush keys such as `BodyForeground`, `LinkForeground`, `TableBorderBrush`, `TableAlternateRowBackground`, and `CodeBlockBackground`. The same metrics and alert icon templates apply to both controls. Use `ThemeDictionaries` for light, dark, and high contrast. Local `RenderResources` overrides shared theme entries. Replace `options.Theme` to switch themes or call `options.RefreshTheme()` after editing the dictionary in place.

In the Gallery, change **Footnotes** to try both policies on an open document. Choose **Journal theme** from the toolbar overflow to apply the sample's light and dark brushes.

## Respond to a failed operation

The editor and viewer keep the original Markdown available when a block cannot be displayed. The editor attempts a literal insertion for failed input and can switch to a multiline source view if the canvas fails repeatedly. A host can use the built-in notices or provide its own.

```csharp
configuration.ShowRecoveryNotifications = false;
editor.Failed += (_, args) =>
{
    var issue = args.Diagnostic;
    System.Diagnostics.Debug.WriteLine($"{issue.Code} {issue.Operation} {issue.Recovery}");
};
viewer.DiagnosticsChanged += (_, _) => UpdateIssues(viewer.Diagnostics);
```

`UpdateIssues` is a host callback. Each control keeps up to 64 distinct diagnostics for its current revision. Optional source ranges use UTF-16 offsets. The event includes the exception type when available and omits its message and the source.

After correcting a renderer or restoring image access, call `RefreshRendering()` on each affected control. This retries failed images as they become visible, keeps loaded images and pending requests, and leaves undo history intact. A provider that fails again produces a new diagnostic. [Recovery tests](https://github.com/jiripolasek/DesktopToolkit/blob/main/components/Markdown/tests/App.Recovery.cs)

## Host selections and toolbars

Read `editor.Selection` before opening a host command. Its `Document`, `AnchorSourceOffset`, and `ActiveSourceOffset` identify both ends in the committed Markdown. The active end is the caret. `SourceStart` and `SourceLength` give the normalized UTF-16 range in either direction. Subscribe to `SelectionChanged` to follow caret moves, direction changes, and document revisions.

```csharp
MarkdownSelection saved = editor.Selection;
await ShowCommentDialogAsync();
if (editor.TrySetSelection(saved))
{
    editor.FocusDocument();
}
```

Restoring also works on a read-only editor. The call reveals the active end and lets the host decide when to return focus. It returns false if the document has changed, either endpoint is in hidden front matter, or keyboard input is pending. To select a known source range, pass `new MarkdownSelection(editor.Document, anchorSourceOffset, activeSourceOffset)`. Offsets count UTF-16 code units. The editor maps them to visible caret positions. Keep the captured object when restoring a selection across empty cells or restoring Select All.

Read `editor.Formatting` on `FormattingChanged` to update a toolbar. Use `BlockKind` for the block at the active end and `ParagraphStyleName` for its localized label. `HeadingLevel` is 1 through 6 for headings and 0 elsewhere. `ListStyle` identifies unordered, ordered, and task items, including when the caret is in a nested code block. `CodeLanguage` returns the declared identifier, such as `cs` or `mermaid`, or null for unlabeled code and prose.

The toolbar identifies a section summary with `MarkdownBlockKind.CollapsibleSection`. Within a section, `Formatting.CollapsibleSectionOpenByDefault` reports its authored `open` attribute. It is null outside a section. Expanding a section to read it does not edit that attribute.

Formatting, insertion, selection and history commands report whether they applied a change. `TrySetSelection` reports whether the supplied range was accepted, including an already-current range. Await `PasteAsync()` for rich clipboard content or `PastePlainTextAsync()` for literal text. Both return true only when the document was edited.

## Limit formatting in a composer

Set `MarkdownEditor.MaxContentWidth` to limit the text column to a reading width, such as 880 for a GitHub README look. `MarkdownViewer.MaxContentWidth` does the same for the viewer. The column stays centered and the gutter follows it. Compact editors ignore the limit.

Set MarkdownEditor.IsCompact to give a message field a small, even horizontal margin. Tab and Shift+Tab follow the surrounding controls. Enter supports multiline drafts, and lists keep their bullets and nesting. Set the formatting policy independently to choose which styles people can add.

```csharp
var composerOptions = new MarkdownConfiguration
{
    FormattingPolicy = new MarkdownFormattingPolicy(
        MarkdownTextFormat.Bold | MarkdownTextFormat.Italic | MarkdownTextFormat.InlineCode,
        MarkdownBlockFormatOptions.BulletedLists | MarkdownBlockFormatOptions.OrderedLists),
    WriteFeatures = MarkdownFeatures.None,
    PasteOptions = MarkdownPasteOptions.BrowserFormatting,
};
composer.IsCompact = true;
composer.Configuration = composerOptions;

// A sent message keeps its own revision as the next draft is edited.
sentBubble.Document = composer.Document;
composer.LoadSource(string.Empty);

// Use an independent reader for incoming Markdown.
assistantBubble.Text = replyMarkdown;
```

`FormattingPolicy` applies to formatted commands, keyboard formatting, typed block markers, browser HTML and pasted Markdown. `Formatting.AvailableFormats` reflects the selection and the policy. `ActiveFormats` can still report a style from an opened file. Clipboard range transfer, optional syntax, link handling and image loading retain their individual configuration settings.

To remove disallowed styles from an imported draft or an export, call `MarkdownFormatting.StripDisallowed(source, composerOptions)`. It returns Markdown, preserves allowed formatting and keeps literal code readable when its formatting is removed. To offer cleanup as an undoable editor action, pass that result to `composer.ReplaceSource`. Opening a document or changing the policy keeps the original markup.

The Gallery's **Markdown viewer > Chat messages** example uses a virtualizing WinUI list, a local Send action, and a fresh editor history for each draft. The host owns delivery and can update the active reply's viewer as text arrives. Each new text revision incurs Markdown parsing and layout. Hosts streaming responses can combine incoming chunks before assigning the visible reply. [Chat example](https://github.com/jiripolasek/DesktopToolkit/blob/main/components/Markdown/samples/Examples/MarkdownChatExample.xaml.cs)

## Find and Replace

Ctrl+F opens Find on either control. Ctrl+H opens Replace in an editable document. F3 and Shift+F3 navigate results. A host can open the same UI with `editor.ShowFindBar(replace: true)`, or set `configuration.IsFindBarEnabled = false` and build its own.

After changing the app language, call `ToolkitLocalization.InvalidateStringResources()`. In builds newer than preview.6, the open Find bar updates its labels, tooltips and match count while keeping the query, replacement text and selection.

```csharp
var options = MarkdownSearchOptions.WholeWord;
var match = editor.FindNext("station", options: options);
if (match is not null)
{
    editor.RevealMatch(match);
    // The preview displays editor.Document.
    viewer.RevealMatch(match);
}

int changed = editor.ReplaceAll("station", "site", options);
if (changed > 0)
{
    editor.Undo();
}
```

`FindAll` returns matches in reading order. `FindNext` and `FindPrevious` accept a previous result and a `wrap` argument. `ReplaceMatch` changes just one result. Search the new revision after any edit. Searching includes folded text and table cells and follows the control's metadata visibility setting. [Search tests](https://github.com/jiripolasek/DesktopToolkit/blob/main/components/Markdown/tests/App.Search.cs)

The editor and viewer use the same Win2D layout and drawing code. At the same content width, a shared theme gives them matching text wrapping, heading sizes, block spacing, image sizes, and table geometry. The editor adds a caret and editing adorners. Hosts can choose different code headers and front matter visibility for each mode. In the viewer, Tab and Shift+Tab select links, and Enter opens the selected link through the host's link handler. The viewer has 16 DIPs of padding on all sides. The standard editor reserves another 22 DIPs on the left for block handles, so a viewer of the same outer width has more room for text. Set `Padding` in a `MarkdownViewer` style to change those insets independently of your application's `MarkdownEditor` style.

For a chat bubble, set `Padding="0"` on the viewer and apply the bubble padding to its parent. After its first Win2D layout, short prose fits its widest line and starts at the same left edge as the author label. A stretched viewer uses the width its parent assigns. When the parent offers unlimited width, the window width supplies the wrapping limit. Tables, rules, percentage-width images, alert and code headers, and virtualized documents use the available text column.

When a vertical `ScrollViewer` or `ScrollView` has a finite viewport and offers its content unlimited height, the viewer grows to its full document height and the page handles scrolling. This works through a vertical `StackPanel`. A height limit on the viewer or its containing panel gives the viewer its own scrollable area. In an unbounded layout without a usable vertical scroll host, the viewer uses the window height. [Viewer sizing tests](https://github.com/jiripolasek/DesktopToolkit/blob/main/components/Markdown/tests/App.ViewerCanvas.cs)

Large documents automatically lay out text around the viewport. A positive `ViewportRenderingThreshold` also enables windowed layout at the specified source length. Registered block extensions and `BlockRendering` can supply native elements inside the same canvas. [Viewport rendering tests](https://github.com/jiripolasek/DesktopToolkit/blob/main/components/Markdown/tests/App.BlockViewport.cs)

Matches expose `SourceStart` and `SourceLength` in the searched snapshot. Slice the original source with `Substring(match.SourceStart, match.SourceLength)`.

## Win2D document editor

A custom viewer template needs a stretched `Grid` named `PART_Surface` for the document. Add a `Grid` named `PART_FindHost` above it to host the built-in Find bar.

`MarkdownEditor` draws the document, caret, selection, images and tables on one native Win2D surface.

### Editor backgrounds

For a document workspace or a form field, merge the optional styles after `XamlControlsResources` in your app or page resources.

```xml
<ResourceDictionary Source="ms-appx:///JPSoftworks.DesktopToolkit.Controls.Markdown/Themes/MarkdownEditorStyles.xaml" />
```

```xml
<controls:MarkdownEditor Style="{StaticResource WorkspaceMarkdownEditorStyle}" />

<controls:MarkdownEditor
    Height="120"
    IsCompact="True"
    Style="{StaticResource FormMarkdownEditorStyle}" />
```

- **Workspace** keeps the focused input brush even when focus moves to another control. Set `Background` to keep a custom document color instead.
- **Form** uses the WinUI `TextBox` and `RichEditBox` fills and borders for idle, pointer-over, focused and disabled states. `IsCompact` is optional and lets Tab move through the form.
- **Without either style**, the editor keeps its original behavior. It shows the host's `Background` when idle and uses `TextControlBackgroundFocused` while editing.

The styles leave font size and `RenderResources` alone. Override `TextControlBackgroundFocused` in `MarkdownEditor.Resources` for a single editor. Set `MarkdownEditor.MenuOwner` on a host flyout or command bar to keep the focused appearance while its menu is open.

### Editor templates

The editor template hosts the editing surface in a stretched `ContentPresenter` named `PART_DocumentPresenter`. Add a second presenter named `PART_OverlayPresenter` above it to position the built-in Find bar separately. With only the document presenter, the editor overlays Find there. The default chrome uses the `DocumentFocused` and `DocumentUnfocused` visual states. The form template adds an optional `Border` named `PART_FieldChrome` to enable `DocumentPointerOver` and `DocumentDisabled`. Replacing the template preserves the document, selection and undo history.

### Editing a document

Click an image to reveal its corner grip and properties button. Drag the body to move the image or the corner to resize it. Double-click the image or choose **Image properties** from its context menu to edit its address, alternative text, title, width, and height. Width accepts pixels or a percentage. Leaving one dimension empty preserves the original proportions. Sizing a Markdown image writes an HTML `img` tag. **Reset image size** clears the dimensions. These commands also work in table cells.

Enter creates a paragraph at the caret. At the end of a heading it starts body text. The first picker in the Gallery toolbar shows the current paragraph style. Use it for headings and quotes. Choose **Lists** for bullets, numbering, and tasks. Choosing a different list type converts every item on that list level, as in a word processor, while nested levels keep their own type. Choosing the active list style again returns only the selected items to body text. In an empty paragraph, type `-`, `+`, or `*` to start a bulleted list, then type the first item. A space after the marker is optional. Enter creates the next item. Tab nests it under the preceding item, and Shift+Tab moves it up one level. Both work before you type a label and move any children with the item. Enter, Backspace, or Delete on an empty item returns to body text. Backspace and Delete also clear an empty quote or fenced block.

With focus in the formatted document, use these shortcuts on the paragraphs in the selection, or on the paragraph at the caret. The **Paragraph style** and **Lists** menus show them beside their commands.

| Shortcut | Block style |
| --- | --- |
| Ctrl+Alt+0 | Body paragraph |
| Ctrl+Alt+1 through Ctrl+Alt+6 | Heading 1 through Heading 6 |
| Ctrl+Shift+7 | Numbered list |
| Ctrl+Shift+8 | Bulleted list |
| Ctrl+Shift+9 | Task list |
| Ctrl+Shift+Q | Block quote |

The heading, list, and quote shortcuts toggle. Blocks without the style get it first, and once every selected block has it, the same shortcut returns them all to body text in one undo step. A different heading level replaces the current one. Ctrl+Alt+0 always sets body text. Blocks that cannot take a style, such as code blocks and tables, are skipped. A selection that ends at the start of a paragraph leaves that paragraph alone. `SetHeadingLevel` never toggles. AltGr (right Alt) does not trigger these shortcuts, so it still types characters such as ~ and `.

### Customize shortcuts

`MarkdownEditor.Shortcuts` holds the shortcut of every editor command, such as headings, lists, bold, links, and Find. Assign a `MarkdownShortcut` to rebind a command, or call `Clear` to remove its shortcut so the key reaches the host. Assigning a key that another command uses moves it. `Reset` restores `MarkdownEditorShortcuts.Defaults`. A shortcut needs Ctrl unless its key is a function key. Built-in menus read their labels from the table, and `GetText` gives the same text for host menus. `ExecuteCommand` runs a command without its shortcut, for host accelerators and buttons. Text editing keys, such as arrows, Enter, Tab, clipboard, undo, and redo, are not part of the table.

```csharp
editor.Shortcuts.Clear(MarkdownEditorCommand.Find);
editor.Shortcuts[MarkdownEditorCommand.Heading1] = new(VirtualKey.Number1, VirtualKeyModifiers.Control | VirtualKeyModifiers.Shift);
menuItem.KeyboardAcceleratorTextOverride = editor.Shortcuts.GetText(MarkdownEditorCommand.Heading1);
```

To change a GitHub alert, right-click its title or body and choose **Alert type**, or press **Shift+F10** inside it. Choose **Note**, **Tip**, **Important**, **Warning**, or **Caution**. **Block quote** removes the alert title and keeps the quoted contents. The paragraph-style button also offers these choices and can turn a body paragraph or an ordinary quote into an alert. Hosts can call `MarkdownEditor.SetAlertKind` and read `Formatting.AlertKind` and `Formatting.CanChangeAlertKind`.

At the start of a list item, type `[ ]` or `[x]` followed by Space to create a checkbox. Click the checkbox to toggle it without moving the caret or scrolling back to it. With the caret in a task, press **Ctrl+Space** to check or uncheck it. **Task complete** in the **Lists** menu and the **Shift+F10** context menu shows the current state. Type a label such as `(Optional) Open a followup issue` normally. The editor saves the opening parenthesis as `\(` for GitHub. Pasting a Markdown checklist into an empty body paragraph keeps its checkboxes. [GitHub task lists](https://docs.github.com/en/get-started/writing-on-github/getting-started-with-writing-and-formatting-on-github/basic-writing-and-formatting-syntax#task-lists)

Double-click a word to select it. Hold the second click and drag to extend the selection by whole words. Click a third time in the same spot to select its entire paragraph, including wrapped lines. In a list or table, the selection stays within the current paragraph or cell. In a code block, a triple-click selects one line of code. Drag through text to select a range. Drag the selection to move it, hold Ctrl to copy it, or press Escape to cancel. Each drop is one undo step.

To copy into Excel, right-click a cell and choose **Copy table**, or choose **Copy row** or **Copy column** from its row or column menu. For a smaller rectangle, select from one corner cell to the opposite corner and press Ctrl+C. Excel receives separate cells, including multiline values. A cell containing only a link stays clickable in Excel. When a sentence contains a link, Excel keeps the sentence as text and Word keeps the link on its original words. A selection within one cell copies only the highlighted text.

Ctrl+V preserves supported formatting from a browser. In an existing Markdown or HTML table, an Excel range replaces cell values starting at the current cell. A rectangular Markdown pipe table grows to fit. In an ordinary paragraph, pasting multiple Excel cells creates a table with the first row as its header. One undo restores the source and original selection. A range that crosses a merged cell or the edge of an HTML table shows an explanation. Ctrl+Shift+V always pastes literal text.

All paste options are enabled by default. A host that wants to fill existing cells within fixed table bounds and paste ordinary text from browsers can set `configuration.PasteOptions = MarkdownPasteOptions.TableRanges;`. Link and image resolution still use the host's resource policy. [Clipboard interop tests](https://github.com/jiripolasek/DesktopToolkit/blob/main/components/Markdown/tests/App.ClipboardInterop.cs)

Select words in one paragraph or table cell and paste an HTTP or HTTPS address to turn them into a link. Set `ShouldLinkOnPaste` to choose which addresses become links. The callback receives the authored address, the document URI and the resolution for that host. A selection covering an existing link label updates its destination. Ctrl+Shift+V pastes the clipboard text as a replacement. Inline code and fenced code also use text replacement. Undo restores the original Markdown and selection.

Choose **Insert** > **Footnote** in the Gallery toolbar or **Insert footnote** from the context menu to add a reference at the caret and start writing its note. You can also type `[^survey]` in the text and `[^survey]: Your note.` in a separate paragraph. Ctrl+click a superscript to edit its definition. The viewer numbers notes by first reference and collects them at the bottom. Each return link goes back to the particular reference that you followed. [GitHub footnotes](https://docs.github.com/en/get-started/writing-on-github/getting-started-with-writing-and-formatting-on-github/basic-writing-and-formatting-syntax#footnotes)

Apply **Bold**, **Italic**, **Underline**, or **Inline code** to selected text or turn them on before typing. Use Ctrl+B, Ctrl+I, Ctrl+U, or Ctrl+E, respectively. Press Ctrl+E again to resume ordinary text. The editor saves code spans with backticks in Markdown and `<code>` in HTML blocks. **More text formats** offers strikethrough, superscript, and subscript. The buttons follow the caret and selection. A host can use the editor's `Formatting` property and `FormattingChanged` event to build its own toolbar. Superscript, subscript, and underline use GitHub's `<sup>`, `<sub>`, and `<ins>` tags. Both the canvas editor and the viewer display them in prose, link labels, and table cells. Copying a formula as plain text keeps the original characters.

The canvas editor and `MarkdownViewer` display HTML `<ul>` and `<ol>` lists with nested items, links, and inline formatting. Numbered lists honor `start`, `reversed`, `type`, and item-level `value`. Enter splits an item, Shift+Enter adds a line break, and Tab or Shift+Tab changes its nesting. The item grip moves its children with it. Enter on an empty final item moves up one level or leaves the outermost list.

Choose **Lists** > **Definition list** to use the current paragraph as a glossary term. The GitHub README format writes HTML `<dl>`, `<dt>`, and `<dd>`. Terms and rich descriptions stay on the document surface. Enter moves from a term into its description. Enter inside a description starts a paragraph. Enter on its empty final paragraph starts the next term, and Enter on an empty new term leaves the list. Shift+Enter adds a line break. **Add another term** and **Add another description** extend the same entry. Drag its grip to move its terms and descriptions together.

Add `MarkdownFeatures.DefinitionLists` to `ReadFeatures` to recognize definitions introduced by a colon or tilde on the line after a term. Add the same flag to `WriteFeatures` to create new lists in this format. Existing HTML entries keep their HTML spelling. A viewer assigned an editor's `Document` inherits the snapshot's dialect. To create a standalone snapshot, use `MarkdownDocumentSnapshot.Parse(text, MarkdownFeatures.GitHub | MarkdownFeatures.DefinitionLists)`.

The editor uses an empty `<span></span>` to preserve a blank term or continuation paragraph in a Markdown definition list when you save. Typing in that field replaces the empty span.

```markdown
Transect
Survey route
:   A fixed route walked on each visit.

    Record the conditions before starting.
```

In a table, use Up and Down for visual lines and rows, Tab between cells, and Shift+Enter for an inline break. Enter moves to the cell below, or starts a paragraph below the last row. The cell with the caret has an accent edge. A selection that runs from one cell into another covers the rectangle of cells between them: the accent edge surrounds the whole rectangle, the other cells get a light tint, and the caret's cell stays clear. Copy takes those cells. Point at a cell to show its row and column handles, and a (+) on the table edge at the nearest row and column boundary. Point at a (+) to mark its boundary across the table, and click it to insert a row or column there. Click a handle to insert, delete, or move, or drag it to reorder. The same commands are available at the caret with Shift+F10. A pipe table keeps its header row and at least one column. HTML table moves preserve spans and row groups. In fenced code, Enter adds a code line. Ctrl+Enter inserts a body paragraph after the current block.

Point at a block to reveal its six-dot move handle in the left gutter. Headings show their level beside the handle when the caret is in the heading. Top-level HTML elements written one after another without blank lines, such as a README header, get one handle each. A table's handle sits on its upper-left corner. Its row and column handles sit on the edges of the cell's row and column. Drag a block handle to the insertion line between siblings. Click a block handle to select its block, and click again to select the enclosing block, such as the list around an item; the clicks cycle back to the start. Right-click a block handle, or press Enter on it, for selection and move commands. Row and column handles open their commands on click. Each move is one undo step.

Drag the six dots to move a list item with its children. Move the pointer sideways while dragging to choose the level: to the right to nest the item under the item above, starting a sublist if needed, and to the left to move it out of a sublist it ends. Dragging sideways on the item's own row indents or outdents it in place. The insertion line shows the level. Rest the pointer on the six dots, or in their column, to open a breadcrumb above them that names every block containing the row, outermost first, with the six dots' block highlighted. Point at a level to outline its block, click it to select that block, drag it to move that block, or right-click it for its commands. The six dots and the breadcrumb stay in place while you click, so you can step through the levels. Press Escape to cancel a drag. The item menu also offers **Select entire list**.

In the Gallery sample, choose **Edit Markdown source** at the right edge of the formatting toolbar to edit raw Markdown in the document area. **Apply changes** records one undo step. **Cancel** returns to the formatted document.

```xml
<controls:MarkdownEditor
    xmlns:controls="using:JPSoftworks.DesktopToolkit.Controls"
    Height="440"
    DocumentUri="https://example.org/project/README.md"
    Text="{x:Bind ViewModel.Markdown, Mode=TwoWay}" />
```

Set `IsReadOnly` to read the same layout. `Document` exposes the blocks, inlines and heading outline for the committed revision. Pass one of its headings to `ScrollToHeading` to navigate. Use `LoadSource` when opening a file to reset selection and undo history, including when two files have identical text. Use `ReplaceSource` to apply a source edit as one undo step. Link and image dialogs are available through `EditLinkAsync` and `EditImageAsync`. `InsertTable` places the caret in the new table. The **Markdown editor** Gallery page includes these commands and can open a local README with relative images.

The canvas displays GitHub task items, alerts, fenced code, inline formatting, links, pictures, pipe tables and common README HTML. HTML table cells support `rowspan`, `colspan`, rich text and breaks. The editor keeps the original markup and edits the affected source ranges. Each fenced `MarkdownBlock` exposes its language, arguments and body, including Mermaid diagrams shown as editable code.

To render [LaTeX equations](../../Markdown.Math/src/README.md#installation) in builds newer than preview.6, reference the optional Markdown.Math package and set `MathRenderer = new MarkdownMathRenderer()` on the shared configuration before loading text. The editor reveals the source of the active inline equation. Use `editor.TryInsertBlock("math")` to insert a display equation. Existing configurations leave dollar syntax alone.

To render Mermaid diagrams, [install the optional Markdown.Mermaid package](../../Markdown.Mermaid/src/README.md#installation) (**preview.6 or later**). Add `MermaidBlockExtension.Create()` to `BlockExtensions` before loading the document. The editor shows the diagram below the source. The viewer keeps the code header and falls back to selectable code when a diagram cannot render. Both controls can expand a scaled-down diagram for zooming and panning.

Set `CodeHighlighter = new MermaidCodeHighlighter()` to color the source and add Mermaid to the language picker. Use `new MermaidCodeHighlighter(new LexillaCodeHighlighter())` to include Lexilla's languages too.

Use a local `RenderResources` dictionary to customize the canvas. Brush keys include `BodyForeground`, `LinkForeground`, `TableBorderBrush`, `TableAlternateRowBackground`, `CodeBlockBackground`, `SelectionBackground`, `SelectionForeground` and `TipForeground`. Call `RefreshRendering` after changing a brush in place. The renderer does not support arbitrary HTML layout.

The editor puts 16 DIPs between ordinary blocks, 24 before headings, and 4 between list items. Set `ParagraphSpacing`, `HeadingSpacing`, and `ListItemSpacing` to change those gaps. The default list indent is 16 DIPs per level. The editor and viewer share `HeadingRuleBrush`, `HeadingRuleThickness` (1 DIP), and `HeadingRulePaddingScale` (0.3 times the heading font size) for H1 and H2. Set `HeadingRuleThickness` to zero to remove the divider and its padding in the editor. While editing inside a div, `ContainerOutlineBrush` draws a dashed outline around its contents.

In both controls, a quote has a rail one quarter of the body font size wide and one body font size of padding on each side of its contents. Alerts add 8 DIPs above and below the block. The title icon and label share a row with 16 DIPs before the body. Override `QuoteRailWidth`, `QuoteInset`, `AlertVerticalPadding`, or `AlertTitleSpacing` to tune these dimensions. Use `AlertIconSize` and `AlertIconSpacing` for the icon, or supply a template such as `WarningIcon`.

## Editing code blocks

Fenced code, indented Markdown and HTML preformatted blocks support inline editing. Tab advances to the next tab stop. With a selection, Tab indents all touched lines and Shift+Tab removes one level. Enter continues the line's leading whitespace, including inside lists and quotes. Ctrl+Enter moves into prose after the enclosing block. Each indentation or line break uses one undo step. Set `MarkdownConfiguration.EditorCodeTabSize` to choose the number of columns per tab stop. The default is four.

Set `MarkdownConfiguration.CodeFenceStyle` to `MarkdownCodeFenceStyle.Backtick` to generate backtick fences when editing indented code or pasting preformatted HTML. The default is `MarkdownCodeFenceStyle.Tilde`. Either choice lengthens the fence when its contents include a potential closing delimiter. Editing a fence already in the document keeps its original character.

## Code block headers

Use `EditorCodeBlockHeader` and `ViewerCodeBlockHeader` on a shared `MarkdownConfiguration` to choose the presentation independently. The editor shows the authored language by default, including in read-only mode. The viewer also shows a right-aligned **Copy** button. Writable unlabeled code shows **Plain text** when its language header is enabled. Read-only unlabeled code shows only an enabled Copy control. With neither element visible, the body takes the full space.

```csharp
var configuration = new MarkdownConfiguration
{
    EditorCodeBlockHeader = MarkdownCodeBlockHeaderOptions.None,
    ViewerCodeBlockHeader = MarkdownCodeBlockHeaderOptions.Language | MarkdownCodeBlockHeaderOptions.CopyButton,
};
```

**Word wrap** (preview.6 or later) is an editor-only option, on by default. Turn off **... > Word wrap** in a code header or set `editor.WrapCodeLines = false` to keep long code lines on one row. Each wide block outside tables has its own horizontal scrollbar and supports Shift+wheel.

**Line numbers** (preview.6 or later) apply to code blocks outside tables. Each block starts at 1. Wrapped continuations and rendered diagrams have no numbers. The editor and viewer keep separate settings even when they share the same document and configuration. Changing either setting leaves the Markdown source and undo history unchanged.

- `ShowCodeLineNumbers` controls whether numbers appear. It defaults to `false` on both controls.
- `CanToggleCodeLineNumbers` lets users choose **... > Line numbers** when a code block has a visible header. It defaults to `true` on the editor and `false` on the viewer. Enabling it does not add a header.

For example, the host can keep line numbers on in the editor and let readers choose whether to show them in the viewer.

```csharp
editor.ShowCodeLineNumbers = true;
editor.CanToggleCodeLineNumbers = false;
viewer.CanToggleCodeLineNumbers = true;
```

Click the language or choose **Code language** from the code body's context menu. Select a language or enter a custom identifier. Highlighters can expose suggestions and aliases through `IMarkdownCodeHighlighter.Languages`. Hosts can call `MarkdownEditor.SetCodeLanguage` for the block at the caret. Changing a language or an alert type from its title preserves the body and takes one undo step.

Copy writes the code body as plain text, preserving indentation and internal blank lines. Headers stay outside text selection. A viewer block factory that supplies a diagram owns its complete presentation. A host can set `CopyCode` to handle the button and return `true` after copying successfully. The Gallery's live preview sample lets you try each combination.

## Offer a source view

Open the current `Text` in a multiline source editor. Read `editor.Selection.ActiveSourceOffset` to position its caret. Apply the edited Markdown with `ReplaceSource` for one-step undo and call `SetCaretFromSourceOffset` to return to the corresponding position. [Gallery editor sample](https://github.com/jiripolasek/DesktopToolkit/blob/main/components/Markdown/samples/Examples/MarkdownEditorExample.xaml.cs)

## Read a document

`MarkdownViewer` uses GitHub README typography and spacing by default. The first two heading levels have a divider. Quotes have a rail, and GitHub alerts have a colored title, rail, and Octicon. Inline code has a shaded background. Fenced and indented code share a rounded panel, preserve literal text, and wrap to the available width. Prose, code and table cells share one selectable canvas. Pipe tables wrap cell content to the available width and preserve inline formatting, alternating body rows, and column alignment. A linked image opens its destination. The viewer reads image widths and heights from HTML tags in prose, pipe tables, and HTML table cells. Percentage widths follow the available space in the document or table cell. [GitHub Markdown styles](https://github.com/primer/css/tree/main/src/markdown)

In both controls, only `<summary>` reserves space for the disclosure arrow. Lists inside an expanded `<details>` section align with surrounding lists at the same nesting level.

Set `DocumentUri` to the document URI or a directory URI ending in a slash to resolve relative addresses. Links support HTTP, HTTPS, email, and GitHub-style heading fragments within the document. Images support HTTP, HTTPS, packaged assets (`ms-appx`), and local images with an explicit local file base.

```xml
<controls:MarkdownViewer
    xmlns:controls="using:JPSoftworks.DesktopToolkit.Controls"
    DocumentUri="https://example.org/docs/"
    Text="{x:Bind ViewModel.Markdown, Mode=OneWay}" />
```

### Edit while images load

In builds newer than preview.6, the editor draws a loading indicator inside each image's existing bounds. Select a failed image and press **Shift+F10**, or right-click it, then choose **Retry**. Retrying preserves the source and undo history. If the image changes size during a resize gesture, the editor cancels that gesture. Drag again to resize the loaded image.

To reserve space before the image arrives, provide the original dimensions and opt in on the editor. This keeps the caption in place while you type.

```csharp
var photo = new MarkdownImageMetadata(new Windows.Foundation.Size(4000, 3000));
editor.Configuration = new MarkdownConfiguration
{
    GetImageMetadata = image => image.Url == "photo.jpg" ? photo : null,
};
editor.UseImageMetadataForLayout = true;
```

The default is false, even when a viewer shares this configuration. Once the image loads, the editor uses its actual dimensions. Authored sizes and `MeasureImage` still apply. The editor requests originals for document images and ignores viewer preload, timeout and bitmap limits.

Try **Markdown editor > Editing while a photo loads** in the Gallery. Choose **Restart**, then click the text below the photo and type while it loads. Compare **Reserve photo space** on and off. Turn on **Fail first request** to try **Retry**.

### Preload images in the viewer

Image placeholders and preloading require a build newer than preview.6. While a document image loads, `MarkdownViewer` shows three dots. Larger placeholders also show a localized loading label and the alternative text. An unsized image in its own paragraph initially occupies up to 208 by 48 DIPs. Supply both dimensions in an HTML `img` tag or return a size from `MeasureImage` to reserve the final space. A failed request shows a warning icon and, where space allows, an **Image unavailable** message. UI Automation clients can query the image's `ItemStatus` separately from its alternative text and listen for changes as the request completes or fails.

By default the viewer requests images as they enter the viewport. The viewer skips images with zero display width or height, including when `MeasureImage` returns zero for a potential preload outside the layout window. If your `MeasureImage` callback needs the image dimensions, return `layout.DefaultSize` while they are unknown. Link icons load when their own bounds enter the visible area.

For image-heavy documents, enable preloading on the viewer.

```xml
<controls:MarkdownViewer
    Height="420"
    IsImagePreloadingEnabled="True"
    ImagePreloadDistance="1.5"
    Text="{x:Bind ViewModel.Markdown}" />
```

`ImagePreloadDistance` is the number of viewport heights to look above and below the visible area. It defaults to 2 and accepts finite, nonnegative values. In this example a 420-DIP viewport gives the viewer 630 DIPs of extra range on each side. When the document scrolls with a parent page, the viewer uses the parent viewport height even if only a few lines are visible. A fully hidden viewer makes no requests. Zero or `IsImagePreloadingEnabled="False"` disables preloading.

The viewer prioritizes visible images, then preloads up to two nearby images at a time. It favors images ahead of the current scroll direction, nearest first, and can still use spare slots behind you. A completed preload frees a slot when the bitmap fits in the offscreen limit or comes into view. Previously displayed images in the cache and failed requests do not use preload slots. An evicted image can preload again when it reenters the range. For paragraphs outside the measured layout, the whole estimated paragraph must fit in the preload range. Preloading can call `ResolveResource` and `OpenImageAsync` or start network access before you scroll. Link icons, emoji artwork and the editor do not preload.

Changing the viewport or preload range cancels obsolete requests. An image that was visible can finish its first load up to one viewport away if no other request needs its slot. When a higher-resolution request leaves the viewport, the viewer cancels it and applies the offscreen bitmap limit to the existing thumbnail. A preload that comes into view continues without a second request. If a preload failed because of a temporary connection error or timeout, the viewer retries once on reveal.

Use the retry button on a warning to reload that image, or choose **Retry** from its context menu. If you scroll a focused retry button out of view, focus returns to the document without moving the page back. A small inline warning acts as the retry button unless the image is linked. Selecting a linked badge follows its link. `RefreshRendering()` clears all failures so images can retry when they are visible or within preload range. Every attempt follows the same image policy and concurrency limit.

**Upgrading from preview.6 or earlier.** The new limits also apply to existing `OpenImageAsync` providers, even when preloading is off. Requests now time out after 30 seconds, including time spent waiting for user consent. Increase `ViewerImageLoading.Timeout` or set it to `System.Threading.Timeout.InfiniteTimeSpan` in C# to disable the viewer timeout. Scrolling away can cancel a request, and the viewer may request an evicted image again. Honor the cancellation token and return a fresh stream on each call.

In builds newer than preview.6, declare the configuration in XAML or set it in code. This example lets a provider take up to 90 seconds to fetch and decode an image.

```xml
<controls:MarkdownViewer Text="{x:Bind ViewModel.Markdown}">
    <controls:MarkdownViewer.Configuration>
        <controls:MarkdownConfiguration>
            <controls:MarkdownConfiguration.ViewerImageLoading>
                <controls:MarkdownImageLoadingOptions
                    OffscreenBitmapLimitInBytes="67108864"
                    MaxConcurrentLoads="2"
                    Timeout="00:01:30" />
            </controls:MarkdownConfiguration.ViewerImageLoading>
        </controls:MarkdownConfiguration>
    </controls:MarkdownViewer.Configuration>
</controls:MarkdownViewer>
```

The following C# example shows the defaults. `ViewerImageLoading` applies to document images in `MarkdownViewer`. It has no effect on the editor or link icons. Each configuration starts with its own options. Assign a new `MarkdownImageLoadingOptions` to restore the defaults. Change options on the UI thread.

```csharp
viewer.Configuration = new MarkdownConfiguration
{
    ViewerImageLoading = new()
    {
        MaxConcurrentLoads = 4,
        Timeout = TimeSpan.FromSeconds(30),
        OffscreenBitmapLimitInBytes = 64 * 1024 * 1024,
    },
};
```

The timeout starts when a request leaves the queue and covers fetching and decoding. Finite values range from 1 to 2,147,483,647 milliseconds. A running request keeps its original timeout. `MaxConcurrentLoads` must be at least one and includes preloads. Lowering it lets active visible requests finish.

Return promptly from `OpenImageAsync` and honor its cancellation token. On timeout, the viewer frees the slot and ignores late results. A provider that blocks synchronously or ignores cancellation can continue to consume resources.

`OffscreenBitmapLimitInBytes` limits decoded memory **per viewer**, even when viewers share a configuration. It accepts 0 through 2,147,483,647 bytes and counts four bytes per decoded pixel. Visible images and up to two preloads are outside this limit.

For raster thumbnails the viewer asks Windows to decode at the display size, accounting for screen scale. A 4000 by 3000 photo displayed at 96 by 72 DIPs on a 100% display needs 27,648 bytes of bitmap pixels instead of 48 MB. Local downsampling leaves the download size unchanged. Temporary memory during decoding depends on the image format.

The viewer can also use an authored size, `MeasureImage`, or a fixed `Width`, `MaxWidth` or `MaxContentWidth` to limit decoding. A resizable column with a maximum keeps enough pixels for that maximum. An unconstrained standalone photo keeps its full resolution. Equal image sources share a bitmap sized for their largest use, even when `MeasureImage` gives inline and standalone images different sizes. For an `img` with only a height, widening the column stops triggering requests once the image fits at that height.

Prefer a stable `MaxContentWidth` when you know the widest column. If you change the limit continuously, layout still updates on every change. The viewer keeps drawing the existing bitmap and waits for the requested size to stay steady for 200 ms before fetching more detail. Shrinking back to a size the bitmap covers drops the pending upgrade. First loads and preloads start without this delay. If an upgrade fails, `RefreshRendering()` allows another attempt.

With a limit of zero, the viewer can still hold two preloads. It waits for a slot before fetching more. With a larger limit, completed preloads share the available space with previously viewed images. The viewer evicts the least recently used history first and keeps the image dimensions to avoid shifting the document.

Handle `ImageLoadStatesChanged` on the UI thread and call `viewer.GetImageLoadStates()` for a new snapshot. One notification can cover several changes. Equal `MarkdownImageSource` values share an entry. Unrequested images and requests canceled before their first result are absent, so `snapshot.GetValueOrDefault(image)` returns `NotRequested`. The other states are `Queued`, `Loading`, `Ready`, `Failed`, `TimedOut` and `Evicted`.

When a theme change selects a different `picture` source, the snapshot omits the previous source while the image is offscreen. The viewer shows a loading placeholder while the new source is queued. Switching back before that request starts restores the previous image or warning.

Try **Markdown viewer > Slow image loading** in the Gallery. Turn on **Preload images**, set **Preload distance** to 1 and choose **Restart**. Wait for the lake, then choose **View coast**. Repeat at 2 and 4 to see which pictures are ready before you scroll. The status area shows the last pixel size requested by the viewer. The [sample provider](https://github.com/jiripolasek/DesktopToolkit/blob/main/components/Markdown/samples/Examples/MarkdownImageLoadingExample.xaml.cs) simulates a delay of 1, 3 or 6 seconds per image using local SVGs. Select **Loading and failed** to compare the two states side by side. Select **Coast fails once** or **Coast stalls** to try recovery. Use **60 postcards** to compare request counts with **Offscreen bitmaps** set to **0 MiB** and **64 MiB**.

Choose **Resize a photo** to compare width changes with requests for a bundled JPEG. Drag **Maximum photo width** to the right, pause, then drag back. Choose **Restart** to load the photo at the current width and reset the counters.

### Reserve space and control preloading

Use `MarkdownConfiguration.GetImageMetadata` for dimensions the app already knows. The viewer can reserve the right aspect ratio before a request starts, including while the image is queued. Supply the original pixel dimensions after orientation. Authored width and height and `MeasureImage` still control the displayed size.

```csharp
var photo = new MarkdownImageMetadata(new Windows.Foundation.Size(4000, 3000));
var visibleOnly = new MarkdownImageMetadata(canPreload: false);
viewer.Configuration = new MarkdownConfiguration
{
    GetImageMetadata = image => image.Url switch
    {
        "photo.jpg" => photo,
        "private.jpg" => visibleOnly,
        _ => null,
    },
};
```

This lookup runs synchronously on the UI thread, including during layout. Use in-memory data and return `null` for the defaults. If the original dimensions arrive with a server thumbnail, update your lookup before returning the stream from `OpenImageAsync`. The viewer checks again when decoding it. A known small original needs no higher-resolution request.

`request.IsPreload` tells `OpenImageAsync` why a request started. It stays true if the image scrolls into view while loading. For images that require consent, set `canPreload: false` to skip speculative requests. Returning `null` from `OpenImageAsync` still delegates to the built-in loader. Always authorize access when opening the image.

In **Slow image loading**, try **Photo placeholder** and toggle **Reserve photo space** to compare caption movement. In **Slow connection**, enable **Preload images** and toggle **Load coast only when visible**.

### Request smaller images from a server

`OpenImageAsync` receives optional `DesiredPixelWidth` and `DesiredPixelHeight` hints for viewer images, including preloads, and for link icons. The values already include display scale. A 96 by 72 DIP thumbnail of a 4:3 photo on a 200% display requests 192 by 144 pixels. A photo in a 320 DIP column can request 640 by 0 pixels when only the width is known.

Zero leaves that axis unconstrained. When both values are zero, return the original, as for editing and copying. If your server supports resizing, fit the image within the bounds and preserve its aspect ratio. You can always return the original. The built-in loader leaves URLs unchanged.

When the display stretches an image to a different aspect ratio, the viewer can request a larger thumbnail to keep both dimensions sharp. For example, a square photo stretched to 200 by 20 DIPs on a 100% display needs 200 by 200 source pixels. Supply the original size through `GetImageMetadata` to avoid an extra request while the viewer learns the aspect ratio.

In the viewer, `MeasureImage` sees the original size from `GetImageMetadata` when available. Otherwise it sees the dimensions of the supplied file. A larger display size can trigger a new request. The viewer cancels the upgrade if the current bitmap fits again and keeps it if the provider returns a smaller variant. For an SVG, the viewer can render the retained vector at the larger size without reopening the stream.

### Cache downloads in the app

An evicted image can be requested again when it becomes visible or reenters the preload range. The built-in loader can download it again. The viewer keeps decoded bitmaps in memory and does not save downloaded files.

Here the app owns `imageCache`. Both methods validate the target, check access for the current account and return cached or freshly downloaded bytes. Include the size in cache keys for resized variants. `MarkdownImageRequest` equality includes the dimensions and `IsPreload`. To share the same bytes across visible and preload requests, key the cache by the authorized resource and size.

```csharp
viewer.Configuration = new MarkdownConfiguration
{
    OpenImageAsync = async (request, token) =>
    {
        var size = (request.DesiredPixelWidth, request.DesiredPixelHeight);
        var bytes = size == default
            ? await imageCache.GetOriginalAsync(request, token)
            : await imageCache.GetThumbnailAsync(request, size, token);
        return new MemoryStream(bytes, writable: false);
    },
};
```

Return a fresh readable stream on each call. The control disposes it. Returning `null` delegates to the built-in loader. To reject a request, throw an exception such as `UnauthorizedAccessException`.

### Customize image placeholders

Set either template in `MarkdownViewer.RenderResources` or share it through `MarkdownConfiguration.Theme`. Both receive the authored `MarkdownImageSource`. The viewer keeps control of loading, sizing, accessible status and retry.

```xml
<controls:MarkdownViewer Text="{x:Bind ViewModel.Markdown}">
    <controls:MarkdownViewer.RenderResources>
        <ResourceDictionary>
            <DataTemplate x:Key="ImageLoadingTemplate" x:DataType="controls:MarkdownImageSource">
                <Border Background="{ThemeResource LayerFillColorDefaultBrush}" Padding="8,0">
                    <TextBlock VerticalAlignment="Center" Text="{x:Bind Label}" TextTrimming="CharacterEllipsis" />
                </Border>
            </DataTemplate>
            <DataTemplate x:Key="ImageFailedTemplate" x:DataType="controls:MarkdownImageSource">
                <Border Background="{ThemeResource SystemFillColorCriticalBackgroundBrush}" Padding="8,0,36,0">
                    <TextBlock VerticalAlignment="Center" Text="Could not load image" TextTrimming="CharacterEllipsis" />
                </Border>
            </DataTemplate>
            <Style x:Key="ImageRetryButtonStyle" TargetType="Button" BasedOn="{StaticResource SubtleButtonStyle}">
                <Setter Property="Foreground" Value="{ThemeResource SystemFillColorCriticalBrush}" />
            </Style>
        </ResourceDictionary>
    </controls:MarkdownViewer.RenderResources>
</controls:MarkdownViewer>
```

The viewer looks in `RenderResources` before `Configuration.Theme`. Use a `DataTemplate` for each message and a `Style` targeting `Button` for the retry action. Set `AutomationProperties.Name` in `ImageRetryButtonStyle` to override the default accessible name. Call `RefreshRendering()` after editing a resource dictionary in place.

Use noninteractive content that fits the reserved image size. Leave 36 DIPs at the trailing edge of the failure template for the viewer's retry button. The loading template covers queued and loading images. The failure template covers errors and timeouts. Templates require at least 96 DIPs of width and 20 DIPs of height. Smaller images keep compact indicators. Omit a key to keep its default. In **Slow image loading**, choose **Loading and failed** and switch **Placeholders** to **Custom** to try these overrides.

## Customize the viewer

The viewer and editor use GitHub styling by default. To use WinUI spacing, heading sizes, accent links and neutral code backgrounds, assign `FluentMarkdownResources` to either control. This preset requires a build newer than preview.6.

GitHub body text defaults to 16 DIPs. Fluent uses WinUI's `BodyTextBlockFontSize` (14 DIPs) and keeps the top two headings at 28 and 20 DIPs. To customize the reading size, set `FontSize` on the control. The preset's `BodyFontSize` affects rendering and leaves the control property intact. If you set or clear a local value equal to the existing 16-DIP default at runtime, call `RefreshRendering()` because WinUI does not report a size change.

```xml
<controls:MarkdownViewer Text="{x:Bind ViewModel.Markdown}">
    <controls:MarkdownViewer.RenderResources>
        <controls:FluentMarkdownResources />
    </controls:MarkdownViewer.RenderResources>
</controls:MarkdownViewer>
```

Fluent keeps the control's font, foreground and background. At the default 16-DIP font size, the first two headings use 28 and 20 DIPs. To customize the preset, set individual keys on the dictionary. Clear `RenderResources` to return to the shared theme or GitHub defaults.

```csharp
viewer.RenderResources = new FluentMarkdownResources
{
    ["CodeCornerRadius"] = 6d,
    ["InlineCodeCornerRadius"] = new CornerRadius(2),
};
```

Use the normal WinUI `FontFamily`, `FontSize`, `Foreground`, `Background`, and `Padding` properties for the reading surface. Assign a `ResourceDictionary` to `RenderResources` for element-specific overrides. The viewer and editor look up each key in `RenderResources` first, then in `MarkdownConfiguration.Theme`.

```xml
<controls:MarkdownViewer Text="{x:Bind ViewModel.Markdown}">
    <controls:MarkdownViewer.RenderResources>
        <ResourceDictionary>
            <x:Double x:Key="ParagraphSpacing">10</x:Double>
            <x:Double x:Key="Heading1Scale">1.75</x:Double>
            <Thickness x:Key="CodePadding">12,8</Thickness>
            <FontFamily x:Key="CodeFontFamily">Cascadia Mono</FontFamily>
            <DataTemplate x:Key="TipIcon">
                <SymbolIcon Symbol="Favorite" />
            </DataTemplate>
        </ResourceDictionary>
    </controls:MarkdownViewer.RenderResources>
</controls:MarkdownViewer>
```

| Element | Resource keys |
| --- | --- |
| Inline images | `InlineImageMaxSize`, `TableImageMaxSize` (34 and 20 DIPs by default) |
| [Viewer image placeholders](#customize-image-placeholders) | `ImageLoadingTemplate`, `ImageFailedTemplate`, `ImageRetryButtonStyle` |
| Body | `BodyForeground`, `BodyFontSize`, `BoldFontWeight`, `ParagraphSpacing`, `BodyLineHeight`, `LineSpacingScale` (a 0.5 to 4 multiplier for prose line height) |
| Lists | `ListIndent`, `ListItemSpacing`, `ListBulletIndent`, `ListBulletSpacing`, `ListBulletSymbol`, `ListBulletForeground` |
| List levels starting at 1 | `List1BulletSymbol`, `List1BulletForeground` (replace `1` with the nesting level) |
| Tasks | `TaskCheckBoxSize`, `TaskBackground`, `TaskCheckedBackground`, `TaskBorderBrush`, `TaskMarkForeground` |
| Headings | `HeadingForeground`, `HeadingFontWeight`, `HeadingSpacing`, `HeadingSpacingAfter`, `HeadingLineHeight`, `HeadingRulePaddingScale`, `HeadingRuleThickness`, `HeadingRuleBrush`, `MutedHeadingForeground` |
| Heading levels 1 through 6 | `Heading1Scale`, `Heading1Foreground`, `Heading1FontWeight`, `Heading1Spacing`, `Heading1SpacingAfter`, `Heading1LineHeight` (replace `1` with the level) |
| Quotes and rules | `QuoteInset`, `QuoteRailWidth`, `QuoteForeground`, `QuoteBorderBrush`, `ThematicBreakThickness`, `ThematicBreakBrush` |
| Alerts | `AlertVerticalPadding`, `AlertTitleSpacing`, `AlertIconSize`, `AlertIconSpacing`, and a foreground brush and icon template for each kind, such as `TipForeground` and `TipIcon`. Kind prefixes are `Note`, `Tip`, `Important`, `Warning`, and `Caution`. |
| Code blocks | `CodeFontFamily` (shared with inline code), `CodeFontScale`, `CodeLineHeight`, `CodePadding`, `CodeCornerRadius`, `CodeBlockBackground` |
| Inline code | `InlineCodeBackground`, `InlineCodeForeground`, `InlineCodeFontSize`, `InlineCodeFontWeight`, `InlineCodePadding`, `InlineCodeBorderBrush`, `InlineCodeBorderThickness`, `InlineCodeCornerRadius` |
| Tables and links | `TableCellPadding`, `TableBorderBrush`, `TableAlternateRowBackground`, `LinkForeground` |

Supply metrics as `x:Double`, padding as `Thickness`, and colors as `SolidColorBrush`. Line heights and font scales are multipliers. Spacing, insets, radii, and thicknesses use device-independent pixels. A heading rule thickness of zero hides the rule and its padding. Each alert's foreground also colors its rail and native icon.

Use `ThemeDictionaries` for `Light`, `Dark` (or `Default`), and `HighContrast` variants. Replacing `RenderResources` applies the new settings immediately. Call `RefreshRendering()` after editing entries in a dictionary in place. The Gallery's **Reading style** selector switches between **GitHub**, **Compact** (a sample dictionary) and **Fluent**.

For compact release notes, use these entries in the editor or viewer's `RenderResources`. The new weights, heading gaps after a heading, per-level styles beyond scale, and bullet settings require a build newer than preview.6.

```xml
<ResourceDictionary>
    <x:Double x:Key="HeadingSpacing">16</x:Double>
    <x:Double x:Key="HeadingSpacingAfter">4</x:Double>
    <FontWeight x:Key="Heading3FontWeight">Medium</FontWeight>
    <x:Double x:Key="Heading3Spacing">8</x:Double>
    <x:Double x:Key="Heading3SpacingAfter">2</x:Double>
    <x:Double x:Key="ParagraphSpacing">8</x:Double>
    <x:Double x:Key="ListBulletIndent">0</x:Double>
    <x:Double x:Key="ListBulletSpacing">6</x:Double>
    <x:String x:Key="List2BulletSymbol">&#x2013;</x:String>
    <FontWeight x:Key="BoldFontWeight">SemiBold</FontWeight>
</ResourceDictionary>
```

- Each level overrides individual settings. Here H3 uses `Medium` with 8 DIPs before and 2 after. Other headings keep the default `SemiBold` weight and use the shared gaps of 16 and 4 DIPs. Missing or invalid level values fall back to the shared setting.
- Use `HeadingForeground` for all headings and `Heading2Foreground` for just H2. Without either a level or shared brush, H6 uses `MutedHeadingForeground` and the other levels use the body foreground. Links keep their own colors.
- `ListBulletForeground` colors the bullet alone. For example, `List2BulletForeground` colors the second-level dash above. Numbers and task checkboxes keep their own colors. In high contrast the viewer and editor ignore the new heading and bullet foreground overrides.
- `HeadingSpacing` controls the gap before a heading or horizontal rule. `HeadingSpacingAfter` controls the gap from a heading to its body, including a list. It defaults to `ParagraphSpacing`. Between two headings the next heading's leading gap wins.
- Set `ListBulletSymbol` to a nonblank, single-line `x:String` for all bullet levels. The example uses an en dash at level 2. Count enclosing lists starting at 1, including numbered lists. A quote around a list adds no level. Numbers and task checkboxes retain their markers. Clearing the overrides restores the Markdown or HTML markers without editing the document.
- By default, bulleted text starts two body font sizes from the paragraph edge (32 DIPs at a font size of 16). The first half indents the bullet and the second holds the bullet and its gap. Wrapped lines align with the text. An editor with `IsCompact` keeps its flush bullets.
- `ListBulletIndent` sets the space before the bullet. Use zero to align markers with the paragraph edge. `ListBulletSpacing` sets the gap after the measured bullet. `ListIndent` sets the base indent for each additional level. When markers change, the layout allows extra room to keep child markers and text indented. Numbers and task checkboxes keep their own spacing. Spacing values accept zero. Negative or nonfinite values fall back to the defaults.
- Strong text such as `**important**` now uses `SemiBold` (600) in both controls. Line breaks can change. Set `BoldFontWeight` to `Bold` (700) to restore the previous weight. Use a WinUI `FontWeight` between 1 and 999. Invalid weights fall back to `SemiBold`. Headings and syntax highlighting have their own weights.

### Style code corners and inline code

GitHub uses 6-DIP corners for both code blocks and inline code. Fluent uses WinUI's overlay radius for blocks (8 DIPs) and control radius for inline code (4 DIPs). Set `CodeCornerRadius` with an `x:Double` and `InlineCodeCornerRadius` with a `CornerRadius` or `x:Double`. Set either to zero for square corners. To restore the previous inline corners, set `InlineCodeCornerRadius` to 3.

The GitHub preset uses the code font family, surrounding text size, weight and foreground, a subtle background, no border and no extra padding. The overrides below apply to inline code in both controls. All except `InlineCodeBackground` require a build newer than preview.6.

For example, put this dictionary in `RenderResources` to style filenames and shortcuts. The Gallery's **Compact** preset uses the same sizing with the default brushes.

```xml
<ResourceDictionary>
    <ResourceDictionary.ThemeDictionaries>
        <ResourceDictionary x:Key="Light">
            <SolidColorBrush x:Key="InlineCodeBackground" Color="#EFF6FC" />
            <SolidColorBrush x:Key="InlineCodeForeground" Color="#16456B" />
            <SolidColorBrush x:Key="InlineCodeBorderBrush" Color="#90B6D1" />
        </ResourceDictionary>
        <ResourceDictionary x:Key="Dark">
            <SolidColorBrush x:Key="InlineCodeBackground" Color="#152C3B" />
            <SolidColorBrush x:Key="InlineCodeForeground" Color="#B6E3FF" />
            <SolidColorBrush x:Key="InlineCodeBorderBrush" Color="#427A9B" />
        </ResourceDictionary>
    </ResourceDictionary.ThemeDictionaries>
    <x:Double x:Key="InlineCodeFontSize">14</x:Double>
    <FontWeight x:Key="InlineCodeFontWeight">SemiBold</FontWeight>
    <Thickness x:Key="InlineCodePadding">3,0,3,1</Thickness>
    <Thickness x:Key="InlineCodeBorderThickness">1</Thickness>
    <CornerRadius x:Key="InlineCodeCornerRadius">2</CornerRadius>
</ResourceDictionary>
```

Use a positive font size in DIPs and a WinUI font weight from 1 to 999. Padding and borders reserve space on each wrapped line of inline code. A border brush alone gives a 1-DIP stroke. A thickness alone uses the theme stroke color. Set thickness to zero to hide the border. Padding, border thickness and corner radius also accept a uniform `x:Double` value. Negative or nonfinite dimensions fall back to defaults.

Links and selection keep their own text colors. High contrast uses the surrounding foreground and system stroke color. Inline code styling leaves code blocks and the Markdown source unchanged.

### Replace a rendered block

Handle `viewer.BlockRendering` and set `args.Element` for blocks you want to replace. Leaving it null delegates to the registered extension or built-in renderer. Subscribe the same handler on multiple viewers to share behavior. Read `block.Document` for the owning snapshot. Supply a fresh WinUI element for each block you handle. The following example displays a `progress` fence containing a percentage as a native progress bar.

```csharp
viewer.BlockRendering += (_, args) =>
{
    if (args.Block is { IsFencedCode: true, CodeLanguage: "progress" } block &&
        int.TryParse(block.CodeBody, out var percent))
    {
        args.Element = new ProgressBar { Width = 160, Maximum = 100, Value = Math.Clamp(percent, 0, 100) };
    }
};
```

A renderer can use the same hook for a `mermaid` fence. `CodeArguments` exposes any arguments after the language. `CodeBody` preserves line endings between code lines and removes the Markdown fence and enclosing list or quote prefixes. Replacing a container gives the handler responsibility for its children. Heading links and table-of-contents entries inside a replacement navigate to its start. A replacement control owns its accessibility and selection behavior.

## Customize links

`AddLinkContextMenuItems` appends native WinUI items beside **Open link** and **Copy link address** in the viewer and editor. The callback runs when a user right-clicks a link or opens its menu with Shift+F10. It receives the same kind of resolved resource request as `HandleLink` and the rendered link label.

`LinkIconPatterns` matches the entire authored destination. Patterns are case-insensitive and the first matching rule to supply an icon wins. Use `*` for any run of characters and `?` for one character. A backslash escapes either wildcard. For example, `https://github.com/*/*/pull/*` can give pull requests their own glyph.

`LinkIcons` supplies fallback icons by destination prefix. The longest case-insensitive prefix wins. A default icon suppresses a broader rule. Both forms match the parsed address as the controls realize text around the viewport.

The controls reserve space beside the label and center the glyph on its line. `FontScale` sets the glyph size relative to the adjacent text and scales the reserved width. It defaults to `0.72`. `Placement` selects the start or end of the label in reading order. The underline follows the label text. Prose can rewrap, and table cells and captions show glyphs when they fit within the existing lines. Copied text and accessible labels use the link's authored content.

Set `Foreground` for a specific color, or use `ForegroundResourceKey` to resolve a solid brush from `RenderResources` or `MarkdownConfiguration.Theme`. The built-in `SecondaryLinkIconForeground` key uses a muted color for the current theme and can be overridden. Selected glyphs use the selection foreground, and high contrast uses the link foreground.

Use `MarkdownLinkIcon.FromImage` for a bitmap or SVG. `FontScale` sizes the square available to the artwork, which keeps its aspect ratio and colors. The control reserves this space before loading. An icon starts loading when it enters the viewport and uses the same URI resolution, `OpenImageAsync`, SVG renderer, and resource policy as document images.

```csharp
var packageIcon = MarkdownLinkIcon.FromImage("ms-appx:///Assets/Package.svg") with
{
    Placement = MarkdownLinkIconPlacement.AfterLabel,
    FontScale = 0.8,
};
```

```csharp
using JPSoftworks.DesktopToolkit.Controls;
using Microsoft.UI.Xaml.Controls;
using Windows.ApplicationModel.DataTransfer;

var externalIcon = new MarkdownLinkIcon("\uE8A7")
{
    Placement = MarkdownLinkIconPlacement.AfterLabel,
    FontScale = 0.6,
    ForegroundResourceKey = "SecondaryLinkIconForeground",
};

viewer.Configuration = new MarkdownConfiguration
{
    AddLinkContextMenuItems = (request, _, items) =>
    {
        if (request.ResolvedUri is not { Scheme: "regedit2", Host: "hkcu" } key)
        {
            return;
        }

        var path = "HKEY_CURRENT_USER" + Uri.UnescapeDataString(key.AbsolutePath).Replace('/', '\\');
        var copyPath = new MenuFlyoutItem { Text = "Copy registry path" };
        copyPath.Click += (_, _) =>
        {
            var data = new DataPackage();
            data.SetText(path);
            Clipboard.SetContent(data);
        };
        items.Add(copyPath);
    },
    LinkIcons = new Dictionary<string, MarkdownLinkIcon>
    {
        ["http:"] = externalIcon,
        ["https:"] = externalIcon,
        ["regedit2:"] = new("\uE713"),
    },
    LinkIconPatterns = (MarkdownLinkIconPattern[])
    [
        new("https://github.com/*/*/pull/*", new("\uE946") { Placement = MarkdownLinkIconPlacement.AfterLabel }),
    ],
};
```

Use `MarkdownLinkIconPattern.FromCallback` to choose an icon using host data. A selector runs on the UI thread for a matching realized link and receives its resolved resource request and rendered label. The control reuses that decision during layout and scrolling. Return null to try later patterns and prefixes, or `default(MarkdownLinkIcon)` to suppress the icon. Call `RefreshRendering()` when the host data changes.

```csharp
configuration.LinkIconPatterns = (MarkdownLinkIconPattern[])
[
    MarkdownLinkIconPattern.FromCallback("message:*", (request, _) =>
        unreadMessages.Contains(request.Address) ? new MarkdownLinkIcon("\uE7E7") : null),
];
```

`LinkStyle` sets the default label appearance. `LinkStylePatterns` uses the same destination wildcard syntax as `LinkIconPatterns`. The first match supplies the whole style. This example changes the dashed underline on in-app actions to a solid line on hover. The link text still wraps and remains editable character by character.

```csharp
configuration.LinkStylePatterns = (MarkdownLinkStylePattern[])
[
    new("person:*", new()
    {
        Underline = MarkdownLinkUnderline.Dashed,
        HoverUnderline = MarkdownLinkUnderline.Solid,
    }),
];
```

Set `ShowLinkUnderlinesAtRest = false` to show link underlines on hover. The link uses `HoverUnderline` or its normal `Underline`. Authored underlines such as `<ins>` apply in both states.

Set `HoverForeground` to change the hover color. With **preview.6 or later**, you can also set `Foreground`, `Background`, `HoverBackground`, the corresponding `ResourceKey` properties, `ToolTip` and `AutomationDescription`. Each key looks up a solid brush in `RenderResources` or `MarkdownConfiguration.Theme` before falling back to the explicit color. Selection and high contrast take precedence. `ToolTip` defaults to the authored link title. `AutomationDescription` supplies UI Automation help text separately from the visible name and defaults to the tooltip.

Links use a theme-specific hover color by default. Set a solid `LinkHoverForeground` brush in `RenderResources` or `MarkdownConfiguration.Theme` for a custom theme color, or set `HoverForeground` on an individual style. Glyphs that inherit the link foreground also use its hover color. The viewer applies hover styling to the pointed link. In the editable canvas, it applies when the Ctrl key enables link activation. Both controls keep icons outside the underline and preserve line wrapping when a style changes.

## Register inline tokens

Inline tokens, link badges and token actions require **preview.6 or later**.

Set `MarkdownConfiguration.InlineTokens` to replace explicit markers such as `{{registry:contoso}}` with a compact label. A token can include a decorative Segoe MDL2 Assets glyph and an optional link target. Leave out `Target` for a status that has no action.

```csharp
var configuration = new MarkdownConfiguration
{
    InlineTokens = new Dictionary<string, MarkdownInlineToken>
    {
        ["registry:contoso"] = new("Contoso settings")
        {
            Glyph = "\uE713",
            Target = "regedit2://HKCU/Software/Contoso",
        },
        ["status:ready"] = new("Ready"),
    },
    HandleLink = request =>
    {
        if (request.Address != "regedit2://HKCU/Software/Contoso")
        {
            return false;
        }

        ShowRegistryKey(@"HKEY_CURRENT_USER\Software\Contoso");
        return true;
    },
};

editor.Configuration = viewer.Configuration = configuration;
editor.Text = "Last check for {{registry:contoso}} returned {{status:ready}}.";
viewer.Document = editor.Document;
```

IDs are case-sensitive and can contain ASCII letters, digits, dots, colons, underscores and hyphens. The entire ID is the lookup key. Unknown markers remain text. Escape the first brace (`\{{status:ready}}`) or use a code span to show a registered marker literally. The default map is empty.

The editor treats the label as a single unit for movement, selection and deletion. `Text`, `MarkdownInline.GetSourceText()` and Markdown copy preserve the authored marker. Plain-text copy, UI Automation and `MarkdownInline.Text` use the label. Inspect `MarkdownInline.Token` for the descriptor.

Click an active token in the viewer or Ctrl+click it while editing. In the viewer, Tab selects it and Enter opens it. Marker lookup uses the copied map. Measuring and scrolling do not invoke link selectors or resolve activation targets. Bitmap and SVG icons use the usual image loader when visible.

Assign a new map to update the editor and text-bound viewers. A viewer given a `Document` keeps that snapshot's registrations. An enclosing Markdown link supplies the action for a token inside its label.

### Show a link as a person badge

Use a `MarkdownInlineTokenStyle` rule to display each matching link as one badge with its original label and destination. For example, `[Maya Chen](person:maya)` and `[Eli](person:eli)` share a style while keeping their own names and profile addresses. Markdown copy preserves the original link. Plain-text copy uses the badge label.

```csharp
var person = new MarkdownInlineTokenStyle
{
    Icon = new MarkdownLinkIcon("\uE77B") { FontScale = 0.9 },
    BackgroundResourceKey = "PersonBackground",
    Background = Windows.UI.Color.FromArgb(255, 0x0F, 0x73, 0x4D),
    Foreground = Microsoft.UI.Colors.White,
    CornerRadius = 12,
    BorderThickness = 0,
    Padding = new Microsoft.UI.Xaml.Thickness(8, 2, 8, 2),
    FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
    ToolTip = "View profile",
};

configuration.LinkTokenPatterns = (MarkdownLinkTokenPattern[])
[
    new("person:*", person),
];
```

Use `MarkdownConfiguration.InlineTokenStyle` for tokens without their own `Style`. Both explicit markers and link badges support label `FontScale`, `FontWeight`, padding, radius, border thickness and `BorderColor`. They share the link color, hover, tooltip and accessibility options above. `Icon` accepts a `MarkdownLinkIcon` with a custom glyph font, placement and scale, or `MarkdownLinkIcon.FromImage` for a bitmap or SVG. A token's own `Glyph`, `Foreground`, `Background`, `ToolTip` and `AutomationDescription` override the corresponding style defaults.

Rules use the same wildcards as `LinkIconPatterns`. For a fixed label, use `new MarkdownLinkTokenPattern("person:maya", new MarkdownInlineToken("Maya Chen"))`. To match only known people, replace the rule with a selector. Return `null` to try later rules. Unmatched links keep their ordinary link behavior.

```csharp
configuration.LinkTokenPatterns = (MarkdownLinkTokenPattern[])
[
    MarkdownLinkTokenPattern.FromCallback("person:*", (request, label) =>
        request.Address == "person:maya"
            ? new MarkdownInlineToken(label) { Style = person, ToolTip = "View Maya Chen's profile" }
            : null),
];
```

The selector receives the authored address and plain-text label before host URI resolution. Use a fast, thread-safe lookup. Each snapshot caches matches and misses by rule, address and label, so scrolling and measuring reuse the same result. Assign a new rule list to refresh text-bound controls, or supply a fresh snapshot to a document-bound viewer.

### Handle token actions

`TokenInvoked` runs before link resolution. Check the ID and destination before acting on untrusted Markdown. Set `Handled` to stop navigation. Otherwise the controls pass `Target` through the usual `ResolveResource`, `HandleLink` and navigation policy. A link badge uses its original destination unless its descriptor overrides `Target`.

```csharp
configuration.TokenInvoked += (_, args) =>
{
    if (args.Context.Id == "person:maya")
    {
        args.Handled = true;
        ShowProfile("maya");
    }
};
```

`AddTokenContextMenuItems` appends host commands to the menu of an active or passive badge. It receives the same `MarkdownTokenContext` as the event, plus the menu items. `Id` is the full marker ID or original link address. `Type` is its prefix before the first colon. `Token`, `Target`, `LinkAddress`, `SourceStart` and `SourceLength` identify the exact occurrence. Ordinary links use `AddLinkContextMenuItems` and `HandleLink`.

## Register custom blocks

Assign `BlockExtensions` on a `MarkdownConfiguration` shared by the controls. In builds newer than preview.6, replacing the list reparses text-backed documents. A snapshot also carries the registrations into a viewer that receives it through `Document`. For a standalone snapshot use `MarkdownDocumentSnapshot.Parse(text, configuration)`.

```csharp
var configuration = new MarkdownConfiguration
{
    BlockExtensions = new MarkdownBlockExtension[]
    {
        new("bookmark", MarkdownBlockSyntax.ExistingBlock(block =>
            block.Kind == MarkdownBlockKind.Paragraph &&
            block.Inlines is [{ Kind: MarkdownInlineKind.Link }]),
            context => new TextBlock { Text = context.Block.Inlines[0].GetSourceText() }),

        new("progress", MarkdownBlockSyntax.SingleLine("::progress ").WithoutResources(), context =>
            int.TryParse(context.Content, out var value)
                ? new ProgressBar { Width = 160, Value = Math.Clamp(value, 0, 100) }
                : null)
        {
            InsertionTemplate = "::progress 50",
        },

        new("step", MarkdownBlockSyntax.Container(":::step", ":::").WithoutResources(),
            context => new TextBlock { Text = context.Content, FontSize = 20 })
        {
            InsertionTemplate = ":::step Review\nCheck **the result**.\n:::",
        },
    },
};

editor.Configuration = configuration;
viewer.Configuration = configuration;
editor.TryInsertBlock("step");
```

The following step has two editable children. The viewer shows a title, a formatted paragraph and a native progress bar.

```markdown
:::step Review
Check **the result**.

::progress 50
:::
```

| Rule | Recognition and payload |
| --- | --- |
| `ExistingBlock(predicate)` | Tests the original public node. A match keeps its kind, source and children. The payload is the source or the body of a code block. |
| `CodeFence("mermaid")` | Matches a fenced language ignoring case. Read `context.Content` for the code and `context.Block.CodeArguments` for the remaining info string. |
| `SingleLine("::issue ")` | Consumes one line starting with the exact prefix. The payload follows the prefix. |
| `Delimited("$$", "$$")` | Treats text between marker lines as literal content, including Markdown punctuation. |
| `Container(":::step", ":::")` | Parses the body as Markdown. The payload is the trimmed opening argument. Read `context.Block.Children` for nested blocks. |
| `HtmlElement("my-widget")` | With HTML reading enabled, matches a standalone self-closing tag such as `<my-widget id="42" />`. The payload is the tag. |

Use `ExtensionId`, `ExtensionContent` and `IsContainer` on a `MarkdownBlock` to inspect a match. Grammar rules produce `MarkdownBlockKind.Custom` nodes. Longer markers take priority. For ties and structural rules the first matching registration wins. Keep predicates pure and thread-safe. Each id must be unique ignoring case.

For fenced code, return an element implementing `IMarkdownCodePreview` to update a visible preview in place. The controls call `Update` when the same fence is edited. The viewer keeps the configured code header and Copy action. Set `HasPreview` to false and raise `PreviewChanged` to show the original code below an error. The editor places live previews below the editable code. Set `editor.ShowCodePreviews = false` to hide fenced code previews while a separate viewer is visible.

Return a fresh WinUI element for each factory call. The viewer asks its `BlockRendering` handler first. A registered leaf replaces the viewer's default presentation. A registered container supplies a heading above the native children. The editor places previews above the editable content except for live code previews. `context.IsEditor` distinguishes the two controls. A null result or a failed factory leaves a native fallback. For asynchronous work, cancel outstanding requests on `Unloaded`. Both controls create elements near the visible area when they use viewport layout. Scrolling away and back can call the factory again for the same block. Keep persistent state in the host or document. Unseen blocks start with estimated heights and the controls reflow as measurements arrive.

In the document editor, click a preview to select its whole block, including its Markdown markers. Drag the preview or its six-dot handle to move it. Right-click the preview for block commands. In the checklist sample, drag the title to move the visit or the progress bar to move the task list. Hover over the paragraph or an individual task to drag its own handle, even when the visit is selected. A task moves with its subtasks.

To move a block into a container, point inside the destination and look for the outline and insertion line. Drop on a Visit title to insert at the start, including in an empty Visit. To move a child out, drag it over a block outside the container or into the left gutter. The editor adjusts quote markers and list indentation. To move a block, text, or a selection beyond the fold, drag toward the top or bottom edge or past it; the document scrolls faster the further out you go, and the drop target stays on the visible edge. Press Escape to cancel or Ctrl+Z to undo the move.

Inside a quote or alert, the six dots move the block under the pointer, such as one list item. To move the whole alert, point at its title row and drag the six dots there. For any quote, you can also click the six dots again to widen the selection, pick the quote in the breadcrumb, or drag the vertical line at the level you want. Enter on an empty list item inside a quote ends the list but keeps the caret in the quote; press Enter again on the empty last paragraph to leave the quote. A list item dragged across a quote edge keeps its level unless you move it sideways.

`InsertionTemplate` opts a registration into the editor command. It must produce one matching block. `TryInsertBlock` returns false if insertion is disabled or the destination cannot preserve the block. Typing and opening an existing document recognize the configured syntax independently of this command.

## Use the document model for navigation

`MarkdownDocumentSnapshot` represents one revision of the source. Use `MarkdownDocumentSnapshot.Parse(markdown)` for a standalone viewer, or bind to `MarkdownEditor.Document` to follow edits. Walk `Blocks` in source order. Each `MarkdownBlock` exposes its `Kind`, child blocks and top-level `Inlines`. Each `MarkdownInline` exposes its kind and any nested link label or formatting through `Children`. Use `SourceStart`, `SourceLength` and `GetSourceText()` on either type to recover the authored Markdown. Blocks and inlines are read-only and loaded on demand. Retaining a node keeps it attached to its original revision after an edit.

`Outline` contains the root headings. Markdown and HTML headings share the same hierarchy and generated section IDs. Each `MarkdownHeading` exposes its plain-text `Title`, `Level`, `Children`, `Id` and owning `SourceBlock`. This is the same block instance you reach by walking `Blocks`. An HTML block can own several headings. Each heading's own `SourceStart` and `SourceLength` address its exact UTF-16 span, including CRLF. A skipped heading level nests under the nearest preceding heading with a lower level. Repeated titles are distinct heading objects.

```xml
<controls:MarkdownViewer x:Name="Viewer" Document="{x:Bind Editor.Document, Mode=OneWay}" />
<TreeView ItemsSource="{x:Bind Editor.Document.Outline, Mode=OneWay}" ItemInvoked="OnHeadingInvoked">
    <TreeView.ItemTemplate>
        <DataTemplate x:DataType="controls:MarkdownHeading">
            <TreeViewItem Content="{x:Bind Title}" ItemsSource="{x:Bind Children}" />
        </DataTemplate>
    </TreeView.ItemTemplate>
</TreeView>
```

```csharp
private void OnHeadingInvoked(TreeView sender, TreeViewItemInvokedEventArgs args)
{
    if (args.InvokedItem is MarkdownHeading heading)
    {
        this.Viewer.ScrollToHeading(heading);
    }
}
```

Navigation uses the heading's identity within the displayed revision. `ScrollToHeading` returns false for a heading from an older snapshot. The Gallery shows this pattern in a responsive two-pane reader. [Complete viewer example](https://github.com/jiripolasek/DesktopToolkit/blob/main/components/Markdown/samples/Examples/MarkdownViewerExample.xaml)

A host can pass a fragment to either control's `NavigateToFragment` method, or call `Document.TryResolveFragment` to look up its source offset. A jump opens enclosing disclosures. HTML `id` attributes and named anchors can serve as link destinations without adding entries to the outline.

## Open a repository README

Set `DocumentUri` on both controls to the address of the Markdown file. Set `MarkdownConfiguration.RepositoryRoot` to the checkout directory or branch URL. An address beginning with one slash resolves from that directory. A relative address resolves from the Markdown file.

`ResolveResource` receives the original address, proposed absolute URI, document URI and resource kind. Return a different absolute URI to choose a browsing or raw-asset endpoint, return the proposed URI to accept it, or return null to leave it unresolved. `HandleLink` receives the resolved request and can consume a click to open another document. With no document URI a local fragment remains usable when the resolver returns its unresolved proposal. Return an absolute URI to redirect it or consume the click in `HandleLink` to suppress navigation. The Gallery locates the containing Git checkout and opens local Markdown links with their fragments. [Gallery file handling](https://github.com/jiripolasek/DesktopToolkit/blob/main/components/Markdown/samples/Examples/MarkdownEditorExample.Files.cs)

## Import an image

Set `MarkdownConfiguration.ImportImageAsync` to accept pasted bitmaps and individual image files from Explorer. The request provides a suggested name, media type, readable stream, destination document URI, and original file URI when available. Bitmap input arrives as PNG. Return a `MarkdownImageSource` with the address to write into the document. Return null to cancel. The stream belongs to the editor and is available for the duration of the callback. The host owns any asset it creates. A change to the document or selection cancels the pending insertion. A drop keeps its own insertion position, and undo restores the selection that preceded the drop. Unsupported files leave other offered clipboard formats available. Ctrl+Shift+V uses the plain text. The Gallery stages pasted and dropped images in memory.

## Stage and export images

The host chooses where to keep draft bytes. A memory buffer, private directory or existing application store can implement the same callbacks. The [Gallery draft](https://github.com/jiripolasek/DesktopToolkit/blob/main/components/Markdown/samples/Examples/MarkdownImageDraft.cs) uses an opaque `draft-asset:` address per image and retains the original bytes through undo and redo.

```csharp
editor.ResourceOwnerId = viewer.ResourceOwnerId = draft.Id;
var configuration = new MarkdownConfiguration
{
    ResourceTransfer = draft.Transfer,
    ImportImageAsync = draft.StageAsync,
    OpenImageAsync = draft.OpenAsync,
};
editor.Configuration = viewer.Configuration = configuration;
```

Create the transfer policy with `new MarkdownResourceTransfer(new[] { "draft-asset:" }, ownsResource)`. The ownership callback checks the exact address and owner before use. A private request bypasses URI resolution. Only the host can provide the image bytes or handle a private link. Supply `PrepareCopy` and `ImportAsync` to authorize private clipboard transfers. Without them the control declines those transfers.

Use the same nonempty set of private schemes for transfer and export. Each scheme needs at least two characters and a trailing colon. Drive letters and the built-in schemes `http:`, `https:`, `mailto:`, `file:` and `ms-appx:` are invalid. The constructor and `RewriteResources` reject an invalid set with `ArgumentException`. Null arguments raise `ArgumentNullException`.

Set `MarkdownResourceTransfer.GetImageDisplayName` to show the original filename in **Image properties**. The dialog looks up the name synchronously on the UI thread when opening an owned private image. Use a lookup in the host's metadata and return `null` to omit the name. The read-only name is independent of the alternative text, title and final export path.

```csharp
var transfer = new MarkdownResourceTransfer(new[] { "draft-asset:" }, images.Owns)
{
    GetImageDisplayName = request => images.GetOriginalName(request.ResourceOwnerId, request.Address),
};
```

Undo and redo restore the private address. The host keeps the image available while the draft or its history may need it. The [Gallery store](https://github.com/jiripolasek/DesktopToolkit/blob/main/components/Markdown/samples/Examples/MarkdownImageDraft.cs) holds up to 256 images and 64 MiB of encoded data per draft, including pending imports. For larger drafts a host can keep the bytes in a private temporary directory and open a read stream on demand through `OpenImageAsync`.

1. Copy the incoming stream before the import callback returns. Give each preview request a fresh stream, and retain the bytes while undo, redo or an in-flight operation may need them.
2. Capture `editor.Document` and its owner before awaiting a save picker. Read `snapshot.Resources` to plan final addresses. Group **active**, owned destinations by asset ID. A shared definition can have many uses.
3. Call `snapshot.RewriteResources(decide, policy.PrivatePrefixes)`. Return `MarkdownResourceDecision.Keep` for ordinary references, `Replace(uriReference)` for planned assets and `Fail(code)` for conflicts. Check `Succeeded` before writing any bytes. Show diagnostics if an address cannot be rewritten or a private reference remains.
4. Write each planned asset once and publish the returned `Text` after all writes succeed. The live editor keeps its selection, private addresses and history. Saving after undo excludes images retained only for redo.

The callback runs once per destination in source order until a check fails. A recoverable exception in the callback or encoder produces `DecisionFailed`. A failed result has no output text. Even a literal occurrence of a private prefix in a code example can prevent export. Check the result before writing assets.

```csharp
var snapshot = editor.Document;
var result = snapshot.RewriteResources(decide, policy.PrivatePrefixes);
if (!result.Succeeded)
{
    ShowExportIssues(result.Diagnostics);
    return;
}

await SaveAssetsAndMarkdownAsync(result.Text);
```

Here `decide`, `ShowExportIssues` and `SaveAssetsAndMarkdownAsync` belong to the host. Keep the plan tied to the captured snapshot while saving.

For opaque custom blocks and container arguments, declare `WithoutResources()` or provide a pure scanner with `WithResources(scan)`. Scanner token offsets count UTF-16 code units from the start of the supplied slice. The inventory reports absolute document offsets. A token without an encoder can be inspected but cannot be rewritten. Container children follow the normal Markdown rules. [Gallery staging example](https://github.com/jiripolasek/DesktopToolkit/blob/main/components/Markdown/samples/Examples/MarkdownImageDraft.cs)

## Edit metadata and rich table cells

An opening `---` and a closing `---` or `...` enclose YAML metadata. By default, both controls show a row for each field, with nested tables for mappings and sequences. Click a key or value to edit it in place. Tab moves to the next cell. The context menu can add a field or remove the named field. Press F2 or choose **Edit document metadata** for the full YAML, including comments, aliases and multi-line strings.

Set `MarkdownConfiguration.FrontMatterVisibility` to `Both` (the default), `Editor`, `Viewer`, or `None`. This applies immediately, including when both controls share the same snapshot. A hidden header occupies no space and stays outside the formatted selection, clipboard and accessibility text. The complete YAML remains in `Text` and `Document`. The editor treats Select All, cut and paste as operations on the visible body. A metadata-only document opens with an empty paragraph ready for typing.

```csharp
var options = new MarkdownConfiguration
{
    FrontMatterVisibility = MarkdownFrontMatterVisibility.Editor
};
editor.Configuration = viewer.Configuration = options;
viewer.Document = editor.Document;
```

Use `MarkdownFeatures.FrontMatter` to control reading and writing independently. `InsertFrontMatter(yaml)` creates a header, and `EditFrontMatterAsync()` opens the native source dialog. Applying a valid mapping is one undoable edit. A viewer's `BlockRendering` handler can supply a different presentation. When metadata is visible, incomplete mappings and those beyond the native rendering limits appear as source.

HTML table cells support multiple paragraphs, lists, formatted text and nested tables. Captions belong to their table. Pasting multiple formatted paragraphs keeps them in the destination cell. Tab advances in reading order through nested tables. Row and column moves carry cell contents and are available when the existing spans can be preserved. Use the cell menu to add a paragraph.
