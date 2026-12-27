# Markdown editor and viewer

In the Desktop Toolkit Gallery, **Markdown editor > Edit a document** and its live preview use Fluent styling with 14-DIP body text. Under **Editor style**, choose **Workspace** for a steady background, **Form** for a [Markdown field](src/README.md#editor-backgrounds) that responds to focus, or **GitHub** for GitHub colors, spacing and 16-DIP text in both panes.

Choose **Open Markdown file** from the toolbar overflow. **Contents** takes you to a heading in that file. Expand **Live preview** to see your edits and relative images. It sits beside the document in a wide window and below it in a narrow window. Open **Markdown viewer** to navigate a sample README with a table of contents bound to the same document snapshot.

![The editor and viewer displaying the same field notes, with a GitHub alert, a table and a code block.](docs/editor-and-viewer.png)

In **Markdown viewer > Read a README**, change **Reading style** from **GitHub** to **Fluent** for tighter spacing and a WinUI background. The separate **Markdown editor > Live preview** example starts with GitHub styling at 16 DIPs. Its **Reading style** selector updates both controls. **Compact** shows how to [override individual settings](src/README.md#customize-the-viewer). [Compare GitHub and Fluent in light and dark themes](docs/github-and-fluent.png)

In the same example, go to **Example entry** and choose **... > Line numbers** above the sample text. Markdown Pad and the Gallery's live previews also offer this option. Try turning on line numbers in the preview while leaving them off in the editor. [Code block settings](src/README.md#editing-code-blocks)

In **Markdown viewer > Slow image loading**, wait for the lake, then choose **View coast**. With **Preload images** off, the coast starts loading when it comes into view. Turn preloading on and try **Preload distance** at 1, 2 and 4 viewport heights. The slider updates the preload range without moving the document. Choose **Restart** between comparisons to release decoded bitmaps and return to the lake. Changing the delay or toggling preloading also restarts the sample. The [sample provider](samples/Examples/MarkdownImageLoadingExample.xaml.cs) delays four bundled SVGs without using the network. Compare the pixel size of the last request in **Slow connection** and **60 postcards**.

Choose **Loading and failed** to compare the placeholders and try **Retry**. Preview both states in the [light theme](docs/image-placeholders-light.png) or [dark theme](docs/image-placeholders-dark.png).

In **Markdown editor > Editing while a photo loads**, choose **Restart**, then click the text below the photo and type while it loads. Turn on **Show Markdown** to follow your edits in the read-only source pane. You can select and copy the Markdown there. Toggle **Reserve photo space** to use the original dimensions. Try a resize before the photo appears. If its bounds change, start a new drag. Turn on **Fail first request**, then right-click the warning and choose **Retry**. The same scenario is available as **Edit a photo** in the viewer sample.

In **Photo placeholder**, toggle **Reserve photo space** and watch the caption as the JPEG loads. In **Slow connection**, turn on **Preload images** and **Load coast only when visible**. The coast waits for **View coast**. The counters include preloads and the last request shows whether it started offscreen.

In **Resize a photo**, drag **Maximum photo width** to the right. The slider changes `MaxContentWidth` immediately. Compare **Width changes** with **Requests** for the bundled JPEG. The viewer waits 200 ms after the requested size settles before upgrading the bitmap. Dragging back reuses the larger bitmap. Choose **Restart** to try again from the current width.

In **Loading and failed**, the coast fails immediately while the other images load. Switch **Placeholders** between **Default** and **Custom** to compare the [templates](samples/Examples/MarkdownImageLoadingExample.xaml) without restarting requests. Switch to **Photo placeholder** to see the default photo indicator. Return to **Loading and failed** to see the custom postcard templates again. Use the retry button on the warning to reload just the coast. **Retry failed** retries all failed images. For small linked badges, select the badge to follow the link or choose **Retry** from its context menu.

For **Coast fails once**, enable preloading at 2 viewports, wait for **Failed**, then choose **View coast** to trigger the automatic retry. In **Coast stalls**, the coast waits until it is visible even with preloading enabled. Choose **View coast** and use **Retry failed** after the timeout. In **60 postcards**, set **Concurrent loads** to 2 and **Offscreen bitmaps** to **0 MiB**. With preloading enabled, the viewer can still keep two upcoming images. Jump to the island and back to the lake, then compare the request count at **64 MiB**. This limit applies to decoded memory per viewer. Apps can cache downloaded bytes through [`OpenImageAsync`](src/README.md#cache-downloads-in-the-app).

To try deferred saving, paste an image or drop a picture file into **Markdown editor**. The status shows **1 image to save**, **1 in memory** and the size of the stored image data. Open **Image properties** to see the original filename. Leave **Replace address** empty to keep the attachment. **Edit Markdown source** shows the planned file path under `assets/`. Undo the insertion, then use **Save a copy** in the toolbar overflow and choose a fresh folder. Only the Markdown file appears. Redo and save again. Open the saved file to check the relative image under `assets/`. The [in-memory store](samples/Examples/MarkdownImageDraft.cs) keeps the encoded bytes once per import until you replace the draft or close the sample. This includes images whose redo entry has been cleared.

Try **Markdown viewer > Chat messages** for a local chat composer with limited formatting and selectable message bubbles. [Host formatting and cleanup API](src/README.md#limit-formatting-in-a-composer)

Open **Markdown viewer > Link icons and actions**. Hover over the purple registry link, then open its menu and choose **Copy registry path**. Select the green **Maya Chen** badge to preview her profile or **Logo.svg** to see file details. The [sample](samples/Examples/MarkdownLinkActionsExample.xaml.cs) shows [link styles](src/README.md#customize-links), [inline tokens](src/README.md#register-inline-tokens), a person lookup and a reusable file badge style.

Preview the link and badge styles in the [light theme](docs/inline-tokens-light.png) or [dark theme](docs/inline-tokens-dark.png).

The **Community Toolkit Markdown sample** on the viewer page opens the [original example document](samples/Documents/CommunityToolkit.md) in either the reader or the canvas editor. Its host loads the original raster and SVG assets from local resources and offers a natural-size image override.

In **Markdown editor > Math equations**, move the caret into the distance formula to edit the LaTeX. Switch **Render equations** off and on to compare the same document. Choose **Insert equation** to add a code fence and edit its preview. [View the sample code](samples/Examples/MarkdownMathExample.xaml.cs) or [preview the rendered equations](docs/math-equations.png).

In **Markdown editor > Custom styling**, switch **Text style** between Synthwave and Fluent. Turn off **Show artwork** to see how [`RenderResources`](samples/Examples/MarkdownStylingExample.xaml) styles headings, bullets and inline code. The [waveform and grid](samples/Examples/SynthwaveArtwork.xaml.cs) are a separate layer behind the editor. [Preview the Synthwave style](docs/custom-styling.png)

The **Live preview** sample registers a `:::visit` container and recognizes task lists with at least three items. Toggle a task to update the native progress bar in both controls. [Registration and custom syntax](src/README.md#register-custom-blocks)

**Markdown editor > Markdown Pad** opens Markdown Pad, a notepad-style README editor, in its own window. The same window runs as a standalone `MarkdownPad.exe` from the [notepad project](notepad/JPSoftworks.DesktopToolkit.Controls.Markdown.Notepad.csproj). Pass a Markdown file path to open it at startup. [Window source](samples/MarkdownPad/MarkdownPadWindow.xaml.cs)

- [Control and usage guide](src/README.md)
- [Optional Lexilla highlighting](../Markdown.Lexilla/src/PACKAGE.md)
- [Optional Mermaid diagrams](../Markdown.Mermaid/src/README.md)
- [Optional LaTeX equations](../Markdown.Math/src/README.md)
- [Optional GEmojiSharp provider](../Markdown.GEmojiSharp/src/PACKAGE.md)
- [Optional Skia renderer for SVG badges and labels](../Markdown.Skia/src/PACKAGE.md)
- [Staging and saving images](src/README.md#stage-and-export-images)
- [Editor example](samples/Examples/MarkdownEditorExample.xaml) and [viewer example](samples/Examples/MarkdownViewerExample.xaml)
- [Native control tests](tests/App.xaml.cs)
- [GitHub Flavored Markdown regression fixtures](tests/Fixtures/README.md)

The native control tests use the toolkit's baseline WinUI runtime by default. To run them against the Gallery's runtime, pass `-p:MarkdownTestWinUIVersion=2.6.5` when restoring and building the test project. The matching test executables are under `tests/bin/winui-2.6.5/`. The full run checks source preservation for all 672 pinned specification examples. The Win2D canvas also compares native block structure and styled text with the expected HTML in 604 examples and checks 157 inline cases. Focused scenarios cover the actual toolkit README, merged HTML cells, image-only clipboard fragments, cross-table edits, native SVG decoding, input composition, undo and UI Automation text ranges. The single-target test host accepts the following options.

| Option | What runs |
| --- | --- |
| `--list` | Lists suite and group names. |
| `--headless-resources` | Checks discovery, extension scanners and source-preserving export before WinUI initialization. |
| `--resources` | Runs the document checks plus Gallery staging, saving, undo, redo, private transfer and owner isolation. |
| `--suite public-api` | Checks editor retemplating, command results, source bindings, configuration replacement, directed selection, toolbar state, the document tree, renderer and outline identity, parser isolation, XML documentation, resource callbacks and validation, image retries, viewer styling, Find selection, feature reporting and configured-window process exit. |
| `--suite extensions` | Checks registration isolation, custom syntax, structural matches, editable leaf and container bodies, insertion, undo, and native previews in both controls. Includes preview selection, moving blocks across containers, source preservation, viewport realization, resizing and distant search. |
| `--suite inline-tokens` | Checks token registration, atomic edits, copy formats, link and badge styles, tooltips, menus, UI Automation, activation and image loading in a large table. |
| `--suite images` | Checks viewer placeholders, preloading, image retries, theme changes, linked images and editor image actions. Use `--screenshots DIRECTORY --image-placeholders` to compare pending and failed images in both themes. |
| `--suite math` | Tests the opt-in math grammar, literal paste, live Gallery example, invalid input, editing and undo. |
| `--suite mermaid` | Checks syntax highlighting, language choices, live diagrams, placement, resizing, expanded view, zoom, panning, error recovery, theme changes, accessible labels, Copy, insertion, undo, and source fallback. |
| `--suite code-wrapping` | Checks Word wrap in the code block menu, independent horizontal scrolling, caret positioning, selection, resizing, undo and viewer isolation. |
| `--suite code-line-numbers` | Checks the Line numbers menu item, wrapped lines, blank lines, horizontal scrolling, independent editor and viewer settings and undo history. |
| `--suite container-drag --suite container-source` | Checks drop feedback, nested moves, empty containers, source and selection mapping, undo and redo. |
| `--suite clipboard` | Runs all clipboard interop contracts. `--suite excel-rectangle` selects only rectangular assignment and undo. |
| `--suite clipboard --suite file-editing` | Runs the union of the selected suites once. |
| `--file-roundtrip "path/to/README.md"` | Edits prose and any qualifying linked table cells or nested list items, checks undo and writes and reopens a temporary copy. Repeat for additional files. |
| `--suite file-preview` | Checks heading and automation scrolling, navigation and preview updates across edits, collapse and file changes. |
| `--measure-readme "PowerToys/README.md" "EditorBar/README.md"` | Records typing, scrolling, resizing and settled preview timings on the Gallery sample. Alternates which preview state runs first for each file. |
| `--search` | Runs search transactions, the native Find and Replace bar and offscreen layout and navigation. |
| `--measure-large 128 1024` | Measures generated 128 KiB and 1 MiB documents, including live preview open and closed. |
| `--measure-memory` | Samples process private bytes, working set and managed heap across three large-table and paragraph preview cycles. |
| `--measure-image-memory` | Measures paste allocations, stored bytes, managed heap, private bytes and working set for a 6 MiB bitmap with preview off and on. Exercises 100 undo/redo cycles, a new edit after undo and document replacement. |
| `--measure-structures table paragraph` | Measures a 1,024-row table and a single 128 KiB wrapped paragraph with preview open and closed. Checks distant Find results, Replace, Replace All and one-step undo. |
| `--canvas` or `--canvas --images` | Runs the canvas group or its image cases using the original command-line form. |
| `--screenshots DIRECTORY` | Captures the live sample in three editing states. Add `--extensions` for the registered visit container and checklist progress in both controls. Add `--virtualized` to the extensions capture to force viewport layout for the sample. Use `--chat` for the conversation and composer or `--inline-tokens` for the link and token sample in both themes. |

Running without arguments executes every catalog entry. On .NET 8 Native AOT, the host runs each selected suite in a fresh process to avoid the WinRT garbage collector hang. It allows two minutes per worker, reports a timeout or crash as a failure, and continues with the remaining suites. Managed runs and Native AOT on .NET 10 and 11 keep the single-process run. An unknown selector exits with an error. [Suite catalog](tests/App.Suites.cs)

To check window teardown in a published Release Native AOT Gallery, run `tests/Test-GalleryViewerClose.ps1 -GalleryPath <path-to-Gallery.exe>` from this directory. The script opens a fresh Gallery, waits for the configured viewer's Field journal text, closes its window and checks the process exit code. Add `-NavigationCycles 20` to navigate between the Field guide editor and Field journal viewer and verify the rendered text on each visit.
