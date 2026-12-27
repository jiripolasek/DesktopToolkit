# Shared gallery UI

[Gallery.UI](JPSoftworks.DesktopToolkit.Gallery.UI.csproj) is an internal WinUI library for presenting samples.
It contains `ExampleCard` for live previews and source tabs, `GalleryPageHeader` for page titles and API
details, and `GalleryLink` for resource links.

The [main Gallery](../app/JPSoftworks.DesktopToolkit.Gallery.csproj) and the
[standalone Charts dev app](../../components/Charts/dev/JPSoftworks.DesktopToolkit.Controls.Charts.DevApp.csproj)
both host pages from [Charts.Samples](../../components/Charts/samples/JPSoftworks.DesktopToolkit.Controls.Charts.Samples.csproj).
Those pages use the shared controls, and the main Gallery also uses them directly on its component pages.

The separate project prevents a circular reference. The Gallery already references `Charts.Samples`, so putting
the shared controls in the Gallery app would require `Charts.Samples` to reference the Gallery in return.

For a sample with several XAML files, list the filenames and their code-behind files in the
`SourceFiles` argument of `GalleryExample`. Embed each file as `ExampleSource.<filename>`.
Each file gets a tab with its filename. The card opens the first tab and copies the selected file.
When the tabs overflow, scroll horizontally or use **Show all tabs** beside **Copy** to select a file.
Examples with a single XAML and C# pair keep their language tabs.

## Sample page headers

Use [GalleryPageLayout](GalleryPageLayout.xaml) as the root of each sample page, as in
[ControlPage](../app/ControlPage.xaml). Supply a `GalleryPageHeader` in `Header` and put the
examples in a panel in `Body`. The layout owns the full-width scroll viewer, page insets and
description. It pins the title and commands, switching to a smaller title and icon commands
when the description scrolls out of view. Use `Toolbar` for controls that must stay visible,
such as the Web analytics filters. Set `ContentMaxWidth` to limit the content without moving
the scrollbar away from the edge.

The **Examples** menu appears for two or more examples and stays in the title row when the
header shrinks. The layout lists direct `ExampleCard` children of the body in display order.
For custom or deferred examples, call `SetExampleList` with the layout's `Scroll`, titles,
targets and an optional callback to prepare the selected card before scrolling.
Use `SetExamples` for pages such as Property grid that display one example at a time.

## Localization

The Gallery follows the Windows language preference by default and falls back to English.
Choose **Settings > Appearance > App language** to override it. The list shows the translated
and native language names when they differ. Changing the selection updates the Gallery immediately.
The portable app stores this choice under
`%LOCALAPPDATA%\JPSoftworks\DesktopToolkit.Gallery\language.txt`.
The [app resources](../app/Strings/en-US/Resources.resw) contain navigation, settings, search and
the titles, instructions and API notes registered in `GalleryCatalog`. The [shared UI resources](Strings/en-US/Resources.resw)
supply page headers, example cards and their accessible names in both hosts. Each host reads these
strings from its compiled Windows resource index.

The [Styles](../../components/Styles/samples/Strings/en-US/Resources.resw) and
[Charts](../../components/Charts/samples/Strings/en-US/Resources.resw) pages define their own
headers and example cards. Use an assembly-qualified `x:Uid` on each header and card to localize
the title, instructions and API notes in the sample library. Keep preview content and source
snippets in English. Controls inside the preview use their own localization.

For Charts, put guide text, shared options, context menu commands and links between pages in
[`Charts/samples/Strings`](../../components/Charts/samples/Strings). Keep palette identifiers
in generated C# independent of their display names. Built-in labels and accessibility
announcements come from the [Charts library](../../components/Charts/src/Strings).

The [language picker](../app/GalleryPreferences.cs) supports English (the default), Czech,
German, Spanish, French, Italian, Japanese, Korean, Dutch, Polish, Brazilian Portuguese,
European Portuguese, Simplified Chinese and Traditional Chinese.

For each language, keep the same keys in `Strings/<language>/Resources.resw` in all four projects.
When adding a language, register its tag in `GalleryPreferences.Languages` and add a
`Language_<tag>` entry to each app catalog. Use the translated name followed by the native
name, separated by ` - `. Show identical names only once.
Preserve placeholders such as `{0}` and keep instructions consistent with the literal values shown in the sample.
Run `./eng/tests/GalleryLocalization.Tests.ps1` from the repository root to check all four catalogs.
